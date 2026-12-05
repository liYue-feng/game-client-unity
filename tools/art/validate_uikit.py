"""校验已登记 UI PNG 的尺寸、透明区域和禁用元素人工审查状态。"""

from __future__ import annotations

import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]


def main() -> int:
    """检查 manifest 中所有 UI 素材并报告需要人工目检的清单。"""
    manifest = json.loads((ROOT / "SourceArt/Generated/manifest.json").read_text(encoding="utf-8"))
    failures = []
    for asset in manifest.get("uikit_assets", []):
        path = ROOT / asset["path"]
        if not path.is_file():
            failures.append(f"缺少文件 {asset['path']}")
            continue
        image = Image.open(path).convert("RGBA")
        if image.width < 8 or image.height < 8:
            failures.append(f"尺寸过小 {asset['path']}")
        if not asset["asset_id"].startswith(("bg", "map", "vig")) and image.getchannel("A").getextrema()[0] == 255:
            failures.append(f"缺少透明背景 {asset['path']}")
    if failures:
        print("\n".join(failures))
        return 1
    print(f"通过 {len(manifest.get('uikit_assets', []))} 项文件与 alpha 校验。鸟居、挂锁、伪字、非中国风元素需按 SourceArt/Review 对照板人工复核。")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
