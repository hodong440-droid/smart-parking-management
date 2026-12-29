"""Vietnamese automobile license plate validation and normalization.

Aligned strictly with SmartParking C# `ParkingOperations.Plate` and JS `ParkingInputs.plate`:
Format: 2 digits + 1 uppercase ASCII letter + 5 digits (e.g. `37A12345`, `37A-123.45`, or 2-line `37A / 123.45`).
"""
from __future__ import annotations

import re
from dataclasses import dataclass

_EXACT_RE = re.compile(r"^[0-9]{2}[A-Z][0-9]{5}$")
_CLEAN_RE = re.compile(r"[^A-Za-z0-9]")

# Conservative glyph confusion maps used ONLY on 8-character tokens with <= 2 ambiguous glyphs.
_TO_DIGIT = {
    "O": "0",
    "Q": "0",
    "D": "0",
    "I": "1",
    "L": "1",
    "Z": "2",
    "S": "5",
    "G": "6",
    "B": "8",
}
_TO_LETTER = {
    "0": "D",
    "1": "I",
    "2": "Z",
    "4": "A",
    "5": "S",
    "6": "G",
    "8": "B",
}


@dataclass(frozen=True)
class PlateMatch:
    plate: str
    raw_text: str
    corrected: bool


def normalize_plate(raw: str | None, allow_glyph_fix: bool = True) -> PlateMatch | None:
    """Normalize OCR text into an 8-char SmartParking automobile plate, or None if invalid."""
    if not raw:
        return None
    # Do not turn an explicit 4+4 (older motorcycle) registration into 3+5 car text.
    # A compact eight-character string is intrinsically ambiguous; staff confirmation remains required.
    parts = [_CLEAN_RE.sub("", part) for part in raw.strip().split()]
    if len(parts) == 2 and len(parts[0]) == 4 and len(parts[1]) == 4:
        return None
    compact = _CLEAN_RE.sub("", raw).upper()
    if len(compact) != 8:
        return None

    if _EXACT_RE.match(compact):
        # Province codes 00..09 are not valid Vietnam civilian automobile codes (11..99).
        if int(compact[:2]) < 10:
            return None
        return PlateMatch(plate=compact, raw_text=raw.strip(), corrected=False)

    if not allow_glyph_fix:
        return None

    chars = list(compact)
    fixes = 0
    for idx in (0, 1, 3, 4, 5, 6, 7):
        ch = chars[idx]
        if not ch.isdigit():
            mapped = _TO_DIGIT.get(ch)
            if mapped is None:
                return None
            chars[idx] = mapped
            fixes += 1

    if not chars[2].isalpha():
        mapped = _TO_LETTER.get(chars[2])
        if mapped is None:
            return None
        chars[2] = mapped
        fixes += 1

    if fixes > 2:
        return None

    candidate = "".join(chars)
    if not _EXACT_RE.match(candidate) or int(candidate[:2]) < 10:
        return None
    return PlateMatch(plate=candidate, raw_text=raw.strip(), corrected=True)


def normalize_stacked_plate(top: str, bottom: str) -> PlateMatch | None:
    """A visually stacked civilian car plate must have 3 prefix + 5 serial glyphs."""
    if len(_CLEAN_RE.sub("", top)) != 3 or len(_CLEAN_RE.sub("", bottom)) != 5:
        return None
    return normalize_plate(f"{top} {bottom}")
