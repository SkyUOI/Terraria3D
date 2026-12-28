"""Unit tests for Batch D4 (36 Post-Plantera Hardmode Dungeon & Bat/Flyer Enemies)."""

import unittest

from enemies_batch4 import ENEMIES_D4, build_enemy_d4


class EnemiesBatch4Tests(unittest.TestCase):
    def test_all_36_enemies_build_with_articulated_parts(self):
        self.assertEqual(len(ENEMIES_D4), 36)
        winged = {
            "CaveBat",
            "JungleBat",
            "Hellbat",
            "GiantBat",
            "IlluminantBat",
            "IceBat",
            "Lavabat",
            "GiantFlyingFox",
            "VampireBat",
            "SporeBat",
            "Harpy",
            "Vulture",
            "Raven",
        }
        for name, _, _, _ in ENEMIES_D4:
            with self.subTest(name=name):
                rig, vox = build_enemy_d4(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = 500 if name in winged else 1800
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in winged:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")
                else:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")


if __name__ == "__main__":
    unittest.main()
