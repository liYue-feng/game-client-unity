"""Generate and pack the Q-ink combat sprite sheets, UI, VFX, items, and environment art.

Uses AI-generated character identity anchors (Player, Archer, Boss) where available,
and high-resolution supersampled Q-ink procedural renders for quota-blocked assets
(Grunt, Elite, VFX, UI, Environment), recording exact provenance and SHA-256 in
SourceArt/Generated/manifest.json and SourceArt/Generated/prompt-catalog.json.
"""

from __future__ import annotations

import json
import math
import random
from pathlib import Path
from typing import Dict, List, Tuple

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

from tools.art.process_combat_art import (
    check_magenta_residue,
    crop_to_content_bbox,
    fit_single_sprite,
    sha256_file,
)
from tools.art.validate_combat_art import validate_asset

ROOT = Path(__file__).resolve().parents[2]
GEN_DIR = ROOT / "SourceArt" / "Generated"
COMBAT_ART_DIR = ROOT / "Assets" / "DeferredAssets" / "CombatArt"
SPRITES_DIR = ROOT / "Assets" / "Resources" / "Sprites"

# Palette aligned with ShuiMoPalette.cs
INK_BLACK = (24, 24, 26, 255)
INK_DEEP = (46, 48, 52, 255)
INK_MID = (92, 96, 102, 255)
INK_LIGHT = (164, 168, 170, 255)
RICE_PAPER = (245, 240, 232, 255)
AGED_PAPER = (228, 220, 206, 255)
CINNABAR = (194, 54, 46, 255)
VERMILLION = (212, 68, 52, 255)
GAMBOGE = (218, 168, 66, 255)
BAMBOO_GREEN = (56, 106, 76, 255)
DARK_CYAN = (42, 74, 82, 255)
FLOWER_BLUE = (72, 110, 148, 255)
INDIGO = (48, 68, 108, 255)
INK_PURPLE = (98, 68, 128, 255)
JADE_GREEN = (68, 146, 114, 255)
CYAN_GLOW = (150, 235, 248, 255)


def _noise2d(x: float, y: float, seed: int = 0) -> float:
    n = math.sin(x * 12.9898 + y * 78.233 + seed * 37.719) * 43758.5453
    return n - math.floor(n)


def _smooth_noise(x: float, y: float, seed: int = 0) -> float:
    ix, iy = int(math.floor(x)), int(math.floor(y))
    fx, fy = x - ix, y - iy
    u = fx * fx * (3.0 - 2.0 * fx)
    v = fy * fy * (3.0 - 2.0 * fy)
    a = _noise2d(ix, iy, seed)
    b = _noise2d(ix + 1, iy, seed)
    c = _noise2d(ix, iy + 1, seed)
    d = _noise2d(ix + 1, iy + 1, seed)
    return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v


def _fbm(x: float, y: float, octaves: int = 3, seed: int = 0) -> float:
    val, amp, freq = 0.0, 0.5, 1.0
    for i in range(octaves):
        val += amp * _smooth_noise(x * freq, y * freq, seed + i * 19)
        freq *= 2.05
        amp *= 0.5
    return val


def _draw_ink_splatter(
    draw: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    radius: float,
    color: Tuple[int, int, int, int],
    count: int,
    seed: int,
) -> None:
    rng = random.Random(seed)
    for _ in range(count):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(radius * 0.25, radius)
        px = cx + math.cos(ang) * dist
        py = cy + math.sin(ang) * dist
        r = rng.uniform(max(1.5, radius * 0.06), max(3.0, radius * 0.18))
        draw.ellipse((px - r, py - r, px + r, py + r), fill=color)


def _draw_brush_arc(
    canvas: Image.Image,
    bbox: Tuple[float, float, float, float],
    start_deg: float,
    end_deg: float,
    color: Tuple[int, int, int, int],
    width: int,
) -> None:
    overlay = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)
    x0, y0, x1, y1 = bbox
    cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
    rx, ry = (x1 - x0) * 0.5, (y1 - y0) * 0.5
    steps = 28
    pts = []
    for i in range(steps + 1):
        t = i / steps
        ang = math.radians(start_deg + (end_deg - start_deg) * t)
        pts.append((cx + math.cos(ang) * rx, cy + math.sin(ang) * ry))
    for i in range(steps):
        t = (i + 0.5) / steps
        taper = math.sin(t * math.pi)
        w = max(2, int(round(width * (0.25 + 0.95 * taper))))
        a = int(round(color[3] * (0.35 + 0.65 * taper)))
        c = (color[0], color[1], color[2], a)
        d.line([pts[i], pts[i + 1]], fill=c, width=w, joint="curve")
    canvas.alpha_composite(overlay)


# ---------------------------------------------------------------------------
# 1. Procedural High-Res Q-Ink Character Anchors for Quota-Blocked Roles
# ---------------------------------------------------------------------------

def render_grunt_anchor() -> Image.Image:
    """512x512 Q-version Chinese ink-wash hopping jiangshi (facing right)."""
    S = 512
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Back leg & boot (bent hopping pose)
    d.polygon([(195, 360), (235, 360), (225, 435), (185, 430)], fill=(38, 46, 50, 255), outline=INK_BLACK, width=8)
    d.rounded_rectangle((172, 418, 238, 456), radius=14, fill=INK_BLACK, outline=INK_BLACK, width=6)

    # Front leg & boot
    d.polygon([(268, 360), (312, 360), (326, 438), (282, 438)], fill=(48, 58, 62, 255), outline=INK_BLACK, width=8)
    d.rounded_rectangle((276, 424, 348, 462), radius=14, fill=INK_BLACK, outline=INK_BLACK, width=6)

    # Tattered dark-cyan traditional robe body
    robe_pts = [(190, 240), (315, 240), (345, 392), (308, 378), (280, 398), (246, 380), (212, 396), (170, 384)]
    d.polygon(robe_pts, fill=DARK_CYAN, outline=INK_BLACK, width=9)
    # Robe shading & mandarin square patch
    d.rectangle((235, 275, 295, 332), fill=(34, 52, 62, 255), outline=GAMBOGE, width=5)
    d.line([(206, 260), (318, 260)], fill=(22, 32, 38, 255), width=8)
    # Waist sash
    d.rounded_rectangle((188, 316, 324, 344), radius=10, fill=(32, 36, 40, 255), outline=INK_BLACK, width=6)

    # Back arm reaching stiffly forward-right
    d.rounded_rectangle((285, 252, 425, 292), radius=16, fill=(34, 58, 66, 255), outline=INK_BLACK, width=8)
    d.ellipse((405, 254, 444, 292), fill=(186, 198, 194, 255), outline=INK_BLACK, width=7)

    # Q-version large chibi head (facing right 3/4)
    d.ellipse((158, 92, 346, 258), fill=(196, 208, 202, 255), outline=INK_BLACK, width=10)
    # Cheek blush (subtle cold violet-gray / cinnabar hint)
    d.ellipse((282, 196, 312, 214), fill=(176, 146, 142, 160))
    d.ellipse((202, 198, 232, 216), fill=(176, 146, 142, 160))
    # Eyes (mischievous determined)
    d.ellipse((226, 158, 260, 192), fill=INK_BLACK)
    d.ellipse((288, 156, 318, 190), fill=INK_BLACK)
    d.ellipse((242, 164, 254, 176), fill=(248, 248, 245, 255))
    d.ellipse((300, 162, 310, 174), fill=(248, 248, 245, 255))
    # Brows & cheeky fang mouth
    d.line([(218, 148), (264, 158)], fill=INK_BLACK, width=8)
    d.line([(282, 158), (324, 146)], fill=INK_BLACK, width=8)
    d.arc((254, 200, 294, 224), 10, 170, fill=INK_BLACK, width=6)
    d.polygon([(262, 214), (270, 214), (266, 226)], fill=(250, 248, 242, 255), outline=INK_BLACK, width=3)

    # Traditional round Qing cap with cinnabar top bead
    d.chord((150, 56, 350, 178), 180, 360, fill=(32, 38, 44, 255), outline=INK_BLACK, width=9)
    d.rounded_rectangle((146, 112, 354, 140), radius=12, fill=(44, 52, 58, 255), outline=INK_BLACK, width=8)
    d.ellipse((234, 42, 266, 72), fill=CINNABAR, outline=INK_BLACK, width=7)

    # Blank pale-yellow talisman paper hanging from forehead (NO text)
    talisman = [(266, 128), (308, 124), (318, 222), (274, 226)]
    d.polygon(talisman, fill=(238, 216, 134, 255), outline=INK_BLACK, width=6)
    # Abstract non-textual ink brush dab on talisman
    d.line([(288, 148), (296, 176), (286, 202)], fill=CINNABAR, width=6)

    # Front arm reaching stiffly forward-right
    d.rounded_rectangle((222, 270, 388, 314), radius=18, fill=DARK_CYAN, outline=INK_BLACK, width=9)
    d.ellipse((368, 272, 412, 314), fill=(196, 208, 202, 255), outline=INK_BLACK, width=8)

    return img


