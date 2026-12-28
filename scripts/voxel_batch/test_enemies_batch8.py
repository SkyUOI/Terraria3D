"""Unit tests for Batch D8 (35 Desert, Blood Moon Fishing & Misc Overworld Enemies)."""

import unittest

from enemies_batch8 import ENEMIES_D8, HUMANOID_D8, WINGED_D8, build_enemy_d8


class EnemiesBatch8Tests(unittest.TestCase):
    def test_all_35_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D8), 35)
        for name, _, _, _ in ENEMIES_D8:
            with self.subTest(name=name):
                rig, vox = build_enemy_d8(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = (
                    500 if name in ("TruffleWormDigger", "CrimsonGoldfish") else 800
                )
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D8:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D8:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
