using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-WALL-DROPS-KILLWALL: generated vanilla WorldGen.KillWall_GetItemDrops mapping
/// source audit, WallCatalog resolution, and registry guard for all wall drop items.
/// </summary>
[TestSuite]
public partial class WallDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GeneratedWallDropTableMatchesVanillaAndRegisteredItems()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // 289 vanilla KillWall_GetItemDrops cases (top switch + default if/range cases).
        AssertInt(WallDropRules.AllDrops.Count).IsEqual(289);

        // Representative vanilla mappings including unsafe-wall -> safe-item cases and
        // special non-self item drops.
        AssertString(WallDropRules.DropItemIdForWallType(1)).IsEqual("StoneWall");
        AssertString(WallDropRules.DropItemIdForWallType(4)).IsEqual("WoodWall");
        AssertString(WallDropRules.DropItemIdForWallType(5)).IsEqual("GrayBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(16)).IsEqual("DirtWall");
        AssertString(WallDropRules.DropItemIdForWallType(17)).IsEqual("BlueBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(7)).OverrideFailureMessage(
            "BlueBrickWallUnsafe drops BlueBrickWall (135), not the unsafe item").IsEqual("BlueBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(8)).IsEqual("GreenBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(9)).IsEqual("PinkBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(14)).IsEqual("ObsidianBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(60)).IsEqual("LivingLeafWall");
        AssertString(WallDropRules.DropItemIdForWallType(86)).IsEqual("HiveWall");
        AssertString(WallDropRules.DropItemIdForWallType(108)).IsEqual("HiveWall");
        AssertString(WallDropRules.DropItemIdForWallType(87)).IsEqual("LihzahrdBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(94)).IsEqual("BlueSlabWall");
        AssertString(WallDropRules.DropItemIdForWallType(237)).IsEqual("SolarBrickWall");
        AssertString(WallDropRules.DropItemIdForWallType(366)).IsEqual("BoulderBlockWall");

        // Natural/unsafe walls absent from KillWall_GetItemDrops return no drop.
        AssertString(WallDropRules.DropItemIdForWallType(15) ?? string.Empty).IsEqual(string.Empty);
        AssertString(WallDropRules.DropItemIdForWallType(64) ?? string.Empty).IsEqual(string.Empty);
        AssertString(WallDropRules.DropItemIdForWallType(54) ?? string.Empty).IsEqual(string.Empty);
        AssertString(WallDropRules.DropItemIdForWallId("MudWallUnsafe") ?? string.Empty).IsEqual(string.Empty);
        AssertString(WallDropRules.DropItemIdForWallId("NopeWall") ?? string.Empty).IsEqual(string.Empty);

        // WallCatalog item resolution uses the wall ID (including unsafe exceptions).
        AssertString(WallDropRules.DropItemIdForWallId("StoneWall")).IsEqual("StoneWall");
        AssertString(WallDropRules.DropItemIdForWallId("DirtWall")).IsEqual("DirtWall");
        AssertString(WallDropRules.DropItemIdForWallId("BlueBrickWallUnsafe")).IsEqual("BlueBrickWall");
        AssertString(WallDropRules.DropItemIdForWallId("HiveWall")).IsEqual("HiveWall");
        AssertString(WallDropRules.DropItemIdForWallId("LihzahrdBrickWall")).IsEqual("LihzahrdBrickWall");

        // Every mapped drop item must be registered and carry the expected vanilla numeric ID
        // through ItemIcons/ItemArt.
        foreach (var (wallType, itemId) in WallDropRules.AllDrops)
        {
            AssertBool(ItemRegistry.Exists(itemId)).OverrideFailureMessage(
                $"wall {wallType} drop item {itemId} is not registered").IsTrue();
            AssertInt(ItemIcons.NumericId(itemId)).OverrideFailureMessage(
                $"wall {wallType} drop item {itemId} missing numeric icon ID").IsGreater(0);
        }
        AssertInt(ItemIcons.NumericId("BlueBrickWall")).IsEqual(135);
        AssertInt(ItemIcons.NumericId("StoneWall")).IsEqual(26);
        AssertInt(ItemIcons.NumericId("DirtWall")).IsEqual(30);
        AssertInt(ItemIcons.NumericId("LihzahrdBrickWall")).IsEqual(1102);
        AssertInt(ItemIcons.NumericId("HiveWall")).IsEqual(1126);
    }
}
