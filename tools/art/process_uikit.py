"""处理协调方提供的 UI 与场景原图，生成统一透明度和色板的 PNG。"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
PAPER = (242, 236, 224)
PALETTE = [(26, 25, 23), (46, 43, 40), (74, 70, 66), (138, 133, 126), (201, 195, 184)]
VERMILION = (184, 50, 42)
OCHRE = (156, 107, 60)
AZURE = (61, 90, 108)
PAPER_TEX = Image.open(ROOT / "SourceArt" / "Generated" / "paper-texture.png").convert("RGB") if (ROOT / "SourceArt" / "Generated" / "paper-texture.png").exists() else None


def process(source: Path, target: Path, asset_id: str, texture: bool = False) -> None:
    """对白底原图执行反乘去背、色板映射，并可选叠加宣纸纹理。"""
    image = Image.open(source).convert("RGB")
    data = np.asarray(image, dtype=np.int16)
    is_red = asset_id in {"btn-vermilion", "bar-hp", "seal-square", "seal-round", "seal-oval"}
    is_scene = asset_id.startswith(("bg", "vig"))
    r, g, b = data[..., 0], data[..., 1], data[..., 2]
    white_distance = np.maximum.reduce((255-r, 255-g, 255-b))
    red_mask = (r-g > 24) & (r > g * 1.28) if is_red else np.zeros(r.shape, dtype=bool)
    strength = np.clip(np.rint(np.where(red_mask, (r-np.maximum(g,b))*2, (white_distance-6)*2.0)), 0, 255).astype(np.uint8)
    colors = np.stack((r,g,b), axis=-1)
    palette = np.asarray(PALETTE, dtype=np.int16)
    distances = ((colors[..., None, :] - palette[None,None,:,:]) ** 2).sum(axis=-1)
    mapped = palette[distances.argmin(axis=-1)]
    if is_scene:
        warm = (r > g * 1.22) & (r-g > 16)
        mapped[warm] = OCHRE
    mapped[red_mask] = VERMILION
    rgba = np.dstack((mapped.astype(np.uint8), strength))
    image = Image.fromarray(rgba, "RGBA")
    if texture:
        if PAPER_TEX:
            paper = PAPER_TEX.resize(image.size)
        else:
            paper = Image.new("RGB", image.size, PAPER)
        image.alpha_composite(paper.convert("RGBA"))
    bbox = image.getchannel("A").getbbox()
    if bbox:
        image = image.crop(bbox)
    target.parent.mkdir(parents=True, exist_ok=True)
    image.save(target)


def main() -> None:
    """按原图清单处理全部素材或指定优先类别。"""
    parser = argparse.ArgumentParser()
    parser.add_argument("--category", choices=("priority", "all"), default="all")
    args = parser.parse_args()
    manifest_path = ROOT / "SourceArt" / "Generated" / "manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    source_root = ROOT / "SourceArt"
    catalog_path = ROOT / "SourceArt" / "Generated" / "prompt-catalog.json"
    jobs_path = Path(r"F:\ui-concepts\uikit-jobs.json")
    jobs = json.loads(jobs_path.read_text(encoding="utf-8"))
    priority = ("buttons", "bars", "panels", "seals", "hud", "frames")
    entries = []
    for name, job in jobs.items():
        src = next(source_root.glob(f"**/{name}.png"))
        group = "buttons" if name.startswith("btn-") else "bars" if name.startswith("bar-") else "panels" if name.startswith(("scroll-", "panel-")) else "frames" if name.startswith("frame-") else "seals" if name.startswith("seal-") else "hud" if name in ("joy-base", "joy-knob", "avatar-frame") or name.startswith("skill-") else "nav" if name in ("lock-seal", "back-stroke", "select-glow") else "backgrounds" if name.startswith("bg") else "maps" if name.startswith("map") else "vignettes" if name.startswith("vig") else "characters"
        if args.category == "priority" and group not in priority:
            continue
        out = src.with_name(name + ".png")
        process(src, out, name, group in ("backgrounds", "maps", "vignettes"))
        entries.append({"asset_id": name, "path": out.relative_to(ROOT).as_posix(), "model": "Max JOJO relay / gpt-image-2，由协调方生成", "prompt": job["prompt"], "sha256": hashlib.sha256(out.read_bytes()).hexdigest(), "size": f"{Image.open(out).width}x{Image.open(out).height}"})
    manifest["uikit_assets"] = entries
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    catalog["uikit_assets"] = [{"asset_id": e["asset_id"], "prompt": e["prompt"], "model": e["model"]} for e in entries]
    catalog_path.write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
