import unittest

from monuments_pylons import candidates, frame, sculpt


class MonumentsPylonsTests(unittest.TestCase):
    def test_coverage_and_projection(self):
        items = candidates()
        self.assertEqual(len(items), 29)
        self.assertEqual(len({r[0] for r in items}), 29)
        for k, name, t, s, w, h, fam in items:
            with self.subTest(name=name):
                q = frame(t, s, w, h)
                cells = sculpt(q, fam, name)
                expected = {
                    (x, q.height - 1 - y): bytes(p if p[3] != 255 else p[:3]).hex()
                    for x in range(q.width)
                    for y in range(q.height)
                    if (p := q.getpixel((x, y)))[3]
                }
                front = {(x, z): c for x, y, z, c in sorted(cells, key=lambda a: -a[1])}
                self.assertEqual(front, expected)
                self.assertGreaterEqual(len({y for x, y, z, c in cells}), 6)
