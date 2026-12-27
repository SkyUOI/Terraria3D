using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SHIMMER-FISHING-SOURCES: verifies 9 remaining Shimmer direct-transform targets
/// and 3 catchable fish (ReaverShark/SawtoothShark/ThisIsCanonNow).
/// ScalyTruffle was later made catchable by ITEM-STUB-SCALYTRUFFLE-FISHING-OVERLAP
/// (ZoneSnow + Corruption/Crimson/Hallow biome overlap detection).
/// </summary>
[TestSuite]
public partial class ShimmerFishingSourceAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        // 9 Shimmer targets.
        ("Axearang", 5519), ("ClayBlock", -1), ("PharaohsRobe", 866),
        ("ShimmerArrow", 5348), ("BabyBirdStaff", 4281), ("ChlorophyteOre", 947),
        ("Cactus", 276), ("TeleportationPylonShimmer", 5653), ("TrueCopperShortsword", 5669),
        // 3 catchable fish.
        ("ReaverShark", 2341), ("SawtoothShark", 2342), ("ThisIsCanonNow", 5490),
    ];

    private static readonly (string Source, string Target)[] ShimmerSources =
    [
        ("AcornAxe", "Axearang"),
        ("Amethyst", "ClayBlock"),
        ("CopperOre", "ClayBlock"),
        ("FlyingCarpet", "PharaohsRobe"),
        ("WoodenArrow", "ShimmerArrow"),
        ("HellfireArrow", "ShimmerArrow"),
        ("LivingWoodWand", "BabyBirdStaff"),
        ("LunarOre", "ChlorophyteOre"),
        ("Pumpkin", "Cactus"),
        ("TeleportationPylonDesert", "TeleportationPylonShimmer"),
        ("TeleportationPylonHallow", "TeleportationPylonShimmer"),
        ("TeleportationPylonJungle", "TeleportationPylonShimmer"),
        ("TeleportationPylonPurity", "TeleportationPylonShimmer"),
        ("TeleportationPylonSnow", "TeleportationPylonShimmer"),
        ("TeleportationPylonUnderground", "TeleportationPylonShimmer"),
        ("TeleportationPylonVictory", "TeleportationPylonShimmer"),
        ("Zenith", "TrueCopperShortsword"),
    ];

    private static string Catch(FishingCatchContext context, int[] rolls)
    {
        var queue = new Queue<int>(rolls);
        int Next(int max)
        {
            if (max <= 1) return 0;
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        return FishingLoot.SelectCatch(context, Next) ?? string.Empty;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShimmerTargetsAndCatchableFishHaveVerifiedSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(12);
        AssertInt(ShimmerSources.Length).IsEqual(17);
        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            if (iconId >= 0)
            {
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                    .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            }
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        // 9 Shimmer targets from 17 obtainable source items.
        var shimmerTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (source, target) in ShimmerSources)
        {
            AssertBool(ShimmerTransforms.CanShimmer(source, 1, null))
                .OverrideFailureMessage($"Source {source} should be shimmerable").IsTrue();
            var resolution = ShimmerTransforms.Resolve(source, 1, null);
            AssertBool(resolution.Action == ShimmerAction.ChangeItem)
                .OverrideFailureMessage($"{source} shimmer action {resolution.Action} != ChangeItem").IsTrue();
            AssertString(resolution.NewItemId).OverrideFailureMessage($"Shimmer source {source} target").IsEqual(target);
            shimmerTargets.Add(target);
        }
        AssertInt(shimmerTargets.Count).IsEqual(9);
        foreach (string target in shimmerTargets)
            AssertBool(items.ContainsKey(target)).OverrideFailureMessage($"Shimmer target {target} not registered").IsTrue();

        // 3 catchable fish via FishingLoot.SelectCatch exact rules.
        var ocean = new FishingCatchContext(
            HardMode: false, InWater: true, InLava: false, InHoney: false, CanFishInLava: false,
            Crate: false, Common: false, Uncommon: false, Rare: false, VeryRare: true, Legendary: false,
            BloodMoon: false, DidNotUseCombatBook: true, DownedBoss3: false, Water1000: true,
            RolledCorruption: false, RolledCrimson: false, RolledJungle: false, RolledSnow: false,
            RolledDesert: false, ZoneHallow: false, ZoneSnow: false, ZoneDesert: false,
            ZoneBeach: true, Ocean: true, ZoneDungeon: false, GlowingMushrooms: false, HeightLevel: 1);
        AssertString(Catch(ocean, [4, 4, 9, 4, 0])).OverrideFailureMessage("Ocean veryrare roll 0 should catch ReaverShark").IsEqual("ReaverShark");
        AssertString(Catch(ocean, [4, 4, 9, 4, 1])).OverrideFailureMessage("Ocean veryrare roll 1 should catch SawtoothShark").IsEqual("SawtoothShark");

        var desert = new FishingCatchContext(
            HardMode: false, InWater: true, InLava: false, InHoney: false, CanFishInLava: false,
            Crate: false, Common: false, Uncommon: false, Rare: false, VeryRare: false, Legendary: true,
            BloodMoon: false, DidNotUseCombatBook: true, DownedBoss3: false, Water1000: false,
            RolledCorruption: false, RolledCrimson: false, RolledJungle: false, RolledSnow: false,
            RolledDesert: true, ZoneHallow: false, ZoneSnow: false, ZoneDesert: true,
            ZoneBeach: false, Ocean: false, ZoneDungeon: false, GlowingMushrooms: false, HeightLevel: 1);
        AssertString(Catch(desert, [4, 4, 9, 4, 0])).OverrideFailureMessage("Desert legendary roll 0 should catch ThisIsCanonNow").IsEqual("ThisIsCanonNow");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RemixDropsCatchTenQuestFishOnlyInRemixWorld()
    {
        string[] expectedFish =
        [
            "Harpyfish", "FallenStarfish", "TheFishofCthulu", "Bunnyfish", "DynamiteFish",
            "ZombieFish", "Bonefish", "Batfish", "Jewelfish", "Spiderfish",
        ];
        AssertInt(FishingLoot.RemixQuestFish.Length).IsEqual(10);
        AssertInt(expectedFish.Length).IsEqual(10);
        for (int i = 0; i < expectedFish.Length; i++)
            AssertString(FishingLoot.RemixQuestFish[i]).IsEqual(expectedFish[i]);

        FishingCatchContext Make(string fish, bool remix) => new(
            HardMode: false, InWater: true, InLava: false, InHoney: false, CanFishInLava: false,
            Crate: false, Common: false, Uncommon: true, Rare: false, VeryRare: false, Legendary: false,
            BloodMoon: false, DidNotUseCombatBook: true, DownedBoss3: false, Water1000: false,
            RolledCorruption: false, RolledCrimson: false, RolledJungle: false, RolledSnow: false,
            RolledDesert: false, ZoneHallow: false, ZoneSnow: false, ZoneDesert: false,
            ZoneBeach: false, Ocean: false, ZoneDungeon: false, GlowingMushrooms: false,
            HeightLevel: 0, QuestFish: fish, Junk: false, Remix: remix);

        foreach (string fish in expectedFish)
        {
            AssertString(Catch(Make(fish, remix: true), []))
                .OverrideFailureMessage($"Remix world Uncommon quest {fish} must catch via RemixDrops at any height")
                .IsEqual(fish);
            string normalCatch = Catch(Make(fish, remix: false), []);
            if (fish is "Harpyfish" or "FallenStarfish" or "TheFishofCthulu")
                AssertString(normalCatch).OverrideFailureMessage($"Normal world HeightLevel 0 FloatingIsland quest {fish}").IsEqual(fish);
            else
                AssertString(normalCatch)
                    .OverrideFailureMessage($"Normal world Uncommon quest {fish} must not use RemixDrops at HeightLevel 0")
                    .IsNotEqual(fish);
        }
    }
}
