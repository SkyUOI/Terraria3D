import unittest

from fountains import candidates, frames, sculpt


class FountainTests(unittest.TestCase):
    def test_coverage_and_projection(self):
        items = list(candidates())
        self.assertEqual(len(items), 10)
        self.assertEqual(len({r[0] for r in items}), 10)
        for k, name, t, s in items:
            with self.subTest(name=name):
                on, off = frames(s)
                self.assertEqual(on.size, (16, 32))
                self.assertEqual(off.size, (16, 32))
                for pose, q in (("on", on), ("off", off)):
                    cells = sculpt(q, off, pose)
                    expected = {
                        (x, q.height - 1 - y): bytes(p[:3]).hex()
                        for x in range(q.width)
                        for y in range(q.height)
                        if (p := q.getpixel((x, y)))[3]
                    }
                    front = {
                        (x, z): c for x, y, z, c in sorted(cells, key=lambda a: -a[1])
                    }
                    self.assertEqual(front, expected)
                    self.assertGreaterEqual(len({y for x, y, z, c in cells}), 8)
