using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla singleton enemy AIs ported from Terraria 1.4.6.2:
/// - TruffleWormDigger 375 AI_006_Worms (NPC.cs 11473-11490, 43151-44226):
///   10x10 noGravity/noTileCollide behindTiles head with speed 6 / accel .15,
///   16 px grid-snapped target vector inverted to flee the player, flag3
///   underground/missing-player branch steering and rotation atan2(vy,vx)+pi/2.
/// - DD2AttackerTest 547 AI_104 (NPC.cs 13531-13541, 34412-34414): active=false
///   on its first tick.
/// 2D screen pixels (+X right, +Y down) map to world X and -Godot Y at fixed Z.
/// </summary>
public partial class Enemy
{
    public struct Ai006DiggerState
    {
        public float VelocityXPx; // vanilla screen pixels/tick
        public float VelocityYPx; // +down, Godot world Y = -YPx
        public float Rotation;
    }

    public struct Ai006DiggerContext
    {
        public bool TargetValid;
        public float TargetDeltaXPx;
        public float TargetDeltaYPx;
        public bool InsideSolidOrLiquid;
        public bool NoPlayerWithin1000Px;
    }

    public const float Ai006DiggerPixel = 1f / 32f;
    public const float Ai006DiggerMaxSpeedPx = 6f;
    public const float Ai006DiggerAccelPx = 0.15f;
    public const float Ai006DiggerGridPx = 16f;
    public const float Ai006DiggerFallGravityPx = 0.11f;
    public const float Ai006DiggerAirAccelPx = 0.165f;

    public static Ai006DiggerState StepAi006TruffleDiggerState(
        Ai006DiggerState state, in Ai006DiggerContext ctx)
    {
        if (!ctx.TargetValid) return state;
        // Callers pass the vanilla 16 px snapped, inverted target delta
        // (NPC.cs 43940-43949 / ResolveAi006TruffleDiggerDelta).
        float desiredX = ctx.TargetDeltaXPx;
        float desiredY = ctx.TargetDeltaYPx;
        bool inside = ctx.InsideSolidOrLiquid || ctx.NoPlayerWithin1000Px;
        if (!inside)
        {
            state.VelocityYPx += Ai006DiggerFallGravityPx;
            if (state.VelocityYPx > Ai006DiggerMaxSpeedPx)
                state.VelocityYPx = Ai006DiggerMaxSpeedPx;
            if (MathF.Abs(state.VelocityXPx) + MathF.Abs(state.VelocityYPx) <
                Ai006DiggerMaxSpeedPx * 0.4f)
            {
                if (state.VelocityXPx < 0f)
                    state.VelocityXPx -= Ai006DiggerAccelPx * 1.1f;
                else
                    state.VelocityXPx += Ai006DiggerAccelPx * 1.1f;
            }
            else if (state.VelocityYPx == Ai006DiggerMaxSpeedPx)
            {
                if (state.VelocityXPx < desiredX)
                    state.VelocityXPx += Ai006DiggerAccelPx;
                else if (state.VelocityXPx > desiredX)
                    state.VelocityXPx -= Ai006DiggerAccelPx;
            }
            else if (state.VelocityYPx > 4f)
            {
                if (state.VelocityXPx < 0f)
                    state.VelocityXPx += Ai006DiggerAccelPx * 0.9f;
                else
                    state.VelocityXPx -= Ai006DiggerAccelPx * 0.9f;
            }
            state.Rotation = MathF.Atan2(state.VelocityYPx,
                state.VelocityXPx) + MathF.PI / 2f;
            return state;
        }

        // NPC.cs 44041-44187: normalize inverted target vector to speed 6,
        // then steer velocity toward it with accel .15 / .165 cross-axis.
        float length = MathF.Sqrt(desiredX * desiredX + desiredY * desiredY);
        float absX = MathF.Abs(desiredX);
        float absY = MathF.Abs(desiredY);
        if (length > 0.0001f)
        {
            float scale = Ai006DiggerMaxSpeedPx / length;
            desiredX *= scale;
            desiredY *= scale;
        }
        bool sameSign =
            (state.VelocityXPx > 0f && desiredX > 0f) ||
            (state.VelocityXPx < 0f && desiredX < 0f) ||
            (state.VelocityYPx > 0f && desiredY > 0f) ||
            (state.VelocityYPx < 0f && desiredY < 0f);
        if (sameSign)
        {
            if (state.VelocityXPx < desiredX)
                state.VelocityXPx += Ai006DiggerAccelPx;
            else if (state.VelocityXPx > desiredX)
                state.VelocityXPx -= Ai006DiggerAccelPx;
            if (state.VelocityYPx < desiredY)
                state.VelocityYPx += Ai006DiggerAccelPx;
            else if (state.VelocityYPx > desiredY)
                state.VelocityYPx -= Ai006DiggerAccelPx;
            if (MathF.Abs(desiredY) < Ai006DiggerMaxSpeedPx * 0.2f &&
                ((state.VelocityXPx > 0f && desiredX < 0f) ||
                 (state.VelocityXPx < 0f && desiredX > 0f)))
            {
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx += Ai006DiggerAccelPx * 2f;
                else
                    state.VelocityYPx -= Ai006DiggerAccelPx * 2f;
            }
            if (MathF.Abs(desiredX) < Ai006DiggerMaxSpeedPx * 0.2f &&
                ((state.VelocityYPx > 0f && desiredY < 0f) ||
                 (state.VelocityYPx < 0f && desiredY > 0f)))
            {
                if (state.VelocityXPx > 0f)
                    state.VelocityXPx += Ai006DiggerAccelPx * 2f;
                else
                    state.VelocityXPx -= Ai006DiggerAccelPx * 2f;
            }
        }
        else if (absX > absY)
        {
            if (state.VelocityXPx < desiredX)
                state.VelocityXPx += Ai006DiggerAccelPx * 1.1f;
            else if (state.VelocityXPx > desiredX)
                state.VelocityXPx -= Ai006DiggerAccelPx * 1.1f;
            if (MathF.Abs(state.VelocityXPx) + MathF.Abs(state.VelocityYPx) <
                Ai006DiggerMaxSpeedPx * 0.5f)
            {
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx += Ai006DiggerAccelPx;
                else
                    state.VelocityYPx -= Ai006DiggerAccelPx;
            }
        }
        else
        {
            if (state.VelocityYPx < desiredY)
                state.VelocityYPx += Ai006DiggerAccelPx * 1.1f;
            else if (state.VelocityYPx > desiredY)
                state.VelocityYPx -= Ai006DiggerAccelPx * 1.1f;
            if (MathF.Abs(state.VelocityXPx) + MathF.Abs(state.VelocityYPx) <
                Ai006DiggerMaxSpeedPx * 0.5f)
            {
                if (state.VelocityXPx > 0f)
                    state.VelocityXPx += Ai006DiggerAccelPx;
                else
                    state.VelocityXPx -= Ai006DiggerAccelPx;
            }
        }
        state.Rotation = MathF.Atan2(state.VelocityYPx, state.VelocityXPx) +
            MathF.PI / 2f;
        return state;
    }

