using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>What kind of world target Smart Cursor resolved.</summary>
public enum SmartCursorTargetKind
{
    None,
    MineBlock,
    ChopTree,
    HammerBlock,
    HammerWall,
    PlaceBlock,
    PlacePlatform,
    PlaceTorch,
    PlaceWall,
    PlaceWire,
    CutWire,
    ScoopLiquid,
    CultivateDirt,
    PlantSeed,
    PlantMoss,
    PlantSapling,
    PlantHerb,
    PlantPumpkin,
    MowGrass,
    ToggleActuator,
    PaintBlock,
    PaintWall,
}

/// <summary>Resolved 3D Smart Cursor target for the current frame.</summary>
public readonly struct SmartCursorResult
{
    public bool Showing { get; init; }
    public SmartCursorTargetKind Kind { get; init; }
    public Vector3I VoxelPos { get; init; }
    public Vector3I WallNormal { get; init; }
    public Vector3I? LockedDirection { get; init; }
    public string StepName { get; init; }

    public static SmartCursorResult Empty => new()
    {
        Showing = false,
        Kind = SmartCursorTargetKind.None,
        StepName = string.Empty,
    };
}

/// <summary>Vanilla FindPaintOrCoating result: paint color 1..30 and/or coating 1..2.</summary>
public readonly record struct PaintSelection(int Color, int Coating);

/// <summary>
/// 3D-native replication of vanilla Terraria 1.4.6.2 <c>Terraria.GameContent.SmartCursorHelper</c>.
///
/// Key 3D algorithmic adaptations (VOXEL-SMART-CURSOR-3D-V2):
/// 1. Camera-Ray Spatial Scoring: replaces 2D Euclidean distance to an arbitrary fixed-depth
///    MouseWorld point with angular deviation + perpendicular distance to the camera ray
///    (plus surface-depth alignment when hitting terrain), so the highlight tracks the crosshair
///    smoothly in 3D without snapping to off-axis cells.
/// 2. 3D FOV Gate + Amanatides-Woo DDA Line-of-Sight (LOS): rejects cells behind the camera or
///    occluded behind opaque terrain, preventing through-wall torch/wall placement, through-wall
///    hammering, or locking onto trees behind the player.
/// 3. True 3D DDA Multi-Ray Swept-Body Mining (<c>Step_Pickaxe_MineSolids</c>): steps strictly
///    one voxel axis at a time (matching vanilla <c>Collision.HitLine</c> so diagonal stairs never
///    skip corner blocks), sweeps a 3-block-tall corridor or 2x2 vertical shaft, protects active
///    grappling hook anchor cells (<c>_grappleTargets</c>), and falls back to the directly aimed
///    minable block when the body corridor ahead is already clear.
/// 4. Edge-First Wall Hammering (<c>Step_Hammers</c>): mirrors <c>Collision.HitLineWall</c> and
///    <c>Collision.HitWallSubstep</c> with Demon Altar protection.
/// 5. Bridge-Aware 3D Platforms &amp; Gap-Filling Blocks: biases floor-edge extension for 3D
///    first-person bridging, enforces exact player-hitbox exclusion, and preserves vanilla
///    direction lock + 2-skip continuity for platforms.
/// 6. Fluid-Aware Torches &amp; Empty Bucket Scooping (<c>Step_Torch</c>, <c>Step_EmptyBuckets</c>):
///    blocks non-water torches inside fluids and targets scoopable Water/Lava/Honey pools meeting
///    vanilla's 3x3 &gt; 100/255 volume threshold via <see cref="FluidSystem"/>.
/// </summary>
public sealed partial class SmartCursorHelper
{
    // Vanilla Player.DefaultTileRangeX/Y (accessory bonuses and Item.tileBoost are added
    // per held item by Player.GetTileInteractionRegion).
    public const int BaseReachXZ = Player.DefaultTileRangeX;
    public const int BaseReachY = Player.DefaultTileRangeY;
    public const int TorchSpacingBlocks = 8;

    // 60-degree half-angle cone in front of camera for general 3D Smart Cursor scanning.
    private const float DefaultMinCosFov = 0.50f;
    // Slightly wider 72-degree half-angle cone for bridging right at the player's feet.
    private const float BridgeMinCosFov = 0.30f;

    private static readonly Vector3I[] SixNeighbors =
    [
        Vector3I.Right,
        Vector3I.Left,
        Vector3I.Up,
        Vector3I.Down,
        Vector3I.Back,
        Vector3I.Forward,
    ];

    private static readonly Vector3I[] HorizontalNeighbors =
    [
        Vector3I.Right,
        Vector3I.Left,
        Vector3I.Back,
        Vector3I.Forward,
    ];

    private readonly struct AimContext
    {
        public Vector3 RayOriginLocal { get; init; }
        public Vector3 RayDirLocal { get; init; }
        public Vector3 PlayerWorldPos { get; init; }
        public Vector3 PlayerLocalPos { get; init; }
        public Vector3 PlayerCenterLocal { get; init; }
        public Vector3I PlayerBaseCell { get; init; }
        public float BodyHalfWidthWorld { get; init; }
        public float BodyHalfHeightWorld { get; init; }
        public int FeetY { get; init; }
        public int HeadY { get; init; }
        public Vector3I MinReach { get; init; }
        public Vector3I MaxReach { get; init; }
        public bool HasDirectHit { get; init; }
        public Vector3I ScreenTarget { get; init; }
        public Vector3I ScreenPrev { get; init; }
        public float HitDistLocal { get; init; }
    }

