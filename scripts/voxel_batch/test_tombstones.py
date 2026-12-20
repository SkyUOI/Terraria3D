import unittest

from tombstones import candidates, frame, sculpt


class TombstoneTests(unittest.TestCase):
    def test_coverage_and_projection(self):
        items = list(candidates())
        self.assertEqual(len(items), 11)
        self.assertEqual(len({r[0] for r in items}), 11)
        for k, name, t, s in items:
            with self.subTest(name=name):
                q = frame(s)
                cells = sculpt(q, s)
                expected = {
                    (x, q.height - 1 - y): bytes(p[:3]).hex()
                    for x in range(q.width)
                    for y in range(q.height)
                    if (p := q.getpixel((x, y)))[3]
                }
                front = {(x, z): c for x, y, z, c in sorted(cells, key=lambda a: -a[1])}
                self.assertEqual(front, expected)
                depths = {y for x, y, z, c in cells}
                self.assertGreaterEqual(len(depths), 4)
                if s == 5:
                    # Obelisk is a true 4-sided monument with deep pyramid & plinth.
                    self.assertGreaterEqual(len(depths), 10)
