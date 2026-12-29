"""Multi-frame normalized ROI slot plate confirmation helper (stateless, reuses loaded AnprEngine).

Safety invariants (D08 hardening):
- Server enforces a hard floor `MIN_STABLE_FRAMES_FLOOR = 3` (clients cannot lower it to 1 or 2).
- ONLY the *trailing* consecutive frames ending at the last frame of the batch can confirm `stable`.
  Any trailing `none`, `multiple`, plate change, or low-confidence frame rejects auto-assignment
  (e.g. `[A, A, A, none]`, `[A, A, A, B]`, `[A, A, A, multiple]` MUST NOT return `stable`).
- Requires valid plate bounding box stability inside the ROI across the trailing run
  (rejects moving/passing cars whose bbox center drifts beyond `MAX_BBOX_DRIFT_RATIO`).
- Detects exact duplicate/replayed frames inside the trailing run via SHA-256 pixel/raw digest
  so uploading copies of a single still image cannot fake multi-frame confirmation.
- Explicitly tags `source_mode = "upload_replay"` when fed uploaded frames/clips.
"""
from __future__ import annotations

import base64
import hashlib
import time
from typing import Any

import numpy as np

MIN_STABLE_FRAMES_FLOOR = 3
DEFAULT_MIN_CONFIDENCE = 0.55
MAX_BBOX_DRIFT_RATIO = 0.12


def _crop_normalized_roi(
    rgb: np.ndarray,
    x: float,
    y: float,
    width: float,
    height: float,
) -> np.ndarray | None:
    h, w = rgb.shape[:2]
    if h < 16 or w < 16:
        return None
    x0 = max(0, min(w - 1, int(round(x * w))))
    y0 = max(0, min(h - 1, int(round(y * h))))
    x1 = max(x0 + 1, min(w, int(round((x + width) * w))))
    y1 = max(y0 + 1, min(h, int(round((y + height) * h))))
    if (x1 - x0) < 16 or (y1 - y0) < 12:
        return None
    return np.ascontiguousarray(rgb[y0:y1, x0:x1])


def decode_b64_frame(raw_b64: str, decode_fn, max_bytes: int) -> tuple[np.ndarray, str]:
    payload_str = raw_b64.strip()
    if payload_str.startswith("data:") and "," in payload_str:
        payload_str = payload_str.split(",", 1)[1].strip()
    try:
        raw = base64.b64decode(payload_str, validate=True)
    except Exception as exc:
        raise ValueError("Khung hình base64 không hợp lệ.") from exc
    digest = hashlib.sha256(raw).hexdigest()
    return decode_fn(raw, max_bytes=max_bytes), digest


def _extract_primary_bbox_center(out: dict[str, Any], crop_w: int, crop_h: int) -> tuple[float, float] | None:
    boxes = out.get("boxes")
    if not isinstance(boxes, list) or not boxes:
        return None
    primary = boxes[0]
    if not isinstance(primary, dict):
        return None
    bx = primary.get("x")
    by = primary.get("y")
    bw = primary.get("width")
    bh = primary.get("height")
    if not all(isinstance(v, (int, float)) for v in (bx, by, bw, bh)):
        return None
    if bw <= 0 or bh <= 0 or crop_w <= 0 or crop_h <= 0:
        return None
    cx = (float(bx) + float(bw) / 2.0) / float(crop_w)
    cy = (float(by) + float(bh) / 2.0) / float(crop_h)
    return (cx, cy)


def _max_center_drift(centers: list[tuple[float, float]]) -> float:
    if len(centers) < 2:
        return 0.0
    max_dist = 0.0
    for i in range(1, len(centers)):
        dx = centers[i][0] - centers[0][0]
        dy = centers[i][1] - centers[0][1]
        dist = (dx * dx + dy * dy) ** 0.5
        if dist > max_dist:
            max_dist = dist
    return max_dist


