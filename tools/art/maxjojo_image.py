"""Call the Max JOJO image proxy. Never print the API key or response bodies."""

from __future__ import annotations

import argparse
import base64
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.parse
import uuid
from pathlib import Path

from tools.art.imagegen_budget import reserve_redraw

MODEL = "gpt-image-2"
DOWNLOAD_HOST = "download.xmimage2.cc.cd"
RETRY_EXIT_CODES = {7, 18, 28, 35, 52, 56}
RETRY_HTTP_CODES = {"502", "503", "504"}
MAX_ATTEMPTS = 6


def unique_operation_id(logical: str) -> str:
    """Append a timestamp so two calls of the same asset never share a ledger id."""
    if not logical or any(character.isspace() for character in logical):
        raise ValueError("operation_id is required")
    stamp = time.strftime("%Y%m%d%H%M%S")
    fraction = time.time_ns() % 1_000_000_000
    return f"{logical}-{stamp}-{fraction:09d}-{uuid.uuid4().hex}"


def load_credentials() -> tuple[str, str]:
    """Read the key and base URL from the process environment, then HKCU\\Environment."""
    key = os.environ.get("MAXJOJO_API_KEY") or ""
    base_url = os.environ.get("MAXJOJO_IMAGE_BASE_URL") or ""
    if not key or not base_url:
        import winreg

        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as env:
            if not key:
                key = str(winreg.QueryValueEx(env, "MAXJOJO_API_KEY")[0])
            if not base_url:
                base_url = str(winreg.QueryValueEx(env, "MAXJOJO_IMAGE_BASE_URL")[0])
    if not key or not base_url:
        raise RuntimeError("缺少 MAXJOJO_API_KEY 或 MAXJOJO_IMAGE_BASE_URL")
    return key, base_url.rstrip("/")


def generate_image(
    prompt: str,
    output: Path,
    *,
    quality: str,
    logical_id: str,
    size: str = "1024x1024",
    sleeper=time.sleep,
) -> str:
    """POST /v1/images/generations and save one PNG. Returns the ledger operation id."""
    return _request_image(
        prompt,
        output,
        quality=quality,
        logical_id=logical_id,
        size=size,
        endpoint_suffix="/v1/images/generations",
        image_path=None,
        sleeper=sleeper,
    )


def edit_image(
    prompt: str,
    image_path: Path,
    output: Path,
    *,
    quality: str,
    logical_id: str,
    size: str = "1024x1024",
    sleeper=time.sleep,
) -> str:
    """POST /v1/images/edits with one reference PNG. Returns the ledger operation id."""
    return _request_image(
        prompt,
        output,
        quality=quality,
        logical_id=logical_id,
        size=size,
        endpoint_suffix="/v1/images/edits",
        image_path=image_path,
        sleeper=sleeper,
    )


def _request_image(
    prompt: str,
    output: Path,
    *,
    quality: str,
    logical_id: str,
    size: str,
    endpoint_suffix: str,
    image_path: Path | None,
    sleeper,
) -> str:
    key, base_url = load_credentials()
    operation_id = unique_operation_id(logical_id)
    reserve_redraw(_default_ledger(), operation_id, quality)
    with tempfile.TemporaryDirectory() as temporary:
        root = Path(temporary)
        response_path = root / "response.json"
        endpoint = base_url + endpoint_suffix
        if image_path is None:
            payload_path = root / "request.json"
            payload_path.write_text(
                json.dumps(
                    {"model": MODEL, "prompt": prompt, "size": size, "quality": quality, "n": 1}
                ),
                encoding="utf-8",
            )
            command = [
                "curl.exe",
                "--silent",
                "--show-error",
                "--max-time",
                "300",
                "-H",
                "Content-Type: application/json",
                "-H",
                "Authorization: Bearer " + key,
                "--data-binary",
                "@" + str(payload_path),
                endpoint,
                "-o",
                str(response_path),
                "-w",
                "%{http_code}",
            ]
        else:
            prompt_path = root / "prompt.txt"
            prompt_path.write_text(prompt, encoding="utf-8")
            command = [
                "curl.exe",
                "--silent",
                "--show-error",
                "--max-time",
                "300",
                "-H",
                "Authorization: Bearer " + key,
                "-F",
                f"model={MODEL}",
                "-F",
                "prompt=<" + str(prompt_path),
                "-F",
                f"size={size}",
                "-F",
                f"quality={quality}",
                "-F",
                "n=1",
                "-F",
                "image=@" + str(image_path) + ";type=image/png",
                endpoint,
                "-o",
                str(response_path),
                "-w",
                "%{http_code}",
            ]
        payload = _curl_json(command, response_path, sleeper)
    _write_image(payload, output)
    usage = payload.get("usage", {}) if isinstance(payload, dict) else {}
    print(
        json.dumps(
            {
                "output": str(output),
                "quality": quality,
                "operation_id": operation_id,
                "endpoint": endpoint_suffix,
                "usage": usage if isinstance(usage, dict) else {},
            },
            ensure_ascii=False,
        )
    )
    return operation_id


