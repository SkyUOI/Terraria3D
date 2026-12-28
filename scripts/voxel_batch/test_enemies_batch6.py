"""Unit tests for Batch D6 (43 Mimics, Mushroom, Spiders & Cavern Enemies)."""

import unittest

from enemies_batch6 import ENEMIES_D6, HUMANOID_D6, build_enemy_d6


class EnemiesBatch6Tests(unittest.TestCase):
    def test_all_43_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D6), 43)
        for name, _, _, _ in ENEMIES_D6:
            with self.subTest(name=name):
                rig, vox = build_enemy_d6(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = 300 if name == "FungiSpore" else 700
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D6:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")


if __name__ == "__main__":
    unittest.main()