    private Vector3I? _lockedDesiredDirection;
    private Vector3I? _lockedContinuityCoords;
    private bool _lastTargetValid;
    private SmartCursorTargetKind _lastTargetKind = SmartCursorTargetKind.None;
    private Vector3I _lastTargetVoxel;
    private Vector3I _lastTargetNormal;
    private readonly List<Vector3I> _targets = new(64);
    private readonly List<Vector3I> _directions = new(64);
    private readonly List<Vector3I> _torchCells = new(32);
    private readonly HashSet<Vector3I> _grappleTargets = new();
    private readonly Dictionary<Vector3I, (FluidType Type, int Level)> _fluidMap = new(128);

    public Vector3I? LockedDesiredDirection => _lockedDesiredDirection;
    public SmartCursorResult Current { get; private set; } = SmartCursorResult.Empty;

    public void ResetContinuity()
    {
        _lockedDesiredDirection = null;
        _lockedContinuityCoords = null;
    }

    public void Clear()
    {
        ResetContinuity();
        _lastTargetValid = false;
        _lastTargetKind = SmartCursorTargetKind.None;
        _lastTargetVoxel = Vector3I.Zero;
        _lastTargetNormal = Vector3I.Zero;
        Current = SmartCursorResult.Empty;
    }

    /// <summary>
    /// Vanilla <c>SmartCursorHelper.TileTargetDesired()</c>: when continuity is locked
    /// (building platforms), only allow placement on the locked Smart Cursor cell.
    /// </summary>
    public bool TileTargetDesired(Vector3I candidate)
    {
        if (!_lockedContinuityCoords.HasValue)
            return true;
        return Current.Showing && Current.VoxelPos == candidate;
    }

