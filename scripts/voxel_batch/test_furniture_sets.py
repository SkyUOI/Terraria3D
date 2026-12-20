import unittest

from furniture_sets import GROUPS, candidates, frame, mesh, sculpt


class FurnitureSetTests(unittest.TestCase):
    def test_coverage(self):
        all_styles = list(candidates())
        self.assertEqual(len({row[0] for row in all_styles}), 423)
        self.assertEqual(len({row[1] for row in all_styles}), 423)
        self.assertEqual(len(list(candidates(include_old=True))), 661)
        self.assertEqual(sum(len(list(candidates(v))) for v in GROUPS.values()), 423)

    def test_projection(self):
        for k, name, t, s in candidates():
            with self.subTest(name=name):
                q = frame(t, s)
                cells = sculpt(q, t)
                expected = {
                    (x, q.height - 1 - y): bytes(p if p[3] != 255 else p[:3]).hex()
                    for x in range(q.width)
                    for y in range(q.height)
                    if (p := q.getpixel((x, y)))[3]
                }
                front = {(x, z): c for x, y, z, c in sorted(cells, key=lambda a: -a[1])}
                self.assertEqual(front, expected)
                self.assertGreater(len({y for x, y, z, c in cells}), 2)
                if k in (1713, 1719, 2075, 6067, 6086, 2239):
                    parts, edges = mesh(k, cells, q.height)
                    self.assertEqual(
                        len(parts), len({(x, y, z) for x, y, z, c in parts})
                    )
                    self.assertEqual(edges[-1], q.height)
                    projection = {
                        (x, int(edges[z])): c
                        for x, y, z, c in sorted(parts, key=lambda a: -a[1])
                        if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]
                    }
                    self.assertEqual(projection, expected)
