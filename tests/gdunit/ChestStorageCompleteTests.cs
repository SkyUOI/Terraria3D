using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// CHEST-STORAGE-COMPLETE: every vanilla storage-chest drop has a closed/ajar/open placed
/// model (including SkywareChest, LihzahrdChest, Chest and the GoldenChest "Golden" alias),
/// and the two hidden 1.4.6.2 trap duplicate IDs stay internal-only while retaining their
/// TextureCopyLoad icons for the vanilla icon audit.
/// </summary>
[TestSuite]
public partial class ChestStorageCompleteTests
{
    private static readonly string[] NewStorageChests =
    [
        "Chest", "GoldChest", "ShadowChest", "SkywareChest", "LihzahrdChest",
        "JungleChest", "CorruptionChest", "CrimsonChest", "GoldenChest",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void AllNineStorageChestModelsLoadWithThreeFrames()
    {
        foreach (string id in NewStorageChests)
        {
            string path = $"res://src/furniture/placed/{id}.res";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            var mesh = GD.Load<ArrayMesh>(path);
            AssertObject(mesh).OverrideFailureMessage($"{id} mesh failed to load").IsNotNull();
            AssertInt(mesh.GetSurfaceCount()).OverrideFailureMessage($"{id} surfaces").IsEqual(1);
            AssertBool(mesh.HasMeta("chest_ajar")).OverrideFailureMessage($"{id} missing chest_ajar").IsTrue();
            AssertBool(mesh.HasMeta("chest_open")).OverrideFailureMessage($"{id} missing chest_open").IsTrue();
            AssertBool(mesh.HasMeta("inventory_icon")).OverrideFailureMessage($"{id} missing inventory_icon").IsTrue();
            var ajar = mesh.GetMeta("chest_ajar").As<ArrayMesh>();
            var open = mesh.GetMeta("chest_open").As<ArrayMesh>();
            AssertObject(ajar).IsNotNull();
            AssertObject(open).IsNotNull();
            AssertBool(mesh != ajar && mesh != open && ajar != open)
                .OverrideFailureMessage($"{id} must have distinct closed/ajar/open meshes").IsTrue();
            AssertInt(mesh.GetMeta("inventory_icon").As<Texture2D>().GetWidth()).IsGreater(0);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StorageItemsAndGoldenAliasRouteCorrectly()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        foreach (string id in NewStorageChests)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(PlacedChest.IsStorage(id)).OverrideFailureMessage($"{id} should be storage").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"{id} should register model").IsTrue();
        }
        AssertBool(PlacedChest.IsStorage("Golden")).OverrideFailureMessage("Golden key must resolve GoldenChest storage").IsTrue();
        AssertString(PlacedChest.StorageModelId("Golden")).IsEqual("GoldenChest");
        AssertString(PlacedChest.StorageModelId("SkywareChest")).IsEqual("SkywareChest");
        AssertString(PlacedChest.DropItemId("Golden")).IsEqual("GoldenChest");
        AssertString(PlacedChest.DropItemId("IceChest")).IsEqual("IceChest");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WorldStructureChestKeysResolveToVanillaStorageItems()
    {
        ModLoader.Initialize();
        var expected = new (string Key, string ItemId)[]
        {
            ("Surface1", "Chest"), ("Surface2", "Chest"), ("Surface3", "Chest"),
            ("Skyware", "SkywareChest"), ("Skyware2", "SkywareChest"), ("Skyware5", "SkywareChest"),
            ("Dungeon", "GoldChest"), ("DungeonPink", "PinkDungeonChest"), ("DungeonGreen", "GreenDungeonChest"),
            ("JungleTemple", "LihzahrdChest"), ("LihzahrdAltar", "LihzahrdChest"),
            ("Shadow", "ShadowChest"), ("Crimson", "CrimsonChest"), ("LivingTree", "LivingWoodChest"),
            ("Pyramid", "GoldChest"), ("UndergroundDesert", "DesertChest"),
            ("UndergroundDesertDeep", "DesertChest"),
            ("MushroomCave", "MushroomChest"), ("JungleIvyChest1", "IvyChest"),
            ("SpiderCave", "WebCoveredChest"),
            ("OceanWest", "WaterChest"), ("OceanEast", "WaterChest"), ("ShadowHell", "ShadowChest"),
            ("JungleTemple:1,0:JungleTemple", "LihzahrdChest"), ("Dungeon:2,-1:DungeonPink", "PinkDungeonChest"),
            ("GlowingMushroom:-1,3:MushroomCave", "MushroomChest"), ("SkyIsland:4,2:Skyware", "SkywareChest"),
        };
        foreach (var (key, itemId) in expected)
        {
            AssertBool(PlacedChest.IsStructureChestKey(key)).OverrideFailureMessage($"{key} should be a structure chest key").IsTrue();
            AssertBool(PlacedChest.IsStorageChestKey(key)).OverrideFailureMessage($"{key} should resolve to storage").IsTrue();
            AssertString(PlacedChest.StorageModelId(key)).OverrideFailureMessage($"{key} storage model").IsEqual(itemId);
            AssertString(PlacedChest.DropItemId(key)).OverrideFailureMessage($"{key} drop").IsEqual(itemId);
            AssertBool(ModLoader.Content.Items.ContainsKey(itemId))
                .OverrideFailureMessage($"{itemId} must be a registered item").IsTrue();
        }
        foreach (string itemId in NewStorageChests)
        {
            AssertBool(PlacedChest.IsStorage(itemId)).OverrideFailureMessage($"{itemId} must be a storage item").IsTrue();
            AssertBool(PlacedChest.IsStructureChestKey(itemId)).OverrideFailureMessage($"{itemId} must not be treated as a structure key").IsFalse();
        }
        // "LihzahrdAltar" is both a placeable station item and a temple chest style key.
        AssertBool(PlacedChest.IsStorage("LihzahrdAltar")).IsFalse();
        AssertBool(PlacedChest.IsStorageChestKey("LihzahrdAltar")).IsTrue();
        AssertString(PlacedChest.DropItemId("LihzahrdAltar")).IsEqual("LihzahrdChest");
        AssertString(PlacedChest.StorageModelId("JungleTemple:1,0:LihzahrdAltar")).IsEqual("LihzahrdChest");
        foreach (string removed in new[] { "Beehive", "MarbleCave", "GraniteCave" })
            AssertBool(PlacedChest.IsStructureChestKey(removed))
                .OverrideFailureMessage($"{removed} non-vanilla stand-in key must be removed").IsFalse();
        AssertBool(PlacedChest.IsStructureChestKey("JungleIvyChest1"))
            .OverrideFailureMessage("JungleIvyChest1 must resolve as storage structure key").IsTrue();
        AssertBool(PlacedChest.IsStorage("Fake_Chest")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HiddenFakeNewChestDuplicatesStayInternalWithAuditIcons()
    {
        ModLoader.Initialize();
        foreach (var (id, icon) in new[] { ("Fake_newchest1", "Item_3705"), ("Fake_newchest2", "Item_3706") })
        {
            AssertBool(VanillaInternalOnlyItems.IsInternalOnly(id))
                .OverrideFailureMessage($"{id} should be classified internal-only").IsTrue();
            AssertBool(ModLoader.Content.Items.ContainsKey(id))
                .OverrideFailureMessage($"{id} has no name/source and must stay unregistered").IsFalse();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} icon failed").IsNotNull();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} should map to {icon}")
                .IsSame(LocalAssets.Image(icon));
        }
    }
}
