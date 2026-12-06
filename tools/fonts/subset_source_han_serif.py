#!/usr/bin/env python3
"""Scan project assets for glyphs and build subsetted Source Han Serif CN fonts.

Official upstream source:
  https://github.com/adobe-fonts/source-han-serif/releases/tag/2.003R
  https://github.com/adobe-fonts/source-han-serif/releases/download/2.003R/14_SourceHanSerifCN.zip

This script collects:
  1. GB2312 Level-1 common Simplified Chinese characters (3,755 hanzi, zones 16-55).
  2. All printable ASCII characters (U+0020..U+007E).
  3. Common Chinese punctuation and UI symbols.
  4. All characters actually appearing in C# string literals, Prefabs,
     ScriptableObject assets, and Unity scenes (including \\uXXXX escapes).

It then invokes fontTools (pyftsubset) to subset the chosen Source Han Serif CN
weights for WeChat Mini Game package size optimization.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import tempfile
import urllib.request
import zipfile
from pathlib import Path
from typing import Iterable, Sequence

from fontTools import subset as ft_subset
from fontTools.ttLib import TTFont

OFFICIAL_VERSION = "2.003R"
OFFICIAL_RELEASE_URL = (
    "https://github.com/adobe-fonts/source-han-serif/releases/tag/2.003R"
)
OFFICIAL_ZIP_NAME = "14_SourceHanSerifCN.zip"
OFFICIAL_ZIP_URL = (
    "https://github.com/adobe-fonts/source-han-serif/releases/download/"
    "2.003R/14_SourceHanSerifCN.zip"
)
OFFICIAL_ZIP_SHA256 = (
    "aa3f9134809de83bb2add0bd965e61421772ce2fd8628fe98516b77c93e1d819"
)
OFFICIAL_LICENSE_SHA256 = (
    "9ff5bb567e1b92c801fc1069e5fbf992ff8efccacb9db94e5959a5b3ba9bb903"
)

DEFAULT_WEIGHTS = ("Regular", "Bold")
CONFIG_EXTENSIONS = {".prefab", ".asset", ".unity", ".json", ".xml", ".csv", ".yaml", ".yml"}
UI_DOCS = ("ui*.md", "art-direction.md", "chapter2-*.md", "battle-1to1.md")

# Common Chinese punctuation, fullwidth forms, and UI symbols used in ink-wash UI.
COMMON_CJK_PUNCTUATION_AND_SYMBOLS = (
    "\u3000"  # IDEOGRAPHIC SPACE
    "\u3001\u3002\u3003\u3005\u3008\u3009\u300a\u300b"
    "\u300c\u300d\u300e\u300f\u3010\u3011\u3014\u3015\u3016\u3017"
    "\u2014\u2013\u2015\u2018\u2019\u201c\u201d\u2026\u2025\u00b7\u2022\u2027\u30fb"
    "\uff01\uff02\uff03\uff04\uff05\uff06\uff07\uff08\uff09\uff0a\uff0b\uff0c\uff0d\uff0e\uff0f"
    "\uff1a\uff1b\uff1c\uff1d\uff1e\uff1f\uff20\uff3b\uff3c\uff3d\uff3e\uff3f\uff40\uff5b\uff5c\uff5d\uff5e\uffe5"
    "\u2212\u00d7\u00f7\u00b1\u2190\u2191\u2192\u2193"
    "\u2713\u2715\u2717\u25cf\u25cb\u25d0\u21bb\u2605\u2606\u25c6\u25c7\u25a0\u25a1\u203b"
)

_CS_STRING_RE = re.compile(
    r"""
    (?P<verbatim>@"(?:""|[^"])*")
    |
    (?P<regular>"(?:\\.|[^"\\])*")
    |
    (?P<char>'(?:\\.|[^'\\])*')
    """,
    re.VERBOSE | re.DOTALL,
)

_UNICODE_ESCAPE_RE = re.compile(r"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})|\\x([0-9a-fA-F]{1,4})")
HAN_RE = re.compile(r"[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\U00020000-\U000323af]")


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


# Curated wuxia / ink-wash domain hanzi outside GB2312 Level-1
# (e.g., pigment names like 赭, martial-arts/equipment/ghost terms).
WUXIA_EXTRA_HANZI = (
    "赭砚篆煞罡诀箓噬穹沧溟霄冥戟弩铠袍笠蓑箫琵琶弈茗醺酣敕傀儡魑魅魍魉"
    "烬渊凛冽凛冽啸霆岚岫壑蛟螭玄翎锋锷鞘刃戟"
)


def generate_gb2312_level1_chars() -> list[str]:
    """Return all 3,755 GB2312 Level-1 common Simplified Chinese characters.

    In GB2312-80 (EUC-CN), Level-1 hanzi occupy zones 16..55 (first byte 0xB0..0xD7),
    positions 1..94 (second byte 0xA1..0xFE), excluding the 5 unassigned slots
    0xD7FA..0xD7FE at the end of zone 55.
    """
    chars: list[str] = []
    for lead in range(0xB0, 0xD8):
        for trail in range(0xA1, 0xFF):
            if lead == 0xD7 and trail >= 0xFA:
                continue
            chars.append(bytes([lead, trail]).decode("gb2312"))
    return chars


def generate_printable_ascii() -> list[str]:
    return [chr(cp) for cp in range(0x20, 0x7F)]


def decode_unicode_escapes(text: str) -> str:
    def _replace(match: re.Match[str]) -> str:
        hex_val = match.group(1) or match.group(2) or match.group(3)
        codepoint = int(hex_val, 16)
        if 0xD800 <= codepoint <= 0xDFFF or codepoint > 0x10FFFF:
            return match.group(0)
        return chr(codepoint)

    return _UNICODE_ESCAPE_RE.sub(_replace, text)


def _is_usable_char(ch: str) -> bool:
    code = ord(ch)
    if code < 0x20 or code == 0x7F:
        return False
    if 0xD800 <= code <= 0xDFFF:
        return False
    return True


def extract_chars_from_csharp(source: str) -> set[str]:
    """Extract characters appearing inside C# string/char literals."""
    # Also collect Han outside the simple lexer: quotes and comments inside
    # interpolated expressions must never cause a missed project character.
    chars = set(HAN_RE.findall(decode_unicode_escapes(source)))
    for match in _CS_STRING_RE.finditer(source):
        token = match.group(0)
        if match.group("verbatim"):
            body = token[2:-1].replace('""', '"')
        else:
            body = decode_unicode_escapes(token[1:-1])
        for ch in body:
            if _is_usable_char(ch):
                chars.add(ch)
    return chars


