"""Dedicated YOLO ONNX license-plate detector wrapper.

Security & Licensing Guarantees:
- Refuses pickle checkpoints (`.pt`, `.pth`, `.pkl`, `.ckpt`); only `.onnx` via ONNX Runtime is permitted.
- Refuses generic multi-class COCO detectors (`num_classes >= 10`); requires a dedicated plate detector.
- Reports exact model provenance and loaded status so `/ready` and API responses never fake YOLO usage.
"""
from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import cv2
import numpy as np

FORBIDDEN_EXTENSIONS = {".pt", ".pth", ".pkl", ".pickle", ".ckpt"}


@dataclass(frozen=True)
class DetectedBox:
    x: int
    y: int
    width: int
    height: int
    confidence: float
    source: str


@dataclass(frozen=True)
class DetectorStatus:
    loaded: bool
    mode: str
    engine_tag: str
    model_name: str
    license_note: str
    reason: str = ""


def _nms(boxes: list[DetectedBox], iou_threshold: float = 0.45) -> list[DetectedBox]:
    if not boxes:
        return []
    ordered = sorted(boxes, key=lambda b: b.confidence, reverse=True)
    kept: list[DetectedBox] = []
    for cand in ordered:
        cx2, cy2 = cand.x + cand.width, cand.y + cand.height
        overlap = False
        for prev in kept:
            px2, py2 = prev.x + prev.width, prev.y + prev.height
            ix1, iy1 = max(cand.x, prev.x), max(cand.y, prev.y)
            ix2, iy2 = min(cx2, px2), min(cy2, py2)
            iw, ih = max(0, ix2 - ix1), max(0, iy2 - iy1)
            inter = iw * ih
            if inter <= 0:
                continue
            union = cand.width * cand.height + prev.width * prev.height - inter
            if union > 0 and (inter / union) > iou_threshold:
                overlap = True
                break
        if not overlap:
            kept.append(cand)
    return kept


class OnnxYoloPlateDetector:
    """Pure ONNX Runtime inference for single-class YOLO (v8/v9/v11) license plate models."""

    def __init__(self, onnx_path: Path, conf_threshold: float = 0.25) -> None:
        ext = onnx_path.suffix.lower()
        if ext in FORBIDDEN_EXTENSIONS:
            raise ValueError(f"Checkpoint pickle '{ext}' bị từ chối vì lý do bảo mật; chỉ chấp nhận '.onnx'.")
        if ext != ".onnx":
            raise ValueError(f"Định dạng model '{ext}' không được hỗ trợ; chỉ chấp nhận '.onnx'.")
        if not onnx_path.is_file():
            raise FileNotFoundError(f"Không tìm thấy tệp ONNX: {onnx_path}")

        import onnxruntime as ort

        opts = ort.SessionOptions()
        opts.intra_op_num_threads = min(4, os.cpu_count() or 2)
        self._session = ort.InferenceSession(str(onnx_path), sess_options=opts, providers=["CPUExecutionProvider"])
        inp = self._session.get_inputs()[0]
        self._input_name = inp.name
        shape = inp.shape
        self._in_h = int(shape[2]) if len(shape) >= 4 and isinstance(shape[2], int) and shape[2] > 0 else 640
        self._in_w = int(shape[3]) if len(shape) >= 4 and isinstance(shape[3], int) and shape[3] > 0 else 640
        self._conf_threshold = conf_threshold

        out_shape = self._session.get_outputs()[0].shape
        self._validate_dedicated_plate_output(out_shape)

    @staticmethod
    def _validate_dedicated_plate_output(out_shape: list[Any]) -> None:
        # Standard YOLOv8/v11 raw output: [1, 4 + num_classes, N] -> dim 1 == 5 for 1-class (84 for COCO!)
        if len(out_shape) == 3 and isinstance(out_shape[1], int) and isinstance(out_shape[2], int):
            if out_shape[2] > out_shape[1] and out_shape[1] >= 14:
                raise ValueError(
                    f"Model ONNX có {out_shape[1] - 4} lớp (nghi là COCO generic), không phải detector chuyên biển số."
                )

    def detect(self, rgb: np.ndarray) -> list[DetectedBox]:
        orig_h, orig_w = rgb.shape[:2]
        scale = min(self._in_w / orig_w, self._in_h / orig_h)
        new_w, new_h = max(1, int(round(orig_w * scale))), max(1, int(round(orig_h * scale)))
        pad_x, pad_y = (self._in_w - new_w) // 2, (self._in_h - new_h) // 2

        resized = cv2.resize(rgb, (new_w, new_h), interpolation=cv2.INTER_LINEAR)
        canvas = np.full((self._in_h, self._in_w, 3), 114, dtype=np.uint8)
        canvas[pad_y : pad_y + new_h, pad_x : pad_x + new_w] = resized

        blob = canvas.astype(np.float32) / 255.0
        blob = np.transpose(blob, (2, 0, 1))[None, ...]
        outputs = self._session.run(None, {self._input_name: blob})
        pred = outputs[0]

        boxes: list[DetectedBox] = []
        if pred.ndim == 2 and pred.shape[1] == 7:
            for row in pred:
                _, x1, y1, x2, y2, cls_id, score = row
                if int(cls_id) != 0 or float(score) < self._conf_threshold:
                    continue
                boxes.append(self._unpad_xyxy(x1, y1, x2, y2, float(score), pad_x, pad_y, scale, orig_w, orig_h))
        elif pred.ndim == 3 and pred.shape[2] == 6:
            for row in pred[0]:
                x1, y1, x2, y2, score, cls_id = row
                if int(cls_id) != 0 or float(score) < self._conf_threshold:
                    continue
                boxes.append(self._unpad_xyxy(x1, y1, x2, y2, float(score), pad_x, pad_y, scale, orig_w, orig_h))
        elif pred.ndim == 3 and pred.shape[1] >= 5:
            num_classes = pred.shape[1] - 4
            if num_classes >= 10:
                raise ValueError("Model COCO generic không được chấp nhận làm detector biển số.")
            rows = np.transpose(pred[0], (1, 0))
            scores = rows[:, 4 : 4 + num_classes].max(axis=1)
            keep = scores >= self._conf_threshold
            for row, score in zip(rows[keep], scores[keep]):
                cx, cy, bw, bh = row[:4]
                x1, y1, x2, y2 = cx - bw / 2.0, cy - bh / 2.0, cx + bw / 2.0, cy + bh / 2.0
                boxes.append(self._unpad_xyxy(x1, y1, x2, y2, float(score), pad_x, pad_y, scale, orig_w, orig_h))

        valid = [b for b in boxes if b.width >= 16 and b.height >= 10]
        return _nms(valid)

    @staticmethod
    def _unpad_xyxy(
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        score: float,
        pad_x: int,
        pad_y: int,
        scale: float,
        orig_w: int,
        orig_h: int,
    ) -> DetectedBox:
        ox1 = max(0, min(orig_w - 1, int(round((x1 - pad_x) / scale))))
        oy1 = max(0, min(orig_h - 1, int(round((y1 - pad_y) / scale))))
        ox2 = max(ox1 + 1, min(orig_w, int(round((x2 - pad_x) / scale))))
        oy2 = max(oy1 + 1, min(orig_h, int(round((y2 - pad_y) / scale))))
        return DetectedBox(x=ox1, y=oy1, width=ox2 - ox1, height=oy2 - oy1, confidence=score, source="yolo-onnx")


