"""Unit tests for Batch D1 (39 Slime-Family & Demon-Eye-Family Enemies)."""

import unittest

from enemies_batch1 import ENEMIES_D1, build_enemy_d1


class EnemiesBatch1Tests(unittest.TestCase):
    def test_all_39_enemies_build_cleanly(self):
        self.assertEqual(len(ENEMIES_D1), 39)
        for name, _, _, _ in ENEMIES_D1:
            with self.subTest(name=name):
                rig = build_enemy_d1(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 600, f"{name} too sparse ({total} voxels)")
                if name not in ("DungeonSlime",):
                    xs = {x for p in rig.parts for (x, _, _) in p.cells}
                    self.assertEqual(
                        min(xs),
                        -max(xs),
                        f"{name} asymmetric in X: [{min(xs)}, {max(xs)}]",
                    )


if __name__ == "__main__":
    unittest.main()
