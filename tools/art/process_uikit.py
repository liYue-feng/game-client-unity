"""处理协调方提供的 UI 与场景原图，生成统一透明度和色板的 PNG。"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
PAPER = (242, 236, 224)
PALETTE = [(26, 25, 23), (46, 43, 40), (74, 70, 66), (138, 133, 126), (201, 195, 184)]
VERMILION = (184, 50, 42)
OCHRE = (156, 107, 60)
AZURE = (61, 90, 108)
SCENES = {f"bg{chapter}-{layer}" for chapter in (1, 2) for layer in ("far", "mid", "near")}
MAPS = {"map1", "map2"}
SOFT_TRANSPARENT = {name for name in ("vig1-1", "vig1-2", "vig1-3", "vig1-4", "vig1-5", "vig2-1", "vig2-2", "vig2-3", "vig2-4", "vig2-5", "char-2b-elite", "char-3b-paper")}


def unpremultiply_white(source: Image.Image) -> Image.Image:
    """从白底图提取 alpha，并按白底反乘公式恢复前景颜色。"""
    data = np.asarray(source.convert("RGB"), dtype=np.float32)
    alpha = 1.0 - np.min(data, axis=2) / 255.0
    alpha = np.clip(alpha, 0.0, 1.0)
    denominator = np.maximum(alpha[..., None], 1.0 / 255.0)
    color = np.clip(np.rint((data - 255.0 * (1.0 - alpha[..., None])) / denominator), 0, 255).astype(np.uint8)
    color[alpha <= 0.0] = 0
    alpha_out = np.rint(alpha * 255.0).astype(np.uint8)
    black_ink = np.max(data, axis=2) <= 12.0
    alpha_out[black_ink] = np.maximum(alpha_out[black_ink], 235)
    rgba = np.dstack((color, alpha_out))
    return Image.fromarray(rgba, "RGBA")


def process(source: Path, target: Path, asset_id: str) -> None:
    """按 UI、场景、地图或透明小景的用途执行对应后处理。"""
    original = Image.open(source).convert("RGB")
    image = unpremultiply_white(original)
    if asset_id in MAPS:
        paper = Image.new("RGBA", image.size, (*PAPER, 255))
        source_rgb = np.asarray(original, dtype=np.float32)
        base = np.asarray(PAPER, dtype=np.float32).reshape(1, 1, 3)
        alpha = np.asarray(image.getchannel("A"), dtype=np.float32)[..., None] / 255.0
        multiply = base * ((1.0 - alpha) + alpha * source_rgb / 255.0)
        rgb = np.clip(np.rint(multiply), 0, 255).astype(np.uint8)
        paper = Image.fromarray(np.dstack((rgb, np.full(alpha.shape[:2], 255, dtype=np.uint8))), "RGBA")
        image = paper
    elif asset_id in SCENES or asset_id in SOFT_TRANSPARENT:
        pass
    else:
        data = np.asarray(image, dtype=np.uint8).copy()
        alpha = data[..., 3]
        opaque = alpha > 0
        is_red = asset_id in {"btn-vermilion", "bar-hp", "seal-square", "seal-round", "seal-oval"}
        colors = data[..., :3].astype(np.int16)
        black_ink = opaque & (np.max(colors, axis=2) <= 12)
        colors[black_ink] = np.asarray(PALETTE[0], dtype=np.int16)
        red_mask = opaque & (colors[..., 0] - np.max(colors[..., 1:], axis=2) > 18) if is_red else np.zeros(alpha.shape, dtype=bool)
        palette = np.asarray(PALETTE, dtype=np.int16)
        distances = ((colors[..., None, :] - palette[None, None, :, :]) ** 2).sum(axis=-1)
        mapped = palette[distances.argmin(axis=-1)].astype(np.uint8)
        mapped[red_mask] = VERMILION
        mapped[~opaque] = 0
        data[..., :3] = mapped
        image = Image.fromarray(data, "RGBA")
    bbox = image.getchannel("A").getbbox()
    if bbox:
        image = image.crop(bbox)
    target.parent.mkdir(parents=True, exist_ok=True)
    image.save(target)


def color_lint(image_path: Path) -> float:
    """返回非 UI 图像中不属于指定色板的非透明像素比例。"""
    image = np.asarray(Image.open(image_path).convert("RGBA"))
    visible = image[..., 3] > 0
    if not np.any(visible):
        return 0.0
    colors = image[..., :3][visible].astype(np.int16)[::16]
    palette = np.asarray(PALETTE + [PAPER, (230, 221, 203), VERMILION, OCHRE, AZURE], dtype=np.int16)
    distances = ((colors[:, None, :] - palette[None, :, :]) ** 2).sum(axis=2)
    return float(np.mean(np.min(distances, axis=1) > 18 * 18))


def create_paper_tile(target: Path, size: int = 512) -> None:
    """生成可平铺的不透明宣纸底图，颜色接近规范宣纸色。"""
    rng = np.random.default_rng(20261205)
    grain = rng.normal(0.0, 0.7, (size, size, 1))
    base = np.asarray(PAPER, dtype=np.float32).reshape(1, 1, 3)
    pixels = np.clip(np.rint(base + grain), 0, 255).astype(np.uint8)
    pixels[:, -1, :] = pixels[:, 0, :]
    pixels[-1, :, :] = pixels[0, :, :]
    Image.fromarray(pixels, "RGB").save(target)


def create_review_boards(assets: list[dict[str, str]]) -> None:
    """将每类处理结果合成在宣纸底色上，生成目检对照板。"""
    review_groups = {
        "uikit-backgrounds": sorted(SCENES),
        "uikit-maps": sorted(MAPS),
        "uikit-vignettes": sorted(SOFT_TRANSPARENT - {"char-2b-elite", "char-3b-paper"}),
        "uikit-characters": ["char-2b-elite", "char-3b-paper"],
        "uikit-ui": [item["asset_id"] for item in assets if item["asset_id"] not in (SCENES | MAPS | SOFT_TRANSPARENT)],
    }
    paths = {item["asset_id"]: ROOT / item["path"] for item in assets}
    review = ROOT / "SourceArt" / "Review"
    review.mkdir(parents=True, exist_ok=True)
    for board_name, asset_ids in review_groups.items():
        cards = []
        for asset_id in asset_ids:
            with Image.open(paths[asset_id]) as source:
                thumbnail = source.convert("RGBA")
                thumbnail.thumbnail((220, 130))
                card = Image.new("RGBA", (240, 165), (*PAPER, 255))
                card.alpha_composite(thumbnail, ((240 - thumbnail.width) // 2, 5))
                ImageDraw.Draw(card).text((6, 140), asset_id, fill=PALETTE[0])
                cards.append(card.convert("RGB"))
        columns = 4
        rows = (len(cards) + columns - 1) // columns
        sheet = Image.new("RGB", (columns * 240, rows * 165), (230, 221, 203))
        for index, card in enumerate(cards):
            sheet.paste(card, ((index % columns) * 240, (index // columns) * 165))
        sheet.save(review / f"{board_name}.png")


def main() -> None:
    """按原图清单处理全部素材或指定优先类别。"""
    parser = argparse.ArgumentParser()
    parser.add_argument("--category", choices=("priority", "all"), default="all")
    args = parser.parse_args()
    manifest_path = ROOT / "SourceArt" / "Generated" / "manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    source_root = ROOT / "SourceArt"
    raw_root = Path(r"F:\ui-concepts\uikit-raw")
    catalog_path = ROOT / "SourceArt" / "Generated" / "prompt-catalog.json"
    jobs_path = Path(r"F:\ui-concepts\uikit-jobs.json")
    jobs = json.loads(jobs_path.read_text(encoding="utf-8"))
    priority = ("buttons", "bars", "panels", "seals", "hud", "frames")
    old_by_id = {item["asset_id"]: item for item in manifest.get("uikit_assets", [])}
    borders = {"btn-ink-a": [192,192,48,48], "btn-ink-b": [192,192,48,48], "btn-vermilion": [192,192,48,48], "btn-sub-a": [192,192,8,8], "btn-sub-b": [192,192,8,8], "bar-track": [64,64,8,8], "bar-hp": [64,64,8,8], "bar-qi": [64,64,8,8], "bar-exp": [64,64,6,6], "scroll-h": [96,96,64,64], "scroll-v": [64,64,96,96], "panel-mounted": [96,96,96,96], "panel-torn": [48,48,48,48], "frame-title": [96,96,32,32], "frame-wave": [96,96,32,32]}
    entries = []
    for name, job in jobs.items():
        src = raw_root / f"{name}.png"
        group = "buttons" if name.startswith("btn-") else "bars" if name.startswith("bar-") else "panels" if name.startswith(("scroll-", "panel-")) else "frames" if name.startswith("frame-") else "seals" if name.startswith("seal-") else "hud" if name in ("joy-base", "joy-knob", "avatar-frame") or name.startswith("skill-") else "nav" if name in ("lock-seal", "back-stroke", "select-glow") else "backgrounds" if name.startswith("bg") else "maps" if name.startswith("map") else "vignettes" if name.startswith("vig") else "characters"
        if args.category == "priority" and group not in priority:
            continue
        out_dir = source_root / ("Backgrounds/ch1" if name.startswith("bg1-") else "Backgrounds/ch2" if name.startswith("bg2-") else "Maps/vignettes" if group == "vignettes" else "Maps" if group == "maps" else "Generated/Characters" if group == "characters" else "UIKit/" + group)
        out = out_dir / (name + ".png")
        out_dir.mkdir(parents=True, exist_ok=True)
        process(src, out, name)
        width, height = Image.open(out).size
        entry = {"asset_id": name, "path": out.relative_to(ROOT).as_posix(), "model": "Max JOJO relay / gpt-image-2，由协调方生成", "prompt": job["prompt"], "sha256": hashlib.sha256(out.read_bytes()).hexdigest(), "size": f"{width}x{height}", "border_lrtb": borders.get(name, [0,0,0,0])}
        if name in MAPS or name in SOFT_TRANSPARENT:
            entry["color_lint_ratio"] = round(color_lint(out), 5)
            entry["color_lint_severity"] = "warning_only"
        entries.append(entry)
    manifest["uikit_assets"] = entries
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    catalog["uikit_assets"] = [{"asset_id": e["asset_id"], "prompt": e["prompt"], "model": e["model"], "path": e["path"], "sha256": e["sha256"], "size": e["size"], "border_lrtb": e["border_lrtb"]} for e in entries]
    catalog_path.write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding="utf-8")
    create_paper_tile(source_root / "Backgrounds" / "paper-tile.png")
    create_review_boards(entries)


if __name__ == "__main__":
    main()
