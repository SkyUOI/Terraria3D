using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-DRUNK-FINISHGEN-CRACKED-BRICKS-AND-SNOW-TO-MUD: verifies vanilla 1.4.5.8
/// CrackedBlue/Green/PinkBrick (TileID 481/482/483) placeable blocks, Tiles_481/482/483
/// sprites, full cube + hammer shape models, item/block/drop mappings, and the FinishDrunkGen
/// Snow/Ice near JungleGrass -> Mud neighbor rule.
/// </summary>
[TestSuite]
public partial class DrunkFinishGenCrackedBrickTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CrackedBrickBlocksAndDrunkJungleSnowToMudRuleMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        (string Id, int Tile, string Style)[] rows =
        [
            ("CrackedBlueBrick", 481, "Blue"),
            ("CrackedGreenBrick", 482, "Green"),
            ("CrackedPinkBrick", 483, "Pink"),
        ];
        foreach (var (id, tile, _) in rows)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Blocks.Exists(id)).OverrideFailureMessage($"Missing block {id}").IsTrue();
            var info = Blocks.Info(id);
            AssertBool(info.IsSolid).OverrideFailureMessage($"{id} solid").IsTrue();
            AssertString(info.BiomeAffiliation ?? string.Empty).OverrideFailureMessage($"{id} affiliation").IsEqual("Dungeon");
            AssertString(Blocks.BlockIdFromItem(id)).OverrideFailureMessage($"{id} item->block").IsEqual(id);
            AssertString(Blocks.DropItemId(id)).OverrideFailureMessage($"{id} block drop").IsEqual(id);
            int model = Blocks.Model(id);
            AssertInt(model).OverrideFailureMessage($"{id} voxel model").IsNotEqual(0);
            AssertBool(Blocks.IsFullSolidModel(model)).OverrideFailureMessage($"{id} solid cube").IsTrue();
            AssertInt(Blocks.Model(id, 1)).OverrideFailureMessage($"{id} half shape").IsNotEqual(0);
            AssertInt(Blocks.Model(id, 4)).OverrideFailureMessage($"{id} slope shape").IsNotEqual(0);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Tiles_{tile}.png"))
                .OverrideFailureMessage($"Missing Tiles_{tile}.png").IsTrue();
            var tex = LocalAssets.Image($"Tiles_{tile}");
            AssertObject(tex).OverrideFailureMessage($"Tiles_{tile} texture load").IsNotNull();
            AssertObject(tex?.GetImage()).OverrideFailureMessage($"Tiles_{tile} image decode").IsNotNull();
            AssertBool(Blocks.Library.GetModel((uint)model) is VoxelBlockyModelCube)
                .OverrideFailureMessage($"{id} must be a cube model").IsTrue();
            AssertInt(Blocks.TileId(id)).OverrideFailureMessage($"{id} tile {tile}").IsEqual(tile);
            AssertBool(MiningSystem.IsNoFailTile(tile)).OverrideFailureMessage($"{id} tileNoFail like vanilla 481-483").IsTrue();
            var belowSurface = new MiningSystem.MiningHitContext(BelowSurface: true);
            AssertInt(MiningSystem.GetPickaxeDamage(tile, 35, belowSurface))
                .OverrideFailureMessage($"{id} cracked bricks break instantly (100 + pick)").IsEqual(135);
        }
        AssertInt(Blocks.TileId("BlueDungeonBrick")).IsEqual(41);
        AssertBool(MiningSystem.IsDungeonTile(41)).IsTrue();
        var dungeonCtx = new MiningSystem.MiningHitContext(BelowSurface: true);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 35, dungeonCtx))
            .OverrideFailureMessage("Dungeon brick needs 100 pick below surface").IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 210, dungeonCtx))
            .OverrideFailureMessage("Picksaw deals pick/2 to dungeon brick").IsEqual(105);
        AssertInt(Blocks.Model("CrackedBlueBrick")).IsNotEqual(Blocks.Model("CrackedGreenBrick"));
        AssertInt(Blocks.Model("CrackedGreenBrick")).IsNotEqual(Blocks.Model("CrackedPinkBrick"));

        // Vanilla FinishDrunkGen SnowBlock/IceBlock near JungleGrass -> Mud rule on the
        // natural seed 2026 Jungle/Snow border around (-139,52,-74) / (-140,51,-75).
        BiomeDetector.WorldEvil = "Corruption";
        BiomeDetector.SeedAll(2026, drunkWorld: true, getGoodWorld: false, remixWorld: false);
        AssertBool(WorldPlan.DrunkWorld).IsTrue();
        AssertBool(WorldFeatures.TryGetDrunkJungleGrassSurfaceRange(-140, -75, out int minY, out int maxY))
            .OverrideFailureMessage("Expected natural JungleGrass neighbors at seed 2026 border").IsTrue();
        AssertBool(minY <= 52).OverrideFailureMessage($"minY {minY} <= 52").IsTrue();
        AssertBool(maxY >= 52).OverrideFailureMessage($"maxY {maxY} >= 52").IsTrue();
        AssertBool(WorldFeatures.IsDrunkSnowToMudCell(-140, 51, -75))
            .OverrideFailureMessage("Snow cell below neighbor JungleGrass must convert to Mud").IsTrue();
        AssertBool(WorldFeatures.IsDrunkSnowToMudCell(-140, 52, -75)).IsTrue();
        AssertBool(WorldFeatures.IsDrunkSnowToMudCell(-140, 40, -75))
            .OverrideFailureMessage("Snow far outside JungleGrass 3x3x3 neighborhood must not convert").IsFalse();
        AssertBool(WorldFeatures.IsDrunkSnowToMudCell(0, 50, 0))
            .OverrideFailureMessage("Forest surface must never be a Drunk snow-to-mud cell").IsFalse();

        BiomeDetector.SeedAll(2026, drunkWorld: false, getGoodWorld: false, remixWorld: false);
        AssertBool(WorldPlan.DrunkWorld).IsFalse();
        AssertBool(WorldFeatures.TryGetDrunkJungleGrassSurfaceRange(-140, -75, out _, out _))
            .OverrideFailureMessage("Non-Drunk worlds must not run FinishDrunkGen snow conversion").IsFalse();
        AssertBool(WorldFeatures.IsDrunkSnowToMudCell(-140, 51, -75)).IsFalse();
    }
}
