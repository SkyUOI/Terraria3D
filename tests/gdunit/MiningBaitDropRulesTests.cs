using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-KILLTILE-DROPBAIT: pure denominator/subtype audit of vanilla 1.4.5.8
/// WorldGen.KillTile_DropBait (tiles 3/73/637/61/62) mapped to 3D cutout plant IDs.
/// </summary>
[TestSuite]
public partial class MiningBaitDropRulesTests
{
    [TestCase]
    public void PlantTileBaitDenominatorsAndFlowerBootsMatchVanilla()
    {
        // Tile 3 Plants (TallGrass frameX < 108; YellowMarigold/SkyBlueFlower >= 108).
        var tallGrass = TileBreakBaitRules.ChancesFor("TallGrass", flowerFrame: false, flowerBoots: true);
        AssertInt(tallGrass.WormDenominator).IsEqual(400);
        AssertInt(tallGrass.GrasshopperDenominator).IsEqual(100);
        AssertInt(tallGrass.LuckyCloverDenominator).IsEqual(0);
        AssertInt(tallGrass.CrawlerDenominator).IsEqual(0);
        AssertInt(tallGrass.AshCritterDenominator).IsEqual(0);

        var skyFlower = TileBreakBaitRules.ChancesFor("SkyBlueFlower", flowerFrame: true, flowerBoots: true);
        AssertInt(skyFlower.WormDenominator).IsEqual(4_000_000);
        AssertInt(skyFlower.GrasshopperDenominator).IsEqual(1_000_000);
        var skyFlowerNoBoots = TileBreakBaitRules.ChancesFor("SkyBlueFlower", flowerFrame: true, flowerBoots: false);
        AssertInt(skyFlowerNoBoots.WormDenominator).IsEqual(400);
        AssertInt(skyFlowerNoBoots.GrasshopperDenominator).IsEqual(100);

        // Tile 73 Plants2 frameX < 108: Lucky Clover 1/1000 + Worm/Grasshopper.
        var hallowed = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: false, flowerBoots: true);
        AssertInt(hallowed.LuckyCloverDenominator).IsEqual(1000);
        AssertInt(hallowed.WormDenominator).IsEqual(200);
        AssertInt(hallowed.GrasshopperDenominator).IsEqual(50);
        var hallowedFlower = TileBreakBaitRules.ChancesFor("HallowedPlants", flowerFrame: true, flowerBoots: true);
        AssertInt(hallowedFlower.LuckyCloverDenominator).IsEqual(0);
        AssertInt(hallowedFlower.WormDenominator).IsEqual(2_000_000);
        AssertInt(hallowedFlower.GrasshopperDenominator).IsEqual(500_000);

        // Tile 637 AshPlants: HellButterfly/Lavafly 1/100, flower frames with boots x10000.
        var ash = TileBreakBaitRules.ChancesFor("AshPlants", flowerFrame: false, flowerBoots: true);
        AssertInt(ash.AshCritterDenominator).IsEqual(100);
        var ashFlower = TileBreakBaitRules.ChancesFor("AshPlants", flowerFrame: true, flowerBoots: true);
        AssertInt(ashFlower.AshCritterDenominator).IsEqual(1_000_000);

        // Tile 61 JunglePlants: Grubby/Sluggy/Buggy 1/80, flower frame with boots x10000.
        var jungleRose = TileBreakBaitRules.ChancesFor("JungleRose", flowerFrame: true, flowerBoots: false);
        AssertInt(jungleRose.CrawlerDenominator).IsEqual(80);
        var jungleRoseBoots = TileBreakBaitRules.ChancesFor("JungleRose", flowerFrame: true, flowerBoots: true);
        AssertInt(jungleRoseBoots.CrawlerDenominator).IsEqual(800_000);
        AssertInt(TileBreakBaitRules.ScaledCrawlerDenominator(80)).IsEqual(100);
        AssertInt(TileBreakBaitRules.ScaledCrawlerDenominator(250)).IsEqual(312);
        AssertInt(TileBreakBaitRules.ScaledCrawlerDenominator(800_000)).IsEqual(1_000_000);
        AssertInt(TileBreakBaitRules.ScaledCrawlerDenominator(0)).IsEqual(0);

        // Tile 62 JungleVines: 1/250 crawlers, no flower boots boost.
        var jungleVines = TileBreakBaitRules.ChancesFor("JungleVines", flowerFrame: false, flowerBoots: true);
        AssertInt(jungleVines.CrawlerDenominator).IsEqual(250);

