using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WEATHER-VANILLA-PARITY-ROUND3: windy-day LadyBug/GoldLadyBug (NPC 604/605)
/// metadata, sprite/model/Bestiary registration, and !TooWindyForButterflies
/// wind gating for Firefly/LightningBug matching vanilla NPC.SpawnAnNPC.
/// </summary>
[TestSuite]
public partial class WeatherCritterParityTests
{
    private static void Init()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WindyDayLadyBugCatalogMetadataSpritesAndBestiaryMatchVanilla()
    {
        Init();
        // Windy pool stays separate so the pinned 42-entry calm critter catalog is unchanged.
        AssertInt(CritterCatalog.All.Length).IsEqual(42);
        AssertFloat(CritterCatalog.TooWindyForButterfliesThreshold).IsEqual(0.4f);

        AssertBool(CritterCatalog.TryGetByType("LadyBug", out var ladyBug))
            .OverrideFailureMessage("Missing windy-day LadyBug catalog entry").IsTrue();
        AssertString(ladyBug.ItemId).IsEqual("LadyBug");
        AssertInt(ladyBug.Sheet).IsEqual(604);
        AssertInt(ladyBug.Frames).IsEqual(8);
        AssertInt(ladyBug.WidthPx).IsEqual(26);
        AssertInt(ladyBug.HeightPx).IsEqual(20);
        AssertBool(ladyBug.Flies).OverrideFailureMessage("LadyBug noGravity/AI_115 floats").IsTrue();
        AssertBool(ladyBug.DayOnly).IsTrue();
        AssertBool(ladyBug.Catchable).IsTrue();
        AssertBool(ladyBug.Biomes.Contains("Forest")).IsTrue();
        AssertBool(ladyBug.Biomes.Contains("Hallow")).IsTrue();

        AssertBool(CritterCatalog.TryGetByType("GoldLadyBug", out var goldLadyBug))
            .OverrideFailureMessage("Missing windy-day GoldLadyBug catalog entry").IsTrue();
        AssertString(goldLadyBug.ItemId).IsEqual("GoldLadyBug");
        AssertInt(goldLadyBug.Sheet).IsEqual(605);
        AssertInt(goldLadyBug.Frames).IsEqual(8);
        AssertInt(goldLadyBug.WidthPx).IsEqual(26);
        AssertInt(goldLadyBug.HeightPx).IsEqual(20);
        AssertBool(goldLadyBug.DayOnly).IsTrue();

        AssertBool(CritterCatalog.TryGetByItem("LadyBug", out var byLadyBugItem) &&
            byLadyBugItem.TypeId == "LadyBug").IsTrue();
        AssertBool(CritterCatalog.TryGetByItem("GoldLadyBug", out var byGoldItem) &&
            byGoldItem.TypeId == "GoldLadyBug").IsTrue();

        // Vanilla NPC_604/605 sheets are 26x160 (8 frames of 26x20).
        foreach (int sheet in new[] { 604, 605 })
        {
            var texture = LocalAssets.Image($"NPC_{sheet}");
            AssertObject(texture).OverrideFailureMessage($"Missing NPC_{sheet}.png").IsNotNull();
            if (texture != null)
            {
                AssertInt(texture.GetWidth()).IsEqual(26);
                AssertInt(texture.GetHeight()).IsEqual(160);
                AssertInt(texture.GetHeight() % 8).IsEqual(0);
            }
        }
        AssertBool(ResourceLoader.Exists("res://src/entities/critters/models/LadyBug.scn")).IsTrue();
        AssertBool(ResourceLoader.Exists("res://src/entities/critters/models/GoldLadyBug.scn")).IsTrue();

        foreach (var (typeId, sheet) in new[] { ("LadyBug", 604), ("GoldLadyBug", 605) })
        {
            AssertBool(ModLoader.Content.Entities.TryGetValue(typeId, out var entity))
                .OverrideFailureMessage($"Missing Bestiary EntityType {typeId}").IsTrue();
            if (entity != null)
            {
                AssertBool(entity.Category == EntityCategory.Critter).IsTrue();
                AssertInt(entity.BaseHealth).IsEqual(5);
                AssertInt(entity.Defense).IsEqual(0);
                AssertInt(entity.ContactDamage).IsEqual(0);
                AssertBool(entity.SpawnBiomes.Contains("Forest")).IsTrue();
                AssertBool(entity.SpawnBiomes.Contains("Hallow")).IsTrue();
            }
            string nameKey = $"NPCs.NPCName.{typeId}";
            string localized = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrWhiteSpace(localized) && localized != nameKey &&
                !localized.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized Bestiary name for {typeId}").IsTrue();
            AssertInt(sheet).IsGreater(0);
        }

        // Windy critters are spawned by the special Slice branch, not the generic calm pool.
        var generic = CritterCatalog.PickNext("Forest", false, DepthLayer.Surface, _ => 0,
            requiredType: "LadyBug", windAbs: 0.8f);
        AssertBool(generic.HasValue)
            .OverrideFailureMessage("LadyBug must not appear in generic calm-weather pool").IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CalmDayButterflyGoldButterflyAndStinkbugMatchVanilla()
    {
        Init();
        AssertInt(CritterCatalog.All.Length).IsEqual(42);

        var expected = new (string TypeId, string ItemId, int Sheet, int Frames, int SheetFrames,
            string SpriteSheet, int Width, int Height)[]
        {
            ("Butterfly", "MonarchButterfly", 356, 3, 24, "", 24, 24),
            ("GoldButterfly", "GoldButterfly", 444, 3, 0, "", 24, 24),
            ("Stinkbug", "Stinkbug", 669, 8, 0, "", 26, 20),
        };
        foreach (var e in expected)
        {
            AssertBool(CritterCatalog.TryGetByType(e.TypeId, out var info))
                .OverrideFailureMessage($"Missing calm-day {e.TypeId} catalog entry").IsTrue();
            AssertString(info.ItemId).OverrideFailureMessage($"{e.TypeId} catch item").IsEqual(e.ItemId);
            AssertInt(info.Sheet).OverrideFailureMessage($"{e.TypeId} sheet").IsEqual(e.Sheet);
            AssertInt(info.Frames).OverrideFailureMessage($"{e.TypeId} frames").IsEqual(e.Frames);
            AssertInt(info.SheetFrames).OverrideFailureMessage($"{e.TypeId} sheet frames").IsEqual(e.SheetFrames);
            AssertString(info.SpriteSheet).OverrideFailureMessage($"{e.TypeId} sprite sheet").IsEqual(e.SpriteSheet);
            AssertInt(info.WidthPx).OverrideFailureMessage($"{e.TypeId} width").IsEqual(e.Width);
            AssertInt(info.HeightPx).OverrideFailureMessage($"{e.TypeId} height").IsEqual(e.Height);
            AssertBool(info.Flies).OverrideFailureMessage($"{e.TypeId} flies").IsTrue();
            AssertBool(info.DayOnly).OverrideFailureMessage($"{e.TypeId} day only").IsTrue();
            AssertBool(info.Catchable).OverrideFailureMessage($"{e.TypeId} catchable").IsTrue();
            AssertBool(info.Biomes.Contains("Forest") && info.Biomes.Contains("Hallow")).IsTrue();
            AssertBool(CritterCatalog.TryGetByItem(e.ItemId, out var byItem) &&
                byItem.TypeId == e.TypeId).OverrideFailureMessage(
                $"{e.TypeId} item {e.ItemId} must map back to critter").IsTrue();

            string spriteName = string.IsNullOrEmpty(e.SpriteSheet) ? $"NPC_{e.Sheet}" : e.SpriteSheet;
            var texture = LocalAssets.Image(spriteName);
            AssertObject(texture).OverrideFailureMessage($"Missing {spriteName}.png").IsNotNull();
            if (texture != null)
            {
                int sheetFrames = e.SheetFrames > 0 ? e.SheetFrames : e.Frames;
                AssertInt(texture.GetHeight() % sheetFrames).OverrideFailureMessage(
                    $"{spriteName} height not divisible by {sheetFrames} frames").IsEqual(0);
                AssertInt(texture.GetHeight() / sheetFrames).OverrideFailureMessage(
                    $"{spriteName} frame height").IsEqual(e.Height);
            }
            AssertBool(ResourceLoader.Exists($"res://src/entities/critters/models/{e.TypeId}.scn"))
                .OverrideFailureMessage($"Missing {e.TypeId}.scn model").IsTrue();

            AssertBool(ModLoader.Content.Entities.TryGetValue(e.TypeId, out var entity))
                .OverrideFailureMessage($"Missing Bestiary EntityType {e.TypeId}").IsTrue();
            if (entity != null)
            {
                AssertBool(entity.Category == EntityCategory.Critter).IsTrue();
                AssertInt(entity.BaseHealth).IsEqual(5);
                AssertInt(entity.Defense).IsEqual(0);
                AssertInt(entity.ContactDamage).IsEqual(0);
                AssertBool(entity.SpawnBiomes.Contains("Forest")).IsTrue();
                AssertBool(entity.SpawnBiomes.Contains("Hallow")).IsTrue();
            }
            string nameKey = $"NPCs.NPCName.{e.TypeId}";
            string localized = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrWhiteSpace(localized) && localized != nameKey &&
                !localized.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized Bestiary name for {e.TypeId}").IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ButterflyEightStylesCatchItemsAndAi065DistributionMatchVanilla()
    {
        Init();
        string[] expectedItems =
        [
            "MonarchButterfly", "PurpleEmperorButterfly", "RedAdmiralButterfly", "UlyssesButterfly",
            "SulphurButterfly", "TreeNymphButterfly", "ZebraSwallowtailButterfly", "JuliaButterfly",
        ];
        AssertInt(CritterCatalog.ButterflyCatchItems.Length).IsEqual(8);
        for (int style = 1; style <= 8; style++)
        {
            string item = CritterCatalog.ButterflyCatchItemForStyle(style);
            AssertString(item).OverrideFailureMessage($"style {style} catch item").IsEqual(expectedItems[style - 1]);
            AssertBool(CritterCatalog.TryGetByItem(item, out var byItem) && byItem.TypeId == "Butterfly")
                .OverrideFailureMessage($"Butterfly item {item} must map to Butterfly").IsTrue();
            AssertBool(CritterCatalog.TryGetByType("Butterfly", out var info) && info.Catchable)
                .IsTrue();
        }
        // Vanilla AI_065 inline ternary distribution across Main.rand.Next(100):
        // styles 1..8 -> 25,2,6,15,22,1,19,10 percent.
        int[] counts = new int[9];
        for (int roll = 0; roll < 100; roll++) counts[CritterCatalog.ButterflyStyleForRoll(roll)]++;
        int[] expectedCounts = [0, 25, 2, 6, 15, 22, 1, 19, 10];
        for (int style = 1; style <= 8; style++)
            AssertInt(counts[style]).OverrideFailureMessage($"style {style} roll count")
                .IsEqual(expectedCounts[style]);
        AssertBool(ResourceLoader.Exists("res://src/entities/critters/models/Butterfly.scn")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FireflyAndLightningBugRequireNotTooWindyForButterflies()
    {
        Init();
        var calmFirefly = CritterCatalog.PickNext("Forest", true, DepthLayer.Surface, _ => 0,
            requiredType: "Firefly", windAbs: 0.39f);
        AssertBool(calmFirefly.HasValue && calmFirefly.Value.TypeId == "Firefly")
            .OverrideFailureMessage("Firefly should spawn below the 0.4 wind threshold").IsTrue();
        var windyFirefly = CritterCatalog.PickNext("Forest", true, DepthLayer.Surface, _ => 0,
            requiredType: "Firefly", windAbs: 0.4f);
        AssertBool(windyFirefly.HasValue)
            .OverrideFailureMessage("Firefly must be gated at windTarget abs >= 0.4").IsFalse();

        var calmLightningBug = CritterCatalog.PickNext("Hallow", true, DepthLayer.Surface, _ => 0,
            requiredType: "LightningBug", windAbs: 0.2f);
        AssertBool(calmLightningBug.HasValue && calmLightningBug.Value.TypeId == "LightningBug").IsTrue();
        var windyLightningBug = CritterCatalog.PickNext("Hallow", true, DepthLayer.Surface, _ => 0,
            requiredType: "LightningBug", windAbs: 0.6f);
        AssertBool(windyLightningBug.HasValue).IsFalse();

        // SpawnManager handles fireflies via the fireFlyFriendly/multiple branch;
        // the generic pool excludes them to avoid duplicate spawns.
        var excludedFirefly = CritterCatalog.PickNext("Forest", true, DepthLayer.Surface, _ => 0,
            requiredType: "Firefly", windAbs: 0.2f, excludeFireFlies: true);
        AssertBool(excludedFirefly.HasValue).OverrideFailureMessage(
            "Generic pool must exclude Firefly when night branch handles it").IsFalse();
        var excludedLightning = CritterCatalog.PickNext("Hallow", true, DepthLayer.Surface, _ => 0,
            requiredType: "LightningBug", windAbs: 0.2f, excludeFireFlies: true);
        AssertBool(excludedLightning.HasValue).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DragonfliesRequireRainDayAndNotTooWindy()
    {
        Init();
        string[] dragonflies =
        [
            "BlackDragonfly", "BlueDragonfly", "GreenDragonfly", "OrangeDragonfly",
            "RedDragonfly", "YellowDragonfly", "GoldDragonfly",
        ];
        foreach (string typeId in dragonflies)
        {
            AssertBool(CritterCatalog.TryGetByType(typeId, out var info) && info.RainOnly &&
                info.DayOnly && Math.Abs(info.MaxWindAbs - 0.4f) < 0.0001f)
                .OverrideFailureMessage($"{typeId} must be rain-only daytime wind<0.4").IsTrue();
            var dry = CritterCatalog.PickNext("Forest", false, DepthLayer.Surface, _ => 0,
                requiredType: typeId, raining: false, windAbs: 0.1f);
            AssertBool(dry.HasValue).OverrideFailureMessage(
                $"{typeId} must not spawn when dry").IsFalse();
            var rainyWindy = CritterCatalog.PickNext("Forest", false, DepthLayer.Surface, _ => 0,
                requiredType: typeId, raining: true, windAbs: 0.4f);
            AssertBool(rainyWindy.HasValue).OverrideFailureMessage(
                $"{typeId} must be gated at windTarget abs >= 0.4").IsFalse();
            var calmRain = CritterCatalog.PickNext("Forest", false, DepthLayer.Surface, _ => 0,
                requiredType: typeId, raining: true, windAbs: 0.39f);
            AssertBool(calmRain.HasValue && calmRain.Value.TypeId == typeId)
                .OverrideFailureMessage($"{typeId} should spawn on a calm rainy day").IsTrue();
        }
    }
}