def extract_chars_from_unity_yaml(content: str) -> set[str]:
    """Extract non-ASCII and decoded \\uXXXX characters from Unity YAML files."""
    chars: set[str] = set()
    decoded = decode_unicode_escapes(content)
    for ch in decoded:
        if ord(ch) >= 0x80 and _is_usable_char(ch):
            chars.add(ch)
    return chars


def scan_project_characters(project_root: Path) -> dict[str, set[str]]:
    """Scan all project C#, serialized assets, game configs and UI documentation."""
    assets_dir = project_root / "Assets"
    buckets: dict[str, set[str]] = {
        "csharp": set(),
        "prefab": set(),
        "asset": set(),
        "unity": set(),
        "config": set(),
        "docs": set(),
    }

    for path in sorted(assets_dir.rglob("*")):
        if not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix != ".cs" and suffix not in CONFIG_EXTENSIONS:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig")
        except UnicodeDecodeError:
            # Unity also stores some .asset files as binary.
            if suffix != ".asset":
                raise
            continue

        if suffix == ".cs":
            buckets["csharp"].update(extract_chars_from_csharp(text))
        else:
            buckets.get(suffix[1:], buckets["config"]).update(extract_chars_from_unity_yaml(text))

    for pattern in UI_DOCS:
        for path in (project_root / "docs").glob(pattern):
            buckets["docs"].update(extract_chars_from_unity_yaml(path.read_text(encoding="utf-8-sig")))

    return buckets


def build_merged_charset(project_root: Path) -> tuple[list[str], dict[str, int], set[str]]:
    """Merge GB2312 Level-1 + ASCII + CJK punctuation + project scanned chars."""
    gb2312_chars = set(generate_gb2312_level1_chars())
    ascii_chars = set(generate_printable_ascii())
    punct_chars = set(COMMON_CJK_PUNCTUATION_AND_SYMBOLS)
    wuxia_extra = set(WUXIA_EXTRA_HANZI)
    scanned = scan_project_characters(project_root)

    project_all = set().union(*scanned.values())
    project_non_ascii = {c for c in project_all if ord(c) >= 0x80}
    base_chars = gb2312_chars | ascii_chars | punct_chars | wuxia_extra
    project_extra = project_non_ascii - (gb2312_chars | ascii_chars | punct_chars)

    merged = sorted(base_chars | project_all, key=ord)
    stats = {
        "gb2312_level1_count": len(gb2312_chars),
        "ascii_count": len(ascii_chars),
        "punctuation_and_symbols_count": len(punct_chars),
        "wuxia_domain_extra_count": len(wuxia_extra - gb2312_chars),
        "scanned_csharp_chars": len(scanned["csharp"]),
        "scanned_prefab_non_ascii": len(scanned["prefab"]),
        "scanned_asset_non_ascii": len(scanned["asset"]),
        "scanned_unity_non_ascii": len(scanned["unity"]),
        "scanned_config_non_ascii": len(scanned["config"]),
        "scanned_ui_docs_non_ascii": len(scanned["docs"]),
        "scanned_project_non_ascii_total": len(project_non_ascii),
        "scanned_project_extra_beyond_base": len(project_extra),
        "merged_total_chars": len(merged),
    }
    return merged, stats, project_all


