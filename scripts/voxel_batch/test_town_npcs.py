import unittest

from town_npcs import BATCHES, load_frame_grid


class TownNpcsTests(unittest.TestCase):
    def test_batches_sampling(self):
        self.assertEqual(len(BATCHES[1]), 6)
        self.assertEqual(len(BATCHES[2]), 8)
        self.assertEqual(len(BATCHES[3]), 12)
        for batch_id, specs in BATCHES.items():
            for spec in specs:
                name, frames = spec[0], spec[1]
                with self.subTest(batch=batch_id, name=name):
                    grid = load_frame_grid(name, frames)
                    self.assertGreater(len(grid), 120)
                    ys = {y for _, y in grid}
                    self.assertIn(26, ys)
