#!/usr/bin/env python3
"""Build subsetted Chinese calligraphy fonts (ZhiMangXing & MaShanZheng) for UI titles and labels.

Follows docs/art-direction.md section 10:
  - ZhiMangXing-Regular.ttf : Large hero/section/result titles ("剑", "胜利", "落败", chapter titles).
  - MaShanZheng-Regular.ttf : Buttons, stage names, scroll titles, seal badges.
  - Both fonts are SIL OFL 1.1; licenses are copied alongside metadata into Assets/Fonts/Calligraphy/.
  - Reports symbols unavailable in each upstream font so the UI fallback can be checked separately.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
import tempfile
from pathlib import Path
from typing import Sequence

from fontTools import subset as ft_subset
from fontTools.ttLib import TTFont

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from subset_source_han_serif import (  # noqa: E402
    COMMON_CJK_PUNCTUATION_AND_SYMBOLS,
    HAN_RE,
    generate_printable_ascii,
    scan_project_characters,
)

# Extra curated characters guaranteed in the calligraphy subsets (titles, buttons, seals, chapters, stages, ranks)
CALLIGRAPHY_EXTRA_CHARS = (
    "剑墨胜败利落开始战斗选关天赋成就排行榜设置退出游戏返回主菜单继续重来重试本关下一关出战"
    "第一章第二章第三章墨林雨夜古寺林间初阵竹径伏弓寒潭雾障断崖风声墨渊深处山门雨幕古殿残钟"
    "钟楼孤影长廊迷雾幽殿墨尊江湖录铭榜通封已通关未解锁当前修为血气级波次暂停确定取消关闭"
    "研习领取升级强化行囊斩旋闪御破连击宗师剑锋剑势剑道饮血锻体铁壁回生步法疾风残影博学备战"
    "游侠离线在线连接中已就绪声音画质操作说明低中高第名次最高分暂无数据需要联网本地服务器存档"
    "一二三四五六七八九十百千万零"
    "0123456789"
    "，。！？；：“”‘’（）【】《》—…、：+-/:% "
)


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


def collect_calligraphy_charset(project_root: Path) -> tuple[list[str], dict[str, int]]:
    scanned = scan_project_characters(project_root)
    project_all = set().union(*scanned.values())
    extra = set(CALLIGRAPHY_EXTRA_CHARS + COMMON_CJK_PUNCTUATION_AND_SYMBOLS)
    ascii_chars = set(generate_printable_ascii())
    merged = sorted(project_all | extra | ascii_chars, key=ord)
    stats = {
        "scanned_project_chars": len(project_all),
        "curated_extra_chars": len(extra),
        "ascii_chars": len(ascii_chars),
        "merged_total_chars": len(merged),
    }
    return merged, stats


def subset_ttf(input_ttf: Path, output_ttf: Path, charset: Sequence[str]) -> dict[str, object]:
    output_ttf.parent.mkdir(parents=True, exist_ok=True)
    with TTFont(input_ttf) as src_tt:
        src_glyphs = len(src_tt.getGlyphOrder())
        src_cmap = src_tt.getBestCmap() or {}

    covered = [c for c in charset if ord(c) in src_cmap]
    missing = [c for c in charset if ord(c) not in src_cmap]
    missing_han = [c for c in missing if HAN_RE.fullmatch(c)]
    if missing_han:
        raise ValueError(f"{input_ttf.name} lacks required Han characters: {''.join(missing_han)}")

    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", suffix=".txt", delete=False) as tmp:
        tmp.write("".join(covered))
        text_file = Path(tmp.name)

    try:
        args = [
            str(input_ttf),
            f"--text-file={text_file}",
            f"--output-file={output_ttf}",
            "--name-IDs=*",
            "--name-legacy",
            "--name-languages=*",
            "--layout-features=kern,mark,mkmk,liga,ccmp,locl",
            "--glyph-names",
            "--symbol-cmap",
            "--legacy-cmap",
            "--notdef-glyph",
            "--notdef-outline",
            "--recommended-glyphs",
            "--no-recalc-timestamp",
        ]
        ft_subset.main(args)
    finally:
        text_file.unlink(missing_ok=True)

    with TTFont(output_ttf) as dst_tt:
        dst_glyphs = len(dst_tt.getGlyphOrder())
        dst_cmap = dst_tt.getBestCmap() or {}

    dropped = [c for c in covered if ord(c) not in dst_cmap]
    if dropped:
        raise RuntimeError(f"Dropped {len(dropped)} expected characters from {output_ttf.name}")

    src_size = input_ttf.stat().st_size
    dst_size = output_ttf.stat().st_size
    return {
        "source_file": input_ttf.name,
        "source_bytes": src_size,
        "source_sha256": sha256_file(input_ttf),
        "source_glyph_count": src_glyphs,
        "output_file": output_ttf.name,
        "output_bytes": dst_size,
        "output_sha256": sha256_file(output_ttf),
        "output_glyph_count": dst_glyphs,
        "size_reduction_percent": round((1.0 - dst_size / max(1, src_size)) * 100.0, 2),
        "covered_count": len(covered),
        "missing_from_source": [f"U+{ord(c):04X} ({c})" for c in missing if ord(c) >= 0x80],
    }


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--source-dir", type=Path, default=Path(r"F:\ui-concepts\fonts"))
    parser.add_argument("--staging-dir", type=Path, help="Write fonts and metadata here without changing Assets/.")
    args = parser.parse_args(argv)

    project_root = args.project_root.resolve()
    source_dir = args.source_dir.resolve()
    out_resources_dir = project_root / "Assets" / "Resources" / "Fonts" / "Calligraphy"
    out_meta_dir = project_root / "Assets" / "Fonts" / "Calligraphy"
    if args.staging_dir is not None:
        out_resources_dir = args.staging_dir.resolve() / "fonts"
        out_meta_dir = args.staging_dir.resolve() / "metadata"
    out_resources_dir.mkdir(parents=True, exist_ok=True)
    out_meta_dir.mkdir(parents=True, exist_ok=True)

    charset, stats = collect_calligraphy_charset(project_root)
    (out_meta_dir / "charset.txt").write_text("".join(charset), encoding="utf-8")

    font_specs = [
        ("ZhiMangXing-Regular.ttf", "ZhiMangXing-OFL.txt"),
        ("MaShanZheng-Regular.ttf", "MaShanZheng-OFL.txt"),
    ]

    results = []
    for ttf_name, license_name in font_specs:
        src_ttf = source_dir / ttf_name
        src_lic = source_dir / license_name
        if not src_ttf.is_file():
            raise FileNotFoundError(f"Missing source font: {src_ttf}")
        if src_lic.is_file():
            (out_meta_dir / license_name).write_bytes(src_lic.read_bytes())
        info = subset_ttf(src_ttf, out_resources_dir / ttf_name, charset)
        results.append(info)

    report = {
        "license": "SIL Open Font License 1.1",
        "coverage_policy": "All project Han characters must exist in both outputs. Missing upstream symbols are reported separately.",
        "charset_stats": stats,
        "fonts": results,
    }
    report_json = json.dumps(report, ensure_ascii=False, indent=2)
    (out_meta_dir / "subset-report.json").write_text(report_json + "\n", encoding="utf-8")
    print(report_json)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
