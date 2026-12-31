using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-TILE-DROPS-AND-SPECIAL-TILES: audits every registered BlockId against vanilla
/// WorldGen.KillTile_GetItemDrops / KillTile fail transforms / trap & LihzahrdAltar pick
/// gates and plant support rules. Existing plant/sickle/Abigail/Vines conditional drops
/// are intentionally preserved (they are covered by dedicated source tests).
/// </summary>
[TestSuite]
public partial class MiningTileDropTests
{
    // Cutout plants whose drops are conditional or empty in KillTile_GetItemDrops and are
    // already implemented by PlantDropRules / Player.CutPlant (kept intact by this phase).
    private static readonly HashSet<string> ConditionalPlantBlocks =
    [
        "TallGrass", "YellowMarigold", "SkyBlueFlower", "AbigailsFlower", "JungleRose",
        "Vines", "JungleVines", "HallowedPlants", "MushroomPlants", "AshPlants",
        "LongMoss", "CorruptPlants", "CorruptThorns", "CorruptVines",
        "CrimsonPlants", "CrimsonThorns", "CrimsonVines", "JungleThorns", "PlanteraThorns",
        "Leaves", "Larva", "CobwebBlock",
        // Vanilla common saplings (TileIDs 20/590/595/615) are 1x2 objects without a
        // KillTile_GetItemDrops case; gem/vanity tree foliage is removed with its trunk.
        "ForestSapling", "SnowSapling", "JungleSapling", "CorruptSapling",
        "CrimsonSapling", "HallowedSapling", "PalmSapling", "PalmHallowedSapling",
        "PalmCrimsonSapling", "PalmCorruptSapling", "AshSapling",
        "TopazGemSapling", "AmethystGemSapling", "SapphireGemSapling",
        "EmeraldGemSapling", "RubyGemSapling", "DiamondGemSapling",
        "AmberGemSapling", "SakuraSapling", "WillowSapling",
        "PineTreeBlock", "TopazGemTreeLeaves", "AmethystGemTreeLeaves",
        "SapphireGemTreeLeaves", "EmeraldGemTreeLeaves", "RubyGemTreeLeaves",
        "DiamondGemTreeLeaves", "AmberGemTreeLeaves", "SakuraLeaves", "WillowLeaves",
        // Vanilla alchemy herbs TileIDs 82/83/84: stage 82 empty, 83/84 handled by CutHerb.
        "DaybloomImmature", "DaybloomMature", "DaybloomBlooming",
        "MoonglowImmature", "MoonglowMature", "MoonglowBlooming",
        "BlinkrootImmature", "BlinkrootMature", "BlinkrootBlooming",
        "DeathweedImmature", "DeathweedMature", "DeathweedBlooming",
        "WaterleafImmature", "WaterleafMature", "WaterleafBlooming",
        "FireblossomImmature", "FireblossomMature", "FireblossomBlooming",
        "ShiverthornImmature", "ShiverthornMature", "ShiverthornBlooming",
    ];

