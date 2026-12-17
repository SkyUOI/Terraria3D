import unittest

from furniture import candidates, frame, sculpt


class FurnitureTests(unittest.TestCase):
    def test_placed_tile_styles(self):
        styles = {k: (t, s) for k, _, t, s in candidates()}
        self.assertEqual(styles[639], (14, 2))
        self.assertEqual(styles[629], (15, 3))
        self.assertEqual(styles[224], (79, 0))
        self.assertEqual(styles[354], (101, 0))
        self.assertNotIn(32, styles)
        self.assertNotIn(34, styles)

    def test_profile_and_depth(self):
        for tile, style, size in [
            (14, 2, (24, 17)),
            (15, 3, (8, 17)),
            (79, 0, (32, 16)),
            (101, 0, (24, 32)),
        ]:
            with self.subTest(tile=tile):
                p = frame(tile, style)
                self.assertEqual(p.size, size)
                vox = sculpt(p, tile)
                front = {}
                for x, y, z, c in sorted(vox):
                    front.setdefault((x, p.height - 1 - z), c)
                expected = {
                    (x, r): bytes(p.getpixel((x, r))[:3]).hex()
                    for x in range(p.width)
                    for r in range(p.height)
                    if p.getpixel((x, r))[3]
                }
                self.assertEqual(front, expected)
                if tile == 101:
                    self.assertGreater(
                        min(y for x, y, z, c in vox if x == 6 and z == 24),
                        min(y for x, y, z, c in vox if x == 1 and z == 24),
                    )
                else:
                    self.assertFalse(any(y == 0 and z == 0 for x, y, z, c in vox))


class InteriorTests(unittest.TestCase):
    def test_styles_and_depth(self):
        import interiors

        styles = {k: (t, s) for k, _, t, s in interiors.candidates()}
        self.assertEqual(len(styles), 74)
        self.assertEqual(styles[2379], (87, 14))
        self.assertEqual(styles[2389], (88, 8))
        self.assertEqual(styles[2405], (89, 9))
        self.assertEqual(styles[2080], (90, 9))
        for k in (333, 334, 2397, 2077):
            tile, style = styles[k]
            q = frame(tile, style)
            vox = interiors.sculpt(q, tile)
            center = q.width // 2
            sections = {
                r: [y for x, y, z, c in vox if x == center and q.height - z - 1 == r]
                for r in range(q.height)
            }
            if tile == 90:
                self.assertNotIn(0, sections[2])
                self.assertIn(0, sections[q.height - 2])
            elif tile == 87:
                self.assertLess(min(sections[6]), min(sections[3]))
            elif tile == 89:
                self.assertLess(min(sections[7]), min(sections[2]))