    /// <summary>
    /// Evaluate Smart Cursor for the current frame, mirroring vanilla
    /// <c>SmartCursorHelper.SmartCursorLookup(Player)</c>.
    /// </summary>
    public SmartCursorResult Lookup(
        Player player,
        bool smartCursorWanted,
        bool isUsingItem,
        Vector3 aimOriginWorld,
        Vector3 aimDirWorld,
        bool directInteractBlocksSmartCursor = false,
        bool actuationRodLock = false,
        bool actuationRodLockWantInactive = false)
    {
        Current = SmartCursorResult.Empty;

        string? heldId = player.Inventory.SelectedItem?.ItemId;
        if (!isUsingItem || !smartCursorWanted || !UsingSmartCursorWithContinuity(heldId))
            ResetContinuity();

        if (!smartCursorWanted || player.IsDead || player.MainScene?.Terrain == null || string.IsNullOrEmpty(heldId))
        {
            _lastTargetValid = false;
            return Current;
        }

        var main = player.MainScene;
        var terrain = main.Terrain;
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
        {
            _lastTargetValid = false;
            return Current;
        }

        Vector3 dirWorld = aimDirWorld.LengthSquared() > 1e-6f ? aimDirWorld.Normalized() : -Vector3.Forward;

        // Classify held item capabilities.
        int pickPower = MiningSystem.GetPickaxePower(heldId);
        int axePower = MiningSystem.GetAxePower(heldId);
        int hammerPower = MiningSystem.GetHammerPower(heldId);
        bool isTool = pickPower > 0 || axePower > 0 || hammerPower > 0;
        bool isWallItem = IsWallItem(heldId);
        bool isTorchItem = IsTorchItem(heldId);
        bool isPlatformItem = IsPlatformItem(heldId);
        bool isActuationRod = IsActuationRod(heldId);
        bool isColoredWrench = WiringSystem.WrenchColorIndex(heldId) >= 0;
        bool isMulticolorWrench = heldId is "MulticolorWrench" or "WireKite";
        bool isWireCutter = heldId == "WireCutter";
        bool isRawWire = heldId == "Wire";
        bool isWireItem = isColoredWrench || isMulticolorWrench || isWireCutter || isRawWire;
        bool isEmptyBucket = heldId == "EmptyBucket";
        bool isStaffOfRegrowth = IsStaffOfRegrowth(heldId);
        bool isGrassSeed = IsGrassSeedItem(heldId);
        bool isMoss = IsMossSeedItem(heldId);
        bool isAcorn = IsAcornItem(heldId);
        bool isGemCorn = IsGemCornItem(heldId);
        bool isVanitySapling = IsVanitySaplingItem(heldId);
        bool isHerbSeed = IsHerbSeedItem(heldId);
        bool isClayPot = IsClayPotItem(heldId);
        bool isPlanterBox = IsPlanterBoxItem(heldId);
        bool isPumpkinSeed = IsPumpkinSeedItem(heldId);
        bool isMinecartTrack = IsMinecartTrackItem(heldId);
        bool isActuator = heldId == "Actuator";
        bool isPaintBrush = IsPaintBrush(heldId);
        bool isPaintRoller = IsPaintRoller(heldId);
        bool isPaintScraper = IsPaintScraper(heldId);
        bool isBoulder = IsBoulderItem(heldId);
        bool isPigronata = IsPigronataItem(heldId);
        bool isLawnMower = IsLawnMowerItem(heldId);
        string? placeableBlockId = Blocks.BlockIdFromItem(heldId);
        bool isNormalSolidBlock = !isTool && !isWallItem && !isTorchItem && !isPlatformItem &&
            !isWireItem && !isActuationRod && !isEmptyBucket && !isMinecartTrack && !isActuator &&
            !isStaffOfRegrowth && !isGrassSeed && !isMoss && !isAcorn && !isGemCorn &&
            !isVanitySapling && !isHerbSeed &&
            !isClayPot && !isPlanterBox && !isPumpkinSeed && !isPaintBrush && !isPaintRoller &&
            !isPaintScraper && !isBoulder && !isPigronata && !isLawnMower &&
            placeableBlockId != null && Blocks.Model(placeableBlockId) > 0 && Blocks.Info(placeableBlockId).IsSolid;

        // Vanilla TileReachCheckSettings.Simple.GetTileRegion: Player.tileRangeX/Y
        // (default 5/3 + Toolbox/Extendo/Architect/Hand bonuses, capped at 20 before TB)
        // expanded around the player's occupied tile AABB, with Item.tileBoost + blockRange.
        int smartBoost = Player.ItemTileBoost(heldId) +
            (UsesBlockRangeBoost(heldId) ? player.BlockRangeBlocks : 0);
        player.GetTileInteractionRegion(smartBoost, out Vector3I minReach, out Vector3I maxReach);

        // Player.GlobalPosition sits at the center of CapsuleShape3D (2x2x3 blocks: r=0.45m, h=1.45m).
        float bodyRadiusWorld = player.BodyShape?.Shape is CapsuleShape3D capsuleR ? capsuleR.Radius : 0.45f;
        float halfHeightWorld = player.BodyShape?.Shape is CapsuleShape3D capsule ? capsule.Height * 0.5f : 0.725f;
        float halfHeightBlocks = halfHeightWorld / Constants.BlockSize;
        Vector3 playerLocal = terrain.ToLocal(player.GlobalPosition);
        Vector3 playerCenterLocal = playerLocal;
        int feetY = Mathf.FloorToInt(playerLocal.Y - halfHeightBlocks + 0.05f);
        int headY = Mathf.FloorToInt(playerLocal.Y + halfHeightBlocks - 0.05f);
        Vector3I playerBaseCell = new(Mathf.FloorToInt(playerLocal.X), feetY, Mathf.FloorToInt(playerLocal.Z));
        Vector3I centerCell = (Vector3I)playerCenterLocal.Floor();

        Vector3 rayOriginLocal = terrain.ToLocal(aimOriginWorld);
        Vector3 rayDirLocal = (terrain.ToLocal(aimOriginWorld + dirWorld) - rayOriginLocal).Normalized();

        float maxRayWorld = (MaxRegionExtentFromPoint(rayOriginLocal, minReach, maxReach) + 1.5f) *
            Constants.BlockSize;
        using var directHit = tool.Raycast(aimOriginWorld, dirWorld, maxRayWorld);
        bool hasDirectHit = directHit != null;
        Vector3I screenTarget = hasDirectHit ? directHit!.Position : centerCell;
        Vector3I screenPrev = hasDirectHit ? directHit!.PreviousPosition : centerCell;
        float hitDistLocal = hasDirectHit
            ? (((Vector3)screenTarget + Vector3.One * 0.5f) - rayOriginLocal).Dot(rayDirLocal)
            : Math.Min(Math.Max(player.TileRangeX + smartBoost, player.TileRangeY + smartBoost), 6);

        var ctx = new AimContext
        {
            RayOriginLocal = rayOriginLocal,
            RayDirLocal = rayDirLocal,
            PlayerWorldPos = player.GlobalPosition,
            PlayerLocalPos = playerLocal,
            PlayerCenterLocal = playerCenterLocal,
            PlayerBaseCell = playerBaseCell,
            BodyHalfWidthWorld = bodyRadiusWorld + 0.1f,
            BodyHalfHeightWorld = halfHeightWorld + 0.05f,
            FeetY = feetY,
            HeadY = headY,
            MinReach = minReach,
            MaxReach = maxReach,
            HasDirectHit = hasDirectHit,
            ScreenTarget = screenTarget,
            ScreenPrev = screenPrev,
            HitDistLocal = MathF.Max(0.5f, hitDistLocal),
        };

        // Vanilla IsHoveringOverAnInteractableTileThatBlocksSmartCursor:
        // Reject when aiming directly at a Smart Interact blocking object (Node3D chest/door/pylon/etc.)
        // or a minecart track voxel inside reach.
        if (directInteractBlocksSmartCursor ||
            (hasDirectHit && InBounds(screenTarget, minReach, maxReach) &&
             IsInteractableTileBlockingSmartCursor(main, tool, screenTarget, screenPrev)))
        {
            _lastTargetValid = false;
            return Current;
        }

        // Collect active grappling hook anchor cells so pickaxe never mines out the player's own grapple anchor.
        PopulateGrappleTargets(player, terrain);

        try
        {
            // Exact vanilla SmartCursorLookup step priority order:
            if (!GameSettings.SmartAxeAfterPickaxe && axePower > 0 &&
                StepAxe(tool, ctx, out var axeTarget))
            {
                return SetResult(SmartCursorTargetKind.ChopTree, axeTarget, Vector3I.Zero, "Step_Axe");
            }

            if (isTool && hasDirectHit &&
                StepForceCursorToAnyMinableThing(tool, main, ctx, pickPower, axePower, hammerPower, out var forcedKind))
            {
                return SetResult(forcedKind, screenTarget, Vector3I.Zero, "Step_ForceCursorToAnyMinableThing");
            }

            if (pickPower > 0 &&
                StepPickaxeMineShinies(tool, main, ctx, pickPower, out var shinyTarget))
            {
                return SetResult(SmartCursorTargetKind.MineBlock, shinyTarget, Vector3I.Zero, "Step_Pickaxe_MineShinies");
            }

            if (pickPower > 0 &&
                StepPickaxeMineSolids(tool, main, ctx, pickPower, out var solidTarget))
            {
                return SetResult(SmartCursorTargetKind.MineBlock, solidTarget, Vector3I.Zero, "Step_Pickaxe_MineSolids");
            }

            if (GameSettings.SmartAxeAfterPickaxe && axePower > 0 &&
                StepAxe(tool, ctx, out axeTarget))
            {
                return SetResult(SmartCursorTargetKind.ChopTree, axeTarget, Vector3I.Zero, "Step_Axe");
            }

            if (isColoredWrench && main.Wiring != null &&
                StepColoredWrenches(tool, main, player, ctx, heldId, out var colorWireTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceWire, colorWireTarget, Vector3I.Zero, "Step_ColoredWrenches");
            }

            if (isMulticolorWrench && main.Wiring != null &&
                StepMulticolorWrench(tool, main, player, ctx, out var multiWireTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceWire, multiWireTarget, Vector3I.Zero, "Step_MulticolorWrench");
            }

            if (hammerPower > 0 &&
                StepHammers(tool, main, ctx, hammerPower, out var hammerKind, out var hammerPos, out var hammerNormal))
            {
                return SetResult(hammerKind, hammerPos, hammerNormal, "Step_Hammers");
            }

            if (isActuationRod && main.Wiring != null &&
                StepActuationRod(tool, main, ctx, actuationRodLock, actuationRodLockWantInactive, out var actuationTarget))
            {
                return SetResult(SmartCursorTargetKind.ToggleActuator, actuationTarget, Vector3I.Zero, "Step_ActuationRod");
            }

            if (isWireCutter && main.Wiring != null &&
                StepWireCutter(tool, main, ctx, out var cutWireTarget))
            {
                return SetResult(SmartCursorTargetKind.CutWire, cutWireTarget, Vector3I.Zero, "Step_WireCutter");
            }

            if (isPlatformItem &&
                StepPlatforms(tool, main, ctx, out var platformTarget))
            {
                return SetResult(SmartCursorTargetKind.PlacePlatform, platformTarget, Vector3I.Zero, "Step_Platforms");
            }

            if (isMinecartTrack &&
                StepMinecartTracks(tool, main, ctx, heldId, out var trackTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, trackTarget, Vector3I.Zero, "Step_MinecartTracks");
            }

            if (isWallItem && main.Walls != null &&
                StepWalls(tool, main, ctx, out var wallSolid, out var wallNormal))
            {
                return SetResult(SmartCursorTargetKind.PlaceWall, wallSolid, wallNormal, "Step_Walls");
            }

            if (isPumpkinSeed &&
                StepPumpkinSeeds(tool, main, ctx, out var pumpkinTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantPumpkin, pumpkinTarget, Vector3I.Zero, "Step_PumpkinSeeds");
            }

            if (isGrassSeed &&
                StepGrassSeeds(tool, main, ctx, heldId, out var grassSeedTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantSeed, grassSeedTarget, Vector3I.Zero, "Step_GrassSeeds");
            }

            if (isMoss &&
                StepMoss(tool, main, ctx, out var mossTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantMoss, mossTarget, Vector3I.Zero, "Step_Moss");
            }

            if (isPigronata &&
                StepPigronata(tool, main, ctx, out var pigTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, pigTarget, Vector3I.Zero, "Step_Pigronata");
            }

            if (isBoulder &&
                StepBoulders(tool, main, ctx, out var boulderTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, boulderTarget, Vector3I.Zero, "Step_Boulders");
            }

            if (isTorchItem &&
                StepTorch(tool, main, ctx, heldId, out var torchTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceTorch, torchTarget, Vector3I.Zero, "Step_Torch");
            }

            if (isLawnMower &&
                StepLawnMower(tool, main, ctx, out var mowTarget))
            {
                return SetResult(SmartCursorTargetKind.MowGrass, mowTarget, Vector3I.Zero, "Step_LawnMower");
            }

            if (isNormalSolidBlock && GameSettings.SmartBlocksEnabled &&
                StepBlocksLines(tool, main, ctx, out var blockTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, blockTarget, Vector3I.Zero, "Step_BlocksLines");
            }

            if (isPaintRoller && main.Walls != null &&
                StepPaintRoller(tool, main, ctx, heldId, out var paintWallSolid, out var paintWallNormal))
            {
                return SetResult(SmartCursorTargetKind.PaintWall, paintWallSolid, paintWallNormal, "Step_PaintRoller");
            }

            if (isPaintBrush &&
                StepPaintBrush(tool, main, ctx, heldId, out var paintBlockTarget))
            {
                return SetResult(SmartCursorTargetKind.PaintBlock, paintBlockTarget, Vector3I.Zero, "Step_PaintBrush");
            }

            if (isPaintScraper &&
                StepPaintScraper(tool, main, ctx, heldId, out var scrapeTarget, out var scrapeNormal, out bool scrapeWall))
            {
                return SetResult(scrapeWall ? SmartCursorTargetKind.PaintWall : SmartCursorTargetKind.PaintBlock,
                    scrapeTarget, scrapeNormal, "Step_PaintScrapper");
            }

            if (isAcorn &&
                StepAcorns(tool, main, ctx, heldId, out var acornTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantSapling, acornTarget, Vector3I.Zero, "Step_Acorns");
            }

            if ((isGemCorn || isVanitySapling) &&
                StepGemCorns(tool, main, ctx, heldId, out var gemCornTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantSapling, gemCornTarget, Vector3I.Zero, "Step_GemCorns");
            }

            if (isEmptyBucket && main.FluidSystem != null &&
                StepEmptyBuckets(tool, main, ctx, out var liquidTarget))
            {
                return SetResult(SmartCursorTargetKind.ScoopLiquid, liquidTarget, Vector3I.Zero, "Step_EmptyBuckets");
            }

            if (isActuator && main.Wiring != null &&
                StepActuators(tool, main, ctx, out var actuatorTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, actuatorTarget, Vector3I.Zero, "Step_Actuators");
            }

            if (isHerbSeed &&
                StepAlchemySeeds(tool, main, ctx, heldId, out var herbTarget))
            {
                return SetResult(SmartCursorTargetKind.PlantHerb, herbTarget, Vector3I.Zero, "Step_AlchemySeeds");
            }

            if (isPlanterBox &&
                StepPlanterBox(tool, main, ctx, out var planterTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, planterTarget, Vector3I.Zero, "Step_PlanterBox");
            }

            if (isClayPot &&
                StepClayPots(tool, main, ctx, out var potTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceBlock, potTarget, Vector3I.Zero, "Step_ClayPots");
            }

            if (isStaffOfRegrowth &&
                StepStaffOfRegrowth(tool, main, ctx, out var regrowthTarget))
            {
                return SetResult(SmartCursorTargetKind.CultivateDirt, regrowthTarget, Vector3I.Zero, "Step_StaffOfRegrowth");
            }

            if (isRawWire && main.Wiring != null &&
                StepWire(tool, main, ctx, out var wireTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceWire, wireTarget, Vector3I.Zero, "Step_Wire");
            }
        }
        finally
        {
            _grappleTargets.Clear();
        }

        _lastTargetValid = false;
        return Current;
    }

