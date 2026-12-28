"""Unit tests for Batch D11 (45 Celestial Lunar Pillar & Cultist/Moon Lord Helpers)."""

import unittest

from enemies_batch11 import ENEMIES_D11, HUMANOID_D11, WINGED_D11, build_enemy_d11


class EnemiesBatch11Tests(unittest.TestCase):
    def test_all_45_enemies_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D11), 45)
        for name, _, _, _ in ENEMIES_D11:
            with self.subTest(name=name):
                rig, vox = build_enemy_d11(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = (
                    550 if name in ("StardustCellSmall", "MoonLordLeechBlob") else 700
                )
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )
                part_names = {p.name for p in rig.parts}
                if name in HUMANOID_D11:
                    for joint in ("ArmL", "ArmR", "LegL", "LegR"):
                        self.assertIn(joint, part_names, f"{name} missing {joint}")
                if name in WINGED_D11:
                    for wing in ("WingL", "WingR"):
                        self.assertIn(wing, part_names, f"{name} missing {wing}")


if __name__ == "__main__":
    unittest.main()
