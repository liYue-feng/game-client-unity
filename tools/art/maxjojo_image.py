"""Call the Max JOJO image proxy. Never print the API key or response bodies."""

from __future__ import annotations

import argparse
import base64
import json
import os
import subprocess
import tempfile
import time
import urllib.parse
from pathlib import Path

from tools.art.imagegen_budget import reserve_redraw

MODEL = "gpt-image-2"
DOWNLOAD_HOST = "download.xmimage2.cc.cd"
RETRY_EXIT_CODES = {7, 18, 28, 35, 52, 56}
RETRY_HTTP_CODES = {"502", "503", "504"}
MAX_ATTEMPTS = 4


def unique_operation_id(logical: str) -> str:
    """Append a timestamp so two calls of the same asset never share a ledger id."""
    if not logical or any(character.isspace() for character in logical):
        raise ValueError("operation_id is required")
    stamp = time.strftime("%Y%m%d%H%M%S")
    fraction = time.time_ns() % 1_000_000_000
    return f"{logical}-{stamp}-{fraction:09d}"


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


def main() -> None:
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
