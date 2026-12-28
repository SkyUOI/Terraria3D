"""Unit tests for Batch D2 (All 36 Zombie-Family & Blood Moon Undead Enemies)."""

import unittest

from enemies_batch2 import ENEMIES_D2, build_enemy_d2


class EnemiesBatch2Tests(unittest.TestCase):
    def test_all_36_zombies_build_with_articulated_limbs(self):
        self.assertEqual(len(ENEMIES_D2), 36)
        for name, _, _ in ENEMIES_D2:
            with self.subTest(name=name):
                rig = build_enemy_d2(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 1500, f"{name} too sparse ({total} voxels)")
                part_names = {p.name for p in rig.parts}
                if name != "Drippler":
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")


if __name__ == "__main__":
    unittest.main()