def _curl_json(command: list[str], response_path: Path, sleeper) -> dict:
    last_error: Exception | None = None
    for attempt in range(MAX_ATTEMPTS):
        completed = subprocess.run(command, capture_output=True, text=True)
        if completed.returncode in RETRY_EXIT_CODES:
            last_error = RuntimeError(f"Max JOJO curl 退出码 {completed.returncode}")
        elif completed.returncode != 0:
            raise RuntimeError(f"Max JOJO curl 退出码 {completed.returncode}")
        else:
            http_code = (completed.stdout or "").strip().splitlines()[-1] if completed.stdout else ""
            if http_code in RETRY_HTTP_CODES:
                last_error = RuntimeError(f"Max JOJO HTTP {http_code}")
            elif not http_code.startswith("2"):
                raise RuntimeError(f"Max JOJO HTTP {http_code or 'unknown'}")
            else:
                try:
                    return json.loads(response_path.read_text(encoding="utf-8"))
                except (OSError, json.JSONDecodeError) as error:
                    raise RuntimeError("Max JOJO 响应不是 JSON") from error
        if attempt + 1 < MAX_ATTEMPTS:
            sleeper(2 ** attempt)
    if last_error is None:
        raise RuntimeError("Max JOJO curl 退出码 unknown")
    raise last_error


def _write_image(payload: dict, output: Path) -> None:
    try:
        image = payload["data"][0]
    except (KeyError, IndexError, TypeError) as error:
        raise RuntimeError("Max JOJO 响应没有图片") from error
    output.parent.mkdir(parents=True, exist_ok=True)
    url = image.get("url") if isinstance(image, dict) else None
    if url:
        _download(str(url), output)
        return
    encoded = image.get("b64_json") if isinstance(image, dict) else None
    if not encoded:
        raise RuntimeError("Max JOJO 响应没有图片")
    output.write_bytes(base64.b64decode(encoded))


def _download(url: str, output: Path) -> None:
    parsed = urllib.parse.urlparse(url)
    if parsed.scheme != "https" or parsed.hostname != DOWNLOAD_HOST or parsed.username or parsed.password:
        raise RuntimeError("图片下载域名与授权说明不符")
    temporary = output.with_name(output.name + ".part")
    command = [
        "curl.exe",
        "--silent",
        "--show-error",
        "--fail",
        "--max-time",
        "300",
        "--output",
        str(temporary),
        url,
    ]
    last_error: Exception | None = None
    for attempt in range(MAX_ATTEMPTS):
        completed = subprocess.run(command, capture_output=True, text=True)
        if completed.returncode == 0:
            os.replace(temporary, output)
            return
        if completed.returncode not in RETRY_EXIT_CODES:
            raise RuntimeError(f"Max JOJO curl 退出码 {completed.returncode}")
        last_error = RuntimeError(f"Max JOJO curl 退出码 {completed.returncode}")
        if attempt + 1 < MAX_ATTEMPTS:
            time.sleep(2 ** attempt)
    raise last_error if last_error is not None else RuntimeError("Max JOJO curl 退出码 unknown")


def _default_ledger() -> Path:
    return Path(__file__).resolve().parents[2] / "SourceArt" / "Generated" / "budget.json"


INK_PALETTE = ((26, 25, 23), (46, 43, 40), (74, 70, 66), (138, 133, 126), (201, 195, 184))
VERMILION = (184, 50, 42)
WHITE_BACKGROUND_THRESHOLD = 252
PAPER_TEXTURE = Path("SourceArt/Generated/VFX/paper-texture.png")


def _is_white_background(red: int, green: int, blue: int) -> bool:
    """识别接近白色的背景，同时保留清墨色板像素。"""
    return min(red, green, blue) >= WHITE_BACKGROUND_THRESHOLD and max(red, green, blue) - min(red, green, blue) <= 2


