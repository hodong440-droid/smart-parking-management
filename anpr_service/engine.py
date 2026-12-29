"""Two-stage ANPR inference engine: Dedicated YOLO ONNX Plate Detector + PaddleOCR."""
from __future__ import annotations

import os
import threading
import time
from dataclasses import dataclass
from typing import Any

# Disable redundant remote host connectivity probe inside Paddle/PaddleX once models are cached.
os.environ.setdefault("PADDLE_PDX_DISABLE_MODEL_SOURCE_CHECK", "True")

import cv2
import numpy as np

from .detector import DetectedBox, PlateDetectorAdapter
from .plate_vn import normalize_plate, normalize_stacked_plate


@dataclass(frozen=True)
class PlateCandidate:
    x: int
    y: int
    width: int
    height: int
    plate: str
    raw_text: str
    corrected: bool
    det_confidence: float
    ocr_confidence: float
    source: str


def _iou(a: PlateCandidate, b: PlateCandidate) -> float:
    ax2, ay2 = a.x + a.width, a.y + a.height
    bx2, by2 = b.x + b.width, b.y + b.height
    ix1, iy1 = max(a.x, b.x), max(a.y, b.y)
    ix2, iy2 = min(ax2, bx2), min(ay2, by2)
    inter = max(0, ix2 - ix1) * max(0, iy2 - iy1)
    if inter <= 0:
        return 0.0
    union = a.width * a.height + b.width * b.height - inter
    return inter / union if union > 0 else 0.0


def _dedupe_candidates(cands: list[PlateCandidate]) -> list[PlateCandidate]:
    ordered = sorted(cands, key=lambda c: (c.ocr_confidence, c.det_confidence), reverse=True)
    kept: list[PlateCandidate] = []
    for c in ordered:
        if any(_iou(c, k) > 0.45 or (c.plate == k.plate and _iou(c, k) > 0.15) for k in kept):
            continue
        kept.append(c)
    return kept


def _poly_to_rect(poly: list[list[float]], img_w: int, img_h: int) -> tuple[int, int, int, int]:
    xs = [float(p[0]) for p in poly]
    ys = [float(p[1]) for p in poly]
    x1 = max(0, min(img_w - 1, int(round(min(xs)))))
    y1 = max(0, min(img_h - 1, int(round(min(ys)))))
    x2 = max(x1 + 1, min(img_w, int(round(max(xs)))))
    y2 = max(y1 + 1, min(img_h, int(round(max(ys)))))
    return x1, y1, x2 - x1, y2 - y1


def _sharpen_and_enhance(rgb: np.ndarray) -> np.ndarray:
    gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
    clahe = cv2.createCLAHE(clipLimit=2.2, tileGridSize=(8, 8))
    eq = clahe.apply(gray)
    blur = cv2.GaussianBlur(eq, (0, 0), sigmaX=1.6)
    sharp = cv2.addWeighted(eq, 1.85, blur, -0.85, 0)
    return cv2.cvtColor(sharp, cv2.COLOR_GRAY2RGB)


