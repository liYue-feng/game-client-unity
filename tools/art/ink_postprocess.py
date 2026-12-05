"""统一水墨后处理：白底反乘去背、色板映射、宣纸纹理、墨边。

参数（预设可被同名命令行参数覆盖）：

| 预设 | palette | paper | edge | 用途 |
|---|---:|---:|---:|---|
| character | 1.0 | 0.18 | 0.16 | 角色、敌人 |
| effect | 1.0 | 0.10 | 0.10 | 物品、弹道、技能残影 |
| background | 1.0 | 0.24 | 0.08 | 环境、全幅插画 |
| ui | 1.0 | 0.14 | 0.12 | 界面底、图标、条 |

宣纸纹理固定为 SourceArt/Shared/paper.png，种子 PAPER_SEED，平铺比例 PAPER_SCALE
（1 个资源像素对 1 个纸纹像素）。色板映射沿墨色明度连续插值，不量化成色块。
"""

from __future__ import annotations

import argparse
import math
import re
from pathlib import Path

from PIL import Image, ImageChops, ImageFilter

try:
    from tools.art.process_combat_art import remove_magenta_chroma
except ImportError:  # 直接以脚本运行时
    from process_combat_art import remove_magenta_chroma


PAPER_SEED = 20261205
PAPER_SIZE = 256
PAPER_SCALE = 1.0

# 规范第 2 节
JIAO = (0x1A, 0x19, 0x17)
NONG = (0x2E, 0x2B, 0x28)
ZHONG = (0x4A, 0x46, 0x42)
DAN = (0x8A, 0x85, 0x7E)
QING = (0xC9, 0xC3, 0xB8)
PAPER = (0xF2, 0xEC, 0xE0)
OLD_PAPER = (0xE6, 0xDD, 0xCB)
CINNABAR = (0xB8, 0x32, 0x2A)
OCHRE = (0x9C, 0x6B, 0x3C)
INDIGO = (0x3D, 0x5A, 0x6C)

# 与 Assets/Scripts/Game/Visual/ShuiMoPalette.cs 的规范色一一对应：
# InkBlack / InkDeep / InkMedium / InkLight / InkPale / RicePaper / AgedPaper /
# Vermillion / BurntSienna / FlowerBlue。花青在该文件里也叫 Indigo，色值相同。
PALETTE = {
    "焦墨": JIAO,
    "浓墨": NONG,
    "重墨": ZHONG,
    "淡墨": DAN,
    "清墨": QING,
    "宣纸": PAPER,
    "旧纸": OLD_PAPER,
    "朱砂": CINNABAR,
    "赭石": OCHRE,
    "花青": INDIGO,
}

# 白底原图上红通道比绿、蓝高出这么多，才认作朱砂。不能用反推后的颜色比例。
CINNABAR_SOURCE_DELTA = 50

PRESETS = {
    "character": {"palette_strength": 1.0, "paper_strength": 0.18, "edge_strength": 0.16, "paper_cutoff": 16},
    "effect": {"palette_strength": 1.0, "paper_strength": 0.10, "edge_strength": 0.10, "paper_cutoff": 12},
    "background": {"palette_strength": 1.0, "paper_strength": 0.24, "edge_strength": 0.08, "paper_cutoff": 10},
    "ui": {"palette_strength": 1.0, "paper_strength": 0.14, "edge_strength": 0.12, "paper_cutoff": 14},
}


