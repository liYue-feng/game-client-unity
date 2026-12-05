"""把一批图按网格拼到宣纸底色上，标注文件名，供入库前对照。"""

from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

from tools.art.ink_postprocess import PAPER


def _font(size: int = 14):
    for candidate in (
        Path(r"C:\Windows\Fonts\msyh.ttc"),
        Path(r"C:\Windows\Fonts\simhei.ttf"),
        Path("/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"),
    ):
        if candidate.is_file():
            try:
                return ImageFont.truetype(str(candidate), size=size)
            except OSError:
                continue
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


def _label_of(path: Path, root: Path | None) -> str:
    if root is not None:
        try:
            return path.relative_to(root).as_posix()
        except ValueError:
            pass
    return path.name


def _fit(image: Image.Image, size: int) -> Image.Image:
    rgba = image.convert("RGBA")
    scale = min(size / rgba.size[0], size / rgba.size[1], 1.0)
    resized = rgba.resize((max(1, int(rgba.size[0] * scale)), max(1, int(rgba.size[1] * scale))), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(resized, ((size - resized.size[0]) // 2, (size - resized.size[1]) // 2), resized)
    return canvas


def build_contact_sheet(
    entries: list[tuple[str, Image.Image]],
    columns: int = 5,
    thumb: int = 180,
    pad: int = 12,
    label_height: int = 28,
) -> Image.Image:
    """entries 是 (标注, 图像)。底色为宣纸，透明像素合成在宣纸上。"""
    if columns < 1:
        raise ValueError("columns must be >= 1")
    count = max(1, len(entries))
    rows = (count + columns - 1) // columns
    cell_w = thumb + pad * 2
    cell_h = thumb + label_height + pad * 2
    sheet = Image.new("RGB", (columns * cell_w, rows * cell_h), PAPER)
    draw = ImageDraw.Draw(sheet)
    font = _font(14)
    ink = (0x1A, 0x19, 0x17)
    for index, (label, image) in enumerate(entries):
        col = index % columns
        row = index // columns
        origin_x = col * cell_w + pad
        origin_y = row * cell_h + pad
        fitted = _fit(image, thumb)
        under = Image.new("RGB", fitted.size, PAPER)
        under.paste(fitted, mask=fitted.getchannel("A"))
        sheet.paste(under, (origin_x, origin_y))
        text = label if len(label) <= 42 else label[:39] + "..."
        draw.text((origin_x, origin_y + thumb + 4), text, fill=ink, font=font)
    return sheet


def write_contact_sheet(
    paths: list[Path],
    output: Path,
    root: Path | None = None,
    columns: int = 5,
    thumb: int = 180,
    per_page: int = 20,
) -> list[Path]:
    paths = [path for path in paths if path.is_file()]
    if not paths:
        raise ValueError("没有可拼的 PNG")
    written = []
    pages = (len(paths) + per_page - 1) // per_page
    for page in range(pages):
        chunk = paths[page * per_page : (page + 1) * per_page]
        entries = []
        for path in chunk:
            with Image.open(path) as image:
                entries.append((_label_of(path, root), image.copy()))
        sheet = build_contact_sheet(entries, columns=columns, thumb=thumb)
        dest = output if pages == 1 else output.with_name(f"{output.stem}-{page + 1}{output.suffix}")
        dest.parent.mkdir(parents=True, exist_ok=True)
        sheet.save(dest, format="PNG")
        written.append(dest)
    return written


def _collect(inputs: list[Path], recursive: bool) -> list[Path]:
    found = []
    for item in inputs:
        if item.is_file() and item.suffix.lower() == ".png":
            found.append(item)
        elif item.is_dir():
            pattern = "**/*.png" if recursive else "*.png"
            found.extend(sorted(path for path in item.glob(pattern) if path.is_file()))
    return found


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("inputs", nargs="+", type=Path, help="PNG 文件或目录")
    parser.add_argument("-o", "--output", type=Path, required=True)
    parser.add_argument("--columns", type=int, default=5)
    parser.add_argument("--thumb", type=int, default=180)
    parser.add_argument("--per-page", type=int, default=20)
    parser.add_argument("--root", type=Path, help="标注用的相对路径根")
    parser.add_argument("--no-recursive", action="store_true")
    args = parser.parse_args()
    paths = _collect(args.inputs, not args.no_recursive)
    written = write_contact_sheet(
        paths,
        args.output,
        root=args.root,
        columns=args.columns,
        thumb=args.thumb,
        per_page=args.per_page,
    )
    for path in written:
        print(f"saved={path}")


if __name__ == "__main__":
    main()
