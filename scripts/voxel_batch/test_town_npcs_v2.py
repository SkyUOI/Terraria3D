"""Unit tests for the next-gen 0.041m Town NPC v2 modeling pipeline (36 NPCs)."""

import unittest

from town_npcs_v2 import (
    ACTIVE_NPCS,
    ALL_NPCS,
    BOUND_NPCS,
    build_active_npc,
    build_bound_npc,
)


class TownNpcsV2Tests(unittest.TestCase):
    def test_counts(self):
        self.assertEqual(len(ACTIVE_NPCS), 29)
        self.assertEqual(len(BOUND_NPCS), 7)
        self.assertEqual(len(ALL_NPCS), 36)

    def test_active_npcs_have_articulated_limbs_and_ground_contact(self):
        for name in ACTIVE_NPCS:
            with self.subTest(name=name):
                rig = build_active_npc(name)
                part_names = {p.name for p in rig.parts}
                for req in ("Face", "Tunic", "ArmL", "ArmR", "LegL", "LegR"):
                    self.assertIn(req, part_names)
                all_ys = [y for p in rig.parts for (_, y, _) in p.cells]
                self.assertEqual(min(all_ys), 0, f"{name} feet should rest on y=0")
                self.assertGreaterEqual(max(all_ys), 36, f"{name} unexpectedly short")

    def test_bound_npcs_have_voxels_and_ground_contact(self):
        for name in BOUND_NPCS:
            with self.subTest(name=name):
                rig = build_bound_npc(name)
                total_voxels = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total_voxels, 2000)
                all_ys = [y for p in rig.parts for (_, y, _) in p.cells]
                self.assertEqual(min(all_ys), 0, f"{name} should rest cleanly on y=0")


if __name__ == "__main__":
    unittest.main()
