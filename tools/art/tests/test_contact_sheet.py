import tempfile
import unittest
from pathlib import Path

from PIL import Image

from tools.art.contact_sheet import build_contact_sheet, write_contact_sheet
from tools.art.ink_postprocess import PAPER


class ContactSheetTests(unittest.TestCase):
    def test_sheet_uses_paper_background_and_labels_files(self):
        red = Image.new("RGBA", (20, 10), (180, 40, 30, 255))
        clear = Image.new("RGBA", (10, 20), (0, 0, 0, 0))
        clear.putpixel((5, 5), (20, 18, 16, 255))
        sheet = build_contact_sheet([("one.png", red), ("two.png", clear)], columns=2, thumb=40, pad=4, label_height=16)
        self.assertEqual(sheet.getpixel((0, 0)), PAPER)
        self.assertGreater(sheet.size[0], 80)
        self.assertEqual(sheet.mode, "RGB")

    def test_write_pages_and_relative_labels(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            src = root / "Sprites"
            src.mkdir()
            Image.new("RGB", (8, 8), (240, 236, 224)).save(src / "a.png")
            Image.new("RGB", (8, 8), (30, 28, 26)).save(src / "b.png")
            written = write_contact_sheet([src / "a.png", src / "b.png"], root / "Review" / "sheet.png", root=root, columns=2, thumb=32, per_page=1)
            self.assertEqual(len(written), 2)
            self.assertTrue(all(path.is_file() for path in written))
            with Image.open(written[0]) as image:
                self.assertEqual(image.getpixel((0, 0)), PAPER)


if __name__ == "__main__":
    unittest.main()
