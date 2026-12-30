import unittest

from chests import candidates, drops, family, frame, profile_for, sculpt
from mechanical import inventory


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
        all_storage = list(
            drops("Chests", (21, 467), {i: n for i, n, *_ in inventory()}, set())
        )
        for k, name, tile, style in [*all_storage, *candidates(True)]:
            pk = profile_for(k)
            closed = frame(tile, style, 0)
            kind = family(closed, pk)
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
                    voxels = sculpt(image, state, kind, pk, closed)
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

    def test_sides_and_back_do_not_duplicate_front_clasp(self):
        for k, name, tile, style in [
            (48, "Chest", 21, 0),
            (306, "GoldChest", 21, 1),
            (838, "SkywareChest", 21, 13),
            (1298, "WaterChest", 21, 17),
            (1530, "CrimsonChest", 21, 20),
        ]:
            with self.subTest(name=name):
                closed = frame(tile, style, 0)
                vox = sculpt(closed, 0, family(closed, k), k, closed)
                vmap = {(x, y, z): c for x, y, z, c in vox}
                front = {}
                back = {}
                left = {}
                for (x, y, z), c in vmap.items():
                    if (x, y - 1, z) not in vmap and (
                        (x, z) not in front or y < front[(x, z)][0]
                    ):
                        front[(x, z)] = (y, c)
                    if (x, y + 1, z) not in vmap and (
                        (x, z) not in back or y > back[(x, z)][0]
                    ):
                        back[(x, z)] = (y, c)
                    if (x - 1, y, z) not in vmap and (
                        (y, z) not in left or x < left[(y, z)][0]
                    ):
                        left[(y, z)] = (x, c)
                # Center columns (5..10) on the back must differ from front clasp/emblem art.
                center_back_diff = sum(
                    1
                    for (x, z), (_, c) in back.items()
                    if 5 <= x <= 10 and (x, z) in front and front[(x, z)][1] != c
                )
                self.assertGreater(center_back_diff, 0)
                # Center depths (y in -2..2) on the left side must not mirror front center verbatim.
                center_side_diff = sum(
                    1
                    for (y, z), (_, c) in left.items()
                    if -2 <= y <= 2
                    and (y + 8, z) in front
                    and front[(y + 8, z)][1] != c
                )
                self.assertGreater(center_side_diff, 0)

    def test_stone_and_office_chest_proportions(self):
        for k, tile, style, name in [
            (5886, 467, 28, "StoneChest"),
            (5897, 468, 28, "Fake_StoneChest"),
        ]:
            with self.subTest(name=name):
                pk = profile_for(k)
                closed = frame(tile, style, 0)
                opened = frame(tile, style, 2)
                vox = sculpt(opened, 2, family(closed, pk), pk, closed)
                lid_ys = [y for x, y, z, _ in vox if z >= 11]
                self.assertEqual(min(lid_ys), -6)
                self.assertEqual(max(lid_ys), 5)

        for k, tile, style, name in [
            (6051, 467, 35, "OfficeChest"),
            (6064, 468, 35, "Fake_OfficeChest"),
        ]:
            with self.subTest(name=name):
                pk = profile_for(k)
                closed = frame(tile, style, 0)
                vox = sculpt(closed, 0, family(closed, pk), pk, closed)
                ys = [y for _, y, _, _ in vox]
                xs = [x for x, _, _, _ in vox]
                self.assertLessEqual(max(ys) - min(ys) + 1, max(xs) - min(xs) + 1)
