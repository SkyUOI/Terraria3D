using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// UI-ITEM-ICON-VANILLA-TEXTURE-AUDIT:
/// All 6,195 vanilla 1.4.6.2 item sprites are present under resources/images, with
/// TextureCopyLoad fake chests matching their copy targets. 6,162 items are registered
/// (6,195 ItemIDs - 28 deprecated - 6 cursor-only/hidden IDs + PlanterasBulb helper).
/// Restored sprites resolve directly from LocalAssets instead of falling back to model
/// metadata, and the WoodenHammer/Switch/Teleporter mappings point at Item 196/538/1263.
/// </summary>
[TestSuite]
public partial class ItemIconVanillaAuditTests
{
    private static readonly (string Id, int VanillaId)[] RestoredSprites =
    [
        ("AngelStatue", 52),
        ("ClayBlock", 133),
        ("DynastyWood", 2260),
        ("LifePreserver", 2442),
        ("ShipsWheel", 2443),
        ("CompassRose", 2444),
        ("WallAnchor", 2445),
        ("GoldfishTrophy", 2446),
        ("BunnyfishTrophy", 2447),
        ("SwordfishTrophy", 2448),
        ("SharkteethTrophy", 2449),
        ("TreasureMap", 2495),
        ("PillaginMePixels", 2497),
        ("MartianArmorDye", 2864),
        ("LivingFlameDye", 2869),
        ("LivingRainbowDye", 2870),
        ("ShadowDye", 2871),
        ("NegativeDye", 2872),
        ("LivingOceanDye", 2873),
        ("WispDye", 2878),
        ("PixieDye", 2879),
        ("ChlorophyteDye", 2883),
        ("UnicornWispDye", 2884),
        ("InfernalWispDye", 2885),
        ("PurpleOozeDye", 3025),
        ("ReflectiveSilverDye", 3026),
        ("ReflectiveGoldDye", 3027),
        ("BlueAcidDye", 3028),
        ("HadesDye", 3038),
        ("TwilightDye", 3039),
        ("AcidDye", 3040),
        ("MushroomDye", 3041),
        ("PhaseDye", 3042),
        ("ReflectiveDye", 3190),
        ("ShiftingSandsDye", 3533),
        ("MirageDye", 3534),
        ("ReflectiveCopperDye", 3553),
        ("ReflectiveObsidianDye", 3554),
        ("ReflectiveMetalDye", 3555),
        ("MidnightRainbowDye", 3556),
        ("RedAcidDye", 3560),
        ("GelDye", 3561),
        ("BurningHadesDye", 3597),
        ("GrimDye", 3598),
        ("ShadowflameHadesDye", 3600),
        ("OgreMask", 3847),
        ("GoblinMask", 3848),
        ("BambooBlock", 4564),
        ("Requiem", 5223),
        ("AMachineforTerrarians", 5227),
        ("NotSoLostInParadise", 5235),
        ("OcularResonance", 5236),
        ("WingsofEvil", 5237),
        ("Eyezorhead", 5239),
        ("Crustography", 5252),
        ("Fangs", 5256),
        ("WhatLurksBelow", 5259),
        ("ThisIsGettingOutOfHand", 5260),
        ("Buddies", 5261),
        ("MidnightSun", 5262),
        ("CouchGag", 5263),
        ("SilentFish", 5264),
        ("TheDuke", 5265),
    ];

