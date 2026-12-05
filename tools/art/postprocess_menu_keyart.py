"""Post-process the main menu key art to match docs/art-direction.md.

Pipeline:
1. Crop to balanced composition focusing on the two ink swordsmen, distant pagoda, and ink splash.
2. Remap colors strictly onto the fixed ShuiMo palette (five ink tones + rice paper + subtle vermillion accents).
3. Blend subtle rice-paper fiber grain so the illustration sits seamlessly on the menu parchment.
4. Apply an organic ink-wash feathered alpha mask so there are no hard rectangular borders.

Usage:
    python tools/art/postprocess_menu_keyart.py
"""

from __future__ import annotations

import argparse
import math
from pathlib import Path
from typing import Tuple

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_SOURCE = ROOT / "AiRes" / "Q版水墨武者对决.png"
DEFAULT_OUTPUT = ROOT / "Assets" / "Resources" / "Sprites" / "UI" / "MainMenu_KeyArt.png"

# Fixed ShuiMo palette from docs/art-direction.md section 2 (sorted dark -> light)
INK_STOPS: Tuple[Tuple[float, Tuple[int, int, int]], ...] = (
    (0.00, (0x1A, 0x19, 0x17)),  # 焦墨
    (0.18, (0x2E, 0x2B, 0x28)),  # 浓墨
    (0.38, (0x4A, 0x46, 0x42)),  # 重墨
    (0.62, (0x8A, 0x85, 0x7E)),  # 淡墨
    (0.84, (0xC9, 0xC3, 0xB8)),  # 清墨
    (1.00, (0xF2, 0xEC, 0xE0)),  # 宣纸
)
VERMILLION = (0xB8, 0x32, 0x2A)
RICE_PAPER = (0xF2, 0xEC, 0xE0)


def _hash_noise(x: int, y: int, seed: int) -> float:
    n = math.sin(x * 12.9898 + y * 78.233 + seed * 37.719) * 43758.5453
    return n - math.floor(n)


def _smooth_noise(x: float, y: float, seed: int = 0) -> float:
    ix, iy = int(math.floor(x)), int(math.floor(y))
    fx, fy = x - ix, y - iy
    u = fx * fx * (3.0 - 2.0 * fx)
    v = fy * fy * (3.0 - 2.0 * fy)
    a = _hash_noise(ix, iy, seed)
    b = _hash_noise(ix + 1, iy, seed)
    c = _hash_noise(ix, iy + 1, seed)
    d = _hash_noise(ix + 1, iy + 1, seed)
    return a * (1.0 - u) * (1.0 - v) + b * u * (1.0 - v) + c * (1.0 - u) * v + d * u * v


def _fbm(x: float, y: float, octaves: int = 3, seed: int = 11) -> float:
    value = 0.0
    amp = 0.5
    freq = 1.0
    for i in range(octaves):
        value += amp * _smooth_noise(x * freq, y * freq, seed + i * 29)
        freq *= 2.03
        amp *= 0.5
    return value


def _sample_ink_ramp(t: float) -> Tuple[float, float, float]:
    t = max(0.0, min(1.0, t))
    for i in range(len(INK_STOPS) - 1):
        t0, c0 = INK_STOPS[i]
        t1, c1 = INK_STOPS[i + 1]
        if t <= t1:
            local = (t - t0) / max(1e-6, t1 - t0)
            return (
                c0[0] + (c1[0] - c0[0]) * local,
                c0[1] + (c1[1] - c0[1]) * local,
                c0[2] + (c1[2] - c0[2]) * local,
            )
    last = INK_STOPS[-1][1]
    return float(last[0]), float(last[1]), float(last[2])


