import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

from PIL import Image

from tools.art.maxjojo_image import _is_white_background
from tools.art.validate_vfx_art import inspect


class VfxArtValidationTests(unittest.TestCase):
    def test_white_background_detection_preserves_clear_ink(self):
        self.assertTrue(_is_white_background(255, 255, 255))
        self.assertFalse(_is_white_background(201, 195, 184))

    def test_inspect_reports_dimensions_transparency_and_palette_distance(self):
        with TemporaryDirectory() as directory:
            path = Path(directory) / "fixture.png"
            image = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
            image.putpixel((10, 10), (26, 25, 23, 255))
            image.save(path)
            report = inspect(path)
        self.assertEqual(report["size"], [1024, 1024])
        self.assertGreater(report["transparent_fraction"], 0.99)
        self.assertEqual(report["mean_palette_distance"], 0)


if __name__ == "__main__":
    unittest.main()