def download_official_zip(dest_zip: Path, expected_sha256: str = OFFICIAL_ZIP_SHA256) -> Path:
    dest_zip.parent.mkdir(parents=True, exist_ok=True)
    if dest_zip.exists() and sha256_file(dest_zip) == expected_sha256:
        return dest_zip

    req = urllib.request.Request(
        OFFICIAL_ZIP_URL, headers={"User-Agent": "SourceHanSerifSubsetBuilder/1.0"}
    )
    with urllib.request.urlopen(req) as resp, dest_zip.open("wb") as out:
        while True:
            chunk = resp.read(65536)
            if not chunk:
                break
            out.write(chunk)

    actual = sha256_file(dest_zip)
    if expected_sha256 and actual != expected_sha256:
        raise ValueError(
            f"SHA-256 mismatch for {dest_zip}: expected {expected_sha256}, got {actual}"
        )
    return dest_zip


def resolve_source_fonts(
    source_dir: Path | None,
    zip_path: Path | None,
    weights: Sequence[str],
    work_dir: Path,
) -> tuple[dict[str, Path], Path | None]:
    """Locate or extract the official CN SubsetOTF files and LICENSE.txt."""
    search_roots: list[Path] = []
    if source_dir is not None:
        search_roots.append(source_dir)
        search_roots.append(source_dir / "SubsetOTF" / "CN")

    if zip_path is not None:
        extract_dir = work_dir / "extracted"
        extract_dir.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(zip_path, "r") as zf:
            zf.extractall(extract_dir)
        search_roots.insert(0, extract_dir / "SubsetOTF" / "CN")
        search_roots.insert(0, extract_dir)

    font_paths: dict[str, Path] = {}
    for weight in weights:
        filename = f"SourceHanSerifCN-{weight}.otf"
        found = None
        for root in search_roots:
            candidate = root / filename
            if candidate.is_file():
                found = candidate
                break
        if found is None:
            raise FileNotFoundError(
                f"Could not locate {filename} in {[str(p) for p in search_roots]}"
            )
        font_paths[weight] = found

    license_path = None
    for root in search_roots:
        candidate = root / "LICENSE.txt"
        if candidate.is_file():
            license_path = candidate
            break

    return font_paths, license_path


