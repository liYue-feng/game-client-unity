"""Scale Unity sprite-sheet metas from the legacy 64/96 cells to the 4x cells."""

from __future__ import annotations

import re

_PPU = re.compile(r"^(\s*spritePixelsToUnits:\s*)(\d+(?:\.\d+)?)(\s*)$", re.MULTILINE)
_RECT = re.compile(
    r"(x: )(-?\d+)(\r?\n\s*y: )(-?\d+)(\r?\n\s*width: )(\d+)(\r?\n\s*height: )(\d+)"
)
_MAX_TEXTURE = re.compile(r"^(\s*maxTextureSize:\s*)2048(\s*)$", re.MULTILINE)


def scale_character_meta(
    text: str,
    *,
    factor: int = 4,
    pixels_per_unit: int = 256,
    legacy_cells: tuple[int, ...] = (64, 96),
) -> str:
    """Multiply legacy sprite rects and set PPU. Leave UI metas and a second run unchanged."""
    ppu_match = _PPU.search(text)
    if ppu_match is None:
        raise ValueError("missing spritePixelsToUnits")

    current_ppu = int(float(ppu_match.group(2)))
    rects = list(_RECT.finditer(text))
    legacy = [match for match in rects if int(match.group(6)) in legacy_cells]
    if not legacy and current_ppu == pixels_per_unit:
        return text
    if not legacy and current_ppu not in legacy_cells:
        return text

    def scale_rect(match: re.Match[str]) -> str:
        width = int(match.group(6))
        if width not in legacy_cells:
            return match.group(0)
        x = int(match.group(2)) * factor
        y = int(match.group(4)) * factor
        height = int(match.group(8)) * factor
        return (
            f"{match.group(1)}{x}{match.group(3)}{y}"
            f"{match.group(5)}{width * factor}{match.group(7)}{height * factor}"
        )

    scaled = _RECT.sub(scale_rect, text) if legacy else text
    scaled = _PPU.sub(rf"\g<1>{pixels_per_unit}\g<3>", scaled, count=1)
    sheet_width = 0
    for match in _RECT.finditer(scaled):
        sheet_width = max(sheet_width, int(match.group(2)) + int(match.group(6)))
    if sheet_width > 2048:
        scaled = _MAX_TEXTURE.sub(r"\g<1>4096\2", scaled)
    return scaled
