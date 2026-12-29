using System;
using GdUnit4;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// TASK-0029 pure coverage for the remaining vanilla mining/world TileIDs:
/// GolfGrass(477)/GolfGrassHallowed(492), CorruptJungleGrass(661)/CrimsonJungleGrass(662),
/// JungleThorns(69)/PlanteraThorns(655). Covers registration, drops, pick transforms,
/// support rules, mowing targets, Convert cases 0..7, Not-the-Bees helper lookup,
/// type-9 cleanup and Dryad purity classification.
/// </summary>
[TestSuite]
public partial class MissingTileRulesTests
{
    private static void AssertConvert(string id, int type, string expected, bool hardened = false)
    {
        string actual = WorldConvertRules.ConvertBlockId(id, type, belowMakesHardenedSand: hardened);
        AssertString(actual).OverrideFailureMessage(
            $"Convert type {type} {id} expected '{expected}'").IsEqual(expected);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RegistrationTileIdsDropsTransformsAndSupportMatchVanilla()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        (string Id, int Tile, string? Drop, string? Transform, bool Solid)[] blocks =
        [
            ("GolfGrass", 477, "DirtBlock", "Dirt", true),
            ("GolfGrassHallowed", 492, "DirtBlock", "Dirt", true),
            ("CorruptJungleGrass", 661, "MudBlock", "Mud", true),
            ("CrimsonJungleGrass", 662, "MudBlock", "Mud", true),
            ("JungleThorns", 69, null, null, false),
            ("PlanteraThorns", 655, null, null, false),
        ];
        foreach (var entry in blocks)
        {
            AssertBool(Blocks.Exists(entry.Id)).OverrideFailureMessage(entry.Id).IsTrue();
            AssertInt(Blocks.TileId(entry.Id)).OverrideFailureMessage(entry.Id).IsEqual(entry.Tile);
            int model = Blocks.Model(entry.Id);
            AssertInt(model).OverrideFailureMessage(entry.Id + " model").IsGreater(0);
            AssertString(Blocks.Id(model)).OverrideFailureMessage(entry.Id + " model id").IsEqual(entry.Id);
            AssertBool(Blocks.Info(entry.Id).IsSolid).OverrideFailureMessage(entry.Id + " solid").IsEqual(entry.Solid);
            AssertString(Blocks.DropItemId(entry.Id) ?? string.Empty)
                .OverrideFailureMessage(entry.Id + " drop").IsEqual(entry.Drop ?? string.Empty);
            if (entry.Drop != null)
                AssertBool(ItemRegistry.Exists(entry.Drop)).OverrideFailureMessage(entry.Id + " item").IsTrue();
            AssertString(Blocks.PickKillTransformBlockId(entry.Id) ?? string.Empty)
                .OverrideFailureMessage(entry.Id + " pick transform").IsEqual(entry.Transform ?? string.Empty);
            if (entry.Solid)
            {
                AssertInt(Blocks.Model(entry.Id, 2)).OverrideFailureMessage(entry.Id + " slope").IsGreater(0);
                AssertBool(Blocks.IsCuttableModel(model)).OverrideFailureMessage(entry.Id + " not cutout").IsFalse();
            }
            else
            {
                AssertInt(Blocks.Model(entry.Id, 2)).OverrideFailureMessage(entry.Id + " cutout unshaped").IsEqual(0);
                AssertBool(Blocks.IsCuttableModel(model)).OverrideFailureMessage(entry.Id + " cutout").IsTrue();
            }
        }

        // Pick-kill transform membership: grass tiles transform; thorn hooks/Plantera spikes do not.
        foreach (int tile in new[] { 477, 492, 661, 662 })
        {
            AssertBool(MiningSystem.TransformsOnPickKill(tile)).OverrideFailureMessage($"tile {tile}").IsTrue();
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).OverrideFailureMessage($"transform {tile}")
                .IsEqual(tile is 477 or 492 ? 0 : 59);
        }
        foreach (int tile in new[] { 69, 655 })
        {
            AssertBool(MiningSystem.TransformsOnPickKill(tile)).IsFalse();
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).IsEqual(-1);
            AssertBool(MiningSystem.IsNoFailTile(tile)).OverrideFailureMessage($"no-fail {tile}").IsTrue();
        }

        // Plant support rules (PlantCheck/IsFitToPlaceFlowerIn/CheckVines 3D mapping).
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "GolfGrass", Blocks.Model("GolfGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("YellowMarigold", "GolfGrass", Blocks.Model("GolfGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("SkyBlueFlower", "GolfGrass", Blocks.Model("GolfGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "GolfGrassHallowed", Blocks.Model("GolfGrassHallowed"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "GolfGrass", Blocks.Model("GolfGrass"))).IsFalse();
        foreach (string plant in new[] { "CorruptPlants", "CorruptThorns", "CorruptVines" })
        {
            AssertBool(Blocks.IsValidPlantSupport(plant, "CorruptJungleGrass", Blocks.Model("CorruptJungleGrass")))
                .OverrideFailureMessage(plant + " on CorruptJungleGrass").IsTrue();
            AssertBool(Blocks.IsValidPlantSupport(plant, "Dirt", Blocks.Model("Dirt"))).IsFalse();
        }
        foreach (string plant in new[] { "CrimsonPlants", "CrimsonThorns", "CrimsonVines" })
        {
            AssertBool(Blocks.IsValidPlantSupport(plant, "CrimsonJungleGrass", Blocks.Model("CrimsonJungleGrass")))
                .OverrideFailureMessage(plant + " on CrimsonJungleGrass").IsTrue();
            AssertBool(Blocks.IsValidPlantSupport(plant, "Dirt", Blocks.Model("Dirt"))).IsFalse();
        }
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "GolfGrass", Blocks.Model("GolfGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "GolfGrassHallowed", Blocks.Model("GolfGrassHallowed"))).IsTrue();
        AssertBool(Blocks.RequiresPlantSupport("JungleThorns")).IsTrue();
        AssertBool(Blocks.RequiresPlantSupport("PlanteraThorns")).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("JungleThorns", "JungleGrass", Blocks.Model("JungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("JungleThorns", "Dirt", Blocks.Model("Dirt"))).IsFalse();

        // PlaceAlch herb ground support.
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "GolfGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "GolfGrassHallowed", false)).IsTrue();
        foreach (string ground in new[] { "CorruptJungleGrass", "CrimsonJungleGrass", "Ebonstone", "Crimstone" })
            AssertBool(HerbRules.IsSupportGroundAllowed(3, ground, false)).OverrideFailureMessage(ground).IsTrue();

        // Mining dust for thorns (WorldGen.KillTile_MakeTileDust 69 -> 7, 655 -> 166).
        AssertInt(MiningDust.GetDustId(69)).IsEqual(7);
        AssertInt(MiningDust.GetDustId(655)).IsEqual(166);

        // Type-9 Chlorophyte cleanup TileID table.
        foreach (int tile in new[] { 477, 492, 661, 662 })
            AssertInt(MossConversionSystem.ChlorophyteCleanupTargetTile(tile)).OverrideFailureMessage($"cleanup {tile}").IsEqual(60);
        AssertBool(MossConversionSystem.IsChlorophyteCleanupKillTile(69)).IsFalse();
        AssertBool(MossConversionSystem.IsChlorophyteCleanupKillTile(655)).IsFalse();
        AssertBool(MossConversionSystem.IsChlorophyteCleanupKillTile(32)).IsTrue();

        // Dryad purity collections include 492, 661, 662 and base solid includes 477.
        AssertBool(DryadWorldPuritySystem.IsHallowBlock("GolfGrassHallowed")).IsTrue();
        AssertBool(DryadWorldPuritySystem.IsCorruptBlock("CorruptJungleGrass")).IsTrue();
        AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("CrimsonJungleGrass")).IsTrue();
        AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("GolfGrass")).IsTrue();

        // Hardmode spread helper understands the new tiles.
        AssertString(WorldPlan.ConvertBlockId("GolfGrass", "Hallow")).IsEqual("GolfGrassHallowed");
        AssertString(WorldPlan.ConvertBlockId("GolfGrass", "Corruption")).IsEqual("CorruptGrass");
        AssertString(WorldPlan.ConvertBlockId("GolfGrassHallowed", "Crimson")).IsEqual("CrimsonGrass");
        AssertString(WorldPlan.ConvertBlockId("JungleGrass", "Corruption")).IsEqual("CorruptJungleGrass");
        AssertString(WorldPlan.ConvertBlockId("JungleGrass", "Crimson")).IsEqual("CrimsonJungleGrass");
        AssertString(WorldPlan.ConvertBlockId("CorruptJungleGrass", "Crimson")).IsEqual("CrimsonJungleGrass");
        AssertString(WorldPlan.ConvertBlockId("JungleThorns", "Corruption")).IsEqual("CorruptThorns");
        AssertBool(WorldPlan.IsBiomeSource("GolfGrassHallowed", "Hallow")).IsTrue();
        AssertBool(WorldPlan.IsBiomeSource("CorruptJungleGrass", "Corruption")).IsTrue();
        AssertBool(WorldPlan.IsBiomeSource("CrimsonJungleGrass", "Crimson")).IsTrue();
    }

    [TestCase]
    public void ConvertTypes0To7ExactGrassGolfJungleAndThornRulesMatchVanilla()
    {
        // Type 0 Purify: 492->477, 661/662->60, other grass->2; only 32/352 killed.
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Purify, "GolfGrass");
        AssertConvert("GolfGrass", WorldConvertRules.Purify, "GolfGrass");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Purify, "JungleGrass");
        AssertConvert("CrimsonJungleGrass", WorldConvertRules.Purify, "JungleGrass");
        AssertConvert("JungleThorns", WorldConvertRules.Purify, "JungleThorns");
        AssertConvert("PlanteraThorns", WorldConvertRules.Purify, "PlanteraThorns");
        AssertConvert("CorruptThorns", WorldConvertRules.Purify, string.Empty);
        AssertConvert("CrimsonThorns", WorldConvertRules.Purify, string.Empty);

        // Type 1 Corruption.
        AssertConvert("GolfGrass", WorldConvertRules.Corruption, "CorruptGrass");
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Corruption, "CorruptGrass");
        AssertConvert("JungleGrass", WorldConvertRules.Corruption, "CorruptJungleGrass");
        AssertConvert("CrimsonJungleGrass", WorldConvertRules.Corruption, "CorruptJungleGrass");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Corruption, "CorruptJungleGrass");
        AssertConvert("JungleThorns", WorldConvertRules.Corruption, "CorruptThorns");
        AssertConvert("PlanteraThorns", WorldConvertRules.Corruption, "CorruptThorns");

        // Type 2 Hallow: GolfGrass special before Grass; jungle grass not converted; thorns killed.
        AssertConvert("GolfGrass", WorldConvertRules.Hallow, "GolfGrassHallowed");
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Hallow, "GolfGrassHallowed");
        AssertConvert("CorruptGrass", WorldConvertRules.Hallow, "HallowedGrass");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Hallow, "CorruptJungleGrass");
        AssertConvert("CrimsonJungleGrass", WorldConvertRules.Hallow, "CrimsonJungleGrass");
        AssertConvert("JungleThorns", WorldConvertRules.Hallow, string.Empty);
        AssertConvert("PlanteraThorns", WorldConvertRules.Hallow, string.Empty);

        // Type 3 Mushroom: only literal JungleGrass 60 -> MushroomGrass; all thorns killed.
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Mushroom, "CorruptJungleGrass");
        AssertConvert("CrimsonJungleGrass", WorldConvertRules.Mushroom, "CrimsonJungleGrass");
        AssertConvert("JungleGrass", WorldConvertRules.Mushroom, "MushroomGrass");
        AssertConvert("JungleThorns", WorldConvertRules.Mushroom, string.Empty);
        AssertConvert("PlanteraThorns", WorldConvertRules.Mushroom, string.Empty);

        // Type 4 Crimson.
        AssertConvert("GolfGrass", WorldConvertRules.Crimson, "CrimsonGrass");
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Crimson, "CrimsonGrass");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Crimson, "CrimsonJungleGrass");
        AssertConvert("JungleGrass", WorldConvertRules.Crimson, "CrimsonJungleGrass");
        AssertConvert("JungleThorns", WorldConvertRules.Crimson, "CrimsonThorns");
        AssertConvert("PlanteraThorns", WorldConvertRules.Crimson, "CrimsonThorns");

        // Type 5 Sand: golf grass converts; Sand 53 itself is excluded; 69 survives kill branch.
        AssertConvert("GolfGrass", WorldConvertRules.Sand, "Sand");
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Sand, "HardenedSand", hardened: true);
        AssertConvert("Sand", WorldConvertRules.Sand, "Sand", hardened: true);
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Sand, "CorruptJungleGrass");
        AssertConvert("CrimsonThorns", WorldConvertRules.Sand, string.Empty);
        AssertConvert("PlanteraThorns", WorldConvertRules.Sand, string.Empty);
        AssertConvert("JungleThorns", WorldConvertRules.Sand, "JungleThorns");

        // Type 6 Snow.
        AssertConvert("GolfGrass", WorldConvertRules.Snow, "Snow");
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Snow, "Snow");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Snow, "CorruptJungleGrass");
        AssertConvert("CrimsonThorns", WorldConvertRules.Snow, string.Empty);
        AssertConvert("PlanteraThorns", WorldConvertRules.Snow, string.Empty);
        AssertConvert("JungleThorns", WorldConvertRules.Snow, "JungleThorns");

        // Type 7 Dirt: 492->477, other grass->2, sand-family exposure branch; 69 survives.
        AssertConvert("GolfGrassHallowed", WorldConvertRules.Dirt, "GolfGrass");
        AssertConvert("GolfGrass", WorldConvertRules.Dirt, "GolfGrass");
        AssertConvert("CorruptGrass", WorldConvertRules.Dirt, "Grass");
        AssertConvert("CorruptJungleGrass", WorldConvertRules.Dirt, "CorruptJungleGrass");
        AssertConvert("CrimsonThorns", WorldConvertRules.Dirt, string.Empty);
        AssertConvert("PlanteraThorns", WorldConvertRules.Dirt, string.Empty);
        AssertConvert("JungleThorns", WorldConvertRules.Dirt, "JungleThorns");
    }
}
