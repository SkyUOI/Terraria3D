"""Unit tests for Batch B (32 Classic Critters) miniature voxel sculpting pipeline."""

import unittest

from critters_batch1 import CRITTERS_B, build_critter


class CrittersBatch1Tests(unittest.TestCase):
    def test_all_32_critters_build_cleanly(self):
        self.assertEqual(len(CRITTERS_B), 32)
        for name, _, _ in CRITTERS_B:
            with self.subTest(name=name):
                rig = build_critter(name)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 150, f"{name} too sparse ({total} voxels)")
                if name not in ("Mouse", "TruffleWorm"):
                    # Verify bilateral X symmetry on symmetrical critters
                    xs = {x for p in rig.parts for (x, _, _) in p.cells}
                    self.assertEqual(
                        min(xs),
                        -max(xs),
                        f"{name} asymmetric in X: [{min(xs)}, {max(xs)}]",
                    )


if __name__ == "__main__":
    unittest.main()