class AnprEngine:
    """Thread-safe stateless ANPR engine combining YOLO ONNX detector (when loaded) and PaddleOCR."""

    def __init__(self) -> None:
        self.min_ocr_conf = float(os.environ.get("ANPR_MIN_OCR_CONF", "0.55"))
        use_gpu = os.environ.get("ANPR_USE_GPU", "false").strip().lower() == "true"
        self._lock = threading.Lock()
        self.detector = PlateDetectorAdapter()

        from paddleocr import PaddleOCR

        self._ocr = PaddleOCR(
            use_angle_cls=True,
            lang="en",
            use_gpu=use_gpu,
            show_log=False,
        )
        self.ocr_ready = True

    def readiness(self) -> dict[str, Any]:
        ds = self.detector.status
        active_engine = f"{ds.engine_tag}+paddleocr" if ds.loaded else "paddleocr"
        return {
            "ready": self.ocr_ready,
            "engine": active_engine,
            "detector": {
                "loaded": ds.loaded,
                "mode": ds.mode,
                "model": ds.model_name,
                "license_note": ds.license_note,
                "reason": ds.reason,
            },
            "ocr": {
                "loaded": self.ocr_ready,
                "library": "paddleocr",
                "license": "Apache-2.0",
                "min_confidence": self.min_ocr_conf,
            },
        }

    def _run_paddle(self, rgb: np.ndarray, det: bool = True, rec: bool = True, cls: bool = True) -> list[Any]:
        bgr = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
        with self._lock:
            res = self._ocr.ocr(bgr, det=det, rec=rec, cls=cls)
        if not res:
            return []
        first = res[0]
        return first if first else []

    def _read_crop(self, rgb: np.ndarray, box: DetectedBox) -> tuple[PlateCandidate | None, PlateCandidate | None]:
        """Run PaddleOCR inside a YOLO-detected plate bounding box.
        Returns (accepted_candidate, low_conf_candidate).
        """
        img_h, img_w = rgb.shape[:2]
        pad_x = max(4, int(round(box.width * 0.08)))
        pad_y = max(4, int(round(box.height * 0.10)))
        x1 = max(0, box.x - pad_x)
        y1 = max(0, box.y - pad_y)
        x2 = min(img_w, box.x + box.width + pad_x)
        y2 = min(img_h, box.y + box.height + pad_y)
        crop = rgb[y1:y2, x1:x2]
        if crop.size == 0:
            return None, None

        ch, cw = crop.shape[:2]
        if ch < 64:
            scale = 64.0 / max(1, ch)
            crop = cv2.resize(crop, (int(round(cw * scale)), 64), interpolation=cv2.INTER_CUBIC)

        lines = self._run_paddle(crop, det=True, rec=True, cls=True)
        parsed_lines: list[tuple[float, float, str, float]] = []
        for item in lines:
            if not item or len(item) < 2:
                continue
            poly, (txt, score) = item[0], item[1]
            if not txt:
                continue
            cy = sum(float(p[1]) for p in poly) / 4.0
            cx = sum(float(p[0]) for p in poly) / 4.0
            parsed_lines.append((cy, cx, str(txt), float(score)))

        if not parsed_lines:
            rec_only = self._run_paddle(crop, det=False, rec=True, cls=True)
            for item in rec_only:
                if isinstance(item, (list, tuple)) and len(item) == 2 and item[0]:
                    parsed_lines.append((0.0, 0.0, str(item[0]), float(item[1])))

        if not parsed_lines:
            return None, None

        parsed_lines.sort(key=lambda t: (t[0], t[1]))
        merged_text = " ".join(t[2] for t in parsed_lines)
        mean_conf = sum(t[3] for t in parsed_lines) / len(parsed_lines)

        stacked = len(parsed_lines) == 2 and abs(parsed_lines[1][0] - parsed_lines[0][0]) >= 0.15 * crop.shape[0]
        match = (normalize_stacked_plate(parsed_lines[0][2], parsed_lines[1][2])
                 if stacked else normalize_plate(merged_text))
        if match is None and len(parsed_lines) > 1:
            for _, _, single_txt, single_conf in parsed_lines:
                m = normalize_plate(single_txt)
                if m is not None:
                    match = m
                    mean_conf = single_conf
                    break

        if match is None:
            return None, None

        cand = PlateCandidate(
            x=box.x,
            y=box.y,
            width=box.width,
            height=box.height,
            plate=match.plate,
            raw_text=match.raw_text,
            corrected=match.corrected,
            det_confidence=box.confidence,
            ocr_confidence=mean_conf,
            source=box.source,
        )
        if mean_conf < self.min_ocr_conf:
            return None, cand
        return cand, None

    def _extract_from_full_frame(
        self, rgb: np.ndarray
    ) -> tuple[list[PlateCandidate], list[PlateCandidate]]:
        """Run PaddleOCR DBNet + SVTR across the frame and cluster 1-line and 2-line plates."""
        img_h, img_w = rgb.shape[:2]
        raw_items = self._run_paddle(rgb, det=True, rec=True, cls=True)

        entries: list[dict[str, Any]] = []
        for item in raw_items:
            if not item or len(item) < 2:
                continue
            poly, (txt, score) = item[0], item[1]
            if not txt:
                continue
            x, y, w, h = _poly_to_rect(poly, img_w, img_h)
            entries.append(
                {
                    "x": x,
                    "y": y,
                    "w": w,
                    "h": h,
                    "cx": x + w / 2.0,
                    "cy": y + h / 2.0,
                    "text": str(txt),
                    "score": float(score),
                }
            )

        accepted: list[PlateCandidate] = []
        low_conf: list[PlateCandidate] = []
        used: set[int] = set()

        # 1. Direct single-line plate matches
        for idx, e in enumerate(entries):
            match = normalize_plate(e["text"])
            if match is None:
                continue
            used.add(idx)
            pad_x, pad_y = max(2, int(e["w"] * 0.04)), max(2, int(e["h"] * 0.08))
            bx = max(0, e["x"] - pad_x)
            by = max(0, e["y"] - pad_y)
            bw = min(img_w - bx, e["w"] + 2 * pad_x)
            bh = min(img_h - by, e["h"] + 2 * pad_y)
            cand = PlateCandidate(
                x=bx,
                y=by,
                width=bw,
                height=bh,
                plate=match.plate,
                raw_text=match.raw_text,
                corrected=match.corrected,
                det_confidence=e["score"],
                ocr_confidence=e["score"],
                source="paddle-det",
            )
            if e["score"] >= self.min_ocr_conf:
                accepted.append(cand)
            else:
                low_conf.append(cand)

        # 2. Vertically stacked two-line plate pairs (e.g. '30A' above '678.90')
        remaining = [i for i in range(len(entries)) if i not in used]
        remaining.sort(key=lambda i: entries[i]["cy"])
        for pos, i in enumerate(remaining):
            if i in used:
                continue
            top = entries[i]
            for j in remaining[pos + 1 :]:
                if j in used:
                    continue
                bot = entries[j]
                max_w = max(top["w"], bot["w"])
                max_h = max(top["h"], bot["h"])
                v_gap = bot["y"] - (top["y"] + top["h"])
                if abs(top["cx"] - bot["cx"]) > 0.95 * max_w:
                    continue
                if v_gap < -0.5 * max_h or v_gap > 1.85 * max_h:
                    continue
                match = normalize_stacked_plate(top["text"], bot["text"])
                if match is None:
                    continue
                used.add(i)
                used.add(j)
                x1 = max(0, min(top["x"], bot["x"]) - 4)
                y1 = max(0, min(top["y"], bot["y"]) - 4)
                x2 = min(img_w, max(top["x"] + top["w"], bot["x"] + bot["w"]) + 4)
                y2 = min(img_h, max(top["y"] + top["h"], bot["y"] + bot["h"]) + 4)
                mean_score = (top["score"] + bot["score"]) / 2.0
                cand = PlateCandidate(
                    x=x1,
                    y=y1,
                    width=max(1, x2 - x1),
                    height=max(1, y2 - y1),
                    plate=match.plate,
                    raw_text=match.raw_text,
                    corrected=match.corrected,
                    det_confidence=mean_score,
                    ocr_confidence=mean_score,
                    source="paddle-det",
                )
                if mean_score >= self.min_ocr_conf:
                    accepted.append(cand)
                else:
                    low_conf.append(cand)
                break

        return _dedupe_candidates(accepted), _dedupe_candidates(low_conf)

    def _cropped_blur_fallback(self, enhanced: np.ndarray) -> tuple[list[PlateCandidate], list[PlateCandidate]]:
        """Fallback for pre-cropped blurred plates where DBNet drops low-edge text contours."""
        img_h, img_w = enhanced.shape[:2]
        aspect = img_w / max(1.0, float(img_h))
        if not (1.1 <= aspect <= 6.0 and img_h <= 800):
            return [], []

        texts: list[tuple[str, float]] = []
        if aspect >= 2.2:
            rec = self._run_paddle(enhanced, det=False, rec=True, cls=False)
            for item in rec:
                if isinstance(item, (list, tuple)) and len(item) == 2 and item[0]:
                    texts.append((str(item[0]), float(item[1])))
        else:
            mid = img_h // 2
            top_rec = self._run_paddle(enhanced[:mid, :], det=False, rec=True, cls=False)
            bot_rec = self._run_paddle(enhanced[mid:, :], det=False, rec=True, cls=False)
            if top_rec and bot_rec:
                t_txt, t_sc = top_rec[0]
                b_txt, b_sc = bot_rec[0]
                if t_txt and b_txt and normalize_stacked_plate(str(t_txt), str(b_txt)) is not None:
                    texts.append((f"{t_txt} {b_txt}", (float(t_sc) + float(b_sc)) / 2.0))

        for raw_txt, sc in texts:
            m = normalize_plate(raw_txt)
            if m is not None:
                cand = PlateCandidate(
                    x=4,
                    y=4,
                    width=max(1, img_w - 8),
                    height=max(1, img_h - 8),
                    plate=m.plate,
                    raw_text=m.raw_text,
                    corrected=m.corrected,
                    det_confidence=sc,
                    ocr_confidence=sc,
                    source="paddle-rec",
                )
                if sc >= self.min_ocr_conf:
                    return [cand], []
                return [], [cand]
        return [], []

    def read_image(self, rgb: np.ndarray) -> dict[str, Any]:
        started = time.perf_counter()
        accepted: list[PlateCandidate] = []
        low_conf: list[PlateCandidate] = []
        yolo_boxes: list[DetectedBox] = []

        # Stage 1: Dedicated YOLO ONNX plate detector (when loaded)
        if self.detector.status.loaded:
            yolo_boxes = self.detector.detect(rgb)
            for yb in yolo_boxes:
                acc, low = self._read_crop(rgb, yb)
                if acc is not None:
                    accepted.append(acc)
                elif low is not None:
                    low_conf.append(low)
            accepted = _dedupe_candidates(accepted)
            low_conf = _dedupe_candidates(low_conf)

        # Stage 2: Full-frame PaddleOCR DBNet + SVTR when YOLO is absent or misses pre-cropped/synthetic frames
        if not accepted:
            f_acc, f_low = self._extract_from_full_frame(rgb)
            accepted.extend(f_acc)
            low_conf.extend(f_low)
            accepted = _dedupe_candidates(accepted)
            low_conf = _dedupe_candidates(low_conf)

        # Stage 3: Contrast/sharpen recovery for dim or blurred plates
        if not accepted:
            enhanced = _sharpen_and_enhance(rgb)
            e_acc, e_low = self._extract_from_full_frame(enhanced)
            if not e_acc:
                c_acc, c_low = self._cropped_blur_fallback(enhanced)
                e_acc.extend(c_acc)
                e_low.extend(c_low)
            accepted.extend(e_acc)
            low_conf.extend(e_low)
            accepted = _dedupe_candidates(accepted)
            low_conf = _dedupe_candidates(low_conf)

        latency_ms = round((time.perf_counter() - started) * 1000.0, 1)

        used_yolo = any(c.source.startswith("yolo") for c in (accepted or low_conf)) or (
            bool(yolo_boxes) and self.detector.status.loaded and not accepted and not low_conf
        )
        engine_label = (
            f"{self.detector.status.engine_tag}+paddleocr"
            if (used_yolo and self.detector.status.loaded)
            else "paddleocr"
        )

        def serialize_box(c: PlateCandidate) -> dict[str, Any]:
            return {
                "x": c.x,
                "y": c.y,
                "width": c.width,
                "height": c.height,
                "plate": c.plate,
                "raw_text": c.raw_text,
                "corrected": c.corrected,
                "detect_confidence": round(c.det_confidence, 4),
                "ocr_confidence": round(c.ocr_confidence, 4),
                "source": c.source,
            }

        if len(accepted) >= 2:
            return {
                "status": "multiple",
                "plate": "",
                "raw_text": "",
                "confidence": None,
                "detect_confidence": None,
                "ocr_confidence": None,
                "engine": engine_label,
                "latency_ms": latency_ms,
                "boxes": [serialize_box(c) for c in accepted],
            }

        if len(accepted) == 1:
            win = accepted[0]
            score_100 = max(0, min(100, int(round(win.ocr_confidence * 100))))
            return {
                "status": "ok",
                "plate": win.plate,
                "raw_text": win.raw_text,
                "confidence": score_100,
                "detect_confidence": round(win.det_confidence, 4),
                "ocr_confidence": round(win.ocr_confidence, 4),
                "engine": engine_label,
                "latency_ms": latency_ms,
                "boxes": [serialize_box(win)],
            }

        if low_conf:
            best_low = low_conf[0]
            return {
                "status": "low_confidence",
                "plate": "",
                "raw_text": best_low.raw_text,
                "confidence": max(0, min(100, int(round(best_low.ocr_confidence * 100)))),
                "detect_confidence": round(best_low.det_confidence, 4),
                "ocr_confidence": round(best_low.ocr_confidence, 4),
                "engine": engine_label,
                "latency_ms": latency_ms,
                "boxes": [serialize_box(best_low)],
            }

        # Check if YOLO saw multiple distinct raw plate regions even when text was unreadable
        if len(yolo_boxes) >= 2:
            return {
                "status": "multiple",
                "plate": "",
                "raw_text": "",
                "confidence": None,
                "detect_confidence": None,
                "ocr_confidence": None,
                "engine": engine_label,
                "latency_ms": latency_ms,
                "boxes": [
                    {
                        "x": b.x,
                        "y": b.y,
                        "width": b.width,
                        "height": b.height,
                        "plate": "",
                        "raw_text": "",
                        "corrected": False,
                        "detect_confidence": round(b.confidence, 4),
                        "ocr_confidence": 0.0,
                        "source": b.source,
                    }
                    for b in yolo_boxes
                ],
            }

        return {
            "status": "none",
            "plate": "",
            "raw_text": "",
            "confidence": None,
            "detect_confidence": None,
            "ocr_confidence": None,
            "engine": engine_label,
            "latency_ms": latency_ms,
            "boxes": [],
        }
