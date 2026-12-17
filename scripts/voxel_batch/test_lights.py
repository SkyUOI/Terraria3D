import unittest

from lights import SPEC, frame, sculpt


class LightTests(unittest.TestCase):
    def test_style_ranges(self):
        ids = [
            first + i
            for *_, ranges in SPEC.values()
            for first, count, _ in ranges
            for i in range(count)
        ]
        self.assertEqual(len(ids), 96)
        self.assertEqual(len(set(ids)), len(ids))

    def test_emission_and_profile(self):
        for tile, style in [(33, 16), (34, 19), (42, 15), (93, 15), (100, 15)]:
            with self.subTest(tile=tile):
                q, glow = frame(tile, style)
                vox = sculpt(q, tile)
                pixels = {(x, z) for x, y, z, c in vox}
                self.assertTrue(set(glow) < pixels)
                self.assertTrue(
                    all(q.getpixel((x, q.height - 1 - z))[3] for x, z in pixels)
                )
                self.assertEqual(
                    len(pixels), sum(bool(a) for a in q.getchannel("A").tobytes())
                )
