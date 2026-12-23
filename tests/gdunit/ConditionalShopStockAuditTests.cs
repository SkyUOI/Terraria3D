using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CONDITIONAL-SHOP-SOURCES: verifies 72 remaining registered_stub items that are
/// conditional town-shop stock in NpcHappiness.Build*Stock (weather/time/hardmode/boss/biome/
/// bestiary/event branches). PartyGirlGrenade (restock-only circular condition, initial Party
/// Girl drop unimplemented) and GolfPainting1 (test-only golf score override) are deliberately
/// excluded. Banner/stock branch behavior is exercised by the existing town shop gdUnit suites;
/// this test locks registration, icons, localized names and buy prices.
/// </summary>
[TestSuite]
public partial class ConditionalShopStockAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        // Merchant / Arms Dealer / Dryad / Demolitionist
        ("EmptyBullet", 1432), ("Nail", 3108), ("QuadBarrelShotgun", 4703),
        ("AshGrassSeeds", 5214), ("HallowedSeeds", 369), ("MushroomGrassSeeds", 194),
        ("ExplosivePowder", 1347), ("FreezeBomb", 5542), ("LandMine", 937),
        ("BlueFlare", 1614), ("Flare", 931), ("GoldDust", 1348), ("Safe", 346),
        // BestiaryGirl / Clothier / Cyborg / PartyGirl / Truffle / WitchDoctor
        ("PaintingKaguya", 5635), ("SquirrelHook", 4759), ("TeleportationPylonVictory", 4951),
        ("TheWerewolf", 5253), ("VanityTreeSakuraSeed", 4871), ("VanityTreeYellowWillowSeed", 4907),
        ("BlueLunaticRobe", 2859), ("FlowerBoyHat", 3733), ("FuneralHat", 4704),
        ("MimeMask", 322), ("PartyBundleOfBalloonsAccessory", 3730), ("TragicUmbrella", 4707),
        ("UndertakerHat", 4685), ("VictorianGothHat", 4708), ("WhiteLunaticRobe", 2858),
        ("WhiteTuxedoPants", 1289), ("WhiteTuxedoShirt", 1288),
        ("ClusterRocketI", 4445), ("ClusterRocketII", 4446), ("Nanites", 1346),
        ("RocketII", 772), ("RocketIII", 773), ("RocketIV", 774),
        ("Autohammer", 1551), ("Hammush", 787), ("VialofVenom", 1339),
        // Pirate / Stylist / SkeletonMerchant / Steampunker / Wizard / Princess / DyeTrader
        ("BunnyCannon", 1337), ("PrettyMirror", 5577),
        ("Gradient", 3316), ("MagicString", 5540), ("SlapHand", 3258), ("YoYoGlove", 3334),
        ("Cog", 1344), ("StaticHook", 3623), ("DeadCellsKillingDeck", 5461),
        ("RoyalRomance", 5266), ("TeamDye", 1969),
        // Painter "Decor" second shop (biome/graveyard/blood moon/weather/sky)
        ("BloodyGoblet", 4728), ("ColdWatersintheWhiteLand", 1487), ("Daylight", 1490),
        ("DeadlandComesAlive", 1492), ("DoNotStepontheGrass", 1486), ("EvilPresence", 1493),
        ("FirstEncounter", 1481), ("GhostManifestation", 4726), ("Graveyard", 4725),
        ("HailtotheKing", 5257), ("LightlessChasms", 1488), ("Nevermore", 4723),
        ("PlaceAbovetheClouds", 1485), ("Purity", 5245), ("Reborn", 4724),
        ("SecretoftheSands", 1491), ("SkyGuardian", 1494), ("StillLife", 4729),
        ("TheLandofDeceivingLooks", 1489), ("Thunderbolt", 5251), ("WickedUndead", 4727),
        ("WinterAtVaringskollen", 5491),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void ConditionalTownShopStubItemsHaveVerifiedAssetsAndPrices()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(72);
        AssertInt(Batch.Select(b => b.Id).Distinct().Count()).IsEqual(72);
        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            AssertBool(Trade.BuyPrice(id) > 0).OverrideFailureMessage($"Shop item {id} has no buy price").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }
    }
}