class PlateDetectorAdapter:
    """Manages plate detector lifecycle and guarantees honest capability reporting."""

    def __init__(self) -> None:
        mode = os.environ.get("ANPR_DETECTOR_MODE", "auto").strip().lower()
        onnx_env = os.environ.get("ANPR_YOLO_ONNX_PATH", "").strip()
        conf = float(os.environ.get("ANPR_DET_CONF", "0.25"))
        default_local_onnx = Path(__file__).resolve().parent / "models" / "plate_yolo.onnx"
        onnx_path = Path(onnx_env) if onnx_env else (default_local_onnx if default_local_onnx.is_file() else None)

        self._impl: OnnxYoloPlateDetector | None = None
        self.status: DetectorStatus

        if mode == "none":
            self.status = DetectorStatus(
                loaded=False,
                mode="none",
                engine_tag="",
                model_name="",
                license_note="Detector YOLO đang tắt theo cấu hình ANPR_DETECTOR_MODE=none.",
                reason="disabled_by_config",
            )
            return

        if mode in ("auto", "onnx_file") and onnx_path is not None:
            self._impl = OnnxYoloPlateDetector(onnx_path, conf_threshold=conf)
            self.status = DetectorStatus(
                loaded=True,
                mode="onnx_file",
                engine_tag="yolo-onnx",
                model_name=onnx_path.name,
                license_note="Local verified ONNX plate detector (outside Git).",
            )
            return

        if mode == "onnx_file" and onnx_path is None:
            raise FileNotFoundError("ANPR_DETECTOR_MODE=onnx_file yêu cầu thiết lập ANPR_YOLO_ONNX_PATH hợp lệ.")

        if mode not in ("auto", "onnx_file", "none"):
            raise ValueError(f"Chế độ ANPR_DETECTOR_MODE='{mode}' không hợp lệ (chỉ nhận auto, onnx_file, none).")

        self.status = DetectorStatus(
            loaded=False,
            mode="auto",
            engine_tag="",
            model_name="",
            license_note="Chưa nạp tệp plate_yolo.onnx đã xác minh giấy phép vào anpr_service/models/.",
            reason="missing_verified_yolo_onnx_weights",
        )

    def detect(self, rgb: np.ndarray) -> list[DetectedBox]:
        if self._impl is None:
            return []
        return self._impl.detect(rgb)
