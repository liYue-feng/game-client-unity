import tempfile
import unittest
from pathlib import Path
from PIL import Image, ImageDraw

from tools.art.process_combat_art import (
    check_magenta_residue,
    pack_contact_sheet_frames,
    remove_magenta_chroma,
)
from tools.art.validate_combat_art import validate_asset


class ProcessCombatArtTests(unittest.TestCase):
    def test_remove_magenta_chroma_clears_background_and_preserves_subject(self):
        img = Image.new("RGB", (64, 64), (255, 0, 255))
        draw = ImageDraw.Draw(img)
        draw.ellipse((16, 16, 48, 48), fill=(25, 25, 30))
        draw.rectangle((26, 26, 38, 38), fill=(190, 45, 40))  # cinnabar red

        result = remove_magenta_chroma(img)
        self.assertEqual(result.getpixel((0, 0))[3], 0)
        self.assertGreater(result.getpixel((32, 32))[3], 240)
        self.assertEqual(check_magenta_residue(result), 0)

    def test_pack_contact_sheet_passes_validate_combat_art(self):
        img = Image.new("RGB", (256, 256), (255, 0, 255))
        draw = ImageDraw.Draw(img)
        # 4 distinct shapes in 2x2 grid
        draw.ellipse((20, 20, 108, 108), fill=(20, 20, 20))
        draw.rectangle((148, 25, 236, 105), fill=(40, 40, 40))
        draw.polygon([(25, 235), (64, 145), (103, 235)], fill=(30, 30, 35))
        draw.ellipse((150, 150, 230, 235), fill=(180, 40, 35))

        sheet = pack_contact_sheet_frames(img, rows=2, columns=2, frame_count=4, cell_size=64)
        self.assertEqual(sheet.size, (256, 64))
        self.assertEqual(check_magenta_residue(sheet), 0)
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "Hero_Idle.png"
            sheet.save(out)
            validate_asset({"path": str(out), "frame_count": 4, "cell_size": 64})


if __name__ == "__main__":
    unittest.main()
