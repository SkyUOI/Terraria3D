using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 519 Solar Goop (NPC.cs SetDefaults 12991-13004, AI_099
/// 33736-33794). noGravity projectile-like enemy whose AI applies 0.2 px/tick^2
/// downward gravity (Terraria Y-down => Godot Y-up -0.2) capped at 12 px/tick.
/// If velocity.Y is zero while ai[0] == 0 it immediately enters ai[0] = 1,
/// ai[1] = 0 and returns without moving; while ai[0] == 1 it zeroes velocity,
/// holds position, increments ai[1], and after ai[1] >= 5 triggers the scale
/// effect/removal. While flying it stores rotation = velocity angle - pi/2 in
/// state only. Runtime terrain contact zeroes the collided velocity component
/// so a floor hit makes velocity.Y zero for the next AI tick.
/// </summary>
public partial class Enemy
{
    public struct Ai099State
    {
        public float Ai0;
        public float Ai1;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public float Rotation;
        public bool SkipMovementThisTick;
        public bool Expired;
    }

    public const float Ai099Pixel = 0.03125f;
    public const float Ai099GravityPx = 0.2f;
    public const float Ai099MaxFallPx = 12f;
    public const float Ai099SettleTicks = 5f;

    private bool _ai099SolarGoopActive;
    private Ai099State _ai099State;
    private float _ai099TickAccumulator;

    public bool IsAi099SolarGoop => _ai099SolarGoopActive;
    public Ai099State Ai099Snapshot => _ai099State;
    public float Ai099Ai0 => _ai099State.Ai0;
    public float Ai099Ai1 => _ai099State.Ai1;
    public Vector3 Ai099VelocityPx => _ai099State.VelocityPx;
    public float Ai099RotationRadians => _ai099State.Rotation;
    public bool Ai099Expired { get; private set; }

    private void ConfigureAi099SolarGoop()
    {
        _ai099SolarGoopActive = TypeId == "SolarGoop";
        if (!_ai099SolarGoopActive) return;
        _ai099State = default;
        _ai099TickAccumulator = 0f;
        Ai099Expired = false;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_099 Solar Goop tick (pure).</summary>
    public static Ai099State StepAi099State(Ai099State state)
    {
        state.SkipMovementThisTick = false;
        state.Expired = false;

        if (state.VelocityPx.Y == 0f && state.Ai0 == 0f)
        {
            state.Ai0 = 1f;
            state.Ai1 = 0f;
            state.SkipMovementThisTick = true;
            return state;
        }

        if (state.Ai0 == 1f)
        {
            state.VelocityPx = Vector3.Zero;
            state.SkipMovementThisTick = true;
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai099SettleTicks)
                state.Expired = true;
            return state;
        }

        // Terraria velocity.Y += 0.2 (Y-down) => Godot Y-up -= 0.2.
        state.VelocityPx.Y -= Ai099GravityPx;
        if (state.VelocityPx.Y < -Ai099MaxFallPx)
            state.VelocityPx.Y = -Ai099MaxFallPx;
        // Terraria velocity.ToRotation() - pi/2 mapped from Y-down to Y-up.
        state.Rotation = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X) -
            Mathf.Pi / 2f;
        return state;
    }

    private void TickAi099SolarGoop(float dt)
    {
        if (!_ai099SolarGoopActive || IsDead || dt <= 0f) return;
        _ai099TickAccumulator += dt * 60f;
        int steps = (int)_ai099TickAccumulator;
        if (steps <= 0) return;
        _ai099TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion() || Ai099Expired) return;
            StepAi099RuntimeTick();
        }
    }

    private void StepAi099RuntimeTick()
    {
        _ai099State = StepAi099State(_ai099State);
        if (_ai099State.Expired)
        {
            Ai099Expired = true;
            QueueFree();
            return;
        }
        if (_ai099State.SkipMovementThisTick) return;
        var collision = MoveAndCollide(_ai099State.VelocityPx * Ai099Pixel);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f)
        {
            if (_ai099State.VelocityPx.Y < 0f)
                _ai099State.VelocityPx.Y = 0f;
            return;
        }
        if (normal.Y < -0.5f)
        {
            if (_ai099State.VelocityPx.Y > 0f)
                _ai099State.VelocityPx.Y = 0f;
            return;
        }
        Vector3 flatNormal = new(normal.X, 0f, normal.Z);
        if (flatNormal.LengthSquared() <= 0.01f) return;
        flatNormal = flatNormal.Normalized();
        float into = _ai099State.VelocityPx.X * flatNormal.X +
            _ai099State.VelocityPx.Z * flatNormal.Z;
        if (into < 0f)
        {
            _ai099State.VelocityPx.X -= into * flatNormal.X;
            _ai099State.VelocityPx.Z -= into * flatNormal.Z;
        }
    }

    public void ResetAi099StateForTest()
    {
        _ai099State = default;
        _ai099TickAccumulator = 0f;
        Ai099Expired = false;
    }

    public void SetAi099StateForTest(float ai0, float ai1, Vector3 velocityPx)
    {
        _ai099State = new Ai099State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            VelocityPx = velocityPx,
        };
    }

    public void AdvanceAi099ForTest(int ticks)
    {
        if (!_ai099SolarGoopActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion() || Ai099Expired) return;
            StepAi099RuntimeTick();
        }
    }
}
