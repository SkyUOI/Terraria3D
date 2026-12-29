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
    public const float HellbatHorizontalFastStep = 0.07f;
    public const float HellbatHorizontalCounterStep = 0.03f;
    public const float HellbatVerticalFastDamp = 0.03f;
    public const float HellbatVerticalCounterDamp = 0.02f;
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
    public const float Ai014FiringRangeWorld = 120f;
    public const int HarpyFirstAttackTick = 30;
    public const int HarpyAttackInterval = 30;
    public const int HarpyLastAttackTick = 90;
    public const int HarpyFeatherDamage = 15;
    public const float HarpyFeatherSpeedPxPerTick = 6f;
    public const float HarpyFeatherLifeTicks = 300f;
    public const float HarpyFeatherAimJitterPx = 100f;
    public const int RedDevilFirstAttackTick = 20;
    public const int RedDevilAttackInterval = 20;
    public const int RedDevilLastAttackTick = 100;
    public const int RedDevilTridentDamage = 80;
    public const float RedDevilTridentInitialSpeedPxPerTick = 0.2f;
    public const float RedDevilTridentSpeedGrowthPerTick = 1.125f;
    public const int RedDevilTridentGrowthTicks = 30;
    public const float RedDevilTridentAimJitterPx = 50f;
    public const float RedDevilTridentLifeTicks = 300f;
    public const float HarpyHoverHorizontalAccel = 0.12f;
    public const float HarpyHoverVerticalAccel = 0.07f;
    public const float HarpyHoverHorizontalMax = 3f;
    public const float HarpyHoverVerticalMax = 1.25f;
    public const float GeneralHoverHorizontalAccel = 0.2f;
    public const float GeneralHoverVerticalAccel = 0.1f;
    public const float GeneralHoverHorizontalMax = 4f;
    public const float GeneralHoverVerticalMax = 1.5f;

    public enum Ai014Volley
    {
        None,
        DemonSickle,
        HarpyFeather,
        RedDevilTrident,
    }

    public struct DemonState
    {
        public Vector3 VelocityPxPerTick; // Godot axes, vanilla pixels/tick
        public int AttackTimer;           // vanilla ai[0]
        public float HoverTimer;          // vanilla ai[1]
        public float ErraticTimer;        // vanilla ai[2]
    }

    private bool _demonActive;
    private bool _ai014Hellbat;
    private bool _ai014WaterBehavior = true;
    private bool _ai014HarpyOrDemonCoefficients;
    private Ai014Volley _ai014Volley;
    private DemonState _demonState;
    private float _demonTickAccumulator;

    public bool IsDemon => _demonActive;
    public bool Ai014UsesWater => _ai014WaterBehavior;
    public Ai014Volley DemonVolleyKind => _ai014Volley;
    public Vector3 DemonVelocityPxPerTick => _demonState.VelocityPxPerTick;
    public int DemonAttackTimer => _demonState.AttackTimer;
    public float DemonHoverTimer => _demonState.HoverTimer;
    public float DemonErraticTimer => _demonState.ErraticTimer;
    public int DemonSicklesSpawned { get; private set; }
    public int HarpyFeathersSpawned { get; private set; }
    public int RedDevilTridentsSpawned { get; private set; }

    private void ConfigureDemon()
    {
        _demonActive = true;
        _ai014Hellbat = TypeId == "Hellbat";
        _ai014WaterBehavior = TypeId is not ("Slimer" or "RedDevil");
        _ai014HarpyOrDemonCoefficients = TypeId is "Harpy" or "Demon" or "VoodooDemon";
        _ai014Volley = TypeId switch
        {
            "Demon" or "VoodooDemon" => Ai014Volley.DemonSickle,
            "Harpy" => Ai014Volley.HarpyFeather,
            "RedDevil" => Ai014Volley.RedDevilTrident,
            _ => Ai014Volley.None,
        };
        _demonState = default;
        _demonTickAccumulator = 0f;
        DemonSicklesSpawned = 0;
        HarpyFeathersSpawned = 0;
        RedDevilTridentsSpawned = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SteerDemonHorizontal(float value, float direction,
        float fastStep, float counterStep)
    {
        if (direction < 0f && value > -DemonHorizontalMaxSpeed)
        {
            value -= DemonHorizontalAccel;
            if (value > DemonHorizontalMaxSpeed)
                value -= fastStep;
            else if (value > 0f)
                value += counterStep;
            if (value < -DemonHorizontalMaxSpeed)
                value = -DemonHorizontalMaxSpeed;
        }
        else if (direction > 0f && value < DemonHorizontalMaxSpeed)
        {
            value += DemonHorizontalAccel;
            if (value < -DemonHorizontalMaxSpeed)
                value += fastStep;
            else if (value < 0f)
                value -= counterStep;
            if (value > DemonHorizontalMaxSpeed)
                value = DemonHorizontalMaxSpeed;
        }
        return value;
    }

    private static float SteerDemonVertical(float vy, float dirY, float fastDamp, float counterDamp)
    {
        if (dirY > 0f && vy < DemonVerticalMaxSpeed)
        {
            // Target above in Godot Y-up coordinates (vanilla directionY == -1).
            vy += DemonVerticalAccel;
            if (vy < -DemonVerticalMaxSpeed)
                vy += fastDamp;
            else if (vy < 0f)
                vy -= counterDamp;
            if (vy > DemonVerticalMaxSpeed)
                vy = DemonVerticalMaxSpeed;
        }
        else if (dirY < 0f && vy > -DemonVerticalMaxSpeed)
        {
            vy -= DemonVerticalAccel;
            if (vy > DemonVerticalMaxSpeed)
                vy -= fastDamp;
            else if (vy > 0f)
                vy += counterDamp;
            if (vy < -DemonVerticalMaxSpeed)
                vy = -DemonVerticalMaxSpeed;
        }
        return vy;
    }

    internal static DemonState StepDemonState(DemonState state, Vector3 toTargetPx, bool wet,
        bool hellbat = false, bool canHit = true, bool harpyOrDemonCoefficients = false)
    {
        state.VelocityPxPerTick.X = SteerDemonHorizontal(
            state.VelocityPxPerTick.X, Mathf.Sign(toTargetPx.X),
            DemonHorizontalAccel, DemonHorizontalCounterSteer);
        state.VelocityPxPerTick.Z = SteerDemonHorizontal(
            state.VelocityPxPerTick.Z, Mathf.Sign(toTargetPx.Z),
            DemonHorizontalAccel, DemonHorizontalCounterSteer);
        state.VelocityPxPerTick.Y = SteerDemonVertical(
            state.VelocityPxPerTick.Y, Mathf.Sign(toTargetPx.Y),
            DemonVerticalFastDamp, DemonVerticalCounterDamp);

        if (wet)
        {
            if (state.VelocityPxPerTick.Y < 0f)
                state.VelocityPxPerTick.Y *= 0.95f;
            state.VelocityPxPerTick.Y += DemonWaterLift;
            if (state.VelocityPxPerTick.Y > DemonWaterMaxUpSpeed)
                state.VelocityPxPerTick.Y = DemonWaterMaxUpSpeed;
        }

        // Vanilla AI_014 type 60 Hellbat runs an extra speed branch after wet handling.
        if (hellbat)
        {
            state.VelocityPxPerTick.X = SteerDemonHorizontal(
                state.VelocityPxPerTick.X, Mathf.Sign(toTargetPx.X),
                HellbatHorizontalFastStep, HellbatHorizontalCounterStep);
            state.VelocityPxPerTick.Z = SteerDemonHorizontal(
                state.VelocityPxPerTick.Z, Mathf.Sign(toTargetPx.Z),
                HellbatHorizontalFastStep, HellbatHorizontalCounterStep);
            state.VelocityPxPerTick.Y = SteerDemonVertical(
                state.VelocityPxPerTick.Y, Mathf.Sign(toTargetPx.Y),
                HellbatVerticalFastDamp, HellbatVerticalCounterDamp);
        }

        // Vanilla AI_014 ai[1]/ai[2] erratic drift while the player is wet or line of sight
        // is blocked (approximated with the effective wet flag and canHit).
        state.HoverTimer += 1f;
        if (state.HoverTimer > 200f)
        {
            if (!wet && canHit)
                state.HoverTimer = 0f;
            float hAccel = harpyOrDemonCoefficients ? HarpyHoverHorizontalAccel : GeneralHoverHorizontalAccel;
            float vAccel = harpyOrDemonCoefficients ? HarpyHoverVerticalAccel : GeneralHoverVerticalAccel;
            float hMax = harpyOrDemonCoefficients ? HarpyHoverHorizontalMax : GeneralHoverHorizontalMax;
            float vMax = harpyOrDemonCoefficients ? HarpyHoverVerticalMax : GeneralHoverVerticalMax;
            if (state.HoverTimer > 1000f)
                state.HoverTimer = 0f;
            state.ErraticTimer += 1f;
            if (state.ErraticTimer > 0f)
            {
                // Terraria velocity.Y += vAccel is downward in Godot Y-up.
                if (state.VelocityPxPerTick.Y > -vMax)
                    state.VelocityPxPerTick.Y -= vAccel;
            }
            else if (state.VelocityPxPerTick.Y < vMax)
            {
                state.VelocityPxPerTick.Y += vAccel;
            }
            if (state.ErraticTimer < -150f || state.ErraticTimer > 150f)
            {
                if (state.VelocityPxPerTick.X < hMax)
                    state.VelocityPxPerTick.X += hAccel;
            }
            else if (state.VelocityPxPerTick.X > -hMax)
            {
                state.VelocityPxPerTick.X -= hAccel;
            }
            if (state.ErraticTimer > 300f)
                state.ErraticTimer = -300f;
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

    private bool Ai014CanHit(Player target, Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        // Same shortened voxel ray used by SmartInteractSystem.IsBlockedByTerrain.
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void StepDemonTick(Player target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - selfCenter) / DemonPixel;
        bool wet = DemonInWater();
        bool canHit = Ai014CanHit(target, selfCenter, targetCenter);
        _demonState = StepDemonState(_demonState, toTargetPx,
            _ai014WaterBehavior && wet, _ai014Hellbat, canHit, _ai014HarpyOrDemonCoefficients);

        Vector3 motion = _demonState.VelocityPxPerTick * DemonPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
            _demonState = BounceDemonState(_demonState, collision.GetNormal());

        float distanceToTarget = GlobalPosition.DistanceTo(target.GlobalPosition);
        _demonState.AttackTimer++;
        int timer = _demonState.AttackTimer;
        if (_ai014Volley == Ai014Volley.DemonSickle)
        {
            if (timer is DemonFirstAttackTick or (DemonFirstAttackTick + DemonAttackInterval)
                    or (DemonFirstAttackTick + 2 * DemonAttackInterval) or DemonLastAttackTick)
            {
                if (canHit)
                    SpawnDemonSickle(target, selfCenter);
            }
            else if (distanceToTarget <= Ai014FiringRangeWorld && timer >= 300 &&
                timer >= 300 + GD.RandRange(0, 299))
            {
                // Vanilla AI_GlobalFiringDistanceCheck + ai[0] >= 300 + rand(300) reset.
                _demonState.AttackTimer = 0;
            }
        }
        else if (_ai014Volley == Ai014Volley.HarpyFeather)
        {
            if (timer is HarpyFirstAttackTick or (HarpyFirstAttackTick + HarpyAttackInterval)
                    or (HarpyFirstAttackTick + 2 * HarpyAttackInterval) or HarpyLastAttackTick)
            {
                if (canHit)
                    SpawnHarpyFeather(target, selfCenter);
            }
            else if (distanceToTarget <= Ai014FiringRangeWorld && timer >= 400 &&
                timer >= 400 + GD.RandRange(0, 399))
            {
                _demonState.AttackTimer = 0;
            }
        }
        else if (_ai014Volley == Ai014Volley.RedDevilTrident)
        {
            if (timer is RedDevilFirstAttackTick or (RedDevilFirstAttackTick + RedDevilAttackInterval)
                    or (RedDevilFirstAttackTick + 2 * RedDevilAttackInterval)
                    or (RedDevilFirstAttackTick + 3 * RedDevilAttackInterval) or RedDevilLastAttackTick)
            {
                if (canHit)
                    SpawnRedDevilTrident(target, selfCenter);
            }
            else if (distanceToTarget <= Ai014FiringRangeWorld && timer >= 250 &&
                timer >= 250 + GD.RandRange(0, 249))
            {
                _demonState.AttackTimer = 0;
            }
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

    private void SpawnHarpyFeather(Player target, Vector3 origin)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = target.GlobalPosition + Vector3.Up * 0.8f;
        targetPoint.X += GD.RandRange(-100, 100) * DemonPixel;
        targetPoint.Y += GD.RandRange(-100, 100) * DemonPixel;
        Vector3 delta = targetPoint - origin;
        Vector3 direction = delta.LengthSquared() > 0.000001f ? delta.Normalized() : Vector3.Forward;
        spawner.SpawnHostileProjectile(
            origin,
            direction * (HarpyFeatherSpeedPxPerTick * DemonPixel * 60f),
            new Color(0.94f, 0.86f, 0.62f),
            HarpyFeatherDamage,
            0.30f,
            HarpyFeatherLifeTicks / 60f,
            target,
            "Projectile_38",
            1,
            0.035f,
            8f,
            false,
            TypeId,
            this);
        HarpyFeathersSpawned++;
    }

    private void SpawnRedDevilTrident(Player target, Vector3 origin)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = target.GlobalPosition + Vector3.Up * 0.8f;
        targetPoint.X += GD.RandRange(-50, 50) * DemonPixel;
        targetPoint.Y += GD.RandRange(-50, 50) * DemonPixel;
        Vector3 delta = targetPoint - origin;
        Vector3 direction = delta.LengthSquared() > 0.000001f ? delta.Normalized() : Vector3.Forward;
        // Vanilla Red Devil spawn: center + velocity*5 px + direction*0.2*100 px.
        Vector3 spawnOrigin = origin + (_demonState.VelocityPxPerTick * 5f +
            direction * (RedDevilTridentInitialSpeedPxPerTick * 100f)) * DemonPixel;
        var projectile = spawner.SpawnHostileProjectile(
            spawnOrigin,
            direction * (RedDevilTridentInitialSpeedPxPerTick * DemonPixel * 60f),
            new Color(0.82f, 0.22f, 0.46f),
            RedDevilTridentDamage,
            0.55f,
            RedDevilTridentLifeTicks / 60f,
            target,
            "Projectile_115",
            1,
            0.03f,
            10f,
            false,
            TypeId,
            this);
        projectile.SpeedGrowthFactorPerTick = RedDevilTridentSpeedGrowthPerTick;
        projectile.SpeedGrowthStartSeconds = 0f;
        projectile.SpeedGrowthEndSeconds = RedDevilTridentGrowthTicks / 60f;
        RedDevilTridentsSpawned++;
    }

    public void ResetDemonStateForTest()
    {
        _demonState = default;
        _demonTickAccumulator = 0f;
    }

    public void SetDemonStateForTest(int attackTimer, Vector3 velocityPxPerTick) =>
        SetDemonStateForTest(attackTimer, velocityPxPerTick, 0f, 0f);

    public void SetDemonStateForTest(int attackTimer, Vector3 velocityPxPerTick,
        float hoverTimer, float erraticTimer)
    {
        _demonState = new DemonState
        {
            AttackTimer = attackTimer,
            VelocityPxPerTick = velocityPxPerTick,
            HoverTimer = hoverTimer,
            ErraticTimer = erraticTimer,
        };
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
