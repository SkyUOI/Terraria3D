import unittest

from paintings import candidates, family, sculpt
from trophies import candidates as trophy_candidates
from trophies import join_relief, pixels


class PaintingTests(unittest.TestCase):
    def test_wall_atlas_selection(self):
        styles = {s: k for k, _, s in candidates()}
        self.assertEqual(len(styles), 56)
        self.assertEqual(len(set(styles.values())), 56)
        self.assertEqual((styles[97], styles[98]), (5632, 5631))
        other = {16, 17, *range(41, 50), 92}
        trophies = {s for _, _, s in trophy_candidates()}
        self.assertEqual(set(styles), set(range(101)) - other - trophies)
        self.assertEqual(
            {family(s) for s in styles}, {"canvas", "classic", "decorated"}
        )

    def test_flush_back_and_canvas_colours(self):
        for k, _, style in candidates():
            with self.subTest(item=k):
                mesh, edges = join_relief(sculpt(style))
                edges = edges or range(25)
                columns = {}
                front = {}
                for x, y, z, c in sorted(mesh):
                    columns.setdefault((x, z), set()).add(y)
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        front.setdefault((x, 23 - int(edges[z])), c)
                self.assertEqual(front, pixels(style))
                self.assertTrue(
                    all(ys == set(range(min(ys), 0)) for ys in columns.values())
                )
                self.assertGreater(len({len(ys) for ys in columns.values()}), 1)
