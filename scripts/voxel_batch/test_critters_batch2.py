"""Unit tests for Batch C1 (34 Exotic/Aquatic/Dragonfly/Fairy/Special Critters)."""

import unittest

from critters_batch2 import CRITTERS_C1, build_critter_c1


class CrittersBatch2Tests(unittest.TestCase):
    def test_all_34_critters_build_cleanly(self):
        self.assertEqual(len(CRITTERS_C1), 34)
        for name, _, _ in CRITTERS_C1:
            with self.subTest(name=name):
                rig = build_critter_c1(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 120, f"{name} too sparse ({total} voxels)")
                if name not in ("Rat", "BoundTownSlimeYellow"):
                    xs = {x for p in rig.parts for (x, _, _) in p.cells}
                    self.assertEqual(
                        min(xs),
                        -max(xs),
                        f"{name} asymmetric in X: [{min(xs)}, {max(xs)}]",
                    )


if __name__ == "__main__":
    unittest.main()
