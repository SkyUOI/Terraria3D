using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 mining parity: generated Item.cs tool powers, Player.PickTile/GetPickaxeDamage
/// 0..100 damage accumulation, axe/hammer formulas and tile power gates. Tracks per-voxel damage
/// using vanilla HitTile strike-based decay and renders the Phase 1 crack feedback overlay.
/// </summary>
public partial class MiningSystem : Node3D
{
    private sealed class BlockDamageState
    {
        public int Damage;
        public int TimeToLive;
        public int CrackStyle;
        public int CrackStage = -1;
        public bool Crackable;
        public bool TreeCrackSheet;
    }

    /// <summary>World-state inputs used by Player.GetPickaxeDamage/PickTile_DetermineDamage.</summary>
    public readonly record struct MiningHitContext(
        bool BelowSurface = false,
        bool Underworld = false,
        bool GetGoodWorld = false,
        bool InfectedSeed = false,
        bool NotTheBeesWorld = false,
        bool NoTrapsWorld = false,
        bool TenthAnniversaryWorld = false,
        bool DungeonOuterColumns = true)
    {
        /// <summary>3D world mapping for the per-voxel depth/seed inputs.</summary>
        public static MiningHitContext ForVoxel(Vector3I voxelPos)
        {
            int surface = BiomeDetector.GetSurfaceHeight(voxelPos.X, voxelPos.Z);
            int depth = surface - voxelPos.Y;
            bool underworld = depth >= (WorldPlan.RemixTerrainActive
                ? WorldPlan.RemixMushroomHighDepth
                : WorldPlan.UnderworldBaseDepth);
            // Vanilla GetPickaxeDamage dungeon gate is scoped to outer world columns:
            // x < 35% or x > 65% of maxTilesX. Centered 3D bounded worlds map that to
            // |X| > 0.30 * BoundHalfX (central 30% has no 100-power gate).
            bool dungeonOuter = true;
            if (WorldPlan.IsBounded && WorldPlan.BoundHalfX > 0)
                dungeonOuter = Math.Abs(voxelPos.X) > WorldPlan.BoundHalfX * 0.30f;
            // Not the Bees, No Traps, Tenth Anniversary and worldIsInfected ("purify this")
            // are persisted world flags feeding the vanilla GetPickaxeDamage gates.
            return new MiningHitContext(
                BelowSurface: voxelPos.Y < surface,
                Underworld: underworld,
                GetGoodWorld: WorldPlan.GetGoodWorld,
                InfectedSeed: WorldPlan.InfectedSeed,
                NotTheBeesWorld: WorldPlan.NotTheBeesWorld,
                NoTrapsWorld: WorldPlan.NoTrapsWorld,
                TenthAnniversaryWorld: WorldPlan.TenthAnniversaryWorld,
                DungeonOuterColumns: dungeonOuter);
        }
    }

    // Vanilla Player.DoesPickTargetTransformOnKill tile set: grass/moss/moss-brick transforms.
    private static readonly HashSet<int> PickKillTransformTiles =
    [
        2, 477, 492, 23, 60, 70, 109, 199, 662, 661, 633,
        // Main.tileMoss
        179, 180, 181, 182, 183, 381, 534, 536, 539, 625, 627,
        // TileID.Sets.tileMossBrick
        512, 513, 514, 515, 516, 517, 535, 537, 540, 626, 628,
    ];

    private static readonly HashSet<int> MossTiles =
        [179, 180, 181, 182, 183, 381, 534, 536, 539, 625, 627];

    private static readonly HashSet<int> MossBrickTiles =
        [512, 513, 514, 515, 516, 517, 535, 537, 540, 626, 628];

    /// <summary>Vanilla DoesPickTargetTransformOnKill tile membership.</summary>
    public static bool TransformsOnPickKill(int tileId) => PickKillTransformTiles.Contains(tileId);

    /// <summary>
    /// Vanilla WorldGen.KillTile(fail:true) target TileID for transforming picks/grass and
    /// moss/moss bricks; -1 for tiles that keep their type.
    /// </summary>
    public static int GetPickKillTransformTile(int tileId)
    {
        if (tileId is 2 or 477 or 492 or 23 or 109 or 199) return 0; // Dirt
        if (tileId == 633) return 57; // AshBlock
        if (tileId is 60 or 661 or 662 or 70) return 59; // Mud
        if (MossTiles.Contains(tileId)) return 1; // Stone
        if (MossBrickTiles.Contains(tileId)) return 38; // Gray Brick
        return -1;
    }

    private sealed class WallDamageState
    {
        public int Damage;
        public int TimeToLive;
        public int CrackStyle;
        public int CrackStage = -1;
    }

    private readonly record struct WallFaceKey(Vector3I SolidCell, Vector3I Normal);

    private readonly Dictionary<Vector3I, BlockDamageState> _damaged = new();
    private readonly Dictionary<Vector3I, MeshInstance3D> _crackOverlays = new();
    private readonly Dictionary<Vector3I, BlockDamageState> _deviceDamaged = new();
    private readonly Dictionary<Vector3I, MeshInstance3D> _deviceCrackOverlays = new();
    private readonly Dictionary<WallFaceKey, WallDamageState> _wallDamaged = new();
    private readonly Dictionary<WallFaceKey, MeshInstance3D> _wallCrackOverlays = new();
    private Mesh _crackMesh = null!;
    private Mesh _wallCrackMesh = null!;
    private readonly ImageTexture?[,] _crackTextures = new ImageTexture?[6, 4];
    private readonly StandardMaterial3D?[,] _crackMaterials = new StandardMaterial3D?[6, 4];
    private readonly StandardMaterial3D?[,] _wallCrackMaterials = new StandardMaterial3D?[4, 4];
    private int _lastCrackStyle = -1;
    public int CrackOverlayCount => _crackOverlays.Count;
    public int WallCrackOverlayCount => _wallCrackOverlays.Count;
    public bool HasBlockDamage(Vector3I voxelPos) => _damaged.ContainsKey(voxelPos);
    public bool HasWallDamage(Vector3I solidCell, Vector3I normal) =>
        _wallDamaged.ContainsKey(new WallFaceKey(solidCell, normal));

    // Vanilla Main.tileNoFail (1.4.6.2 Main.cs InitializeTileArrays).
    private static readonly HashSet<int> NoFailTiles =
    [
        3, 4, 24, 32, 50, 51, 52, 61, 62, 69, 73, 74, 81, 82, 83, 84, 110, 113, 115,
        129, 162, 165, 184, 185, 186, 187, 192, 201, 205, 227, 233, 254, 324, 330, 331,
        332, 333, 352, 373, 374, 375, 382, 384, 461, 481, 482, 483, 484, 485, 518, 519,
        528, 529, 530, 549, 624, 636, 637, 638, 647, 648, 649, 650, 651, 652, 654, 655, 656,
        666, 693, 694, 697, 700, 701, 705, 706, 709,
    ];

    // Vanilla Main.tileDungeon (also includes 677/678/679 cracked dungeon bricks in 1.4.6.2).
    private static readonly HashSet<int> DungeonTiles = [41, 43, 44, 677, 678, 679];

    // Vanilla TileID.Sets.Clouds.
    private static readonly HashSet<int> CloudTiles = [189, 196, 460, 717, 718, 719];

    // Vanilla Main.tileRope.
    private static readonly HashSet<int> RopeTiles = [213, 214, 353, 365, 366, 449, 450, 451, 504];

    // Vanilla Main.tileAxe (tree trunks/plants chopped with an axe, plus cacti at tile 80).
    private static readonly HashSet<int> AxeTiles = [5, 72, 80, 323, 488, 583, 584, 585, 586, 587, 588, 589, 596, 616, 634, 704];

    // Vanilla Main.tileHammer (Demon/Shadow altars and replicas).
    private static readonly HashSet<int> HammerTiles = [26, 31, 695, 696];

    public static ToolStats GetToolStats(string? itemId) => VanillaToolStats.Get(itemId);
    public static int GetPickaxePower(string? itemId) => VanillaToolStats.Get(itemId).Pick;
    public static int GetAxePower(string? itemId) => VanillaToolStats.Get(itemId).Axe;
    public static int GetHammerPower(string? itemId) => VanillaToolStats.Get(itemId).Hammer;
    public static int GetToolUseTime(string? itemId) => VanillaToolStats.Get(itemId).UseTime;
    public static int GetToolUseAnimation(string? itemId) => VanillaToolStats.Get(itemId).UseAnimation;
    public static int GetToolTileBoost(string? itemId) => VanillaToolStats.Get(itemId).TileBoost;

    /// <summary>
    /// Vanilla Item.tileBoost for any item, including non-mining placeables/wrenches/buckets
    /// whose tileBoost is loaded from items.json ItemType metadata, falling back to ToolStats.
    /// </summary>
    public static int GetItemTileBoost(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        int itemBoost = ItemRegistry.Exists(itemId) ? ItemRegistry.Get(itemId).TileBoost : 0;
        return itemBoost != 0 ? itemBoost : GetToolTileBoost(itemId);
    }

