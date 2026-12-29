"""Stateless loopback FastAPI REST service for SmartParking ANPR (YOLO ONNX + PaddleOCR).

Design invariants:
- Raw bounded binary body (`image/png`, `image/jpeg`, `image/webp`, `application/octet-stream`) read chunk-by-chunk
  with strict byte limit BEFORE Pillow decode — NEVER uses FastAPI `UploadFile` / `SpooledTemporaryFile` disk spooling.
- Worker semaphore slot is owned by the background worker coroutine itself and released ONLY when the underlying
  thread finishes `eng.read_image(...)`, even if the outer HTTP request times out (`504`) or disconnects/cancels.
"""
from __future__ import annotations

import asyncio
import io
import os
from contextlib import asynccontextmanager
from typing import Any

import numpy as np
from fastapi import FastAPI, HTTPException, Request
from fastapi.responses import JSONResponse
from PIL import Image, ImageOps, UnidentifiedImageError

from .engine import AnprEngine
from .slot_monitor import confirm_slots_multiframe, decode_b64_frame

MAX_UPLOAD_BYTES = int(os.environ.get("ANPR_MAX_BYTES", str(4 * 1024 * 1024)))
MAX_IMAGE_SIDE = int(os.environ.get("ANPR_MAX_SIDE", "4096"))
MAX_IMAGE_PIXELS = int(os.environ.get("ANPR_MAX_PIXELS", str(4096 * 3072)))
MAX_CONCURRENCY = max(1, int(os.environ.get("ANPR_MAX_CONCURRENCY", "2")))
INFERENCE_TIMEOUT_S = float(os.environ.get("ANPR_TIMEOUT_SECONDS", "8.0"))
# Batch inference visits all configured ROIs across 3–10 frames.
# Keep a separate fixed deadline; single-frame reads and admission remain bounded.
SLOT_INFERENCE_TIMEOUT_S = 45.0

ALLOWED_CONTENT_TYPES = {
    "",
    "image/png",
    "image/jpeg",
    "image/webp",
    "application/octet-stream",
}

Image.MAX_IMAGE_PIXELS = MAX_IMAGE_PIXELS


def _detect_magic_format(data: bytes) -> str | None:
    if len(data) < 12:
        return None
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        return "PNG"
    if data.startswith(b"\xff\xd8\xff"):
        return "JPEG"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "WEBP"
    return None


def decode_validated_image(payload: bytes, max_bytes: int = MAX_UPLOAD_BYTES) -> np.ndarray:
    if not payload:
        raise HTTPException(status_code=400, detail="Tệp ảnh trống.")
    if len(payload) > max_bytes:
        raise HTTPException(status_code=413, detail=f"Ảnh vượt quá giới hạn {max_bytes} byte.")

    fmt = _detect_magic_format(payload)
    if fmt is None:
        raise HTTPException(status_code=415, detail="Chỉ chấp nhận luồng byte ảnh PNG, JPEG hoặc WebP hợp lệ.")

    try:
        with Image.open(io.BytesIO(payload)) as img:
            if img.width < 16 or img.height < 12:
                raise HTTPException(status_code=400, detail="Kích thước ảnh quá nhỏ.")
            if img.width > MAX_IMAGE_SIDE or img.height > MAX_IMAGE_SIDE:
                raise HTTPException(status_code=400, detail=f"Chiều rộng/cao vượt quá {MAX_IMAGE_SIDE}px.")
            if img.width * img.height > MAX_IMAGE_PIXELS:
                raise HTTPException(status_code=400, detail="Tổng số điểm ảnh vượt giới hạn an toàn.")
            transposed = ImageOps.exif_transpose(img)
            rgb = transposed.convert("RGB")
            return np.asarray(rgb, dtype=np.uint8)
    except HTTPException:
        raise
    except (UnidentifiedImageError, Image.DecompressionBombError, OSError, ValueError) as exc:
        raise HTTPException(status_code=400, detail="Dữ liệu ảnh bị hỏng hoặc không hợp lệ.") from exc


