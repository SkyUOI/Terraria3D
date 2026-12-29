using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// FAKE-CHEST-TRAPS: every Fake_* chest model has the trapped metadata triple and is
/// recognized as a non-storage trap switch; hidden Fake_newchest1/2 IDs stay unregistered/inert.
/// </summary>
[TestSuite]
public partial class FakeChestTrapTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AllTrappedChestModelsHaveFramesAndAreNotStorage()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var trappedIds = new List<string>();
        foreach (string file in ResourceLoader.ListDirectory("res://src/furniture/placed/"))
        {
            if (!file.EndsWith(".res")) continue;
            string id = file[..^4];
            var mesh = GD.Load<ArrayMesh>($"res://src/furniture/placed/{id}.res");
            if (mesh == null || !mesh.HasMeta("trapped_chest")) continue;
            trappedIds.Add(id);
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(mesh.HasMeta("trapped_ajar")).OverrideFailureMessage($"{id} missing trapped_ajar").IsTrue();
            AssertBool(mesh.HasMeta("trapped_open")).OverrideFailureMessage($"{id} missing trapped_open").IsTrue();
            var ajar = mesh.GetMeta("trapped_ajar").As<ArrayMesh>();
            var open = mesh.GetMeta("trapped_open").As<ArrayMesh>();
            AssertObject(ajar).IsNotNull();
            AssertObject(open).IsNotNull();
            AssertBool(mesh != ajar && mesh != open && ajar != open)
                .OverrideFailureMessage($"{id} must have distinct closed/ajar/open frames").IsTrue();
            AssertBool(PlacedChest.IsTrappedChestItem(id)).OverrideFailureMessage($"{id} not recognized").IsTrue();
            AssertBool(PlacedChest.IsStorage(id)).OverrideFailureMessage($"{id} must not be storage").IsFalse();
            AssertString(PlacedChest.DropItemId(id)).OverrideFailureMessage($"{id} drop id mismatch").IsEqual(id);
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"{id} missing item icon").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            string localized = TranslationServer.Translate(nameKey).ToString();
            AssertString(localized).OverrideFailureMessage($"{id} missing localized name").IsNotEqual(nameKey);
            AssertBool(!string.IsNullOrEmpty(localized))
                .OverrideFailureMessage($"{id} displayed an empty name").IsTrue();
        }
        AssertInt(trappedIds.Count).OverrideFailureMessage(
            $"Expected 76 trapped chest models, got {trappedIds.Count}").IsEqual(76);
        AssertBool(trappedIds.Contains("Fake_Chest")).IsTrue();
        AssertBool(trappedIds.Contains("Fake_SkywareChest")).IsTrue();
        AssertBool(trappedIds.Contains("Fake_LihzahrdChest")).IsTrue();
        AssertBool(trappedIds.Contains("Fake_GoldenChest")).IsTrue();
        AssertBool(trappedIds.Contains("Fake_BoulderChest")).IsTrue();

        // Hidden duplicate IDs and normal storage chests must not enter the trapped path.
        AssertBool(items.ContainsKey("Fake_newchest1")).IsFalse();
        AssertBool(items.ContainsKey("Fake_newchest2")).IsFalse();
        AssertBool(PlacedChest.IsTrappedChestItem("Fake_newchest1")).IsFalse();
        AssertBool(PlacedChest.IsTrappedChestItem("Fake_newchest2")).IsFalse();
        AssertBool(PlacedChest.IsTrappedChestItem("Chest")).IsFalse();
        AssertBool(PlacedChest.IsTrappedChestItem("SkywareChest")).IsFalse();
        AssertBool(PlacedChest.IsTrappedChestItem("")).IsFalse();
        AssertBool(PlacedChest.IsStorage("Fake_Chest")).IsFalse();
        AssertBool(PlacedChest.IsStorage("Fake_SkywareChest")).IsFalse();
    }
}
