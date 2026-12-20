import unittest

from rectangular_art import candidates, frame, sculpt
from trophies import join_relief


class RectangularArtTests(unittest.TestCase):
    def test_variants_and_inventory(self):
        rows = list(candidates())
        self.assertEqual(len({k for k, *_ in rows}), 69)
        self.assertEqual(len({n for _, n, *_ in rows}), 66)
        self.assertEqual(
            [s for _, n, t, s in rows if n == "StrangeGrowth"], [15, 16, 17, 18]
        )
        self.assertEqual(len({frame(245, s).tobytes() for s in range(15, 19)}), 4)

    def test_rgba_and_back_contact(self):
        transparent = set()
        for k, _, t, s in candidates():
            with self.subTest(item=k):
                q = frame(t, s)
                self.assertEqual(q.size, (16, 24) if t == 245 else (24, 16))
                mesh, edges = join_relief(sculpt(t, s), q.height)
                edges = edges or range(q.height + 1)
                front = {}
                for x, y, z, color in sorted(mesh):
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        front.setdefault(
                            (x, q.height - 1 - int(edges[z])), bytes.fromhex(color)
                        )
                for r in range(q.height):
                    for x in range(q.width):
                        pixel = q.getpixel((x, r))
                        if not pixel[3]:
                            self.assertNotIn((x, r), front)
                        else:
                            if pixel[3] < 255:
                                transparent.add(k)
                            self.assertEqual(
                                front[x, r],
                                bytes(pixel if pixel[3] < 255 else pixel[:3]),
                            )
                self.assertEqual(max(y for _, y, _, _ in mesh), -1)
                self.assertGreater(len({y for _, y, _, _ in mesh}), 1)
        self.assertEqual(transparent, {4728, 5530})
