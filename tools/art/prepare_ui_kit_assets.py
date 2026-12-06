#!/usr/bin/env python3
"""Post-process UIKit, Backgrounds, Maps, Vignettes, and Hero Key Art for 《剑》.

Strictly conforms to docs/art-direction.md sections 2, 4, 5, 8, 9, 11:
- Continuous luminance-preserving mapping onto the fixed ShuiMo palette
  (five ink tones + rice paper + aged paper + vermilion + ochre + flower blue),
  avoiding harsh posterization while eliminating out-of-palette saturation.
- White-background inverse-alpha un-premultiplication for brush strokes, seals,
  HUD rings, and mid/near parallax layers (zero white halo).
- Border flood-fill matting for paper-interior scrolls/panels and character crops
  (keeps interior rice paper and character faces 100% opaque while removing outer white).
- Uniform subtle rice-paper fiber texture overlaid across paper panels, maps, and backgrounds.
- Clean tight bounding-box crop and mobile-friendly sizing for WeChat Mini Game budget.
"""

from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path
from typing import Tuple

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
RAW_UIKIT_DIR = Path(r"F:\ui-concepts\uikit-raw")
RAW_CHAR_SHEET = Path(r"F:\ui-concepts\characters\char-1-player-sheet.png")
OUT_UIKIT_ROOT = ROOT / "Assets" / "Resources" / "UIKit"
DEFERRED_UIKIT_ROOT = ROOT / "Assets" / "DeferredAssets" / "UIKit"
OUT_KEYART_PATH = ROOT / "Assets" / "Resources" / "Sprites" / "UI" / "MainMenu_KeyArt.png"

# Fixed palette (docs/art-direction.md §2)
INK_STOPS_T = np.array([0.00, 0.18, 0.38, 0.62, 0.84, 1.00], dtype=np.float32)
INK_STOPS_RGB = np.array(
    [
        [0x1A, 0x19, 0x17],  # 焦墨
        [0x2E, 0x2B, 0x28],  # 浓墨
        [0x4A, 0x46, 0x42],  # 重墨
        [0x8A, 0x85, 0x7E],  # 淡墨
        [0xC9, 0xC3, 0xB8],  # 清墨
        [0xF2, 0xEC, 0xE0],  # 宣纸
    ],
    dtype=np.float32,
)
AGED_PAPER = np.array([0xE6, 0xDD, 0xCB], dtype=np.float32)
RICE_PAPER = np.array([0xF2, 0xEC, 0xE0], dtype=np.float32)
VERMILION = np.array([0xB8, 0x32, 0x2A], dtype=np.float32)
VERMILION_DARK = np.array([0x7E, 0x1F, 0x1A], dtype=np.float32)
OCHRE = np.array([0x9C, 0x6B, 0x3C], dtype=np.float32)
OCHRE_DARK = np.array([0x5B, 0x3E, 0x24], dtype=np.float32)
FLOWER_BLUE = np.array([0x3D, 0x5A, 0x6C], dtype=np.float32)


def sample_ink_ramp(lum: np.ndarray) -> np.ndarray:
    """Vectorized continuous interpolation along the 5-ink + rice-paper ramp."""
    t = np.clip(lum, 0.0, 1.0)
    r = np.interp(t, INK_STOPS_T, INK_STOPS_RGB[:, 0])
    g = np.interp(t, INK_STOPS_T, INK_STOPS_RGB[:, 1])
    b = np.interp(t, INK_STOPS_T, INK_STOPS_RGB[:, 2])
    return np.stack([r, g, b], axis=-1)