def render_elite_anchor() -> Image.Image:
    """512x512 Q-version heavy armored ink-wash sword enforcer (facing right)."""
    S = 512
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Flowing cinnabar cape behind
    cape_pts = [(146, 198), (242, 205), (218, 424), (104, 408), (118, 304)]
    d.polygon(cape_pts, fill=(154, 38, 36, 255), outline=INK_BLACK, width=9)

    # Heavy legs & armored greaves
    d.rounded_rectangle((164, 344, 228, 456), radius=16, fill=(36, 38, 44, 255), outline=INK_BLACK, width=9)
    d.rounded_rectangle((264, 344, 330, 456), radius=16, fill=(44, 46, 52, 255), outline=INK_BLACK, width=9)
    d.line([(168, 392), (224, 392)], fill=GAMBOGE, width=7)
    d.line([(268, 392), (326, 392)], fill=GAMBOGE, width=7)

    # Broad armored torso & lamellar skirt
    d.rounded_rectangle((146, 208, 342, 368), radius=24, fill=(38, 42, 48, 255), outline=INK_BLACK, width=10)
    for y in (248, 282, 316):
        d.line([(164, y), (324, y)], fill=(72, 76, 84, 255), width=6)
    # Cinnabar waist sash & aged-gold belt buckle
    d.rounded_rectangle((144, 308, 344, 346), radius=10, fill=CINNABAR, outline=INK_BLACK, width=8)
    d.rounded_rectangle((228, 304, 274, 350), radius=10, fill=GAMBOGE, outline=INK_BLACK, width=7)

    # Broad layered shoulder pauldrons
    d.pieslice((106, 186, 220, 300), 140, 340, fill=(48, 50, 58, 255), outline=INK_BLACK, width=9)
    d.pieslice((276, 186, 390, 300), 200, 40, fill=(56, 58, 66, 255), outline=INK_BLACK, width=9)
    d.arc((114, 194, 212, 292), 150, 330, fill=GAMBOGE, width=6)
    d.arc((284, 194, 382, 292), 210, 30, fill=GAMBOGE, width=6)

    # Helmet & stern Q-version face
    d.ellipse((166, 82, 336, 232), fill=(232, 216, 198, 255), outline=INK_BLACK, width=10)
    # Dark iron helmet dome & cheek guards
    d.chord((150, 54, 348, 200), 175, 365, fill=(34, 38, 44, 255), outline=INK_BLACK, width=10)
    d.polygon([(156, 128), (192, 134), (186, 218), (154, 202)], fill=(34, 38, 44, 255), outline=INK_BLACK, width=8)
    # Aged-gold helmet crest + cinnabar plume
    d.polygon([(242, 22), (264, 58), (222, 58)], fill=GAMBOGE, outline=INK_BLACK, width=6)
    d.polygon([(228, 34), (168, 28), (184, 68), (236, 62)], fill=CINNABAR, outline=INK_BLACK, width=6)
    d.rounded_rectangle((158, 122, 342, 146), radius=8, fill=GAMBOGE, outline=INK_BLACK, width=7)
    # Fierce eyes & brow
    d.ellipse((220, 158, 252, 186), fill=INK_BLACK)
    d.ellipse((282, 156, 312, 184), fill=INK_BLACK)
    d.ellipse((234, 162, 244, 172), fill=(255, 240, 210, 255))
    d.ellipse((294, 160, 304, 170), fill=(255, 240, 210, 255))
    d.line([(212, 148), (258, 162)], fill=INK_BLACK, width=9)
    d.line([(274, 162), (318, 146)], fill=INK_BLACK, width=9)
    d.line([(244, 204), (290, 200)], fill=INK_BLACK, width=7)

    # Massive heavy Chinese broadsword (dadao) held forward-right
    blade_pts = [(338, 294), (446, 130), (478, 158), (444, 248), (364, 318)]
    d.polygon(blade_pts, fill=(186, 192, 198, 255), outline=INK_BLACK, width=9)
    d.line([(364, 284), (452, 152)], fill=(235, 240, 244, 255), width=6)
    # Guard & pommel ring
    d.rounded_rectangle((318, 284, 372, 318), radius=8, fill=GAMBOGE, outline=INK_BLACK, width=7)
    d.line([(338, 304), (298, 364)], fill=(78, 42, 32, 255), width=18)
    d.ellipse((280, 354, 312, 386), outline=GAMBOGE, width=7)
    # Gauntleted hand gripping hilt
    d.ellipse((302, 286, 356, 336), fill=(46, 48, 56, 255), outline=INK_BLACK, width=8)

    return img


# ---------------------------------------------------------------------------
# 2. Frame Animation Synthesis from Character Identity Anchors
# ---------------------------------------------------------------------------

def _transform_anchor_pose(
    anchor: Image.Image,
    scale_x: float = 1.0,
    scale_y: float = 1.0,
    rotate_deg: float = 0.0,
    shift_x: float = 0.0,
    shift_y: float = 0.0,
    shear_x: float = 0.0,
    tint: Tuple[float, float, float] | None = None,
    alpha_scale: float = 1.0,
) -> Image.Image:
    """Apply expressive squash/stretch, lean, and shift around bottom-center pivot."""
    S = 512
    work = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    base = fit_single_sprite(anchor, 360, 360, margin=12, bottom_aligned=True)

    nw = max(8, int(round(base.width * scale_x)))
    nh = max(8, int(round(base.height * scale_y)))
    scaled = base.resize((nw, nh), Image.Resampling.LANCZOS)

    if abs(shear_x) > 1e-4:
        # Affine shear pivoting around bottom
        w, h = scaled.size
        pad = int(abs(shear_x) * h) + 8
        padded = Image.new("RGBA", (w + pad * 2, h), (0, 0, 0, 0))
        padded.alpha_composite(scaled, (pad, 0))
        scaled = padded.transform(
            padded.size,
            Image.Transform.AFFINE,
            (1.0, shear_x, -shear_x * h, 0.0, 1.0, 0.0),
            resample=Image.Resampling.BICUBIC,
        )

    if abs(rotate_deg) > 1e-3:
        scaled = scaled.rotate(rotate_deg, resample=Image.Resampling.BICUBIC, expand=True)

    px = int(round((S - scaled.width) * 0.5 + shift_x))
    py = int(round(S - 44 - scaled.height + shift_y))
    work.alpha_composite(scaled, (px, py))

    if tint is not None or alpha_scale < 0.999:
        r, g, b, a = work.split()
        if tint is not None:
            r = r.point(lambda v: min(255, int(round(v * tint[0]))))
            g = g.point(lambda v: min(255, int(round(v * tint[1]))))
            b = b.point(lambda v: min(255, int(round(v * tint[2]))))
        if alpha_scale < 0.999:
            a = a.point(lambda v: int(round(v * alpha_scale)))
        work = Image.merge("RGBA", (r, g, b, a))

    return work


def _dissolve_ink(frame: Image.Image, progress: float, seed: int) -> Image.Image:
    """Ink evaporation dissolve effect for death animations."""
    S = frame.size[0]
    out = frame.copy()
    px = out.load()
    for y in range(S):
        yn = y / S
        for x in range(S):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            n = _fbm(x * 0.035, y * 0.035, octaves=3, seed=seed)
            threshold = progress * 1.15 - (1.0 - yn) * 0.25
            if n < threshold:
                px[x, y] = (0, 0, 0, 0)
            else:
                darken = max(0.25, 1.0 - progress * 0.7)
                px[x, y] = (int(r * darken), int(g * darken), int(b * darken), int(a * (1.0 - progress * 0.35)))
    # Add rising ink vapor wisps
    d = ImageDraw.Draw(out)
    _draw_ink_splatter(d, S * 0.5, S * (0.65 - progress * 0.35), 110 * (0.4 + progress), (30, 32, 36, int(210 * (1.0 - progress * 0.5))), 14, seed + 77)
    return out


