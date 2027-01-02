import re
import unittest

from terrain_block_drops import (
    build_platform_cells,
    build_remaining_item_cells,
    cube_candidates,
    platform_candidates,
    remaining_item_candidates,
    sample_tile_8x8,
)

HEX6 = re.compile(r"^[0-9a-f]{6}$")


class TerrainBlockDropsTests(unittest.TestCase):
    def test_candidate_counts_and_uniqueness(self):
        cubes = cube_candidates()
        plats = platform_candidates()
        rem = remaining_item_candidates()
        self.assertEqual(len(cubes), 160)
        self.assertEqual(len(plats), 43)
        self.assertEqual(len(rem), 18)
        names = [r[0] for r in cubes] + [r[0] for r in plats] + [r[0] for r in rem]
        self.assertEqual(len(names), len(set(names)))
        self.assertEqual(len(names), 221)

    def test_cube_sampling_opaque_and_no_black_border(self):
        by_item = {r[0]: r for r in cube_candidates()}
        for item_id in (
            "DirtBlock",
            "StoneBlock",
            "GrayBrick",
            "RedBrick",
            "EbonstoneBlock",
            "EchoBlock",
            "IceBlock",
            "WaterBlock",
        ):
            _item, block_id, tile_id, fb, _icon = by_item[item_id]
            grid = sample_tile_8x8(block_id, tile_id, fb)
            self.assertEqual(len(grid), 8)
            for row in grid:
                self.assertEqual(len(row), 8)
                for hx in row:
                    self.assertRegex(hx, HEX6)
        for item_id in ("DirtBlock", "StoneBlock"):
            _item, block_id, tile_id, fb, _icon = by_item[item_id]
            grid = sample_tile_8x8(block_id, tile_id, fb)
            for r_idx in (0, 7):
                for hx in grid[r_idx]:
                    r, g, b = int(hx[0:2], 16), int(hx[2:4], 16), int(hx[4:6], 16)
                    self.assertGreater(r + g + b, 60)

    def test_platform_sculpt_depth(self):
        by_item = {r[0]: r for r in platform_candidates()}
        for item_id in (
            "WoodPlatform",
            "StonePlatform",
            "GoldenPlatform",
            "BlueBrickPlatform",
        ):
            _item, _block_id, source_row, _fb, _icon = by_item[item_id]
            cells, width = build_platform_cells(source_row)
            self.assertGreater(len(cells), 0)
            self.assertEqual(width, 8)
            self.assertGreaterEqual(len({c[1] for c in cells}), 6)

    def test_remaining_items_sculpt(self):
        by_item = {r[0]: r for r in remaining_item_candidates()}
        for item_id in (
            "WorkBench",
            "Furnace",
            "IronAnvil",
            "TeleportationPylonPurity",
            "PlanterasBulb",
        ):
            _item, icon_name, arch = by_item[item_id]
            cells, width, icon_img = build_remaining_item_cells(
                item_id, icon_name, arch
            )
            self.assertGreater(len(cells), 0)
            self.assertGreater(width, 0)
            self.assertGreaterEqual(len({c[1] for c in cells}), 2)
            self.assertGreater(icon_img.width, 0)
            self.assertGreater(icon_img.height, 0)