    private SmartCursorResult SetResult(SmartCursorTargetKind kind, Vector3I pos, Vector3I normal, string stepName)
    {
        _lastTargetValid = true;
        _lastTargetKind = kind;
        _lastTargetVoxel = pos;
        _lastTargetNormal = normal;
        Current = new SmartCursorResult
        {
            Showing = true,
            Kind = kind,
            VoxelPos = pos,
            WallNormal = normal,
            LockedDirection = _lockedDesiredDirection,
            StepName = stepName,
        };
        return Current;
    }

    private void PopulateGrappleTargets(Player player, VoxelTerrain terrain)
    {
        _grappleTargets.Clear();
        if (player.SpecialEquip == null || !player.SpecialEquip.IsGrappling)
            return;

        Vector3 anchorLocal = terrain.ToLocal(player.SpecialEquip.GrappleAnchor);
        Vector3I anchorCell = (Vector3I)anchorLocal.Floor();
        _grappleTargets.Add(anchorCell);
        // The hook tip rests on the surface of the latched solid voxel; protect immediate touching cells too.
        Vector3 frac = anchorLocal - (Vector3)anchorCell;
        if (frac.X < 0.15f) _grappleTargets.Add(anchorCell + Vector3I.Left);
        if (frac.X > 0.85f) _grappleTargets.Add(anchorCell + Vector3I.Right);
        if (frac.Y < 0.15f) _grappleTargets.Add(anchorCell + Vector3I.Down);
        if (frac.Y > 0.85f) _grappleTargets.Add(anchorCell + Vector3I.Up);
        if (frac.Z < 0.15f) _grappleTargets.Add(anchorCell + Vector3I.Forward);
        if (frac.Z > 0.85f) _grappleTargets.Add(anchorCell + Vector3I.Back);
    }