    public static bool IsNoFailTile(int tileId) => NoFailTiles.Contains(tileId);
    public static bool IsDungeonTile(int tileId) => DungeonTiles.Contains(tileId);
    public static bool IsCloudTile(int tileId) => CloudTiles.Contains(tileId);
    public static bool IsRopeTile(int tileId) => RopeTiles.Contains(tileId);
    public static bool IsAxeTile(int tileId) => AxeTiles.Contains(tileId);
    public static bool IsHammerTile(int tileId) => HammerTiles.Contains(tileId);

    // Vanilla ItemID.GravediggerShovel (4711) special tool + TileID.Sets.CanBeDugByShovel.
    public const string GravediggerShovelId = "GravediggerShovel";
    public const int GravediggerShovelPickPower = 30;
    public const int GravediggerShovelUseTicks = 14;
    public const int GravediggerShovelAnimationTicks = 22;

    private static readonly HashSet<int> ShovelDiggableTiles =
    [
        0, 668, 59, 57, 123, 224, 147, 2, 109, 23, 661, 199, 662, 60, 70, 477, 492,
        53, 116, 112, 234, 40, 495, 633, 189, 196, 460, 717, 718, 719,
    ];

    // UseShovel calls PickTile(x, y, 100) first on grass-family tiles.
    private static readonly HashSet<int> ShovelGrassTiles =
        [2, 23, 199, 109, 477, 492, 60, 661, 662, 70, 633];

    public static bool IsShovelTool(string? itemId) => itemId == GravediggerShovelId;
    public static bool CanBeDugByShovel(int tileId) => ShovelDiggableTiles.Contains(tileId);
    public static bool IsShovelGrassTile(int tileId) => ShovelGrassTiles.Contains(tileId);

    /// <summary>
    /// Vanilla Wiring.HitWireSingle tile 137 frameY/18 style for wiring mechanisms:
    /// Dart=0, SuperDart=1, Flame=2, SpikyBall=3, Spear=4, VenomDart=5.
    /// Returns -1 for non-tile-137 wiring devices.
    /// </summary>
    public static int TrapStyleForDeviceType(string? deviceType) => deviceType switch
    {
        "DartTrap" => 0,
        "SuperDartTrap" => 1,
        "FlameTrap" => 2,
        "SpikyBallTrap" => 3,
        "SpearTrap" => 4,
        "VenomDartTrap" => 5,
        _ => -1,
    };

    /// <summary>Vanilla Item.createTile mapping for wiring mechanism placement tiles.</summary>
    public static int TileIdForWiringDevice(string? deviceType) => deviceType switch
    {
        "Lever" => 132,
        "RedPressurePlate" or "GreenPressurePlate" or "GrayPressurePlate" or
            "BrownPressurePlate" or "BluePressurePlate" or "YellowPressurePlate" or
            "OrangePressurePlate" or "LihzahrdPressurePlate" => 135,
        "Switch" => 136,
        "DartTrap" or "SuperDartTrap" or "FlameTrap" or "SpikyBallTrap" or
            "SpearTrap" or "VenomDartTrap" => 137,
        "Explosives" => 141,
        "InletPump" => 142,
        "OutletPump" => 143,
        "TimerOneFourthSecond" or "TimerOneHalfSecond" or "Timer1Second" or
            "Timer3Second" or "Timer5Second" => 144,
        "LandMine" => 210,
        "SnowballLauncher" => 212,
        "Teleporter" => 235,
        "Detonator" => 411,
        "LogicGateLamp_Off" or "LogicGateLamp_On" or "LogicGateLamp_Faulty" => 419,
        "LogicGate_AND" or "LogicGate_OR" or "LogicGate_NAND" or "LogicGate_NOR" or
            "LogicGate_XOR" or "LogicGate_NXOR" => 420,
        "ConveyorBeltLeft" => 421,
        "ConveyorBeltRight" => 422,
        "LogicSensor_Sun" or "LogicSensor_Moon" or "LogicSensor_Above" or
            "LogicSensor_Water" or "LogicSensor_Lava" or "LogicSensor_Honey" or
            "LogicSensor_Liquid" => 423,
        // WiringSystem.PlaceDeviceItem("WirePipe") normalizes the stored device type
        // to JunctionBox; both map back to vanilla tile 424.
        "WirePipe" or "JunctionBox" => 424,
        "AnnouncementBox" => 425,
        "WeightedPressurePlatePink" or "WeightedPressurePlateOrange" or
            "WeightedPressurePlatePurple" or "WeightedPressurePlateCyan" => 428,
        "WireBulb" => 429,
        "ProjectilePressurePad" => 442,
        "GeyserTrap" => 443,
        _ => -1,
    };

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops item for a stored wiring device type.
    /// WiringSystem aliases WirePipe placements to JunctionBox and the legacy Lamp
    /// device to GoldenLamp; both must still drop the matching registered item.
    /// </summary>
    public static string DropItemIdForWiringDevice(string? deviceType) => deviceType switch
    {
        "JunctionBox" => "WirePipe",
        "Lamp" => "GoldenLamp",
        _ => deviceType ?? string.Empty,
    };

    /// <summary>
    /// Vanilla Player.GetPickaxeDamage for a wiring mechanism tile: tile 137 traps use
    /// their frameY/18 style; mapped mechanism tiles use their vanilla TileID; unknown
    /// devices fall back to plain pickPower.
    /// </summary>
    public static int GetPickaxeDamageForWiringDevice(string? deviceType, int pickPower,
        in MiningHitContext context)
    {
        if (string.IsNullOrEmpty(deviceType) || pickPower <= 0) return 0;
        int trapStyle = TrapStyleForDeviceType(deviceType);
        if (trapStyle >= 0)
            return GetPickaxeDamage(137, pickPower, context, trapStyle);
        int tileId = TileIdForWiringDevice(deviceType);
        return tileId > 0 ? GetPickaxeDamage(tileId, pickPower, context) : pickPower;
    }

    /// <summary>
    /// Vanilla Player.PickTile_DetermineDamage + GetPickaxeDamage final damage for one pick
    /// strike (including the For the Worthy 2x multiplier). Returns 0 when the tool lacks the
    /// required pickaxe power for the tile/depth/seed context.
    /// </summary>
    public static int GetPickaxeDamage(int tileId, int pickPower, in MiningHitContext context, int trapStyle = 1)
    {
        if (pickPower <= 0) return 0;

        int num = NoFailTiles.Contains(tileId) ? 100 : 0;
        if (DungeonTiles.Contains(tileId) || tileId == 58 || tileId == 25 || tileId == 117 || tileId == 203)
            num += pickPower / 2;
        else if (tileId == 85)
            num += context.GetGoodWorld ? pickPower / 4 : pickPower;
        else if (tileId == 48 || tileId == 232 || CloudTiles.Contains(tileId))
            num += pickPower * 2;
        else if (tileId == 226)
            num += pickPower / 4;
        else if (tileId == 107 || tileId == 221)
            num += pickPower / 2;
        else if (tileId == 108 || tileId == 222)
            num += pickPower / 3;
        else if (tileId == 111 || tileId == 223)
            num += pickPower / 4;
        else if (tileId == 211)
            num += pickPower / 5;
        else
            num += pickPower;

        if (tileId == 211 && pickPower < 200)
            num = 0;

        if (!context.InfectedSeed && (tileId == 25 || tileId == 203) && pickPower < 65)
            num = 0;
        else if (tileId == 117 && pickPower < 65)
            num = 0;
        else if (tileId == 37 && pickPower < 50)
            num = 0;
        else if ((tileId == 22 || tileId == 204) && context.BelowSurface && pickPower < 55)
            num = 0;
        else if (tileId == 56 && pickPower < 55)
            num = 0;
        else if (tileId == 77 && pickPower < 65 && context.Underworld)
            num = 0;
        else if (tileId == 58 && pickPower < 65)
            num = 0;
        else if ((tileId == 226 || tileId == 237) && pickPower < 210)
            num = 0;
        else if (tileId == 137 && pickPower < 210 &&
                 (!context.NotTheBeesWorld || !context.NoTrapsWorld || context.TenthAnniversaryWorld))
        {
            // Vanilla GetPickaxeDamage: tile 137 frameY/18 styles 1..4 (Super Dart/Flame/
            // Spiky Ball/Spear traps) require 210 pick power unless both Not the Bees and
            // No Traps are active (and not Tenth Anniversary, which forces the gate).
            if (trapStyle is >= 1 and <= 4) num = 0;
        }
        else if (DungeonTiles.Contains(tileId) && pickPower < 100 && context.BelowSurface &&
                 context.DungeonOuterColumns)
            // Vanilla gate: below-surface dungeon tiles in outer world columns
            // (x < 35% or > 65% of maxTilesX) require 100 pick power; central columns
            // keep the pickPower / 2 damage.
            num = 0;
        else if ((tileId == 107 || tileId == 221) && pickPower < 100)
            num = 0;
        else if ((tileId == 108 || tileId == 222) && pickPower < 110)
            num = 0;
        else if ((tileId == 111 || tileId == 223) && pickPower < 150)
            num = 0;

        if (tileId is 147 or 0 or 40 or 53 or 57 or 59 or 123 or 224 or 397)
            num += pickPower;

        if (tileId == 404)
            num += 5;

        if (tileId == 165 || RopeTiles.Contains(tileId) || tileId == 199)
            num = 100;

        if (context.GetGoodWorld)
            num *= 2;

        return Math.Max(0, num);
    }

