import unittest

from fixtures import candidates, frame, sculpt
from pack_lights import color


class FixturesTests(unittest.TestCase):
    def test_light_colors(self):
        self.assertEqual(color(93, 1), [0.95, 0.95, 0.5])
        self.assertEqual(color(33, 16), [1, 0.95, 0.65])
        self.assertEqual(color(34, 32), [0.5, 0.3, 1])

    def test_profiles(self):
        ids = {k: (t, s) for k, n, t, s in candidates()}
        self.assertEqual(len(ids), 56)
        self.assertEqual(ids[2238], (104, 2))
        self.assertEqual(ids[2843], (172, 16))
        for k in (359, 2827):
            t, s = ids[k]
            q = frame(t, s)
            vox = sculpt(q, t)
            front = {}
            for x, y, z, c in sorted(vox):
                front.setdefault((x, q.height - 1 - z), c)
            self.assertEqual(
                front,
                {
                    (x, r): bytes(q.getpixel((x, r))[:3]).hex()
                    for x in range(q.width)
                    for r in range(q.height)
                    if q.getpixel((x, r))[3]
                },
            )
