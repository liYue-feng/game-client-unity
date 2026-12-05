import tempfile
import unittest
from pathlib import Path

from PIL import Image

from tools.art.redraw_sheet import finish_sheet, pack_strip
from tools.art.validate_combat_art import validate_asset


class RedrawSheetTests(unittest.TestCase):
    def test_pack_keeps_a_clear_border_and_puts_feet_low(self):
        source = Image.new("RGBA", (40, 20), (0, 0, 0, 0))
        for x in range(4, 10):
            for y in range(12, 18):
                source.putpixel((x, y), (26, 25, 23, 255))
        packed = pack_strip(source, rows=1, columns=2, frame_count=1, cell_size=16, margin=2)
        self.assertEqual(packed.size, (16, 16))
        alpha = packed.getchannel("A")
        for x in range(16):
            self.assertEqual(alpha.getpixel((x, 0)), 0)
            self.assertEqual(alpha.getpixel((x, 15)), 0)
        for y in range(16):
            self.assertEqual(alpha.getpixel((0, y)), 0)
            self.assertEqual(alpha.getpixel((15, y)), 0)
        self.assertGreater(alpha.getpixel((8, 12)), 0)

    def test_finish_sheet_passes_the_frame_contract(self):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "white.png"
            output = Path(directory) / "Idle.png"
            image = Image.new("RGB", (32, 32), (255, 255, 255))
            for x in range(10, 22):
                for y in range(8, 26):
                    image.putpixel((x, y), (20, 18, 16))
            image.save(source)
            finish_sheet(
                source,
                output,
                rows=1,
                columns=1,
                frame_count=1,
                cell_size=32,
                margin=2,
                preset="character",
            )
            validate_asset({"path": str(output), "frame_count": 1, "cell_size": 32})


if __name__ == "__main__":
    unittest.main()
