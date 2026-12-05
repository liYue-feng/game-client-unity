"""Validate packed combat sprite sheets before Unity import.

Production character sheets use the 4x cells in combat_art_metrics
(256 normal, 384 elite and boss). validate_asset still trusts the
manifest cell so unit fixtures can stay small. validate_production_cell
checks that a production entry names one of those two sizes.
"""

import argparse
import json
import re
from pathlib import Path

from PIL import Image

from tools.art.combat_art_metrics import production_cell_size


class ValidationError(ValueError):
    """Raised when a combat-art file violates its manifest contract."""


_FORBIDDEN_NAME = re.compile(r"placeholder|temp|preview|rejected", re.IGNORECASE)


def validate_asset(manifest_entry: dict) -> None:
    """Raise ValidationError unless the sheet meets dimensions and alpha rules."""
    path = Path(manifest_entry["path"])
    frame_count = int(manifest_entry["frame_count"])
    cell_size = int(manifest_entry["cell_size"])
    if _FORBIDDEN_NAME.search(path.name):
        raise ValidationError("forbidden filename token")

    with Image.open(path) as image:
        if image.size != (frame_count * cell_size, cell_size):
            raise ValidationError("wrong dimensions")
        if image.mode != "RGBA":
            raise ValidationError("missing alpha")
        sheet = image.copy()

    for index in range(frame_count):
        left = index * cell_size
        frame = sheet.crop((left, 0, left + cell_size, cell_size))
        alpha = frame.getchannel("A")
        if any(alpha.getpixel(point) for point in ((0, 0), (cell_size - 1, 0), (0, cell_size - 1), (cell_size - 1, cell_size - 1))):
            raise ValidationError("opaque corners")
        if any(alpha.getpixel((x, 0)) or alpha.getpixel((x, cell_size - 1)) for x in range(cell_size)) or any(
            alpha.getpixel((0, y)) or alpha.getpixel((cell_size - 1, y)) for y in range(cell_size)
        ):
            raise ValidationError("edge-touching alpha")
        if index and frame.tobytes() == previous.tobytes():
            raise ValidationError("identical consecutive frames")
        previous = frame


def validate_production_cell(manifest_entry: dict) -> None:
    """Raise unless cell_size is the 4x size for this sheet's scale class."""
    expected = production_cell_size(str(manifest_entry.get("scale_class", "normal")))
    if int(manifest_entry["cell_size"]) != expected:
        raise ValidationError("production cell_size")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    arguments = parser.parse_args()
    manifest = json.loads(arguments.manifest.read_text(encoding="utf-8"))
    entries = manifest.get("assets", manifest if isinstance(manifest, list) else [])
    for entry in entries:
        validate_asset(entry)
    print(f"validated {len(entries)} assets")


if __name__ == "__main__":
    main()
