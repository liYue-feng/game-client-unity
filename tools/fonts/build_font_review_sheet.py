#!/usr/bin/env python3
"""Generate review contact sheets in SourceArt/Review/ per docs/art-direction.md."""

from __future__ import annotations

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

PROJECT_ROOT = Path(__file__).resolve().parents[2]
REVIEW_DIR = PROJECT_ROOT / "SourceArt" / "Review"
REGULAR_FONT = (
    PROJECT_ROOT
    / "Assets"
    / "Resources"
    / "Fonts"
    / "SourceHanSerif"
    / "SourceHanSerifCN-Regular.otf"
)
BOLD_FONT = (
    PROJECT_ROOT
    / "Assets"
    / "Resources"
    / "Fonts"
    / "SourceHanSerif"
    / "SourceHanSerifCN-Bold.otf"
)

# Fixed palette from docs/art-direction.md section 2
PALETTE = {
    "jiao_mo": (0x1A, 0x19, 0x17),
    "nong_mo": (0x2E, 0x2B, 0x28),
    "zhong_mo": (0x4A, 0x46, 0x42),
    "dan_mo": (0x8A, 0x85, 0x7E),
    "qing_mo": (0xC9, 0xC3, 0xB8),
    "xuan_zhi": (0xF2, 0xEC, 0xE0),
    "jiu_zhi": (0xE6, 0xDD, 0xCB),
    "zhu_sha": (0xB8, 0x32, 0x2A),
    "zhe_shi": (0x9C, 0x6B, 0x3C),
    "hua_qing": (0x3D, 0x5A, 0x6C),
}


def build_font_specimen_sheet() -> Path:
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)
    img = Image.new("RGB", (960, 540), PALETTE["xuan_zhi"])
    draw = ImageDraw.Draw(img)

    f_hero = ImageFont.truetype(str(BOLD_FONT), 80)
    f_title = ImageFont.truetype(str(BOLD_FONT), 48)
    f_sub = ImageFont.truetype(str(BOLD_FONT), 32)
    f_body_b = ImageFont.truetype(str(BOLD_FONT), 24)
    f_body = ImageFont.truetype(str(REGULAR_FONT), 24)
    f_cap = ImageFont.truetype(str(REGULAR_FONT), 16)

    # Outer frame & old-paper specimen card aligned to 8px grid
    draw.rectangle([24, 24, 936, 516], outline=PALETTE["qing_mo"], width=2)
    draw.rectangle([40, 152, 920, 488], fill=PALETTE["jiu_zhi"], outline=PALETTE["jiao_mo"], width=2)

    # Header (left-weighted asymmetric layout with cinnabar accent)
    draw.text((48, 36), "剑", font=f_hero, fill=PALETTE["jiao_mo"])
    draw.rectangle([144, 56, 152, 112], fill=PALETTE["zhu_sha"])
    draw.text((168, 44), "思源宋体 CN 2.003R 子集对照板", font=f_title, fill=PALETTE["nong_mo"])
    draw.text(
        (168, 108),
        "SIL OFL 1.1 · Regular (1.31 MB) + Bold (1.35 MB) · 3,965 Glyphs",
        font=f_cap,
        fill=PALETTE["zhong_mo"],
    )

    # Fixed 5-tier scale rows (80 / 48 / 32 / 24 / 16)
    y = 176
    draw.text((64, y), "Bold 32px：水墨武侠 · 胜 利 / 落 败 · 排行榜 · 升级选择", font=f_sub, fill=PALETTE["jiao_mo"])
    y += 56
    draw.text((64, y), "Bold 24px：开始战斗  继续游戏  返回主菜单  波次 1/10  连击 12 连", font=f_body_b, fill=PALETTE["nong_mo"])
    y += 44
    draw.text((64, y), "Regular 24px：离线游玩 · 游侠 · 击杀数 48 · 存活时间 03:20 · 气 85/100", font=f_body, fill=PALETTE["zhong_mo"])
    y += 44
    draw.text((64, y), "Regular 16px：禁用态淡墨示例 · 标点：，。！？；：“”‘’（）【】《》—…·、", font=f_cap, fill=PALETTE["dan_mo"])
    y += 36
    draw.text((64, y), "项目二级扩展字：渲 筝 罡 茗 阈 赭  |  战斗飘字：弹反  破  暴击 999", font=f_body, fill=PALETTE["jiao_mo"])
    y += 48

    # Palette swatches strip
    swatches = [
        ("焦墨", PALETTE["jiao_mo"]),
        ("浓墨", PALETTE["nong_mo"]),
        ("重墨", PALETTE["zhong_mo"]),
        ("淡墨", PALETTE["dan_mo"]),
        ("清墨", PALETTE["qing_mo"]),
        ("宣纸", PALETTE["xuan_zhi"]),
        ("旧纸", PALETTE["jiu_zhi"]),
        ("朱砂", PALETTE["zhu_sha"]),
        ("赭石", PALETTE["zhe_shi"]),
        ("花青", PALETTE["hua_qing"]),
    ]
    x = 64
    for name, rgb in swatches:
        draw.rectangle([x, y, x + 72, y + 32], fill=rgb, outline=PALETTE["jiao_mo"], width=1)
        draw.text((x + 16, y + 38), name, font=f_cap, fill=PALETTE["nong_mo"])
        x += 84

    out_path = REVIEW_DIR / "contact-sheet-source-han-serif.png"
    img.save(out_path)
    return out_path


