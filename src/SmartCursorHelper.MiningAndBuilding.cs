using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public sealed partial class SmartCursorHelper
{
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
}
