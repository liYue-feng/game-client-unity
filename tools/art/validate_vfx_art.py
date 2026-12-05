"""在 Unity 外检查水墨特效贴图尺寸、透明度和色板一致性。"""

from pathlib import Path

from PIL import Image

PALETTE = ((26, 25, 23), (46, 43, 40), (74, 70, 66), (138, 133, 126), (201, 195, 184), (184, 50, 42))


def inspect(path: Path) -> dict:
    """统计单张 RGBA 特效图的透明度和最近色板偏差。"""
    image = Image.open(path).convert("RGBA")
    samples = [pixel[:3] for pixel in image.getdata() if pixel[3] > 0]
    distances = [min(sum((color[index] - palette[index]) ** 2 for index in range(3)) ** 0.5 for palette in PALETTE) for color in samples]
    return {
        "path": str(path),
        "size": list(image.size),
        "transparent_fraction": 1 - len(samples) / (image.width * image.height),
        "mean_palette_distance": sum(distances) / max(1, len(distances)),
        "max_palette_distance": max(distances, default=0),
    }


def main() -> None:
    paths = sorted(Path("SourceArt/Generated/VFX").glob("*-alpha.png"))
    failures = []
    for path in paths:
        result = inspect(path)
        print(result)
        if result["size"] != [1024, 1024] or result["transparent_fraction"] < 0.05 or result["mean_palette_distance"] > 28:
            failures.append(path)
    if failures:
        raise SystemExit(f"VFX art validation failed: {', '.join(str(path) for path in failures)}")
    print(f"PASS {len(paths)} VFX textures")


if __name__ == "__main__":
    main()
