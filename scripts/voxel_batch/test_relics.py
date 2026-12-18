import unittest

from relics import candidates, frame, sculpt


class RelicTests(unittest.TestCase):
    def test_placed_relic_ids(self):
        entries = list(candidates())
        self.assertEqual(len(entries), 28)
        self.assertEqual(entries[-1], (5110, "DeerclopsMasterTrophy", 27))
        self.assertTrue(all(name.endswith("MasterTrophy") for _, name, _ in entries))

    def test_separate_base_clearance_and_pixels(self):
        shared = None
        for k, _, style in candidates():
            q = frame(style)
            cells = sculpt(q, style)
            pedestal = [(x, y, z, c) for x, y, z, c in cells if z < 8]
            if shared is None:
                shared = pedestal
            self.assertEqual(shared, pedestal, k)
            self.assertGreater(min(z for _, _, z, _ in cells if z >= 8) - 2, 8, k)
            front = {}
            for x, y, z, color in sorted(cells):
                front.setdefault((x, q.height - 1 - z), color)
            expected = {
                (x, r): bytes(q.getpixel((x, r))[:3]).hex()
                for r in range(q.height)
                for x in range(q.width)
                if q.getpixel((x, r))[3]
            }
            self.assertEqual(front, expected, k)
