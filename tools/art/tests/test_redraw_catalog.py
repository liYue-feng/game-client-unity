import unittest

from tools.art.redraw_catalog import build_jobs


class RedrawCatalogTests(unittest.TestCase):
    def test_scope_follows_the_audit_and_skips_ui(self):
        jobs = build_jobs()
        ids = [job["id"] for job in jobs]
        self.assertEqual(len(ids), len(set(ids)))
        self.assertEqual(sum(job["group"] == "player" for job in jobs), 10)
        self.assertEqual(sum(job["group"] == "grunt" for job in jobs), 6)
        self.assertEqual(sum(job["group"] == "archer" for job in jobs), 5)
        self.assertEqual(sum(job["group"] == "elite" for job in jobs), 5)
        self.assertEqual(sum(job["group"] == "boss" for job in jobs), 5)
        self.assertEqual(sum(job["group"] == "items" for job in jobs), 7)
        self.assertEqual(sum(job["group"] == "environment" for job in jobs), 6)
        self.assertTrue(any(job["id"] == "title" for job in jobs))
        for job in jobs:
            self.assertNotIn("/UI/", job["target"].replace("\\", "/"))
            self.assertNotIn("AiRes", job["target"])
        player_idle = next(job for job in jobs if job["id"] == "player-idle")
        self.assertEqual(player_idle["cell"], 256)
        self.assertEqual(player_idle["frames"], 4)
        self.assertEqual(player_idle["quality"], "medium")
        boss_attack = next(job for job in jobs if job["id"] == "boss-attack")
        self.assertEqual((boss_attack["frames"], boss_attack["cell"]), (6, 384))
        self.assertIn("No sword", boss_attack["prompt"])
        self.assertNotIn("weapon stays straight", boss_attack["prompt"])
        self.assertEqual(boss_attack["reference"], "Assets/Resources/Sprites/Enemies/Boss.png")
        boss_static = next(job for job in jobs if job["id"] == "boss-static")
        self.assertEqual(boss_static["reference"], "SourceArt/Generated/Boss/anchor-high-alpha.png")
        grunt_hurt = next(job for job in jobs if job["id"] == "grunt-hurt")
        self.assertEqual(grunt_hurt["frames"], 2)


if __name__ == "__main__":
    unittest.main()