    public static int GetPickaxeDamageForBlock(string blockId, int pickPower, in MiningHitContext context)
    {
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return 0;
        return GetPickaxeDamage(Blocks.TileId(blockId), pickPower, context);
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_UseMiningTools_ActuallyUseMiningTool axe damage:
    /// int(axe * 1.2), cactus (tile 80) x3 before the 1.2 multiplier, For the Worthy x1.3.
    /// </summary>
    public static int GetAxeDamageForTile(int tileId, int axePower, bool getGoodWorld)
    {
        if (axePower <= 0) return 0;
        int damage = tileId == 80
            ? (int)((float)(axePower * 3) * 1.2f)
            : (int)((float)axePower * 1.2f);
        if (getGoodWorld)
            damage = (int)(damage * 1.3);
        return damage;
    }

    public static int GetAxeDamageForBlock(string blockId, int axePower, in MiningHitContext context)
    {
        if (string.IsNullOrEmpty(blockId) || blockId == "Air" || axePower <= 0) return 0;
        // 3D tree trunk blocks map all species to the same axe path (ObjAxisTiles style tile 5).
        int tileId = Blocks.IsTreeTrunk(blockId) ? 5 : Blocks.TileId(blockId);
        return GetAxeDamageForTile(tileId, axePower, context.GetGoodWorld);
    }

    /// <summary>Vanilla Player.PickWall damage: int(hammer * 1.5).</summary>
    public static int GetHammerWallDamage(int hammerPower) =>
        hammerPower > 0 ? (int)(hammerPower * 1.5f) : 0;

    /// <summary>Minimal effective pick power for UI/smart-cursor checks on a block.</summary>
    public static bool CanPickBlockWithPower(string blockId, int pickPower, in MiningHitContext context) =>
        GetPickaxeDamageForBlock(blockId, pickPower, context) > 0;

    /// <summary>
    /// Vanilla TileID used for support checks. Blocks.TileId maps all 3D tree trunk
    /// blocks to the texture placeholder 191, but vanilla distinguishes normal tree
    /// species (TileID 5), palm (323), ash (634), gem trees (583..589), Sakura (596),
    /// and Willow (616). Other blocks use Blocks.TileId unchanged.
    /// </summary>
    public static int VanillaTileIdForBlock(string? blockId)
    {
        if (string.IsNullOrEmpty(blockId)) return -1;
        return blockId switch
        {
            "Trunk" or "BorealTrunk" or "MahoganyTrunk" or "EbonwoodTrunk" or
                "ShadewoodTrunk" or "PearlwoodTrunk" => 5,
            "PalmTrunk" => 323,
            "AshTrunk" => 634,
            "TopazGemTreeTrunk" => 583,
            "AmethystGemTreeTrunk" => 584,
            "SapphireGemTreeTrunk" => 585,
            "EmeraldGemTreeTrunk" => 586,
            "RubyGemTreeTrunk" => 587,
            "DiamondGemTreeTrunk" => 588,
            "AmberGemTreeTrunk" => 589,
            "SakuraTrunk" => 596,
            "WillowTrunk" => 616,
            _ => Blocks.TileId(blockId),
        };
    }

    // Above tile types that make vanilla WorldGen.CanKillTile return false when they differ
    // from the target tile: chests/dressers, altars, hellforge, mushroom trees, fallen log.
    private static readonly HashSet<int> CanKillTileBlockingAboveTiles =
        [21, 26, 72, 77, 88, 467, 488];

    private static bool IsCanKillBlockingPlacedTile(int tileType) =>
        CanKillTileBlockingAboveTiles.Contains(tileType);

    public static bool IsCanKillTileBlockingAboveType(int tileType) =>
        CanKillTileBlockingAboveTiles.Contains(tileType);

    private static bool CellInFloorFootprint(Vector3I delta, Vector2I size)
    {
        if (size.X <= 0 || size.Y <= 0 || delta.Z != 0) return false;
        int left = -(size.X - 1) / 2;
        return delta.X >= left && delta.X < left + size.X &&
            delta.Y >= 0 && delta.Y < size.Y;
    }

    private static int PlacedStationTileType(string? stationId) => stationId switch
    {
        "DemonAltar" or "CrimsonAltar" => 26,
        "Hellforge" => 77,
        _ => 0,
    };

    private static int PlacedFurnitureTileType(string? furnitureId) => furnitureId switch
    {
        "DemonAltar" or "CrimsonAltar" => 26,
        "Hellforge" => 77,
        "LihzahrdAltar" => 237,
        "FallenLog" => 488,
        _ when DisplayDollRules.IsDisplayDoll(furnitureId) => 470,
        _ when DisplayDollRules.IsHatRack(furnitureId) => 475,
        _ => 0,
    };

    // Vanilla WorldGen.CanPoundTile + ForbidsSloping (1.4.6.2).
    private static readonly HashSet<int> PoundForbiddenTiles =
        [10, 48, 137, 232, 380, 387, 388, 476, 484, 138, 664, 665, 711, 712, 713, 714, 715, 716];
    private static readonly HashSet<int> ForbidsSlopingTiles =
        [21, 26, 77, 88, 235, 237, 441, 467, 468, 470, 475, 488, 597];

    private static bool HasForbidsSlopingAbove(Main? main, Vector3I cell)
    {
        if (main == null || main.GetTree() == null) return false;
        // Containers (chests, dressers, fake/trapped chests, DefendersForge) cover tile
        // 21/88/441/467/468 and forbid sloping the block beneath any footprint cell.
        if (PlacedChest.At(main, cell) != null) return true;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main) continue;
            int tile = GetPlacedStationTileType(station.StationId);
            if (!ForbidsSlopingTiles.Contains(tile)) continue;
            Vector2I size = PlacedStation.FloorSize(station.StationId);
            if (CellInFloorFootprint(cell - station.VoxelPos, size)) return true;
        }
        if (PlacedHouseItem.FloorAt(main, cell) is { } item &&
            item.GetParent() == main && !item.IsQueuedForDeletion() &&
            ForbidsSlopingTiles.Contains(PlacedFurnitureTileType(item.FurnitureId)))
            return true;
        if (main.Wiring != null)
        {
            foreach (WiringSystem.WiredDevice dev in main.Wiring.Devices)
            {
                if (dev.DeviceType != "Teleporter") continue;
                // Vanilla tile 235 TileObjectData 3x1 footprint centered on its anchor:
                // ForbidsSloping applies to every occupied column, not just the anchor.
                if (dev.VoxelPos.Z == cell.Z && dev.VoxelPos.Y == cell.Y &&
                    Math.Abs(dev.VoxelPos.X - cell.X) <= 1)
                    return true;
            }
        }
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon) ||
                pylon.IsQueuedForDeletion()) continue;
            // Vanilla tile 597 pylon 3x4 bottom row covers x-1..x+1; 3D compresses the
            // vertical footprint to the anchor cell but preserves the 3-wide base.
            if (pylon.VoxelPos.Z == cell.Z && pylon.VoxelPos.Y == cell.Y &&
                Math.Abs(pylon.VoxelPos.X - cell.X) <= 1)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla WorldGen.CanPoundTile for a terrain voxel: rejects forbidden pound tiles /
    /// boulders, enforces WorldGen.CanKillTile above rules, and checks ForbidsSloping placed
    /// objects (containers, altars, Hellforge, LihzahrdAltar, teleporter, DisplayDoll,
    /// HatRack, FallenLog, teleportation pylon) in the cell above.
    /// </summary>
    public static bool CanPoundTileAt(Main? main, VoxelTool? tool, Vector3I cell, string? blockId = null)
    {
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        if (string.IsNullOrEmpty(blockId)) blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        int tileId = Blocks.TileId(blockId);
        if (PoundForbiddenTiles.Contains(tileId)) return false;
        if (!CanKillTileAt(main, tool, cell, blockId)) return false;
        return !HasForbidsSlopingAbove(main, cell + Vector3I.Up);
    }

    private static bool HasPlacedCanKillTileBlockingAbove(Main? main, Vector3I cell)
    {
        if (main == null || main.GetTree() == null) return false;
        // Vanilla CanKillTile's above switch covers chests 21/467/88, not fake chests
        // 441/468 (those still block DeActive via PreventsActuationUnder, and teleporter
        // 235 scanning treats them as containers).
        if (PlacedChest.At(main, cell) is { } chest &&
            !chest.IsTrappedChest && chest.ChestKey != "DefendersForge")
            return true;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main)
                continue;
            if (!IsCanKillBlockingPlacedTile(PlacedStationTileType(station.StationId))) continue;
            if (CellInFloorFootprint(cell - station.VoxelPos, PlacedStation.FloorSize(station.StationId)))
                return true;
        }
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.GetParent() != main)
                continue;
            if (!IsCanKillBlockingPlacedTile(PlacedFurnitureTileType(item.FurnitureId))) continue;
            Vector2I size = item.ModelCells;
            if (size.X <= 0 || size.Y <= 0) size = PlacedHouseItem.FloorSize(item.FurnitureId);
            if (CellInFloorFootprint(cell - item.VoxelPos, size)) return true;
        }
        return false;
    }

    // Vanilla TileID.Sets.Boulders mapped to 3D placeable floor-furniture IDs.
    private static readonly Dictionary<string, int> BoulderTileTypes = new(StringComparer.Ordinal)
    {
        ["Boulder"] = 138,
        ["RollingCactus"] = 484,
        ["BouncyBoulder"] = 664,
        ["LifeCrystalBoulder"] = 665,
        ["RainbowBoulder"] = 711,
        ["Poulder"] = 712,
        ["LavaBoulder"] = 713,
        ["SpiderBoulder"] = 714,
        ["Ghoulder"] = 715,
        ["BoulderThatSpawnsPet"] = 716,
    };

    // Vanilla TileID.Sets.PreventsTileRemovalIfOnTopOfIt.
    private static readonly HashSet<int> PreventsTileRemovalOnTopTiles =
        [5, 26, 72, 323, 470, 475, 488, 583, 584, 585, 586, 587, 588, 589, 596, 616, 634];
    // Vanilla WorldGen.IsAContainer: dressers/chests/fake chests/display doll/hat rack.
    private static readonly HashSet<int> ContainerTileTypes =
        [21, 88, 441, 467, 468, 470, 475];

    private static int AboveVoxelModel(Main? main, VoxelTool tool, Vector3I cell)
    {
        int aboveModel = (int)tool.GetVoxel(cell);
        // Vanilla inactive tiles keep active()==true; use the stored inactive model above.
        if (aboveModel <= 0 && main?.Wiring != null && main.Wiring.IsCellInactive(cell))
            aboveModel = main.Wiring.GetInactiveStoredModel(cell);
        return aboveModel;
    }

    /// <summary>
    /// CheckTileBreakability_HasReasonToReturnEarly + IsAContainer path used by vanilla
    /// WorldGen.CanKillTile tile 235 (teleporter) across its 3-wide upper footprint.
    /// </summary>
    private static bool HasPreventsRemovalOrContainerAt(Main? main, VoxelTool tool,
        Vector3I cell, int targetTile, bool hardmode)
    {
        int aboveModel = AboveVoxelModel(main, tool, cell);
        if (aboveModel > 0)
        {
            string aboveId = Blocks.Id(aboveModel);
            int aboveTile = Blocks.TileId(aboveId);
            if (aboveTile != targetTile && (Blocks.IsTreeTrunk(aboveId) ||
                PreventsTileRemovalOnTopTiles.Contains(aboveTile) ||
                (aboveTile == 77 && !hardmode)))
                return true;
            if (ContainerTileTypes.Contains(aboveTile)) return true;
        }
        if (main == null || main.GetTree() == null) return false;
        if (PlacedChest.At(main, cell) != null) return true;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main)
                continue;
            int tile = PlacedStationTileType(station.StationId);
            if (tile != 26 && !(tile == 77 && !hardmode)) continue;
            if (CellInFloorFootprint(cell - station.VoxelPos, PlacedStation.FloorSize(station.StationId)))
                return true;
        }
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.GetParent() != main)
                continue;
            int tile = PlacedFurnitureTileType(item.FurnitureId);
            if (tile != 26 && tile != 470 && tile != 475 && !(tile == 77 && !hardmode)) continue;
            Vector2I size = item.ModelCells;
            if (size.X <= 0 || size.Y <= 0) size = PlacedHouseItem.FloorSize(item.FurnitureId);
            if (CellInFloorFootprint(cell - item.VoxelPos, size)) return true;
        }
        return false;
    }

    private static bool CanKillTileSupportAt(Main? main, VoxelTool tool, Vector3I cell,
        int targetTile, bool targetCactus)
    {
        if (main?.Walls?.HasUnbreakableWallAt(cell) == true) return false;
        Vector3I above = cell + Vector3I.Up;
        int aboveModel = AboveVoxelModel(main, tool, above);
        if (aboveModel > 0)
        {
            string aboveId = Blocks.Id(aboveModel);
            if (!string.IsNullOrEmpty(aboveId) && aboveId != "Air")
            {
                int aboveTile = VanillaTileIdForBlock(aboveId);
                bool aboveTrunk = Blocks.IsTreeTrunk(aboveId);
                bool aboveCactus = Blocks.IsCactusBlock(aboveId);
                TileFrameKind aboveFrame = Blocks.FrameKindOf(aboveModel);
                bool aboveTrunkBlocks = aboveTrunk && !Blocks.IsTreeBranchFrame(aboveFrame);
                bool aboveCactusBlocks = aboveCactus && !Blocks.IsCactusArmFrame(aboveFrame);
                bool sameType = aboveTile >= 0 && aboveTile == targetTile ||
                    (aboveCactus && targetCactus);
                if (!sameType && (aboveTrunkBlocks || aboveCactusBlocks ||
                    CanKillTileBlockingAboveTiles.Contains(aboveTile)))
                    return false;
            }
        }
        return !HasPlacedCanKillTileBlockingAbove(main, above);
    }

    /// <summary>
    /// Vanilla WorldGen.CanKillTile for a terrain voxel: wall 350 guard and active/inactive
    /// tile-above support checks (tree trunks/cactus and block-different tile types
    /// 21/26/72/77/88/467/488 + placed chests/stations with matching footprints).
    /// 3D mapping: non-blocking 2D tree branch, upper palm trunk (TileID 323 non-66/220
    /// frames), and cactus arm frames use TileFrameKind model aliases; blocking vertical
    /// trunks, roots, palm base/curved frames (frameX 66/220), and cactus stalks keep the
    /// base model. Directional branch/root/cactus aliases orient the thin frame towards
    /// the trunk/stalk along the four 3D horizontal axes; vertical palm bend frames share
    /// the centered upper-trunk alias because their lean is encoded by an extra voxel.
    /// </summary>
    public static bool CanKillTileAt(Main? main, VoxelTerrain? terrain, Vector3I cell, string? blockId = null)
    {
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        return tool != null && CanKillTileAt(main, tool, cell, blockId);
    }

    public static bool CanKillTileAt(Main? main, VoxelTool? tool, Vector3I cell, string? blockId = null)
    {
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        if (string.IsNullOrEmpty(blockId)) blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        return CanKillTileSupportAt(main, tool, cell, VanillaTileIdForBlock(blockId),
            Blocks.IsCactusBlock(blockId));
    }

    /// <summary>
    /// Vanilla WorldGen.CanKillTile for wiring mechanism tiles. Uses the underlying solid
    /// tile for an Actuator overlay, otherwise TileIdForWiringDevice, plus the tile 235
    /// teleporter 3-column upper PreventsTileRemoval/container scan.
    /// </summary>
    public static bool CanKillTileForWiringDeviceAt(Main? main, VoxelTerrain? terrain,
        Vector3I cell, string? deviceType)
    {
        if (terrain == null || string.IsNullOrEmpty(deviceType)) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        int targetTile;
        bool targetCactus = false;
        if (deviceType == "Actuator")
        {
            int model = (int)tool.GetVoxel(cell);
            if (model > 0)
            {
                string blockId = Blocks.Id(model);
                targetTile = VanillaTileIdForBlock(blockId);
                targetCactus = Blocks.IsCactusBlock(blockId);
            }
            else
            {
                targetTile = 0;
            }
        }
        else
        {
            targetTile = TrapStyleForDeviceType(deviceType) >= 0
                ? 137
                : TileIdForWiringDevice(deviceType);
        }
        if (!CanKillTileSupportAt(main, tool, cell, targetTile, targetCactus))
            return false;
        if (targetTile == 235)
        {
            bool hardmode = main?.IsHardmode == true;
            for (int dx = -1; dx <= 1; dx++)
                if (HasPreventsRemovalOrContainerAt(main, tool,
                    cell + new Vector3I(dx, 1, 0), targetTile, hardmode))
                    return false;
        }
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.CanKillTile boulder branch: CheckBoulderChest tests both cells
    /// directly above the 2x2 boulder's top row for PreventsTileRemovalIfOnTopOfIt tiles
    /// (trees, altar, display doll, hat rack, mushroom tree, fallen log, pre-hardmode
    /// Hellforge) and containers. 3D boulders are 2x2 floor models, so map the two top
    /// columns to VoxelPos.X + 0..1 at Y = VoxelPos.Y + ModelCells.Y.
    /// </summary>
    public static bool IsPlacedBoulderBlockedByAbove(Main? main, PlacedHouseItem? boulder)
    {
        if (main?.Terrain == null || boulder == null || boulder.IsQueuedForDeletion() ||
            !BoulderTileTypes.TryGetValue(boulder.FurnitureId, out int targetTile))
            return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector2I size = boulder.ModelCells;
        if (size.X <= 0 || size.Y <= 0) size = PlacedHouseItem.FloorSize(boulder.FurnitureId);
        if (size.X <= 0 || size.Y <= 0) size = new Vector2I(2, 2);
        int left = -(size.X - 1) / 2;
        bool hardmode = main.IsHardmode;
        for (int x = 0; x < size.X; x++)
        {
            Vector3I above = boulder.VoxelPos + new Vector3I(left + x, size.Y, 0);
            if (HasPreventsRemovalOrContainerAt(main, tool, above, targetTile, hardmode))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla WorldGen.CanKillTile tile 10 door branch: locked Lihzahrd/temple doors
    /// (style 11 frameY 594..646) cannot be mined; unlocked doors still require no
    /// wall-350 backing and no CanKillTile-blocking tile above the top row.
    /// </summary>
    public static bool CanKillTileForDoor(Main? main, PlacedHouseItem? door)
    {
        if (door == null || door.IsQueuedForDeletion() ||
            !PlacedHouseItem.IsDoorFurniture(door.FurnitureId)) return false;
        if (door.IsDoorLocked) return false;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        for (int x = 0; x < 2; x++)
        {
            for (int y = 0; y < 3; y++)
                if (main.Walls?.HasUnbreakableWallAt(door.VoxelPos + new Vector3I(x, y, 0)) == true)
                    return false;
            if (!CanKillTileSupportAt(main, tool,
                door.VoxelPos + new Vector3I(x, 2, 0), 10, false))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Whether a block requires a specific pickaxe power gate (dungeon bricks below
    /// surface, Ebonstone/Crimstone/Pearlstone, Meteorite, Hellstone in Underworld,
    /// hardmode ores, Chlorophyte/Lihzahrd gates) in the given 3D depth/seed context.
    /// Used by host-authoritative multiplayer validation so clients cannot break
    /// protected tiles without accumulating authorized picks hits.
    /// </summary>
    public static bool RequiresPickPowerGate(string blockId, Vector3I voxelPos)
    {
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        int tileId = Blocks.TileId(blockId);
        if (tileId < 0) return false;
        var context = MiningHitContext.ForVoxel(voxelPos);
        // Pick power 10 is below every vanilla gate threshold; power 1000 passes all.
        // Non-gated tiles always produce >0 at pick 10 (except division-only cases that
        // are themselves gated), so the pair uniquely identifies a gated tile.
        return GetPickaxeDamage(tileId, 10, context) <= 0 &&
               GetPickaxeDamage(tileId, 1000, context) > 0;
    }

    public override void _Ready()
    {
        base._Ready();
        _crackMesh = new BoxMesh { Size = Vector3.One * (Constants.BlockSize * 1.02f) };
        _wallCrackMesh = new QuadMesh { Size = new Vector2(Constants.BlockSize, Constants.BlockSize) };
        var crackImage = LocalAssets.Image("TileCracks")?.GetImage();
        if (crackImage != null)
        {
            if (crackImage.IsCompressed()) crackImage.Decompress();
            crackImage.Convert(Image.Format.Rgba8);
            for (int style = 0; style < 6; style++)
            {
                for (int stage = 0; stage < 4; stage++)
                {
                    var frame = crackImage.GetRegion(new Rect2I(style * 16, stage * 16, 16, 16));
                    var texture = ImageTexture.CreateFromImage(frame);
                    _crackTextures[style, stage] = texture;
                    _crackMaterials[style, stage] = new StandardMaterial3D
                    {
                        AlbedoTexture = texture,
                        AlbedoColor = new Color(0f, 0f, 0f, 1f),
                        // Godot's BoxMesh UVs map its six faces into a 3x2 texture atlas
                        // (U 0..1/3, V 0..1/2 per face); scale back to a full 0..1 frame.
                        Uv1Scale = new Vector3(3f, 2f, 1f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                        CullMode = BaseMaterial3D.CullModeEnum.Back,
                        NoDepthTest = false,
                        RenderPriority = 1,
                    };
                    if (style >= 4) continue;
                    // Wall crack overlays are QuadMesh planes with regular 0..1 face UVs
                    // and only use the 4 normal TileCracks styles (DrawTileCracks crackType 2).
                    _wallCrackMaterials[style, stage] = new StandardMaterial3D
                    {
                        AlbedoTexture = texture,
                        AlbedoColor = new Color(0f, 0f, 0f, 1f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                        CullMode = BaseMaterial3D.CullModeEnum.Back,
                        NoDepthTest = false,
                        RenderPriority = 1,
                    };
                }
            }
        }
    }

    /// <summary>Remove all pending damage/crack state, e.g. after a block is removed.</summary>
    public void ClearBlockDamage(Vector3I voxelPos)
    {
        _damaged.Remove(voxelPos);
        RemoveCrackOverlay(voxelPos);
    }

    public void ClearDeviceDamage(Vector3I voxelPos)
    {
        _deviceDamaged.Remove(voxelPos);
        RemoveDeviceCrackOverlay(voxelPos);
    }

    public void ClearWallDamage(Vector3I solidCell, Vector3I normal)
    {
        var key = new WallFaceKey(solidCell, normal);
        _wallDamaged.Remove(key);
        RemoveWallCrackOverlay(key);
    }

    public void ClearAllWallDamage()
    {
        if (_wallCrackOverlays.Count > 0)
        {
            var keys = new List<WallFaceKey>(_wallCrackOverlays.Keys);
            foreach (var key in keys) RemoveWallCrackOverlay(key);
        }
        _wallDamaged.Clear();
    }

    /// <summary>Clear transient block and wall hit/crack state (late join/world reset).</summary>
    public void ClearAllTransientHits()
    {
        if (_crackOverlays.Count > 0)
        {
            var keys = new List<Vector3I>(_crackOverlays.Keys);
            foreach (var key in keys) RemoveCrackOverlay(key);
        }
        if (_deviceCrackOverlays.Count > 0)
        {
            var keys = new List<Vector3I>(_deviceCrackOverlays.Keys);
            foreach (var key in keys) RemoveDeviceCrackOverlay(key);
        }
        _damaged.Clear();
        _deviceDamaged.Clear();
        ClearAllStationHits();
        ClearAllFurnitureHits();
        ClearAllWallDamage();
    }

    private readonly record struct CrackSurface(bool Crackable, bool TreeCrackSheet);

    /// <summary>
    /// Vanilla DrawTileCracks 54609-54630 visibility: normal solid non-solidTop full
    /// cubes (shape 0) show TileCracks columns 0..3; WorldGen.IsTreeType tile trunks show
    /// straight-trunk cracks using tree columns 4..5; tile 80 cactus and all hammered
    /// halves/slopes (slope()!=0 or halfBrick) never show a crack overlay.
    /// </summary>
    public static bool UsesTreeCrackSheet(string? blockId) => Blocks.IsTreeTrunk(blockId);

    /// <summary>Vanilla DrawTileCracks flag4 style column: 4 + crackStyle / 2 for trees.</summary>
    public static int VisualCrackStyle(int crackStyle, bool treeCrackSheet)
    {
        int normalized = Math.Clamp(crackStyle, 0, 3);
        return treeCrackSheet ? 4 + normalized / 2 : normalized;
    }

    /// <summary>Whether a voxel model can visibly show a vanilla tile crack.</summary>
    public static bool SupportsCrackOverlay(string? blockId, int model)
    {
        if (model <= 0 || string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        // Vanilla TileID 80 Cactus has tileSolid[80] == false and is not in
        // TileID.Sets.IsATreeTrunk, so DrawTileCracks never draws a crack for it.
        if (Blocks.IsCactusBlock(blockId)) return false;
        if (Blocks.IsTreeTrunk(blockId)) return Blocks.ShapeOf(model) == 0;
        return Blocks.IsFullSolidModel(model) && !Blocks.IsCuttableModel(model);
    }

    private static CrackSurface GetCrackSurface(VoxelTerrain terrain, Vector3I voxelPos)
    {
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return new CrackSurface(false, false);
        int model = (int)tool.GetVoxel(voxelPos);
        string blockId = Blocks.Id(model);
        return new CrackSurface(
            SupportsCrackOverlay(blockId, model),
            UsesTreeCrackSheet(blockId));
    }

    private void BroadcastLocalBlockHit(Vector3I voxelPos, int mode, string? toolId, int damage)
    {
        if (damage <= 0) return;
        if (GetParent() is Main main)
            main.Network?.NotifyLocalMiningBlockHit(voxelPos, mode, toolId ?? string.Empty, damage);
    }

    private void BroadcastLocalWallHit(Vector3I solidCell, Vector3I normal, string? toolId, int damage)
    {
        if (damage <= 0) return;
        if (GetParent() is Main main)
            main.Network?.NotifyLocalMiningWallHit(solidCell, normal, toolId ?? string.Empty, damage);
    }

    /// <summary>
    /// Apply a remote peer's block hit damage to the same per-voxel hit state used by local
    /// strikes (vanilla Player.GetOtherPlayersPickTile -> HitTile.AddDamage). Never breaks
    /// the block itself: the host-authoritative voxel edit performs the final removal.
    /// Spawns remote hit dust and refreshes the progressive crack overlay.
    /// </summary>
    public bool ReceiveRemoteBlockHit(VoxelTerrain terrain, Vector3I voxelPos, int damage)
    {
        if (terrain == null || damage <= 0) return false;
        int model;
        using (var tool = terrain.GetVoxelTool())
        {
            if (tool == null) return false;
            model = (int)tool.GetVoxel(voxelPos);
        }
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        var crackSurface = GetCrackSurface(terrain, voxelPos);
        bool crackable = crackSurface.Crackable;
        if (!_damaged.TryGetValue(voxelPos, out var state))
        {
            state = new BlockDamageState
            {
                CrackStyle = NextCrackStyle(),
                Crackable = crackable,
                TreeCrackSheet = crackSurface.TreeCrackSheet,
            };
            _damaged[voxelPos] = state;
        }
        else
        {
            state.Crackable = crackable;
            state.TreeCrackSheet = crackSurface.TreeCrackSheet;
        }
        state.Damage += damage;
        state.TimeToLive = 60;
        // Keep >=100 damage state intact here: host-authoritative removal validation
        // checks it, and local players' later strike will break through AddStrikeDamage.
        SyncCrackOverlay(terrain, voxelPos, state);
        int tileId = Blocks.TileId(blockId);
        Vector3 center = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        MiningDust.Spawn(this, center, tileId, false, blockId);
        return true;
    }

    /// <summary>
    /// Apply a remote peer's wall hammer damage to the wall hit layer for progressive crack
    /// visuals/dust without changing world authority. Mirrors StrikeWall's local 100-damage
    /// clear (the actual wall removal arrives separately from the host).
    /// </summary>
    public bool ReceiveRemoteWallHit(VoxelTerrain terrain, WallSystem walls, Vector3I solidCell, Vector3I normal, int damage)
    {
        if (terrain == null || walls == null || damage <= 0) return false;
        if (!walls.HasWall(solidCell, normal)) return false;
        string wallId = walls.GetWallId(solidCell, normal);
        if (string.IsNullOrEmpty(wallId) || !WallCatalog.TryGetWallId(wallId, out int wallType)) return false;
        var key = new WallFaceKey(solidCell, normal);
        if (!_wallDamaged.TryGetValue(key, out var state))
        {
            state = new WallDamageState { CrackStyle = NextCrackStyle() };
            _wallDamaged[key] = state;
        }
        state.Damage += damage;
        state.TimeToLive = 60;
        bool reached = state.Damage >= 100;
        if (reached)
        {
            _wallDamaged.Remove(key);
            RemoveWallCrackOverlay(key);
        }
        else
        {
            SyncWallCrackOverlay(terrain, solidCell, normal, state);
        }
        Vector3 center = WallFaceCenterWorld(terrain, solidCell, normal);
        MiningDust.SpawnWall(this, center, wallType, reached && WallTypeCanBreak(wallType));
        return true;
    }

    /// <summary>
    /// Apply one pickaxe strike to a voxel. Returns true if the block broke, false if still
    /// cracking or if the tool lacks the required pickaxe power.
    /// </summary>
    public bool StrikeBlock(VoxelTerrain terrain, Vector3I voxelPos, string blockId, string toolId, out bool insufficientPower) =>
        StrikeBlock(terrain, voxelPos, blockId, toolId, out insufficientPower, out _);

    /// <summary>
    /// Apply one pickaxe strike with vanilla DoesPickTargetTransformOnKill / KillTile
    /// (fail:true) transform semantics. When a grass/moss block would reach 100 damage,
    /// the hit is converted into a transform (damage is not added and the block becomes its
    /// base block: Dirt/Mud/Ash/Stone/GrayBrick); non-breaking hits on grass also transform
    /// immediately. <paramref name="transformedBlockId"/> reports the replacement block for
    /// the caller to write to the voxel terrain. Returns true only when the block breaks.
    /// </summary>
    public bool StrikeBlock(
        VoxelTerrain terrain,
        Vector3I voxelPos,
        string blockId,
        string toolId,
        out bool insufficientPower,
        out string? transformedBlockId) =>
        StrikeBlockWithPickPower(terrain, voxelPos, blockId, toolId, GetPickaxePower(toolId),
            out insufficientPower, out transformedBlockId);

    /// <summary>
    /// Apply one pick-style strike using an explicit pick power (vanilla PickTile(x,y,pickPower)).
    /// Used by the Gravedigger's Shovel 3x3 dig action (pickPower 30 / grass strip 100).
    /// </summary>
    public bool StrikeBlockWithPickPower(
        VoxelTerrain terrain,
        Vector3I voxelPos,
        string blockId,
        string toolId,
        int pickPower,
        out bool insufficientPower,
        out string? transformedBlockId)
    {
        insufficientPower = false;
        transformedBlockId = null;
        int tileId = Blocks.TileId(blockId);
        var context = MiningHitContext.ForVoxel(voxelPos);
        int damage = GetPickaxeDamageForBlock(blockId, pickPower, context);
        bool blockedBySupport = damage > 0 &&
            !CanKillTileAt(GetParent() as Main, terrain, voxelPos, blockId);
        if (blockedBySupport) damage = 0;
        Vector3 center = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);

        if (damage <= 0)
        {
            SoundManager.PlayTileImpact(tileId, false, center);
            MiningDust.Spawn(this, center, tileId, false, blockId);
            insufficientPower = !blockedBySupport;
            return false;
        }

        string? transformId = Blocks.PickKillTransformBlockId(blockId);
        if (string.IsNullOrEmpty(transformId) || Blocks.Model(transformId) <= 0)
            transformId = null;

        // Vanilla Player.DoesPickTargetTransformOnKill: if the next hit would reach 100
        // on a transformable tile, zero the incoming damage instead of breaking it.
        if (transformId != null && TransformsOnPickKill(tileId))
        {
            int existingDamage = _damaged.TryGetValue(voxelPos, out var existing) ? existing.Damage : 0;
            if (existingDamage + damage >= 100)
            {
                // Vanilla PickTile calls hitTile.AddDamage(buffer, 0): an existing partial
                // hit keeps its damage, one crack state stays, and no Prune runs (damage=0).
                if (existing != null)
                {
                    existing.TimeToLive = 60;
                    SyncCrackOverlay(terrain, voxelPos, existing);
                }
                SoundManager.PlayTileImpact(tileId, false, center);
                MiningDust.Spawn(this, center, tileId, false, blockId);
                transformedBlockId = transformId;
                return false;
            }
        }

        var crackSurface = GetCrackSurface(terrain, voxelPos);
        bool broke = AddStrikeDamage(terrain, voxelPos, damage,
            crackSurface.Crackable, crackSurface.TreeCrackSheet);
        BroadcastLocalBlockHit(voxelPos, 0, toolId, damage);
        SoundManager.PlayTileImpact(tileId, broke, center);
        MiningDust.Spawn(this, center, tileId, broke, blockId);
        // Vanilla KillTile(fail:true) runs on every non-breaking hit and transforms grass
        // and moss even at partial damage; the HitTile crack state survives on the new block.
        if (!broke && transformId != null && TransformsOnPickKill(tileId))
            transformedBlockId = transformId;
        PruneAfterStrike(terrain);
        return broke;
    }

    /// <summary>
    /// Apply one pickaxe strike to a wiring mechanism using vanilla TileID damage gates and
    /// a separate HitTile layer keyed by the mechanism cell (devices can share a solid cell,
    /// e.g. Actuator on a block). Returns true when the strike applied/accumulated damage;
    /// <paramref name="broke"/> is true when accumulated damage reaches 100.
    /// </summary>
    public bool StrikeWiringDevice(VoxelTerrain terrain, Vector3I voxelPos, string deviceType,
        int pickPower, out bool broke, out bool insufficientPower)
    {
        broke = false;
        insufficientPower = false;
        if (terrain == null || string.IsNullOrEmpty(deviceType)) return false;
        int tileId = TrapStyleForDeviceType(deviceType) >= 0
            ? 137
            : TileIdForWiringDevice(deviceType);
        var context = MiningHitContext.ForVoxel(voxelPos);
        int damage = GetPickaxeDamageForWiringDevice(deviceType, pickPower, context);
        bool blockedBySupport = damage > 0 &&
            !CanKillTileForWiringDeviceAt(GetParent() as Main, terrain, voxelPos, deviceType);
        if (blockedBySupport) damage = 0;
        Vector3 center = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        if (damage <= 0)
        {
            insufficientPower = !blockedBySupport;
            if (tileId > 0)
            {
                SoundManager.PlayTileImpact(tileId, false, center);
                MiningDust.Spawn(this, center, tileId, false, deviceType);
            }
            return false;
        }

        broke = AddDeviceStrikeDamage(terrain, voxelPos, damage);
        if (tileId > 0)
        {
            SoundManager.PlayTileImpact(tileId, broke, center);
            MiningDust.Spawn(this, center, tileId, broke, deviceType);
        }
        PruneAfterStrike(terrain);
        return true;
    }

    /// <summary>Apply one axe strike to a trunk/cactus voxel using vanilla axe damage.</summary>
    public bool StrikeAxe(VoxelTerrain terrain, Vector3I voxelPos, string blockId, string toolId, out bool insufficientPower)
    {
        insufficientPower = false;
        int axePower = GetAxePower(toolId);
        var context = MiningHitContext.ForVoxel(voxelPos);
        int damage = GetAxeDamageForBlock(blockId, axePower, context);
        bool blockedBySupport = damage > 0 &&
            !CanKillTileAt(GetParent() as Main, terrain, voxelPos, blockId);
        if (blockedBySupport) damage = 0;
        // Natural tree trunks use TileID 5 for vanilla sounds/dust; 3D trunk blocks map 191.
        int fxTileId = Blocks.IsTreeTrunk(blockId) ? 5 : Blocks.TileId(blockId);
        Vector3 center = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);

        if (damage <= 0)
        {
            SoundManager.PlayTileImpact(fxTileId, false, center);
            MiningDust.Spawn(this, center, fxTileId, false, blockId);
            insufficientPower = !blockedBySupport;
            return false;
        }

        var crackSurface = GetCrackSurface(terrain, voxelPos);
        bool broke = AddStrikeDamage(terrain, voxelPos, damage,
            crackSurface.Crackable, crackSurface.TreeCrackSheet);
        BroadcastLocalBlockHit(voxelPos, 1, toolId, damage);
        SoundManager.PlayTileImpact(fxTileId, broke, center);
        MiningDust.Spawn(this, center, fxTileId, broke, blockId);
        PruneAfterStrike(terrain);
        return broke;
    }

    /// <summary>
    /// Apply one hammer strike to an existing wall face using vanilla Player.PickWall:
    /// damage = int(hammer * 1.5) accumulated in a separate wall hit layer to 100, with the
    /// same HitTile TTL/decay as blocks. Returns true when the strike was handled (including
    /// cracking hits); <paramref name="broke"/> is true when the wall reached 100 damage and
    /// is permitted to break (boss-gated dungeon/Lihzahrd walls clear damage but stay intact).
    /// </summary>
    public bool StrikeWall(
        VoxelTerrain terrain,
        WallSystem walls,
        Vector3I solidCell,
        Vector3I normal,
        string? toolId,
        out bool broke)
    {
        broke = false;
        if (!walls.HasWall(solidCell, normal)) return false;
        int hammerPower = GetHammerPower(toolId);
        if (hammerPower <= 0) return false;
        if (!walls.CanPlayerSmashWall(solidCell, normal)) return false;
        string wallId = walls.GetWallId(solidCell, normal);
        if (string.IsNullOrEmpty(wallId) || !WallCatalog.TryGetWallId(wallId, out int wallType)) return false;
        int damage = GetHammerWallDamage(hammerPower);
        if (damage <= 0) return false;

        var key = new WallFaceKey(solidCell, normal);
        if (!_wallDamaged.TryGetValue(key, out var state))
        {
            state = new WallDamageState { CrackStyle = NextCrackStyle() };
            _wallDamaged[key] = state;
        }
        state.Damage += damage;
        state.TimeToLive = 60;

        bool canBreak = WallTypeCanBreak(wallType);
        if (state.Damage >= 100)
        {
            _wallDamaged.Remove(key);
            RemoveWallCrackOverlay(key);
            broke = canBreak;
        }
        else
        {
            SyncWallCrackOverlay(terrain, solidCell, normal, state);
        }

        Vector3 center = WallFaceCenterWorld(terrain, solidCell, normal);
        BroadcastLocalWallHit(solidCell, normal, toolId, damage);
        SoundManager.PlayWallImpact(wallType, broke, center);
        MiningDust.SpawnWall(this, center, wallType, broke);
        PruneAfterStrike(terrain);
        return true;
    }

    private bool WallTypeCanBreak(int wallType)
    {
        if (wallType == 87 && GetParent() is Main golemMain && !golemMain.IsBossDefeated("Golem"))
            return false;
        if (WallSystem.IsDungeonWallType(wallType) &&
            GetParent() is Main skeletonMain && !skeletonMain.IsBossDefeated("Skeletron"))
            return false;
        return true;
    }

    /// <summary>World-space center of the visible wall face (slightly in front of the backing face).</summary>
    public static Vector3 WallFaceCenterWorld(VoxelTerrain terrain, Vector3I solidCell, Vector3I normal)
    {
        Vector3 solidCenter = terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f);
        Vector3 facing = terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f + (Vector3)normal * 0.5f) - solidCenter;
        facing = facing.LengthSquared() > 1e-8f ? facing.Normalized() : (Vector3)normal;
        // WallSystem draws the wall face 0.012 outside the backing face; keep the crack
        // quad slightly in front of that plane to avoid z-fighting.
        return solidCenter + facing * (Constants.BlockSize * 0.5f + 0.020f);
    }

    private void SyncWallCrackOverlay(VoxelTerrain terrain, Vector3I solidCell, Vector3I normal, WallDamageState state)
    {
        int stage = CrackStageForDamage(state.Damage);
        var key = new WallFaceKey(solidCell, normal);
        if (stage < 0)
        {
            RemoveWallCrackOverlay(key);
            state.CrackStage = -1;
            return;
        }
        if (!_wallCrackOverlays.TryGetValue(key, out var overlay))
        {
            overlay = new MeshInstance3D
            {
                Name = $"WallCrackOverlay_{solidCell.X}_{solidCell.Y}_{solidCell.Z}_{normal.X}_{normal.Y}_{normal.Z}",
                Mesh = _wallCrackMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(overlay);
            _wallCrackOverlays[key] = overlay;
        }
        overlay.GlobalTransform = new Transform3D(
            WallSystem.WallBasis(normal),
            WallFaceCenterWorld(terrain, solidCell, normal));
        var material = _wallCrackMaterials[state.CrackStyle, stage];
        if (material != null) overlay.MaterialOverride = material;
        overlay.Visible = true;
        state.CrackStage = stage;
    }

    private void RemoveWallCrackOverlay(WallFaceKey key)
    {
        if (!_wallCrackOverlays.Remove(key, out var overlay)) return;
        if (GodotObject.IsInstanceValid(overlay))
        {
            if (overlay.GetParent() == this) RemoveChild(overlay);
            overlay.QueueFree();
        }
    }

    private bool AddStrikeDamage(VoxelTerrain terrain, Vector3I voxelPos, int damage,
        bool crackable, bool treeCrackSheet = false)
    {
        if (!_damaged.TryGetValue(voxelPos, out var state))
        {
            state = new BlockDamageState
            {
                CrackStyle = NextCrackStyle(),
                Crackable = crackable,
                TreeCrackSheet = treeCrackSheet,
            };
            _damaged[voxelPos] = state;
        }
        else
        {
            state.Crackable = crackable;
            state.TreeCrackSheet = treeCrackSheet;
        }
        state.Damage += damage;
        state.TimeToLive = 60;

        if (state.Damage >= 100)
        {
            _damaged.Remove(voxelPos);
            RemoveCrackOverlay(voxelPos);
            return true;
        }

        SyncCrackOverlay(terrain, voxelPos, state);
        return false;
    }

    private bool AddDeviceStrikeDamage(VoxelTerrain terrain, Vector3I voxelPos, int damage)
    {
        if (!_deviceDamaged.TryGetValue(voxelPos, out var state))
        {
            state = new BlockDamageState
            {
                CrackStyle = NextCrackStyle(),
                Crackable = true,
            };
            _deviceDamaged[voxelPos] = state;
        }
        state.Damage += damage;
        state.TimeToLive = 60;
        if (state.Damage >= 100)
        {
            _deviceDamaged.Remove(voxelPos);
            RemoveDeviceCrackOverlay(voxelPos);
            return true;
        }
        SyncDeviceCrackOverlay(terrain, voxelPos, state);
        return false;
    }

    /// <summary>Vanilla HitTile.Clear non-repeating random crack style 0..3.</summary>
    private int NextCrackStyle()
    {
        if (_lastCrackStyle < 0)
        {
            _lastCrackStyle = GD.RandRange(0, 3);
            return _lastCrackStyle;
        }
        int style = GD.RandRange(0, 3);
        int guard = 0;
        while (style == _lastCrackStyle && guard++ < 8)
            style = GD.RandRange(0, 3);
        if (style == _lastCrackStyle)
            style = (_lastCrackStyle + 1) % 4;
        _lastCrackStyle = style;
        return style;
    }

    /// <summary>Vanilla Main.DrawTileCracks 20/40/60/80 damage stage thresholds.</summary>
    public static int CrackStageForDamage(int damage)
    {
        if (damage >= 80) return 3;
        if (damage >= 60) return 2;
        if (damage >= 40) return 1;
        if (damage >= 20) return 0;
        return -1;
    }

    private void SyncCrackOverlay(VoxelTerrain terrain, Vector3I voxelPos, BlockDamageState state)
    {
        int stage = state.Crackable ? CrackStageForDamage(state.Damage) : -1;
        if (stage < 0)
        {
            RemoveCrackOverlay(voxelPos);
            state.CrackStage = -1;
            return;
        }
        if (!_crackOverlays.TryGetValue(voxelPos, out var overlay))
        {
            overlay = new MeshInstance3D
            {
                Name = $"MiningCrackOverlay_{voxelPos.X}_{voxelPos.Y}_{voxelPos.Z}",
                Mesh = _crackMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(overlay);
            _crackOverlays[voxelPos] = overlay;
        }
        overlay.GlobalPosition = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        int visualStyle = VisualCrackStyle(state.CrackStyle, state.TreeCrackSheet);
        var material = _crackMaterials[visualStyle, stage];
        if (material != null) overlay.MaterialOverride = material;
        overlay.Visible = true;
        state.CrackStage = stage;
    }

    private void RemoveCrackOverlay(Vector3I voxelPos)
    {
        if (!_crackOverlays.Remove(voxelPos, out var overlay)) return;
        if (GodotObject.IsInstanceValid(overlay))
        {
            if (overlay.GetParent() == this) RemoveChild(overlay);
            overlay.QueueFree();
        }
    }

    private void SyncDeviceCrackOverlay(VoxelTerrain terrain, Vector3I voxelPos, BlockDamageState state)
    {
        int stage = CrackStageForDamage(state.Damage);
        if (stage < 0)
        {
            RemoveDeviceCrackOverlay(voxelPos);
            state.CrackStage = -1;
            return;
        }
        if (!_deviceCrackOverlays.TryGetValue(voxelPos, out var overlay))
        {
            overlay = new MeshInstance3D
            {
                Name = $"MiningDeviceCrackOverlay_{voxelPos.X}_{voxelPos.Y}_{voxelPos.Z}",
                Mesh = _crackMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(overlay);
            _deviceCrackOverlays[voxelPos] = overlay;
        }
        overlay.GlobalPosition = terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        var material = _crackMaterials[state.CrackStyle, stage];
        if (material != null) overlay.MaterialOverride = material;
        overlay.Visible = true;
        state.CrackStage = stage;
    }

    private void RemoveDeviceCrackOverlay(Vector3I voxelPos)
    {
        if (!_deviceCrackOverlays.Remove(voxelPos, out var overlay)) return;
        if (GodotObject.IsInstanceValid(overlay))
        {
            if (overlay.GetParent() == this) RemoveChild(overlay);
            overlay.QueueFree();
        }
    }

    /// <summary>
    /// Vanilla HitTile.Prune called after a damaging strike: decrements TimeToLive by one
    /// (per strike, not per wall-clock frame) and decays damage below the 48/36/24/12 steps.
    /// Crack stage/style overlays refresh or clear when damage crosses thresholds.
    /// </summary>
    private void PruneAfterStrike(VoxelTerrain terrain)
    {
        if (_damaged.Count > 0)
        {
            List<Vector3I>? expired = null;
            foreach (var (pos, state) in _damaged)
            {
                if (state.TimeToLive <= 1)
                {
                    (expired ??= new()).Add(pos);
                    continue;
                }
                state.TimeToLive--;
                ApplyStrikeDecay(state);
                if (state.Damage < 0)
                {
                    (expired ??= new()).Add(pos);
                    continue;
                }
                SyncCrackOverlay(terrain, pos, state);
            }
            if (expired != null)
            {
                foreach (Vector3I pos in expired)
                {
                    _damaged.Remove(pos);
                    RemoveCrackOverlay(pos);
                }
            }
        }
        if (_deviceDamaged.Count > 0)
        {
            List<Vector3I>? expiredDevices = null;
            foreach (var (pos, state) in _deviceDamaged)
            {
                if (state.TimeToLive <= 1)
                {
                    (expiredDevices ??= new()).Add(pos);
                    continue;
                }
                state.TimeToLive--;
                ApplyDeviceStrikeDecay(state);
                if (state.Damage < 0)
                {
                    (expiredDevices ??= new()).Add(pos);
                    continue;
                }
                SyncDeviceCrackOverlay(terrain, pos, state);
            }
            if (expiredDevices != null)
            {
                foreach (Vector3I pos in expiredDevices)
                {
                    _deviceDamaged.Remove(pos);
                    RemoveDeviceCrackOverlay(pos);
                }
            }
        }
        if (_wallDamaged.Count > 0)
        {
            List<WallFaceKey>? expiredWalls = null;
            foreach (var (key, state) in _wallDamaged)
            {
                if (state.TimeToLive <= 1)
                {
                    (expiredWalls ??= new()).Add(key);
                    continue;
                }
                state.TimeToLive--;
                ApplyStrikeDecay(state);
                if (state.Damage < 0)
                {
                    (expiredWalls ??= new()).Add(key);
                    continue;
                }
                SyncWallCrackOverlay(terrain, key.SolidCell, key.Normal, state);
            }
            if (expiredWalls != null)
            {
                foreach (var key in expiredWalls)
                {
                    _wallDamaged.Remove(key);
                    RemoveWallCrackOverlay(key);
                }
            }
        }
        PruneStationAfterStrike(terrain);
        PruneFurnitureAfterStrike(terrain);
    }

    /// <summary>Vanilla HitTile.Prune per-strike decay steps 48/36/24/12.</summary>
    private static void ApplyStrikeDecay(BlockDamageState state)
    {
        if (state.TimeToLive < 12) state.Damage -= 10;
        else if (state.TimeToLive < 24) state.Damage -= 7;
        else if (state.TimeToLive < 36) state.Damage -= 5;
        else if (state.TimeToLive < 48) state.Damage -= 2;
    }

    private static void ApplyStrikeDecay(WallDamageState state)
    {
        if (state.TimeToLive < 12) state.Damage -= 10;
        else if (state.TimeToLive < 24) state.Damage -= 7;
        else if (state.TimeToLive < 36) state.Damage -= 5;
        else if (state.TimeToLive < 48) state.Damage -= 2;
    }

    private static void ApplyDeviceStrikeDecay(BlockDamageState state)
    {
        if (state.TimeToLive < 12) state.Damage -= 10;
        else if (state.TimeToLive < 24) state.Damage -= 7;
        else if (state.TimeToLive < 36) state.Damage -= 5;
        else if (state.TimeToLive < 48) state.Damage -= 2;
    }

    public int GetBlockDamage(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) ? st.Damage : 0;

    public int GetBlockTimeToLive(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) ? st.TimeToLive : 0;

    public int GetDeviceDamage(Vector3I voxelPos) =>
        _deviceDamaged.TryGetValue(voxelPos, out var st) ? st.Damage : 0;

    public int GetDeviceTimeToLive(Vector3I voxelPos) =>
        _deviceDamaged.TryGetValue(voxelPos, out var st) ? st.TimeToLive : 0;

    public int GetDeviceCrackStage(Vector3I voxelPos) =>
        _deviceDamaged.TryGetValue(voxelPos, out var st) && _deviceCrackOverlays.ContainsKey(voxelPos)
            ? st.CrackStage
            : -1;

    public bool HasDeviceCrackOverlay(Vector3I voxelPos) =>
        _deviceCrackOverlays.ContainsKey(voxelPos);

    /// <summary>Active visible crack stage (0..3) or -1 when hidden/below 20 damage.</summary>
    public int GetCrackStage(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) && _crackOverlays.ContainsKey(voxelPos) ? st.CrackStage : -1;

    public int GetCrackStyle(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) ? st.CrackStyle : -1;

    public int GetCrackVisualStyle(Vector3I voxelPos) =>
        _damaged.TryGetValue(voxelPos, out var st) && st.Crackable
            ? VisualCrackStyle(st.CrackStyle, st.TreeCrackSheet)
            : -1;

    public bool HasCrackOverlay(Vector3I voxelPos) => _crackOverlays.ContainsKey(voxelPos);

    public int GetWallDamage(Vector3I solidCell, Vector3I normal) =>
        _wallDamaged.TryGetValue(new WallFaceKey(solidCell, normal), out var st) ? st.Damage : 0;

    public int GetWallTimeToLive(Vector3I solidCell, Vector3I normal) =>
        _wallDamaged.TryGetValue(new WallFaceKey(solidCell, normal), out var st) ? st.TimeToLive : 0;

    public int GetWallCrackStage(Vector3I solidCell, Vector3I normal) =>
        _wallDamaged.TryGetValue(new WallFaceKey(solidCell, normal), out var st) &&
        _wallCrackOverlays.ContainsKey(new WallFaceKey(solidCell, normal)) ? st.CrackStage : -1;

    public int GetWallCrackStyle(Vector3I solidCell, Vector3I normal) =>
        _wallDamaged.TryGetValue(new WallFaceKey(solidCell, normal), out var st) ? st.CrackStyle : -1;

    public bool HasWallCrackOverlay(Vector3I solidCell, Vector3I normal) =>
        _wallCrackOverlays.ContainsKey(new WallFaceKey(solidCell, normal));
}
