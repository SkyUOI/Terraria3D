using Godot;
using Terraria3D.entities.components;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_003_Fighters grounded movement extras for ranged archetypes
/// (NPC.cs 50455-50740): floor/ceiling clearance scan, 1/2/3-voxel wall jumps
/// (6/7/8 px/tick), tiny-step 5 px/tick, ledge jump 8 px/tick with horizontal
/// *1.5 when the target is at or above the feet, rest hop 5 px/tick when the
/// tick started at rest with stuck counter ai[3] == 1, and Expert elevated
/// target 7.9 px/tick within 3 player widths and 6 tiles with line of sight.
/// Also models the vanilla ai[3] stuck counter and post-AI gravity 0.3
/// px/tick^2 capped at 10 px/tick. 2D X maps to the 3D horizontal target
/// heading and screen-down Y maps to -Godot Y.
/// </summary>
public partial class Enemy
{
    public enum FighterRangedJumpKind
    {
        None,
        OneBlock,
        TwoBlock,
        ThreeBlock,
        TinyStep,
        Ledge,
        RestHop,
        Expert,
    }

    public struct FighterRangedJumpState
    {
        public Vector3 VelocityPx; // X/Z horizontal px/tick, Y Godot-up px/tick
        public float StuckTicks;   // vanilla ai[3]
        public bool JumpedThisTick;
        public FighterRangedJumpKind JumpKind;
    }

    public struct FighterRangedJumpContext
    {
        public bool OnFloor;
        public bool FloorSupport; // flag5 floor-row scan under the body
        public bool OverheadBlocked; // flag5 row num188 solid ceiling
        public bool MovingForward; // velocity sign matches facing
        public bool JustHit;
        public bool StartedAtRest; // flag6 captured before acceleration
        public bool AheadFootSolid;
        public bool AheadTorsoBlocked;
        public bool AheadHeadBlocked;
        public bool AheadAboveHeadBlocked;
        public bool TinyStepOffset;
        public bool LedgeAheadNoFloor;
        public bool TargetAtOrAboveBottom; // directionY < 0
        public bool ExpertMode;
        public bool TargetBottomAboveTop;
        public float HorizontalCenterDistancePx;
        public float PlayerWidthPx;
        public float PlayerBottomToTopGapPx;
        public bool TargetLineOfSight;
        public bool PlatformWithinSixTilesAbove;
    }

    public const float FighterRangedJumpOneBlockPx = 6f;
    public const float FighterRangedJumpTwoBlockPx = 7f;
    public const float FighterRangedJumpThreeBlockPx = 8f;
    public const float FighterRangedJumpTinyStepPx = 5f;
    public const float FighterRangedJumpLedgePx = 8f;
    public const float FighterRangedJumpLedgeSpeedMultiplier = 1.5f;
    public const float FighterRangedJumpRestHopPx = 5f;
    public const float FighterRangedJumpExpertPx = 7.9f;
    public const float FighterRangedGravityPxPerTickSq = 0.3f;
    public const float FighterRangedMaxFallPxPerTick = 10f;
    public const int FighterRangedStuckThresholdTicks = 60;
    public const int FighterRangedStuckResetTicks = 600;
    public const float FighterRangedExpertHorizontalLimitPx = 60f;
    public const float FighterRangedExpertVerticalLimitPx = 96f;
    public const float FighterRangedVanillaPlayerWidthPx = 20f;

    /// <summary>
    /// Vanilla AI_003 ai[3] stuck counter (NPC.cs 48382-48402). flag9 is false
    /// for every ranged archetype; flag10 false while ai[2] > 0 disables the
    /// update for most ranged types (caller passes update false while attacking).
    /// </summary>
    public static float StepFighterRangedStuckCounter(
        float stuckTicks, Vector3 velocityPx, Vector3 heading, bool grounded,
        bool movedHorizontally, bool justHit, bool playerOverlap, bool update)
    {
        if (!update) return stuckTicks;
        Vector3 horizontal = new(velocityPx.X, 0f, velocityPx.Z);
        Vector3 flatHeading = new(heading.X, 0f, heading.Z);
        if (flatHeading.LengthSquared() > 0.000001f)
            flatHeading = flatHeading.Normalized();
        float along = horizontal.Dot(flatHeading);
        bool wrongWay = grounded && along < -0.01f;
        bool movingFast = Mathf.Abs(along) > 0.9f;
        if (!movedHorizontally || stuckTicks >= FighterRangedStuckThresholdTicks || wrongWay)
            stuckTicks += 1f;
        else if (movingFast && stuckTicks > 0f)
            stuckTicks -= 1f;
        if (stuckTicks > FighterRangedStuckThresholdTicks * 10f)
            stuckTicks = 0f;
        if (justHit)
            stuckTicks = 0f;
        if (playerOverlap)
            stuckTicks = 0f;
        return stuckTicks;
    }

