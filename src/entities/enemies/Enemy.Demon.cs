using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 62 Demon and NPC 66 Voodoo Demon (NPC.cs SetDefaults aiStyle 14,
/// standard AI_014 branch 19635-19720, shooting 19890-19915).
/// noGravity tile-colliding flight: horizontal max speed 4 px/tick with 0.1 accel
/// and 0.05 counter-steer, vertical max 1.5 px/tick with 0.04 accel and 0.03 damp,
/// bounce -0.5 with min 2/1 speeds, water damping/lift, and every 20/40/60/80 ticks
/// fires hostile Projectile 44 Demon Sickle (damage 21, 0.2 px/tick initial speed,
/// *1.06 per tick from tick 30..99, 300 tick lifetime).
/// </summary>
public partial class Enemy
{
    public const float DemonPixel = 0.03125f;
    public const float DemonHorizontalMaxSpeed = 4f;
    public const float DemonHorizontalAccel = 0.1f;
    public const float DemonHorizontalCounterSteer = 0.05f;
    public const float DemonVerticalMaxSpeed = 1.5f;
    public const float DemonVerticalAccel = 0.04f;
    public const float DemonVerticalCounterDamp = 0.03f;
    public const float DemonVerticalFastDamp = 0.05f;
    public const float DemonWaterLift = 0.5f;
    public const float DemonWaterMaxUpSpeed = 4f;
    public const int DemonFirstAttackTick = 20;
    public const int DemonAttackInterval = 20;
    public const int DemonLastAttackTick = 80;
    public const int DemonSickleDamage = 21;
    public const float DemonSickleInitialSpeedPxPerTick = 0.2f;
    public const float DemonSickleSpeedGrowthPerTick = 1.06f;
    public const int DemonSickleLifeTicks = 300;
    public const float DemonSickleAimJitterPx = 100f;

    public struct DemonState
    {
        public Vector3 VelocityPxPerTick; // Godot axes, vanilla pixels/tick
        public int AttackTimer;           // vanilla ai[0]
    }

    private bool _demonActive;
    private DemonState _demonState;
    private float _demonTickAccumulator;

    public bool IsDemon => _demonActive;
    public Vector3 DemonVelocityPxPerTick => _demonState.VelocityPxPerTick;
    public int DemonAttackTimer => _demonState.AttackTimer;
    public int DemonSicklesSpawned { get; private set; }

    private void ConfigureDemon()
    {
        _demonActive = true;
        _demonState = default;
        _demonTickAccumulator = 0f;
        DemonSicklesSpawned = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SteerDemonHorizontal(float value, float direction)
    {
        if (direction < 0f && value > -DemonHorizontalMaxSpeed)
        {
            value -= DemonHorizontalAccel;
            if (value > DemonHorizontalMaxSpeed)
                value -= DemonHorizontalAccel;
            else if (value > 0f)
                value += DemonHorizontalCounterSteer;
            if (value < -DemonHorizontalMaxSpeed)
                value = -DemonHorizontalMaxSpeed;
        }
        else if (direction > 0f && value < DemonHorizontalMaxSpeed)
        {
            value += DemonHorizontalAccel;
            if (value < -DemonHorizontalMaxSpeed)
                value += DemonHorizontalAccel;
            else if (value < 0f)
                value -= DemonHorizontalCounterSteer;
            if (value > DemonHorizontalMaxSpeed)
                value = DemonHorizontalMaxSpeed;
        }
        return value;
    }

    internal static DemonState StepDemonState(DemonState state, Vector3 toTargetPx, bool wet)
    {
        state.VelocityPxPerTick.X = SteerDemonHorizontal(
            state.VelocityPxPerTick.X, Mathf.Sign(toTargetPx.X));
        state.VelocityPxPerTick.Z = SteerDemonHorizontal(
            state.VelocityPxPerTick.Z, Mathf.Sign(toTargetPx.Z));

        float vy = state.VelocityPxPerTick.Y;
        float dirY = Mathf.Sign(toTargetPx.Y);
        if (dirY > 0f && vy < DemonVerticalMaxSpeed)
        {
            // Target above in Godot Y-up coordinates (vanilla directionY == -1).
            vy += DemonVerticalAccel;
            if (vy < -DemonVerticalMaxSpeed)
                vy += DemonVerticalFastDamp;
            else if (vy < 0f)
                vy -= DemonVerticalCounterDamp;
            if (vy > DemonVerticalMaxSpeed)
                vy = DemonVerticalMaxSpeed;
        }
        else if (dirY < 0f && vy > -DemonVerticalMaxSpeed)
        {
            vy -= DemonVerticalAccel;
            if (vy > DemonVerticalMaxSpeed)
                vy -= DemonVerticalFastDamp;
            else if (vy > 0f)
                vy += DemonVerticalCounterDamp;
            if (vy < -DemonVerticalMaxSpeed)
                vy = -DemonVerticalMaxSpeed;
        }
        state.VelocityPxPerTick.Y = vy;

        if (wet)
        {
            if (state.VelocityPxPerTick.Y < 0f)
                state.VelocityPxPerTick.Y *= 0.95f;
            state.VelocityPxPerTick.Y += DemonWaterLift;
            if (state.VelocityPxPerTick.Y > DemonWaterMaxUpSpeed)
                state.VelocityPxPerTick.Y = DemonWaterMaxUpSpeed;
        }
        return state;
    }

    private static float BounceDemonAxis(float value, float minSpeed)
    {
        float bounced = -value * 0.5f;
        if (bounced > 0f && bounced < minSpeed)
            bounced = minSpeed;
        else if (bounced < 0f && bounced > -minSpeed)
            bounced = -minSpeed;
        return bounced;
    }

    internal static DemonState BounceDemonState(DemonState state, Vector3 normal)
    {
        if (Mathf.Abs(normal.X) > 0.5f)
            state.VelocityPxPerTick.X = BounceDemonAxis(state.VelocityPxPerTick.X, 2f);
        if (Mathf.Abs(normal.Z) > 0.5f)
            state.VelocityPxPerTick.Z = BounceDemonAxis(state.VelocityPxPerTick.Z, 2f);
        if (Mathf.Abs(normal.Y) > 0.5f)
            state.VelocityPxPerTick.Y = BounceDemonAxis(state.VelocityPxPerTick.Y, 1f);
        return state;
    }

    private bool DemonInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    private void TickDemon(float dt)
    {
        if (!_demonActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _demonTickAccumulator += dt * 60f;
        int steps = (int)_demonTickAccumulator;
        if (steps <= 0) return;
        _demonTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepDemonTick(target);
        }
    }

    private void StepDemonTick(Player target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - selfCenter) / DemonPixel;
        bool wet = DemonInWater();
        _demonState = StepDemonState(_demonState, toTargetPx, wet);

        Vector3 motion = _demonState.VelocityPxPerTick * DemonPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
            _demonState = BounceDemonState(_demonState, collision.GetNormal());

        _demonState.AttackTimer++;
        int timer = _demonState.AttackTimer;
        if (timer == DemonFirstAttackTick || timer == DemonFirstAttackTick + DemonAttackInterval ||
            timer == DemonFirstAttackTick + 2 * DemonAttackInterval || timer == DemonLastAttackTick)
        {
            SpawnDemonSickle(target, selfCenter);
        }
        else if (timer >= 300 && GlobalPosition.DistanceTo(target.GlobalPosition) <= 80f &&
            timer >= 300 + GD.RandRange(0, 299))
        {
            // Vanilla AI_GlobalFiringDistanceCheck + ai[0] >= 300 + rand(300) reset.
            _demonState.AttackTimer = 0;
        }
    }

    private void SpawnDemonSickle(Player target, Vector3 origin)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = target.GlobalPosition + Vector3.Up * 0.8f;
        targetPoint.X += GD.RandRange(-100, 100) * DemonPixel;
        targetPoint.Y += GD.RandRange(-100, 100) * DemonPixel;
        Vector3 delta = targetPoint - origin;
        Vector3 direction = delta.LengthSquared() > 0.000001f ? delta.Normalized() : Vector3.Forward;
        var projectile = spawner.SpawnHostileProjectile(
            origin,
            direction * (DemonSickleInitialSpeedPxPerTick * DemonPixel * 60f),
            new Color(0.58f, 0.22f, 0.68f),
            DemonSickleDamage,
            0.65f,
            DemonSickleLifeTicks / 60f,
            target,
            "Projectile_44",
            1,
            0.028125f,
            12f,
            false,
            TypeId,
            this);
        projectile.SpeedGrowthFactorPerTick = DemonSickleSpeedGrowthPerTick;
        projectile.SpeedGrowthStartSeconds = 30f / 60f;
        projectile.SpeedGrowthEndSeconds = 100f / 60f;
        DemonSicklesSpawned++;
    }

    public void ResetDemonStateForTest()
    {
        _demonState = default;
        _demonTickAccumulator = 0f;
    }

    public void SetDemonStateForTest(int attackTimer, Vector3 velocityPxPerTick)
    {
        _demonState = new DemonState { AttackTimer = attackTimer, VelocityPxPerTick = velocityPxPerTick };
        _demonTickAccumulator = 0f;
    }

    public void AdvanceDemonForTest(int ticks)
    {
        if (!_demonActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepDemonTick(target);
        }
    }
}
