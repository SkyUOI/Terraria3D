import unittest

from dressers import LABELS, candidates, family, frame, sculpt
from interiors import candidates as previous


class DresserTests(unittest.TestCase):
    def test_tile_88_coverage(self):
        old = {k for k, n, t, s in previous() if t == 88}
        new = list(candidates())
        ids = {k for k, _, _ in new}
        self.assertEqual(len(ids), 49)
        self.assertEqual(len(old | ids), 65)
        self.assertEqual([s for _, _, s in new], list(range(16, 65)))
        self.assertEqual(new[21], (4211, "StardustDresser", 37))
        self.assertEqual(new[-1], (6121, "BoulderDresser", 64))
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
