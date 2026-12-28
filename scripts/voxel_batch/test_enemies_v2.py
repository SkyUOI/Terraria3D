"""Unit tests for the v2 High-Fidelity 487-Enemy Volumetric Sculptor."""

import unittest

from enemies_v2_catalog import WINGED_ALL, load_all_487_enemy_specs
from enemies_v2_master import build_enemy_v2


class EnemiesV2MasterTests(unittest.TestCase):
    def test_catalog_covers_all_487_enemies_uniquely(self):
        specs = load_all_487_enemy_specs()
        self.assertEqual(len(specs), 487)
        names = [s["name"] for s in specs]
        self.assertEqual(len(set(names)), 487)

    def test_representative_and_edge_case_enemies_build_cleanly(self):
        specs = {s["name"]: s for s in load_all_487_enemy_specs()}
        probe_names = [
            "MotherSlime",
            "UmbrellaSlime",
            "Slimer",
            "DemonEye",
            "ServantofCthulhu",
            "Zombie",
            "Paladin",
            "CaveBat",
            "Harpy",
            "RedDevil",
            "Unicorn",
            "WaterBoltMimic",
            "RockGolem",
            "Medusa",
            "GiantTortoise",
            "IceGolem",
            "WindyBalloon",
            "BloodNautilus",
            "PirateCaptain",
            "Butcher",
            "Mothron",
            "HeadlessHorseman",
            "Krampus",
            "MartianWalker",
            "DD2GoblinT3",
            "DD2DrakinT3",
            "SolarSolenian",
            "SolarDrakomireRider",
            "CultistArcherBlue",
            "WyvernHead",
            "WyvernBody",
            "DevourerHead",
            "PalworldCattivaDistressed",
            "PalworldFoxsparksDistressed",
        ]
        for name in probe_names:
            with self.subTest(name=name):
                rig, vox = build_enemy_v2(specs[name])
                self.assertGreater(vox, 0.02)
                total = sum(len(p.cells) for p in rig.parts)
                self.assertGreater(total, 180, f"{name} too sparse ({total} voxels)")
                part_names = {p.name for p in rig.parts}
                if name in WINGED_ALL:
                    self.assertIn("WingL", part_names)
                    self.assertIn("WingR", part_names)


if __name__ == "__main__":
    unittest.main()