    /// <summary>Vanilla grid-snapped inverted (375) target delta from self.</summary>
    public static (float X, float Y) ResolveAi006TruffleDiggerDelta(
        float selfCenterXPx, float selfCenterYPx,
        float targetCenterXPx, float targetCenterYPx)
    {
        // Vanilla uses C# (int)(value / 16f) * 16, which truncates toward zero.
        float snappedSelfX = (int)(selfCenterXPx / Ai006DiggerGridPx) *
            Ai006DiggerGridPx;
        float snappedSelfY = (int)(selfCenterYPx / Ai006DiggerGridPx) *
            Ai006DiggerGridPx;
        float snappedTargetX = (int)(targetCenterXPx / Ai006DiggerGridPx) *
            Ai006DiggerGridPx;
        float snappedTargetY = (int)(targetCenterYPx / Ai006DiggerGridPx) *
            Ai006DiggerGridPx;
        return (-(snappedTargetX - snappedSelfX),
            -(snappedTargetY - snappedSelfY));
    }

    public static bool StepAi104State(bool active) => false;

    private bool _ai006DiggerActive;
    private Ai006DiggerState _ai006DiggerState;
    private float _ai006DiggerAccumulator;
    private float _ai006DiggerZ;
    private bool _ai104Active;

    public bool IsAi006TruffleDigger => _ai006DiggerActive;
    public Ai006DiggerState Ai006DiggerSnapshot => _ai006DiggerState;
    public float Ai006DiggerVelocityXPx => _ai006DiggerState.VelocityXPx;
    public float Ai006DiggerVelocityYPx => _ai006DiggerState.VelocityYPx;
    public float Ai006DiggerRotation => _ai006DiggerState.Rotation;
    public int Ai006DiggerTicksProcessed { get; private set; }
    public bool IsAi104Active => _ai104Active;

