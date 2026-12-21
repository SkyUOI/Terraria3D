import unittest

from town_npcs import NPCS, load_frame_grid


class TownNpcsTests(unittest.TestCase):
    def test_batch1_sampling(self):
        self.assertEqual(len(NPCS), 6)
        for spec in NPCS:
            name, frames = spec[0], spec[1]
            with self.subTest(name=name):
                grid = load_frame_grid(name, frames)
                self.assertGreater(len(grid), 120)
                ys = {y for _, y in grid}
                self.assertIn(26, ys)
