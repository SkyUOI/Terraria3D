using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-ICEBLOCK-ICE-TILE-DROP: verifies vanilla 1.4.8.5
/// WorldGen.KillTile_GetItemDrops case 161 (tile 161 Ice -> ItemID 664 Ice Block)
/// while Snow (tile 147) independently drops Snow Block (593).
/// </summary>
[TestSuite]
public partial class IceBlockDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void IceAndSnowTileDropsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("IceBlock")).OverrideFailureMessage("Missing IceBlock item").IsTrue();
        AssertBool(items.ContainsKey("SnowBlock")).OverrideFailureMessage("Missing SnowBlock item").IsTrue();
        AssertBool(ItemIcons.Icon("IceBlock") != null).OverrideFailureMessage("Missing IceBlock icon Item_664").IsTrue();
        AssertBool(ItemIcons.Icon("SnowBlock") != null).OverrideFailureMessage("Missing SnowBlock icon Item_593").IsTrue();
        string iceName = "Items.ItemName.IceBlock";
        string iceTranslated = TranslationServer.Translate(iceName).ToString();
        AssertBool(!string.IsNullOrEmpty(iceTranslated) && iceTranslated != iceName &&
                   !iceTranslated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized IceBlock name").IsTrue();
        string snowName = "Items.ItemName.SnowBlock";
        string snowTranslated = TranslationServer.Translate(snowName).ToString();
        AssertBool(!string.IsNullOrEmpty(snowTranslated) && snowTranslated != snowName &&
                   !snowTranslated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized SnowBlock name").IsTrue();
        AssertBool(items["IceBlock"].Category == ItemCategory.Block).IsTrue();
        AssertInt(items["IceBlock"].MaxStack).OverrideFailureMessage("IceBlock maxStack 999").IsEqual(999);
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_664.png"))
            .OverrideFailureMessage("Missing vanilla Item_664.png").IsTrue();

        AssertBool(Blocks.Exists("Ice")).OverrideFailureMessage("Missing Ice block").IsTrue();
        AssertBool(Blocks.Exists("Snow")).OverrideFailureMessage("Missing Snow block").IsTrue();
        AssertInt(Blocks.Model("Ice")).OverrideFailureMessage("Ice voxel model").IsNotEqual(0);
        AssertInt(Blocks.Model("Snow")).OverrideFailureMessage("Snow voxel model").IsNotEqual(0);
        AssertString(Blocks.DropItemId("Ice")).OverrideFailureMessage("Tile 161 must drop IceBlock 664").IsEqual("IceBlock");
        AssertString(Blocks.DropItemId("Snow")).OverrideFailureMessage("Tile 147 must drop SnowBlock 593").IsEqual("SnowBlock");

        // Other mappings stay intact.
        AssertString(Blocks.DropItemId("Stone")).IsEqual("StoneBlock");
        AssertString(Blocks.DropItemId("Dirt")).IsEqual("DirtBlock");
        AssertString(Blocks.DropItemId("Sand")).IsEqual("SandBlock");
        AssertString(Blocks.DropItemId("Pearlstone")).IsEqual("PearlstoneBlock");
        AssertString(Blocks.DropItemId("HallowedGrass")).IsEqual("DirtBlock");
    }
}
