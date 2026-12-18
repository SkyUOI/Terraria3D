import itertools
import unittest

from statues import candidates, frame, join_diagonals, sculpt


class StatueTests(unittest.TestCase):
    def test_first_atlas_row(self):
        ids = {k: s for k, _, _, s in candidates()}
        self.assertEqual(len(ids), 50)
        self.assertEqual(set(ids.values()), set(range(51)) - {34})
        self.assertNotIn(470, ids)  # animated MushroomStatue uses tile 349
        self.assertEqual(ids[360], 0)
        self.assertEqual(ids[2672], 50)

    def test_diagonal_joints(self):
        for style in (16, 17, 39, 49):
            q = frame(105, style)
            vox = sculpt(q, style)
            joined, edges = join_diagonals(vox, q.height)
            self.assertEqual((edges[0], edges[-1]), (0, q.height))
            self.assertEqual(sorted(set(edges)), edges)
            self.assertTrue(any(b - a == 0.25 for a, b in itertools.pairwise(edges)))
            centers = {
                (x, y, int(edges[j]), color)
                for x, y, j, color in joined
                if edges[j] < int(edges[j]) + 0.5 < edges[j + 1]
            }
            self.assertEqual(centers, set(map(tuple, vox)))

    def test_tracker_import(self):
        # The dashboard imports the package, while offline scripts run by path.
        import subprocess
        import sys

        from mechanical import ROOT

        subprocess.run(
            [
                sys.executable,
                "-c",
                "from scripts.voxel_batch.ledger import records; assert callable(records)",
            ],
            cwd=ROOT,
            check=True,
        )
