"""Chroma-key removal, despill, and sprite-sheet packing utilities for Q-ink combat art."""

from __future__ import annotations

import argparse
import hashlib
from collections import deque
from pathlib import Path
from typing import Iterable, Tuple

from PIL import Image


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


def _estimate_border_key(image: Image.Image) -> Tuple[float, float, float]:
    rgb = image.convert("RGB")
    w, h = rgb.size
    px = rgb.load()
    samples = []
    step_x = max(1, w // 32)
    step_y = max(1, h // 32)
    for x in range(0, w, step_x):
        samples.append(px[x, 0])
        samples.append(px[x, h - 1])
    for y in range(0, h, step_y):
        samples.append(px[0, y])
        samples.append(px[w - 1, y])
    r = sum(c[0] for c in samples) / len(samples)
    g = sum(c[1] for c in samples) / len(samples)
    b = sum(c[2] for c in samples) / len(samples)
    return (r, g, b)


def remove_magenta_chroma(
    image: Image.Image,
    hard_threshold: float = 95.0,
    soft_threshold: float = 165.0,
    contract_edges: int = 0,
) -> Image.Image:
    """Remove solid magenta (#ff00ff) background with border flood-fill and despill."""
    rgba = image.convert("RGBA")
    w, h = rgba.size
    key_r, key_g, key_b = _estimate_border_key(rgba)
    is_magenta_key = (key_r > 150 and key_b > 150 and key_g < 120)

    src = rgba.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dst = out.load()

    def color_dist(r: int, g: int, b: int) -> float:
        dr = r - key_r
        dg = g - key_g
        db = b - key_b
        return (dr * dr + dg * dg + db * db) ** 0.5

    def magenta_dominance(r: int, g: int, b: int) -> float:
        # High when pixel is magenta-tinted (both R and B substantially exceed G)
        return min(r, b) - g

    # Step 1: Flood-fill connected background starting from borders
    visited = bytearray(w * h)
    bg_mask = bytearray(w * h)
    queue: deque[Tuple[int, int]] = deque()

    def try_seed(x: int, y: int) -> None:
        idx = y * w + x
        if visited[idx]:
            return
        r, g, b, a = src[x, y]
        if a < 10 or color_dist(r, g, b) <= soft_threshold or (is_magenta_key and magenta_dominance(r, g, b) > 55):
            visited[idx] = 1
            queue.append((x, y))

    for x in range(w):
        try_seed(x, 0)
        try_seed(x, h - 1)
    for y in range(h):
        try_seed(0, y)
        try_seed(w - 1, y)

    while queue:
        cx, cy = queue.popleft()
        bg_mask[cy * w + cx] = 1
        for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
            if 0 <= nx < w and 0 <= ny < h:
                nidx = ny * w + nx
                if not visited[nidx]:
                    r, g, b, a = src[nx, ny]
                    if (
                        a < 10
                        or color_dist(r, g, b) <= soft_threshold
                        or (is_magenta_key and magenta_dominance(r, g, b) > 48)
                    ):
                        visited[nidx] = 1
                        queue.append((nx, ny))

    # Step 2: Compute alpha & despill for every pixel (also remove enclosed pure magenta holes)
    for y in range(h):
        row_off = y * w
        for x in range(w):
            r, g, b, a = src[x, y]
            if a == 0:
                dst[x, y] = (0, 0, 0, 0)
                continue

            dist = color_dist(r, g, b)
            mag = magenta_dominance(r, g, b)

            if bg_mask[row_off + x]:
                if dist <= hard_threshold or (is_magenta_key and mag > 75):
                    dst[x, y] = (0, 0, 0, 0)
                    continue
                # Soft transition near boundary
                t = max(0.0, min(1.0, (dist - hard_threshold) / max(1.0, soft_threshold - hard_threshold)))
                new_a = int(round(a * t))
                if new_a < 16:
                    dst[x, y] = (0, 0, 0, 0)
                    continue
            else:
                # Enclosed pure magenta background holes (e.g. between arm and body)
                if is_magenta_key and (dist <= hard_threshold * 0.9 or mag > 95):
                    dst[x, y] = (0, 0, 0, 0)
                    continue
                new_a = a

            # Despill any residual magenta cast on foreground edges
            if is_magenta_key and mag > 10:
                # Pull excess magenta toward neutral gray/green while preserving warm cinnabar reds (where r >> b)
                if r > b + 35:
                    # Warm red/orange (cinnabar): only remove blue spill
                    b = min(b, g)
                else:
                    # Neutral/dark/ink edge with magenta halo: clamp R and B toward G
                    cap = min(255, g + 8)
                    r = min(r, cap)
                    b = min(b, cap)

            dst[x, y] = (r, g, b, new_a)

    # Optional 1px alpha edge contraction for stubborn fringes
    for _ in range(max(0, contract_edges)):
        prev = out.copy()
        ppx = prev.load()
        for y in range(h):
            for x in range(w):
                r, g, b, a = ppx[x, y]
                if a == 0:
                    continue
                if any(
                    0 <= nx < w and 0 <= ny < h and ppx[nx, ny][3] == 0
                    for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1))
                ):
                    dst[x, y] = (r, g, b, max(0, a // 3))

    return out


def crop_to_content_bbox(image: Image.Image, alpha_threshold: int = 16) -> Tuple[int, int, int, int] | None:
    alpha = image.getchannel("A")
    mask = alpha.point(lambda v: 255 if v >= alpha_threshold else 0)
    return mask.getbbox()


def fit_single_sprite(
    image: Image.Image,
    target_w: int,
    target_h: int,
    margin: int = 2,
    bottom_aligned: bool = True,
    resample: Image.Resampling = Image.Resampling.LANCZOS,
) -> Image.Image:
    """Fit a transparent RGBA image into (target_w, target_h) with clean margin."""
    rgba = image.convert("RGBA")
    bbox = crop_to_content_bbox(rgba)
    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    if bbox is None:
        return canvas

    cropped = rgba.crop(bbox)
    cw, ch = cropped.size
    avail_w = max(1, target_w - 2 * margin)
    avail_h = max(1, target_h - 2 * margin)
    scale = min(avail_w / cw, avail_h / ch)
    new_w = max(1, int(round(cw * scale)))
    new_h = max(1, int(round(ch * scale)))
    resized = cropped.resize((new_w, new_h), resample)

    paste_x = (target_w - new_w) // 2
    if bottom_aligned:
        paste_y = target_h - margin - new_h
    else:
        paste_y = (target_h - new_h) // 2
    canvas.alpha_composite(resized, (paste_x, paste_y))
    return canvas


def pack_contact_sheet_frames(
    source_image: Image.Image,
    rows: int,
    columns: int,
    frame_count: int,
    cell_size: int,
    margin: int = 2,
    apply_chroma: bool = True,
    contract_edges: int = 0,
    bottom_aligned: bool = True,
) -> Image.Image:
    """Split a rows x columns contact sheet, remove chroma key, normalize scale across frames, and pack horizontally."""
    width, height = source_image.size
    raw_frames = []
    bboxes = []

    for index in range(frame_count):
        row, col = divmod(index, columns)
        left = col * width // columns
        right = (col + 1) * width // columns
        top = row * height // rows
        bottom = (row + 1) * height // rows
        cell = source_image.crop((left, top, right, bottom))
        if apply_chroma:
            cell = remove_magenta_chroma(cell, contract_edges=contract_edges)
        else:
            cell = cell.convert("RGBA")
        # Clear 2px border of each cell to eliminate any grid seam artifacts
        cpx = cell.load()
        cw, ch = cell.size
        for bx in range(cw):
            for by in (0, 1, ch - 2, ch - 1):
                if 0 <= by < ch:
                    cpx[bx, by] = (0, 0, 0, 0)
        for by in range(ch):
            for bx in (0, 1, cw - 2, cw - 1):
                if 0 <= bx < cw:
                    cpx[bx, by] = (0, 0, 0, 0)

        bbox = crop_to_content_bbox(cell)
        raw_frames.append(cell)
        bboxes.append(bbox)

    # Use consistent max bounding dimension across frames in the same action so character scale stays steady
    valid_boxes = [b for b in bboxes if b is not None]
    if not valid_boxes:
        return Image.new("RGBA", (frame_count * cell_size, cell_size), (0, 0, 0, 0))

    max_w = max(b[2] - b[0] for b in valid_boxes)
    max_h = max(b[3] - b[1] for b in valid_boxes)
    avail = max(1, cell_size - 2 * margin)
    shared_scale = min(avail / max_w, avail / max_h)

    sheet = Image.new("RGBA", (frame_count * cell_size, cell_size), (0, 0, 0, 0))
    for index, (cell, bbox) in enumerate(zip(raw_frames, bboxes)):
        if bbox is None:
            continue
        cropped = cell.crop(bbox)
        cw, ch = cropped.size
        new_w = max(1, min(avail, int(round(cw * shared_scale))))
        new_h = max(1, min(avail, int(round(ch * shared_scale))))
        resized = cropped.resize((new_w, new_h), Image.Resampling.LANCZOS)

        paste_x = index * cell_size + (cell_size - new_w) // 2
        if bottom_aligned:
            paste_y = cell_size - margin - new_h
        else:
            paste_y = (cell_size - new_h) // 2
        sheet.alpha_composite(resized, (paste_x, paste_y))

    return sheet


def check_magenta_residue(image: Image.Image) -> int:
    """Count opaque/semi-opaque pixels with strong magenta residue."""
    rgba = image.convert("RGBA")
    data = rgba.tobytes()
    count = 0
    for i in range(0, len(data), 4):
        r, g, b, a = data[i], data[i + 1], data[i + 2], data[i + 3]
        if a >= 32 and min(r, b) - g > 60:
            count += 1
    return count


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="cmd", required=True)

    p_single = sub.add_parser("single", help="Remove chroma key and fit a single sprite.")
    p_single.add_argument("source", type=Path)
    p_single.add_argument("output", type=Path)
    p_single.add_argument("--width", type=int, required=True)
    p_single.add_argument("--height", type=int, required=True)
    p_single.add_argument("--margin", type=int, default=2)
    p_single.add_argument("--center", action="store_true")
    p_single.add_argument("--no-chroma", action="store_true")
    p_single.add_argument("--contract", type=int, default=0)

    p_sheet = sub.add_parser("sheet", help="Remove chroma key and pack a contact sheet.")
    p_sheet.add_argument("source", type=Path)
    p_sheet.add_argument("output", type=Path)
    p_sheet.add_argument("--rows", type=int, required=True)
    p_sheet.add_argument("--columns", type=int, required=True)
    p_sheet.add_argument("--frame-count", type=int, required=True)
    p_sheet.add_argument("--cell-size", type=int, required=True)
    p_sheet.add_argument("--margin", type=int, default=2)
    p_sheet.add_argument("--center", action="store_true")
    p_sheet.add_argument("--contract", type=int, default=0)

    args = parser.parse_args()
    with Image.open(args.source) as img:
        if args.cmd == "single":
            processed = img.convert("RGBA") if args.no_chroma else remove_magenta_chroma(img, contract_edges=args.contract)
            result = fit_single_sprite(
                processed,
                args.width,
                args.height,
                margin=args.margin,
                bottom_aligned=not args.center,
            )
        else:
            result = pack_contact_sheet_frames(
                img,
                rows=args.rows,
                columns=args.columns,
                frame_count=args.frame_count,
                cell_size=args.cell_size,
                margin=args.margin,
                apply_chroma=True,
                contract_edges=args.contract,
                bottom_aligned=not args.center,
            )

    args.output.parent.mkdir(parents=True, exist_ok=True)
    result.save(args.output)
    residue = check_magenta_residue(result)
    print(f"saved={args.output} size={result.size} residue={residue} sha256={sha256_file(args.output)}")


if __name__ == "__main__":
    main()