def luma(r: int, g: int, b: int) -> float:
    return (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0


def _mix(a: tuple[int, int, int], b: tuple[int, int, int], t: float) -> tuple[int, int, int]:
    t = 0.0 if t < 0 else 1.0 if t > 1 else t
    return tuple(int(round(a[i] * (1.0 - t) + b[i] * t)) for i in range(3))


def _ink_stops() -> list[tuple[float, tuple[int, int, int]]]:
    colors = (JIAO, NONG, ZHONG, DAN, QING, PAPER)
    return [(luma(*color), color) for color in colors]


INK_STOPS = _ink_stops()


def sample_ink_ramp(value: float) -> tuple[int, int, int]:
    """按明度在焦→清→宣纸之间连续取样，保留浓淡层次。"""
    value = min(1.0, max(0.0, value))
    if value <= INK_STOPS[0][0]:
        return INK_STOPS[0][1]
    for (left, color_left), (right, color_right) in zip(INK_STOPS, INK_STOPS[1:]):
        if value <= right:
            span = right - left
            t = 0.0 if span <= 1e-8 else (value - left) / span
            return _mix(color_left, color_right, t)
    return INK_STOPS[-1][1]


def shade_pigment(pigment: tuple[int, int, int], value: float) -> tuple[int, int, int]:
    """颜料沿明度走向焦墨或宣纸，曲线经过纯色本身。"""
    value = min(1.0, max(0.0, value))
    pigment_l = luma(*pigment)
    dark_l = luma(*JIAO)
    light_l = luma(*PAPER)
    if value <= pigment_l:
        span = pigment_l - dark_l
        t = 0.0 if span <= 1e-8 else (value - dark_l) / span
        return _mix(JIAO, pigment, t)
    span = light_l - pigment_l
    t = 0.0 if span <= 1e-8 else (value - pigment_l) / span
    return _mix(pigment, PAPER, t)


def is_source_cinnabar(r: int, g: int, b: int) -> bool:
    """白底合成前的绝对色差。反推会把轻微偏暖的墨放大成纯红。"""
    return r - max(g, b) > CINNABAR_SOURCE_DELTA


def classify_pigment(r: int, g: int, b: int) -> str:
    """墨 / 朱砂 / 赭石 / 花青 / 其他。绿色等非法色记为花青方向，品红记为其他。"""
    mx = max(r, g, b)
    mn = min(r, g, b)
    chroma = mx - mn
    if mx == 0 or chroma < 22:
        return "ink"
    sat = chroma / mx
    if mx == r:
        hue = ((g - b) / chroma) % 6
    elif mx == g:
        hue = (b - r) / chroma + 2
    else:
        hue = (r - g) / chroma + 4
    hue *= 60.0

    if sat >= 0.28 and chroma >= 40 and (hue <= 16 or hue >= 348):
        return "cinnabar"
    if sat >= 0.34 and chroma >= 48 and 16 <= hue <= 50:
        return "ochre"
    if sat >= 0.16 and chroma >= 22 and 175 <= hue <= 235:
        return "indigo"
    # 毒、木叶等绿色不使用荧光绿，收进花青
    if sat >= 0.20 and chroma >= 28 and 70 <= hue <= 170:
        return "indigo"
    if sat < 0.18:
        return "ink"
    return "other"


def map_rgb(r: int, g: int, b: int, strength: float) -> tuple[int, int, int]:
    if strength <= 0:
        return r, g, b
    kind = classify_pigment(r, g, b)
    value = luma(r, g, b)
    if kind == "cinnabar":
        target = shade_pigment(CINNABAR, value)
    elif kind == "ochre":
        target = shade_pigment(OCHRE, value)
    elif kind == "indigo":
        target = shade_pigment(INDIGO, value)
    else:
        target = sample_ink_ramp(value)
    if strength >= 1:
        return target
    return _mix((r, g, b), target, strength)


def palette_distance(r: int, g: int, b: int) -> float:
    """到同明度墨色坡道或朱砂/赭石/花青明度曲线的最近距离。映射结果落在曲线上，距离为 0。"""
    value = luma(r, g, b)
    best = 1e9
    for candidate in (
        sample_ink_ramp(value),
        shade_pigment(CINNABAR, value),
        shade_pigment(OCHRE, value),
        shade_pigment(INDIGO, value),
        OLD_PAPER,
    ):
        distance = math.sqrt(sum((channel - target) ** 2 for channel, target in zip((r, g, b), candidate)))
        if distance < best:
            best = distance
    return best


def _hash01(ix: int, iy: int, seed: int) -> float:
    n = (ix * 374761393 + iy * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
    return (n & 0xFFFF) / 65535.0


def _smooth(t: float) -> float:
    return t * t * (3.0 - 2.0 * t)


def _tile_noise(px: float, py: float, cells_x: int, cells_y: int, size: int, seed: int) -> float:
    """在 size×size 周期上取值。cells 为横向、纵向的格子数，可不相等以拉出纸纤维。"""
    gx = px / size * cells_x
    gy = py / size * cells_y
    x0 = int(math.floor(gx)) % cells_x
    y0 = int(math.floor(gy)) % cells_y
    fx = _smooth(gx - math.floor(gx))
    fy = _smooth(gy - math.floor(gy))
    x1 = (x0 + 1) % cells_x
    y1 = (y0 + 1) % cells_y
    v00 = _hash01(x0, y0, seed)
    v10 = _hash01(x1, y0, seed)
    v01 = _hash01(x0, y1, seed)
    v11 = _hash01(x1, y1, seed)
    return (v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy


def generate_paper(size: int = PAPER_SIZE, seed: int = PAPER_SEED) -> Image.Image:
    """程序化、可平铺的宣纸。同一种子每次字节级一致。"""
    if size < 8:
        raise ValueError("paper size must be >= 8")
    pixels = bytearray(size * size * 3)
    index = 0
    for y in range(size):
        for x in range(size):
            broad = _tile_noise(x, y, 4, 4, size, seed)
            mid = _tile_noise(x, y, 11, 11, size, seed + 17)
            fine = _tile_noise(x, y, 28, 28, size, seed + 41)
            # 横向纤维：纵向格子更密，周期仍等于图宽图高
            fiber = _tile_noise(x, y, 3, 18, size, seed + 73)
            speckle = _tile_noise(x, y, 47, 47, size, seed + 99)
            shade = (broad - 0.5) * 28 + (mid - 0.5) * 16 + (fine - 0.5) * 8
            fiber_delta = (fiber - 0.5) * 18
            speck = -26 if speckle > 0.972 else 0
            r = int(round(PAPER[0] + shade + fiber_delta * 0.35 + speck))
            g = int(round(PAPER[1] + shade * 0.94 + fiber_delta * 0.15 + speck))
            b = int(round(PAPER[2] + shade * 0.82 - fiber_delta * 0.12 + speck * 0.85))
            pixels[index] = max(176, min(250, r))
            pixels[index + 1] = max(168, min(246, g))
            pixels[index + 2] = max(156, min(238, b))
            index += 3
    return Image.frombytes("RGB", (size, size), bytes(pixels))


def load_paper(path: Path | None = None) -> Image.Image:
    if path is not None and path.is_file():
        with Image.open(path) as image:
            return image.convert("RGB")
    return generate_paper()


def _transparent_ratio(image: Image.Image, stride: int = 4) -> float:
    rgba = image.convert("RGBA")
    data = rgba.tobytes()
    total = 0
    clear = 0
    step = max(1, stride) * 4
    for i in range(0, len(data), step):
        total += 1
        if data[i + 3] < 12:
            clear += 1
    return clear / max(1, total)


def detect_matte(image: Image.Image) -> str:
    """auto：已有透明像素保持不动；边框近白则白底反乘；边框洋红则交给去洋红。"""
    rgba = image.convert("RGBA")
    width, height = rgba.size
    if _transparent_ratio(rgba) > 0.04:
        return "none"
    pixels = []
    step_x = max(1, width // 24)
    step_y = max(1, height // 24)
    for x in range(0, width, step_x):
        pixels.append(rgba.getpixel((x, 0)))
        pixels.append(rgba.getpixel((x, height - 1)))
    for y in range(0, height, step_y):
        pixels.append(rgba.getpixel((0, y)))
        pixels.append(rgba.getpixel((width - 1, y)))
    count = max(1, len(pixels))
    mean_r = sum(p[0] for p in pixels) / count
    mean_g = sum(p[1] for p in pixels) / count
    mean_b = sum(p[2] for p in pixels) / count
    if mean_r > 180 and mean_b > 180 and mean_g < 110:
        return "magenta"
    if mean_r > 236 and mean_g > 236 and mean_b > 236:
        return "white"
    return "none"


def uncomposite_white(image: Image.Image, cutoff: int = 16) -> Image.Image:
    """白底反乘。alpha 取离白色最远的通道，颜色按该 alpha 从白底合成里反推。"""
    rgba = image.convert("RGBA")
    src = rgba.tobytes()
    out = bytearray(len(src))
    cutoff = max(0, min(254, cutoff))
    for i in range(0, len(src), 4):
        r, g, b, a = src[i], src[i + 1], src[i + 2], src[i + 3]
        if a == 0:
            continue
        dr, dg, db = 255 - r, 255 - g, 255 - b
        raw = dr if dr > dg else dg
        if db > raw:
            raw = db
        if raw <= cutoff:
            continue
        alpha = raw / 255.0
        rr = int(round(255 - dr / alpha))
        rg = int(round(255 - dg / alpha))
        rb = int(round(255 - db / alpha))
        aa = int(round(alpha * (a / 255.0) * 255))
        out[i] = 0 if rr < 0 else 255 if rr > 255 else rr
        out[i + 1] = 0 if rg < 0 else 255 if rg > 255 else rg
        out[i + 2] = 0 if rb < 0 else 255 if rb > 255 else rb
        out[i + 3] = 0 if aa < 0 else 255 if aa > 255 else aa
    return Image.frombytes("RGBA", rgba.size, bytes(out))


def _write_mapped(out: bytearray, index: int, color: tuple[int, int, int]) -> None:
    out[index] = color[0]
    out[index + 1] = color[1]
    out[index + 2] = color[2]


def apply_palette(image: Image.Image, strength: float, pigment_source: Image.Image | None = None) -> Image.Image:
    """映射到色板。pigment_source 是白底原图时，朱砂只看原图的绝对色差。"""
    if strength <= 0:
        return image.convert("RGBA")
    rgba = image.convert("RGBA")
    src = rgba.tobytes()
    source = None
    if pigment_source is not None:
        raw = pigment_source.convert("RGBA")
        if raw.size != rgba.size:
            raise ValueError("pigment source size must match the image")
        source = raw.tobytes()
    out = bytearray(src)
    for i in range(0, len(src), 4):
        if src[i + 3] == 0:
            continue
        recovered = (src[i], src[i + 1], src[i + 2])
        if source is None:
            _write_mapped(out, i, map_rgb(*recovered, strength))
            continue
        if is_source_cinnabar(source[i], source[i + 1], source[i + 2]):
            # 浓淡用原图明度。反推后的明度会把朱砂拉向焦墨，红差就不够了。
            target = shade_pigment(CINNABAR, luma(source[i], source[i + 1], source[i + 2]))
            color = target if strength >= 1 else _mix(recovered, target, strength)
            _write_mapped(out, i, color)
            continue
        # 反推后的暖噪声会变成高饱和红。原图色差不够时，按墨色处理。
        if classify_pigment(*recovered) == "cinnabar":
            target = sample_ink_ramp(luma(*recovered))
            color = target if strength >= 1 else _mix(recovered, target, strength)
            _write_mapped(out, i, color)
            continue
        _write_mapped(out, i, map_rgb(*recovered, strength))
    return Image.frombytes("RGBA", rgba.size, bytes(out))


def _is_sprite_strip(image: Image.Image) -> bool:
    width, height = image.size
    if height < 32 or height > 128 or width <= height or width % height != 0:
        return False
    frames = width // height
    if not 2 <= frames <= 12:
        return False
    return _transparent_ratio(image) > 0.4


def _blur_edge(image: Image.Image, strength: float, seed: int) -> Image.Image:
    if strength <= 0:
        return image
    rgba = image.convert("RGBA")
    r, g, b, a = rgba.split()
    prem_r = ImageChops.multiply(r, a).filter(ImageFilter.BoxBlur(1))
    prem_g = ImageChops.multiply(g, a).filter(ImageFilter.BoxBlur(1))
    prem_b = ImageChops.multiply(b, a).filter(ImageFilter.BoxBlur(1))
    blurred_a = a.filter(ImageFilter.BoxBlur(1))
    src = rgba.tobytes()
    ba = blurred_a.tobytes()
    br = prem_r.tobytes()
    bg = prem_g.tobytes()
    bb = prem_b.tobytes()
    out = bytearray(src)
    cap = int(round(40 * strength))
    width = rgba.size[0]
    for i in range(len(ba)):
        a0 = src[i * 4 + 3]
        ab = ba[i]
        if ab == 0:
            cr = cg = cb = 0
        else:
            cr = min(255, br[i] * 255 // ab)
            cg = min(255, bg[i] * 255 // ab)
            cb = min(255, bb[i] * 255 // ab)
        if a0 == 0:
            na = ab if ab < cap else cap
            nr, ng, nb = cr, cg, cb
        elif a0 >= 245:
            continue
        else:
            na = int(round(a0 * (1.0 - strength) + ab * strength))
            nr = int(round(src[i * 4] * (1.0 - strength * 0.35) + cr * strength * 0.35))
            ng = int(round(src[i * 4 + 1] * (1.0 - strength * 0.35) + cg * strength * 0.35))
            nb = int(round(src[i * 4 + 2] * (1.0 - strength * 0.35) + cb * strength * 0.35))
            if a0 < 230:
                nse = _hash01((i % width) & 63, (i // width) & 63, seed)
                na = int(round(na * (1.0 - strength * 0.5 * (1.0 - nse))))
        out[i * 4] = 0 if nr < 0 else 255 if nr > 255 else nr
        out[i * 4 + 1] = 0 if ng < 0 else 255 if ng > 255 else ng
        out[i * 4 + 2] = 0 if nb < 0 else 255 if nb > 255 else nb
        out[i * 4 + 3] = 0 if na < 0 else 255 if na > 255 else na
    return Image.frombytes("RGBA", rgba.size, bytes(out))


def _lock_clear_border(original: Image.Image, processed: Image.Image, margin: int = 2) -> Image.Image:
    """图集单元格外圈原本透明的像素保持透明，避免晕染粘到帧边界。"""
    src = original.convert("RGBA").tobytes()
    dst = bytearray(processed.convert("RGBA").tobytes())
    width, height = original.size
    margin = max(1, margin)
    for y in range(height):
        for x in range(width):
            if x >= margin and y >= margin and x < width - margin and y < height - margin:
                continue
            i = (y * width + x) * 4
            if src[i + 3] == 0:
                dst[i : i + 4] = b"\x00\x00\x00\x00"
    return Image.frombytes("RGBA", original.size, bytes(dst))


def _border_is_clear(image: Image.Image) -> bool:
    rgba = image.convert("RGBA")
    width, height = rgba.size
    alpha = rgba.getchannel("A")
    for x in range(width):
        if alpha.getpixel((x, 0)) or alpha.getpixel((x, height - 1)):
            return False
    for y in range(height):
        if alpha.getpixel((0, y)) or alpha.getpixel((width - 1, y)):
            return False
    return True


def apply_edge(image: Image.Image, strength: float, seed: int = PAPER_SEED) -> Image.Image:
    if strength <= 0:
        return image.convert("RGBA")
    rgba = image.convert("RGBA")
    if not _is_sprite_strip(rgba):
        blurred = _blur_edge(rgba, strength, seed)
        if _border_is_clear(rgba):
            return _lock_clear_border(rgba, blurred)
        return blurred
    width, height = rgba.size
    canvas = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
    frames = width // height
    for index in range(frames):
        box = (index * height, 0, (index + 1) * height, height)
        cell = rgba.crop(box)
        blurred = _blur_edge(cell, strength, seed + index)
        canvas.paste(_lock_clear_border(cell, blurred), box[:2])
    return canvas


def apply_paper(
    image: Image.Image,
    paper: Image.Image,
    strength: float,
    scale: float = PAPER_SCALE,
) -> Image.Image:
    """按固定像素比例平铺同一张纸纹。透明像素不铺纸。"""
    if strength <= 0:
        return image.convert("RGBA")
    rgba = image.convert("RGBA")
    tile = paper.convert("RGB")
    src = rgba.tobytes()
    tex = tile.tobytes()
    tw, th = tile.size
    width, height = rgba.size
    scale = 1.0 if scale <= 0 else scale
    # 相对纸纹自身平均色做零均值叠加，避免整张图被纸色染偏
    count = max(1, tw * th)
    mean = [sum(tex[c::3]) / count for c in range(3)]
    out = bytearray(src)
    for y in range(height):
        py = int(y / scale) % th
        row = py * tw
        for x in range(width):
            i = (y * width + x) * 4
            if src[i + 3] == 0:
                continue
            px = int(x / scale) % tw
            t = (row + px) * 3
            for channel in range(3):
                delta = (tex[t + channel] - mean[channel]) * strength
                value = int(round(src[i + channel] + delta))
                out[i + channel] = 0 if value < 0 else 255 if value > 255 else value
    return Image.frombytes("RGBA", rgba.size, bytes(out))


def process_image(
    image: Image.Image,
    *,
    preset: str = "character",
    palette_strength: float | None = None,
    paper_strength: float | None = None,
    edge_strength: float | None = None,
    paper_cutoff: int | None = None,
    matte: str = "auto",
    paper: Image.Image | None = None,
    paper_scale: float = PAPER_SCALE,
    seed: int = PAPER_SEED,
) -> Image.Image:
    if preset not in PRESETS:
        raise ValueError(f"unknown preset: {preset}")
    settings = PRESETS[preset]
    palette_strength = settings["palette_strength"] if palette_strength is None else palette_strength
    paper_strength = settings["paper_strength"] if paper_strength is None else paper_strength
    edge_strength = settings["edge_strength"] if edge_strength is None else edge_strength
    paper_cutoff = settings["paper_cutoff"] if paper_cutoff is None else paper_cutoff
    mode = detect_matte(image) if matte == "auto" else matte
    if mode == "white":
        current = uncomposite_white(image, paper_cutoff)
        current = apply_palette(current, palette_strength, pigment_source=image)
    elif mode == "magenta":
        current = remove_magenta_chroma(image)
        current = apply_palette(current, palette_strength)
    elif mode == "none":
        current = image.convert("RGBA")
        current = apply_palette(current, palette_strength)
    else:
        raise ValueError(f"unknown matte: {matte}")
    current = apply_edge(current, edge_strength, seed)
    current = apply_paper(current, paper if paper is not None else generate_paper(seed=seed), paper_strength, paper_scale)
    return current


_FILTER_MODE = re.compile(r"^(\s*filterMode:\s*)0(\s*)$", re.MULTILINE)


def set_bilinear_meta(text: str) -> str:
    """把 Unity 纹理 filterMode 从 Point(0) 改成 Bilinear(1)，不动其他字段。"""
    return _FILTER_MODE.sub(r"\g<1>1\2", text)


def _pngs(path: Path, recursive: bool) -> list[Path]:
    if path.is_file():
        return [path]
    pattern = "**/*.png" if recursive else "*.png"
    return sorted(item for item in path.glob(pattern) if item.is_file())


def _destination(src_root: Path, src: Path, output: Path | None, in_place: bool) -> Path:
    if in_place:
        return src
    if output is None:
        raise ValueError("需要输出路径，或使用 --in-place")
    if src_root.is_file():
        return output
    return output / src.relative_to(src_root)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", nargs="?", type=Path, help="PNG 文件或目录")
    parser.add_argument("output", nargs="?", type=Path, help="输出文件或目录")
    parser.add_argument("--preset", choices=sorted(PRESETS), default="character")
    parser.add_argument("--palette-strength", type=float)
    parser.add_argument("--paper-strength", type=float)
    parser.add_argument("--edge-strength", type=float)
    parser.add_argument("--paper-cutoff", type=int)
    parser.add_argument("--paper-scale", type=float, default=PAPER_SCALE)
    parser.add_argument("--matte", choices=("auto", "white", "magenta", "none"), default="auto")
    parser.add_argument("--paper", type=Path, help="宣纸纹理，缺省时现生成")
    parser.add_argument("--emit-paper", type=Path, help="只写出宣纸纹理后退出")
    parser.add_argument("--seed", type=int, default=PAPER_SEED)
    parser.add_argument("--in-place", action="store_true")
    parser.add_argument("--no-recursive", action="store_true")
    parser.add_argument("--bilinear-meta", action="store_true", help="同路径 .meta 的 filterMode 改为 Bilinear")
    args = parser.parse_args()

    if args.emit_paper is not None:
        paper = generate_paper(seed=args.seed)
        args.emit_paper.parent.mkdir(parents=True, exist_ok=True)
        paper.save(args.emit_paper, format="PNG")
        print(f"paper={args.emit_paper} size={paper.size} seed={args.seed}")
        return

    if args.source is None:
        parser.error("需要 source，或使用 --emit-paper")
    files = _pngs(args.source, not args.no_recursive)
    if not files:
        raise SystemExit(f"没有 PNG: {args.source}")
    paper = load_paper(args.paper)
    for src in files:
        dest = _destination(args.source, src, args.output, args.in_place)
        with Image.open(src) as image:
            result = process_image(
                image,
                preset=args.preset,
                palette_strength=args.palette_strength,
                paper_strength=args.paper_strength,
                edge_strength=args.edge_strength,
                paper_cutoff=args.paper_cutoff,
                matte=args.matte,
                paper=paper,
                paper_scale=args.paper_scale,
                seed=args.seed,
            )
        dest.parent.mkdir(parents=True, exist_ok=True)
        result.save(dest, format="PNG")
        if args.bilinear_meta:
            meta = src.with_name(src.name + ".meta")
            if meta.is_file():
                raw = meta.read_bytes()
                text = raw.decode("utf-8").replace("\r\n", "\n")
                updated = set_bilinear_meta(text)
                if b"\r\n" in raw:
                    updated = updated.replace("\n", "\r\n")
                meta.write_bytes(updated.encode("utf-8"))
        print(f"saved={dest} size={result.size[0]}x{result.size[1]} preset={args.preset}")


if __name__ == "__main__":
    main()
