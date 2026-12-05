import re
import unittest
from pathlib import Path

from tools.art.combat_art_metrics import (
    CELL_LARGE,
    CELL_NORMAL,
    PIXELS_PER_UNIT,
    pixels_per_unit_for_cell,
)
from tools.art.validate_combat_art import ValidationError, validate_production_cell


ROOT = Path(__file__).resolve().parents[3]


class CombatArtMetricsTests(unittest.TestCase):
    def test_four_times_scale_keeps_world_size(self):
        self.assertEqual(CELL_NORMAL, 256)
        self.assertEqual(CELL_LARGE, 384)
        self.assertEqual(PIXELS_PER_UNIT, 256)
        self.assertEqual(pixels_per_unit_for_cell(64, False), 64)
        self.assertEqual(pixels_per_unit_for_cell(256, False), 256)
        self.assertEqual(pixels_per_unit_for_cell(96, True), 64)
        self.assertEqual(pixels_per_unit_for_cell(384, True), 256)
        self.assertEqual(CELL_NORMAL / PIXELS_PER_UNIT, 1)
        self.assertEqual(CELL_LARGE / PIXELS_PER_UNIT, 1.5)

    def test_csharp_constants_match_and_generators_use_bilinear(self):
        metrics = (ROOT / "Assets/Scripts/Game/Visual/CombatArtMetrics.cs").read_text(encoding="utf-8")
        self.assertIn("public const FilterMode SpriteFilter = FilterMode.Bilinear;", metrics)
        self.assertIn("public const int LegacyNormalCell = 64;", metrics)
        self.assertIn("public const int LegacyLargeCell = 96;", metrics)
        self.assertIn("public const int Scale = 4;", metrics)
        for name in ("CombatArtAndPrefabBuilder.cs", "CombatAssetGenerator.cs"):
            source = (ROOT / "Assets/Editor" / name).read_text(encoding="utf-8")
            self.assertNotIn("FilterMode.Point", source, name)
            self.assertIn("CombatArtMetrics.SpriteFilter", source, name)
            self.assertIsNone(re.search(r"spritePixelsPerUnit = 64f", source), name)

    def test_animator_exposes_the_same_cells(self):
        source = (ROOT / "Assets/Scripts/Game/Visual/CombatSpriteFrameAnimator.cs").read_text(encoding="utf-8")
        self.assertIn("CombatArtMetrics.NormalCell", source)
        self.assertIn("CombatArtMetrics.LargeCell", source)

    def test_production_cell_rejects_legacy_sizes(self):
        validate_production_cell({"cell_size": 256, "scale_class": "normal"})
        validate_production_cell({"cell_size": 384, "scale_class": "large"})
        with self.assertRaisesRegex(ValidationError, "production cell_size"):
            validate_production_cell({"cell_size": 64, "scale_class": "normal"})
        with self.assertRaisesRegex(ValidationError, "production cell_size"):
            validate_production_cell({"cell_size": 96, "scale_class": "large"})


if __name__ == "__main__":
    unittest.main()
