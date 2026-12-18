import unittest

from monuments import candidates, model
from statues import join_diagonals

from furniture import frame


class MonumentTests(unittest.TestCase):
    def test_styles_and_wrap(self):
        rows = {i: (t, s) for i, n, t, s in candidates()}
        self.assertEqual(len(rows), 68)
        self.assertEqual(rows[2712], (337, 10))
        self.assertEqual(rows[3655], (105, 55))
        self.assertEqual(rows[5319], (105, 82))
        self.assertNotEqual(frame(105, 55).tobytes(), frame(105, 0).tobytes())

    def test_front_pixels_and_pivot(self):
        for i, n, t, s in candidates():
            q = frame(t, s)
            vox = model(q, t, s)
            cells, edges = join_diagonals(vox, q.height)
            front = {}
            for x, y, j, c in sorted(cells):
                if edges and edges[j + 1] % 1:
                    continue
                z = int(edges[j]) if edges else j
                front.setdefault((x, q.height - 1 - z), c)
            self.assertEqual(min(v[2] for v in cells), 0, n)
            self.assertEqual(
                front,
                {
                    (x, y): bytes(q.getpixel((x, y))[:3]).hex()
                    for y in range(q.height)
                    for x in range(q.width)
                    if q.getpixel((x, y))[3]
                },
                n,
            )
