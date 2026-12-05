import tempfile
import unittest
from pathlib import Path

from PIL import Image, ImageDraw

from tools.art.ink_lint import format_report, lint_directory, lint_paths
from tools.art.ink_postprocess import JIAO, generate_paper, process_image


def _blob(color, size=32, radius=10):
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.ellipse((6, 6, 6 + radius * 2, 6 + radius * 2), fill=color)
    return image


class InkLintTests(unittest.TestCase):
    def test_ink_passes_and_neon_fails_palette(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            _blob((*JIAO, 255)).save(root / "ink.png")
            _blob((0, 255, 40, 255)).save(root / "neon.png")
            report = lint_directory(root)
            by_name = {Path(item["path"]).name: item for item in report["files"]}
            self.assertEqual(by_name["ink.png"]["verdict"], "通过")
            self.assertEqual(by_name["neon.png"]["levels"]["out_of_palette"], "fail")
            self.assertEqual(by_name["neon.png"]["verdict"], "不通过")
            text = format_report(report)
            self.assertIn("不通过", text)
            self.assertIn("neon.png", text)

    def test_cinnabar_over_five_percent_fails_and_fringe_is_flagged(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            _blob((184, 50, 42, 255), radius=12).save(root / "seal.png")
            fringe = Image.new("RGBA", (24, 24), (0, 0, 0, 0))
            draw = ImageDraw.Draw(fringe)
            draw.rectangle((4, 4, 18, 18), fill=(20, 18, 16, 255))
            fringe.putpixel((4, 8), (255, 0, 255, 255))
            fringe.putpixel((18, 8), (250, 250, 250, 255))
            fringe.save(root / "fringe.png")
            report = lint_directory(root)
            by_name = {Path(item["path"]).name: item for item in report["files"]}
            self.assertEqual(by_name["seal.png"]["levels"]["cinnabar"], "fail")
            self.assertIn(by_name["fringe.png"]["levels"]["fringe"], ("warn", "fail"))
            self.assertNotEqual(by_name["fringe.png"]["verdict"], "通过")

    def test_same_character_frames_report_line_and_size(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "Player"
            folder.mkdir()
            _blob((*JIAO, 255)).save(folder / "Idle.png")
            tall = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
            ImageDraw.Draw(tall).rectangle((8, 2, 14, 28), fill=(*JIAO, 255))
            tall.save(folder / "Attack.png")
            report = lint_paths(sorted(folder.glob("*.png")), folder)
            groups = {item["name"]: item for item in report["groups"]}
            self.assertIn("Player", groups)
            self.assertGreaterEqual(groups["Player"]["frames"], 2)
            self.assertIn(groups["Player"]["verdict"], ("通过", "警告", "不通过"))
            self.assertIsNotNone(groups["Player"]["metrics"]["line_width_cv"])

    def test_full_frame_rgb_is_not_compared_as_a_sprite_frame(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "Player"
            folder.mkdir()
            _blob((*JIAO, 255)).save(folder / "Idle.png")
            _blob((*JIAO, 255), radius=8).save(folder / "Run.png")
            Image.new("RGB", (32, 32), (255, 0, 255)).save(folder / "Player.png")
            report = lint_paths(sorted(folder.glob("*.png")), folder)
            groups = {item["name"]: item for item in report["groups"]}
            self.assertEqual(groups["Player"]["frames"], 2)
            names = {Path(item["path"]).name: item["verdict"] for item in report["files"]}
            self.assertIn("Player.png", names)

    def test_postprocess_brings_neon_back_into_palette(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = _blob((255, 40, 200, 255))
            source.save(root / "before.png")
            paper = generate_paper(32, seed=1)
            process_image(source, preset="character", matte="none", paper=paper).save(root / "after.png")
            report = lint_directory(root)
            by_name = {Path(item["path"]).name: item for item in report["files"]}
            self.assertEqual(by_name["before.png"]["levels"]["out_of_palette"], "fail")
            self.assertEqual(by_name["after.png"]["levels"]["out_of_palette"], "pass")


if __name__ == "__main__":
    unittest.main()
