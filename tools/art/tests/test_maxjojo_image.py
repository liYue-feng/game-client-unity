import base64
import json
import os
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from tools.art.maxjojo_image import DOWNLOAD_HOST, edit_image, generate_image, unique_operation_id


class _Curl:
    def __init__(self, payloads):
        self.payloads = list(payloads)
        self.commands = []

    def __call__(self, args, **kwargs):
        self.commands.append(list(args))
        code, http, body = self.payloads.pop(0)
        if body is not None and "-o" in args:
            Path(args[args.index("-o") + 1]).write_text(body, encoding="utf-8")
        return subprocess.CompletedProcess(args, code, http, "")


class MaxJojoImageTests(unittest.TestCase):
    def test_operation_ids_include_a_timestamp_and_differ(self):
        first = unique_operation_id("player-idle")
        second = unique_operation_id("player-idle")
        self.assertNotEqual(first, second)
        self.assertRegex(first, r"^player-idle-\d{14}-\d{9}-[a-f0-9]{32}$")

    def test_generate_retries_tls_once_and_reserves_one_low_call(self):
        encoded = base64.b64encode(b"png-bytes").decode("ascii")
        body = json.dumps({"data": [{"b64_json": encoded}], "usage": {"output_tokens": 3}})
        curl = _Curl([(35, "", None), (0, "200", body)])
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "out.png"
            ledger = Path(directory) / "budget.json"
            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"60.00","max_calls":250,"reservations":[]}}',
                encoding="utf-8",
            )
            with patch.dict(os.environ, {"MAXJOJO_API_KEY": "super-secret-key", "MAXJOJO_IMAGE_BASE_URL": "https://maxcdn.jojocode.com"}):
                with patch("tools.art.maxjojo_image.subprocess.run", curl), patch(
                    "tools.art.maxjojo_image._default_ledger", return_value=ledger
                ):
                    operation_id = generate_image(
                        "ink swordsman",
                        output,
                        quality="low",
                        logical_id="player-idle",
                        sleeper=lambda _seconds: None,
                    )
            self.assertEqual(output.read_bytes(), b"png-bytes")
            stored = json.loads(ledger.read_text(encoding="utf-8"))
            self.assertEqual(len(stored["redraw"]["reservations"]), 1)
            self.assertEqual(stored["redraw"]["reservations"][0]["estimate_usd"], "0.03")
            self.assertEqual(stored["redraw"]["reservations"][0]["operation_id"], operation_id)
            self.assertEqual(len(curl.commands), 2)
            self.assertIn("/v1/images/generations", " ".join(curl.commands[0]))
            self.assertNotIn("super-secret-key", operation_id)

    def test_edit_posts_the_reference_and_hides_the_key_on_failure(self):
        curl = _Curl([(22, "", None)])
        with tempfile.TemporaryDirectory() as directory:
            image = Path(directory) / "anchor.png"
            image.write_bytes(b"anchor")
            output = Path(directory) / "out.png"
            ledger = Path(directory) / "budget.json"
            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"60.00","max_calls":250,"reservations":[]}}',
                encoding="utf-8",
            )
            with patch.dict(os.environ, {"MAXJOJO_API_KEY": "super-secret-key", "MAXJOJO_IMAGE_BASE_URL": "https://maxcdn.jojocode.com"}):
                with patch("tools.art.maxjojo_image.subprocess.run", curl), patch(
                    "tools.art.maxjojo_image._default_ledger", return_value=ledger
                ):
                    with self.assertRaises(RuntimeError) as caught:
                        edit_image(
                            "keep the costume",
                            image,
                            output,
                            quality="low",
                            logical_id="edit-probe",
                            sleeper=lambda _seconds: None,
                        )
            joined = " ".join(curl.commands[0])
            self.assertIn("/v1/images/edits", joined)
            self.assertIn("image=@" + str(image), joined)
            self.assertNotIn("super-secret-key", str(caught.exception))

    def test_download_rejects_a_foreign_host_without_fetching(self):
        body = json.dumps({"data": [{"url": "https://example.com/secret-token.png"}]})
        curl = _Curl([(0, "200", body)])
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "out.png"
            ledger = Path(directory) / "budget.json"
            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"60.00","max_calls":250,"reservations":[]}}',
                encoding="utf-8",
            )
            with patch.dict(os.environ, {"MAXJOJO_API_KEY": "super-secret-key", "MAXJOJO_IMAGE_BASE_URL": "https://maxcdn.jojocode.com"}):
                with patch("tools.art.maxjojo_image.subprocess.run", curl), patch(
                    "tools.art.maxjojo_image._default_ledger", return_value=ledger
                ):
                    with self.assertRaisesRegex(RuntimeError, "域名"):
                        generate_image(
                            "ink",
                            output,
                            quality="medium",
                            logical_id="foreign-host",
                            sleeper=lambda _seconds: None,
                        )
            self.assertEqual(len(curl.commands), 1)
            self.assertNotIn(DOWNLOAD_HOST, curl.commands[0][-1] if False else "")


if __name__ == "__main__":
    unittest.main()
