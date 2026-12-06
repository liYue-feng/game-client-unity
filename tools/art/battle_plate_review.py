"""按战斗概念规格修整底图色阶，或输出游戏截图统计及与概念稿的并排图。"""
from __future__ import annotations

import argparse
from pathlib import Path
from typing import cast

from PIL import Image, ImageOps

BASELINE = (36.6, 25.4, 2.5)


def tone_counts(image: Image.Image) -> tuple[float, float, float]:
    scaled = image.convert('RGB').resize((480, 270), Image.Resampling.BICUBIC)
    ink = paper = red = 0
    for r, g, b in cast(list[tuple[int, int, int]], list(scaled.get_flattened_data())):
        light = 0.2126*r + 0.7152*g + 0.0722*b
        ink += light < 110
        paper += light > 200 and max(r, g, b) - min(r, g, b) < 45
        red += r > 120 and r-g > 60 and r-b > 50
    return ink / 1296, paper / 1296, red / 1296


def grade_plate(image: Image.Image, chapter: int) -> Image.Image:
    # 同一通道曲线保持朱砂与纸色的原始色相关系，不改构图和绘制地面。
    low, high = (-8, 0) if chapter == 1 else (-12, 12)
    lut = []
    for value in range(256):
        delta = (low*value/75 if value < 75 else low if value <= 110 else
                 low+(high-low)*(value-110)/85 if value <= 195 else high*(255-value)/60)
        lut.append(max(0, min(255, round(value+delta))))
    return image.convert('RGB').point(lut * 3)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--concepts', type=Path, default=Path('F:/ui-concepts'))
    parser.add_argument('--grade', action='store_true', help='从原图重新生成两章底图，不累积色阶调整')
    parser.add_argument('--compare', type=Path, nargs=2, metavar=('CH1', 'CH2'))
    parser.add_argument('--out', type=Path, default=Path('Logs/1to1'))
    args = parser.parse_args()
    if args.grade:
        for chapter, name in enumerate(('plate-hud.png', 'plate-hud-ch2-final.png'), 1):
            with Image.open(args.concepts/'plates'/name) as image:
                grade_plate(image, chapter).save(Path('Assets/DeferredAssets/BattlePlates')/name)
    if args.compare:
        args.out.mkdir(parents=True, exist_ok=True)
        reference = Image.open(args.concepts/'mockups'/'A-splash_2-hud.png').convert('RGB')
        for chapter, path in enumerate(args.compare, 1):
            with Image.open(path) as capture:
                if capture.size != (1920, 1080):
                    raise ValueError(f'{path}: expected 1920x1080, got {capture.size}')
                values = tone_counts(capture)
                delta = [actual - target for actual, target in zip(values, BASELINE)]
                print(f'第{chapter}章 墨/纸/朱砂: {tuple(round(v, 2) for v in values)} %; '
                      f'相差 {tuple(round(v, 2) for v in delta)} 百分点')
                board = Image.new('RGB', (3840, 1080))
                board.paste(ImageOps.fit(reference, (1920, 1080)), (0, 0))
                board.paste(capture.convert('RGB'), (1920, 0))
                board.save(args.out/f'compare-ch{chapter}.jpg', quality=94, subsampling=0)


if __name__ == '__main__':
    main()