    private static readonly string[] PlatformBlocks =
    [
        "WoodPlatform", "GoldenPlatform", "EbonwoodPlatform", "RichMahoganyPlatform",
        "PearlwoodPlatform", "BonePlatform", "ShadewoodPlatform", "BlueBrickPlatform",
        "PinkBrickPlatform", "GreenBrickPlatform", "MetalShelf", "BrassShelf", "WoodShelf",
        "DungeonShelf", "ObsidianPlatform", "GlassPlatform", "PumpkinPlatform",
        "SpookyPlatform", "PalmWoodPlatform", "MushroomPlatform", "BorealWoodPlatform",
        "SlimePlatform", "SteampunkPlatform", "SkywarePlatform", "LivingWoodPlatform",
        "HoneyPlatform", "CactusPlatform", "MartianPlatform", "MeteoritePlatform",
        "GranitePlatform", "MarblePlatform", "SpiderPlatform", "LesionPlatform",
        "CrystalPlatform", "LihzahrdPlatform", "FleshPlatform", "FrozenPlatform",
        "StonePlatform", "AshWoodPlatform", "CloudPlatform", "DemonitePlatform",
        "SnowPlatform", "PinePlatform",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void RegisteredBlockDropsMatchVanillaAuditAndDropItemsExist()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // Every non-conditional plant palette block has a drop and that item is registered.
        foreach (string id in Blocks.AllIds)
        {
            if (id == "Air") continue;
            string? drop = Blocks.DropItemId(id);
            if (ConditionalPlantBlocks.Contains(id))
            {
                // Plants with deterministic self drops stay mapped; conditional ones may be null.
                if (!string.IsNullOrEmpty(drop))
                    AssertBool(ItemRegistry.Exists(drop)).OverrideFailureMessage($"missing drop item {drop} for {id}").IsTrue();
                continue;
            }
            AssertBool(!string.IsNullOrEmpty(drop)).OverrideFailureMessage($"block {id} has no KillTile drop").IsTrue();
            AssertBool(ItemRegistry.Exists(drop!)).OverrideFailureMessage(
                $"block {id} drops unregistered item {drop}").IsTrue();
        }

        // 3D frame aliases carry independent thinner mesh geometry, not full cubes.
        int branchModel = Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchOrRoot);
        int armModel = Blocks.FrameVariantModel("CactusBlock", TileFrameKind.CactusArm);
        AssertBool(branchModel > 0).OverrideFailureMessage("missing tree branch frame model").IsTrue();
        AssertBool(armModel > 0).OverrideFailureMessage("missing cactus arm frame model").IsTrue();
        AssertBool(Blocks.Library.GetModel((uint)branchModel) is VoxelBlockyModelMesh).IsTrue();
        AssertBool(Blocks.Library.GetModel((uint)armModel) is VoxelBlockyModelMesh).IsTrue();
        var branchMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)branchModel);
        var armMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)armModel);
        Vector3 branchSize = branchMesh.Mesh.GetAabb().Size;
        Vector3 armSize = armMesh.Mesh.GetAabb().Size;
        AssertFloat(branchSize.X).IsEqualApprox(0.62f, 0.01f);
        AssertFloat(branchSize.Z).IsEqualApprox(0.62f, 0.01f);
        AssertFloat(armSize.X).IsEqualApprox(0.55f, 0.01f);
        AssertFloat(armSize.Z).IsEqualApprox(0.55f, 0.01f);
        AssertFloat(branchSize.Y).IsEqualApprox(1f, 0.01f);

        // Directional aliases anchor the thin branch/root/arm to the trunk-facing cell face.
        int branchPosX = Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchPosX);
        int branchNegZ = Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeBranchNegZ);
        int rootPosX = Blocks.FrameVariantModel("Trunk", TileFrameKind.TreeRootPosX);
        int armPosZ = Blocks.FrameVariantModel("CactusBlock", TileFrameKind.CactusArmPosZ);
        AssertBool(branchPosX > 0 && branchNegZ > 0 && rootPosX > 0 && armPosZ > 0).IsTrue();
        var branchPosXMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)branchPosX);
        var branchNegZMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)branchNegZ);
        var rootPosXMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)rootPosX);
        var armPosZMesh = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)armPosZ);
        Aabb branchPosXBox = branchPosXMesh.Mesh.GetAabb();
        Aabb branchNegZBox = branchNegZMesh.Mesh.GetAabb();
        Aabb rootPosXBox = rootPosXMesh.Mesh.GetAabb();
        Aabb armPosZBox = armPosZMesh.Mesh.GetAabb();
        AssertFloat(branchPosXBox.Position.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(branchPosXBox.Size.X).IsEqualApprox(0.62f, 0.01f);
        AssertFloat(branchNegZBox.End.Z).IsEqualApprox(1f, 0.001f);
        AssertFloat(rootPosXBox.Position.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(armPosZBox.Position.Z).IsEqualApprox(0f, 0.001f);
        AssertFloat(armPosZBox.Size.Z).IsEqualApprox(0.55f, 0.01f);
        AssertBool(Blocks.IsTreeBranchFrame(TileFrameKind.TreeBranchPosX)).IsTrue();
        AssertBool(Blocks.IsTreeBranchFrame(TileFrameKind.TreeRootPosX)).IsFalse();
        AssertBool(Blocks.IsCactusArmFrame(TileFrameKind.CactusArmPosZ)).IsTrue();

        // Vanilla corrections verified against WorldGen.KillTile_GetItemDrops cases 40/194.
        AssertString(Blocks.DropItemId("ClayBlock")).IsEqual("ClayBlock");
        AssertBool(ItemRegistry.Exists("ClayBlock")).OverrideFailureMessage("ClayBlock item 133 must be registered").IsTrue();
        AssertString(Blocks.BlockIdFromItem("ClayBlock")).IsEqual("ClayBlock");
        AssertString(Blocks.DropItemId("BoneBlock")).IsEqual("Bone");
        AssertBool(ItemRegistry.Exists("Bone")).IsTrue();
        AssertString(Blocks.BlockIdFromItem("BoneBlock")).IsEqual("BoneBlock");

        // Grass/dirt/mud/ash drops.
        foreach (string grass in new[] { "Grass", "CorruptGrass", "HallowedGrass", "CrimsonGrass",
                     "GolfGrass", "GolfGrassHallowed" })
            AssertString(Blocks.DropItemId(grass)).OverrideFailureMessage(grass).IsEqual("DirtBlock");
        foreach (string grass in new[] { "JungleGrass", "MushroomGrass",
                     "CorruptJungleGrass", "CrimsonJungleGrass" })
            AssertString(Blocks.DropItemId(grass)).OverrideFailureMessage(grass).IsEqual("MudBlock");
        AssertString(Blocks.DropItemId("AshGrass")).IsEqual("AshBlock");
        AssertString(Blocks.DropItemId("AshBlock")).IsEqual("AshBlock");
        AssertString(Blocks.DropItemId("Mud")).IsEqual("MudBlock");
        AssertString(Blocks.DropItemId("Dirt")).IsEqual("DirtBlock");

        // Soft terrain and hardened/infected sand families.
        AssertString(Blocks.DropItemId("Sand")).IsEqual("SandBlock");
        AssertString(Blocks.DropItemId("Sandstone")).IsEqual("Sandstone");
        AssertString(Blocks.DropItemId("Snow")).IsEqual("SnowBlock");
        AssertString(Blocks.DropItemId("Ice")).IsEqual("IceBlock");
        AssertString(Blocks.DropItemId("SlushBlock")).IsEqual("SlushBlock");
        AssertString(Blocks.DropItemId("SiltBlock")).IsEqual("SiltBlock");
        AssertString(Blocks.DropItemId("HardenedSand")).IsEqual("HardenedSand");
        AssertString(Blocks.DropItemId("CorruptHardenedSand")).IsEqual("CorruptHardenedSand");
        AssertString(Blocks.DropItemId("CrimsonHardenedSand")).IsEqual("CrimsonHardenedSand");
        AssertString(Blocks.DropItemId("HallowHardenedSand")).IsEqual("HallowHardenedSand");
        AssertString(Blocks.DropItemId("CorruptSandstone")).IsEqual("CorruptSandstone");
        AssertString(Blocks.DropItemId("CrimsonSandstone")).IsEqual("CrimsonSandstone");
        AssertString(Blocks.DropItemId("HallowSandstone")).IsEqual("HallowSandstone");

        // Gem rocks and gemspark blocks (cases 63..68 / 262..268 / 566).
        AssertString(Blocks.DropItemId("SapphireStoneBlock")).IsEqual("Sapphire");
        AssertString(Blocks.DropItemId("RubyStoneBlock")).IsEqual("Ruby");
        AssertString(Blocks.DropItemId("EmeraldStoneBlock")).IsEqual("Emerald");
        AssertString(Blocks.DropItemId("TopazStoneBlock")).IsEqual("Topaz");
        AssertString(Blocks.DropItemId("AmethystStoneBlock")).IsEqual("Amethyst");
        AssertString(Blocks.DropItemId("DiamondStoneBlock")).IsEqual("Diamond");
        AssertString(Blocks.DropItemId("AmberStoneBlock")).IsEqual("Amber");
        foreach (string gemspark in new[]
                 {
                     "AmethystGemsparkBlock", "TopazGemsparkBlock", "SapphireGemsparkBlock",
                     "EmeraldGemsparkBlock", "RubyGemsparkBlock", "DiamondGemsparkBlock",
                     "AmberGemsparkBlock",
                 })
            AssertString(Blocks.DropItemId(gemspark)).IsEqual(gemspark);

        // Cactus, trees (3D species wood mapping), platforms, special blocks.
        AssertString(Blocks.DropItemId("CactusBlock")).IsEqual("Cactus");
        AssertString(Blocks.DropItemId("Trunk")).IsEqual("Wood");
        AssertString(Blocks.DropItemId("BorealTrunk")).IsEqual("BorealWood");
        AssertString(Blocks.DropItemId("MahoganyTrunk")).IsEqual("RichMahogany");
        AssertString(Blocks.DropItemId("PalmTrunk")).IsEqual("PalmWood");
        AssertString(Blocks.DropItemId("EbonwoodTrunk")).IsEqual("Ebonwood");
        AssertString(Blocks.DropItemId("ShadewoodTrunk")).IsEqual("Shadewood");
        AssertString(Blocks.DropItemId("AshTrunk")).IsEqual("AshWood");
        AssertString(Blocks.DropItemId("PearlwoodTrunk")).IsEqual("Pearlwood");
        foreach (string platform in PlatformBlocks)
            AssertString(Blocks.DropItemId(platform)).OverrideFailureMessage(platform).IsEqual(platform);
        AssertString(Blocks.DropItemId("LifeCrystalBlock")).IsEqual("LifeCrystal");
        AssertString(Blocks.DropItemId("RadioThingMonolith")).IsEqual("DontStarveShaderItem");
        AssertString(Blocks.DropItemId("HiveBlock")).IsEqual("Hive");
        AssertString(Blocks.DropItemId("GlowingMushroomBlock")).IsEqual("GlowingMushroom");
        foreach (string cracked in new[] { "CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick" })
            AssertString(Blocks.DropItemId(cracked)).IsEqual(cracked);

        // Conditional plant rules remain intact.
        AssertString(Blocks.DropItemId("AbigailsFlower")).IsEqual("AbigailsFlower");
        AssertString(Blocks.DropItemId("MushroomPlants")).IsEqual("GlowingMushroom");
        AssertString(Blocks.DropItemId("AshPlants") ?? string.Empty).IsEqual(string.Empty);
        // TileID 184 LongMoss has no KillTile_GetItemDrops outcome; Paint Scraper drops moss 1/9.
        AssertString(Blocks.DropItemId("LongMoss") ?? string.Empty).IsEqual(string.Empty);
        // Evil flora is conditional/empty in KillTile_GetItemDrops and killed by Convert type 9.
        foreach (string evilPlant in new[]
                 {
                     "CorruptPlants", "CorruptThorns", "CorruptVines",
                     "CrimsonPlants", "CrimsonThorns", "CrimsonVines",
                 })
            AssertString(Blocks.DropItemId(evilPlant) ?? string.Empty).IsEqual(string.Empty);
        // TileID 69/655 thorns have no KillTile_GetItemDrops case (default empty drop).
        foreach (string thorn in new[] { "JungleThorns", "PlanteraThorns" })
            AssertString(Blocks.DropItemId(thorn) ?? string.Empty).IsEqual(string.Empty);
        // Alchemy herbs have no generic KillTile drop table (Player.CutHerb supplies drops).
        foreach (string herb in new[]
                 {
                     "DaybloomImmature", "DaybloomMature", "DaybloomBlooming",
                     "MoonglowImmature", "MoonglowMature", "MoonglowBlooming",
                     "BlinkrootImmature", "BlinkrootMature", "BlinkrootBlooming",
                     "DeathweedImmature", "DeathweedMature", "DeathweedBlooming",
                     "WaterleafImmature", "WaterleafMature", "WaterleafBlooming",
                     "FireblossomImmature", "FireblossomMature", "FireblossomBlooming",
                     "ShiverthornImmature", "ShiverthornMature", "ShiverthornBlooming",
                 })
            AssertString(Blocks.DropItemId(herb) ?? string.Empty).IsEqual(string.Empty);
        AssertBool(PlantDropRules.ShouldDropSeeds("TallGrass", 0, true, false)).IsTrue();
        AssertInt(PlantDropRules.JungleRoseDropCount("JungleRose", 0)).IsEqual(1);
        AssertInt(PlantDropRules.VineRopeDropCount("Vines", 0, true)).IsEqual(1);
        AssertInt(PlantDropRules.LuckyCloverDropCount("HallowedPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.AshPlantsSeedDropCount("AshPlants", 0)).IsEqual(1);
        AssertInt(PlantDropRules.MushroomPlantDrops("MushroomPlants", 0, 1).Seeds).IsEqual(1);
    }

    [TestCase]
    public void PickKillTransformsAndTrapAndAltarPickGatesMatchVanilla()
    {
        AssertString(Blocks.PickKillTransformBlockId("Grass")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("CorruptGrass")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("HallowedGrass")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("CrimsonGrass")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("GolfGrass")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("GolfGrassHallowed")).IsEqual("Dirt");
        AssertString(Blocks.PickKillTransformBlockId("JungleGrass")).IsEqual("Mud");
        AssertString(Blocks.PickKillTransformBlockId("MushroomGrass")).IsEqual("Mud");
        AssertString(Blocks.PickKillTransformBlockId("CorruptJungleGrass")).IsEqual("Mud");
        AssertString(Blocks.PickKillTransformBlockId("CrimsonJungleGrass")).IsEqual("Mud");
        AssertString(Blocks.PickKillTransformBlockId("AshGrass")).IsEqual("AshBlock");
        AssertString(Blocks.PickKillTransformBlockId("JungleThorns") ?? string.Empty).IsEqual(string.Empty);
        AssertString(Blocks.PickKillTransformBlockId("PlanteraThorns") ?? string.Empty).IsEqual(string.Empty);
        AssertString(Blocks.PickKillTransformBlockId("Stone") ?? string.Empty).IsEqual(string.Empty);
        AssertString(Blocks.PickKillTransformBlockId("Dirt") ?? string.Empty).IsEqual(string.Empty);

        // Player.DoesPickTargetTransformOnKill tile membership.
        foreach (int tile in new[] { 2, 477, 492, 23, 60, 70, 109, 199, 661, 662, 633,
                     179, 180, 181, 182, 183, 381, 534, 536, 539, 625, 627,
                     512, 513, 514, 515, 516, 517, 535, 537, 540, 626, 628 })
            AssertBool(MiningSystem.TransformsOnPickKill(tile)).OverrideFailureMessage($"tile {tile} should transform").IsTrue();
        foreach (int tile in new[] { 0, 1, 3, 53, 57, 59, 147, 161, 226, 237, 481 })
            AssertBool(MiningSystem.TransformsOnPickKill(tile)).OverrideFailureMessage($"tile {tile} must not transform").IsFalse();

        // KillTile(fail:true) transform targets for grass and moss families.
        foreach (int tile in new[] { 2, 477, 492, 23, 109, 199 })
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).OverrideFailureMessage($"dirt transform {tile}").IsEqual(0);
        AssertInt(MiningSystem.GetPickKillTransformTile(633)).IsEqual(57);
        foreach (int tile in new[] { 60, 661, 662, 70 })
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).OverrideFailureMessage($"mud transform {tile}").IsEqual(59);
        foreach (int tile in new[] { 179, 180, 181, 182, 183, 381, 534, 536, 539, 625, 627 })
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).OverrideFailureMessage($"moss transform {tile}").IsEqual(1);
        foreach (int tile in new[] { 512, 513, 514, 515, 516, 517, 535, 537, 540, 626, 628 })
            AssertInt(MiningSystem.GetPickKillTransformTile(tile)).OverrideFailureMessage($"moss brick transform {tile}").IsEqual(38);
        AssertInt(MiningSystem.GetPickKillTransformTile(1)).IsEqual(-1);

        // Tile 137 trap pick-power exception (styles 1..4 gated at 210 unless both
        // notTheBeesWorld and noTrapsWorld; tenthAnniversaryWorld disables the exception).
        var normal = new MiningSystem.MiningHitContext();
        var notBees = new MiningSystem.MiningHitContext(NotTheBeesWorld: true);
        var noTraps = new MiningSystem.MiningHitContext(NoTrapsWorld: true);
        var both = new MiningSystem.MiningHitContext(NotTheBeesWorld: true, NoTrapsWorld: true);
        var tenth = new MiningSystem.MiningHitContext(NotTheBeesWorld: true, NoTrapsWorld: true, TenthAnniversaryWorld: true);
        foreach (int style in new[] { 1, 2, 3, 4 })
        {
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, normal, style)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, notBees, style)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, noTraps, style)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, both, style)).OverrideFailureMessage($"style {style} exception").IsEqual(100);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, tenth, style)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 210, normal, style)).IsEqual(210);
        }
        // Dart Trap style 0 and Venom Dart style 5 have no 210 pick gate in vanilla.
        foreach (int style in new[] { 0, 5 })
        {
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, normal, style)).IsEqual(100);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, tenth, style)).IsEqual(100);
        }

        // LihzahrdAltar tile 237 requires 210 pick power; LihzahrdBrick 226 still takes /4.
        AssertInt(MiningSystem.GetPickaxeDamage(237, 209, normal)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(237, 210, normal)).IsEqual(210);
        AssertInt(MiningSystem.GetPickaxeDamage(226, 209, normal)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(226, 210, normal)).IsEqual(52);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 99, new MiningSystem.MiningHitContext(BelowSurface: true))).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 100, new MiningSystem.MiningHitContext(BelowSurface: true))).IsEqual(50);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 210, new MiningSystem.MiningHitContext(BelowSurface: true))).IsEqual(105);
    }

    [TestCase]
    public void WiringDeviceTileIdsAndPickDamageMatchVanilla()
    {
        var normal = new MiningSystem.MiningHitContext();
        AssertInt(MiningSystem.TileIdForWiringDevice("Lever")).IsEqual(132);
        AssertInt(MiningSystem.TileIdForWiringDevice("RedPressurePlate")).IsEqual(135);
        AssertInt(MiningSystem.TileIdForWiringDevice("Switch")).IsEqual(136);
        AssertInt(MiningSystem.TileIdForWiringDevice("SuperDartTrap")).IsEqual(137);
        AssertInt(MiningSystem.TileIdForWiringDevice("Detonator")).IsEqual(411);
        AssertInt(MiningSystem.TileIdForWiringDevice("WirePipe")).IsEqual(424);
        AssertInt(MiningSystem.TileIdForWiringDevice("JunctionBox")).IsEqual(424);
        AssertInt(MiningSystem.TileIdForWiringDevice("Timer1Second")).IsEqual(144);
        AssertInt(MiningSystem.TileIdForWiringDevice("Teleporter")).IsEqual(235);
        AssertInt(MiningSystem.TileIdForWiringDevice("LogicGate_AND")).IsEqual(420);
        AssertInt(MiningSystem.TileIdForWiringDevice("LogicGateLamp_On")).IsEqual(419);
        AssertInt(MiningSystem.TileIdForWiringDevice("WeightedPressurePlatePink")).IsEqual(428);
        AssertInt(MiningSystem.TileIdForWiringDevice("WireBulb")).IsEqual(429);
        AssertInt(MiningSystem.TileIdForWiringDevice("ProjectilePressurePad")).IsEqual(442);
        AssertInt(MiningSystem.TileIdForWiringDevice("GeyserTrap")).IsEqual(443);
        AssertInt(MiningSystem.TileIdForWiringDevice("Actuator")).IsEqual(-1);

        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("Detonator", 35, normal)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("Detonator", 0, normal)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("Timer1Second", 35, normal)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("DartTrap", 35, normal)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("SuperDartTrap", 100, normal)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("SuperDartTrap", 210, normal)).IsEqual(210);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("Actuator", 35, normal)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForWiringDevice("JunctionBox", 35, normal)).IsEqual(35);

        // Vanilla KillTile_GetItemDrops tile 424 drops item 3616 (WirePipe); stored
        // WiringSystem JunctionBox alias must resolve back to that item.
        AssertString(MiningSystem.DropItemIdForWiringDevice("JunctionBox")).IsEqual("WirePipe");
        AssertString(MiningSystem.DropItemIdForWiringDevice("WirePipe")).IsEqual("WirePipe");
        AssertString(MiningSystem.DropItemIdForWiringDevice("Lamp")).IsEqual("GoldenLamp");
        AssertString(MiningSystem.DropItemIdForWiringDevice("SuperDartTrap")).IsEqual("SuperDartTrap");
        AssertString(MiningSystem.DropItemIdForWiringDevice("")).IsEqual(string.Empty);
    }

    [TestCase]
    public void CrackedBrickDebrisProjectileMappingsMatchVanilla()
    {
        // Vanilla WorldGen.KillTile 53808-53863: tile.type 481..483 -> projectile 736..738.
        AssertInt(FallingBlockSystem.CrackedBrickDebrisProjectileId(481)).IsEqual(736);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisProjectileId(482)).IsEqual(737);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisProjectileId(483)).IsEqual(738);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisProjectileId(480)).IsEqual(-1);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisProjectileId(484)).IsEqual(-1);
        // Vanilla Projectile.Kill 66830-66833: dust ID = type - 736 + 275.
        AssertInt(FallingBlockSystem.CrackedBrickDebrisDustId(736)).IsEqual(275);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisDustId(737)).IsEqual(276);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisDustId(738)).IsEqual(277);
        AssertInt(FallingBlockSystem.CrackedBrickDebrisDustId(735)).IsEqual(-1);
        AssertString(FallingBlockSystem.CrackedBrickBlockIdForDebris(736)).IsEqual("CrackedBlueBrick");
        AssertString(FallingBlockSystem.CrackedBrickBlockIdForDebris(737)).IsEqual("CrackedGreenBrick");
        AssertString(FallingBlockSystem.CrackedBrickBlockIdForDebris(738)).IsEqual("CrackedPinkBrick");
        AssertBool(FallingBlockSystem.IsCrackedBrickDebrisProjectile(736)).IsTrue();
        AssertBool(FallingBlockSystem.IsCrackedBrickDebrisProjectile(738)).IsTrue();
        AssertBool(FallingBlockSystem.IsCrackedBrickDebrisProjectile(739)).IsFalse();
        AssertInt(FallingBlockSystem.CrackedBrickDebrisDamage).IsEqual(20);
        AssertFloat(FallingBlockSystem.CrackedBrickDebrisInitialVelocityPxPerTick).IsEqualApprox(0.41f, 0.0001f);
    }

    [TestCase]
    public void PlantSupportAndCrackedBrickHelpersMatch3DVanillaMapping()
    {
        foreach (string plant in new[]
                 {
                     "TallGrass", "YellowMarigold", "SkyBlueFlower", "AbigailsFlower",
                     "JungleRose", "Vines", "JungleVines", "HallowedPlants",
                     "MushroomPlants", "AshPlants",
                 })
            AssertBool(Blocks.RequiresPlantSupport(plant)).OverrideFailureMessage(plant).IsTrue();
        AssertBool(Blocks.RequiresPlantSupport("CobwebBlock")).IsFalse();
        AssertBool(Blocks.RequiresPlantSupport("Stone")).IsFalse();

        // Validate biome-specific support matching PlantCheck/CheckVines for 3D plant ids.
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "Grass", Blocks.Model("Grass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "HallowedGrass", Blocks.Model("HallowedGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "GolfGrass", Blocks.Model("GolfGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "Dirt", Blocks.Model("Dirt"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", null, 0)).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("TallGrass", "Grass", Blocks.Model("Grass", 1))).OverrideFailureMessage(
            "shaped half support must not count as full plant ground").IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "HallowedGrass", Blocks.Model("HallowedGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "GolfGrassHallowed", Blocks.Model("GolfGrassHallowed"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("HallowedPlants", "Grass", Blocks.Model("Grass"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("CorruptPlants", "CorruptJungleGrass", Blocks.Model("CorruptJungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("CrimsonThorns", "CrimsonJungleGrass", Blocks.Model("CrimsonJungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("JungleRose", "JungleGrass", Blocks.Model("JungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("JungleRose", "Grass", Blocks.Model("Grass"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("MushroomPlants", "MushroomGrass", Blocks.Model("MushroomGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("MushroomPlants", "Dirt", Blocks.Model("Dirt"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("AshPlants", "AshGrass", Blocks.Model("AshGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("AshPlants", "AshBlock", Blocks.Model("AshBlock"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "Grass", Blocks.Model("Grass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "MushroomGrass", Blocks.Model("MushroomGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "AshGrass", Blocks.Model("AshGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("AbigailsFlower", "Dirt", Blocks.Model("Dirt"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("Vines", "Grass", Blocks.Model("Grass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("Vines", "JungleGrass", Blocks.Model("JungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("Vines", "Vines", Blocks.Model("Vines"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("Vines", "Dirt", Blocks.Model("Dirt"))).IsFalse();
        AssertBool(Blocks.IsValidPlantSupport("JungleVines", "JungleGrass", Blocks.Model("JungleGrass"))).IsTrue();
        AssertBool(Blocks.IsValidPlantSupport("JungleVines", "Grass", Blocks.Model("Grass"))).IsFalse();

        AssertBool(Blocks.IsCrackedDungeonBrick("CrackedBlueBrick")).IsTrue();
        AssertBool(Blocks.IsCrackedDungeonBrick("CrackedGreenBrick")).IsTrue();
        AssertBool(Blocks.IsCrackedDungeonBrick("CrackedPinkBrick")).IsTrue();
        AssertBool(Blocks.IsCrackedDungeonBrick("BlueDungeonBrick")).IsFalse();
        AssertBool(Blocks.IsCactusBlock("CactusBlock")).IsTrue();
        AssertBool(Blocks.IsCactusBlock("CactusPlatform")).IsFalse();
    }
}
