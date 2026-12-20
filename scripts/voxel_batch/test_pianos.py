import unittest

from interiors import candidates as previous
from pianos import LABELS, candidates, family, frame, sculpt


class PianoTests(unittest.TestCase):
    def test_tile_87_coverage(self):
        old = {k for k, n, t, s in previous() if t == 87 and k != 2254}
        new = list(candidates())
        ids = {k for k, _, _ in new}
        self.assertEqual(len(ids), 45)
        self.assertEqual(len(old | ids), 65)
        self.assertEqual([s for _, _, s in new], [8, *range(21, 65)])
        self.assertEqual(new[0], (2254, "GlassPiano", 8))
        self.assertEqual(new[-1], (6124, "BoulderPiano", 64))
        self.assertEqual({family(s) for _, _, s in new}, set(LABELS))

    def test_projection(self):
        for _, name, s in candidates():
            with self.subTest(name=name):
                image = frame(s)
                self.assertEqual(image.size, (24, 16))
                vox = sculpt(image, s)
                self.assertEqual(len(vox), len({(x, y, z) for x, y, z, _ in vox}))
                front = {
                    (x, 15 - z): c for x, y, z, c in sorted(vox, key=lambda v: -v[1])
                }
                expected = {
                    (x, r): bytes(image.getpixel((x, r))[:3]).hex()
                    for x in range(24)
                    for r in range(16)
                    if image.getpixel((x, r))[3]
                }
                self.assertEqual(front, expected)
                self.assertGreater(len({y for _, y, _, _ in vox}), 8)