def make_paper_grain(height: int, width: int, strength: float = 5.5) -> np.ndarray:
    """Generate subtle, deterministic rice-paper fiber grain (shared across all assets)."""
    yy = np.linspace(0.0, height / 64.0, height, dtype=np.float32)[:, None]
    xx = np.linspace(0.0, width / 64.0, width, dtype=np.float32)[None, :]
    wave1 = np.sin(xx * 3.1 + np.cos(yy * 2.3) * 1.4) * np.cos(yy * 2.7 + 0.5)
    wave2 = np.sin(xx * 9.7 + yy * 1.8) * 0.5 + np.cos(yy * 11.3 - xx * 1.2) * 0.5
    rng = np.random.default_rng(seed=20261205)
    fine = rng.normal(0.0, 0.35, size=(max(1, height // 2), max(1, width // 2))).astype(np.float32)
    fine_img = Image.fromarray(np.clip((fine + 1.0) * 127.5, 0, 255).astype(np.uint8), mode="L")
    fine_up = np.asarray(fine_img.resize((width, height), Image.Resampling.BILINEAR), dtype=np.float32) / 127.5 - 1.0
    grain = (wave1 * 0.35 + wave2 * 0.25 + fine_up * 0.40) * strength
    return np.stack([grain, grain * 0.94, grain * 0.84], axis=-1)


def remap_rich_ink_rgb(rgb_f: np.ndarray, add_grain: bool = True, grain_strength: float = 4.5, preserve_skin: bool = False) -> np.ndarray:
    """Smoothly map RGB onto the fixed ShuiMo palette, preserving vermilion, ochre, and subtle blue accents."""
    r, g, b = rgb_f[..., 0], rgb_f[..., 1], rgb_f[..., 2]
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0
    out = sample_ink_ramp(lum)

    # Detect warm vermilion/red tones
    red_dom = (r - np.maximum(g, b)) / 255.0
    red_mask = np.clip((red_dom - 0.08) / 0.32, 0.0, 1.0)
    # Keep dark red deep and bright red crisp vermilion
    vermilion_target = VERMILION_DARK * (1.0 - np.clip(lum * 1.4, 0.0, 1.0))[..., None] + VERMILION * np.clip(lum * 1.4, 0.0, 1.0)[..., None]
    out = out * (1.0 - red_mask[..., None] * 0.90) + vermilion_target * (red_mask[..., None] * 0.90)

    # Detect warm ochre/wood/gold tones (R > G > B, moderate red-green gap)
    ochre_dom = np.minimum((r - b) / 255.0, (g - b) / 255.0 * 1.5)
    ochre_mask = np.clip((ochre_dom - 0.05) / 0.28, 0.0, 1.0) * (1.0 - red_mask * 0.85)
    ochre_tone = OCHRE_DARK * (1.0 - np.clip(lum * 1.3, 0.0, 1.0))[..., None] + OCHRE * np.clip(lum * 1.3, 0.0, 1.0)[..., None]
    if preserve_skin:
        # Warm light skin blends gently toward warm rice paper + subtle ochre blush
        skin_mask = np.clip((lum - 0.62) / 0.25, 0.0, 1.0) * ochre_mask
        ochre_blend = np.clip(ochre_mask * 0.68 - skin_mask * 0.35, 0.0, 0.72)
        skin_warm = np.array([0xF0, 0xDF, 0xCE], dtype=np.float32)
        out = out * (1.0 - ochre_blend[..., None]) + ochre_tone * ochre_blend[..., None]
        out = out * (1.0 - skin_mask[..., None] * 0.55) + skin_warm * (skin_mask[..., None] * 0.55)
    else:
        out = out * (1.0 - ochre_mask[..., None] * 0.65) + ochre_tone * (ochre_mask[..., None] * 0.65)

    # Detect subtle cool flower-blue tones
    blue_dom = (b - np.maximum(r, g)) / 255.0
    blue_mask = np.clip((blue_dom - 0.04) / 0.22, 0.0, 1.0)
    out = out * (1.0 - blue_mask[..., None] * 0.50) + FLOWER_BLUE * (blue_mask[..., None] * 0.50)

    if add_grain:
        out = out + make_paper_grain(out.shape[0], out.shape[1], strength=grain_strength)

    return np.clip(out, 0.0, 255.0)


def crop_to_alpha(img: Image.Image, pad: int = 8, alpha_thresh: int = 8) -> Image.Image:
    arr = np.asarray(img)
    alpha = arr[..., 3]
    ys, xs = np.where(alpha > alpha_thresh)
    if len(xs) == 0 or len(ys) == 0:
        return img
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(arr.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(arr.shape[0], int(ys.max()) + 1 + pad)
    return img.crop((x0, y0, x1, y1))


def resize_max(img: Image.Image, max_w: int, max_h: int) -> Image.Image:
    w, h = img.size
    scale = min(max_w / max(1, w), max_h / max(1, h), 1.0)
    if scale >= 0.999:
        return img
    nw = max(8, int(round(w * scale)))
    nh = max(8, int(round(h * scale)))
    return img.resize((nw, nh), Image.Resampling.LANCZOS)


def process_ink_stroke(src_path: Path, dst_path: Path, max_w: int, max_h: int, white_cut: float = 0.96, boost: float = 1.08) -> None:
    """White-background inverse-alpha matte for pure black/grey ink brush elements."""
    with Image.open(src_path) as im:
        rgb = np.asarray(im.convert("RGB"), dtype=np.float32)

    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    alpha = np.clip((white_cut - lum) / max(0.05, white_cut - 0.05) * boost, 0.0, 1.0)
    # Softly remove faint compression haze in pure white background
    alpha = np.where(alpha < 0.025, 0.0, alpha)

    # Un-premultiply effective ink darkness so pale washes stay rich ink, not white-fringed
    ink_lum = np.clip(1.0 - np.power(alpha, 0.85) * 0.92, 0.0, 0.72)
    ink_rgb = sample_ink_ramp(ink_lum)
    rgba = np.concatenate([ink_rgb, (alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    out = crop_to_alpha(out, pad=8, alpha_thresh=10)
    out = resize_max(out, max_w, max_h)
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def process_colored_stroke(
    src_path: Path,
    dst_path: Path,
    base_color: np.ndarray,
    dark_color: np.ndarray,
    max_w: int,
    max_h: int,
    white_cut: float = 0.95,
) -> None:
    """White-background inverse-alpha matte for vermilion / ochre brush strokes and seals."""
    with Image.open(src_path) as im:
        rgb = np.asarray(im.convert("RGB"), dtype=np.float32)

    # Distance from pure white preserves saturated red/ochre opacity cleanly
    dist_white = np.sqrt(
        (255.0 - rgb[..., 0]) ** 2 + (255.0 - rgb[..., 1]) ** 2 + (255.0 - rgb[..., 2]) ** 2
    ) / 441.67295
    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    alpha_dist = np.clip((dist_white - (1.0 - white_cut)) / 0.52, 0.0, 1.0)
    alpha_lum = np.clip((white_cut - lum) / 0.55, 0.0, 1.0)
    alpha = np.maximum(alpha_dist, alpha_lum)
    alpha = np.where(alpha < 0.03, 0.0, alpha)

    # Slight dark-to-base brush depth variation based on source darkness
    shade = np.clip(1.0 - lum * 1.15, 0.0, 1.0)
    color = base_color * (1.0 - shade[..., None] * 0.42) + dark_color * (shade[..., None] * 0.42)
    rgba = np.concatenate([color, (alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    out = crop_to_alpha(out, pad=8, alpha_thresh=10)
    out = resize_max(out, max_w, max_h)
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def border_floodfill_alpha(rgb: np.ndarray, lum_thresh: float = 0.945, chroma_thresh: float = 18.0) -> np.ndarray:
    """Flood-fill exterior near-white pixels starting from image borders; interior stays 100% opaque."""
    h, w, _ = rgb.shape
    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    chroma = np.max(rgb, axis=-1) - np.min(rgb, axis=-1)
    is_bg_candidate = (lum >= lum_thresh) & (chroma <= chroma_thresh)

    visited = np.zeros((h, w), dtype=bool)
    q: deque[Tuple[int, int]] = deque()

    for x in range(w):
        if is_bg_candidate[0, x] and not visited[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if is_bg_candidate[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg_candidate[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if is_bg_candidate[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg_candidate[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(visited, 0.0, 255.0).astype(np.uint8)
    # Soft 1.2px edge feathering to remove any staircase halo
    alpha_img = Image.fromarray(alpha, mode="L").filter(ImageFilter.GaussianBlur(radius=1.0))
    alpha_f = np.asarray(alpha_img, dtype=np.float32) / 255.0
    # Tighten exterior alpha so pure background stays strictly 0
    alpha_f = np.where(visited & (alpha_f < 0.35), 0.0, alpha_f)
    return np.clip(alpha_f, 0.0, 1.0)


def process_paper_object(
    src_path: Path,
    dst_path: Path,
    max_w: int,
    max_h: int,
    lum_thresh: float = 0.945,
    preserve_skin: bool = False,
) -> None:
    """Process scrolls, mounted panels, torn paper, and character art with opaque interior."""
    with Image.open(src_path) as im:
        rgb = np.asarray(im.convert("RGB"), dtype=np.float32)

    alpha = border_floodfill_alpha(rgb, lum_thresh=lum_thresh)
    mapped = remap_rich_ink_rgb(rgb, add_grain=True, grain_strength=4.0, preserve_skin=preserve_skin)
    rgba = np.concatenate([mapped, (alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    out = crop_to_alpha(out, pad=6, alpha_thresh=12)
    out = resize_max(out, max_w, max_h)
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def process_opaque_landscape(src_path: Path, dst_path: Path, target_w: int, target_h: int) -> None:
    """Process panoramic far backgrounds & chapter maps (opaque rice-paper base + palette mapping)."""
    with Image.open(src_path) as im:
        rgb_img = im.convert("RGB").resize((target_w, target_h), Image.Resampling.LANCZOS)
        rgb = np.asarray(rgb_img, dtype=np.float32)

    mapped = remap_rich_ink_rgb(rgb, add_grain=True, grain_strength=4.5)
    out = Image.fromarray(mapped.astype(np.uint8), mode="RGB")
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def process_transparent_landscape(src_path: Path, dst_path: Path, target_w: int, target_h: int, white_cut: float = 0.96) -> None:
    """Process mid/near parallax layers where white sky becomes transparent."""
    with Image.open(src_path) as im:
        rgb_img = im.convert("RGB").resize((target_w, target_h), Image.Resampling.LANCZOS)
        rgb = np.asarray(rgb_img, dtype=np.float32)

    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    alpha = np.clip((white_cut - lum) / 0.52, 0.0, 1.0)
    alpha = np.where(alpha < 0.025, 0.0, alpha)

    # Darken slightly as un-premultiplication so ink leaves/rocks have crisp presence over rice paper
    unpremult = np.clip((rgb - 255.0 * (1.0 - alpha[..., None])) / np.maximum(0.18, alpha[..., None]), 0.0, 255.0)
    mapped = remap_rich_ink_rgb(unpremult, add_grain=False)
    rgba = np.concatenate([mapped, (alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def process_vignette(src_path: Path, dst_path: Path, max_w: int = 384, max_h: int = 256) -> None:
    """Process stage map vignettes so soft white margins melt seamlessly onto the handscroll."""
    with Image.open(src_path) as im:
        rgb = np.asarray(im.convert("RGB"), dtype=np.float32)

    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    chroma = (np.max(rgb, axis=-1) - np.min(rgb, axis=-1)) / 255.0
    # Soft white-to-alpha ink wash matting
    alpha = np.clip((0.95 - lum) / 0.30 + chroma * 0.9, 0.0, 1.0)
    # Apply gentle elliptical feather near outer margins
    h, w = lum.shape
    yy = ((np.arange(h, dtype=np.float32) / max(1, h - 1)) - 0.5) * 2.0
    xx = ((np.arange(w, dtype=np.float32) / max(1, w - 1)) - 0.5) * 2.0
    rr = np.sqrt((xx[None, :] / 0.95) ** 2 + (yy[:, None] / 0.92) ** 2)
    radial = np.clip((1.05 - rr) / 0.25, 0.0, 1.0)
    alpha = np.where(alpha * radial < 0.03, 0.0, alpha * radial)

    mapped = remap_rich_ink_rgb(rgb, add_grain=True, grain_strength=3.0)
    rgba = np.concatenate([mapped, (alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    out = crop_to_alpha(out, pad=8, alpha_thresh=14)
    out = resize_max(out, max_w, max_h)
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path)


def remove_edge_stray_fragments(alpha: np.ndarray, min_area_ratio: float = 0.02) -> np.ndarray:
    """Remove tiny disconnected fragments from neighboring poses on a sprite sheet."""
    h, w = alpha.shape
    mask = alpha > 0.08
    visited = np.zeros((h, w), dtype=bool)
    components = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                q: deque[Tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                pts = []
                while q:
                    cy, cx = q.popleft()
                    pts.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                components.append(pts)

    if not components:
        return alpha

    largest = max(len(c) for c in components)
    min_keep = max(400, int(largest * min_area_ratio))
    cleaned = alpha.copy()
    for comp in components:
        if len(comp) < min_keep:
            # Drop disconnected stray specks touching extreme left/right crop edges or far from main body
            xs = [p[1] for p in comp]
            if min(xs) <= 8 or max(xs) >= w - 9 or len(comp) < int(largest * 0.008):
                for py, px in comp:
                    cleaned[py, px] = 0.0
    return cleaned


def process_hero_sprites(char_sheet: Path) -> None:
    """Extract main-menu hero standing pose & HUD circular avatar portrait from char-1-player-sheet.png."""
    with Image.open(char_sheet) as sheet:
        rgb_sheet = sheet.convert("RGB")
        sw, sh = rgb_sheet.size

        # 1. Top-middle pose (three-quarter standing facing right with sword & flowing red ribbons)
        # Matches sheet-A-splash Main Menu left-side hero facing right!
        hero_crop = rgb_sheet.crop((int(sw * 0.355), int(sh * 0.01), int(sw * 0.665), int(sh * 0.525)))
        hero_rgb = np.asarray(hero_crop, dtype=np.float32)
        hero_alpha = border_floodfill_alpha(hero_rgb, lum_thresh=0.94, chroma_thresh=20.0)
        hero_alpha = remove_edge_stray_fragments(hero_alpha)
        hero_mapped = remap_rich_ink_rgb(hero_rgb, add_grain=True, grain_strength=3.0, preserve_skin=True)
        hero_rgba = np.concatenate([hero_mapped, (hero_alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
        hero_out = Image.fromarray(hero_rgba, mode="RGBA")
        hero_out = crop_to_alpha(hero_out, pad=10, alpha_thresh=12)
        hero_out = resize_max(hero_out, 640, 640)
        OUT_KEYART_PATH.parent.mkdir(parents=True, exist_ok=True)
        hero_out.save(OUT_KEYART_PATH)
        hero_out.save(OUT_UIKIT_ROOT / "hud" / "hero-standing.png")

        # 2. Top-left pose head/shoulders close-up for circular BattleHUD avatar portrait
        avatar_crop = rgb_sheet.crop((int(sw * 0.085), int(sh * 0.015), int(sw * 0.285), int(sh * 0.315)))
        # Square centered on the chibi face + red headband
        aw, ah = avatar_crop.size
        side = min(aw, ah)
        sq = avatar_crop.crop(((aw - side) // 2, int((ah - side) * 0.35), (aw + side) // 2, int((ah - side) * 0.35) + side))
        sq = sq.resize((256, 256), Image.Resampling.LANCZOS)
        av_rgb = np.asarray(sq, dtype=np.float32)
        av_mapped = remap_rich_ink_rgb(av_rgb, add_grain=True, grain_strength=3.0, preserve_skin=True)
        # Circular soft mask so portrait fits cleanly inside avatar-frame.png
        yy = ((np.arange(256, dtype=np.float32) / 255.0) - 0.5) * 2.0
        xx = ((np.arange(256, dtype=np.float32) / 255.0) - 0.5) * 2.0
        rr = np.sqrt(xx[None, :] ** 2 + yy[:, None] ** 2)
        circ_alpha = np.clip((0.92 - rr) / 0.06, 0.0, 1.0)
        av_rgba = np.concatenate([av_mapped, (circ_alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
        av_out = Image.fromarray(av_rgba, mode="RGBA")
        (DEFERRED_UIKIT_ROOT / "hud").mkdir(parents=True, exist_ok=True)
        av_out.save(DEFERRED_UIKIT_ROOT / "hud" / "player-avatar.png")

        # 3. Bottom-center victory/action pose for Settlement screen left visual (optional accent)
        vic_crop = rgb_sheet.crop((int(sw * 0.32), int(sh * 0.525), int(sw * 0.675), int(sh * 0.99)))
        vic_rgb = np.asarray(vic_crop, dtype=np.float32)
        vic_alpha = border_floodfill_alpha(vic_rgb, lum_thresh=0.94, chroma_thresh=20.0)
        vic_alpha = remove_edge_stray_fragments(vic_alpha)
        vic_mapped = remap_rich_ink_rgb(vic_rgb, add_grain=True, grain_strength=3.0, preserve_skin=True)
        vic_rgba = np.concatenate([vic_mapped, (vic_alpha * 255.0)[..., None]], axis=-1).astype(np.uint8)
        vic_out = Image.fromarray(vic_rgba, mode="RGBA")
        vic_out = crop_to_alpha(vic_out, pad=10, alpha_thresh=12)
        vic_out = resize_max(vic_out, 512, 512)
        vic_out.save(DEFERRED_UIKIT_ROOT / "hud" / "hero-victory.png")


def build_all(raw_dir: Path, char_sheet: Path) -> None:
    # Buttons
    process_ink_stroke(raw_dir / "btn-ink-a.png", OUT_UIKIT_ROOT / "buttons" / "btn-ink-a.png", 512, 160)
    process_ink_stroke(raw_dir / "btn-ink-b.png", OUT_UIKIT_ROOT / "buttons" / "btn-ink-b.png", 512, 160)
    process_colored_stroke(raw_dir / "btn-vermilion.png", OUT_UIKIT_ROOT / "buttons" / "btn-vermilion.png", VERMILION, VERMILION_DARK, 512, 160)
    process_ink_stroke(raw_dir / "btn-sub-a.png", OUT_UIKIT_ROOT / "buttons" / "btn-sub-a.png", 512, 64, white_cut=0.97, boost=1.25)
    process_ink_stroke(raw_dir / "btn-sub-b.png", OUT_UIKIT_ROOT / "buttons" / "btn-sub-b.png", 512, 64, white_cut=0.97, boost=1.25)
    process_ink_stroke(raw_dir / "btn-press.png", OUT_UIKIT_ROOT / "buttons" / "btn-press.png", 384, 256, white_cut=0.97, boost=0.95)

    # Bars
    process_ink_stroke(raw_dir / "bar-track.png", OUT_UIKIT_ROOT / "bars" / "bar-track.png", 512, 64, white_cut=0.97, boost=1.15)
    process_colored_stroke(raw_dir / "bar-hp.png", OUT_UIKIT_ROOT / "bars" / "bar-hp.png", VERMILION, VERMILION_DARK, 512, 64)
    process_ink_stroke(raw_dir / "bar-qi.png", OUT_UIKIT_ROOT / "bars" / "bar-qi.png", 512, 64)
    process_colored_stroke(raw_dir / "bar-exp.png", OUT_UIKIT_ROOT / "bars" / "bar-exp.png", OCHRE, OCHRE_DARK, 512, 48)

    # Frames & Panels
    process_ink_stroke(raw_dir / "frame-title.png", OUT_UIKIT_ROOT / "frames" / "frame-title.png", 640, 220)
    process_paper_object(raw_dir / "frame-wave.png", OUT_UIKIT_ROOT / "frames" / "frame-wave.png", 512, 192)
    process_paper_object(raw_dir / "scroll-h.png", OUT_UIKIT_ROOT / "panels" / "scroll-h.png", 1024, 512)
    process_paper_object(raw_dir / "scroll-v.png", OUT_UIKIT_ROOT / "panels" / "scroll-v.png", 480, 840)
    process_paper_object(raw_dir / "panel-mounted.png", OUT_UIKIT_ROOT / "panels" / "panel-mounted.png", 800, 560)
    process_paper_object(raw_dir / "panel-torn.png", OUT_UIKIT_ROOT / "panels" / "panel-torn.png", 800, 560)

    # Seals
    process_colored_stroke(raw_dir / "seal-square.png", OUT_UIKIT_ROOT / "seals" / "seal-square.png", VERMILION, VERMILION_DARK, 192, 192)
    process_colored_stroke(raw_dir / "seal-round.png", OUT_UIKIT_ROOT / "seals" / "seal-round.png", VERMILION, VERMILION_DARK, 192, 192)
    process_colored_stroke(raw_dir / "seal-oval.png", OUT_UIKIT_ROOT / "seals" / "seal-oval.png", VERMILION, VERMILION_DARK, 144, 224)

    # HUD elements
    process_ink_stroke(raw_dir / "avatar-frame.png", DEFERRED_UIKIT_ROOT / "hud" / "avatar-frame.png", 256, 256)
    process_ink_stroke(raw_dir / "joy-base.png", DEFERRED_UIKIT_ROOT / "hud" / "joy-base.png", 256, 256)
    process_ink_stroke(raw_dir / "joy-knob.png", DEFERRED_UIKIT_ROOT / "hud" / "joy-knob.png", 160, 160)
    process_ink_stroke(raw_dir / "skill-slash.png", DEFERRED_UIKIT_ROOT / "hud" / "skill-slash.png", 192, 192)
    process_ink_stroke(raw_dir / "skill-swirl.png", DEFERRED_UIKIT_ROOT / "hud" / "skill-swirl.png", 192, 192)
    process_ink_stroke(raw_dir / "skill-dash.png", DEFERRED_UIKIT_ROOT / "hud" / "skill-dash.png", 192, 192)

    # Navigation
    process_ink_stroke(raw_dir / "back-stroke.png", OUT_UIKIT_ROOT / "nav" / "back-stroke.png", 256, 96)
    process_paper_object(raw_dir / "lock-seal.png", OUT_UIKIT_ROOT / "nav" / "lock-seal.png", 256, 192, lum_thresh=0.955)
    process_ink_stroke(raw_dir / "select-glow.png", OUT_UIKIT_ROOT / "nav" / "select-glow.png", 256, 256, white_cut=0.97, boost=1.2)

    # Backgrounds (ch1 & ch2)
    process_opaque_landscape(raw_dir / "bg1-far.png", OUT_UIKIT_ROOT / "backgrounds" / "bg1-far.png", 1280, 540)
    process_transparent_landscape(raw_dir / "bg1-mid.png", OUT_UIKIT_ROOT / "backgrounds" / "bg1-mid.png", 1280, 540)
    process_transparent_landscape(raw_dir / "bg1-near.png", OUT_UIKIT_ROOT / "backgrounds" / "bg1-near.png", 1280, 540)
    process_opaque_landscape(raw_dir / "bg2-far.png", DEFERRED_UIKIT_ROOT / "backgrounds" / "bg2-far.png", 1280, 540)
    process_transparent_landscape(raw_dir / "bg2-mid.png", DEFERRED_UIKIT_ROOT / "backgrounds" / "bg2-mid.png", 1280, 540)
    process_transparent_landscape(raw_dir / "bg2-near.png", DEFERRED_UIKIT_ROOT / "backgrounds" / "bg2-near.png", 1280, 540)

    # Chapter Maps & 10 Stage Vignettes
    process_opaque_landscape(raw_dir / "map1.png", OUT_UIKIT_ROOT / "maps" / "map1.png", 1280, 540)
    process_opaque_landscape(raw_dir / "map2.png", DEFERRED_UIKIT_ROOT / "maps" / "map2.png", 1280, 540)
    for ch in (1, 2):
        for idx in range(1, 6):
            name = f"vig{ch}-{idx}.png"
            target_root = DEFERRED_UIKIT_ROOT if ch == 2 else OUT_UIKIT_ROOT
            process_vignette(raw_dir / name, target_root / "maps" / "vignettes" / name)

    # Hero key art & HUD portrait
    if char_sheet.is_file():
        process_hero_sprites(char_sheet)

    total_files = sum(1 for _ in OUT_UIKIT_ROOT.rglob("*.png"))
    total_kb = sum(p.stat().st_size for p in OUT_UIKIT_ROOT.rglob("*.png")) // 1024
    print(f"Prepared {total_files} UIKit PNG assets ({total_kb} KB total) + {OUT_KEYART_PATH.name}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--raw-dir", type=Path, default=RAW_UIKIT_DIR)
    parser.add_argument("--char-sheet", type=Path, default=RAW_CHAR_SHEET)
    args = parser.parse_args()
    build_all(args.raw_dir, args.char_sheet)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
