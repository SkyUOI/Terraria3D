using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CLASSIC-RANGED-SOURCES: verifies classic/ranged/magic weapon stub items
/// already wired to town shop stock, ShimmerTransformTable (SlimeGun -> ShimmerGun),
/// and VanillaLootTables enemy drops.
/// </summary>
[TestSuite]
public partial class ClassicRangedSourceAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        ("ConfettiGun", 1000), ("FireworksLauncher", 3546), ("FlintlockPistol", 95),
        ("Minishark", 98), ("ProximityMineLauncher", 760), ("Shotgun", 534),
        ("ThrowingKnife", 279), ("Grenade", 168), ("Shuriken", 42),
        ("SpelunkerGlowstick", 3002), ("Blowgun", 986), ("IllegalGunParts", 324),
        ("ShimmerGun", 5495), ("NimbusRod", 1244), ("Uzi", 1265), ("Bananarang", 1324),
        ("Marrow", 682), ("UnholyTrident", 683), ("SoulDrain", 3006),
        ("CrystalVileShard", 3051), ("InfernoFork", 1445),
    ];

    private static readonly (string Entity, string ItemId)[] DropExpectations =
    [
        ("AngryNimbus", "NimbusRod"), ("AngryTrapper", "Uzi"), ("Clown", "Bananarang"),
        ("SkeletonArcher", "Marrow"), ("RedDevil", "UnholyTrident"),
        ("BigMimicCrimson", "SoulDrain"), ("BigMimicHallow", "CrystalVileShard"),
        ("DiabolistRed", "InfernoFork"), ("DiabolistWhite", "InfernoFork"),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void ClassicRangedWeaponsHaveShopDropAndShimmerSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(21);
        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        // Default daytime shop stock (no Main conditions needed).
        var merchant = TownNpcSystem.BuildMerchantStock(null);
        var arms = TownNpcSystem.BuildArmsDealerStock(null);
        var demo = TownNpcSystem.BuildDemolitionistStock(null);
        var partyGirl = TownNpcSystem.BuildPartyGirlStock(null);
        var skeleton = TownNpcSystem.BuildSkeletonMerchantStock(null);
        var witchDoctor = TownNpcSystem.BuildWitchDoctorStock(null);
        AssertBool(merchant.Contains("Shuriken")).OverrideFailureMessage("Merchant should stock Shuriken").IsTrue();
        AssertBool(arms.Contains("FlintlockPistol")).OverrideFailureMessage("ArmsDealer should stock FlintlockPistol").IsTrue();
        AssertBool(arms.Contains("Minishark")).OverrideFailureMessage("ArmsDealer should stock Minishark").IsTrue();
        AssertBool(demo.Contains("Grenade")).OverrideFailureMessage("Demolitionist should stock Grenade").IsTrue();
        AssertBool(partyGirl.Contains("ConfettiGun")).OverrideFailureMessage("PartyGirl should stock ConfettiGun").IsTrue();
        AssertBool(skeleton.Contains("SpelunkerGlowstick")).OverrideFailureMessage("SkeletonMerchant should stock SpelunkerGlowstick").IsTrue();
        AssertBool(witchDoctor.Contains("Blowgun")).OverrideFailureMessage("WitchDoctor should stock Blowgun").IsTrue();

        // Conditional shop stock (night/hardmode/Golem/graveyard/blood moon conditions):
        // branches are asserted by existing test_vanilla_shops.gd and
        // test_town_golfer_cyborg_partygirl.gd regressions; verify their prices exist here.
        foreach (string id in new[]
                 {
                     "ConfettiGun", "FireworksLauncher", "FlintlockPistol", "Minishark",
                     "ProximityMineLauncher", "Shotgun", "ThrowingKnife", "Grenade",
                     "Shuriken", "SpelunkerGlowstick", "Blowgun", "IllegalGunParts",
                 })
        {
            AssertBool(Trade.BuyPrice(id) > 0).OverrideFailureMessage($"Shop item {id} has no buy price").IsTrue();
        }

        // Shimmer: vanilla ItemID.Sets.ShimmerTransformToItem SlimeGun -> ShimmerGun.
        AssertBool(recipes.Any(r => r.ResultItemId == "ShimmerGun"))
            .OverrideFailureMessage("ShimmerGun must not be a crafting recipe product").IsFalse();
        AssertString(ShimmerTransforms.GetDirectTarget("SlimeGun", null))
            .OverrideFailureMessage("SlimeGun should Shimmer-transform into ShimmerGun").IsEqual("ShimmerGun");
        AssertBool(ShimmerTransforms.CanShimmer("SlimeGun", 1, null))
            .OverrideFailureMessage("SlimeGun should be shimmerable").IsTrue();
        var shimmer = ShimmerTransforms.Resolve("SlimeGun", 1, null);
        AssertBool(shimmer.Action == ShimmerAction.ChangeItem)
            .OverrideFailureMessage("SlimeGun shimmer should change item").IsTrue();
        AssertString(shimmer.NewItemId).IsEqual("ShimmerGun");

        // Enemy drops from VanillaLootTables.
        var tables = ModLoader.Content.LootTables;
        foreach (var (entity, itemId) in DropExpectations)
        {
            AssertBool(tables.TryGetValue(entity, out var entries))
                .OverrideFailureMessage($"Missing loot table for {entity}").IsTrue();
            if (!tables.TryGetValue(entity, out entries)) continue;
            var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
            AssertObject(entry).OverrideFailureMessage($"{entity} missing drop {itemId}").IsNotNull();
            if (entry == null) continue;
            AssertBool(entry.DropChance > 0f).OverrideFailureMessage($"{entity} {itemId} chance invalid").IsTrue();
            AssertBool(entry.MinAmount >= 1 && entry.MaxAmount >= entry.MinAmount)
                .OverrideFailureMessage($"{entity} {itemId} amount range invalid").IsTrue();
        }
    }
}
