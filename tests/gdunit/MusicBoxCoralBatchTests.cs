using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-MUSICBOX-CORAL batch: 95 recordable music-box stubs, MusicBoxSilence via
/// vanilla Shimmer transform, and Coral via natural ocean seabed harvesting.
/// </summary>
[TestSuite]
public partial class MusicBoxCoralBatchTests
{
    private static readonly (string Id, int VanillaItemId)[] Batch =
    [
        ("Coral", 275),
        ("MusicBoxOverworldDay", 562),
        ("MusicBoxEerie", 563),
        ("MusicBoxNight", 564),
        ("MusicBoxUnderground", 566),
        ("MusicBoxBoss1", 567),
        ("MusicBoxJungle", 568),
        ("MusicBoxCorruption", 569),
        ("MusicBoxUndergroundCorruption", 570),
        ("MusicBoxTheHallow", 571),
        ("MusicBoxBoss2", 572),
        ("MusicBoxUndergroundHallow", 573),
        ("MusicBoxBoss3", 574),
        ("MusicBoxSnow", 1596),
        ("MusicBoxSpace", 1597),
        ("MusicBoxCrimson", 1598),
        ("MusicBoxBoss4", 1599),
        ("MusicBoxAltOverworldDay", 1600),
        ("MusicBoxRain", 1601),
        ("MusicBoxIce", 1602),
        ("MusicBoxDesert", 1603),
        ("MusicBoxOcean", 1604),
        ("MusicBoxDungeon", 1605),
        ("MusicBoxPlantera", 1606),
        ("MusicBoxBoss5", 1607),
        ("MusicBoxTemple", 1608),
        ("MusicBoxEclipse", 1609),
        ("MusicBoxMushrooms", 1610),
        ("MusicBoxPumpkinMoon", 1963),
        ("MusicBoxAltUnderground", 1964),
        ("MusicBoxFrostMoon", 1965),
        ("MusicBoxUndergroundCrimson", 2742),
        ("MusicBoxLunarBoss", 3044),
        ("MusicBoxMartians", 3235),
        ("MusicBoxPirates", 3236),
        ("MusicBoxHell", 3237),
        ("MusicBoxTowers", 3370),
        ("MusicBoxGoblins", 3371),
        ("MusicBoxSandstorm", 3796),
        ("MusicBoxDD2", 3869),
        ("MusicBoxOceanAlt", 4077),
        ("MusicBoxSlimeRain", 4078),
        ("MusicBoxSpaceAlt", 4079),
        ("MusicBoxTownDay", 4080),
        ("MusicBoxTownNight", 4081),
        ("MusicBoxWindyDay", 4082),
        ("MusicBoxStorm", 4357),
        ("MusicBoxGraveyard", 4358),
        ("MusicBoxUndergroundJungle", 4421),
        ("MusicBoxJungleNight", 4606),
        ("MusicBoxQueenSlime", 4979),
        ("MusicBoxEmpressOfLight", 4985),
        ("MusicBoxDukeFishron", 4990),
        ("MusicBoxMorningRain", 4991),
        ("MusicBoxUndergroundDesert", 5006),
        ("MusicBoxOWRain", 5014),
        ("MusicBoxOWDay", 5015),
        ("MusicBoxOWNight", 5016),
        ("MusicBoxOWUnderground", 5017),
        ("MusicBoxOWDesert", 5018),
        ("MusicBoxOWOcean", 5019),
        ("MusicBoxOWMushroom", 5020),
        ("MusicBoxOWDungeon", 5021),
        ("MusicBoxOWSpace", 5022),
        ("MusicBoxOWUnderworld", 5023),
        ("MusicBoxOWSnow", 5024),
        ("MusicBoxOWCorruption", 5025),
        ("MusicBoxOWUndergroundCorruption", 5026),
        ("MusicBoxOWCrimson", 5027),
        ("MusicBoxOWUndergroundCrimson", 5028),
        ("MusicBoxOWUndergroundSnow", 5029),
        ("MusicBoxOWUndergroundHallow", 5030),
        ("MusicBoxOWBloodMoon", 5031),
        ("MusicBoxOWBoss2", 5032),
        ("MusicBoxOWBoss1", 5033),
        ("MusicBoxOWInvasion", 5034),
        ("MusicBoxOWTowers", 5035),
        ("MusicBoxOWMoonLord", 5036),
        ("MusicBoxOWPlantera", 5037),
        ("MusicBoxOWJungle", 5038),
        ("MusicBoxOWWallOfFlesh", 5039),
        ("MusicBoxOWHallow", 5040),
        ("MusicBoxCredits", 5044),
        ("MusicBoxDeerclops", 5112),
        ("MusicBoxShimmer", 5362),
        ("MusicBoxQueenBee", 5538),
        ("MusicBoxTwins", 5539),
        ("MusicBoxKingSlime", 5578),
        ("MusicBoxQueenBeeAlt", 5579),
        ("MusicBoxLunaticCultist", 5580),
        ("MusicBoxSkeletronPrime", 5581),
        ("MusicBoxDestroyer", 5582),
        ("MusicBoxEaterOfWorlds", 5637),
        ("MusicBoxTorchGodAlt", 5639),
        ("MusicBoxSkeletron", 6144),
        ("MusicBoxRainbowBoulder", 6145),
        ("MusicBoxSilence", 6146),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void MusicBoxAndCoralAcquisitionDataMatchesVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);

