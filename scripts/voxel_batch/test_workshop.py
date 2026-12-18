import unittest

from workshop import candidates, frame, sculpt


class WorkshopTests(unittest.TestCase):
    def test_styles(self):
        ids = {k: (t, s) for k, _, t, s in candidates()}
        self.assertEqual(len(ids), 101)
        self.assertEqual(
            set(ids.values()),
            {(18, s) for s in range(1, 51)} | {(497, s) for s in range(51)},
        )
        self.assertEqual(ids[3158], (18, 29))
        self.assertEqual(ids[4096], (497, 0))

    def test_depth(self):
        for t, s in [(18, 1), (18, 3), (18, 15), (18, 28), (497, 0)]:
            q = frame(t, s)
            vox = sculpt(q, t)
            self.assertGreater(
                len(
                    {
                        max(y for x, y, z, c in vox if z == level)
                        for level in range(q.height)
                    }
                ),
                1,
            )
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
