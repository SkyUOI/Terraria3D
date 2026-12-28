"""Unit tests for Batch D10 (37 Martian Madness & Old One's Army Enemies)."""

import unittest

from enemies_batch10 import ENEMIES_D10, HUMANOID_D10, WINGED_D10, build_enemy_d10


class EnemiesBatch10Tests(unittest.TestCase):
    def test_all_37_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D10), 37)
        for name, _, _, _ in ENEMIES_D10:
            with self.subTest(name=name):
                rig, vox = build_enemy_d10(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = 500 if name == "ForceBubble" else 700
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D10:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D10:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