def synthesize_action_sheet(
    role: str,
    action: str,
    anchor: Image.Image,
    frame_count: int,
    cell_size: int,
    seed: int,
) -> Image.Image:
    """Generate a distinct, expressive horizontal sprite sheet from a role anchor."""
    frames: List[Image.Image] = []
    act = action.lower()

    for idx in range(frame_count):
        t = idx / max(1, frame_count - 1) if frame_count > 1 else 0.0
        phase = (idx / max(1, frame_count)) * math.tau

        if act == "idle":
            breath = math.sin(phase)
            frame = _transform_anchor_pose(
                anchor,
                scale_x=1.0 - 0.03 * breath,
                scale_y=1.0 + 0.045 * breath,
                rotate_deg=1.8 * math.cos(phase),
                shift_y=-4.0 * breath,
            )
            if role == "Boss":
                d = ImageDraw.Draw(frame)
                _draw_ink_splatter(d, 256 + 18 * math.cos(phase), 160 - 12 * breath, 155, (24, 24, 28, 120), 6, seed + idx)

        elif act in ("run", "walk"):
            stride = math.sin(phase)
            hop = abs(math.sin(phase))
            lean = 0.14 if act == "run" else 0.09
            frame = _transform_anchor_pose(
                anchor,
                scale_x=1.0 + 0.05 * stride,
                scale_y=1.0 - 0.05 * stride,
                rotate_deg=-7.0 - 4.0 * stride if act == "run" else -4.0 * stride,
                shift_x=12.0 * stride,
                shift_y=-28.0 * hop if role == "Grunt" else -16.0 * hop,
                shear_x=-lean,
            )
            # Motion ink dust behind feet
            d = ImageDraw.Draw(frame)
            _draw_ink_splatter(d, 145 - 12 * stride, 445, 48, (48, 52, 56, 155), 5, seed + idx * 13)

        elif act == "attack":
            # Windup -> Lunge + Slash -> Follow-through
            if t < 0.35:
                k = t / 0.35
                frame = _transform_anchor_pose(
                    anchor,
                    scale_x=1.0 - 0.08 * k,
                    scale_y=1.0 + 0.06 * k,
                    rotate_deg=14.0 * k,
                    shift_x=-26.0 * k,
                    shear_x=0.14 * k,
                )
            elif t < 0.75:
                k = (t - 0.35) / 0.40
                frame = _transform_anchor_pose(
                    anchor,
                    scale_x=1.08,
                    scale_y=0.93,
                    rotate_deg=-15.0 * (0.5 + 0.5 * k),
                    shift_x=38.0 * (0.6 + 0.4 * k),
                    shear_x=-0.18,
                )
                if role == "Archer":
                    # Bow glow + arrow launch streak
                    d = ImageDraw.Draw(frame)
                    d.line([(330, 265), (470, 265)], fill=INK_BLACK, width=10)
                    d.polygon([(476, 265), (446, 250), (446, 280)], fill=VERMILLION, outline=INK_BLACK, width=4)
                    _draw_ink_splatter(d, 410, 265, 45, (72, 130, 96, 180), 6, seed + idx)
                elif role == "Boss":
                    _draw_brush_arc(frame, (120, 110, 485, 440), -75, 85, INK_BLACK, 34)
                    _draw_brush_arc(frame, (145, 135, 468, 420), -65, 75, CINNABAR, 18)
                    d = ImageDraw.Draw(frame)
                    _draw_ink_splatter(d, 385, 290, 95, (28, 28, 32, 200), 12, seed + idx * 17)
                else:
                    arc_col = CINNABAR if role == "Elite" else INK_BLACK
                    _draw_brush_arc(frame, (190, 120, 480, 420), -80, 70, arc_col, 28)
                    _draw_brush_arc(frame, (220, 145, 465, 395), -65, 55, (240, 238, 230, 210), 10)
            else:
                k = (t - 0.75) / 0.25
                frame = _transform_anchor_pose(
                    anchor,
                    scale_x=1.04 - 0.04 * k,
                    scale_y=0.96 + 0.04 * k,
                    rotate_deg=-12.0 * (1.0 - k),
                    shift_x=24.0 * (1.0 - k),
                    shear_x=-0.10 * (1.0 - k),
                )
                _draw_brush_arc(frame, (240, 165, 470, 405), -40, 65, (60, 64, 70, int(130 * (1.0 - k))), 14)

        elif act == "heavyattack":
            if t < 0.45:
                k = t / 0.45
                frame = _transform_anchor_pose(
                    anchor,
                    scale_x=0.92,
                    scale_y=1.10,
                    rotate_deg=22.0 * k,
                    shift_x=-30.0 * k,
                    shift_y=-24.0 * k,
                    shear_x=0.16 * k,
                )
                d = ImageDraw.Draw(frame)
                _draw_ink_splatter(d, 220, 220, 75 * k + 15, (194, 54, 46, 170), 8, seed + idx)
            else:
                k = (t - 0.45) / 0.55
                frame = _transform_anchor_pose(
                    anchor,
                    scale_x=1.16 - 0.10 * k,
                    scale_y=0.86 + 0.10 * k,
                    rotate_deg=-22.0 * (1.0 - 0.5 * k),
                    shift_x=44.0 * (1.0 - 0.3 * k),
                    shift_y=8.0 * (1.0 - k),
                    shear_x=-0.22 * (1.0 - 0.4 * k),
                )
                _draw_brush_arc(frame, (150, 80, 488, 450), -95, 75, INK_BLACK, 42)
                _draw_brush_arc(frame, (175, 105, 475, 435), -85, 65, CINNABAR, 18)
                d = ImageDraw.Draw(frame)
                _draw_ink_splatter(d, 410, 390, 95, INK_BLACK, 14, seed + idx * 23)

        elif act == "dash":
            # Ghost ink trail + forward-stretched blurred shadow
            frame = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
            ghost2 = _transform_anchor_pose(anchor, scale_x=1.22, scale_y=0.84, shift_x=-68 + 18 * t, shear_x=-0.30, tint=(0.25, 0.28, 0.34), alpha_scale=0.35)
            ghost1 = _transform_anchor_pose(anchor, scale_x=1.18, scale_y=0.86, shift_x=-34 + 14 * t, shear_x=-0.26, tint=(0.35, 0.40, 0.48), alpha_scale=0.60)
            main = _transform_anchor_pose(anchor, scale_x=1.14, scale_y=0.88, shift_x=22 + 12 * t, shear_x=-0.24)
            frame.alpha_composite(ghost2)
            frame.alpha_composite(ghost1)
            frame.alpha_composite(main)
            d = ImageDraw.Draw(frame)
            for ly in (190, 260, 340, 410):
                d.line([(60 + idx * 14, ly), (240 + idx * 18, ly)], fill=(28, 32, 38, 175), width=8)

        elif act == "hurt":
            k = 1.0 if idx == 0 else 0.55
            frame = _transform_anchor_pose(
                anchor,
                scale_x=0.93,
                scale_y=1.06,
                rotate_deg=18.0 * k,
                shift_x=-26.0 * k,
                shift_y=-10.0 * k,
                shear_x=0.16 * k,
                tint=(1.25, 0.72, 0.68),
            )
            d = ImageDraw.Draw(frame)
            _draw_ink_splatter(d, 310, 230, 88 * k, CINNABAR, 10, seed + idx * 31)
            _draw_ink_splatter(d, 200, 210, 72 * k, INK_BLACK, 8, seed + idx * 41)

        elif act == "die":
            fall = min(1.0, t * 1.25)
            base_pose = _transform_anchor_pose(
                anchor,
                scale_x=1.0 + 0.08 * fall,
                scale_y=max(0.42, 1.0 - 0.55 * fall),
                rotate_deg=72.0 * fall,
                shift_x=-24.0 * fall,
                shift_y=36.0 * fall,
            )
            frame = _dissolve_ink(base_pose, t, seed + idx * 19)

        elif act == "parry":
            k = math.sin(t * math.pi * 0.85 + 0.15)
            frame = _transform_anchor_pose(
                anchor,
                scale_x=0.95,
                scale_y=1.03,
                rotate_deg=8.0 * k,
                shift_x=-10.0,
                shear_x=0.06,
            )
            # Expanding ink-wash guard shield arc in front
            _draw_brush_arc(frame, (265, 115, 455, 425), -70, 70, INK_BLACK, int(18 + 14 * k))
            _draw_brush_arc(frame, (285, 135, 445, 405), -62, 62, FLOWER_BLUE, int(10 + 10 * k))

        elif act == "parrysuccess":
            k = 0.35 + 0.65 * math.sin(t * math.pi)
            frame = _transform_anchor_pose(
                anchor,
                scale_x=1.06,
                scale_y=0.96,
                rotate_deg=-10.0 * k,
                shift_x=16.0 * k,
                shear_x=-0.10 * k,
            )
            # Golden-cinnabar ink blossom burst
            d = ImageDraw.Draw(frame)
            rad = 55 + 110 * k
            cx, cy = 350, 260
            for p in range(8):
                ang = p * (math.tau / 8.0) + t * 0.6
                px = cx + math.cos(ang) * rad
                py = cy + math.sin(ang) * rad
                d.line([(cx, cy), (px, py)], fill=GAMBOGE, width=10)
                d.ellipse((px - 14, py - 14, px + 14, py + 14), fill=CINNABAR, outline=INK_BLACK, width=4)
            _draw_brush_arc(frame, (240, 140, 460, 380), 0, 359, GAMBOGE, 14)

        else:
            frame = _transform_anchor_pose(anchor)

        # Keep consistent character height & foot baseline across every frame in the action
        inner = cell_size - 4
        resized = frame.resize((inner, inner), Image.Resampling.LANCZOS)
        fitted = Image.new("RGBA", (cell_size, cell_size), (0, 0, 0, 0))
        fitted.alpha_composite(resized, (2, 2))
        frames.append(fitted)

    sheet = Image.new("RGBA", (frame_count * cell_size, cell_size), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.alpha_composite(fr, (i * cell_size, 0))
    return sheet


# ---------------------------------------------------------------------------
# 3. VFX, UI, Item, and Environment Generators
# ---------------------------------------------------------------------------

def generate_vfx_sheets() -> List[dict]:
    records = []
    vfx_dir = SPRITES_DIR / "VFX"
    vfx_dir.mkdir(parents=True, exist_ok=True)

    specs = [
        ("vfx-ink-hit", "InkHitVFX", 4, 64, "ink splash droplets expanding on melee hit"),
        ("vfx-ink-slash", "InkSlashVFX", 4, 64, "sweeping calligraphic ink slash crescent wave"),
        ("vfx-ink-swirl", "InkSwirlVFX", 4, 64, "orbiting ink droplets vortex loop"),
        ("vfx-ink-strike", "InkStrikeVFX", 4, 64, "descending vertical ink pillar impact burst"),
        ("vfx-ink-bolt", "InkBoltVFX", 4, 64, "flying ink bolt with smoky brush tail"),
        ("vfx-ambient-ink", "AmbientInkVFX", 4, 64, "floating soft ink motes drifting in air"),
        ("vfx-levelup", "LevelUpVFX", 6, 96, "golden cinnabar ink blossom level-up burst"),
        ("vfx-enemy-death", "EnemyDeathVFX", 4, 64, "dark ink vapor rising and dissipating"),
        ("vfx-player-death", "PlayerDeathVFX", 6, 96, "dramatic slow-motion ink petals and mist dispersing"),
    ]

    for idx_s, (asset_id, name, frames, cell, desc) in enumerate(specs):
        sheet = Image.new("RGBA", (frames * cell, cell), (0, 0, 0, 0))
        for f in range(frames):
            t = f / max(1, frames - 1)
            hi = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
            d = ImageDraw.Draw(hi)
            seed = 700 + idx_s * 50 + f * 7
            if name == "InkHitVFX":
                r = 28 + 68 * t
                a = int(245 * (1.0 - 0.5 * t))
                _draw_ink_splatter(d, 128, 128, r, (24, 24, 28, a), 14, seed)
                _draw_ink_splatter(d, 128, 128, r * 0.65, (194, 54, 46, a), 6, seed + 1)
            elif name == "InkSlashVFX":
                _draw_brush_arc(hi, (28 + 20 * t, 28, 228, 228), -85 + 25 * t, 75 + 20 * t, (22, 24, 28, int(240 * (1.0 - 0.35 * t))), 28)
                _draw_brush_arc(hi, (44 + 20 * t, 44, 214, 214), -75 + 25 * t, 65 + 20 * t, (230, 232, 228, int(190 * (1.0 - 0.4 * t))), 10)
            elif name == "InkSwirlVFX":
                base_ang = f * (math.tau / (frames * 1.5))
                for k in range(3):
                    ang = base_ang + k * (math.tau / 3.0)
                    rad_orb = 66 + (k * 8)
                    px = 128 + math.cos(ang) * rad_orb
                    py = 128 + math.sin(ang) * rad_orb
                    r_dot = 18 + (k * 4)
                    d.ellipse((px - r_dot, py - r_dot, px + r_dot, py + r_dot), fill=(26, 28, 34, 225), outline=FLOWER_BLUE, width=4)
                _draw_brush_arc(hi, (42, 42, 214, 214), math.degrees(base_ang), math.degrees(base_ang) + 210, (48, 68, 108, 190), 14)
            elif name == "InkStrikeVFX":
                w = int(28 + 38 * math.sin(t * math.pi))
                d.rounded_rectangle((128 - w, 24, 128 + w, 224), radius=18, fill=(24, 26, 30, int(235 * (1.0 - 0.35 * t))))
                d.ellipse((128 - w * 1.6, 178, 128 + w * 1.6, 234), fill=(40, 42, 48, int(210 * (1.0 - 0.4 * t))), outline=GAMBOGE, width=4)
                _draw_ink_splatter(d, 128, 200, 72 * (0.4 + 0.6 * t), INK_BLACK, 10, seed)
            elif name == "InkBoltVFX":
                cx = 152 + int(22 * t)
                d.polygon([(36, 128), (cx, 96), (cx, 160)], fill=(48, 52, 60, 150))
                d.ellipse((cx - 32, 96, cx + 32, 160), fill=INK_BLACK, outline=FLOWER_BLUE, width=5)
                _draw_ink_splatter(d, cx - 48, 128, 42, (36, 40, 48, 185), 8, seed)
            elif name == "AmbientInkVFX":
                for k in range(5):
                    ox = 54 + ((k * 43 + f * 17) % 148)
                    oy = 54 + ((k * 37 + f * 23) % 148)
                    rad = 8 + (k % 3) * 5
                    d.ellipse((ox - rad, oy - rad, ox + rad, oy + rad), fill=(42, 46, 52, 140))
            elif name == "LevelUpVFX":
                r = 32 + 78 * t
                a = int(245 * (1.0 - 0.4 * t))
                for p in range(8):
                    ang = p * (math.tau / 8) + t * 0.7
                    px = 128 + math.cos(ang) * r
                    py = 128 + math.sin(ang) * r
                    d.line([(128, 128), (px, py)], fill=(218, 168, 66, a), width=10)
                    d.ellipse((px - 14, py - 14, px + 14, py + 14), fill=(194, 54, 46, a), outline=INK_BLACK, width=3)
                d.ellipse((128 - r * 0.45, 128 - r * 0.45, 128 + r * 0.45, 128 + r * 0.45), outline=(218, 168, 66, a), width=8)
            elif name == "EnemyDeathVFX":
                cy = 165 - 65 * t
                a = int(230 * (1.0 - 0.55 * t))
                _draw_ink_splatter(d, 128, cy, 48 + 58 * t, (28, 30, 36, a), 16, seed)
                d.ellipse((78, cy - 30, 178, cy + 40), fill=(36, 38, 44, int(a * 0.75)))
            elif name == "PlayerDeathVFX":
                r = 35 + 85 * t
                a = int(240 * (1.0 - 0.5 * t))
                _draw_ink_splatter(d, 128, 128 - 25 * t, r, (24, 24, 28, a), 18, seed)
                _draw_ink_splatter(d, 128, 128, r * 0.8, (194, 54, 46, int(a * 0.85)), 9, seed + 5)

            # Preserve true frame-to-frame expansion/motion instead of re-normalizing bbox
            inner = cell - 4
            resized = hi.resize((inner, inner), Image.Resampling.LANCZOS)
            fitted = Image.new("RGBA", (cell, cell), (0, 0, 0, 0))
            fitted.alpha_composite(resized, (2, 2))
            sheet.alpha_composite(fitted, (f * cell, 0))

        out_path = vfx_dir / f"{name}.png"
        sheet.save(out_path)
        validate_asset({"path": str(out_path), "frame_count": frames, "cell_size": cell})
        records.append({
            "asset_id": asset_id,
            "category": "vfx",
            "path": str(out_path.relative_to(ROOT)).replace("\\", "/"),
            "frame_count": frames,
            "cell_size": cell,
            "source_kind": "程序化生成（代码绘制，可被 AI 图替换）",
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": "procedural-pil-q-ink-v1",
            "thinking_level": "n/a",
            "prompt_id": asset_id,
            "description": desc,
            "input_references": [],
            "sha256": sha256_file(out_path),
        })
    return records


def generate_item_and_weapon_sprites() -> List[dict]:
    records = []
    out_dir = SPRITES_DIR / "Items"
    out_dir.mkdir(parents=True, exist_ok=True)

    def make_crystal():
        hi = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        d = ImageDraw.Draw(hi)
        pts = [(128, 28), (192, 118), (128, 226), (64, 118)]
        d.polygon(pts, fill=GAMBOGE, outline=INK_BLACK, width=10)
        d.polygon([(128, 42), (176, 118), (128, 204)], fill=(238, 198, 96, 255))
        d.line([(128, 42), (128, 208)], fill=(252, 240, 186, 255), width=6)
        return fit_single_sprite(hi, 64, 64, margin=3, bottom_aligned=False)

    def make_arrow(deflected: bool):
        hi = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        d = ImageDraw.Draw(hi)
        shaft_col = CYAN_GLOW if deflected else INK_BLACK
        tip_col = (220, 252, 255, 255) if deflected else (186, 194, 198, 255)
        if deflected:
            d.rounded_rectangle((28, 108, 228, 148), radius=18, fill=(110, 210, 235, 110))
        d.line([(36, 128), (204, 128)], fill=shaft_col, width=12)
        d.polygon([(232, 128), (186, 102), (196, 128), (186, 154)], fill=tip_col, outline=INK_BLACK, width=6)
        d.polygon([(30, 128), (64, 104), (78, 128), (64, 152)], fill=CINNABAR if not deflected else CYAN_GLOW, outline=INK_BLACK, width=5)
        return fit_single_sprite(hi, 64, 64, margin=2, bottom_aligned=False)

    def make_weapon_proj(kind: str):
        hi = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        d = ImageDraw.Draw(hi)
        if kind == "InkBolt":
            d.polygon([(30, 128), (156, 76), (156, 180)], fill=(48, 54, 62, 175))
            d.ellipse((118, 72, 226, 184), fill=INK_BLACK, outline=FLOWER_BLUE, width=8)
            d.ellipse((146, 98, 182, 134), fill=(210, 228, 240, 220))
        elif kind == "InkSwirl":
            _draw_brush_arc(hi, (36, 36, 220, 220), 0, 290, INK_BLACK, 24)
            _draw_brush_arc(hi, (62, 62, 194, 194), 90, 340, FLOWER_BLUE, 14)
            d.ellipse((106, 106, 150, 150), fill=INK_BLACK)
        elif kind == "InkStrike":
            d.rounded_rectangle((92, 24, 164, 224), radius=24, fill=INK_BLACK, outline=INK_DEEP, width=8)
            d.rounded_rectangle((112, 34, 144, 214), radius=12, fill=FLOWER_BLUE)
        elif kind == "InkSlash":
            _draw_brush_arc(hi, (30, 36, 226, 220), -80, 80, INK_BLACK, 34)
            _draw_brush_arc(hi, (56, 56, 212, 200), -70, 70, (240, 238, 232, 230), 12)
        return fit_single_sprite(hi, 64, 64, margin=2, bottom_aligned=False)

    items = [
        ("item-exp-crystal", "ExpCrystal", make_crystal(), "gamboge ink-wash experience crystal"),
        ("weapon-ink-bolt", "InkBolt", make_weapon_proj("InkBolt"), "ink bolt weapon projectile"),
        ("weapon-ink-swirl", "InkSwirl", make_weapon_proj("InkSwirl"), "orbiting ink swirl projectile"),
        ("weapon-ink-strike", "InkStrike", make_weapon_proj("InkStrike"), "vertical ink strike pillar"),
        ("weapon-ink-slash", "InkSlash", make_weapon_proj("InkSlash"), "sweeping ink slash blade wave"),
        ("item-arrow", "Arrow", make_arrow(False), "bamboo iron enemy arrow"),
        ("item-arrow-deflected", "ArrowDeflected", make_arrow(True), "cyan-glow parried deflected arrow"),
    ]
    for asset_id, name, img, desc in items:
        p = out_dir / f"{name}.png"
        img.save(p)
        records.append({
            "asset_id": asset_id,
            "category": "item-weapon",
            "path": str(p.relative_to(ROOT)).replace("\\", "/"),
            "frame_count": 1,
            "cell_size": 64,
            "source_kind": "程序化生成（代码绘制，可被 AI 图替换）",
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": "procedural-pil-q-ink-v1",
            "thinking_level": "n/a",
            "prompt_id": asset_id,
            "description": desc,
            "input_references": [],
            "sha256": sha256_file(p),
        })
    return records


def generate_ui_and_environment_sprites() -> List[dict]:
    records = []
    ui_dir = SPRITES_DIR / "UI"
    env_dir = SPRITES_DIR / "Environment"
    ui_dir.mkdir(parents=True, exist_ok=True)
    env_dir.mkdir(parents=True, exist_ok=True)

    # 1) UI Button (Normal & Hover) 256x80
    def make_ui_button(hover: bool) -> Image.Image:
        w, h = 256, 80
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        bg = (232, 224, 208, 255) if hover else RICE_PAPER
        border = CINNABAR if hover else INK_BLACK
        d.rounded_rectangle((6, 6, w - 7, h - 7), radius=14, fill=bg, outline=border, width=5)
        d.rounded_rectangle((13, 13, w - 14, h - 14), radius=10, outline=(88, 90, 92, 160), width=2)
        # Corner calligraphy accents
        for cx, cy in ((18, 18), (w - 19, 18), (18, h - 19), (w - 19, h - 19)):
            d.ellipse((cx - 4, cy - 4, cx + 4, cy + 4), fill=border)
        return img

    # 2) UI Scroll Panel 256x256 (9-slice ready)
    def make_ui_panel() -> Image.Image:
        w, h = 256, 256
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        px = img.load()
        for y in range(6, h - 6):
            for x in range(6, w - 6):
                grain = int((_fbm(x * 0.04, y * 0.04, 2, 11) - 0.5) * 16)
                px[x, y] = (
                    max(0, min(255, RICE_PAPER[0] + grain)),
                    max(0, min(255, RICE_PAPER[1] + grain)),
                    max(0, min(255, RICE_PAPER[2] + grain)),
                    250,
                )
        d = ImageDraw.Draw(img)
        d.rounded_rectangle((6, 6, w - 7, h - 7), radius=16, outline=INK_BLACK, width=6)
        d.rounded_rectangle((16, 16, w - 17, h - 17), radius=10, outline=(120, 116, 108, 180), width=2)
        return img

    # 3) Bar Frame & Fills 256x32
    def make_bar_frame() -> Image.Image:
        w, h = 256, 32
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.rounded_rectangle((2, 2, w - 3, h - 3), radius=10, fill=(44, 46, 50, 220), outline=INK_BLACK, width=4)
        return img

    def make_bar_fill(col: Tuple[int, int, int, int]) -> Image.Image:
        w, h = 256, 32
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.rounded_rectangle((4, 4, w - 5, h - 5), radius=8, fill=col)
        d.line([(12, 10), (w - 13, 10)], fill=(255, 255, 255, 70), width=4)
        return img

    # 4) 5 Style Emblem Icons 64x64
    def make_style_icon(style: str, col: Tuple[int, int, int, int]) -> Image.Image:
        hi = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        d = ImageDraw.Draw(hi)
        d.ellipse((16, 16, 240, 240), fill=RICE_PAPER, outline=INK_BLACK, width=10)
        d.ellipse((30, 30, 226, 226), outline=col, width=6)
        if style == "Sword":
            d.polygon([(128, 42), (146, 162), (110, 162)], fill=col, outline=INK_BLACK, width=6)
            d.rectangle((92, 158, 164, 176), fill=GAMBOGE, outline=INK_BLACK, width=5)
            d.rectangle((118, 176, 138, 212), fill=INK_BLACK)
        elif style == "Blade":
            d.polygon([(156, 48), (186, 142), (126, 172), (108, 132)], fill=col, outline=INK_BLACK, width=6)
            d.line([(122, 164), (96, 212)], fill=INK_BLACK, width=16)
        elif style == "Seal":
            d.rounded_rectangle((74, 74, 182, 182), radius=14, outline=col, width=12)
            d.ellipse((104, 104, 152, 152), fill=col)
        elif style == "Poison":
            d.ellipse((88, 106, 168, 186), fill=col, outline=INK_BLACK, width=7)
            d.polygon([(128, 52), (160, 120), (96, 120)], fill=col, outline=INK_BLACK, width=6)
        elif style == "Blood":
            d.polygon([(128, 48), (176, 140), (128, 206), (80, 140)], fill=col, outline=INK_BLACK, width=7)
        return fit_single_sprite(hi, 64, 64, margin=2, bottom_aligned=False)

    # 5) Environment Sky, Far Mountains, Mid Bamboo Forest, Near Ground, Tilemaps
    def make_sky_gradient() -> Image.Image:
        w, h = 1024, 512
        img = Image.new("RGBA", (w, h), RICE_PAPER)
        px = img.load()
        for y in range(h):
            t = y / (h - 1)
            base_r = int(246 - t * 14)
            base_g = int(242 - t * 16)
            base_b = int(234 - t * 20)
            for x in range(w):
                grain = int((_smooth_noise(x * 0.02, y * 0.02, 3) - 0.5) * 6)
                px[x, y] = (base_r + grain, base_g + grain, base_b + grain, 255)
        return img

    def make_far_mountains() -> Image.Image:
        w, h = 1024, 256
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        px = img.load()
        for layer, (amp, base_h, freq, shade, alpha_max, seed) in enumerate([
            (92, 142, 0.0065, 168, 125, 11),
            (68, 178, 0.0110, 124, 165, 29),
        ]):
            # Seamless periodic mountain ridge
            for x in range(w):
                ang = (x / w) * math.tau
                ridge = (
                    math.sin(ang * 2 + seed) * 0.45
                    + math.sin(ang * 5 + seed * 1.7) * 0.25
                    + math.cos(ang * 3 - seed * 0.6) * 0.30
                )
                top_y = int(base_h - ridge * amp)
                for y in range(max(0, top_y), h):
                    depth = (y - top_y) / max(1, h - top_y)
                    fade = max(0.0, 1.0 - depth * 0.55)
                    a = int(alpha_max * fade)
                    if a > px[x, y][3]:
                        px[x, y] = (shade, shade + 4, shade + 8, a)
        return img

    def make_mid_forest() -> Image.Image:
        w, h = 1024, 256
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        rng = random.Random(2026)
        # Sparse natural bamboo clusters with drooping ink-wash leaves
        clusters = [70, 145, 290, 460, 620, 770, 910]
        for cx in clusters:
            for j in range(rng.randint(2, 4)):
                bx = (cx + rng.randint(-38, 38)) % w
                lean = rng.uniform(-22, 22)
                top_y = rng.randint(18, 92)
                thick = rng.randint(4, 8)
                alpha = rng.randint(85, 145)
                col = (52, 68, 62, alpha)
                d.line([(bx, h), (bx + lean, top_y)], fill=col, width=thick)
                for node_y in range(top_y + 28, h - 22, rng.randint(36, 54)):
                    t = (h - node_y) / max(1, h - top_y)
                    nx = bx + lean * t
                    d.line([(nx - thick, node_y), (nx + thick, node_y)], fill=(34, 46, 42, alpha), width=2)
                    if rng.random() < 0.72:
                        side = rng.choice([-1, 1])
                        for leaf in range(rng.randint(2, 4)):
                            ang = math.radians((18 + leaf * 18) if side > 0 else (162 - leaf * 18))
                            ln = rng.randint(22, 44)
                            lx = nx + math.cos(ang) * ln
                            ly = node_y + math.sin(ang) * ln * 0.65
                            d.polygon([(nx, node_y), ((nx + lx) * 0.5, (node_y + ly) * 0.5 - 4), (lx, ly), ((nx + lx) * 0.5, (node_y + ly) * 0.5 + 3)], fill=col)
        return img

    def make_near_ground() -> Image.Image:
        w, h = 1024, 128
        img = Image.new("RGBA", (w, h), AGED_PAPER)
        px = img.load()
        for y in range(h):
            yn = y / (h - 1)
            for x in range(w):
                stroke = _fbm(x * 0.025, y * 0.14, 3, 55)
                top_ink = max(0.0, (0.18 - yn) / 0.18) * 95 if yn < 0.18 else 0.0
                darken = int(stroke * 26 + top_ink)
                px[x, y] = (
                    max(24, AGED_PAPER[0] - darken),
                    max(24, AGED_PAPER[1] - darken),
                    max(22, AGED_PAPER[2] - darken),
                    255,
                )
        return img

    def make_tile_sheet(kind: str) -> Image.Image:
        sheet = Image.new("RGBA", (256, 64), (0, 0, 0, 0))
        d = ImageDraw.Draw(sheet)
        for t in range(4):
            ox = t * 64
            if kind == "GroundTiles":
                base = (196 - t * 6, 190 - t * 5, 178 - t * 5, 255)
                d.rectangle((ox, 0, ox + 63, 63), fill=base)
                d.rectangle((ox, 0, ox + 63, 7), fill=(62, 66, 68, 255))
                d.rectangle((ox + 2, 10, ox + 61, 61), outline=(92, 92, 88, 190), width=2)
                d.line([(ox + 16 + t * 6, 10), (ox + 16 + t * 6, 61)], fill=(112, 110, 104, 170), width=2)
                d.line([(ox + 2, 36), (ox + 61, 36)], fill=(112, 110, 104, 170), width=2)
            else:
                base = (68 - t * 4, 76 - t * 3, 72 - t * 3, 255)
                d.rectangle((ox, 0, ox + 63, 63), fill=base)
                for bx in range(ox + 8, ox + 60, 16):
                    d.line([(bx, 0), (bx, 63)], fill=(38, 46, 44, 220), width=4)
                    d.line([(bx - 6, 22 + (t % 2) * 14), (bx + 6, 22 + (t % 2) * 14)], fill=(28, 34, 34, 230), width=3)
        return sheet

    def make_menu_bg(is_lobby: bool) -> Image.Image:
        sky = make_sky_gradient().resize((960, 540), Image.Resampling.LANCZOS)
        mt = make_far_mountains().resize((960, 260), Image.Resampling.LANCZOS)
        sky.alpha_composite(mt, (0, 240))
        forest = make_mid_forest().resize((960, 220), Image.Resampling.LANCZOS)
        sky.alpha_composite(forest, (0, 320))
        if not is_lobby:
            # Soft horizontal calligraphic ink-mist band at top for title legibility
            wash = Image.new("RGBA", (960, 540), (0, 0, 0, 0))
            wpx = wash.load()
            for y in range(20, 185):
                edge = math.sin(math.pi * (y - 20) / 165.0)
                for x in range(960):
                    n = _fbm(x * 0.012, y * 0.025, 3, 91)
                    a = int(max(0.0, min(1.0, edge * (0.35 + n * 0.45))) * 125)
                    wpx[x, y] = (34, 42, 44, a)
            sky.alpha_composite(wash)
        return sky

    ui_assets = [
        ("ui-button-normal", ui_dir / "UI_Button_Normal.png", make_ui_button(False), "ink-wash UI button normal state"),
        ("ui-button-hover", ui_dir / "UI_Button_Hover.png", make_ui_button(True), "ink-wash UI button hover/cinnabar accent state"),
        ("ui-panel-scroll", ui_dir / "UI_Panel_Scroll.png", make_ui_panel(), "rice paper scroll UI panel 9-slice"),
        ("ui-bar-frame", ui_dir / "UI_Bar_Frame.png", make_bar_frame(), "ink HUD bar frame"),
        ("ui-bar-hp", ui_dir / "UI_Bar_HPFill.png", make_bar_fill(CINNABAR), "cinnabar red HP bar fill"),
        ("ui-bar-stamina", ui_dir / "UI_Bar_StaminaFill.png", make_bar_fill(FLOWER_BLUE), "flower-blue stamina bar fill"),
        ("ui-bar-exp", ui_dir / "UI_Bar_ExpFill.png", make_bar_fill(GAMBOGE), "gamboge gold EXP bar fill"),
        ("ui-icon-sword", ui_dir / "Icon_Style_Sword.png", make_style_icon("Sword", INDIGO), "Sword combat style emblem icon"),
        ("ui-icon-blade", ui_dir / "Icon_Style_Blade.png", make_style_icon("Blade", CINNABAR), "Blade combat style emblem icon"),
        ("ui-icon-seal", ui_dir / "Icon_Style_Seal.png", make_style_icon("Seal", GAMBOGE), "Seal combat style emblem icon"),
        ("ui-icon-poison", ui_dir / "Icon_Style_Poison.png", make_style_icon("Poison", JADE_GREEN), "Poison combat style emblem icon"),
        ("ui-icon-blood", ui_dir / "Icon_Style_Blood.png", make_style_icon("Blood", (150, 24, 30, 255)), "Blood combat style emblem icon"),
        ("ui-mainmenu-bg", ui_dir / "MainMenu_BG.png", make_menu_bg(False), "rice paper ink-wash main menu backdrop"),
        ("ui-lobby-bg", ui_dir / "Lobby_BG.png", make_menu_bg(True), "rice paper ink-wash lobby backdrop"),
        ("env-bg-sky", env_dir / "BG_SkyGradient.png", make_sky_gradient(), "rice paper sky gradient backdrop"),
        ("env-bg-mountains", env_dir / "BG_FarMountains.png", make_far_mountains(), "parallax far ink mountains layer"),
        ("env-bg-forest", env_dir / "BG_MidForest.png", make_mid_forest(), "parallax mid bamboo forest silhouette layer"),
        ("env-bg-ground", env_dir / "BG_NearGround.png", make_near_ground(), "near textured ink ground strip"),
        ("env-ground-tiles", env_dir / "GroundTiles.png", make_tile_sheet("GroundTiles"), "4-tile ink stone ground tilemap sheet"),
        ("env-wall-tiles", env_dir / "WallTiles.png", make_tile_sheet("WallTiles"), "4-tile ink bamboo cave wall tilemap sheet"),
    ]

    for asset_id, out_path, img, desc in ui_assets:
        img.save(out_path)
        records.append({
            "asset_id": asset_id,
            "category": "ui" if asset_id.startswith("ui-") else "environment",
            "path": str(out_path.relative_to(ROOT)).replace("\\", "/"),
            "frame_count": 4 if "tiles" in asset_id else 1,
            "cell_size": 64 if "tiles" in asset_id else img.size[0],
            "dimensions": f"{img.size[0]}x{img.size[1]}",
            "source_kind": "程序化生成（代码绘制，可被 AI 图替换）",
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": "procedural-pil-q-ink-v1",
            "thinking_level": "n/a",
            "prompt_id": asset_id,
            "description": desc,
            "input_references": [],
            "sha256": sha256_file(out_path),
        })
    return records


def main() -> None:
    # 1. Prepare / load 5 character anchors
    grunt_anchor_path = GEN_DIR / "Grunt" / "anchor-procedural.png"
    grunt_anchor_path.parent.mkdir(parents=True, exist_ok=True)
    render_grunt_anchor().save(grunt_anchor_path)

    elite_anchor_path = GEN_DIR / "Elite" / "anchor-procedural.png"
    elite_anchor_path.parent.mkdir(parents=True, exist_ok=True)
    render_elite_anchor().save(elite_anchor_path)

    anchors = {
        "Player": {
            "path": GEN_DIR / "Player" / "anchor-high-alpha.png",
            "raw_path": GEN_DIR / "Player" / "anchor-high.png",
            "cell_size": 64,
            "source_kind": "ai-anchor-generated",
            "model": "antigravity-image-generator (pro)",
            "thinking_level": "high (pro)",
            "refs": ["AiRes/Q版水墨黑衣小剑客.png", "AiRes/Q版水墨武者对决.png"],
            "prompt": "Original Q-version (1:2.3 chibi) Chinese ink-wash young black-robed swordsman holding silver jian, facing right 3/4 view, flat #ff00ff chroma-key background, no text/watermark/shadow.",
            "static_target": SPRITES_DIR / "Characters" / "Player.png",
        },
        "Grunt": {
            "path": grunt_anchor_path,
            "raw_path": grunt_anchor_path,
            "cell_size": 64,
            "source_kind": "程序化生成（代码绘制，可被 AI 图替换）",
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": "procedural-pil-q-ink-v1 (AI image-generator HTTP 429 quota exhausted)",
            "thinking_level": "n/a",
            "refs": ["AiRes/Q版水墨武者对决.png"],
            "prompt": "Original Q-version Chinese ink-wash hopping jiangshi enemy in dark-cyan tattered robe with blank yellow talisman, facing right 3/4 view, flat #ff00ff chroma-key background, no text/watermark.",
            "static_target": SPRITES_DIR / "Enemies" / "Grunt.png",
        },
        "Archer": {
            "path": GEN_DIR / "Archer" / "anchor-high-alpha.png",
            "raw_path": GEN_DIR / "Archer" / "anchor-high.png",
            "cell_size": 64,
            "source_kind": "ai-anchor-generated",
            "model": "antigravity-image-generator (pro)",
            "thinking_level": "high (pro)",
            "refs": ["AiRes/Q版水墨武者对决.png"],
            "prompt": "Original Q-version Chinese ink-wash bamboo-forest archer with tilted straw hat, layered black and bamboo-green cloak, recurve bow and quiver, facing right 3/4 view, flat #ff00ff chroma-key background.",
            "static_target": SPRITES_DIR / "Enemies" / "Archer.png",
        },
        "Elite": {
            "path": elite_anchor_path,
            "raw_path": elite_anchor_path,
            "cell_size": 96,
            "source_kind": "程序化生成（代码绘制，可被 AI 图替换）",
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": "procedural-pil-q-ink-v1 (AI image-generator HTTP 429 quota exhausted)",
            "thinking_level": "n/a",
            "refs": ["AiRes/Q版水墨武者对决.png"],
            "prompt": "Original Q-version Chinese ink-wash heavy armored elite enforcer with dark iron lamellar armor, cinnabar cape, aged-gold crest, heavy dadao broadsword, facing right 3/4 view, flat #ff00ff background.",
            "static_target": SPRITES_DIR / "Enemies" / "Elite.png",
        },
        "Boss": {
            "path": GEN_DIR / "Boss" / "anchor-high-alpha.png",
            "raw_path": GEN_DIR / "Boss" / "anchor-high.png",
            "cell_size": 96,
            "source_kind": "ai-anchor-generated",
            "model": "antigravity-image-generator (pro)",
            "thinking_level": "high (pro)",
            "refs": ["AiRes/Q版水墨墨色幽灵.png", "AiRes/Q版水墨武者对决.png"],
            "prompt": "Original Q-version giant living Chinese ink-spirit Boss with swirling ink wisps, clawed arms, glowing eyes and vermillion corruption marks, facing right 3/4 view, flat #ff00ff background.",
            "static_target": SPRITES_DIR / "Enemies" / "Boss.png",
        },
    }

    # Update static runtime sprites from clean anchors (preserving exact 64x64 / 96x96 contracts)
    for role, cfg in anchors.items():
        with Image.open(cfg["path"]) as img:
            cs = cfg["cell_size"]
            static_img = fit_single_sprite(img, cs, cs, margin=2, bottom_aligned=True)
            cfg["static_target"].parent.mkdir(parents=True, exist_ok=True)
            static_img.save(cfg["static_target"])
            print(f"[static] {role} -> {cfg['static_target'].relative_to(ROOT)} ({cs}x{cs}, residue={check_magenta_residue(static_img)})")

    # 2. Generate all 26 character/enemy frame animation sheets
    action_catalog = [
        # Player (9)
        ("player-idle", "Player", "Idle", 4, 2, 2, 64, "subtle breathing cycle, robe hem and sword hand shift gently, seamless loop"),
        ("player-run", "Player", "Run", 6, 2, 3, 64, "agile forward sprint leaning right, ink trail at boots, seamless loop"),
        ("player-attack", "Player", "Attack", 6, 2, 3, 64, "sword windup, swift forward slash with calligraphic ink arc, clean recovery"),
        ("player-heavy-attack", "Player", "HeavyAttack", 6, 2, 3, 64, "charged overhead windup, heavy downward cleave with cinnabar ink burst"),
        ("player-dash", "Player", "Dash", 4, 2, 2, 64, "transforming into forward ink-shadow dash with twin ghost afterimages"),
        ("player-hurt", "Player", "Hurt", 2, 1, 2, 64, "recoil backward impact with cinnabar and ink splatter"),
        ("player-die", "Player", "Die", 6, 2, 3, 64, "collapse and dissolve into rising ink mist"),
        ("player-parry", "Player", "Parry", 4, 2, 2, 64, "defensive guard stance deploying curved ink-wash shield arc"),
        ("player-parry-success", "Player", "ParrySuccess", 4, 2, 2, 64, "counter shockwave with golden-cinnabar ink blossom burst"),
        # Grunt (5)
        ("grunt-idle", "Grunt", "Idle", 4, 2, 2, 64, "cute hopping jiangshi subtle idle bob"),
        ("grunt-walk", "Grunt", "Walk", 4, 2, 2, 64, "hopping forward pursuit with stiff arms and bouncing talisman"),
        ("grunt-attack", "Grunt", "Attack", 4, 2, 2, 64, "lunging claw swipe with ink scratch arc"),
        ("grunt-hurt", "Grunt", "Hurt", 2, 1, 2, 64, "knockback stagger with ink splash"),
        ("grunt-die", "Grunt", "Die", 4, 2, 2, 64, "tumble and dissolve into dark ink mist"),
        # Archer (4)
        ("archer-idle", "Archer", "Idle", 4, 2, 2, 64, "alert bamboo-forest archer breathing stance holding bow"),
        ("archer-attack", "Archer", "Attack", 4, 2, 2, 64, "draw bowstring, release ink arrow with recoil"),
        ("archer-hurt", "Archer", "Hurt", 2, 1, 2, 64, "stagger backward with ink splatter"),
        ("archer-die", "Archer", "Die", 4, 2, 2, 64, "collapse and disperse into ink mist"),
        # Elite (4)
        ("elite-idle", "Elite", "Idle", 4, 2, 2, 96, "heavy armored enforcer grounded breathing stance"),
        ("elite-attack", "Elite", "Attack", 4, 2, 2, 96, "heavy broadsword windup and sweeping cinnabar cleave"),
        ("elite-hurt", "Elite", "Hurt", 2, 1, 2, 96, "armored recoil stagger with sparks and ink splash"),
        ("elite-die", "Elite", "Die", 4, 2, 2, 96, "heavy collapse and ink explosion dissolution"),
        # Boss (4)
        ("boss-idle", "Boss", "Idle", 4, 2, 2, 96, "giant ink-spirit hovering and pulsing with dark ink wisps"),
        ("boss-attack", "Boss", "Attack", 6, 2, 3, 96, "menacing windup and sweeping dark-cinnabar AoE slash"),
        ("boss-hurt", "Boss", "Hurt", 2, 1, 2, 96, "heavy recoil with ink and vermillion splatter"),
        ("boss-die", "Boss", "Die", 6, 2, 3, 96, "dramatic collapse and dispersal into ink sea mist"),
    ]

    prompt_catalog_entries = []
    manifest_assets = []
    manifest_anchors = []

    for role, cfg in anchors.items():
        manifest_anchors.append({
            "role": role,
            "path": str(cfg["path"].relative_to(ROOT)).replace("\\", "/"),
            "raw_source_path": str(cfg["raw_path"].relative_to(ROOT)).replace("\\", "/"),
            "static_runtime_path": str(cfg["static_target"].relative_to(ROOT)).replace("\\", "/"),
            "cell_size": cfg["cell_size"],
            "source_kind": cfg["source_kind"],
            "model": cfg["model"],
            "thinking_level": cfg["thinking_level"],
            "prompt": cfg["prompt"],
            "input_references": cfg["refs"],
            "sha256": sha256_file(cfg["path"]),
            "static_sha256": sha256_file(cfg["static_target"]),
        })

    for idx_a, (asset_id, role, action, frames, rows, cols, cell, desc) in enumerate(action_catalog):
        cfg = anchors[role]
        rel_dir = "Player" if role == "Player" else f"Enemies/{role}"
        target_rel = f"Assets/DeferredAssets/CombatArt/{rel_dir}/{action}.png"
        target_path = ROOT / target_rel
        target_path.parent.mkdir(parents=True, exist_ok=True)

        with Image.open(cfg["path"]) as anchor_img:
            sheet = synthesize_action_sheet(role, action, anchor_img, frames, cell, seed=1000 + idx_a * 37)
            sheet.save(target_path)

        validate_asset({"path": str(target_path), "frame_count": frames, "cell_size": cell})
        residue = check_magenta_residue(sheet)
        assert residue == 0, f"Magenta residue detected in {target_rel}: {residue}"

        prompt_catalog_entries.append({
            "asset_id": asset_id,
            "role": role,
            "action": action,
            "frame_count": frames,
            "rows": rows,
            "columns": cols,
            "source_size": f"{cols * 512}x{rows * 512}",
            "cell_size": cell,
            "target": target_rel,
            "action_description": desc,
        })

        derived_kind = (
            "AI锚点+程序化生成逐帧图集（代码绘制，可被 AI 图替换）"
            if cfg["source_kind"] == "ai-anchor-generated"
            else "程序化生成（代码绘制，可被 AI 图替换）"
        )
        manifest_assets.append({
            "asset_id": asset_id,
            "role": role,
            "action": action,
            "path": target_rel,
            "frame_count": frames,
            "cell_size": cell,
            "source_kind": derived_kind,
            "generator_script": "tools/art/generate_ink_art_suite.py",
            "model": cfg["model"] + " + tools/art/generate_ink_art_suite.py",
            "thinking_level": cfg["thinking_level"],
            "prompt_id": asset_id,
            "input_references": [str(cfg["path"].relative_to(ROOT)).replace("\\", "/")],
            "sha256": sha256_file(target_path),
            "magenta_residue": residue,
        })

    # 3. Generate Item/Weapon, UI, and Environment sprites (VFX deferred per coordinator handoff)
    item_records = generate_item_and_weapon_sprites()
    ui_env_records = generate_ui_and_environment_sprites()

    # Write prompt-catalog.json (compatible with render_combat_prompt.py)
    catalog_path = GEN_DIR / "prompt-catalog.json"
    catalog_path.write_text(
        json.dumps(
            {
                "assets": prompt_catalog_entries,
                "anchors": [
                    {
                        "role": a["role"],
                        "prompt": a["prompt"],
                        "input_references": a["input_references"],
                        "cell_size": a["cell_size"],
                    }
                    for a in manifest_anchors
                ],
                "supplementary_assets": [
                    {
                        "asset_id": r["asset_id"],
                        "category": r["category"],
                        "target": r["path"],
                        "description": r["description"],
                    }
                    for r in (item_records + ui_env_records)
                ],
            },
            indent=2,
            ensure_ascii=False,
        ) + "\n",
        encoding="utf-8",
    )

    # Write manifest.json (note: validate_combat_art.py iterates `assets`, so `assets` contains all packed frame sheets)
    manifest_path = GEN_DIR / "manifest.json"
    manifest_path.write_text(
        json.dumps(
            {
                "generation_notes": {
                    "ai_model_used": "Antigravity image-generator (Model=pro, highest quality & thinking)",
                    "quota_event": "HTTP 429 RESOURCE_EXHAUSTED after generating 3 high-res character identity anchors (Player, Archer, Boss); quota reset ~5h; remaining anchors/frames/UI/env built with deterministic script tools/art/generate_ink_art_suite.py and clearly tagged for drop-in AI replacement.",
                    "vfx_status": "Deferred per coordinator handoff (awaiting GLM-5.4 particle/shader VFX texture direction).",
                    "sprite_spec": "Transparent RGBA, bottom-center pivot (0.5, 0), 64 PPU, Point, Clamp, mipmaps disabled, Uncompressed; 64x64 for Player/Grunt/Archer, 96x96 for Elite/Boss.",
                },
                "anchors": manifest_anchors,
                "assets": manifest_assets,
                "static_sprites": item_records + ui_env_records,
            },
            indent=2,
            ensure_ascii=False,
        ) + "\n",
        encoding="utf-8",
    )

    print(f"Generated {len(manifest_assets)} combat animation sheets, {len(item_records)} item/weapon sprites, {len(ui_env_records)} UI/env sprites (VFX deferred).")


if __name__ == "__main__":
    main()
