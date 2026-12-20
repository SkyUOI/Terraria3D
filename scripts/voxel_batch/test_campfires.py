import unittest

from campfires import candidates, color, frames


class CampfireTests(unittest.TestCase):
    def test_coverage_colors_and_glow(self):
        items = list(candidates())
        self.assertEqual(len(items), 16)
        self.assertEqual(len({r[0] for r in items}), 16)
        for k, name, t, s in items:
            with self.subTest(name=name):
                on, off, glow = frames(s)
                self.assertEqual(on.size, (24, 16))
                self.assertEqual(off.size, (24, 16))
                self.assertGreater(len(glow), 40)
                rgb = color(s)
                self.assertEqual(len(rgb), 3)
                self.assertTrue(all(0.0 <= c <= 1.0 for c in rgb))
