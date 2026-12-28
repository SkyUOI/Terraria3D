"""Unit tests for Batch C2 (Final 33 Gold, Gem & Alt-Pose Critters)."""

import unittest

from critters_batch3 import CRITTERS_C2, build_critter_c2


class CrittersBatch3Tests(unittest.TestCase):
    def test_all_33_critters_build_cleanly(self):
        self.assertEqual(len(CRITTERS_C2), 33)
        for name, _, _ in CRITTERS_C2:
            with self.subTest(name=name):
                rig = build_critter_c2(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 120, f"{name} too sparse ({total} voxels)")
                if name not in ("GoldMouse",):
                    xs = {x for p in rig.parts for (x, _, _) in p.cells}
                    self.assertEqual(
                        min(xs),
                        -max(xs),
                        f"{name} asymmetric in X: [{min(xs)}, {max(xs)}]",
                    )


if __name__ == "__main__":
    unittest.main()
