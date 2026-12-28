"""Unit tests for Batch D7 (43 Jungle, Temple, Snow, Ocean & Surface Enemies)."""

import unittest

from enemies_batch7 import ENEMIES_D7, HUMANOID_D7, WINGED_D7, build_enemy_d7


class EnemiesBatch7Tests(unittest.TestCase):
    def test_all_43_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D7), 43)
        for name, _, _, _ in ENEMIES_D7:
            with self.subTest(name=name):
                rig, vox = build_enemy_d7(name)
                self.assertGreater(vox, 0.015)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = 350 if name in ("Bee", "BeeSmall") else 700
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D7:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D7:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