    // ── 3D Ray Scoring & Amanatides-Woo DDA Line-of-Sight ────────────────────────

    /// <summary>
    /// Score a 3D candidate point against the camera ray. Returns <c>false</c> if the point lies
    /// behind the camera or outside the allowed FOV cone. Lower score = tighter alignment with
    /// the player's crosshair and expected surface depth.
    /// </summary>
    private static bool TryScoreCandidate(
        in AimContext ctx,
        Vector3 pointLocal,
        out float score,
        float minCosFov = DefaultMinCosFov,
        bool useDepthHint = true)
    {
        score = float.PositiveInfinity;
        Vector3 toPoint = pointLocal - ctx.RayOriginLocal;
        float distSq = toPoint.LengthSquared();
        if (distSq < 1e-4f)
            return false;

        float t = toPoint.Dot(ctx.RayDirLocal);
        if (t <= 0.15f)
            return false;

        float dist = MathF.Sqrt(distSq);
        float cosAngle = t / dist;
        if (cosAngle < minCosFov)
            return false;

        float perpSq = MathF.Max(0f, distSq - t * t);
        float perp = MathF.Sqrt(perpSq);
        float sinAngle = perp / dist;

        if (useDepthHint && ctx.HasDirectHit)
        {
            // When aiming at a surface, strongly track the crosshair ray AND favor cells near hit depth.
            score = sinAngle * 4.5f + perp * 0.85f + MathF.Abs(t - ctx.HitDistLocal) * 0.28f;
        }
        else
        {
            // When aiming into open air, hug the crosshair ray tightly and prefer nearer targets.
            score = sinAngle * 5.0f + perp * 0.90f + t * 0.14f;
        }
        return true;
    }