    private static void Init()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        RequireItems();
    }

    private static void RequireItems()
    {
        AssertInt(ModLoader.Content.Items.Count).OverrideFailureMessage("Expected 6162 registered items after deprecated/internal exclusions").IsEqual(6162);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AllCanonicalItemSpritesExistAndRegisteredItemsResolveIcons()
    {
        Init();
        for (int id = 1; id <= 6195; id++)
        {
            string path = $"res://resources/images/Item_{id}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_0.png"))
            .OverrideFailureMessage("Item_0 is not a real item and should not be imported").IsFalse();

        foreach (string itemId in ModLoader.Content.Items.Keys)
        {
            var icon = ItemIcons.Icon(itemId);
            AssertObject(icon).OverrideFailureMessage($"ItemIcons.Icon returned null for {itemId}").IsNotNull();
            if (icon != null)
            {
                AssertInt(icon.GetWidth()).OverrideFailureMessage($"{itemId} icon width").IsGreater(0);
                AssertInt(icon.GetHeight()).OverrideFailureMessage($"{itemId} icon height").IsGreater(0);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CorrectedHammerSwitchAndTeleporterMappingsUseVanillaSprites()
    {
        Init();
        var items = ModLoader.Content.Items;
        foreach (var (id, vanillaId, width, height) in new[]
                 {
                     ("WoodenHammer", 196, 40, 40),
                     ("Switch", 538, 20, 20),
                     ("Teleporter", 1263, 32, 14),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            var expected = LocalAssets.Image($"Item_{vanillaId}");
            AssertObject(expected).OverrideFailureMessage($"Missing vanilla Item_{vanillaId}").IsNotNull();
            var icon = ItemIcons.Icon(id);
            AssertObject(icon).OverrideFailureMessage($"Missing icon for {id}").IsNotNull();
            if (icon == null || expected == null) continue;
            AssertObject(icon).OverrideFailureMessage($"{id} must use Item_{vanillaId}, not a stale mapping")
                .IsSame(expected);
            AssertInt(icon.GetWidth()).OverrideFailureMessage($"{id} icon width").IsEqual(width);
            AssertInt(icon.GetHeight()).OverrideFailureMessage($"{id} icon height").IsEqual(height);
        }

        // Existing owners of the formerly misused sprite IDs remain unchanged.
        AssertObject(ItemIcons.Icon("Trident")).IsSame(LocalAssets.Image("Item_277"));
        AssertObject(ItemIcons.Icon("ActiveStoneBlock")).IsSame(LocalAssets.Image("Item_511"));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RestoredSpritesResolveDirectlyFromRuntimeImages()
    {
        Init();
        AssertInt(RestoredSprites.Length).IsEqual(63);
        var items = ModLoader.Content.Items;
        foreach (var (id, vanillaId) in RestoredSprites)
        {
            // Deprecated/icon-only IDs (OgreMask, GoblinMask) stay unregistered but keep audit icons.
            if (!VanillaInternalOnlyItems.IsUnavailable(id))
                AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            string path = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing restored {path}").IsTrue();
            var expected = LocalAssets.Image($"Item_{vanillaId}");
            AssertObject(expected).OverrideFailureMessage($"Failed to load {path}").IsNotNull();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} must map directly to Item_{vanillaId}")
                .IsSame(expected);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AnimatedFramesAndTextureCopyLoadIconsMatchVanilla()
    {
        Init();
        // ApplePieSlice (4010, deprecated) ships as a 3-frame 32x66 sheet; UI shows frame 0 (32x22).
        AssertInt(LocalAssets.Image("Item_4010")!.GetHeight()).IsEqual(66);
        var pie = ItemIcons.Icon("ApplePieSlice");
        AssertObject(pie).OverrideFailureMessage("ApplePieSlice icon missing").IsNotNull();
        if (pie != null)
        {
            AssertInt(pie.GetWidth()).IsEqual(32);
            AssertInt(pie.GetHeight()).IsEqual(22);
        }
        AssertInt(ItemIcons.Icon("Ale")!.GetHeight())
            .OverrideFailureMessage("Ale vertical 3-frame crop regressed").IsEqual(20);

        // ItemID.TextureCopyLoad maps Fake_FeywoodChest (5708) to FeywoodChest (5697).
        var fakeSheet = LocalAssets.RawImage("Item_5708");
        var realSheet = LocalAssets.RawImage("Item_5697");
        AssertObject(fakeSheet).OverrideFailureMessage("Item_5708 source missing").IsNotNull();
        AssertObject(realSheet).OverrideFailureMessage("Item_5697 source missing").IsNotNull();
        if (fakeSheet != null && realSheet != null)
        {
            AssertBool(fakeSheet.GetData().SequenceEqual(realSheet.GetData()))
                .OverrideFailureMessage("Item_5708 must be a pixel copy of Item_5697").IsTrue();
        }
        AssertObject(ItemIcons.Icon("Fake_FeywoodChest")).IsSame(LocalAssets.Image("Item_5708"));
        AssertObject(ItemIcons.Icon("FeywoodChest")).IsSame(LocalAssets.Image("Item_5697"));

        // Every registered fake chest item resolves a non-empty icon.
        int fakeCount = 0;
        foreach (string id in ModLoader.Content.Items.Keys.Where(k => k.StartsWith("Fake_", StringComparison.Ordinal)))
        {
            fakeCount++;
            var icon = ItemIcons.Icon(id);
            AssertObject(icon).OverrideFailureMessage($"Fake chest {id} missing icon").IsNotNull();
            if (icon != null) AssertInt(icon.GetWidth()).OverrideFailureMessage($"{id} icon width").IsGreater(0);
        }
        AssertInt(fakeCount).OverrideFailureMessage("Fake chest registry count changed after excluding hidden duplicates").IsEqual(76);
    }
}