        // Other plants (tile 52 Vines, tile 24/201 evil plants, tile 71 mushrooms) have no bait.
        foreach (string id in new[] { "Vines", "CorruptPlants", "CrimsonPlants", "MushroomPlants", "AbigailsFlower", "Grass", "" })
        {
            var none = TileBreakBaitRules.ChancesFor(id, flowerFrame: true, flowerBoots: true);
            AssertBool(none.HasAnyCritter).OverrideFailureMessage($"unexpected bait for {id}").IsFalse();
            AssertInt(none.LuckyCloverDenominator).IsEqual(0);
        }
    }

    [TestCase]
    public void BaitSubtypeAndGoldCritterTablesMatchVanilla()
    {
        AssertString(TileBreakBaitRules.PickCrawlerType(1, 1)).IsEqual("Grubby");
        AssertString(TileBreakBaitRules.PickCrawlerType(0, 1)).IsEqual("Sluggy");
        AssertString(TileBreakBaitRules.PickCrawlerType(1, 0)).IsEqual("Buggy");
        AssertString(TileBreakBaitRules.PickCrawlerType(0, 0)).IsEqual("Buggy");
        AssertString(TileBreakBaitRules.PickAshCritterType(1)).IsEqual("HellButterfly");
        AssertString(TileBreakBaitRules.PickAshCritterType(0)).IsEqual("Lavafly");

        foreach (var (typeId, itemId, sheet, frames) in new[]
                 {
                     ("Worm", "Worm", 357, 2),
                     ("GoldWorm", "GoldWorm", 448, 2),
                     ("GoldGrasshopper", "GoldGrasshopper", 446, 2),
                     ("HellButterfly", "HellButterfly", 653, 3),
                     ("Lavafly", "Lavafly", 654, 4),
                 })
        {
            AssertBool(CritterCatalog.TryGetByType(typeId, out var info))
                .OverrideFailureMessage($"missing tile-break bait critter {typeId}").IsTrue();
            if (info.TypeId != typeId) continue;
            AssertString(info.ItemId).IsEqual(itemId);
            AssertInt(info.Sheet).IsEqual(sheet);
            AssertInt(info.Frames).IsEqual(frames);
            AssertInt(info.WidthPx).IsEqual(typeId == "GoldGrasshopper" ? 14 : 10);
            AssertInt(info.HeightPx).IsEqual(typeId is "GoldGrasshopper" or "HellButterfly" or "Lavafly" ? 10 : 4);
            AssertBool(info.Catchable).IsTrue();
        }
        // Bait-only types stay outside natural spawn pools / catalog totals.
        AssertInt(CritterCatalog.All.Length).IsEqual(42);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BaitOnlyCrittersRegisterBestiaryEntitiesNamesAndIcons()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (var info in CritterCatalog.BaitCritters)
        {
            string typeId = info.TypeId;
            AssertBool(EntityRegistry.Exists(typeId)).OverrideFailureMessage(
                $"Bestiary EntityType missing for bait critter {typeId}").IsTrue();
            if (!EntityRegistry.Exists(typeId)) continue;
            var data = EntityRegistry.Get(typeId);
            AssertBool(data.Category == EntityCategory.Critter).OverrideFailureMessage(
                $"{typeId} must be Critter category").IsTrue();
            AssertInt(data.BaseHealth).OverrideFailureMessage($"{typeId} HP").IsEqual(5);
            AssertInt(data.Defense).OverrideFailureMessage($"{typeId} defense").IsEqual(0);
            AssertInt(data.ContactDamage).OverrideFailureMessage($"{typeId} damage").IsEqual(0);
            AssertBool(data.IsFlying).OverrideFailureMessage($"{typeId} flying flag").IsEqual(info.Flies);
            AssertBool(ItemRegistry.Exists(info.ItemId)).OverrideFailureMessage(
                $"missing catch item {info.ItemId} for {typeId}").IsTrue();
            string displayName = ModLoader.Content.Items[info.ItemId].DisplayName;
            AssertString(data.DisplayName).OverrideFailureMessage(
                $"{typeId} display name should match catch item").IsEqual(displayName);
            AssertString(BestiaryTracker.ResolveKey(typeId)).OverrideFailureMessage(
                $"{typeId} must resolve to a Bestiary key").IsEqual(typeId);
            AssertObject(LocalAssets.Image($"NPC_{info.Sheet}")).OverrideFailureMessage(
                $"missing vanilla Bestiary sheet NPC_{info.Sheet} for {typeId}").IsNotNull();
            string nameKey = $"NPCs.NPCName.{typeId}";
            string localized = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrWhiteSpace(localized) && localized != nameKey &&
                       !localized.Contains("{$", StringComparison.Ordinal)).OverrideFailureMessage(
                $"missing localized Bestiary name for {typeId}: {localized}").IsTrue();
        }
    }
}
