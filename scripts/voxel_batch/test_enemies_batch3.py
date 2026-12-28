"""Unit tests for Batch D3 (36 Goblin Army & Classic/Dungeon Skeleton Enemies)."""

import unittest

from enemies_batch3 import ENEMIES_D3, build_enemy_d3


class EnemiesBatch3Tests(unittest.TestCase):
    def test_all_36_enemies_build_with_articulated_limbs(self):
        self.assertEqual(len(ENEMIES_D3), 36)
        floating = {"CursedSkull", "GiantCursedSkull", "DungeonSpirit"}
        for name, _, _ in ENEMIES_D3:
            with self.subTest(name=name):
                rig = build_enemy_d3(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 1400, f"{name} too sparse ({total} voxels)")
                part_names = {p.name for p in rig.parts}
                if name not in floating:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")


if __name__ == "__main__":
    unittest.main()
