"""Unit tests for Batch D5 (36 Underworld, Evil, Hallow & Spirit/Mummy Enemies)."""

import unittest

from enemies_batch5 import ENEMIES_D5, HUMANOID_D5, WINGED_D5, build_enemy_d5


class EnemiesBatch5Tests(unittest.TestCase):
    def test_all_36_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D5), 36)
        for name, _, _ in ENEMIES_D5:
            with self.subTest(name=name):
                rig, vox = build_enemy_d5(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = (
                    500 if name in ("CorruptGoldfish", "BloodFeeder", "Pixie") else 800
                )
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D5:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D5:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
