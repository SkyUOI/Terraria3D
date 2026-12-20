import unittest

from tableware_planters import candidates, frame, sculpt


class TablewarePlanterTests(unittest.TestCase):
    def test_coverage_and_projection(self):
        items = list(candidates())
        self.assertEqual(len(items), 27)
        self.assertEqual(len({r[0] for r in items}), 27)
        for k, name, t, s in items:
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
                self.assertGreaterEqual(len({y for x, y, z, c in cells}), 4)