    /// <summary>
    /// Strict single-axis 3D voxel DDA (Amanatides-Woo) checking that no opaque solid non-platform
    /// voxel lies strictly between <paramref name="originLocal"/> and <paramref name="targetCell"/>.
    /// </summary>
    public static bool HasLineOfSight(VoxelTool tool, Vector3 originLocal, Vector3I targetCell)
    {
        Vector3 endLocal = (Vector3)targetCell + Vector3.One * 0.5f;
        Vector3 delta = endLocal - originLocal;
        float len = delta.Length();
        if (len < 0.05f) return true;

        Vector3 dir = delta / len;
        Vector3I cur = (Vector3I)originLocal.Floor();
        if (cur == targetCell) return true;

        int stepX = MathF.Sign(dir.X);
        int stepY = MathF.Sign(dir.Y);
        int stepZ = MathF.Sign(dir.Z);

        float tDeltaX = stepX != 0 ? MathF.Abs(1f / dir.X) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / dir.Y) : float.PositiveInfinity;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(1f / dir.Z) : float.PositiveInfinity;

        float tMaxX = stepX > 0 ? (cur.X + 1f - originLocal.X) * tDeltaX
            : stepX < 0 ? (originLocal.X - cur.X) * tDeltaX : float.PositiveInfinity;
        float tMaxY = stepY > 0 ? (cur.Y + 1f - originLocal.Y) * tDeltaY
            : stepY < 0 ? (originLocal.Y - cur.Y) * tDeltaY : float.PositiveInfinity;
        float tMaxZ = stepZ > 0 ? (cur.Z + 1f - originLocal.Z) * tDeltaZ
            : stepZ < 0 ? (originLocal.Z - cur.Z) * tDeltaZ : float.PositiveInfinity;

        const int maxSteps = 48;
        for (int i = 0; i < maxSteps; i++)
        {
            if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
            {
                cur.X += stepX;
                tMaxX += tDeltaX;
            }
            else if (tMaxY <= tMaxZ)
            {
                cur.Y += stepY;
                tMaxY += tDeltaY;
            }
            else
            {
                cur.Z += stepZ;
                tMaxZ += tDeltaZ;
            }

            if (cur == targetCell)
                return true;

            int model = (int)tool.GetVoxel(cur);
            if (model > 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                return false;
        }

        return false;
    }

    /// <summary>
    /// Strict single-axis 3D DDA traversal from <paramref name="startCell"/> along continuous
    /// direction <paramref name="dir"/> (matching vanilla <c>Collision.HitLine</c> so diagonal
    /// lines never skip corner voxels). Returns the first solid minable non-grappled block hit.
    /// </summary>
    private bool TraceFirstSolid3D(
        VoxelTool tool,
        Main main,
        Vector3I startCell,
        Vector3 dir,
        Vector3I minReach,
        Vector3I maxReach,
        int pickPower,
        out Vector3I hit)
    {
        hit = default;
        if (dir.LengthSquared() < 1e-6f) return false;
        dir = dir.Normalized();

        Vector3I cur = startCell;
        int stepX = MathF.Sign(dir.X);
        int stepY = MathF.Sign(dir.Y);
        int stepZ = MathF.Sign(dir.Z);

        float tDeltaX = stepX != 0 ? MathF.Abs(1f / dir.X) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / dir.Y) : float.PositiveInfinity;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(1f / dir.Z) : float.PositiveInfinity;

        // Start from center of startCell (offset 0.5 along each axis).
        float tMaxX = stepX != 0 ? 0.5f * tDeltaX : float.PositiveInfinity;
        float tMaxY = stepY != 0 ? 0.5f * tDeltaY : float.PositiveInfinity;
        float tMaxZ = stepZ != 0 ? 0.5f * tDeltaZ : float.PositiveInfinity;