def subset_single_font(
    input_font: Path,
    output_font: Path,
    charset: Sequence[str],
    project_chars: Iterable[str],
) -> dict[str, object]:
    """Subset a single Source Han Serif CN OTF file via fontTools.subset."""
    output_font.parent.mkdir(parents=True, exist_ok=True)

    with TTFont(input_font) as src_tt:
        src_glyph_count = len(src_tt.getGlyphOrder())
        src_cmap = src_tt.getBestCmap() or {}

    project_char_set = set(project_chars)
    missing_in_source = sorted(
        [c for c in charset if ord(c) not in src_cmap], key=ord
    )
    missing_project_chars = sorted(
        [c for c in project_char_set if ord(c) not in src_cmap], key=ord
    )

    with tempfile.NamedTemporaryFile(
        mode="w", encoding="utf-8", suffix=".txt", delete=False
    ) as tmp:
        tmp.write("".join(charset))
        text_file = Path(tmp.name)

    try:
        args = [
            str(input_font),
            f"--text-file={text_file}",
            f"--output-file={output_font}",
            "--name-IDs=*",
            "--name-legacy",
            "--name-languages=*",
            "--layout-features=kern,mark,mkmk,liga,ccmp,locl,vert,vrt2",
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

    with TTFont(output_font) as dst_tt:
        dst_glyph_count = len(dst_tt.getGlyphOrder())
        dst_cmap = dst_tt.getBestCmap() or {}

    present_expected = [c for c in charset if ord(c) in src_cmap]
    dropped_unexpected = [c for c in present_expected if ord(c) not in dst_cmap]
    if dropped_unexpected:
        raise RuntimeError(
            f"Subsetting dropped {len(dropped_unexpected)} expected characters from {output_font.name}"
        )

    src_size = input_font.stat().st_size
    dst_size = output_font.stat().st_size
    reduction_pct = (1.0 - dst_size / src_size) * 100.0 if src_size else 0.0

    return {
        "source_file": input_font.name,
        "source_bytes": src_size,
        "source_sha256": sha256_file(input_font),
        "source_glyph_count": src_glyph_count,
        "output_file": output_font.name,
        "output_bytes": dst_size,
        "output_sha256": sha256_file(output_font),
        "output_glyph_count": dst_glyph_count,
        "size_reduction_percent": round(reduction_pct, 2),
        "covered_charset_count": len(present_expected),
        "missing_from_source_font": [
            f"U+{ord(c):04X} ({c})" for c in missing_in_source
        ],
        "missing_project_chars_from_source_font": [
            f"U+{ord(c):04X} ({c})" for c in missing_project_chars
        ],
    }


def parse_args(argv: Sequence[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Scan project glyphs and subset Source Han Serif CN fonts."
    )
    parser.add_argument(
        "--project-root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="Unity project root directory.",
    )
    parser.add_argument(
        "--source-dir",
        type=Path,
        default=None,
        help="Directory containing extracted official Source Han Serif CN OTF files.",
    )
    parser.add_argument(
        "--zip-path",
        type=Path,
        default=None,
        help="Path to official 14_SourceHanSerifCN.zip.",
    )
    parser.add_argument(
        "--download",
        action="store_true",
        help="Download official 14_SourceHanSerifCN.zip into a temporary directory if not provided.",
    )
    parser.add_argument(
        "--weights",
        nargs="+",
        default=list(DEFAULT_WEIGHTS),
        help="Weights to subset (default: Regular Bold).",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=None,
        help="Output directory for subsetted OTF files (default: <project-root>/Assets/Resources/Fonts/SourceHanSerif).",
    )
    parser.add_argument(
        "--license-dir",
        type=Path,
        default=None,
        help="Directory to copy official LICENSE.txt (default: <project-root>/Assets/Fonts/SourceHanSerif).",
    )
    parser.add_argument(
        "--charset-out",
        type=Path,
        default=None,
        help="Optional path to write the merged character list text file.",
    )
    parser.add_argument(
        "--report-out",
        type=Path,
        default=None,
        help="Optional path to write JSON subsetting report.",
    )
    return parser.parse_args(argv)


def main(argv: Sequence[str] | None = None) -> int:
    args = parse_args(argv)
    project_root = args.project_root.resolve()
    output_dir = (
        args.output_dir.resolve()
        if args.output_dir is not None
        else project_root / "Assets" / "Resources" / "Fonts" / "SourceHanSerif"
    )
    license_dir = (
        args.license_dir.resolve()
        if args.license_dir is not None
        else project_root / "Assets" / "Fonts" / "SourceHanSerif"
    )

    charset, charset_stats, project_chars = build_merged_charset(project_root)

    if args.charset_out is not None:
        args.charset_out.parent.mkdir(parents=True, exist_ok=True)
        args.charset_out.write_text("".join(charset), encoding="utf-8")

    with tempfile.TemporaryDirectory(prefix="source-han-serif-") as tmp_str:
        work_dir = Path(tmp_str)
        zip_path = args.zip_path
        if args.source_dir is None and zip_path is None:
            if not args.download:
                raise SystemExit(
                    "Provide --source-dir, --zip-path, or --download to locate official fonts."
                )
            zip_path = download_official_zip(work_dir / OFFICIAL_ZIP_NAME)

        font_paths, license_src = resolve_source_fonts(
            args.source_dir, zip_path, args.weights, work_dir
        )

        if license_src is not None:
            license_dir.mkdir(parents=True, exist_ok=True)
            license_dst = license_dir / "LICENSE.txt"
            license_dst.write_bytes(license_src.read_bytes())

        results = []
        for weight in args.weights:
            src_font = font_paths[weight]
            dst_font = output_dir / f"SourceHanSerifCN-{weight}.otf"
            info = subset_single_font(src_font, dst_font, charset, project_chars)
            info["weight"] = weight
            results.append(info)

    report = {
        "upstream": {
            "repository": "https://github.com/adobe-fonts/source-han-serif",
            "version": OFFICIAL_VERSION,
            "release_url": OFFICIAL_RELEASE_URL,
            "download_url": OFFICIAL_ZIP_URL,
            "zip_name": OFFICIAL_ZIP_NAME,
            "zip_sha256": OFFICIAL_ZIP_SHA256,
            "license": "SIL Open Font License 1.1",
            "license_sha256": OFFICIAL_LICENSE_SHA256,
        },
        "charset_stats": charset_stats,
        "fonts": results,
    }

    report_json = json.dumps(report, ensure_ascii=False, indent=2)
    if args.report_out is not None:
        args.report_out.parent.mkdir(parents=True, exist_ok=True)
        args.report_out.write_text(report_json + "\n", encoding="utf-8")

    print(report_json)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
