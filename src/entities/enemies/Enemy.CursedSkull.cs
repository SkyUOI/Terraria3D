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
    public const float GiantCursedSkullChargeRangePx = 500f;
    public const float GiantCursedSkullChargeStartTicks = 120f;
    public const float GiantCursedSkullChargeEndTicks = 40f;
    public const float GiantCursedSkullChargeFireTick = 20f;
    public const int GiantCursedSkullShadowflameExtraUpdates = 2;
    public const float GiantCursedSkullShadowflameSpeedPxPerUpdate = 6f;
    public const float GiantCursedSkullShadowflameEffectiveSpeedPx =
        GiantCursedSkullShadowflameSpeedPxPerUpdate * (GiantCursedSkullShadowflameExtraUpdates + 1);
    public const float GiantCursedSkullShadowflameLifeSeconds = 60f;

    public struct CursedSkullState
    {
        public float Timer;                 // vanilla ai[1]
        public float Oscillator;            // vanilla ai[0]
        public float ChargeTimer;           // NPC 289 vanilla ai[2]
        public float ChargeMode;            // NPC 289 vanilla ai[3] (0 idle, 1 charging)
        public bool FireShadowflames;        // projectile 299 spawn event for this tick
        public Vector3 VelocityPxPerTick;   // vanilla velocity in pixels/tick (X, Y vertical, Z depth)
        public int FacingSign;              // vanilla direction (1 right, -1 left)
        public int SpriteDirection;         // vanilla spriteDirection
        public float RotationRadians;       // vanilla rotation (screen-space radians)
    }

    private bool _cursedSkullActive;
    private bool _giantCursedSkull;
    private CursedSkullState _cursedSkullState;
    private float _cursedSkullTickAccumulator;

    public bool IsCursedSkull => _cursedSkullActive;
    public bool IsGiantCursedSkull => _giantCursedSkull;
    public int CursedSkullTimerTicks => (int)_cursedSkullState.Timer;
    public float CursedSkullOscillator => _cursedSkullState.Oscillator;
    public float GiantCursedSkullChargeTimer => _cursedSkullState.ChargeTimer;
    public float GiantCursedSkullChargeMode => _cursedSkullState.ChargeMode;
    public int GiantCursedSkullShadowflamesSpawned { get; private set; }
    public Vector3 CursedSkullVelocityPxPerTick => _cursedSkullState.VelocityPxPerTick;
    public int CursedSkullFacingSign => _cursedSkullState.FacingSign;
    public int CursedSkullSpriteDirection => _cursedSkullState.SpriteDirection;
    public float CursedSkullRotationRadians => _cursedSkullState.RotationRadians;

    private void ConfigureCursedSkull()
    {
        _cursedSkullActive = true;
        _giantCursedSkull = TypeId == "GiantCursedSkull";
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
    internal static CursedSkullState StepCursedSkullState(CursedSkullState state, Vector3 toTargetPx,
        bool giantCursedSkull = false, bool targetDead = false)
    {
        float distance = toTargetPx.Length();
        float speed = 1f;
        float accel = 0.011f;

        state.FireShadowflames = false;
        if (Mathf.Abs(toTargetPx.X) > 0.0001f)
            state.FacingSign = toTargetPx.X >= 0f ? 1 : -1;
        else if (state.FacingSign == 0)
            state.FacingSign = 1;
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
        // Vanilla saves num154/num155 (normal target velocity) before the dead
        // player fallback; rotation/spriteDirection use that saved direction.
        Vector3 savedTarget = targetVelocity;
        if (targetDead)
            targetVelocity = new Vector3(state.FacingSign * speed * 0.5f, speed * 0.5f, 0f);
        state.VelocityPxPerTick = new Vector3(
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.X, targetVelocity.X, accel),
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.Y, targetVelocity.Y, accel),
            AccelerateCursedSkullComponent(state.VelocityPxPerTick.Z, targetVelocity.Z, accel));

        // Vanilla rotation 18548-18560 (flag13 false for 34/289, flag14 false for
        // these types): right target -> spriteDirection -1, left -> +1, +PI.
        if (savedTarget.X > 0f)
        {
            state.SpriteDirection = -1;
            state.RotationRadians = Mathf.Atan2(0f - savedTarget.Y, savedTarget.X);
        }
        else if (savedTarget.X < 0f)
        {
            state.SpriteDirection = 1;
            state.RotationRadians = Mathf.Atan2(0f - savedTarget.Y, savedTarget.X) + Mathf.Pi;
        }

        // NPC.cs 18557-18605 type == 289: charge cycle within 500 px, firing
        // Projectile 299 Shadowflames at ai[2] == 20 while ai[3] == 1.
        if (giantCursedSkull)
        {
            if (distance <= GiantCursedSkullChargeRangePx)
            {
                state.ChargeTimer += 1f;
                if (state.ChargeMode == 0f)
                {
                    if (state.ChargeTimer > GiantCursedSkullChargeStartTicks)
                    {
                        state.ChargeTimer = 0f;
                        state.ChargeMode = 1f;
                    }
                }
                else
                {
                    if (state.ChargeTimer > GiantCursedSkullChargeEndTicks)
                        state.ChargeMode = 0f;
                    if (state.ChargeTimer == GiantCursedSkullChargeFireTick)
                        state.FireShadowflames = true;
                }
            }
            else
            {
                state.ChargeTimer = 0f;
                state.ChargeMode = 0f;
            }
        }
        return state;
    }

    private void TickCursedSkull(float dt)
    {
        if (!_cursedSkullActive || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found)
        {
            if (Player != null && GodotObject.IsInstanceValid(Player) && Player.IsDead)
            {
                _cursedSkullTickAccumulator += dt * 60f;
                int deadSteps = (int)_cursedSkullTickAccumulator;
                if (deadSteps <= 0) return;
                _cursedSkullTickAccumulator -= deadSteps;
                if (deadSteps > 8) deadSteps = 8;
                for (int i = 0; i < deadSteps; i++)
                    StepCursedSkullTick(Player);
            }
            return;
        }
        _cursedSkullTickAccumulator += dt * 60f;
        int steps = (int)_cursedSkullTickAccumulator;
        if (steps <= 0) return;
        _cursedSkullTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
            StepCursedSkullTick(aggroTarget.Position, aggroTarget.LocalPlayer, targetDead: false);
    }

    private void StepCursedSkullTick(Player target) =>
        StepCursedSkullTick(target.GlobalPosition, target, target.IsDead);

    private void StepCursedSkullTick(Vector3 targetPos, Player? targetPlayer, bool targetDead)
    {
        Vector3 targetCenter = targetPos + Vector3.Up * 0.8f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTargetPx = (targetCenter - center) / CursedSkullPixel;
        _cursedSkullState = StepCursedSkullState(_cursedSkullState, toTargetPx, _giantCursedSkull,
            targetDead: targetDead);
        if (_cursedSkullState.FireShadowflames && !targetDead)
            SpawnGiantCursedSkullShadowflame(targetPos, targetPlayer, center);
        GlobalPosition += _cursedSkullState.VelocityPxPerTick * CursedSkullPixel;
    }

    private void SpawnGiantCursedSkullShadowflame(Vector3 targetPos, Player? target, Vector3 center)
    {
        var spawner = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.SpawnManager;
        if (spawner == null) return;
        Vector3 toTarget = targetPos + Vector3.Up * 0.8f - center;
        Vector3 direction = toTarget.LengthSquared() > 0.000001f ? toTarget.Normalized() : Vector3.Forward;
        // Projectile 299: damage 25, velocity 6 px per update, extraUpdates=2
        // (3 updates/tick => 18 px/tick effective), timeLeft 3600 (60s), tileCollide false.
        // Mapped to a straight purple BossHazardProjectile (generic hazard; piercing/Cursed
        // Inferno buff/vanilla dust are not modeled).
        var shot = spawner.SpawnHostileProjectile(
            center,
            direction * (GiantCursedSkullShadowflameEffectiveSpeedPx * CursedSkullPixel * 60f),
            new Color(0.72f, 0.25f, 1f),
            25,
            0.42f,
            GiantCursedSkullShadowflameLifeSeconds,
            target,
            "",
            1,
            0.03f,
            8f,
            true,
            TypeId,
            this);
        shot.VanillaProjectileName = "Shadowflames";
        GiantCursedSkullShadowflamesSpawned++;
    }

    public void ResetCursedSkullStateForTest()
    {
        _cursedSkullState = default;
        _cursedSkullTickAccumulator = 0f;
    }

    public void SetCursedSkullTimerForTest(float timer)
    {
        _cursedSkullState.Timer = timer;
        _cursedSkullState.Oscillator = 0f;
        _cursedSkullState.VelocityPxPerTick = Vector3.Zero;
        _cursedSkullTickAccumulator = 0f;
    }

    public void SetGiantCursedSkullChargeForTest(float timer, float mode)
    {
        _cursedSkullState.ChargeTimer = timer;
        _cursedSkullState.ChargeMode = mode;
        _cursedSkullTickAccumulator = 0f;
    }

    public void AdvanceCursedSkullForTest(int ticks)
    {
        if (!_cursedSkullActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepCursedSkullTick(target);
        }
    }
}
