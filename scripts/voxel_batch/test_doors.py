import unittest

from doors import candidates, frame, mesh_for, pixels, sculpt, tint


class DoorTests(unittest.TestCase):
    def test_unmodeled_drops(self):
        entries = list(candidates())
        ids = {s: k for k, _, s in entries}
        self.assertEqual(len(entries), 67)
        self.assertEqual(len(set(ids.values())), 67)
        self.assertEqual(set(ids), set(range(1, 69)) - {11})
        self.assertEqual(
            [ids[s] for s in (4, 8, 20, 23, 35, 36, 68)],
            [816, 820, 1709, 1712, 3130, 3888, 6120],
        )
        self.assertTrue(all(n.endswith("Door") for _, n, _ in entries))

    def test_both_projections_after_joining(self):
        for _, name, s in candidates():
            with self.subTest(door=name):
                face, edge = frame(s, 11), frame(s, 10)
                mesh, levels = mesh_for(sculpt(face, edge, s), s)
                levels = levels or list(range(25))
                self.assertEqual((levels[0], levels[-1]), (0, 24))
                self.assertEqual(len(mesh), len({(x, y, z) for x, y, z, c in mesh}))
                # Sample at source pixel centres, including nonuniform slices.
                row = {
                    z: 23 - int(h)
                    for z, h in enumerate(levels[:-1])
                    if h <= int(h) + 0.5 < levels[z + 1]
                }
                front = {}
                side = set()
                for x, y, z, c in sorted(mesh, key=lambda v: -v[1]):
                    if z in row:
                        front[x, row[z]] = c
                        side.add((3 - y, row[z]))
                self.assertEqual(
                    front,
                    {
                        (x, r): tint(face.getpixel((x, r)))
                        for r in range(24)
                        for x in pixels(face, r)
                    },
                )
                self.assertEqual(
                    side, {(x, r) for r in range(24) for x in pixels(edge, r)}
                )