def build_combat_art_contact_sheet() -> Path:
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)
    img = Image.new("RGB", (960, 540), PALETTE["xuan_zhi"])
    draw = ImageDraw.Draw(img)

    f_title = ImageFont.truetype(str(BOLD_FONT), 32)
    f_cap = ImageFont.truetype(str(REGULAR_FONT), 16)

    draw.text((32, 24), "战斗水墨资源对照板（Bilinear 过滤 · 固定色板检视）", font=f_title, fill=PALETTE["jiao_mo"])

    entries = [
        ("Player Idle", PROJECT_ROOT / "Assets/Resources/CombatArt/Player/Idle.png", 64),
        ("Player Attack", PROJECT_ROOT / "Assets/Resources/CombatArt/Player/Attack.png", 64),
        ("Grunt Idle", PROJECT_ROOT / "Assets/Resources/CombatArt/Enemies/Grunt/Idle.png", 64),
        ("Archer Idle", PROJECT_ROOT / "Assets/Resources/CombatArt/Enemies/Archer/Idle.png", 64),
        ("Elite Idle", PROJECT_ROOT / "Assets/Resources/CombatArt/Enemies/Elite/Idle.png", 96),
        ("Boss Idle", PROJECT_ROOT / "Assets/Resources/CombatArt/Enemies/Boss/Idle.png", 96),
        ("InkSlash", PROJECT_ROOT / "Assets/Resources/Sprites/Items/InkSlash.png", None),
        ("InkBolt", PROJECT_ROOT / "Assets/Resources/Sprites/Items/InkBolt.png", None),
    ]

    cols = 4
    card_w, card_h = 216, 208
    for idx, (label, path, cell_w) in enumerate(entries):
        col = idx % cols
        row = idx // cols
        x0 = 32 + col * (card_w + 16)
        y0 = 80 + row * (card_h + 16)
        draw.rectangle([x0, y0, x0 + card_w, y0 + card_h], fill=PALETTE["jiu_zhi"], outline=PALETTE["zhong_mo"], width=2)
        if path.is_file():
            sprite = Image.open(path).convert("RGBA")
            if cell_w is not None and sprite.width >= cell_w:
                sprite = sprite.crop((0, 0, cell_w, sprite.height))
            scale = min(144 / max(1, sprite.width), 144 / max(1, sprite.height))
            tw = max(1, int(round(sprite.width * scale)))
            th = max(1, int(round(sprite.height * scale)))
            resized = sprite.resize((tw, th), Image.Resampling.BILINEAR)
            px = x0 + (card_w - tw) // 2
            py = y0 + 16 + (144 - th) // 2
            img.paste(resized, (px, py), resized)
        draw.text((x0 + 16, y0 + card_h - 32), label, font=f_cap, fill=PALETTE["jiao_mo"])

    out_path = REVIEW_DIR / "contact-sheet-combat-art.png"
    img.save(out_path)
    return out_path


def main() -> int:
    font_sheet = build_font_specimen_sheet()
    art_sheet = build_combat_art_contact_sheet()
    print(f"Generated: {font_sheet}")
    print(f"Generated: {art_sheet}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