    private void ConfigureAi006TruffleDigger()
    {
        _ai006DiggerActive = TypeId == "TruffleWormDigger";
        if (!_ai006DiggerActive) return;
        _ai006DiggerState = new Ai006DiggerState();
        _ai006DiggerAccumulator = 0f;
        _ai006DiggerZ = GlobalPosition.Z;
        Ai006DiggerTicksProcessed = 0;
        IsFlying = true;
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void ConfigureAi104()
    {
        _ai104Active = TypeId == "DD2AttackerTest";
        if (!_ai104Active) return;
        IsFlying = true;
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private bool Ai006DiggerBoxOverlapsSolidOrFluid(VoxelTool? tool,
        Main? main, Vector3 worldCenter, float widthPx, float heightPx)
    {
        if (main?.Terrain == null || tool == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldCenter);
        float halfW = widthPx * 0.5f / 16f;
        float halfH = heightPx * 0.5f / 16f;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - halfW + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + halfW - 0.0001f);
        var fluids = main.FluidSystem;
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (Blocks.IsSolidModel(model)) return true;
                    if (fluids != null)
                    {
                        Vector3 w = main.Terrain.ToGlobal(
                            new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                        if (fluids.GetFluidAt(w) != FluidType.None) return true;
                    }
                }
        return false;
    }

    private void TickAi006TruffleDigger(float dt)
    {
        if (!_ai006DiggerActive || IsDead || dt <= 0f) return;
        _ai006DiggerAccumulator += dt * 60f;
        int steps = (int)_ai006DiggerAccumulator;
        if (steps <= 0) return;
        _ai006DiggerAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !GodotObject.IsInstanceValid(this)) return;
            StepAi006DiggerRuntimeTick();
        }
    }

    private void StepAi006DiggerRuntimeTick()
    {
        var main = Player?.MainScene;
        var target = Player;
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        float px = Ai006DiggerPixel;
        float selfX = GlobalPosition.X / px;
        float selfY = -GlobalPosition.Y / px;
        float targetX = targetValid && target != null
            ? target.GlobalPosition.X / px : selfX;
        float targetY = targetValid && target != null
            ? -target.GlobalPosition.Y / px : selfY;
        float deltaX = 0f, deltaY = 0f;
        if (targetValid)
        {
            (deltaX, deltaY) = ResolveAi006TruffleDiggerDelta(
                selfX, selfY, targetX, targetY);
        }
        bool farFromPlayer = !targetValid ||
            MathF.Abs(targetX - selfX) >= 1000f ||
            MathF.Abs(targetY - selfY) >= 1000f;
        bool inside = farFromPlayer;
        if (!inside && main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            inside = Ai006DiggerBoxOverlapsSolidOrFluid(tool, main,
                GlobalPosition, 10f, 10f);
        }
        var ctx = new Ai006DiggerContext
        {
            TargetValid = targetValid,
            TargetDeltaXPx = deltaX,
            TargetDeltaYPx = deltaY,
            InsideSolidOrLiquid = inside,
            NoPlayerWithin1000Px = farFromPlayer,
        };
        _ai006DiggerState = StepAi006TruffleDiggerState(_ai006DiggerState, ctx);
        Ai006DiggerTicksProcessed++;
        GlobalPosition += new Vector3(
            _ai006DiggerState.VelocityXPx * px,
            -_ai006DiggerState.VelocityYPx * px,
            0f);
        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y,
            _ai006DiggerZ);
        Velocity = new Vector3(
            _ai006DiggerState.VelocityXPx * px * 60f,
            -_ai006DiggerState.VelocityYPx * px * 60f,
            0f);
    }

    public void SetAi006DiggerStateForTest(float vx, float vy)
    {
        _ai006DiggerState.VelocityXPx = vx;
        _ai006DiggerState.VelocityYPx = vy;
    }

    public void AdvanceAi006DiggerForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && _ai006DiggerActive; i++)
            StepAi006DiggerRuntimeTick();
    }

    public void AdvanceAi104ForTest()
    {
        if (!_ai104Active) return;
        _ai104Active = StepAi104State(_ai104Active);
        CollisionMask = 0;
        QueueFree();
    }
}
