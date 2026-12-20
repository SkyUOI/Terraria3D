import unittest

from chests import candidates, family, frame, profile_for, sculpt


class ChestTests(unittest.TestCase):
    def test_unique_unlocked_items(self):
        rows = list(candidates())
        styles = {k: (tile, style) for k, _, tile, style in rows}
        self.assertEqual(len(rows), len(styles))
        self.assertEqual(len(styles), 70)
        self.assertNotIn(48, styles)
        self.assertEqual(styles[343], (21, 5))
        self.assertEqual(styles[3884], (467, 0))

    def test_trap_drops(self):
        rows = list(candidates(True))
        self.assertEqual(len(rows), 76)
        self.assertEqual(len({k for k, *_ in rows}), 76)
        self.assertTrue(all(name.startswith("Fake_") for _, name, *_ in rows))
        self.assertIn((3665, "Fake_Chest", 441, 0), rows)
        self.assertIn((6131, "Fake_BoulderChest", 468, 37), rows)
        self.assertFalse(any((t, s) == (468, 4) for _, _, t, s in rows))

    def test_all_three_front_projections(self):
        for k, name, tile, style in [*candidates(), *candidates(True)]:
            k = profile_for(k)
            kind = family(frame(tile, style, 0), k)
            for state in range(3):
                with self.subTest(name=name, state=state):
                    image = frame(tile, style, state)
                    expected = {}
                    for x in range(16):
                        for r in range(17):
                            color = image.getpixel((x, r))
                            if color[3]:
                                expected[x, r] = bytes(
                                    color if color[3] < 255 else color[:3]
                                ).hex()
                    voxels = sculpt(image, state, kind, k)
                    front = {
                        (x, 16 - z): c
                        for x, y, z, c in sorted(voxels, key=lambda cell: -cell[1])
                    }
                    self.assertEqual(front, expected)
                    # Cloud Chest floats three sprite pixels above the common pivot.
                    self.assertEqual(
                        min(z for _, _, z, _ in voxels),
                        3 if name in ("CloudChest", "Fake_CloudChest") else 0,
                    )