def confirm_slots_multiframe(
    engine: Any,
    frames: list[np.ndarray],
    rois: list[dict[str, Any]],
    min_stable_frames: int = MIN_STABLE_FRAMES_FLOOR,
    min_confidence: float = DEFAULT_MIN_CONFIDENCE,
    max_bbox_drift: float = MAX_BBOX_DRIFT_RATIO,
    source_mode: str = "upload_replay",
    frame_hashes: list[str] | None = None,
    frame_timestamps_ms: list[int] | None = None,
) -> dict[str, Any]:
    started = time.perf_counter()
    required_frames = max(MIN_STABLE_FRAMES_FLOOR, int(min_stable_frames))
    min_conf = max(0.1, min(1.0, float(min_confidence)))
    results: list[dict[str, Any]] = []
    engine_name = "paddleocr"

    # Precompute pixel hashes when caller does not supply raw byte hashes
    if frame_hashes is None or len(frame_hashes) != len(frames):
        effective_hashes = [hashlib.sha256(np.ascontiguousarray(f).tobytes()).hexdigest() for f in frames]
    else:
        effective_hashes = list(frame_hashes)

    # Check strictly increasing timestamps if provided
    timestamps_valid = True
    if frame_timestamps_ms is not None:
        if len(frame_timestamps_ms) != len(frames):
            timestamps_valid = False
        else:
            for i in range(1, len(frame_timestamps_ms)):
                if frame_timestamps_ms[i] <= frame_timestamps_ms[i - 1]:
                    timestamps_valid = False
                    break

    for roi in rois:
        slot_code = str(roi.get("slot_code", "")).strip()
        slot_id = roi.get("slot_id")
        rx = float(roi.get("x", 0.0))
        ry = float(roi.get("y", 0.0))
        rw = float(roi.get("width", 0.0))
        rh = float(roi.get("height", 0.0))

        frame_reads: list[dict[str, Any]] = []
        roi_hashes: list[str] = []

        for idx, frame in enumerate(frames):
            crop = _crop_normalized_roi(frame, rx, ry, rw, rh)
            if crop is None:
                frame_reads.append({
                    "frame": idx,
                    "status": "invalid_roi",
                    "plate": "",
                    "confidence": 0.0,
                    "bbox_center": None,
                })
                roi_hashes.append("")
                continue

            roi_hashes.append(hashlib.sha256(crop.tobytes()).hexdigest())
            ch, cw = crop.shape[:2]
            out = engine.read_image(crop)
            engine_name = str(out.get("engine") or engine_name)
            status = str(out.get("status") or "none")
            plate = str(out.get("plate") or "").strip().upper()
            raw_conf = out.get("ocr_confidence")
            if raw_conf is None:
                raw_conf = (out.get("confidence") or 0.0) / 100.0
            conf = max(0.0, min(1.0, float(raw_conf)))
            center = _extract_primary_bbox_center(out, cw, ch)

            frame_reads.append({
                "frame": idx,
                "status": status,
                "plate": plate,
                "confidence": round(conf, 4),
                "bbox_center": [round(center[0], 4), round(center[1], 4)] if center else None,
            })

        # Evaluate STRICTLY the trailing consecutive run ending at the final frame.
        last_read = frame_reads[-1] if frame_reads else None
        trailing_plate = ""
        trailing_len = 0
        trailing_conf_sum = 0.0
        trailing_centers: list[tuple[float, float]] = []
        trailing_indices: list[int] = []

        if last_read and last_read["status"] == "ok" and last_read["plate"] and last_read["confidence"] >= min_conf:
            trailing_plate = last_read["plate"]
            for i in range(len(frame_reads) - 1, -1, -1):
                r = frame_reads[i]
                if r["status"] == "ok" and r["plate"] == trailing_plate and r["confidence"] >= min_conf:
                    trailing_len += 1
                    trailing_conf_sum += r["confidence"]
                    trailing_indices.append(i)
                    if r["bbox_center"] is not None:
                        trailing_centers.append((r["bbox_center"][0], r["bbox_center"][1]))
                else:
                    break

        avg_conf = (trailing_conf_sum / trailing_len) if trailing_len > 0 else 0.0
        drift = _max_center_drift(trailing_centers)

        # Replay duplicate check on the trailing window
        tail_frame_hashes = [effective_hashes[i] for i in trailing_indices]
        tail_roi_hashes = [roi_hashes[i] for i in trailing_indices]
        has_exact_replay = (
            len(trailing_indices) >= 2
            and (
                len(set(tail_frame_hashes)) < len(tail_frame_hashes)
                or len(set(tail_roi_hashes)) < len(tail_roi_hashes)
            )
        )

        # Classify strictly — NO historical best_run fallback!
        any_multiple_in_window = any(r["status"] == "multiple" for r in frame_reads[-required_frames:]) if frame_reads else False
        any_low_conf = any(r["status"] in ("low_confidence", "ok") and r["plate"] and r["confidence"] < min_conf for r in frame_reads)

        if not last_read or last_read["status"] == "invalid_roi":
            slot_status = "invalid_roi"
            out_plate = ""
        elif last_read["status"] == "multiple" or any_multiple_in_window and trailing_len < required_frames:
            slot_status = "multiple"
            out_plate = ""
        elif last_read["status"] == "none":
            slot_status = "empty"
            out_plate = ""
        elif trailing_len == 0:
            slot_status = "low_confidence" if any_low_conf else "empty"
            out_plate = ""
        elif not timestamps_valid:
            slot_status = "invalid_timestamps"
            out_plate = trailing_plate
        elif trailing_len < required_frames:
            slot_status = "unstable"
            out_plate = trailing_plate
        elif has_exact_replay:
            slot_status = "replay_duplicate"
            out_plate = trailing_plate
        elif len(trailing_centers) < trailing_len:
            slot_status = "no_bbox"
            out_plate = trailing_plate
        elif drift > max_bbox_drift:
            slot_status = "unstable_motion"
            out_plate = trailing_plate
        else:
            slot_status = "stable"
            out_plate = trailing_plate

        results.append({
            "slot_id": slot_id,
            "slot_code": slot_code,
            "status": slot_status,
            "plate": out_plate,
            "confidence": round(avg_conf, 4),
            "stable_frames": trailing_len,
            "evidence_frame_index": (len(frame_reads) - 1) if slot_status == "stable" else -1,
            "frames_checked": len(frames),
            "bbox_drift": round(drift, 4),
            "frame_reads": frame_reads,
        })

    # Cross-ROI duplicate check: same plate cannot be auto-assigned to 2 ROIs simultaneously
    stable_plate_indices: dict[str, list[int]] = {}
    for idx, item in enumerate(results):
        if item["status"] == "stable" and item["plate"]:
            stable_plate_indices.setdefault(item["plate"], []).append(idx)
    for plate, idxs in stable_plate_indices.items():
        if len(idxs) >= 2:
            for idx in idxs:
                results[idx]["status"] = "duplicate_across_rois"

    latency_ms = round((time.perf_counter() - started) * 1000.0, 2)
    return {
        "engine": engine_name,
        "source_mode": source_mode,
        "frames_count": len(frames),
        "min_stable_frames": required_frames,
        "min_confidence": min_conf,
        "max_bbox_drift": max_bbox_drift,
        "latency_ms": latency_ms,
        "slots": results,
    }
