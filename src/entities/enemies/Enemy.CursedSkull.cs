using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 34 Cursed Skull (NPC.cs SetDefaults case 34, aiStyle 10, AI block at
/// NPC.cs 18393-18585). 2D pixel/tick values map to 3D with 1 px = 0.03125 world
/// units and 60 ticks/second. Vanilla noGravity/noTileCollide is represented by
/// direct per-tick position integration instead of CharacterBody3D collision sliding.
/// </summary>
public partial class Enemy
{
    public const float CursedSkullPixel = 0.03125f;
    public const float CursedSkullBoostStartTicks = 600f;
    public const float CursedSkullBoostResetTicks = 650f;
    public const float CursedSkullNearRangePx = 250f;
    public const float CursedSkullMidRangePx = 300f;
    public const float CursedSkullFarRangePx = 350f;

    public struct CursedSkullState
    {
        public float Timer;                 // vanilla ai[1]
        public float Oscillator;            // vanilla ai[0]
        public Vector3 VelocityPxPerTick;   // vanilla velocity in pixels/tick (X, Y vertical, Z depth)
    }

    private bool _cursedSkullActive;
    private CursedSkullState _cursedSkullState;
    private float _cursedSkullTickAccumulator;

    public bool IsCursedSkull => _cursedSkullActive;
    public int CursedSkullTimerTicks => (int)_cursedSkullState.Timer;
    public float CursedSkullOscillator => _cursedSkullState.Oscillator;
    public Vector3 CursedSkullVelocityPxPerTick => _cursedSkullState.VelocityPxPerTick;

    private void ConfigureCursedSkull()
    {
        _cursedSkullActive = true;
        _cursedSkullState = default;
        _cursedSkullTickAccumulator = 0f;
        IsFlying = true;
        // Vanilla NPC.cs case 34: noGravity = true, noTileCollide = true.
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float AccelerateCursedSkullComponent(float current, float target, float accel)
    {
        if (current < target) return current + accel;
        if (current > target) return current - accel;
        return current;
    }

    /// <summary>
    /// One fixed 60 Hz vanilla AI_010 tick for NPC 34 (Cursed Skull). toTargetPx is
    /// target center minus self center in vanilla pixel units.
    /// </summary>
    internal static CursedSkullState StepCursedSkullState(CursedSkullState state, Vector3 toTargetPx)
    {
        float distance = toTargetPx.Length();
        float speed = 1f;
        float accel = 0.011f;

        state.Timer += 1f;
        bool boosted = state.Timer > CursedSkullBoostStartTicks;
        if (boosted)
        {
            accel *= 8f;
            speed = 4f;
            if (state.Timer > CursedSkullBoostResetTicks)
                state.Timer = 0f;
        }
        else if (distance < CursedSkullNearRangePx)
        {
            state.Oscillator += 0.9f;
            if (state.Oscillator > 0f)
                state.VelocityPxPerTick.Y += 0.019f;
            else
                state.VelocityPxPerTick.Y -= 0.019f;
            if (state.Oscillator < -100f || state.Oscillator > 100f)
                state.VelocityPxPerTick.X += 0.019f;
            else
                state.VelocityPxPerTick.X -= 0.019f;
            if (state.Oscillator > 200f)
                state.Oscillator = -200f;
        }

        if (distance > CursedSkullFarRangePx)
        {
            speed = 5f;
            accel = 0.3f;
        }
        else if (distance > CursedSkullMidRangePx)
        {
            speed = 3f;
            accel = 0.2f;
        }
        else if (distance > CursedSkullNearRangePx)
        {
            speed = 1.5f;
            accel = 0.1f;
        }

        Vector3 targetVelocity = distance > 0.0001f ? toTargetPx / distance * speed : Vector3.Zero;
        state.VelocityPxPerTick = new Vector3(
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.X, targetVelocity.X, accel),
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.Y, targetVelocity.Y, accel),
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.Z, targetVelocity.Z, accel));
        return state;
    }

    private void TickCursedSkull(float dt)
    {
        if (!_cursedSkullActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;

        _cursedSkullTickAccumulator += dt * 60f;
        int steps = (int)_cursedSkullTickAccumulator;
        if (steps <= 0) return;
        _cursedSkullTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
            StepCursedSkullTick(target);
    }

    private void StepCursedSkullTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTargetPx = (targetCenter - center) / CursedSkullPixel;
        _cursedSkullState = StepCursedSkullState(_cursedSkullState, toTargetPx);
        GlobalPosition += _cursedSkullState.VelocityPxPerTick * CursedSkullPixel;
    }

    public void ResetCursedSkullStateForTest() => SetCursedSkullTimerForTest(0f);

    public void SetCursedSkullTimerForTest(float timer)
    {
        _cursedSkullState = new CursedSkullState { Timer = timer };
        _cursedSkullTickAccumulator = 0f;
    }

    public void AdvanceCursedSkullForTest(int ticks)
    {
        if (!_cursedSkullActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepCursedSkullTick(target);
        }
    }
}