    /// <summary>
    /// One fixed 60 Hz vanilla AI_003 ranged jump/physics-vertical tick.
    /// Jump branches mirror NPC.cs 50548-50740 and gravity mirrors NPC.Update.
    /// </summary>
    public static FighterRangedJumpState StepFighterRangedJump(
        FighterRangedJumpState state, in FighterRangedJumpContext ctx)
    {
        state.JumpedThisTick = false;
        state.JumpKind = FighterRangedJumpKind.None;

        // Vanilla collision leaves velocity.Y at zero on the ground.
        if (ctx.OnFloor && state.VelocityPx.Y <= 0f)
            state.VelocityPx.Y = 0f;

        if (ctx.OnFloor && ctx.FloorSupport && !ctx.OverheadBlocked &&
            state.VelocityPx.Y == 0f && ctx.MovingForward)
        {
            // NPC.cs 50660-50699 wall / obstacle jumps.
            if (ctx.AheadHeadBlocked)
            {
                state.VelocityPx.Y = ctx.AheadAboveHeadBlocked
                    ? FighterRangedJumpThreeBlockPx
                    : FighterRangedJumpTwoBlockPx;
                state.JumpKind = ctx.AheadAboveHeadBlocked
                    ? FighterRangedJumpKind.ThreeBlock
                    : FighterRangedJumpKind.TwoBlock;
                state.JumpedThisTick = true;
            }
            else if (ctx.AheadTorsoBlocked)
            {
                state.VelocityPx.Y = FighterRangedJumpOneBlockPx;
                state.JumpKind = FighterRangedJumpKind.OneBlock;
                state.JumpedThisTick = true;
            }
            else if (ctx.TinyStepOffset && ctx.AheadFootSolid)
            {
                state.VelocityPx.Y = FighterRangedJumpTinyStepPx;
                state.JumpKind = FighterRangedJumpKind.TinyStep;
                state.JumpedThisTick = true;
            }
            else if (ctx.TargetAtOrAboveBottom && ctx.LedgeAheadNoFloor)
            {
                state.VelocityPx.Y = FighterRangedJumpLedgePx;
                state.VelocityPx.X *= FighterRangedJumpLedgeSpeedMultiplier;
                state.VelocityPx.Z *= FighterRangedJumpLedgeSpeedMultiplier;
                state.JumpKind = FighterRangedJumpKind.Ledge;
                state.JumpedThisTick = true;
            }

            // NPC.cs 50701-50702 rest hop.
            if (!state.JumpedThisTick && ctx.StartedAtRest && !ctx.JustHit &&
                state.StuckTicks == 1f)
            {
                state.VelocityPx.Y = FighterRangedJumpRestHopPx;
                state.JumpKind = FighterRangedJumpKind.RestHop;
                state.JumpedThisTick = true;
            }

            // NPC.cs 50704-50739 Expert elevated-target jump.
            if (!state.JumpedThisTick && ctx.ExpertMode &&
                ctx.TargetBottomAboveTop &&
                Mathf.Abs(ctx.HorizontalCenterDistancePx) < ctx.PlayerWidthPx * 3f &&
                ctx.TargetLineOfSight &&
                (ctx.PlayerBottomToTopGapPx < FighterRangedExpertVerticalLimitPx ||
                    ctx.PlatformWithinSixTilesAbove))
            {
                state.VelocityPx.Y = FighterRangedJumpExpertPx;
                state.JumpKind = FighterRangedJumpKind.Expert;
                state.JumpedThisTick = true;
            }
        }

        // NPC.Update applies gravity after AI; resting grounded bodies cancel it.
        if (!ctx.OnFloor || state.JumpedThisTick)
        {
            state.VelocityPx.Y -= FighterRangedGravityPxPerTickSq;
            if (state.VelocityPx.Y < -FighterRangedMaxFallPxPerTick)
                state.VelocityPx.Y = -FighterRangedMaxFallPxPerTick;
        }
        else
        {
            state.VelocityPx.Y = 0f;
        }
        return state;
    }

