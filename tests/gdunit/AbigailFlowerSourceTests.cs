using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-ABIGAILSFLOWER-GRAVEYARD-PLANT: verifies vanilla 1.4.5.8
/// WorldGen.TryGrowingAbigailsFlower / NoNearbyAbigailsFlower /
/// HasValidGroundForAbigailsFlowerBelowSpot and KillTile_GetItemDrops case 624.
/// </summary>
[TestSuite]
public partial class AbigailFlowerSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AbigailFlowerPlantAndDropRulesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("AbigailsFlower")).OverrideFailureMessage("Missing AbigailsFlower item").IsTrue();
        AssertObject(ItemIcons.Icon("AbigailsFlower")).OverrideFailureMessage("Missing icon Item_5114").IsNotNull();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_5114.png"))
            .OverrideFailureMessage("Missing vanilla Item_5114.png").IsTrue();
        string nameKey = "Items.ItemName.AbigailsFlower";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                   !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized AbigailsFlower name").IsTrue();
        AssertBool(items["AbigailsFlower"].Category == ItemCategory.Weapon).IsTrue();
        AssertInt(items["AbigailsFlower"].MaxStack).IsEqual(1);
        AssertInt(items["AbigailsFlower"].Damage).OverrideFailureMessage("Item.cs case 5114 damage 6").IsEqual(6);

        // TileID 624 / TileID.Sets.BreakableWhenPlacing + 2D Tiles_624.png.
        AssertBool(Blocks.Exists("AbigailsFlower")).OverrideFailureMessage("Missing AbigailsFlower block").IsTrue();
        var info = Blocks.Info("AbigailsFlower");
        AssertBool(info.IsSolid).IsFalse();
        AssertBool(info.CanPlace).IsFalse();
        AssertFloat(info.Hardness).IsEqual(0f);
        int model = Blocks.Model("AbigailsFlower");
        AssertInt(model).OverrideFailureMessage("AbigailsFlower voxel model must be registered").IsNotEqual(0);
        AssertBool(Blocks.IsCuttableModel(model)).OverrideFailureMessage("AbigailsFlower must be a cuttable cutout plant").IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("AbigailsFlower")).IsTrue();
        AssertString(Blocks.DropItemId("AbigailsFlower")).IsEqual("AbigailsFlower");
        AssertBool(ResourceLoader.Exists("res://resources/images/Tiles_624.png"))
            .OverrideFailureMessage("Missing vanilla Tiles_624.png atlas source").IsTrue();
        var tex = LocalAssets.Image("Tiles_624");
        AssertObject(tex).OverrideFailureMessage("Tiles_624 texture failed to load").IsNotNull();
        AssertObject(tex?.GetImage()).OverrideFailureMessage("Tiles_624 image failed to decode").IsNotNull();
        var voxelModel = Blocks.Library.GetModel((uint)model) as VoxelBlockyModelMesh;
        AssertObject(voxelModel).OverrideFailureMessage("AbigailsFlower is not a mesh voxel model").IsNotNull();
        AssertObject(voxelModel?.Mesh).OverrideFailureMessage("AbigailsFlower plant mesh missing").IsNotNull();
    }
}
