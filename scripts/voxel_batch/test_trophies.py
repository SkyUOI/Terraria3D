import unittest

from trophies import WOOD, candidates, join_relief, pixels, sculpt


class TrophyTests(unittest.TestCase):
    def test_distinct_placed_styles(self):
        items = {k: style for k, _, style in candidates()}
        self.assertEqual(len(items), 33)
        self.assertEqual(
            set(items.values()),
            {*range(12), *range(36, 41), *range(50, 63), 72, 73, 75},
        )
        self.assertEqual([items[k] for k in [3866, 3867, 3868]], [61, 60, 62])
        self.assertNotIn(4599, items)  # Freestanding golf trophy, tile 560.

    def test_projection_depth_and_flush_mount(self):
        for k, _, style in candidates():
            with self.subTest(item=k):
                mesh, edges = join_relief(sculpt(style))
                edges = edges or range(25)
                columns = {}
                projected = {}
                for x, y, z, c in sorted(mesh):
                    columns.setdefault((x, z), set()).add(y)
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        projected.setdefault((x, 23 - int(edges[z])), c)
                self.assertEqual(projected, pixels(style))
                self.assertTrue(
                    all(len(ys) == max(ys) - min(ys) + 1 for ys in columns.values())
                )
                self.assertEqual(max(y for _, y, _, _ in mesh), -1)
                self.assertTrue(all(c in WOOD for _, y, _, c in mesh if y == -1))
                self.assertTrue(any(y < -3 for _, y, _, _ in mesh))