        AssertInt(Batch.Length).IsEqual(97);
        foreach (var (id, vanillaId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            if (!items.TryGetValue(id, out var type)) continue;
            bool musicBox = id.StartsWith("MusicBox", StringComparison.Ordinal);
            AssertBool(type.Category == (musicBox ? ItemCategory.Accessory : ItemCategory.Block))
                .OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(type.MaxStack).OverrideFailureMessage($"{id} max stack")
                .IsEqual(musicBox ? 1 : 9999);

            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized name {nameKey}").IsNotEqual(nameKey);
            string iconPath = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(iconPath))
                .OverrideFailureMessage($"Missing icon resource {iconPath}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"ItemIcons.Icon null for {id}").IsNotNull();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing placed model for {id}").IsTrue();
            AssertObject(PlacedHouseItem.MeshFor(id)).OverrideFailureMessage($"Mesh load failed for {id}").IsNotNull();
        }

        // Vanilla Player.cs recording map: 102 cue mappings, 100 unique recordable music boxes.
        AssertInt(MusicBoxRecording.CueItemMap.Count).IsEqual(102);
        var recordableItems = MusicBoxRecording.CueItemMap
            .Where(kv => MusicBoxRecording.CanBeRecorded(kv.Key))
            .Select(kv => kv.Value)
            .Distinct()
            .ToList();
        AssertInt(recordableItems.Count).IsEqual(100);
        AssertString(MusicBoxRecording.ItemForCue(1)).IsEqual("MusicBoxOverworldDay");
        AssertString(MusicBoxRecording.ItemForCue(6)).IsEqual("MusicBoxTitle");
        AssertString(MusicBoxRecording.ItemForCue(30)).IsEqual("MusicBoxPumpkinMoon");
        AssertString(MusicBoxRecording.ItemForCue(62)).IsEqual("MusicBoxOWRain");
        AssertString(MusicBoxRecording.ItemForCue(103)).IsEqual("MusicBoxRainbowBoulder");
        AssertString(MusicBoxRecording.ItemForCue(104)).IsEqual("MusicBoxSkeletron");
        foreach (int ignoredCue in new[] { 0, 28, 45, 50, 102, 105 })
            AssertBool(MusicBoxRecording.ItemForCue(ignoredCue) == null)
                .OverrideFailureMessage($"Cue {ignoredCue} must not record").IsTrue();
        AssertInt(MusicBoxRecording.CueForItem("MusicBoxPumpkinMoon")).IsEqual(30);
        AssertInt(MusicBoxRecording.CueForItem("MusicBoxSilence")).IsEqual(0);
        AssertInt(MusicBoxRecording.CueForItem("Coral")).IsEqual(0);
        foreach (string id in recordableItems)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing recorded box {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing recorded box icon {id}").IsNotNull();
        }
        var batchIds = Batch.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        var recordableStubBoxes = recordableItems.Where(id => batchIds.Contains(id) && id != "MusicBoxTorchGod").ToList();
        AssertInt(recordableStubBoxes.Count).IsEqual(95);

        // Music box sound asset.
        AssertBool(ResourceLoader.Exists("res://resources/sounds/Item_166.wav"))
            .OverrideFailureMessage("Missing vanilla Item_166.wav recording sound").IsTrue();

        // Vanilla Shimmer transforms now include the generated placed-model items.
        AssertString(ShimmerTransforms.GetDirectTarget("MusicBox", null)).IsEqual("MusicBoxSilence");
        AssertBool(ShimmerTransforms.CanShimmer("MusicBox", 1, null)).IsTrue();
        var shimmer = ShimmerTransforms.Resolve("MusicBox", 1, null);
        AssertBool(shimmer.Action == ShimmerAction.ChangeItem).IsTrue();
        AssertString(shimmer.NewItemId).IsEqual("MusicBoxSilence");
        AssertString(ShimmerTransforms.GetDirectTarget("AngelStatue", null)).IsEqual("ShimmerMonolith");

        // Ocean coral sites: deterministic, unique, submerged and in both ocean strips.
        var sites = OceanCoralSites.Build();
        AssertInt(sites.Count).IsEqual(OceanCoralSites.TotalSites);
        AssertInt(sites.Count).IsEqual(48);
        AssertInt(sites.Select(site => site.VoxelPos).Distinct().Count()).IsEqual(sites.Count);
        AssertBool(sites.Any(site => site.VoxelPos.X < 0)).IsTrue();
        AssertBool(sites.Any(site => site.VoxelPos.X > 0)).IsTrue();
        foreach (var site in sites)
        {
            AssertInt(Math.Abs(site.VoxelPos.X) > WorldPlan.OceanWaterStartX ? 1 : 0)
                .OverrideFailureMessage($"Coral site x not in ocean: {site.VoxelPos}").IsEqual(1);
            AssertInt(site.VoxelPos.Y < WorldPlan.OceanWaterLevelY ? 1 : 0)
                .OverrideFailureMessage($"Coral site not submerged: {site.VoxelPos}").IsEqual(1);
        }
    }
}
