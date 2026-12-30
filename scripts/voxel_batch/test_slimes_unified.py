"""Unit tests for the Unified 3D Voxel Slime Pipeline (`slimes_unified.py`)."""

import unittest

from slimes_unified import (
    ALL_UNIFIED_SLIMES,
    UNIFIED_ENEMY_SLIMES,
    UNIFIED_TOWN_SLIMES,
    build_unified_slime,
)


class UnifiedSlimesTests(unittest.TestCase):
    def test_all_40_unified_slimes_build_cleanly(self):
        self.assertGreaterEqual(len(ALL_UNIFIED_SLIMES), 39)
        for name in ALL_UNIFIED_SLIMES:
            with self.subTest(name=name):
                rig, vox, y_off = build_unified_slime(name)
                self.assertGreater(vox, 0.03)
                self.assertLess(vox, 0.12)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 500, f"{name} unexpectedly sparse ({total})")
                part_names = {p.name for p in rig.parts}

                # Check translucent gel part present on all true slimes (HoppinJack is an opaque pumpkin)
                if name != "HoppinJack":
                    gel_parts = [
                        p for p in rig.parts if getattr(p, "alpha", 1.0) < 0.99
                    ]
                    self.assertTrue(gel_parts, f"{name} missing translucent gel part")

                if name == "KingSlime":
                    self.assertIn("InnerNinja", part_names)
                    self.assertIn("KingCrown", part_names)
                    self.assertAlmostEqual(y_off, -1.3, places=3)
                elif name == "QueenSlime":
                    self.assertIn("CrystalCore", part_names)
                    self.assertIn("QueenCrown", part_names)
                    self.assertAlmostEqual(y_off, -1.3, places=3)
                elif name == "DungeonSlime":
                    self.assertIn("GoldenKey", part_names)
                elif name == "UmbrellaSlime":
                    self.assertIn("UmbrellaShaft", part_names)
                    self.assertIn("UmbrellaCanopy", part_names)
                elif name in ("Slimer", "QueenSlimeMinionPurple"):
                    self.assertIn("WingL", part_names)
                    self.assertIn("WingR", part_names)
                elif name.startswith("SlimeRibbon"):
                    self.assertIn("GelBody", part_names)
                    self.assertIn("Ribbon", part_names)
                    gel = next(p for p in rig.parts if p.name == "GelBody")
                    self.assertGreater(len(gel.cells), 800)
                elif name == "BunnySlimed":
                    xs = {x for p in rig.parts for (x, _, _) in p.cells}
                    self.assertEqual(min(xs), -max(xs))

    def test_town_slimes_match_wild_slime_scale(self):
        _, base_vox, _ = build_unified_slime("BaseSlime")
        for town_name in UNIFIED_TOWN_SLIMES:
            with self.subTest(name=town_name):
                _, vox, _ = build_unified_slime(town_name)
                self.assertAlmostEqual(vox, base_vox, places=4)

    def test_enemy_slime_count(self):
        self.assertEqual(len(UNIFIED_ENEMY_SLIMES), 27)


if __name__ == "__main__":
    unittest.main()
