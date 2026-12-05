"""通过 Max JOJO 中转站生成并下载一张特效贴图。"""

import argparse
import json
import os
import subprocess
import urllib.parse
import time
from pathlib import Path

INK_PALETTE = ((26, 25, 23), (46, 43, 40), (74, 70, 66), (138, 133, 126), (201, 195, 184))
VERMILION = (184, 50, 42)


def generate(prompt: str, output: Path, quality: str, operation_id: str) -> None:
    """调用中转站生成图片并安全下载返回文件。"""
    import winreg

    key = os.environ.get("MAXJOJO_API_KEY")
    base_url = os.environ.get("MAXJOJO_IMAGE_BASE_URL")
    if not key or not base_url:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as env:
            key = key or winreg.QueryValueEx(env, "MAXJOJO_API_KEY")[0]
            base_url = base_url or winreg.QueryValueEx(env, "MAXJOJO_IMAGE_BASE_URL")[0]

    subprocess.run([
        "py", "-3", "tools/art/imagegen_budget.py", "reserve",
        "--operation-id", operation_id, "--estimate-usd", "1.00",
    ], check=True, capture_output=True, text=True)
    payload = {"model": "gpt-image-2", "prompt": prompt, "size": "1024x1024", "quality": quality, "n": 1}
    import tempfile
    started = time.time()
    with tempfile.TemporaryDirectory() as temporary_directory:
        payload_path = Path(temporary_directory) / "request.json"
        response_path = Path(temporary_directory) / "response.json"
        payload_path.write_text(json.dumps(payload), encoding="utf-8")
        endpoint = base_url.rstrip("/") + "/v1/images/generations"
        curl_result = subprocess.run([
            "curl.exe", "--fail", "--silent", "--show-error", "--max-time", "300",
            "-H", "Content-Type: application/json", "-H", "Authorization: Bearer " + key,
            "--data-binary", "@" + str(payload_path), endpoint, "-o", str(response_path),
        ], capture_output=True, text=True)
        if curl_result.returncode:
            raise RuntimeError(f"Max JOJO curl 请求失败（退出码 {curl_result.returncode}）")
        result = json.loads(response_path.read_text(encoding="utf-8"))
    elapsed = time.time() - started
    image = result["data"][0]
    output.parent.mkdir(parents=True, exist_ok=True)
    if image.get("url"):
        parsed = urllib.parse.urlparse(image["url"])
        if parsed.hostname != "download.xmimage2.cc.cd":
            raise RuntimeError("图片下载域名与授权说明不符")
        subprocess.run(["curl.exe", "--fail", "--silent", "--show-error", image["url"], "-o", str(output)], check=True)
    else:
        import base64
        output.write_bytes(base64.b64decode(image["b64_json"]))
    print(json.dumps({"output": str(output), "quality": quality, "elapsed_seconds": round(elapsed, 1), "usage": result.get("usage", {})}, ensure_ascii=False))


def remove_white_background(source: Path, destination: Path) -> dict:
    """按白底反乘恢复透明度，并返回宣纸底色合成检查指标。"""
    from PIL import Image

    image = Image.open(source).convert("RGB")
    pixels = image.load()
    output = Image.new("RGBA", image.size)
    result_pixels = output.load()
    paper = (245, 240, 228)
    magenta_count = 0
    purple_pixels = 0
    pixel_count = image.width * image.height
    for y in range(image.height):
        for x in range(image.width):
            red, green, blue = pixels[x, y]
            if min(red, green, blue) >= 248 and max(red, green, blue) - min(red, green, blue) <= 8:
                result_pixels[x, y] = (0, 0, 0, 0)
                continue
            alpha = 255 - min(red, green, blue)
            if alpha == 0:
                result_pixels[x, y] = (0, 0, 0, 0)
                continue
            recovered = tuple(max(0, min(255, round(channel * 255 / alpha))) for channel in (red, green, blue))
            palette = VERMILION if recovered[0] > recovered[1] * 1.35 and recovered[0] > recovered[2] * 1.35 else min(INK_PALETTE, key=lambda color: sum((recovered[i] - color[i]) ** 2 for i in range(3)))
            ink = tuple((recovered[i] + palette[i]) // 2 for i in range(3))
            result_pixels[x, y] = (*ink, alpha)
            composed = tuple((ink[index] * alpha + paper[index] * (255 - alpha) + 127) // 255 for index in range(3))
            if composed[0] > paper[0] and composed[2] > paper[2] and composed[1] < paper[1]:
                purple_pixels += 1
            if red > green * 1.2 and blue > green * 1.2:
                magenta_count += 1
    destination.parent.mkdir(parents=True, exist_ok=True)
    output.save(destination)
    composite = Image.new("RGBA", image.size, (*paper, 255))
    composite.alpha_composite(output)
    composite_path = destination.with_name(destination.stem + "-paper-preview.png")
    composite.convert("RGB").save(composite_path)
    return {"size": list(image.size), "magenta_source_pixels": magenta_count, "paper_rgb": list(paper), "purple_cast_pixels": purple_pixels, "paper_preview": str(composite_path)}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prompt", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--quality", choices=("low", "medium", "high"), default="low")
    parser.add_argument("--operation-id", required=True)
    parser.add_argument("--white-source", type=Path)
    parser.add_argument("--alpha-output", type=Path)
    args = parser.parse_args()
    if args.white_source and args.alpha_output:
        print(json.dumps(remove_white_background(args.white_source, args.alpha_output)))
    else:
        generate(args.prompt, args.output, args.quality, args.operation_id)


if __name__ == "__main__":
    main()