async def _acquire_slot(sem: asyncio.Semaphore, timeout_s: float) -> None:
    """Race-free bounded semaphore acquisition without leaking permits on simultaneous timeout/cancel."""
    acq_task = asyncio.create_task(sem.acquire())
    try:
        await asyncio.wait_for(asyncio.shield(acq_task), timeout=timeout_s)
    except asyncio.TimeoutError as exc:
        if acq_task.done():
            if not acq_task.cancelled() and acq_task.exception() is None:
                sem.release()
        else:
            acq_task.add_done_callback(
                lambda t: sem.release() if (not t.cancelled() and t.exception() is None) else None
            )
            acq_task.cancel()
        raise HTTPException(status_code=503, detail="Hàng đợi ANPR đang bận, vui lòng thử lại.") from exc
    except BaseException:
        if acq_task.done():
            if not acq_task.cancelled() and acq_task.exception() is None:
                sem.release()
        else:
            acq_task.add_done_callback(
                lambda t: sem.release() if (not t.cancelled() and t.exception() is None) else None
            )
            acq_task.cancel()
        raise


async def _read_bounded_raw_body(request: Request, max_bytes: int, read_timeout_s: float) -> bytes:
    raw_ct = request.headers.get("content-type", "")
    media_type = raw_ct.split(";", 1)[0].strip().lower()
    if media_type not in ALLOWED_CONTENT_TYPES:
        raise HTTPException(
            status_code=415,
            detail="Chỉ chấp nhận raw binary stream (image/png, image/jpeg, image/webp); không dùng multipart spool.",
        )

    cl = request.headers.get("content-length")
    if cl is not None:
        cl_stripped = cl.strip()
        if not cl_stripped.isdigit():
            raise HTTPException(status_code=400, detail="Header Content-Length không hợp lệ.")
        if int(cl_stripped) > max_bytes:
            raise HTTPException(status_code=413, detail=f"Ảnh vượt quá giới hạn {max_bytes} byte.")

    async def _consume() -> bytes:
        chunks: list[bytes] = []
        total = 0
        async for chunk in request.stream():
            if not chunk:
                continue
            total += len(chunk)
            if total > max_bytes:
                raise HTTPException(status_code=413, detail=f"Ảnh vượt quá giới hạn {max_bytes} byte.")
            chunks.append(chunk)
        return b"".join(chunks)

    try:
        return await asyncio.wait_for(_consume(), timeout=max(1.0, read_timeout_s))
    except asyncio.TimeoutError as exc:
        raise HTTPException(status_code=408, detail="Quá thời gian đọc dữ liệu ảnh đầu vào.") from exc


