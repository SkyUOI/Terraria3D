"""Unit tests for Batch D9 (46 Invasion & Moon Event Enemies)."""

import unittest

from enemies_batch9 import ENEMIES_D9, HUMANOID_D9, WINGED_D9, build_enemy_d9


class EnemiesBatch9Tests(unittest.TestCase):
    def test_all_46_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D9), 46)
        for name, _, _, _ in ENEMIES_D9:
            with self.subTest(name=name):
                rig, vox = build_enemy_d9(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 650, f"{name} too sparse ({total} voxels)")
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D9:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D9:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
