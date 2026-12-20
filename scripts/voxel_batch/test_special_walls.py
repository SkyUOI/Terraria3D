import unittest

from special_walls import GEMS, candidates, frame, sculpt
from trophies import join_relief


class SpecialWallTests(unittest.TestCase):
    def test_items_and_states(self):
        entries = list(candidates())
        self.assertEqual(len({k for k, *_ in entries}), 30)
        self.assertEqual(len({name for _, name, *_ in entries}), 15)
        self.assertEqual(len({frame(241, i, 0).tobytes() for i in range(9)}), 9)
        self.assertEqual(GEMS, (1526, 1524, 1525, 1523, 1522, 1527, 3643))
        for s in range(7):
            empty, filled = [sculpt(440, s, state) for state in (0, 1)]
            self.assertLess(
                min(y for _, y, _, _ in filled), min(y for _, y, _, _ in empty)
            )
            for model in (empty, filled):
                self.assertEqual(max(y for _, y, _, _ in model), -1)
            self.assertEqual(
                {(x, z) for x, _, z, _ in empty}, {(x, z) for x, _, z, _ in filled}
            )

    def test_authentic_projection_and_depth(self):
        for k, _, tile, s, state in candidates():
            with self.subTest(item=k):
                q = frame(tile, s, state)
                mesh, edges = join_relief(sculpt(tile, s, state), q.height)
                edges = edges or range(q.height + 1)
                front = {}
                for x, y, z, c in sorted(mesh):
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        front.setdefault(
                            (x, q.height - 1 - int(edges[z])), bytes.fromhex(c)
                        )
                self.assertEqual(
                    front,
                    {
                        (x, r): bytes(q.getpixel((x, r))[:3])
                        for x in range(q.width)
                        for r in range(q.height)
                        if q.getpixel((x, r))[3]
                    },
                )
                depths = {y for _, y, _, _ in mesh}
                self.assertGreater(len(depths), 3)
                if tile:
                    self.assertEqual(max(depths), -1)
                else:
                    self.assertEqual(min(depths), -1 - max(depths))
