using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// CHEST-STORAGE-COMPLETE: every vanilla storage-chest drop has a closed/ajar/open placed
/// model (including SkywareChest, LihzahrdChest, Chest and the GoldenChest "Golden" alias),
/// and the two hidden 1.4.8.5 trap duplicates register with TextureCopyLoad icons and the
/// Trapped Chest localization fallback.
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
    public void HiddenFakeNewChestDuplicatesRegisterWithVanillaFallback()
    {
        ModLoader.Initialize();
        string trappedName = TranslationServer.Translate("Items.ItemName.Fake_Chest").ToString();
        foreach (var (id, icon) in new[] { ("Fake_newchest1", "Item_3705"), ("Fake_newchest2", "Item_3706") })
        {
            AssertBool(ModLoader.Content.Items.ContainsKey(id)).OverrideFailureMessage($"Missing {id}").IsTrue();
            AssertBool(ModLoader.Content.Items.TryGetValue(id, out var item))
                .OverrideFailureMessage($"Missing {id} in content registry").IsTrue();
            AssertString(item!.DisplayName).IsEqual("Trapped Chest");
            AssertInt((int)item.Category).IsEqual((int)ItemCategory.Block);
            AssertInt(item.MaxStack).IsEqual(999);
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} icon failed").IsNotNull();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} should map to {icon}")
                .IsSame(LocalAssets.Image(icon));
            string key = $"Items.ItemName.{id}";
            string localized = TranslationServer.Translate(key).ToString();
            AssertString(localized).OverrideFailureMessage($"{id} missing localization").IsNotEqual(key);
            AssertString(localized).OverrideFailureMessage($"{id} should fall back to Trapped Chest").IsEqual(trappedName);
        }
    }
}