        int maxSteps = (maxReach.X - minReach.X) + (maxReach.Y - minReach.Y) + (maxReach.Z - minReach.Z) + 2;
        for (int s = 0; s < maxSteps; s++)
        {
            // Symmetric X/Z vs Y tie-breaking so ±Z diagonals behave identically to ±X diagonals:
            // - Digging diagonally down (stepY < 0): advance horizontal axes first on ties (walkable stairs).
            // - Digging diagonally up (stepY > 0): advance Y first on ties (open ceiling headroom first).
            bool pickY;
            if (stepY < 0)
                pickY = tMaxY + 1e-4f < tMaxX && tMaxY + 1e-4f < tMaxZ;
            else if (stepY > 0)
                pickY = tMaxY <= tMaxX + 1e-4f && tMaxY <= tMaxZ + 1e-4f;
            else
                pickY = tMaxY < tMaxX && tMaxY < tMaxZ;

            if (pickY)
            {
                cur.Y += stepY;
                tMaxY += tDeltaY;
            }
            else if (tMaxX <= tMaxZ)
            {
                cur.X += stepX;
                tMaxX += tDeltaX;
            }
            else
            {
                cur.Z += stepZ;
                tMaxZ += tDeltaZ;
            }

            if (!InBounds(cur, minReach, maxReach))
                return false;

            int model = (int)tool.GetVoxel(cur);
            if (model <= 0) continue;
            if (!Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model))
                continue;
            if (_grappleTargets.Contains(cur))
                continue;
            if (!CanMineVoxelWithPickaxe(main, tool, cur, model, pickPower))
                return false;