    private static bool FighterRangedUpdatesStuckWhileAttacking(
        FighterRangedArchetype kind) => kind is
            FighterRangedArchetype.BoneThrowingSkeleton or
            FighterRangedArchetype.GreekSkeleton or
            FighterRangedArchetype.DrManFly or
            FighterRangedArchetype.Paladin;

    private FighterRangedJumpContext BuildFighterRangedJumpContext(
        Player target, bool grounded, bool movingForward, bool justHit,
        bool startedAtRest, Vector3 heading, out bool stepPossible)
    {
        stepPossible = false;
        float halfHeight = Ai003ColliderHalfHeight();
        float radius = Ai003ColliderRadius();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 selfTop = GlobalPosition + Vector3.Up * halfHeight;
        float playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
        Vector3 delta = target.GlobalPosition - GlobalPosition;
        float horizontal = new Vector2(delta.X, delta.Z).Length();
        var ctx = new FighterRangedJumpContext
        {
            OnFloor = grounded,
            MovingForward = movingForward,
            JustHit = justHit,
            StartedAtRest = startedAtRest,
            TargetAtOrAboveBottom = playerBottom >= feet.Y - 0.01f,
            ExpertMode = LootComponent.IsExpertDifficulty(
                Player?.MainScene?.WorldDifficulty),
            TargetBottomAboveTop = playerBottom > selfTop.Y,
            HorizontalCenterDistancePx = horizontal / FighterRangedPixel,
            PlayerWidthPx = FighterRangedVanillaPlayerWidthPx,
            PlayerBottomToTopGapPx =
                (playerBottom - selfTop.Y) / FighterRangedPixel,
        };
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return ctx;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return ctx;
        bool Solid(Vector3I cell) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        Vector3I selfFeetCell = FluidSystem.WorldToCell(
            feet + Vector3.Up * 0.05f);
        ctx.FloorSupport = Solid(selfFeetCell + Vector3I.Down);
        Vector3 overheadPoint = GlobalPosition + Vector3.Up *
            (halfHeight + 9f * FighterRangedPixel);
        ctx.OverheadBlocked = Solid(
            FluidSystem.WorldToCell(overheadPoint));
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        heading = new Vector3(heading.X, 0f, heading.Z);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        else
            heading = heading.Normalized();

        // Vanilla 50490-50546 tiny-step offset check uses the feet cell
        // remainder relative to the tile grid in screen Y pixels.
        Vector3 localFeet = terrain.ToLocal(feet);
        float screenFeetPx = -localFeet.Y * 16f;
        int feetRow = Mathf.FloorToInt((screenFeetPx - 15f) / 16f);
        ctx.TinyStepOffset = screenFeetPx - feetRow * 16f > 20f;

        Vector3 probe = feet + heading * (radius + 0.06f) +
            Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        ctx.AheadFootSolid = Solid(feetCell);
        ctx.AheadTorsoBlocked = Solid(feetCell + Vector3I.Up);
        ctx.AheadHeadBlocked = Solid(feetCell + Vector3I.Up * 2);
        ctx.AheadAboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        stepPossible = ctx.AheadFootSolid && !ctx.AheadTorsoBlocked &&
            !ctx.AheadHeadBlocked && !ctx.AheadAboveHeadBlocked &&
            !Solid(feetCell + Vector3I.Up * 4);
        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(
            probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !ctx.AheadFootSolid &&
            !ctx.AheadTorsoBlocked && !ctx.AheadHeadBlocked &&
            !ctx.AheadAboveHeadBlocked;
        ctx.LedgeAheadNoFloor = verticallyClear && !floorAhead && !floorNext;

        if (ctx.ExpertMode && ctx.TargetBottomAboveTop &&
            Mathf.Abs(ctx.HorizontalCenterDistancePx) <
                FighterRangedExpertHorizontalLimitPx)
        {
            ctx.TargetLineOfSight = Ai003WorldCanHit(target);
            if (ctx.PlayerBottomToTopGapPx >=
                FighterRangedExpertVerticalLimitPx)
            {
                for (int i = 0; i < 6; i++)
                {
                    int model = (int)tool.GetVoxel(
                        selfFeetCell + Vector3I.Up * i);
                    if (Blocks.IsPlatformModel(model))
                    {
                        ctx.PlatformWithinSixTilesAbove = true;
                        break;
                    }
                }
            }
        }
        return ctx;
    }
}
