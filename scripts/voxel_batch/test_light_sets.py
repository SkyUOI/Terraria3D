import unittest

from light_sets import GROUPS, candidates, color, frames


class LightSetTests(unittest.TestCase):
    def test_coverage_and_glow(self):
        hanging = list(candidates("hanging"))
        standing = list(candidates("standing"))
        all_items = hanging + standing
        self.assertEqual(len(hanging), 117)
        self.assertEqual(len(standing), 145)
        self.assertEqual(len({row[0] for row in all_items}), 262)
        self.assertEqual(len({row[1] for row in all_items}), 262)

        for group in GROUPS:
            for k, name, t, s in candidates(group):
                with self.subTest(name=name):
                    on, dark, glow = frames(t, s)
                    self.assertGreater(len(glow), 0)
                    occ = sum(
                        1
                        for x in range(on.width)
                        for y in range(on.height)
                        if on.getpixel((x, y))[3]
                    )
                    # Translucent fixtures keep dark outlines non-emissive.
                    self.assertLess(len(glow), occ)
                    rgb = color(t, s)
                    self.assertEqual(len(rgb), 3)
                    self.assertTrue(all(0.0 <= c <= 1.5 for c in rgb))
