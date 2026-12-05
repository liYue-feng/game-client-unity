import unittest

from tools.art.scale_sprite_meta import scale_character_meta


SHEET = """
  spritePixelsToUnits: 64
  maxTextureSize: 2048
    maxTextureSize: 2048
  spriteSheet:
    sprites:
    - name: Idle_00
      rect:
        serializedVersion: 2
        x: 0
        y: 0
        width: 64
        height: 64
      pivot: {x: 0.5, y: 0}
    - name: Idle_01
      rect:
        serializedVersion: 2
        x: 64
        y: 0
        width: 64
        height: 64
"""

BOSS = SHEET.replace("width: 64", "width: 96").replace("height: 64", "height: 96").replace("x: 64", "x: 96")
BOSS = BOSS + """
    - name: Attack_05
      rect:
        serializedVersion: 2
        x: 480
        y: 0
        width: 96
        height: 96
"""


class ScaleSpriteMetaTests(unittest.TestCase):
    def test_scales_rects_and_ppu_once(self):
        scaled = scale_character_meta(SHEET)
        self.assertIn("spritePixelsToUnits: 256", scaled)
        self.assertIn("x: 256", scaled)
        self.assertIn("width: 256", scaled)
        self.assertIn("height: 256", scaled)
        self.assertNotIn("height: 1024", scaled)
        self.assertIn("pivot: {x: 0.5, y: 0}", scaled)
        self.assertIn("maxTextureSize: 2048", scaled)
        self.assertEqual(scale_character_meta(scaled), scaled)

    def test_boss_sheet_wider_than_2048_raises_max_texture_size(self):
        scaled = scale_character_meta(BOSS)
        self.assertNotIn("maxTextureSize: 2048", scaled)
        self.assertIn("maxTextureSize: 4096", scaled)
        self.assertIn("x: 1920", scaled)
        self.assertIn("height: 384", scaled)
        self.assertNotIn("height: 1536", scaled)

    def test_single_sprite_only_changes_ppu(self):
        text = "  spritePixelsToUnits: 64\n  filterMode: 1\n"
        scaled = scale_character_meta(text)
        self.assertIn("spritePixelsToUnits: 256", scaled)
        self.assertIn("filterMode: 1", scaled)

    def test_ui_ppu_is_left_alone(self):
        text = "  spritePixelsToUnits: 100\n  filterMode: 1\n"
        self.assertEqual(scale_character_meta(text), text)


if __name__ == "__main__":
    unittest.main()
