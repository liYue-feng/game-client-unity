"""Combat sprite pixel sizes. Keep these equal to Assets/Scripts/Game/Visual/CombatArtMetrics.cs."""

SCALE = 4
LEGACY_NORMAL_CELL = 64
LEGACY_LARGE_CELL = 96
CELL_NORMAL = LEGACY_NORMAL_CELL * SCALE
CELL_LARGE = LEGACY_LARGE_CELL * SCALE
PIXELS_PER_UNIT = LEGACY_NORMAL_CELL * SCALE


def pixels_per_unit_for_cell(cell_pixels: int, large: bool) -> float:
    """Match CombatArtMetrics.PixelsPerUnitForCell."""
    target = CELL_LARGE if large else CELL_NORMAL
    if cell_pixels <= 0:
        return float(PIXELS_PER_UNIT)
    return PIXELS_PER_UNIT * cell_pixels / target


def production_cell_size(scale_class: str) -> int:
    """Return the 4x cell for a production sheet. `large` is elite and boss."""
    if scale_class == "large":
        return CELL_LARGE
    if scale_class == "normal":
        return CELL_NORMAL
    raise ValueError(f"unknown scale_class: {scale_class}")
