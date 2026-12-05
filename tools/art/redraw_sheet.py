"""Pack a white-background contact grid into a foot-aligned combat strip."""

from __future__ import annotations

from pathlib import Path

from PIL import Image

from tools.art.ink_postprocess import process_image


def pack_strip(
    sheet: Image.Image,
    *,
    rows: int,
    columns: int,
    frame_count: int,
    cell_size: int,
    margin: int,
) -> Image.Image:
    """Slice a grid, fit each opaque body inside the cell, and sit the feet on the bottom margin."""
    if rows < 1 or columns < 1 or frame_count < 1 or frame_count > rows * columns:
        raise ValueError("grid does not contain the frames")
    if margin < 1 or margin * 2 >= cell_size:
        raise ValueError("margin must leave a transparent border")

    rgba = sheet.convert("RGBA")
    width, height = rgba.size
    output = Image.new("RGBA", (frame_count * cell_size, cell_size), (0, 0, 0, 0))
    inner = cell_size - 2 * margin
    for index in range(frame_count):
        row, column = divmod(index, columns)
        left = column * width // columns
        right = (column + 1) * width // columns
        top = row * height // rows
        bottom = (row + 1) * height // rows
        frame = rgba.crop((left, top, right, bottom))
        placed, inner_x = _fit_feet(frame, inner)
        paste_x = index * cell_size + margin + inner_x
        paste_y = cell_size - margin - placed.height
        output.alpha_composite(placed, (paste_x, paste_y))
    return output


def finish_sheet(
    source: Path,
    output: Path,
    *,
    rows: int,
    columns: int,
    frame_count: int,
    cell_size: int,
    margin: int,
    preset: str,
) -> None:
    """Map a white-background generation onto the ink palette and pack it."""
    with Image.open(source) as opened:
        processed = process_image(opened, preset=preset, matte="white")
    packed = pack_strip(
        processed,
        rows=rows,
        columns=columns,
        frame_count=frame_count,
        cell_size=cell_size,
        margin=margin,
    )
    output.parent.mkdir(parents=True, exist_ok=True)
    packed.save(output)


def _opaque_bbox(image: Image.Image) -> tuple[int, int, int, int] | None:
    mask = image.getchannel("A").point(lambda value: 255 if value >= 16 else 0)
    return mask.getbbox()


def _fit_feet(frame: Image.Image, inner: int) -> tuple[Image.Image, int]:
    """Scale the opaque body into `inner` and return the x that puts the feet at center."""
    bbox = _opaque_bbox(frame)
    if bbox is None:
        raise ValueError("empty frame")
    content = frame.crop(bbox)
    scale = min(inner / content.width, inner / content.height)
    new_size = (max(1, round(content.width * scale)), max(1, round(content.height * scale)))
    resized = content.resize(new_size, Image.Resampling.LANCZOS)
    foot_top = int(resized.height * 0.72)
    foot_box = _opaque_bbox(resized.crop((0, foot_top, resized.width, resized.height)))
    if foot_box is None:
        inner_x = (inner - resized.width) // 2
        return resized, inner_x
    foot_center = (foot_box[0] + foot_box[2]) / 2
    inner_x = round(inner / 2 - foot_center)
    inner_x = max(0, min(inner_x, inner - resized.width))
    return resized, inner_x