def create_app(
    engine: AnprEngine | None = None,
    max_concurrency: int | None = None,
    max_queue: int | None = None,
) -> FastAPI:
    cap = max(1, int(max_concurrency if max_concurrency is not None else os.environ.get("ANPR_MAX_CONCURRENCY", str(MAX_CONCURRENCY))))
    queue_cap = max(0, int(max_queue if max_queue is not None else os.environ.get("ANPR_MAX_QUEUE", str(cap))))
    max_admitted = cap + queue_cap
    state: dict[str, Any] = {
        "engine": engine,
        "error": None,
        "cap": cap,
        "max_admitted": max_admitted,
        "admitted": 0,
        "semaphore": asyncio.Semaphore(cap),
        "inflight_tasks": set(),
    }

    @asynccontextmanager
    async def lifespan(_: FastAPI):
        if state["engine"] is None:
            try:
                state["engine"] = await asyncio.to_thread(AnprEngine)
            except Exception as exc:  # pragma: no cover
                state["error"] = str(exc)
        yield
        if state["inflight_tasks"]:
            await asyncio.gather(*list(state["inflight_tasks"]), return_exceptions=True)

    app = FastAPI(
        title="SmartParking ANPR Service",
        version="1.2.0",
        docs_url=None,
        redoc_url=None,
        openapi_url=None,
        lifespan=lifespan,
    )

    @app.get("/health")
    async def health() -> dict[str, Any]:
        return {"status": "ok", "service": "smartparking-anpr"}

    @app.get("/ready")
    async def ready() -> JSONResponse:
        eng: AnprEngine | None = state["engine"]
        if eng is None:
            return JSONResponse(
                status_code=503,
                content={"ready": False, "error": state["error"] or "warming_up"},
            )
        info = eng.readiness()
        info["limits"] = {
            "max_bytes": int(os.environ.get("ANPR_MAX_BYTES", str(MAX_UPLOAD_BYTES))),
            "max_side": MAX_IMAGE_SIDE,
            "max_concurrency": state["cap"],
            "max_admitted": state["max_admitted"],
            "timeout_seconds": float(os.environ.get("ANPR_TIMEOUT_SECONDS", str(INFERENCE_TIMEOUT_S))),
            "slot_timeout_seconds": SLOT_INFERENCE_TIMEOUT_S,
        }
        return JSONResponse(status_code=200 if info["ready"] else 503, content=info)

    @app.post("/v1/anpr/read")
    async def read_plate(request: Request) -> JSONResponse:
        eng: AnprEngine | None = state["engine"]
        if eng is None:
            raise HTTPException(status_code=503, detail="Dịch vụ ANPR chưa sẵn sàng.")

        # 0. Bounded admission BEFORE reading body or decoding image to cap RAM under burst load.
        if state["admitted"] >= state["max_admitted"]:
            raise HTTPException(status_code=503, detail="Hàng đợi ANPR đã đầy, vui lòng thử lại sau.")
        state["admitted"] += 1
        admitted_handed_off = False

        try:
            max_bytes = int(os.environ.get("ANPR_MAX_BYTES", str(MAX_UPLOAD_BYTES)))
            timeout_s = float(os.environ.get("ANPR_TIMEOUT_SECONDS", str(INFERENCE_TIMEOUT_S)))

            # 1. Bound raw input stream in RAM and validate magic bytes + dimensions BEFORE taking a worker slot.
            payload = await _read_bounded_raw_body(request, max_bytes=max_bytes, read_timeout_s=timeout_s)
            rgb = decode_validated_image(payload, max_bytes=max_bytes)

            # 2. Acquire worker slot; transfer release ownership of both sem permit and admission count to worker_task.
            sem: asyncio.Semaphore = state["semaphore"]
            await _acquire_slot(sem, timeout_s=timeout_s)

            async def _run_holding_slot() -> dict[str, Any]:
                try:
                    return await asyncio.to_thread(eng.read_image, rgb)
                finally:
                    state["admitted"] -= 1
                    sem.release()

            worker_task = asyncio.create_task(_run_holding_slot())
            admitted_handed_off = True
            state["inflight_tasks"].add(worker_task)
            worker_task.add_done_callback(state["inflight_tasks"].discard)

            try:
                result = await asyncio.wait_for(asyncio.shield(worker_task), timeout=timeout_s)
            except asyncio.TimeoutError as exc:
                raise HTTPException(status_code=504, detail="Quá thời gian xử lý nhận diện biển số.") from exc

            return JSONResponse(status_code=200, content=result)
        finally:
            if not admitted_handed_off:
                state["admitted"] -= 1

    @app.post("/v1/slots/confirm")
    async def confirm_slots(request: Request) -> JSONResponse:
        eng: AnprEngine | None = state["engine"]
        if eng is None:
            raise HTTPException(status_code=503, detail="Dịch vụ ANPR chưa sẵn sàng.")

        if state["admitted"] >= state["max_admitted"]:
            raise HTTPException(status_code=503, detail="Hàng đợi ANPR đã đầy, vui lòng thử lại sau.")
        state["admitted"] += 1
        admitted_handed_off = False

        try:
            max_bytes = int(os.environ.get("ANPR_MAX_BYTES", str(MAX_UPLOAD_BYTES)))
            timeout_s = float(os.environ.get("ANPR_TIMEOUT_SECONDS", str(INFERENCE_TIMEOUT_S)))
            # Hard cap on total JSON request size (default 12 MB) — never allow 4MB x 10 = 40+MB unguarded.
            max_json_bytes = int(os.environ.get("ANPR_MAX_SLOTS_JSON_BYTES", str(12 * 1024 * 1024)))
            cl = request.headers.get("content-length")
            if cl is not None and cl.strip().isdigit() and int(cl.strip()) > max_json_bytes:
                raise HTTPException(status_code=413, detail="Tổng dung lượng payload khung hình vượt giới hạn.")

            raw_chunks: list[bytes] = []
            total = 0
            async for chunk in request.stream():
                if not chunk:
                    continue
                total += len(chunk)
                if total > max_json_bytes:
                    raise HTTPException(status_code=413, detail="Tổng dung lượng payload khung hình vượt giới hạn.")
                raw_chunks.append(chunk)

            import json
            try:
                body = json.loads(b"".join(raw_chunks).decode("utf-8"))
            except Exception as exc:
                raise HTTPException(status_code=400, detail="Dữ liệu JSON không hợp lệ.") from exc

            if not isinstance(body, dict):
                raise HTTPException(status_code=400, detail="Dữ liệu JSON phải là object.")

            raw_frames = body.get("frames_b64")
            raw_rois = body.get("rois")
            if not isinstance(raw_frames, list) or not (1 <= len(raw_frames) <= 10):
                raise HTTPException(status_code=400, detail="Cần từ 1 đến 10 khung hình (frames_b64).")
            if not isinstance(raw_rois, list) or not (1 <= len(raw_rois) <= 24):
                raise HTTPException(status_code=400, detail="Cần từ 1 đến 24 vùng ROI (rois).")

            # Server-enforced floor: client cannot lower min_stable_frames below 3
            from .slot_monitor import MIN_STABLE_FRAMES_FLOOR
            min_stable = max(MIN_STABLE_FRAMES_FLOOR, min(10, int(body.get("min_stable_frames", MIN_STABLE_FRAMES_FLOOR))))
            min_conf = max(0.50, min(1.0, float(body.get("min_confidence", 0.55))))
            raw_timestamps = body.get("frame_timestamps_ms")
            frame_timestamps_ms: list[int] | None = None
            if raw_timestamps is not None:
                if not isinstance(raw_timestamps, list) or len(raw_timestamps) != len(raw_frames):
                    raise HTTPException(status_code=400, detail="frame_timestamps_ms phải khớp số lượng khung hình.")
                frame_timestamps_ms = [int(t) for t in raw_timestamps]

            validated_rois: list[dict[str, Any]] = []
            for item in raw_rois:
                if not isinstance(item, dict):
                    raise HTTPException(status_code=400, detail="Phần tử ROI không hợp lệ.")
                rx = float(item.get("x", -1))
                ry = float(item.get("y", -1))
                rw = float(item.get("width", -1))
                rh = float(item.get("height", -1))
                if not (0.0 <= rx < 1.0 and 0.0 <= ry < 1.0 and 0.0 < rw <= 1.0 and 0.0 < rh <= 1.0 and rx + rw <= 1.001 and ry + rh <= 1.001):
                    raise HTTPException(status_code=400, detail="Tọa độ ROI phải chuẩn hóa trong [0..1].")
                validated_rois.append({
                    "slot_id": item.get("slot_id"),
                    "slot_code": str(item.get("slot_code", "")).strip(),
                    "x": rx,
                    "y": ry,
                    "width": rw,
                    "height": rh,
                })

            frames: list[np.ndarray] = []
            frame_hashes: list[str] = []
            try:
                for raw_b64 in raw_frames:
                    if not isinstance(raw_b64, str) or not raw_b64.strip():
                        raise HTTPException(status_code=400, detail="Khung hình base64 trống.")
                    rgb, digest = decode_b64_frame(raw_b64, decode_validated_image, max_bytes=max_bytes)
                    frames.append(rgb)
                    frame_hashes.append(digest)
            except ValueError as exc:
                raise HTTPException(status_code=400, detail=str(exc)) from exc

            sem: asyncio.Semaphore = state["semaphore"]
            await _acquire_slot(sem, timeout_s=timeout_s)

            async def _run_slots_holding_slot() -> dict[str, Any]:
                try:
                    return await asyncio.to_thread(
                        confirm_slots_multiframe,
                        eng,
                        frames,
                        validated_rois,
                        min_stable,
                        min_conf,
                        frame_hashes=frame_hashes,
                        frame_timestamps_ms=frame_timestamps_ms,
                    )
                finally:
                    state["admitted"] -= 1
                    sem.release()

            worker_task = asyncio.create_task(_run_slots_holding_slot())
            admitted_handed_off = True
            state["inflight_tasks"].add(worker_task)
            worker_task.add_done_callback(state["inflight_tasks"].discard)

            try:
                result = await asyncio.wait_for(asyncio.shield(worker_task), timeout=SLOT_INFERENCE_TIMEOUT_S)
            except asyncio.TimeoutError as exc:
                raise HTTPException(status_code=504, detail="Quá thời gian xử lý xác nhận ô đỗ.") from exc

            return JSONResponse(status_code=200, content=result)
        finally:
            if not admitted_handed_off:
                state["admitted"] -= 1

    return app


app = create_app()


def main() -> None:
    import uvicorn

    host = os.environ.get("ANPR_HOST", "127.0.0.1").strip()
    allow_remote = os.environ.get("ANPR_ALLOW_REMOTE", "false").strip().lower() == "true"
    if host not in ("127.0.0.1", "localhost", "::1") and not allow_remote:
        raise RuntimeError(f"Chỉ cho phép bind loopback (127.0.0.1/localhost), từ chối host '{host}'.")
    port = int(os.environ.get("ANPR_PORT", "8001"))
    uvicorn.run("anpr_service.app:app", host=host, port=port, log_level="warning")


if __name__ == "__main__":
    main()
