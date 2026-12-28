"""Unit tests for Batch D12 (Final 56 Worms, Wyvern, Minions, Crossovers & TorchGod)."""

import unittest

from enemies_batch12 import ENEMIES_D12, build_enemy_d12


class EnemiesBatch12Tests(unittest.TestCase):
    def test_all_56_npcs_build_with_valid_parts(self):
        self.assertEqual(len(ENEMIES_D12), 56)
        for name, _, _, _ in ENEMIES_D12:
            with self.subTest(name=name):
                rig, vox = build_enemy_d12(name)
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                min_vox = 450 if name == "DetonatingBubble" else 650
                self.assertGreater(
                    total, min_vox, f"{name} too sparse ({total} voxels)"
                )


if __name__ == "__main__":
    unittest.main()
