import unittest

from paintings import candidates as paintings
from trophies import candidates as trophies
from trophies import join_relief, pixels
from wall_decor import candidates, sculpt


class WallDecorTests(unittest.TestCase):
    def test_tile_240_coverage(self):
        items = [*paintings(), *trophies(), *candidates()]
        self.assertEqual(len(items), 101)
        self.assertEqual(len({row[0] for row in items}), 101)
        self.assertEqual({row[2] for row in items}, set(range(101)))

    def test_open_silhouette_and_back_contact(self):
        for k, _, style, _ in candidates():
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
                self.assertEqual(max(max(ys) for ys in columns.values()), -1)
                self.assertGreaterEqual(len({min(ys) for ys in columns.values()}), 3)

    def test_float_and_wheel(self):
        ring = {(x, 23 - z) for x, _, z, _ in sculpt(46)}
        self.assertTrue(
            all((x, r) not in ring for x in range(8, 16) for r in range(11, 15))
        )
        wheel = sculpt(47)
        self.assertGreater(
            max(-y for x, y, z, _ in wheel if x == 11 and z == 11),
            max(-y for x, y, z, _ in wheel if x < 3),
        )
