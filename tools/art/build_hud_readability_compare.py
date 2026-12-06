#!/usr/bin/env python3
"""Stack unretouched Unity captures in two columns for the HUD readability review."""

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


SCREENS = (
    ("第一章 · 战斗", "readability-bars-ch1.png"),
    ("第二章 · 战斗", "readability-bars-ch2.png"),
    ("主菜单", "accept-menu.png"),
    ("选关", "accept-levels.png"),
    ("胜利结算", "accept-victory.png"),
    ("天赋", "accept-talent.png"),
    ("设置", "accept-settings.png"),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", type=Path, default=Path("Logs/Before"))
    parser.add_argument("--after", type=Path, default=Path("Logs"))
    parser.add_argument("--output", type=Path, default=Path("docs/hud-readability-compare.png"))
    parser.add_argument("--font", type=Path, default=Path("Assets/Resources/Fonts/Calligraphy/MaShanZheng-Regular.ttf"))
    args = parser.parse_args()

    width, height, margin, caption = 960, 540, 20, 42
    canvas = Image.new("RGB", (2 * width + 3 * margin, len(SCREENS) * (height + caption + margin) + margin), "#eee7da")
    draw = ImageDraw.Draw(canvas)
    font = ImageFont.truetype(str(args.font), 29)
    for row, (title, filename) in enumerate(SCREENS):
        y = margin + row * (height + caption + margin)
        for col, (directory, stage) in enumerate(((args.before, "改动前"), (args.after, "改动后"))):
            x = margin + col * (width + margin)
            with Image.open(directory / filename) as screenshot:
                if screenshot.size != (1920, 1080):
                    raise ValueError(f"Expected a 1920x1080 capture: {directory / filename}")
                preview = screenshot.convert("RGB").resize((width, height), Image.Resampling.LANCZOS)
            draw.text((x, y + caption // 2), f"{title}　/　{stage}", fill="#27201a", font=font, anchor="lm")
            canvas.paste(preview, (x, y + caption))
    args.output.parent.mkdir(exist_ok=True, parents=True)
    canvas.save(args.output, optimize=True)
    print(f"{args.output}: {canvas.width}x{canvas.height}, {len(SCREENS) * 2} captures")


if __name__ == "__main__":
    main()