def _paper_texture(size: tuple[int, int]):
    """读取统一宣纸纹理并按固定尺寸平铺。"""
    from PIL import Image

    if PAPER_TEXTURE.exists():
        texture = Image.open(PAPER_TEXTURE).convert("RGB")
        return texture.resize(size, Image.Resampling.BILINEAR)
    return Image.new("RGB", size, (242, 236, 224))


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
            if _is_white_background(red, green, blue):
                result_pixels[x, y] = (0, 0, 0, 0)
                continue
            alpha = 255 - min(red, green, blue)
            if alpha == 0:
                result_pixels[x, y] = (0, 0, 0, 0)
                continue
            recovered = tuple(max(0, min(255, round(channel * 255 / alpha))) for channel in (red, green, blue))
            # 用原图的绝对色差判断朱砂：反推后的比例会把深墨里的轻微暖色噪声放大成"红色"，
            # 导致浓墨块里出现朱砂噪点。真正的朱砂在白底原图上红通道明显高于绿、蓝通道。
            if red - max(green, blue) > 50:
                ink = VERMILION
            else:
                luminance = round(0.299 * recovered[0] + 0.587 * recovered[1] + 0.114 * recovered[2])
                palette_luminance = (25, 43, 70, 134, 196)
                ink = INK_PALETTE[min(range(len(palette_luminance)), key=lambda index: abs(luminance - palette_luminance[index]))]
            result_pixels[x, y] = (*ink, alpha)
            composed = tuple((ink[index] * alpha + paper[index] * (255 - alpha) + 127) // 255 for index in range(3))
            if composed[0] > paper[0] and composed[2] > paper[2] and composed[1] < paper[1]:
                purple_pixels += 1
            if red > green * 1.2 and blue > green * 1.2:
                magenta_count += 1
    destination.parent.mkdir(parents=True, exist_ok=True)
    output.save(destination)
    composite = _paper_texture(image.size).convert("RGBA")
    composite.alpha_composite(output)
    composite_path = destination.with_name(destination.stem + "-paper-preview.png")
    composite.convert("RGB").save(composite_path)
    return {"size": list(image.size), "magenta_source_pixels": magenta_count, "paper_rgb": list(paper), "purple_cast_pixels": purple_pixels, "paper_preview": str(composite_path)}


def generate(prompt: str, output: Path, quality: str, operation_id: str) -> None:
    generate_image(prompt, output, quality=quality, logical_id=operation_id)


def legacy_main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prompt", required=False)
    parser.add_argument("--output", required=False, type=Path)
    parser.add_argument("--quality", choices=("low", "medium", "high"), default="low")
    parser.add_argument("--operation-id", required=False)
    parser.add_argument("--white-source", type=Path)
    parser.add_argument("--alpha-output", type=Path)
    parser.add_argument("--make-paper-texture", action="store_true")
    args = parser.parse_args()
    if args.make_paper_texture:
        from PIL import Image
        PAPER_TEXTURE.parent.mkdir(parents=True, exist_ok=True)
        Image.new("RGB", (256, 256), (242, 236, 224)).save(PAPER_TEXTURE)
        print(PAPER_TEXTURE)
    elif args.white_source and args.alpha_output:
        print(json.dumps(remove_white_background(args.white_source, args.alpha_output)))
    else:
        if not (args.prompt and args.output and args.operation_id):
            parser.error("--prompt、--output 和 --operation-id 缺一不可")
        generate(args.prompt, args.output, args.quality, args.operation_id)


def main() -> None:
    if len(sys.argv) > 1 and sys.argv[1].startswith("--") and sys.argv[1] != "--help":
        legacy_main()
        return
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("generate", "edit"))
    parser.add_argument("--prompt-file", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--quality", required=True, choices=("low", "medium", "high"))
    parser.add_argument("--operation-id", required=True)
    parser.add_argument("--size", default="1024x1024")
    parser.add_argument("--image", type=Path)
    arguments = parser.parse_args()
    prompt = arguments.prompt_file.read_text(encoding="utf-8")
    if arguments.mode == "edit":
        if arguments.image is None:
            raise SystemExit("edit 需要 --image")
        edit_image(
            prompt,
            arguments.image,
            arguments.output,
            quality=arguments.quality,
            logical_id=arguments.operation_id,
            size=arguments.size,
        )
    else:
        generate_image(
            prompt,
            arguments.output,
            quality=arguments.quality,
            logical_id=arguments.operation_id,
            size=arguments.size,
        )


if __name__ == "__main__":
    main()
