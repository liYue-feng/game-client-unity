"""Generate one redraw job through Max JOJO, then postprocess it."""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path

from PIL import Image

from tools.art.ink_lint import lint_paths
from tools.art.maxjojo_image import edit_image, generate_image
from tools.art.redraw_catalog import build_jobs
from tools.art.redraw_sheet import finish_plate, finish_sheet
from tools.art.scale_sprite_meta import scale_character_meta
from tools.art.validate_combat_art import ValidationError, validate_asset

ROOT = Path(__file__).resolve().parents[2]
RECORD_PATH = ROOT / "SourceArt" / "Generated" / "redraw-manifest.json"


def _sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _white_reference(path: Path) -> Path:
    destination = ROOT / "SourceArt" / "Review" / "references" / (path.stem + "-white.png")
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.exists():
        return destination
    with Image.open(path) as opened:
        image = opened.convert("RGBA")
    flat = Image.new("RGB", image.size, (255, 255, 255))
    flat.paste(image, mask=image.getchannel("A"))
    flat.save(destination)
    return destination


def _append_record(record: dict) -> None:
    if RECORD_PATH.exists():
        records = json.loads(RECORD_PATH.read_text(encoding="utf-8"))
    else:
        records = []
    records.append(record)
    RECORD_PATH.parent.mkdir(parents=True, exist_ok=True)
    RECORD_PATH.write_text(json.dumps(records, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def _promote(candidate: Path, job: dict) -> None:
    target = ROOT / job["target"]
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(candidate, target)
    if job.get("scale_meta"):
        meta_path = Path(str(target) + ".meta")
        if meta_path.exists():
            meta_path.write_text(
                scale_character_meta(meta_path.read_text(encoding="utf-8")),
                encoding="utf-8",
            )


def run_job(job: dict, *, endpoint: str, replace: bool) -> dict:
    raw = ROOT / "SourceArt" / "Generated" / "RedrawRaw" / f"{job['id']}.png"
    prompt = job["prompt"]
    reference = _white_reference(ROOT / job["reference"])
    if endpoint == "edit":
        operation_id = edit_image(
            prompt,
            reference,
            raw,
            quality=job["quality"],
            logical_id=job["id"],
            size=job["size"],
        )
    elif endpoint == "generate":
        operation_id = generate_image(
            prompt,
            raw,
            quality=job["quality"],
            logical_id=job["id"],
            size=job["size"],
        )
    else:
        raise ValueError("endpoint must be edit or generate")

    candidate = ROOT / "SourceArt" / "Review" / "candidates" / f"{job['id']}.png"
    if job["kind"] == "plate":
        finish_plate(
            raw,
            candidate,
            tuple(job["output_size"]),
            preset=job["preset"],
            matte=job["matte"],
        )
        contract = "plate"
    else:
        margin = max(2, job["cell"] // 32)
        finish_sheet(
            raw,
            candidate,
            rows=job["rows"],
            columns=job["columns"],
            frame_count=job["frames"],
            cell_size=job["cell"],
            margin=margin,
            preset=job["preset"],
            align=job["align"],
        )
        try:
            validate_asset({"path": str(candidate), "frame_count": job["frames"], "cell_size": job["cell"]})
            contract = "ok"
        except ValidationError as error:
            contract = str(error)

    report = lint_paths([candidate])
    verdict = report["files"][0]["verdict"]
    record = {
        "asset_id": job["id"],
        "path": job["target"],
        "model": "gpt-image-2",
        "endpoint": endpoint,
        "quality": job["quality"],
        "prompt": prompt,
        "operation_id": operation_id,
        "sha256": _sha256(candidate),
        "lint": verdict,
        "contract": contract,
        "replaced": False,
    }
    if replace and contract in {"ok", "plate"} and verdict != "不通过":
        _promote(candidate, job)
        record["replaced"] = True
        record["sha256"] = _sha256(ROOT / job["target"])
    _append_record(record)
    print(json.dumps({key: record[key] for key in ("asset_id", "lint", "contract", "replaced", "quality", "operation_id")}, ensure_ascii=False))
    return record


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--id", action="append", dest="ids")
    parser.add_argument("--group", action="append", dest="groups")
    parser.add_argument("--endpoint", choices=("edit", "generate"), required=True)
    parser.add_argument("--replace", action="store_true")
    arguments = parser.parse_args()
    selected = []
    for job in build_jobs():
        if arguments.ids and job["id"] not in arguments.ids:
            continue
        if arguments.groups and job["group"] not in arguments.groups:
            continue
        selected.append(job)
    if not selected:
        raise SystemExit("没有匹配的重画项")
    failures = 0
    for job in selected:
        try:
            record = run_job(job, endpoint=arguments.endpoint, replace=arguments.replace)
        except Exception as error:
            failures += 1
            print(json.dumps({"asset_id": job["id"], "error": f"{type(error).__name__}: {error}"}, ensure_ascii=False))
            continue
        if record["contract"] not in {"ok", "plate"} or record["lint"] == "不通过" or not record["replaced"]:
            failures += 1
    if failures:
        raise SystemExit(f"{failures} 项没有入库")


if __name__ == "__main__":
    main()
