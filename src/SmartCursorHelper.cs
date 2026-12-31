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
public sealed class SmartCursorHelper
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
        Vector3 aimDirWorld)
    {
        Current = SmartCursorResult.Empty;

        string? heldId = player.Inventory.SelectedItem?.ItemId;
        if (!isUsingItem || !smartCursorWanted || !UsingSmartCursorWithContinuity(heldId))
            ResetContinuity();

        if (!smartCursorWanted || player.IsDead || player.MainScene?.Terrain == null || string.IsNullOrEmpty(heldId))
            return Current;

        var main = player.MainScene;
        var terrain = main.Terrain;
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
            return Current;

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
        bool isWireItem = IsWireToolItem(heldId) && !isActuationRod;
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
        if (hasDirectHit && InBounds(screenTarget, minReach, maxReach) &&
            IsInteractableTileBlockingSmartCursor(main, screenTarget, screenPrev))
        {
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

            if (hammerPower > 0 &&
                StepHammers(tool, main, ctx, hammerPower, out var hammerKind, out var hammerPos, out var hammerNormal))
            {
                return SetResult(hammerKind, hammerPos, hammerNormal, "Step_Hammers");
            }

            if (isActuationRod && main.Wiring != null &&
                StepActuationRod(tool, main, ctx, out var actuationTarget))
            {
                return SetResult(SmartCursorTargetKind.ToggleActuator, actuationTarget, Vector3I.Zero, "Step_ActuationRod");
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

            if (isWireItem && main.Wiring != null &&
                StepWire(tool, main, ctx, out var wireTarget))
            {
                return SetResult(SmartCursorTargetKind.PlaceWire, wireTarget, Vector3I.Zero, "Step_Wire");
            }
        }
        finally
        {
            _grappleTargets.Clear();
        }

        return Current;
    }

    private SmartCursorResult SetResult(SmartCursorTargetKind kind, Vector3I pos, Vector3I normal, string stepName)
    {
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

    private static bool IsInteractableTileBlockingSmartCursor(Main main, Vector3I hitCell, Vector3I prevCell)
    {
        if (PlacedChest.At(main, hitCell) != null || PlacedChest.At(main, prevCell) != null)
            return true;
        if (PlacedHouseItem.DoorAt(main, hitCell) != null || PlacedHouseItem.DoorAt(main, prevCell) != null)
            return true;
        return false;
    }

    private static bool CanMineVoxelWithPickaxe(Main main, VoxelTool tool, Vector3I cell, int model, int pickPower)
    {
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (blockId == "Air" || Blocks.IsTreeTrunk(blockId)) return false;
        if (!MiningSystem.CanKillTileAt(main, tool, cell, blockId)) return false;
        var context = MiningSystem.MiningHitContext.ForVoxel(cell);
        return MiningSystem.GetPickaxeDamageForBlock(blockId, pickPower, context) > 0;
    }

    // ── Step_ForceCursorToAnyMinableThing ────────────────────────────────────────

    private static bool StepForceCursorToAnyMinableThing(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        int pickPower,
        int axePower,
        int hammerPower,
        out SmartCursorTargetKind kind)
    {
        kind = SmartCursorTargetKind.None;
        if (!InBounds(ctx.ScreenTarget, ctx.MinReach, ctx.MaxReach))
            return false;

        int model = (int)tool.GetVoxel(ctx.ScreenTarget);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (blockId == "Air") return false;

        bool isNonSolidOrPlatform = !Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model) || Blocks.IsCuttableModel(model);
        if (!isNonSolidOrPlatform)
            return false;

        if (Blocks.IsTreeTrunk(blockId))
        {
            if (axePower > 0)
            {
                kind = SmartCursorTargetKind.ChopTree;
                return true;
            }
            return false;
        }

        if (pickPower > 0 && CanMineVoxelWithPickaxe(main, tool, ctx.ScreenTarget, model, pickPower))
        {
            kind = SmartCursorTargetKind.MineBlock;
            return true;
        }

        if (hammerPower > 0 && Blocks.IsPlatformModel(model))
        {
            kind = SmartCursorTargetKind.HammerBlock;
            return true;
        }

        return false;
    }

    // ── Step_Pickaxe_MineShinies ─────────────────────────────────────────────────

    private bool StepPickaxeMineShinies(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        int pickPower,
        out Vector3I focused)
    {
        focused = default;
        int bestPriority = 0;
        _targets.Clear();

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (_grappleTargets.Contains(pos)) continue;
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    int priority = GetPickaxePriorityOverride(blockId);
                    if (priority <= 0 || !CanMineVoxelWithPickaxe(main, tool, pos, model, pickPower))
                        continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, pos))
                        continue;

                    if (priority > bestPriority)
                    {
                        bestPriority = priority;
                        _targets.Clear();
                    }
                    if (priority == bestPriority)
                        _targets.Add(pos);
                }
            }
        }

        if (_targets.Count == 0)
            return false;

        bool found = TryPickBestByRay(_targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    /// <summary>Vanilla <c>TileID.Sets.SmartCursorPickaxePriorityOverride</c>.</summary>
    private static int GetPickaxePriorityOverride(string blockId) => blockId switch
    {
        "LifeCrystal" or "HeartCrystal" or "LifeFruit" or "ManaCrystal" => 1,
        _ => 0,
    };

    // ── Step_Pickaxe_MineSolids (True 3D DDA Swept-Body Tunnel) ──────────────────

    /// <summary>
    /// Quantize a 3D aim direction using vanilla's 3:1 axis deadzone
    /// (<c>Math.Abs(X) &gt; Math.Abs(Y) * 3f</c>).
    /// </summary>
    public static Vector3I QuantizeTunnelDirection(Vector3 aimDir)
    {
        float ax = MathF.Abs(aimDir.X);
        float ay = MathF.Abs(aimDir.Y);
        float az = MathF.Abs(aimDir.Z);
        float horiz = MathF.Sqrt(ax * ax + az * az);

        int dx = MathF.Sign(aimDir.X);
        int dy = MathF.Sign(aimDir.Y);
        int dz = MathF.Sign(aimDir.Z);

        // Vertical vs horizontal 3:1 deadzone (exact vanilla factor 3f).
        if (horiz > ay * 3f)
            dy = 0;
        else if (ay > horiz * 3f)
        {
            dx = 0;
            dz = 0;
        }

        // Horizontal X vs Z 3:1 deadzone so tunnels stay axis-aligned unless aiming diagonally.
        if (dx != 0 || dz != 0)
        {
            if (ax > az * 3f)
                dz = 0;
            else if (az > ax * 3f)
                dx = 0;
        }

        if (dx == 0 && dy == 0 && dz == 0)
            dz = -1;

        return new Vector3I(dx, dy, dz);
    }

    private bool StepPickaxeMineSolids(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        int pickPower,
        out Vector3I focused)
    {
        focused = default;
        Vector3I qDir = QuantizeTunnelDirection(ctx.RayDirLocal);
        Vector3 sweepDir = new Vector3(qDir.X, qDir.Y, qDir.Z).Normalized();
        _targets.Clear();

        if (qDir.X != 0 || qDir.Z != 0)
        {
            // Horizontal or 45-degree diagonal tunnel: sweep the player's TRUE full body height
            // (FeetY .. HeadY, 4 voxels for the 2.0m capsule) using strict single-axis 3D DDA
            // so diagonal tunnels never skip corner voxels or overshoot the lower step under the crosshair.
            int bodyHeight = Math.Max(1, ctx.HeadY - ctx.FeetY + 1);
            int yStep = qDir.Y > 0 ? 1 : -1;
            int yStart = yStep > 0 ? ctx.FeetY : ctx.HeadY;
            for (int i = 0; i < bodyHeight; i++)
            {
                int yCell = yStart + i * yStep;
                var start = new Vector3I(ctx.PlayerBaseCell.X, yCell, ctx.PlayerBaseCell.Z);
                if (TraceFirstSolid3D(tool, main, start, sweepDir, ctx.MinReach, ctx.MaxReach, pickPower, out var hit))
                    _targets.Add(hit);
            }

            // Diagonal down: also ensure headroom cell directly ahead at HeadY is cleared so the player never bonks.
            if (qDir.Y < 0)
            {
                var headAhead = new Vector3I(ctx.PlayerBaseCell.X + qDir.X, ctx.HeadY, ctx.PlayerBaseCell.Z + qDir.Z);
                if (InBounds(headAhead, ctx.MinReach, ctx.MaxReach) && !_grappleTargets.Contains(headAhead))
                {
                    int headModel = (int)tool.GetVoxel(headAhead);
                    if (Blocks.IsSolidModel(headModel) && !Blocks.IsPlatformModel(headModel) &&
                        CanMineVoxelWithPickaxe(main, tool, headAhead, headModel, pickPower))
                    {
                        _targets.Add(headAhead);
                    }
                }
            }
            // Diagonal up: also ensure foot-step cell directly ahead at FeetY+1 is cleared if blocking climb.
            else if (qDir.Y > 0)
            {
                var stepAhead = new Vector3I(ctx.PlayerBaseCell.X + qDir.X, ctx.FeetY + 1, ctx.PlayerBaseCell.Z + qDir.Z);
                if (InBounds(stepAhead, ctx.MinReach, ctx.MaxReach) && !_grappleTargets.Contains(stepAhead))
                {
                    int stepModel = (int)tool.GetVoxel(stepAhead);
                    if (Blocks.IsSolidModel(stepModel) && !Blocks.IsPlatformModel(stepModel) &&
                        CanMineVoxelWithPickaxe(main, tool, stepAhead, stepModel, pickPower))
                    {
                        _targets.Add(stepAhead);
                    }
                }
            }
        }
        else
        {
            // Purely vertical shaft (straight down / straight up): sweep a 2x2 footprint matching
            // vanilla's 2-tile-wide shaft (width/16 + 1 = 2) starting from the true FeetY / HeadY.
            int startY = qDir.Y > 0 ? ctx.HeadY : ctx.FeetY;
            float fracX = ctx.PlayerLocalPos.X - ctx.PlayerBaseCell.X;
            float fracZ = ctx.PlayerLocalPos.Z - ctx.PlayerBaseCell.Z;
            int offX = fracX >= 0.5f ? 1 : -1;
            int offZ = fracZ >= 0.5f ? 1 : -1;

            Span<Vector3I> shaftStarts =
            [
                new Vector3I(ctx.PlayerBaseCell.X, startY, ctx.PlayerBaseCell.Z),
                new Vector3I(ctx.PlayerBaseCell.X + offX, startY, ctx.PlayerBaseCell.Z),
                new Vector3I(ctx.PlayerBaseCell.X, startY, ctx.PlayerBaseCell.Z + offZ),
                new Vector3I(ctx.PlayerBaseCell.X + offX, startY, ctx.PlayerBaseCell.Z + offZ),
            ];

            for (int i = 0; i < shaftStarts.Length; i++)
            {
                if (TraceFirstSolid3D(tool, main, shaftStarts[i], sweepDir, ctx.MinReach, ctx.MaxReach, pickPower, out var hit))
                    _targets.Add(hit);
            }
        }

        // Always include the directly aimed minable solid block in reach as a candidate so Smart Cursor
        // never leaps over a closer block directly under the crosshair to mine a distant gap block.
        if (ctx.HasDirectHit && InBounds(ctx.ScreenTarget, ctx.MinReach, ctx.MaxReach) &&
            !_grappleTargets.Contains(ctx.ScreenTarget))
        {
            int directModel = (int)tool.GetVoxel(ctx.ScreenTarget);
            if (Blocks.IsSolidModel(directModel) && !Blocks.IsPlatformModel(directModel) &&
                CanMineVoxelWithPickaxe(main, tool, ctx.ScreenTarget, directModel, pickPower) &&
                !_targets.Contains(ctx.ScreenTarget))
            {
                _targets.Add(ctx.ScreenTarget);
            }
        }

        if (_targets.Count > 0)
        {
            // Prefer visible (LOS) candidates closer to the player + aligned with the crosshair ray.
            // Closer unmined corridor blocks beat distant blocks behind holes, while a close block directly
            // under the crosshair beats off-axis or far-away blocks.
            float bestCost = float.PositiveInfinity;
            Vector3I best = _targets[0];
            bool foundVisible = false;

            for (int pass = 0; pass < 2; pass++)
            {
                bool requireLos = pass == 0;
                for (int i = 0; i < _targets.Count; i++)
                {
                    Vector3I cand = _targets[i];
                    if (requireLos && !HasLineOfSight(tool, ctx.RayOriginLocal, cand))
                        continue;

                    Vector3 center = (Vector3)cand + Vector3.One * 0.5f;
                    float distToPlayer = center.DistanceTo(ctx.PlayerCenterLocal);
                    float anglePenalty = 0f;
                    Vector3 toTarget = center - ctx.RayOriginLocal;
                    float len = toTarget.Length();
                    if (len > 0.05f)
                    {
                        float cosA = Math.Clamp(toTarget.Dot(ctx.RayDirLocal) / len, -1f, 1f);
                        anglePenalty = (1f - cosA) * 2.2f;
                    }
                    float cost = distToPlayer + anglePenalty;
                    if (!foundVisible || cost < bestCost)
                    {
                        foundVisible = true;
                        bestCost = cost;
                        best = cand;
                    }
                }
                if (foundVisible) break;
            }

            focused = best;
            _targets.Clear();
            return true;
        }

        return false;
    }

    // ── Step_Axe (Lowest Reachable Visible Trunk) ────────────────────────────────

    private static bool StepAxe(
        VoxelTool tool,
        in AimContext ctx,
        out Vector3I focused)
    {
        focused = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        if (Blocks.Model("Trunk") <= 0) return false;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var sample = new Vector3I(x, y, z);
                    string trunkBlock = Blocks.Id((int)tool.GetVoxel(sample));
                    if (!Blocks.IsTreeTrunk(trunkBlock))
                        continue;

                    // Reject trunks outside camera FOV before walking down.
                    Vector3 sampleCenter = (Vector3)sample + Vector3.One * 0.5f;
                    if (!TryScoreCandidate(ctx, sampleCenter, out float sampleScore))
                        continue;
                    if (found && sampleScore > bestScore + 1.5f)
                        continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, sample))
                        continue;

                    // Vanilla Step_Axe: walk downward (Godot Y-down = y - 1) to lowest reachable trunk voxel.
                    int lowY = y;
                    while (lowY - 1 >= ctx.MinReach.Y &&
                           Blocks.Id((int)tool.GetVoxel(new Vector3I(x, lowY - 1, z))) == trunkBlock)
                        lowY--;

                    var lowest = new Vector3I(x, lowY, z);
                    // Score using the visible trunk sample (so aiming at the middle of a tree picks THAT tree's base).
                    if (!found || sampleScore < bestScore)
                    {
                        found = true;
                        bestScore = sampleScore;
                        focused = lowest;
                    }
                }
            }
        }

        return found;
    }

    // ── Step_Hammers (HitLineWall + Edge-First HitWallSubstep + LOS) ─────────────

    private static bool StepHammers(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        int hammerPower,
        out SmartCursorTargetKind kind,
        out Vector3I focusedPos,
        out Vector3I focusedNormal)
    {
        kind = SmartCursorTargetKind.None;
        focusedPos = default;
        focusedNormal = Vector3I.Zero;

        // 1. Vanilla Step_Hammers: prioritize visible removable background walls in FOV + LOS,
        // favoring exposed edges (HitWallSubstep) and ray-aligned wall faces.
        if (main.Walls != null)
        {
            float bestScore = float.PositiveInfinity;
            bool foundWall = false;
            Vector3I bestSolid = default;
            Vector3I bestNorm = Vector3I.Zero;

            for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            {
                for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                {
                    for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                    {
                        var solid = new Vector3I(x, y, z);
                        foreach (var normal in SixNeighbors)
                        {
                            if (!main.Walls.HasWall(solid, normal))
                                continue;
                            // Vanilla CanPlayerSmashWall: protected wall 350 and interior
                            // non-house walls are not hammer targets.
                            if (!main.Walls.CanPlayerSmashWall(solid, normal))
                                continue;
                            // Face must point roughly toward the camera (never hammer backfaces).
                            if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f)
                                continue;

                            Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
                            if (!TryScoreCandidate(ctx, faceCenter, out float score))
                                continue;

                            // Vanilla Collision.HitWallSubstep: prefer edge walls (adjacent to at least one
                            // empty wall slot on the same face plane) so hammering strips cleanly from outside in.
                            bool isEdgeWall = IsExposedWallEdge(main.Walls, solid, normal);
                            float adjustedScore = score + (isEdgeWall ? 0f : 0.65f);
                            if (foundWall && adjustedScore >= bestScore)
                                continue;

                            Vector3I airSide = solid + normal;
                            if (!HasLineOfSight(tool, ctx.RayOriginLocal, airSide))
                                continue;

                            foundWall = true;
                            bestScore = adjustedScore;
                            bestSolid = solid;
                            bestNorm = normal;
                        }
                    }
                }
            }

            if (foundWall)
            {
                kind = SmartCursorTargetKind.HammerWall;
                focusedPos = bestSolid;
                focusedNormal = bestNorm;
                return true;
            }
        }

        // 2. Fallback: directly aiming at a hammerable wiring mechanism (tile 137/424/442
        // hammer rotation), solid block or platform (excluding Demon Altars unless hammer
        // power >= 80 like Pwnhammer).
        if (ctx.HasDirectHit && InBounds(ctx.ScreenTarget, ctx.MinReach, ctx.MaxReach))
        {
            if (hammerPower > 0 && main.Wiring != null &&
                HammerRotationRules.IsRotatableDevice(main.Wiring.GetDeviceTypeAt(ctx.ScreenTarget)))
            {
                kind = SmartCursorTargetKind.HammerBlock;
                focusedPos = ctx.ScreenTarget;
                return true;
            }
            int model = (int)tool.GetVoxel(ctx.ScreenTarget);
            if (model > 0 && (Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model) ||
                BlockPalette.IsTrackBlock(Blocks.Id(model))))
            {
                string blockId = Blocks.Id(model);
                if (blockId != "DemonAltar" || hammerPower >= 80)
                {
                    kind = SmartCursorTargetKind.HammerBlock;
                    focusedPos = ctx.ScreenTarget;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsExposedWallEdge(WallSystem walls, Vector3I solid, Vector3I normal)
    {
        // Check the 4 orthogonal tangent directions on this wall plane.
        foreach (var tangent in SixNeighbors)
        {
            if (tangent == normal || tangent == -normal)
                continue;
            if (!walls.HasWall(solid + tangent, normal))
                return true;
        }
        return false;
    }

    // ── Step_Platforms (3D Bridge-Aware + Continuity & Direction Lock) ───────────

    private bool StepPlatforms(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        out Vector3I focused)
    {
        focused = default;

        // Vanilla: if cursor is already directly over an existing platform, yield to manual placement/hammering.
        if (ctx.HasDirectHit && InBounds(ctx.ScreenTarget, ctx.MinReach, ctx.MaxReach) &&
            Blocks.IsPlatformModel((int)tool.GetVoxel(ctx.ScreenTarget)))
        {
            return false;
        }

        _targets.Clear();
        _directions.Clear();

        // Compute an aim reference point along the camera ray at the nearest platform plane depth
        // so GetDesiredPlatformDirection accurately reflects where the player is looking relative to each platform.
        Vector3 standCell = new(ctx.PlayerBaseCell.X, ctx.PlayerBaseCell.Y - 1, ctx.PlayerBaseCell.Z);
        bool standingOnPlatform = Blocks.IsPlatformModel((int)tool.GetVoxel((Vector3I)standCell));

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var p = new Vector3I(x, y, z);
                    if (!Blocks.IsPlatformModel((int)tool.GetVoxel(p)))
                        continue;

                    Vector3 pCenter = (Vector3)p + Vector3.One * 0.5f;
                    // Project camera ray onto the depth of p (or slightly ahead) to derive clean 3D extension offset.
                    float tProj = MathF.Max(1.0f, (pCenter - ctx.RayOriginLocal).Dot(ctx.RayDirLocal) + 0.85f);
                    Vector3 aimAtDepth = ctx.RayOriginLocal + ctx.RayDirLocal * tProj;
                    Vector3 offset = aimAtDepth - pCenter;

                    // When standing on this platform looking gently forward/downward, bias toward horizontal bridging.
                    bool isUnderfootBridge = standingOnPlatform && p.Y == ctx.PlayerBaseCell.Y - 1;
                    Vector3I desiredDir = GetDesiredPlatformDirection(offset, ctx.RayDirLocal, isUnderfootBridge);
                    if (desiredDir == Vector3I.Zero)
                        continue;

                    // Vanilla: prevent pure vertical stacking of platforms adjacent to another platform.
                    if (desiredDir.X == 0 && desiredDir.Z == 0)
                    {
                        bool hasSidePlatform = false;
                        foreach (var hn in HorizontalNeighbors)
                        {
                            if (Blocks.IsPlatformModel((int)tool.GetVoxel(p + desiredDir + hn)))
                            {
                                hasSidePlatform = true;
                                break;
                            }
                        }
                        if (hasSidePlatform)
                            continue;
                    }

                    Vector3I candidate = p + desiredDir;
                    if (!InBounds(candidate, ctx.MinReach, ctx.MaxReach))
                        continue;

                    int candModel = (int)tool.GetVoxel(candidate);
                    if (candModel != 0 && !Blocks.IsCuttableModel(candModel))
                        continue;
                    if (OverlapsPlayerBody(main, ctx, candidate))
                        continue;
                    if (IsOccupiedByPlacedObject(main, candidate))
                        continue;
                    if (!AllowedForContinuity(candidate, skipsAllowed: 2))
                        continue;

                    // Visibility gate: must be within FOV and unobstructed from camera.
                    Vector3 candCenter = (Vector3)candidate + Vector3.One * 0.5f;
                    if (!TryScoreCandidate(ctx, candCenter, out _, minCosFov: isUnderfootBridge ? BridgeMinCosFov : DefaultMinCosFov))
                        continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, candidate))
                        continue;

                    _targets.Add(candidate);
                    _directions.Add(desiredDir);
                }
            }
        }

        if (_targets.Count == 0)
            return false;

        float bestScore = float.PositiveInfinity;
        float bestDot = float.NegativeInfinity;
        Vector3I bestPos = _targets[0];
        Vector3I bestDir = _directions[0];

        for (int i = 0; i < _targets.Count; i++)
        {
            Vector3 candCenter = (Vector3)_targets[i] + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, candCenter, out float score, minCosFov: BridgeMinCosFov, useDepthHint: false))
                continue;
            float dot = ctx.RayDirLocal.Dot(((Vector3)_directions[i]).Normalized());
            if (score < bestScore - 1e-3f || (MathF.Abs(score - bestScore) <= 1e-3f && dot > bestDot))
            {
                bestScore = score;
                bestDot = dot;
                bestPos = _targets[i];
                bestDir = _directions[i];
            }
        }

        if (float.IsPositiveInfinity(bestScore))
        {
            _targets.Clear();
            _directions.Clear();
            return false;
        }

        focused = bestPos;
        _lockedDesiredDirection = bestDir;
        _lockedContinuityCoords = bestPos;
        _targets.Clear();
        _directions.Clear();
        return true;
    }

    private Vector3I GetDesiredPlatformDirection(Vector3 offset, Vector3 rayDir, bool isUnderfootBridge)
    {
        if (_lockedDesiredDirection.HasValue)
            return _lockedDesiredDirection.Value;

        Vector3 refVec = offset.LengthSquared() >= 0.04f ? offset : rayDir;
        float ax = MathF.Abs(refVec.X);
        float az = MathF.Abs(refVec.Z);
        float horiz = MathF.Sqrt(ax * ax + az * az);

        int dx = 0;
        int dz = 0;
        if (horiz > 1e-4f)
        {
            if (ax >= az)
                dx = MathF.Sign(refVec.X);
            else
                dz = MathF.Sign(refVec.Z);
        }

        // In 3D first-person bridging, looking gently downward at the platform edge (-32 deg)
        // should still keep building a flat horizontal bridge instead of accidentally dipping into stairs.
        float pitch = MathF.Atan2(refVec.Y, MathF.Max(horiz, 1e-4f));
        float upThreshold = MathF.PI / 8f;                             // +22.5°
        float downThreshold = isUnderfootBridge ? -0.56f : -MathF.PI / 8f; // -32° when bridging underfoot, -22.5° otherwise

        int dy = 0;
        if (pitch > upThreshold)
            dy = 1;
        else if (pitch < downThreshold)
            dy = -1;

        if (MathF.Abs(pitch) > 3f * (MathF.PI / 8f))
        {
            dx = 0;
            dz = 0;
        }

        return new Vector3I(dx, dy, dz);
    }

    private bool AllowedForContinuity(Vector3I pos, int skipsAllowed)
    {
        if (!_lockedContinuityCoords.HasValue)
            return true;

        Vector3I cursor = _lockedContinuityCoords.Value;
        if (pos == cursor)
            return true;

        if (!_lockedDesiredDirection.HasValue)
            return false;

        for (int i = 0; i < skipsAllowed; i++)
        {
            cursor += _lockedDesiredDirection.Value;
            if (pos == cursor)
                return true;
        }
        return false;
    }

    // ── Step_Walls (FOV + LOS + Front-Facing Solid Surfaces) ─────────────────────

    private static bool StepWalls(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        out Vector3I focusedSolid,
        out Vector3I focusedNormal)
    {
        focusedSolid = default;
        focusedNormal = Vector3I.Zero;
        if (main.Walls == null) return false;

        float bestScore = float.PositiveInfinity;
        bool found = false;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var solid = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(solid);
                    if (!Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model))
                        continue;

                    foreach (var normal in SixNeighbors)
                    {
                        // Only front-facing air sides relative to the camera.
                        if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f)
                            continue;
                        if (main.Walls.HasWall(solid, normal))
                            continue;

                        Vector3I airCell = solid + normal;
                        int airModel = (int)tool.GetVoxel(airCell);
                        if (Blocks.IsSolidModel(airModel) && !Blocks.IsPlatformModel(airModel))
                            continue;

                        Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
                        if (!TryScoreCandidate(ctx, faceCenter, out float score))
                            continue;
                        if (found && score >= bestScore)
                            continue;
                        if (!HasLineOfSight(tool, ctx.RayOriginLocal, airCell))
                            continue;

                        found = true;
                        bestScore = score;
                        focusedSolid = solid;
                        focusedNormal = normal;
                    }
                }
            }
        }

        return found;
    }

    // ── Step_Torch (8-Block Spacing + Fluid Check + FOV + LOS) ───────────────────

    private bool StepTorch(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldTorchId,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        _torchCells.Clear();

        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_torch"))
            {
                if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch))
                {
                    Vector3I cell = (Vector3I)main.Terrain.ToLocal(torch.GlobalPosition).Floor();
                    _torchCells.Add(cell);
                }
            }
        }

        bool disallowLiquid = !IsWaterTorch(heldTorchId) && main.FluidSystem != null;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model != 0 && !Blocks.IsCuttableModel(model))
                        continue;
                    if (IsOccupiedByPlacedObject(main, pos))
                        continue;

                    // Reject cells outside camera FOV early before heavier checks.
                    Vector3 center = (Vector3)pos + Vector3.One * 0.5f;
                    if (!TryScoreCandidate(ctx, center, out _))
                        continue;

                    // Vanilla Step_Torch: non-water torches cannot be placed inside liquid.
                    if (disallowLiquid)
                    {
                        Vector3 worldCenter = main.Terrain.ToGlobal(center);
                        if (main.FluidSystem!.GetFluidAt(worldCenter) != FluidType.None ||
                            main.FluidSystem.GetSimulationLevelAt(worldCenter) > 0)
                        {
                            continue;
                        }
                    }

                    // Vanilla Step_Torch: enforce 8-block Chebyshev spacing from existing torches.
                    bool nearbyTorch = false;
                    for (int t = 0; t < _torchCells.Count; t++)
                    {
                        var tc = _torchCells[t];
                        if (Math.Abs(tc.X - x) <= TorchSpacingBlocks &&
                            Math.Abs(tc.Y - y) <= TorchSpacingBlocks &&
                            Math.Abs(tc.Z - z) <= TorchSpacingBlocks)
                        {
                            nearbyTorch = true;
                            break;
                        }
                    }
                    if (nearbyTorch)
                        continue;

                    if (IsValidSpotForTorch(tool, main, pos) && HasLineOfSight(tool, ctx.RayOriginLocal, pos))
                        _targets.Add(pos);
                }
            }
        }

        if (_targets.Count == 0)
        {
            _torchCells.Clear();
            return false;
        }

        bool found = TryPickBestByRay(_targets, ctx, out focused);
        _targets.Clear();
        _torchCells.Clear();
        return found;
    }

    private static bool IsValidSpotForTorch(VoxelTool tool, Main main, Vector3I pos)
    {
        // 1. Solid block or platform directly below (floor torch).
        int belowModel = (int)tool.GetVoxel(pos + Vector3I.Down);
        if (belowModel > 0 && (Blocks.IsSolidModel(belowModel) || Blocks.IsPlatformModel(belowModel)))
            return true;

        // 2. Solid non-platform block on any horizontal side (wall-mounted torch) or background wall.
        foreach (var hn in HorizontalNeighbors)
        {
            int sideModel = (int)tool.GetVoxel(pos + hn);
            if (sideModel > 0 && Blocks.IsSolidModel(sideModel) && !Blocks.IsPlatformModel(sideModel))
                return true;
            if (main.Walls != null && main.Walls.HasWall(pos + hn, -hn))
                return true;
        }

        return false;
    }

    // ── Step_BlocksLines + Gap-Filling & Bridge Bias ─────────────────────────────

    private bool StepBlocksLines(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        out Vector3I focused)
    {
        focused = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;

        int floorY = ctx.PlayerBaseCell.Y - 1;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (OverlapsPlayerBody(main, ctx, pos))
                        continue;

                    int model = (int)tool.GetVoxel(pos);
                    if (model != 0 && !Blocks.IsCuttableModel(model))
                        continue;
                    if (IsOccupiedByPlacedObject(main, pos))
                        continue;

                    int solidNeighbors = 0;
                    foreach (var n in SixNeighbors)
                    {
                        int nModel = (int)tool.GetVoxel(pos + n);
                        if (nModel > 0 && Blocks.IsSolidModel(nModel) && !Blocks.IsPlatformModel(nModel))
                            solidNeighbors++;
                    }
                    if (solidNeighbors == 0)
                        continue;

                    bool isFloorBridge = y == floorY;
                    Vector3 center = (Vector3)pos + Vector3.One * 0.5f;
                    if (!TryScoreCandidate(ctx, center, out float score, minCosFov: isFloorBridge ? BridgeMinCosFov : DefaultMinCosFov))
                        continue;

                    // Gentle bonus for gap-filling (>= 2 solid neighbors, vanilla Step_BlocksFilling intent)
                    // and bridging at floor level right ahead of the player.
                    float bonus = 0f;
                    if (solidNeighbors >= 2)
                        bonus += MathF.Min(0.35f, (solidNeighbors - 1) * 0.14f);
                    if (isFloorBridge)
                        bonus += 0.18f;

                    float adjusted = score - bonus;
                    if (found && adjusted >= bestScore)
                        continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, pos))
                        continue;

                    found = true;
                    bestScore = adjusted;
                    focused = pos;
                }
            }
        }

        return found;
    }

    // ── Step_EmptyBuckets (Vanilla 3x3 > 100/255 Fluid Scoop) ────────────────────

    private bool StepEmptyBuckets(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        out Vector3I focused)
    {
        focused = default;
        var fluids = main.FluidSystem;
        if (fluids == null) return false;

        _fluidMap.Clear();
        _targets.Clear();

        // Snapshot reachable simulated liquid cells for O(1) 3x3x3 volume checks.
        foreach (var (cell, typeId, level) in fluids.ExportSimulationCells())
        {
            if (level <= 0) continue;
            var fType = (FluidType)typeId;
            if (!FluidSystem.IsBucketableFluid(fType)) continue;
            if (cell.X < ctx.MinReach.X - 1 || cell.X > ctx.MaxReach.X + 1 ||
                cell.Y < ctx.MinReach.Y - 1 || cell.Y > ctx.MaxReach.Y + 1 ||
                cell.Z < ctx.MinReach.Z - 1 || cell.Z > ctx.MaxReach.Z + 1)
                continue;
            _fluidMap[cell] = (fType, level);
        }

        // Check simulated cells against vanilla's 3x3 volume > 100/255 threshold (matching FluidSystem.TryScoopLiquid).
        foreach (var (cell, state) in _fluidMap)
        {
            if (!InBounds(cell, ctx.MinReach, ctx.MaxReach))
                continue;
            int total = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (_fluidMap.TryGetValue(cell + new Vector3I(dx, dy, dz), out var around) &&
                            around.Type == state.Type)
                            total += around.Level;

            if (total * 255 < 101 * FluidSystem.MaxCellLevel)
                continue;

            Vector3 center = (Vector3)cell + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, center, out _, useDepthHint: false))
                continue;
            if (!HasLineOfSight(tool, ctx.RayOriginLocal, cell))
                continue;

            _targets.Add(cell);
        }

        // Also check static macro-world ocean/pool water along the camera ray if no simulated cells matched.
        if (_targets.Count == 0)
        {
            float maxRegionDistance = MaxRegionExtentFromPoint(
                ctx.RayOriginLocal, ctx.MinReach, ctx.MaxReach);
            for (float d = 1.0f; d <= maxRegionDistance; d += 0.5f)
            {
                Vector3 sampleLocal = ctx.RayOriginLocal + ctx.RayDirLocal * d;
                Vector3I cell = (Vector3I)sampleLocal.Floor();
                if (!InBounds(cell, ctx.MinReach, ctx.MaxReach)) break;
                int model = (int)tool.GetVoxel(cell);
                if (model > 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                    break;
                Vector3 sampleWorld = main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
                FluidType staticFluid = fluids.GetFluidAt(sampleWorld);
                if (FluidSystem.IsBucketableFluid(staticFluid))
                {
                    _targets.Add(cell);
                    break;
                }
            }
        }

        if (_targets.Count == 0)
        {
            _fluidMap.Clear();
            return false;
        }

        bool found = TryPickBestByRay(_targets, ctx, out focused, useDepthHint: false);
        _targets.Clear();
        _fluidMap.Clear();
        return found;
    }

    // ── Step_Wire (FOV + LOS) ────────────────────────────────────────────────────

    private bool StepWire(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        out Vector3I focused)
    {
        focused = default;
        if (main.Wiring == null) return false;
        _targets.Clear();

        var existingWires = new HashSet<Vector3I>(main.Wiring.WirePositions);
        if (existingWires.Count == 0) return false;

        foreach (var w in existingWires)
        {
            foreach (var n in SixNeighbors)
            {
                var cand = w + n;
                if (!InBounds(cand, ctx.MinReach, ctx.MaxReach) || existingWires.Contains(cand))
                    continue;
                Vector3 center = (Vector3)cand + Vector3.One * 0.5f;
                if (!TryScoreCandidate(ctx, center, out _))
                    continue;
                if (!HasLineOfSight(tool, ctx.RayOriginLocal, cand))
                    continue;
                _targets.Add(cand);
            }
        }

        if (_targets.Count == 0) return false;
        bool found = TryPickBestByRay(_targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    // ── Remaining vanilla SmartCursorHelper steps (1.4.6.2) ─────────────────────

    private static bool TryPickBestVisibleByRay(
        VoxelTool tool,
        List<Vector3I> candidates,
        in AimContext ctx,
        out Vector3I best,
        float minCosFov = DefaultMinCosFov,
        bool useDepthHint = true)
    {
        best = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3I cand = candidates[i];
            Vector3 center = (Vector3)cand + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, center, out float score, minCosFov, useDepthHint))
                continue;
            if (!HasLineOfSight(tool, ctx.RayOriginLocal, cand))
                continue;
            if (!found || score < bestScore)
            {
                found = true;
                bestScore = score;
                best = cand;
            }
        }
        return found;
    }

    private static bool HasExposedSide(VoxelTool tool, Vector3I cell)
    {
        foreach (var n in SixNeighbors)
        {
            int m = (int)tool.GetVoxel(cell + n);
            if (m == 0 || Blocks.IsCuttableModel(m)) return true;
        }
        return false;
    }

    private static bool IsAirOrCuttable(VoxelTool tool, Vector3I cell)
    {
        int m = (int)tool.GetVoxel(cell);
        return m == 0 || Blocks.IsCuttableModel(m);
    }

    private static bool IsSolidFloorCell(VoxelTool tool, Main main, Vector3I cell)
    {
        int m = (int)tool.GetVoxel(cell);
        if (m <= 0) return false;
        if (Blocks.IsPlatformModel(m)) return true;
        return Blocks.IsSolidModel(m) && !Blocks.IsPlatformModel(m);
    }

    private static bool TryScanExposedBlocks(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        Func<string, bool> allowsBlock,
        List<Vector3I> targets)
    {
        targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    if (!allowsBlock(blockId)) continue;
                    if (!HasExposedSide(tool, pos)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    targets.Add(pos);
                }
            }
        }
        return targets.Count > 0;
    }

    private bool StepStaffOfRegrowth(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        if (!TryScanExposedBlocks(tool, main, ctx, id => id == "Dirt", _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepGrassSeeds(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        if (!TryScanExposedBlocks(tool, main, ctx, id => GrassSeedAllowsBase(heldId, id), _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepMoss(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        // Vanilla WorldGen.PlaceTile moss target: active Stone (TileID 1) or GrayBrick (38).
        if (!TryScanExposedBlocks(tool, main, ctx, id => id is "Stone" or "GrayBrick", _targets)) return false;
        bool found = TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private static bool HasAdjacentSapling(VoxelTool tool, Vector3I pos)
    {
        for (int d = 1; d <= 3; d++)
        {
            if (Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(d, 0, 0))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(-d, 0, 0))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(0, 0, d))) ||
                Blocks.IsSaplingModel((int)tool.GetVoxel(pos + new Vector3I(0, 0, -d))))
                return true;
        }
        return false;
    }

    private static bool HasVerticalClearance(VoxelTool tool, Vector3I pos, int height)
    {
        for (int dy = 0; dy < height; dy++)
        {
            var cell = pos + Vector3I.Up * dy;
            int m = (int)tool.GetVoxel(cell);
            if (m != 0 && !Blocks.IsCuttableModel(m)) return false;
        }
        return true;
    }

    private bool StepAcornsOrGemCorns(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        bool acorn = IsAcornItem(heldId);
        bool gem = SaplingRules.TryGetSeedProfile(heldId, out var heldProfile);
        if (!acorn && !gem) return false;
        int clearance = gem ? 6 : 5;
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    var groundCell = pos + Vector3I.Down;
                    int groundModel = (int)tool.GetVoxel(groundCell);
                    if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel)) continue;
                    int groundTile = Blocks.TileId(Blocks.Id(groundModel));
                    SaplingProfile profile;
                    if (acorn)
                    {
                        if (!SaplingRules.TryAcornProfileForGroundTile(groundTile, out profile))
                            continue;
                    }
                    else
                    {
                        profile = heldProfile;
                        if (!SaplingRules.GroundMatches(profile, groundTile)) continue;
                    }
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (HasAdjacentSapling(tool, pos)) continue;
                    if (!HasVerticalClearance(tool, pos, clearance)) continue;
                    if (main.FluidSystem != null)
                    {
                        Vector3 w = main.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f);
                        if (main.FluidSystem.GetFluidAt(w) != FluidType.None ||
                            main.FluidSystem.GetSimulationLevelAt(w) > 0) continue;
                    }
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepAcorns(VoxelTool tool, Main main, in AimContext ctx, string heldId, out Vector3I focused)
    {
        focused = default;
        return IsAcornItem(heldId) &&
            StepAcornsOrGemCorns(tool, main, ctx, heldId, out focused);
    }

    private bool StepGemCorns(VoxelTool tool, Main main, in AimContext ctx, string heldId, out Vector3I focused)
    {
        focused = default;
        return SaplingRules.TryGetSeedProfile(heldId, out _) &&
            StepAcornsOrGemCorns(tool, main, ctx, heldId, out focused);
    }

    private static bool HerbSeedAllowsBase(string? heldId, string groundBlockId, bool hasPlanterOrPot)
    {
        if (hasPlanterOrPot) return true;
        return heldId switch
        {
            "DaybloomSeeds" => groundBlockId is "Grass" or "HallowedGrass",
            "MoonglowSeeds" => groundBlockId == "JungleGrass",
            "DeathweedSeeds" => groundBlockId is "CorruptGrass" or "CrimsonGrass" or
                "Ebonstone" or "Crimstone",
            "WaterleafSeeds" => groundBlockId is "Sand" or "Pearlsand",
            "FireblossomSeeds" => groundBlockId is "AshBlock" or "AshGrass",
            "ShiverthornSeeds" => groundBlockId is "Snow" or "Ice" or "PurpleIceBlock" or
                "PinkIceBlock" or "RedIceBlock",
            "BlinkrootSeeds" => groundBlockId is "Dirt" or "Mud",
            _ => false,
        };
    }

    private bool StepAlchemySeeds(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        var pots = new HashSet<Vector3I>();
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item)) continue;
                if (item.IsQueuedForDeletion() || item.GetParent() != main) continue;
                if (item.FurnitureId == "ClayPot" || IsPlanterBoxItem(item.FurnitureId))
                    pots.Add(item.VoxelPos);
            }
        }
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    var groundCell = pos + Vector3I.Down;
                    bool hasPot = pots.Contains(groundCell);
                    int groundModel = (int)tool.GetVoxel(groundCell);
                    string groundId = groundModel > 0 ? Blocks.Id(groundModel) : string.Empty;
                    if (!hasPot && !HerbSeedAllowsBase(heldId, groundId, false)) continue;
                    if (hasPot && !HerbSeedAllowsBase(heldId, groundId, true)) continue;
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (!HasVerticalClearance(tool, pos, 2)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepClayPots(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos)) continue;
                    if (!IsSolidFloorCell(tool, main, pos + Vector3I.Down)) continue;
                    if (!PlacedHouseItem.FloorFits(main, pos, new Vector2I(1, 1))) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPlanterBox(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        var boxCells = new HashSet<Vector3I>();
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item)) continue;
                if (item.IsQueuedForDeletion() || item.GetParent() != main) continue;
                if (!IsPlanterBoxItem(item.FurnitureId)) continue;
                boxCells.Add(item.VoxelPos);
            }
        }
        if (boxCells.Count == 0) return false;
        foreach (var box in boxCells)
        {
            foreach (var hn in HorizontalNeighbors)
            {
                var cand = box + hn;
                if (boxCells.Contains(cand)) continue;
                if (!InBounds(cand, ctx.MinReach, ctx.MaxReach)) continue;
                if (!IsAirOrCuttable(tool, cand)) continue;
                if (OverlapsPlayerBody(main, ctx, cand)) continue;
                if (!PlacedHouseItem.FloorFits(main, cand, new Vector2I(1, 1))) continue;
                if (!TryScoreCandidate(ctx, (Vector3)cand + Vector3.One * 0.5f, out _)) continue;
                _targets.Add(cand);
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPumpkinSeeds(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        static bool IsPumpkinGround(string id) => id is "Grass" or "HallowedGrass";
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    var right = pos + Vector3I.Right;
                    if (!InBounds(right, ctx.MinReach, ctx.MaxReach)) continue;
                    if (IsOccupiedByPlacedObject(main, pos) || IsOccupiedByPlacedObject(main, right)) continue;
                    if (!IsAirOrCuttable(tool, pos) || !IsAirOrCuttable(tool, right)) continue;
                    if (!IsAirOrCuttable(tool, pos + Vector3I.Up) || !IsAirOrCuttable(tool, right + Vector3I.Up)) continue;
                    int groundA = (int)tool.GetVoxel(pos + Vector3I.Down);
                    int groundB = (int)tool.GetVoxel(right + Vector3I.Down);
                    if (groundA <= 0 || groundB <= 0) continue;
                    if (!IsPumpkinGround(Blocks.Id(groundA)) || !IsPumpkinGround(Blocks.Id(groundB))) continue;
                    if (OverlapsPlayerBody(main, ctx, pos) || OverlapsPlayerBody(main, ctx, right)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepMinecartTracks(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        var existing = new HashSet<Vector3I>();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var p = new Vector3I(x, y, z);
                    int m = (int)tool.GetVoxel(p);
                    if (m > 0 && Blocks.IsTrackModel(m)) existing.Add(p);
                }
        if (existing.Count == 0) return false;

        _targets.Clear();
        bool pressure = heldId == "PressureTrack";
        foreach (var track in existing)
        {
            foreach (var hn in HorizontalNeighbors)
            {
                var baseCand = track + hn;
                if (!InBounds(baseCand, ctx.MinReach, ctx.MaxReach)) continue;
                if (pressure)
                {
                    if (!CanPlaceTrackAt(tool, main, ctx, baseCand)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)baseCand + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(baseCand);
                }
                else
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var cand = baseCand + new Vector3I(0, dy, 0);
                        if (!InBounds(cand, ctx.MinReach, ctx.MaxReach)) continue;
                        if (!CanPlaceTrackAt(tool, main, ctx, cand)) continue;
                        if (!TryScoreCandidate(ctx, (Vector3)cand + Vector3.One * 0.5f, out _)) continue;
                        _targets.Add(cand);
                    }
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private static bool CanPlaceTrackAt(VoxelTool tool, Main main, in AimContext ctx, Vector3I cell)
    {
        if (!InBounds(cell, ctx.MinReach, ctx.MaxReach)) return false;
        if (!IsAirOrCuttable(tool, cell)) return false;
        if (OverlapsPlayerBody(main, ctx, cell)) return false;
        int m = (int)tool.GetVoxel(cell);
        if (m > 0 && Blocks.IsTrackModel(m)) return false;
        if (IsOccupiedByPlacedObject(main, cell)) return false;
        return true;
    }

    private bool StepActuators(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        var wiring = main.Wiring;
        if (wiring == null) return false;
        _targets.Clear();
        foreach (var cell in wiring.WirePositions)
        {
            if (!InBounds(cell, ctx.MinReach, ctx.MaxReach)) continue;
            if (wiring.HasDeviceAt(cell, "Actuator")) continue;
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model)) continue;
            if (!TryScoreCandidate(ctx, (Vector3)cell + Vector3.One * 0.5f, out _)) continue;
            _targets.Add(cell);
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepActuationRod(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        var wiring = main.Wiring;
        if (wiring == null) return false;
        _targets.Clear();
        foreach (WiringSystem.WiredDevice device in wiring.Devices)
        {
            if (device.DeviceType != "Actuator") continue;
            if (!InBounds(device.VoxelPos, ctx.MinReach, ctx.MaxReach)) continue;
            if (!TryScoreCandidate(ctx, (Vector3)device.VoxelPos + Vector3.One * 0.5f, out _)) continue;
            _targets.Add(device.VoxelPos);
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPaintBrush(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focused)
    {
        focused = default;
        var selection = ResolvePaintSelection(main.Player ?? throw new InvalidOperationException());
        if (selection.Color == 0 && selection.Coating == 0) return false;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0 || !Blocks.IsSolidModel(model)) continue;
                    var paint = WorldPaint.GetBlock(main, pos);
                    bool coatingMatches = selection.Coating == 0 || paint.Coating == selection.Coating;
                    bool colorMatches = selection.Color == 0 || paint.Color == selection.Color;
                    if (coatingMatches && colorMatches) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPaintRoller(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focusedSolid,
        out Vector3I focusedNormal)
    {
        focusedSolid = default;
        focusedNormal = Vector3I.Zero;
        if (main.Walls == null) return false;
        var selection = ResolvePaintSelection(main.Player ?? throw new InvalidOperationException());
        if (selection.Color == 0 && selection.Coating == 0) return false;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        foreach (var (solid, normal, _) in main.Walls.ExportWalls())
        {
            if (!InBounds(solid, ctx.MinReach, ctx.MaxReach)) continue;
            if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f) continue;
            var paint = WorldPaint.GetWall(main, solid, normal);
            bool coatingMatches = selection.Coating == 0 || paint.Coating == selection.Coating;
            bool colorMatches = selection.Color == 0 || paint.Color == selection.Color;
            if (coatingMatches && colorMatches) continue;
            Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
            if (!TryScoreCandidate(ctx, faceCenter, out float score)) continue;
            if (found && score >= bestScore) continue;
            if (!HasLineOfSight(tool, ctx.RayOriginLocal, solid + normal)) continue;
            found = true;
            bestScore = score;
            focusedSolid = solid;
            focusedNormal = normal;
        }
        return found;
    }

    private bool StepPaintScraper(
        VoxelTool tool,
        Main main,
        in AimContext ctx,
        string heldId,
        out Vector3I focusedPos,
        out Vector3I focusedNormal,
        out bool isWall)
    {
        focusedPos = default;
        focusedNormal = Vector3I.Zero;
        isWall = false;
        float bestScore = float.PositiveInfinity;
        bool found = false;

        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    bool isLongMoss = Blocks.IsLongMossModel(model);
                    var paint = WorldPaint.GetBlock(main, pos);
                    // Vanilla Step_PaintScrapper targets TileID 184 LongMoss as well as
                    // painted/invisible/fullbright blocks (including non-solid tiles).
                    if (!isLongMoss && paint.Coating == 0 && paint.Color == 0) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out float score)) continue;
                    if (found && score >= bestScore) continue;
                    if (!HasLineOfSight(tool, ctx.RayOriginLocal, pos)) continue;
                    found = true;
                    bestScore = score;
                    focusedPos = pos;
                    focusedNormal = Vector3I.Zero;
                    isWall = false;
                }

        if (main.Walls != null)
        {
            foreach (var (solid, normal, _) in main.Walls.ExportWalls())
            {
                if (!InBounds(solid, ctx.MinReach, ctx.MaxReach)) continue;
                if (ctx.RayDirLocal.Dot((Vector3)normal) > 0.20f) continue;
                var paint = WorldPaint.GetWall(main, solid, normal);
                if (paint.Coating == 0 && paint.Color == 0) continue;
                Vector3 faceCenter = (Vector3)solid + Vector3.One * 0.5f + (Vector3)normal * 0.52f;
                if (!TryScoreCandidate(ctx, faceCenter, out float score)) continue;
                if (found && score >= bestScore) continue;
                if (!HasLineOfSight(tool, ctx.RayOriginLocal, solid + normal)) continue;
                found = true;
                bestScore = score;
                focusedPos = solid;
                focusedNormal = normal;
                isWall = true;
            }
        }
        return found;
    }

    private bool StepBoulders(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        var size = new Vector2I(2, 2);
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var origin = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, origin)) continue;
                    var look = (Vector3)origin + new Vector3(0.5f, 0.25f, 0.5f);
                    if (!TryScoreCandidate(ctx, look, out _)) continue;
                    bool overlaps = false;
                    for (int dx = -1; dx <= 0 && !overlaps; dx++)
                        for (int dy = 0; dy < size.Y && !overlaps; dy++)
                            if (OverlapsPlayerBody(main, ctx, origin + new Vector3I(dx, dy, 0)))
                                overlaps = true;
                    if (overlaps) continue;
                    if (!PlacedHouseItem.FloorFits(main, origin, size)) continue;
                    _targets.Add(origin);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepPigronata(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
        {
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
            {
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    if (!IsAirOrCuttable(tool, pos)) continue;
                    if (!IsSolidFloorCell(tool, main, pos + Vector3I.Down)) continue;
                    if (!HasVerticalClearance(tool, pos, 3)) continue;
                    if (OverlapsPlayerBody(main, ctx, pos) || OverlapsPlayerBody(main, ctx, pos + Vector3I.Up)) continue;
                    if (IsOccupiedByPlacedObject(main, pos)) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
            }
        }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    private bool StepLawnMower(VoxelTool tool, Main main, in AimContext ctx, out Vector3I focused)
    {
        focused = default;
        _targets.Clear();
        for (int x = ctx.MinReach.X; x <= ctx.MaxReach.X; x++)
            for (int y = ctx.MinReach.Y; y <= ctx.MaxReach.Y; y++)
                for (int z = ctx.MinReach.Z; z <= ctx.MaxReach.Z; z++)
                {
                    var pos = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(pos);
                    if (model <= 0) continue;
                    if (Blocks.Id(model) is not ("Grass" or "HallowedGrass")) continue;
                    if (!TryScoreCandidate(ctx, (Vector3)pos + Vector3.One * 0.5f, out _)) continue;
                    _targets.Add(pos);
                }
        bool found = _targets.Count > 0 && TryPickBestVisibleByRay(tool, _targets, ctx, out focused);
        _targets.Clear();
        return found;
    }

    // ── Shared Utilities ─────────────────────────────────────────────────────────

    private static bool IsOccupiedByPlacedObject(Main main, Vector3I cell) =>
        PlacedHouseItem.DoorAt(main, cell) != null ||
        PlacedHouseItem.FloorAt(main, cell) != null ||
        PlacedChest.At(main, cell) != null ||
        PlacedHouseItem.CrateAt(main, cell) != null ||
        PlacedHouseItem.BannerAt(main, cell) != null;

    private static bool TryPickBestByRay(
        List<Vector3I> candidates,
        in AimContext ctx,
        out Vector3I best,
        float minCosFov = DefaultMinCosFov,
        bool useDepthHint = true)
    {
        best = default;
        float bestScore = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 center = (Vector3)candidates[i] + Vector3.One * 0.5f;
            if (!TryScoreCandidate(ctx, center, out float score, minCosFov, useDepthHint))
                continue;
            if (!found || score < bestScore)
            {
                found = true;
                bestScore = score;
                best = candidates[i];
            }
        }
        return found;
    }
}
