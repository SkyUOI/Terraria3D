import unittest

from large_art import ITEMS, frame, sculpt
from trophies import join_relief


class LargeArtTests(unittest.TestCase):
    def test_atlas_wrapping_and_item_ids(self):
        self.assertEqual(len(ITEMS), 75)
        self.assertEqual(len(set(ITEMS)), 75)
        self.assertEqual(ITEMS[26:29], [2497, 2865, 2866])
        self.assertEqual(ITEMS[72:], [5635, 5630, 5636])
        self.assertEqual(len({frame(s).tobytes() for s in range(75)}), 75)

    def test_projection_back_and_depth(self):
        transparent = set()
        for s, k in enumerate(ITEMS):
            with self.subTest(item=k):
                q = frame(s)
                self.assertEqual(q.size, (48, 32))
                mesh, edges = join_relief(sculpt(s), 32)
                edges = edges or range(33)
                front = {}
                for x, y, z, c in sorted(mesh):
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        pixel = bytes.fromhex(c)
                        if len(pixel) == 4:
                            transparent.add(k)
                        front.setdefault(
                            (x, 31 - int(edges[z])),
                            pixel if len(pixel) == 4 else pixel + b"\xff",
                        )
                self.assertEqual(
                    front,
                    {
                        (x, r): bytes(q.getpixel((x, r)))
                        for x in range(48)
                        for r in range(32)
                        if q.getpixel((x, r))[3]
                    },
                )
                self.assertEqual(max(y for _, y, _, _ in mesh), -1)
                self.assertGreater(len({y for _, y, _, _ in mesh}), 1)
        self.assertEqual(transparent, {1848, 5389})
