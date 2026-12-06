#!/usr/bin/env python3
"""Rebuild the Ma Shan Zheng UI subset without changing the existing Zhi Mang Xing title font."""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import unicodedata
from pathlib import Path
from typing import Sequence

from fontTools import subset as ft_subset
from fontTools.misc.roundTools import otRound
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable

EXTENSIONS = {".cs", ".asset", ".unity", ".prefab", ".csv", ".tsv", ".json", ".yaml", ".yml", ".txt"}
LITERALS = re.compile(r'''//[^\x0D\x0A]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*' ''', re.VERBOSE)
ESCAPES = re.compile(r"(?<!\\)\\(?:u([0-9a-fA-F]{4})|U([0-9a-fA-F]{8}))")


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


def collect_calligraphy_charset(project_root: Path) -> tuple[list[str], dict[str, int]]:
    assets = project_root / "Assets"
    project_all = set()
    for path in assets.rglob("*"):
        parts = path.relative_to(assets).parts
        if path.suffix not in EXTENSIONS or not path.is_file() or parts[0] == "Plugins" or "Fonts" in parts[:-1]:
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        if path.suffix == ".cs":
            text = "".join(token.group() for token in LITERALS.finditer(text) if not token.group().startswith("/"))
        text = ESCAPES.sub(decode_escape, text)
        project_all.update(ch for ch in text if ord(ch) > 127 and not ch.isspace()
                           and unicodedata.category(ch) not in {"Cc", "Cs"} and ch != "\ufeff")
    common = set("".join((project_root / "tools/fonts/tghz-2013-level-1.txt").read_text(encoding="utf-8").split()))
    if len(common) != 3500:
        raise ValueError(f"Expected 3500 common characters, got {len(common)}")
    ascii_chars = set(map(chr, range(32, 127)))
    merged = sorted(project_all | common | ascii_chars, key=ord)
    stats = {
        "scanned_project_chars": len(project_all),
        "common_chars": len(common),
        "ascii_chars": len(ascii_chars),
        "merged_total_chars": len(merged),
    }
    return merged, stats


def decode_escape(match: re.Match) -> str:
    point = int(match.group(1) or match.group(2), 16)
    return chr(point) if 0x20 <= point <= 0x10ffff and not 0xd800 <= point <= 0xdfff else match.group()


def import_missing(font: TTFont, donor: TTFont, missing: set[int]) -> None:
    """Import only missing outlines, with no donor hinting or unrelated font tables."""
    donor_map = donor.getBestCmap()
    unresolved = missing - donor_map.keys()
    if unresolved:
        raise ValueError(f"No outline in either source: {sorted(map(hex, unresolved))}")
    source_map = font.getBestCmap().copy()
    glyphs = donor.getGlyphSet()
    scale = font["head"].unitsPerEm / donor["head"].unitsPerEm
    order = font.getGlyphOrder().copy()
    for point in sorted(missing):
        name = f"supplement{point:04X}"
        donor_name = donor_map[point]
        outline = DecomposingRecordingPen(glyphs)
        glyphs[donor_name].draw(outline)
        pen = TTGlyphPen(None)
        outline.replay(TransformPen(pen, (scale, 0, 0, scale, 0, 0)))
        font["glyf"][name] = pen.glyph()
        advance, lsb = donor["hmtx"][donor_name]
        font["hmtx"][name] = (otRound(advance * scale), otRound(lsb * scale))
        order.append(name)
        source_map[point] = name
        for table in font["cmap"].tables:
            if table.isUnicode() and (point <= 0xffff or table.format == 12):
                table.cmap[point] = name
    font.setGlyphOrder(order)
    if any(point > 0xffff for point in missing) and not any(t.format == 12 for t in font["cmap"].tables):
        cmap = CmapSubtable.newSubtable(12)
        cmap.platformID, cmap.platEncID, cmap.language, cmap.cmap = 3, 10, 0, source_map
        font["cmap"].tables.append(cmap)
    if missing:
        for rec in font["name"].names:
            if rec.nameID == 0:
                rec.string = rec.toUnicode() + "\nSupplementary outlines: " + donor["name"].getDebugName(0)


def subset_ttf(input_ttf: Path, output_ttf: Path, charset: Sequence[str], supplement: Path) -> dict[str, object]:
    output_ttf.parent.mkdir(parents=True, exist_ok=True)
    with TTFont(input_ttf, recalcTimestamp=False) as src_tt, TTFont(supplement) as donor:
        src_glyphs = len(src_tt.getGlyphOrder())
        missing = set(map(ord, charset)) - src_tt.getBestCmap().keys()
        import_missing(src_tt, donor, missing)
        options = ft_subset.Options()
        options.name_IDs = ["*"]
        options.name_languages = ["*"]
        options.layout_features = ["kern", "mark", "mkmk", "liga", "ccmp", "locl"]
        subset = ft_subset.Subsetter(options=options)
        subset.populate(text="".join(charset))
        subset.subset(src_tt)
        src_tt.save(output_ttf)

    with TTFont(output_ttf) as dst_tt:
        dst_glyphs = len(dst_tt.getGlyphOrder())
        dst_cmap = dst_tt.getBestCmap() or {}

    dropped = [c for c in charset if ord(c) not in dst_cmap]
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
        "covered_count": len(dst_cmap),
        "supplement_file": supplement.name,
        "supplement_sha256": sha256_file(supplement),
        "supplemented": [f"U+{c:04X} ({chr(c)})" for c in sorted(missing)],
    }


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--source-dir", type=Path, default=Path(r"F:\ui-concepts\fonts"))
    parser.add_argument("--supplement", type=Path, required=True, help="OFL LXGWWenKai-Regular.ttf")
    parser.add_argument("--supplement-ofl", type=Path, required=True, help="OFL.txt from the same donor release")
    args = parser.parse_args(argv)

    project_root = args.project_root.resolve()
    source_dir = args.source_dir.resolve()
    out_resources_dir = project_root / "Assets" / "Resources" / "Fonts" / "Calligraphy"
    out_meta_dir = project_root / "Assets" / "Fonts" / "Calligraphy"
    out_resources_dir.mkdir(parents=True, exist_ok=True)
    out_meta_dir.mkdir(parents=True, exist_ok=True)

    charset, stats = collect_calligraphy_charset(project_root)
    ttf_name = "MaShanZheng-Regular.ttf"
    donor_license = args.supplement_ofl.read_text(encoding="utf-8-sig")
    info = subset_ttf(source_dir / ttf_name, out_resources_dir / ttf_name, charset, args.supplement)
    (out_meta_dir / "LXGWWenKai-OFL.txt").write_text(
        "\n".join(line.rstrip() for line in donor_license.splitlines()) + "\n", encoding="utf-8")
    (out_meta_dir / "charset.txt").write_text("".join(charset) + "\n", encoding="utf-8")
    report_path = out_meta_dir / "subset-report.json"
    previous = json.loads(report_path.read_text(encoding="utf-8"))
    results = [font for font in previous["fonts"] if font["output_file"] != ttf_name] + [info]

    report = {
        "license": "SIL Open Font License 1.1",
        "fallback_policy": "Zhi Mang Xing falls back to the Ma Shan Zheng UI subset.",
        "charset_stats": stats,
        "fonts": results,
    }
    report_json = json.dumps(report, ensure_ascii=False, indent=2)
    report_path.write_text(report_json + "\n", encoding="utf-8")
    print(json.dumps(info, ensure_ascii=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
