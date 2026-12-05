"""水墨资源的 AI 感检查。

对目录里的 PNG 统计色板外颜色、高饱和、朱砂面积、洋红或白边、半透明脏边、
疑似高光，以及同一角色多帧的线宽和尺寸偏差。判定为通过、警告或不通过。

阈值（小于等于 pass 为通过，小于等于 warn 为警告，其余不通过）：

| 指标 | 通过 | 警告 |
|---|---:|---:|
| 色板外颜色占比 | 0.08 | 0.20 |
| 高饱和且不在色板上的占比 | 0.02 | 0.08 |
| 朱砂占比 | 0.05 | 0.08 |
| 洋红或白边残留占比 | 0.00 | 0.005 |
| 半透明脏边占比 | 0.012 | 0.04 |
| 疑似高光占比 | 0.008 | 0.03 |
| 线宽偏差（变异系数） | 0.25 | 0.55 |
| 尺寸偏差（内容高度变异系数） | 0.15 | 0.30 |

占比相对不透明像素（alpha≥128），脏边相对所有 alpha>0 的像素。
朱砂 5% 是单张贴图指标；纯色血条这类「本身就是朱砂」的图会不通过，合成到画面里是否超 5% 由人工看对照板。
退出码：存在不通过为 1；--strict 时警告也为 1。
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

from PIL import Image

from tools.art.ink_postprocess import classify_pigment, luma, palette_distance


PASS_MAX = {
    "out_of_palette": 0.08,
    "high_saturation": 0.02,
    "cinnabar": 0.05,
    "fringe": 0.0,
    "dirty_edge": 0.012,
    "highlight": 0.008,
    "line_width_cv": 0.25,
    "size_cv": 0.15,
}
WARN_MAX = {
    "out_of_palette": 0.20,
    "high_saturation": 0.08,
    "cinnabar": 0.08,
    "fringe": 0.005,
    "dirty_edge": 0.04,
    "highlight": 0.03,
    "line_width_cv": 0.55,
    "size_cv": 0.30,
}
IN_PALETTE_DISTANCE = 32.0
CHARACTER_NAMES = {"Player", "Archer", "Boss", "Elite", "Grunt"}
VERDICT_LABEL = {"pass": "通过", "warn": "警告", "fail": "不通过", "na": "不适用"}
_RANK = {"na": -1, "pass": 0, "warn": 1, "fail": 2}


def judge(value: float | None, key: str) -> str:
    if value is None:
        return "na"
    if value <= PASS_MAX[key]:
        return "pass"
    if value <= WARN_MAX[key]:
        return "warn"
    return "fail"


def worst(levels: list[str]) -> str:
    rank = max((_RANK[level] for level in levels), default=0)
    for name, value in _RANK.items():
        if value == rank:
            return name
    return "pass"


def _hsv_sat(r: int, g: int, b: int) -> float:
    mx = max(r, g, b)
    if mx == 0:
        return 0.0
    return (mx - min(r, g, b)) / mx


def _is_sprite_strip(path: Path, image: Image.Image) -> bool:
    width, height = image.size
    if height < 32 or height > 128 or width <= height or width % height != 0:
        return False
    frames = width // height
    if not 2 <= frames <= 12:
        return False
    if "CombatArt" in path.parts:
        return True
    sample = image.convert("RGBA").getchannel("A").tobytes()
    clear = sum(1 for value in sample[::8] if value < 12)
    return clear / max(1, len(sample[::8])) > 0.4


def iter_frames(path: Path, image: Image.Image):
    rgba = image.convert("RGBA")
    if not _is_sprite_strip(path, rgba):
        yield 0, rgba
        return
    cell = rgba.size[1]
    count = rgba.size[0] // cell
    for index in range(count):
        yield index, rgba.crop((index * cell, 0, (index + 1) * cell, cell))


def frame_metrics(frame: Image.Image) -> dict | None:
    alpha = frame.getchannel("A").tobytes()
    width, height = frame.size
    area = 0
    min_x, min_y, max_x, max_y = width, height, -1, -1
    opaque = bytearray(width * height)
    for index, value in enumerate(alpha):
        if value < 32:
            continue
        opaque[index] = 1
        area += 1
        x = index % width
        y = index // width
        if x < min_x:
            min_x = x
        if y < min_y:
            min_y = y
        if x > max_x:
            max_x = x
        if y > max_y:
            max_y = y
    if area < 16:
        return None
    perimeter = 0
    for index, flag in enumerate(opaque):
        if not flag:
            continue
        x = index % width
        y = index // width
        if (
            x == 0
            or y == 0
            or x == width - 1
            or y == height - 1
            or not opaque[index - 1]
            or not opaque[index + 1]
            or not opaque[index - width]
            or not opaque[index + width]
        ):
            perimeter += 1
    return {
        "area": area,
        "line_width": (2.0 * area / perimeter) if perimeter else 0.0,
        "content_height": max_y - min_y + 1,
    }


def _cv(values: list[float]) -> float | None:
    if len(values) < 2:
        return None
    mean = sum(values) / len(values)
    if mean < 1e-6:
        return None
    variance = sum((value - mean) ** 2 for value in values) / len(values)
    return math.sqrt(variance) / mean


def analyze_image(path: Path, image: Image.Image) -> dict:
    rgba = image.convert("RGBA")
    data = rgba.tobytes()
    width = rgba.size[0]
    opaque = semi = 0
    out_of_palette = high_sat = cinnabar = 0
    magenta = white_fringe = dirty = highlight = 0
    for index in range(0, len(data), 4):
        r, g, b, a = data[index], data[index + 1], data[index + 2], data[index + 3]
        if a == 0:
            continue
        pixel = index // 4
        x = pixel % width
        y = pixel // width
        sat = _hsv_sat(r, g, b)
        if 8 <= a <= 180 and (min(r, b) - g > 40 or (r > 230 and g > 230 and b > 230) or (sat > 0.55 and classify_pigment(r, g, b) == "other")):
            dirty += 1
        if a < 128:
            semi += 1
            continue
        opaque += 1
        distance = palette_distance(r, g, b)
        if distance > IN_PALETTE_DISTANCE:
            out_of_palette += 1
        if sat > 0.62 and distance > IN_PALETTE_DISTANCE:
            high_sat += 1
        if classify_pigment(r, g, b) == "cinnabar":
            cinnabar += 1
        if min(r, b) - g > 60:
            magenta += 1
        if r > 235 and g > 235 and b > 235 and _has_clear_neighbor(data, width, rgba.size[1], x, y):
            white_fringe += 1
        if luma(r, g, b) > 0.90 and sat < 0.12 and _has_dark_neighbor(data, width, rgba.size[1], x, y):
            highlight += 1
    covered = opaque + semi
    def ratio(count: int, base: int) -> float:
        return count / base if base else 0.0

    metrics = {
        "out_of_palette": ratio(out_of_palette, opaque),
        "high_saturation": ratio(high_sat, opaque),
        "cinnabar": ratio(cinnabar, opaque),
        "fringe": ratio(magenta + white_fringe, opaque),
        "dirty_edge": ratio(dirty, covered),
        "highlight": ratio(highlight, opaque),
    }
    judged = {key: judge(value, key) for key, value in metrics.items()}
    return {
        "path": str(path).replace("\\", "/"),
        "size": [rgba.size[0], rgba.size[1]],
        "opaque_pixels": opaque,
        "metrics": {key: round(value, 5) for key, value in metrics.items()},
        "levels": judged,
        "verdict": VERDICT_LABEL[worst(list(judged.values()))],
        "frames": [],
    }


def _has_clear_neighbor(data: bytes, width: int, height: int, x: int, y: int) -> bool:
    for ny in range(max(0, y - 1), min(height, y + 2)):
        for nx in range(max(0, x - 1), min(width, x + 2)):
            if data[((ny * width + nx) * 4) + 3] < 16:
                return True
    return False


def _has_dark_neighbor(data: bytes, width: int, height: int, x: int, y: int) -> bool:
    for ny in range(max(0, y - 2), min(height, y + 3)):
        for nx in range(max(0, x - 2), min(width, x + 3)):
            i = (ny * width + nx) * 4
            if data[i + 3] < 128:
                continue
            if luma(data[i], data[i + 1], data[i + 2]) < 0.45:
                return True
    return False


def character_group(path: Path, root: Path) -> str | None:
    if path.parent.name in CHARACTER_NAMES:
        return path.parent.name
    if path.stem in CHARACTER_NAMES:
        return path.stem
    try:
        path.relative_to(root)
    except ValueError:
        return None
    return None


def _group_report(name: str, samples: list[dict]) -> dict:
    widths = [sample["line_width"] for sample in samples]
    heights = [sample["content_height"] for sample in samples if not sample["ignore_size"]]
    line_cv = _cv(widths)
    size_cv = _cv(heights)
    levels = {"line_width_cv": judge(line_cv, "line_width_cv"), "size_cv": judge(size_cv, "size_cv")}
    return {
        "name": name,
        "frames": len(samples),
        "metrics": {
            "line_width_cv": None if line_cv is None else round(line_cv, 5),
            "size_cv": None if size_cv is None else round(size_cv, 5),
        },
        "levels": levels,
        "verdict": VERDICT_LABEL[worst(list(levels.values()))],
    }


def lint_paths(paths: list[Path], root: Path | None = None) -> dict:
    files = []
    grouped: dict[str, list[dict]] = {}
    for path in paths:
        with Image.open(path) as image:
            report = analyze_image(path, image)
            samples = []
            for index, frame in iter_frames(path, image):
                metrics = frame_metrics(frame)
                if metrics is None:
                    continue
                metrics["index"] = index
                metrics["ignore_size"] = path.stem.lower() == "die"
                samples.append(metrics)
            if len(samples) >= 2:
                own = _group_report(path.name, samples)
                report["frames"] = own
                # 单张多帧的线宽/尺寸并进这张图的判定
                report["levels"]["line_width_cv"] = own["levels"]["line_width_cv"]
                report["levels"]["size_cv"] = own["levels"]["size_cv"]
                report["verdict"] = VERDICT_LABEL[worst(list(report["levels"].values()))]
            files.append(report)
            group = character_group(path, root or path.parent)
            # 满幅底图（洋红键原图、标题插画，含没有 alpha 的 RGB）不是动作帧。
            alpha = image.convert("RGBA").getchannel("A").tobytes()
            sampled = alpha[::16]
            clear = sum(1 for value in sampled if value < 12)
            if group is not None and sampled and clear / len(sampled) > 0.05:
                for sample in samples:
                    grouped.setdefault(group, []).append(sample)
    groups = [_group_report(name, samples) for name, samples in sorted(grouped.items()) if len(samples) >= 2]
    file_levels = [_label_to_level(item["verdict"]) for item in files]
    group_levels = [_label_to_level(item["verdict"]) for item in groups]
    overall = worst(file_levels + group_levels)
    summary = {
        "pass": sum(1 for level in file_levels if level == "pass"),
        "warn": sum(1 for level in file_levels if level == "warn"),
        "fail": sum(1 for level in file_levels if level == "fail"),
        "verdict": VERDICT_LABEL[overall],
    }
    return {"files": files, "groups": groups, "summary": summary}


def _label_to_level(label: str) -> str:
    for level, text in VERDICT_LABEL.items():
        if text == label:
            return level
    return "pass"


def format_report(report: dict) -> str:
    lines = [
        f"合计 {report['summary']['verdict']}  通过 {report['summary']['pass']}  警告 {report['summary']['warn']}  不通过 {report['summary']['fail']}",
    ]
    for item in report["files"]:
        metrics = " ".join(f"{key}={value:.3f}({VERDICT_LABEL[item['levels'][key]]})" for key, value in item["metrics"].items())
        lines.append(f"[{item['verdict']}] {item['path']}  {metrics}")
    for group in report["groups"]:
        metrics = group["metrics"]
        lines.append(
            f"[{group['verdict']}] 角色 {group['name']} 帧数={group['frames']} "
            f"线宽偏差={metrics['line_width_cv']} 尺寸偏差={metrics['size_cv']}"
        )
    return "\n".join(lines)


def lint_directory(directory: Path) -> dict:
    paths = sorted(path for path in directory.rglob("*.png") if path.is_file())
    return lint_paths(paths, directory)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--json", type=Path, help="写出 JSON 报告")
    parser.add_argument("--strict", action="store_true", help="警告也以退出码 1 结束")
    args = parser.parse_args()
    report = lint_directory(args.directory)
    print(format_report(report))
    if args.json is not None:
        args.json.parent.mkdir(parents=True, exist_ok=True)
        args.json.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"json={args.json}")
    failed = report["summary"]["fail"] > 0 or report["summary"]["verdict"] == "不通过"
    warned = report["summary"]["warn"] > 0 or report["summary"]["verdict"] == "警告"
    if failed or (args.strict and warned):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