            hit = cur;
            return true;
        }

        return false;
    }

    // ── Item Classification Helpers ──────────────────────────────────────────────

    private static bool UsingSmartCursorWithContinuity(string? itemId) =>
        IsPlatformItem(itemId);

    public static bool IsPlatformItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        string? blockId = Blocks.BlockIdFromItem(itemId);
        if (blockId == null) return false;
        int model = Blocks.Model(blockId);
        return model > 0 && Blocks.IsPlatformModel(model);
    }

    public static bool IsTorchItem(string? itemId) =>
        TorchGodCatalog.IsTorchItem(itemId);

    public static bool IsWaterTorch(string? itemId) =>
        TorchGodCatalog.IsWaterTorchItem(itemId);

    public static bool IsWallItem(string? itemId) => WallCatalog.IsWallItem(itemId);

    public static bool IsWireToolItem(string? itemId) => itemId is
        "Wire" or "Wrench" or "BlueWrench" or "GreenWrench" or "YellowWrench" or
        "MulticolorWrench" or "WireCutter" or "ActuationRod" or "WireKite";

    public static bool IsActuationRod(string? itemId) => itemId == "ActuationRod";

    public static bool IsStaffOfRegrowth(string? itemId) => itemId is "StaffofRegrowth" or "AcornAxe";

    public static bool IsGrassSeedItem(string? itemId) => itemId is
        "GrassSeeds" or "CorruptSeeds" or "HallowedSeeds" or "MushroomGrassSeeds" or
        "JungleGrassSeeds" or "CrimsonSeeds" or "AshGrassSeeds";

    public static string? GrassBlockForSeed(string? itemId) => itemId switch
    {
        "GrassSeeds" or "HallowedSeeds" => itemId == "HallowedSeeds" ? "HallowedGrass" : "Grass",
        "CorruptSeeds" => "CorruptGrass",
        "CrimsonSeeds" => "CrimsonGrass",
        "MushroomGrassSeeds" => "MushroomGrass",
        "JungleGrassSeeds" => "JungleGrass",
        "AshGrassSeeds" => "AshGrass",
        _ => null,
    };

    private static bool GrassSeedAllowsBase(string? itemId, string baseBlockId) => itemId switch
    {
        "GrassSeeds" or "HallowedSeeds" => baseBlockId == "Dirt",
        "CorruptSeeds" or "CrimsonSeeds" => baseBlockId is "Dirt" or "Mud",
        "MushroomGrassSeeds" or "JungleGrassSeeds" => baseBlockId == "Mud",
        "AshGrassSeeds" => baseBlockId == "AshBlock",
        _ => false,
    };

    public static bool IsMossSeedItem(string? itemId) => itemId is
        "GreenMoss" or "BrownMoss" or "RedMoss" or "BlueMoss" or "PurpleMoss" or "LavaMoss" or
        "KryptonMoss" or "XenonMoss" or "ArgonMoss" or "VioletMoss" or "RainbowMoss";

    public static bool IsHerbSeedItem(string? itemId) => itemId is
        "DaybloomSeeds" or "MoonglowSeeds" or "BlinkrootSeeds" or "DeathweedSeeds" or
        "WaterleafSeeds" or "FireblossomSeeds" or "ShiverthornSeeds";

    public static bool IsAcornItem(string? itemId) => itemId == "Acorn";

    public static bool IsGemCornItem(string? itemId) => itemId is
        "GemTreeTopazSeed" or "GemTreeAmethystSeed" or "GemTreeSapphireSeed" or
        "GemTreeEmeraldSeed" or "GemTreeRubySeed" or "GemTreeDiamondSeed" or "GemTreeAmberSeed";

    public static bool IsVanitySaplingItem(string? itemId) => itemId is
        "VanityTreeSakuraSeed" or "VanityTreeYellowWillowSeed";

    public static bool IsSaplingItem(string? itemId) =>
        IsAcornItem(itemId) || IsGemCornItem(itemId) || IsVanitySaplingItem(itemId);

    public static bool IsPumpkinSeedItem(string? itemId) => itemId == "PumpkinSeed";

    public static bool IsClayPotItem(string? itemId) => itemId == "ClayPot";

    public static bool IsPlanterBoxItem(string? itemId) => itemId is
        "DayBloomPlanterBox" or "MoonglowPlanterBox" or "CorruptPlanterBox" or "CrimsonPlanterBox" or
        "BlinkrootPlanterBox" or "WaterleafPlanterBox" or "ShiverthornPlanterBox" or "FireBlossomPlanterBox";

    public static bool IsMinecartTrackItem(string? itemId) => itemId is
        "MinecartTrack" or "PressureTrack" or "BoosterTrack";

    public static bool IsPaintBrush(string? itemId) => itemId is "Paintbrush" or "SpectrePaintbrush";

    public static bool IsPaintRoller(string? itemId) => itemId is "PaintRoller" or "SpectrePaintRoller";

    public static bool IsPaintScraper(string? itemId) => itemId is "PaintScraper" or "SpectrePaintScraper";

    public static bool IsBoulderItem(string? itemId) => itemId is
        "Boulder" or "BouncyBoulder" or "LifeCrystalBoulder" or "RainbowBoulder" or "Poulder" or
        "LavaBoulder" or "SpiderBoulder" or "Ghoulder";

    public static bool IsPigronataItem(string? itemId) => itemId == "Pigronata";

    public static bool IsLawnMowerItem(string? itemId) => itemId == "LawnMower";

    /// <summary>Vanilla FindPaintOrCoating: ammo slots first, then main inventory.</summary>
    public static PaintSelection ResolvePaintSelection(Player player)
    {
        var slot = WorldPaint.FindPaintOrCoating(player.Inventory);
        if (slot != null && WorldPaint.TryGetPaintForItem(slot.ItemId, out int color, out int coating))
            return new PaintSelection(color, coating);
        return default;
    }

    /// <summary>Vanilla TryFindingPaintInplayerInventory coating component.</summary>
    public static int ResolvePaintCoating(Player player) => ResolvePaintSelection(player).Coating;

    /// <summary>
    /// Vanilla SmartCursorHelper.SmartCursorLookup: blockRange is added to TB only for
    /// Item.createWall/createTile/tileWand placement items (not tools or paint/buckets).
    /// </summary>
    private static bool UsesBlockRangeBoost(string? heldId)
    {
        if (string.IsNullOrEmpty(heldId)) return false;
        return Blocks.BlockIdFromItem(heldId) != null ||
            WallCatalog.IsWallItem(heldId) ||
            TorchGodCatalog.IsTorchItem(heldId) ||
            PlacedHouseItem.HasModel(heldId) ||
            MoonBossTrophyCatalog.TryGet(heldId, out _) ||
            PylonTypes.TypeForItem(heldId) != null ||
            PlacedHouseItem.IsFishingCrate(heldId) ||
            MossConversionSystem.IsMossItem(heldId) ||
            heldId == "Actuator" ||
            IsPlatformItem(heldId) || IsMinecartTrackItem(heldId) ||
            IsGrassSeedItem(heldId) || IsMossSeedItem(heldId) || IsSaplingItem(heldId) ||
            IsHerbSeedItem(heldId) || IsPumpkinSeedItem(heldId) || IsClayPotItem(heldId) ||
            IsPlanterBoxItem(heldId) || IsBoulderItem(heldId) || IsPigronataItem(heldId) ||
            IsStaffOfRegrowth(heldId) ||
            (WiringSystem.IsWiringPlacementItem(heldId) && !WiringSystem.IsWiringToolItem(heldId));
    }

    private static float MaxRegionExtentFromPoint(Vector3 origin, Vector3I min, Vector3I max)
    {
        float dx = MathF.Max(MathF.Abs(origin.X - min.X), MathF.Abs(origin.X - (max.X + 1)));
        float dy = MathF.Max(MathF.Abs(origin.Y - min.Y), MathF.Abs(origin.Y - (max.Y + 1)));
        float dz = MathF.Max(MathF.Abs(origin.Z - min.Z), MathF.Abs(origin.Z - (max.Z + 1)));
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static bool InBounds(Vector3I p, Vector3I min, Vector3I max) =>
        p.X >= min.X && p.X <= max.X &&
        p.Y >= min.Y && p.Y <= max.Y &&
        p.Z >= min.Z && p.Z <= max.Z;

    private static bool OverlapsPlayerBody(Main main, in AimContext ctx, Vector3I voxelPos)
    {
        // Exact match with Player.PlaceSelectedBlockAt body overlap rejection.
        Vector3 worldCenter = main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        Vector3 delta = worldCenter - ctx.PlayerWorldPos;
        return MathF.Abs(delta.X) < ctx.BodyHalfWidthWorld && MathF.Abs(delta.Z) < ctx.BodyHalfWidthWorld &&
               delta.Y > -ctx.BodyHalfHeightWorld && delta.Y < ctx.BodyHalfHeightWorld;
    }

    private static bool IsInteractableTileBlockingSmartCursor(Main main, VoxelTool tool, Vector3I hitCell, Vector3I prevCell)
    {
        if (PlacedChest.At(main, hitCell) != null || PlacedChest.At(main, prevCell) != null)
            return true;
        if (PlacedHouseItem.DoorAt(main, hitCell) != null || PlacedHouseItem.DoorAt(main, prevCell) != null)
            return true;
        int hitModel = (int)tool.GetVoxel(hitCell);
        if (hitModel > 0 && Blocks.IsTrackModel(hitModel))
            return true;
        return false;
    }
}