def postprocess_keyart(
    source_path: Path,
    output_path: Path,
    target_width: int = 768,
    target_height: int = 600,
) -> Path:
    with Image.open(source_path) as raw:
        rgb = raw.convert("RGB")

    # Crop out the overly dark top storm band while keeping the pagoda, both fighters, and water splash.
    sw, sh = rgb.size
    crop_box = (
        int(round(sw * 0.03)),
        int(round(sh * 0.16)),
        int(round(sw * 0.97)),
        int(round(sh * 0.94)),
    )
    cropped = rgb.crop(crop_box).resize((target_width, target_height), Image.Resampling.LANCZOS)
    src = cropped.load()

    out = Image.new("RGBA", (target_width, target_height), (0, 0, 0, 0))
    dst = out.load()

    for y in range(target_height):
        ny = y / max(1, target_height - 1)
        for x in range(target_width):
            nx = x / max(1, target_width - 1)
            r, g, b = src[x, y]

            # Perceptual luminance
            lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0

            # Lift overly dark background wash into balanced ink tones while keeping crisp hero darks
            # Use gentle gamma lift so the painting feels airy on rice paper
            lifted = math.pow(max(0.0, min(1.0, lum)), 0.72)
            # Slightly compress upper dark storm area near top edge so it fades gently into paper mist
            top_mist = max(0.0, (0.26 - ny) / 0.26)
            lifted = min(1.0, lifted + top_mist * top_mist * 0.42)

            # Map luminance strictly onto the five-ink + rice-paper ramp
            mr, mg, mb = _sample_ink_ramp(lifted)

            # Preserve subtle warm blush / vermillion accents without introducing out-of-palette saturation
            warm_red = (r - max(g, b)) / 255.0
            if warm_red > 0.10 and lum > 0.20:
                accent = min(0.45, (warm_red - 0.10) * 1.45)
                mr = mr * (1.0 - accent) + VERMILLION[0] * accent
                mg = mg * (1.0 - accent) + VERMILLION[1] * accent
                mb = mb * (1.0 - accent) + VERMILLION[2] * accent

            # Add uniform rice-paper fiber grain (matches InkUiArtFactory.CreateRicePaperTexture)
            paper_n1 = _smooth_noise(x / 32.0 + 4.2, y / 32.0 + 4.2, seed=7)
            paper_n2 = _smooth_noise(x / 12.0 + 9.7, y / 28.0 + 2.3, seed=19)
            grain = (paper_n1 - 0.5) * 7.5 + (paper_n2 - 0.5) * 4.5
            mr = max(0.0, min(255.0, mr + grain))
            mg = max(0.0, min(255.0, mg + grain * 0.95))
            mb = max(0.0, min(255.0, mb + grain * 0.85))

            # Organic feathered ink-wash mask so edges melt smoothly into the menu rice-paper background
            # Elliptical distance centered on the duelists (slightly below vertical center)
            dx = (nx - 0.50) / 0.48
            dy = (ny - 0.54) / 0.46
            radial = math.sqrt(dx * dx + dy * dy)
            wash_jitter = (_fbm(nx * 5.2, ny * 5.2, octaves=3, seed=41) - 0.5) * 0.22
            eff_r = radial + wash_jitter

            # Also soften rectangular bounds cleanly
            edge_x = min(nx, 1.0 - nx)
            edge_y = min(ny, 1.0 - ny)
            edge_fade = min(1.0, edge_x / 0.10) * min(1.0, edge_y / 0.10)

            if eff_r <= 0.66:
                radial_alpha = 1.0
            elif eff_r >= 1.04:
                radial_alpha = 0.0
            else:
                t = (eff_r - 0.66) / (1.04 - 0.66)
                radial_alpha = 1.0 - (t * t * (3.0 - 2.0 * t))

            # Soften very light paper pixels further toward transparency so background paper shines through
            paper_blend = max(0.0, (lifted - 0.88) / 0.12)
            alpha = radial_alpha * edge_fade * (1.0 - paper_blend * 0.35)
            # Gentle overall integration weight so UI text stays dominant
            alpha = max(0.0, min(1.0, alpha * 0.92))

            dst[x, y] = (
                int(round(mr)),
                int(round(mg)),
                int(round(mb)),
                int(round(alpha * 255.0)),
            )

    output_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(output_path)
    return output_path


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--width", type=int, default=768)
    parser.add_argument("--height", type=int, default=600)
    args = parser.parse_args()
    saved = postprocess_keyart(args.source, args.output, args.width, args.height)
    print(f"postprocessed={saved} size=({args.width}, {args.height})")


if __name__ == "__main__":
    main()
