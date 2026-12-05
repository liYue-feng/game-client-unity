"""通过 Max JOJO 中转站生成并下载一张特效贴图。"""

import argparse
import json
import os
import subprocess
import time
import urllib.parse
import urllib.request
from pathlib import Path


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
    started = time.time()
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


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prompt", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--quality", choices=("low", "medium", "high"), default="low")
    parser.add_argument("--operation-id", required=True)
    args = parser.parse_args()
    generate(args.prompt, args.output, args.quality, args.operation_id)


if __name__ == "__main__":
    main()
