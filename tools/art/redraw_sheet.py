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
    align: str = "feet",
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
        if align == "center":
            paste_x = index * cell_size + (cell_size - placed.width) // 2
            paste_y = (cell_size - placed.height) // 2
        elif align == "feet":
            paste_x = index * cell_size + margin + inner_x
            paste_y = cell_size - margin - placed.height
        else:
            raise ValueError("align must be feet or center")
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
    align: str = "feet",
    matte: str = "white",
) -> None:
    """Map a generated image onto the ink palette and pack it."""
    with Image.open(source) as opened:
        processed = process_image(opened, preset=preset, matte=matte)
    packed = pack_strip(
        processed,
        rows=rows,
        columns=columns,
        frame_count=frame_count,
        cell_size=cell_size,
        margin=margin,
        align=align,
    )
    output.parent.mkdir(parents=True, exist_ok=True)
    packed.save(output)


def finish_plate(source: Path, output: Path, size: tuple[int, int], *, preset: str, matte: str) -> None:
    """Fit a full-bleed plate to an exact pixel size and keep it opaque on rice paper."""
    with Image.open(source) as opened:
        processed = process_image(opened, preset=preset, matte=matte).convert("RGBA")
    target_w, target_h = size
    fitted = _crop_to_ratio(processed, target_w / target_h)
    fitted = fitted.resize((target_w, target_h), Image.Resampling.LANCZOS)
    paper = Image.new("RGB", fitted.size, (242, 236, 224))
    paper.paste(fitted, mask=fitted.getchannel("A"))
    output.parent.mkdir(parents=True, exist_ok=True)
    paper.save(output)


def _crop_to_ratio(image: Image.Image, ratio: float) -> Image.Image:
    width, height = image.size
    if width / height > ratio:
        new_width = max(1, int(round(height * ratio)))
        left = (width - new_width) // 2
        return image.crop((left, 0, left + new_width, height))
    new_height = max(1, int(round(width / ratio)))
    top = (height - new_height) // 2
    return image.crop((0, top, width, top + new_height))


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
