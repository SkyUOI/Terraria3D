using Godot;
using Terraria3D.entities.components;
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
/// Also covers the AI_014 family variants: Flying Snake NPC 226 (line-of-sight
/// locked velocity-sign steering with 0.2/0.1 acceleration and 4/2.5 caps) and
/// Queen Slime Purple minion NPC 660 (fast 0.35/0.3 acceleration, 6/5 caps,
/// no water lift, no ranged volley).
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
    // VampireBat 158 (NPC.cs 19497-19544): AI_014 faster bat branch.
    public const float VampireBatMaxSpeedPx = 7f;
    public const float VampireBatAccelPx = 0.2f;
    public const float VampireBatFastAccelPx = 0.1f;
    public const float VampireBatFastThresholdPx = 4f;
    public const float VampireBatCounterSteerPx = 0.05f;
    public const float VampireBatHoverIncrement = 2f;
    public const float VampireBatTransformDistancePx = 200f;
    // NPC 226 Flying Snake (NPC.cs 19545-19587).
    public const float FlyingSnakeMaxHorizontalPx = 4f;
    public const float FlyingSnakeHorizontalAccel = 0.2f;
    public const float FlyingSnakeHorizontalCounter = 0.05f;
    public const float FlyingSnakeHorizontalFast = 0.1f;
    public const float FlyingSnakeMaxVerticalPx = 2.5f;
    public const float FlyingSnakeVerticalAccel = 0.1f;
    public const float FlyingSnakeVerticalCounter = 0.03f;
    public const float FlyingSnakeVerticalFast = 0.05f;
    // NPC 660 QueenSlimeMinionPurple (NPC.cs 19588-19640).
    public const float QueenSlimeMinionMaxHorizontalPx = 6f;
    public const float QueenSlimeMinionHorizontalAccel = 0.35f;
    public const float QueenSlimeMinionHorizontalCounter = 0.175f;
    public const float QueenSlimeMinionMaxVerticalPx = 5f;
    public const float QueenSlimeMinionVerticalAccel = 0.3f;
    public const float QueenSlimeMinionVerticalCounter = 0.225f;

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
    private bool _ai014VampireBat;
    private bool _ai014FlyingSnake;
    private bool _ai014QueenSlimeMinion;
    private bool _ai014WaterBehavior = true;
    private bool _ai014HarpyOrDemonCoefficients;
    private Ai014Volley _ai014Volley;
    private DemonState _demonState;
    private float _demonTickAccumulator;
    private int _demonVampireTransforms;

    public bool IsDemon => _demonActive;
    public bool Ai014IsVampireBat => _ai014VampireBat;
    public bool Ai014IsFlyingSnake => _ai014FlyingSnake;
    public bool Ai014IsQueenSlimeMinion => _ai014QueenSlimeMinion;
    public int DemonVampireTransforms => _demonVampireTransforms;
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
        _ai014VampireBat = TypeId == "VampireBat";
        _ai014FlyingSnake = TypeId == "FlyingSnake";
        _ai014QueenSlimeMinion = TypeId == "QueenSlimeMinionPurple";
        _ai014WaterBehavior = TypeId is not ("Slimer" or "RedDevil" or
            "VampireBat" or "FlyingSnake" or "QueenSlimeMinionPurple");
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
        _demonVampireTransforms = 0;
        DemonSicklesSpawned = 0;
        HarpyFeathersSpawned = 0;
        RedDevilTridentsSpawned = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SteerDemonAxis(float value, float direction,
        float maxSpeed, float accel, float counterStep, float fastStep)
    {
        if (direction > 0f && value < maxSpeed)
        {
            value += accel;
            if (value < -maxSpeed)
                value += fastStep;
            else if (value < 0f)
                value -= counterStep;
            if (value > maxSpeed)
                value = maxSpeed;
        }
        else if (direction < 0f && value > -maxSpeed)
        {
            value -= accel;
            if (value > maxSpeed)
                value -= fastStep;
            else if (value > 0f)
                value += counterStep;
            if (value < -maxSpeed)
                value = -maxSpeed;
        }
        return value;
    }

    private static float SteerDemonHorizontal(float value, float direction,
        float fastStep, float counterStep) =>
        SteerDemonAxis(value, direction, DemonHorizontalMaxSpeed,
            DemonHorizontalAccel, counterStep, fastStep);

    private static float SteerDemonVertical(float vy, float dirY, float fastDamp, float counterDamp) =>
        SteerDemonAxis(vy, dirY, DemonVerticalMaxSpeed,
            DemonVerticalAccel, counterDamp, fastDamp);

    internal static DemonState StepDemonState(DemonState state, Vector3 toTargetPx, bool wet,
        bool hellbat = false, bool canHit = true, bool harpyOrDemonCoefficients = false,
        bool flyingSnake = false, bool queenSlimeMinion = false, bool? playerWet = null)
    {
        float dirX = Mathf.Sign(toTargetPx.X);
        float dirZ = Mathf.Sign(toTargetPx.Z);
        float dirY = Mathf.Sign(toTargetPx.Y);
        if (flyingSnake && !canHit)
        {
            // NPC.cs 19478-19489: without line of sight keep moving along the
            // velocity signs captured before TargetClosest (num230/num231).
            dirX = state.VelocityPxPerTick.X < 0f ? -1f : 1f;
            dirZ = state.VelocityPxPerTick.Z < 0f ? -1f :
                (state.VelocityPxPerTick.Z > 0f ? 1f : 0f);
            // Vanilla num231 = velocity.Y < 0 ? -1 : 1 (screen Y down), which
            // in Godot Y-up keeps the current vertical direction.
            dirY = state.VelocityPxPerTick.Y > 0f ? 1f : -1f;
        }
        if (queenSlimeMinion)
        {
            state.VelocityPxPerTick.X = SteerDemonAxis(
                state.VelocityPxPerTick.X, dirX,
                QueenSlimeMinionMaxHorizontalPx, QueenSlimeMinionHorizontalAccel,
                QueenSlimeMinionHorizontalCounter, QueenSlimeMinionHorizontalAccel);
            state.VelocityPxPerTick.Z = SteerDemonAxis(
                state.VelocityPxPerTick.Z, dirZ,
                QueenSlimeMinionMaxHorizontalPx, QueenSlimeMinionHorizontalAccel,
                QueenSlimeMinionHorizontalCounter, QueenSlimeMinionHorizontalAccel);
            state.VelocityPxPerTick.Y = SteerDemonAxis(
                state.VelocityPxPerTick.Y, dirY,
                QueenSlimeMinionMaxVerticalPx, QueenSlimeMinionVerticalAccel,
                QueenSlimeMinionVerticalCounter, QueenSlimeMinionVerticalAccel);
        }
        else if (flyingSnake)
        {
            state.VelocityPxPerTick.X = SteerDemonAxis(
                state.VelocityPxPerTick.X, dirX,
                FlyingSnakeMaxHorizontalPx, FlyingSnakeHorizontalAccel,
                FlyingSnakeHorizontalCounter, FlyingSnakeHorizontalFast);
            state.VelocityPxPerTick.Z = SteerDemonAxis(
                state.VelocityPxPerTick.Z, dirZ,
                FlyingSnakeMaxHorizontalPx, FlyingSnakeHorizontalAccel,
                FlyingSnakeHorizontalCounter, FlyingSnakeHorizontalFast);
            state.VelocityPxPerTick.Y = SteerDemonAxis(
                state.VelocityPxPerTick.Y, dirY,
                FlyingSnakeMaxVerticalPx, FlyingSnakeVerticalAccel,
                FlyingSnakeVerticalCounter, FlyingSnakeVerticalFast);
        }
        else
        {
            state.VelocityPxPerTick.X = SteerDemonHorizontal(
                state.VelocityPxPerTick.X, dirX,
                DemonHorizontalAccel, DemonHorizontalCounterSteer);
            state.VelocityPxPerTick.Z = SteerDemonHorizontal(
                state.VelocityPxPerTick.Z, dirZ,
                DemonHorizontalAccel, DemonHorizontalCounterSteer);
            state.VelocityPxPerTick.Y = SteerDemonVertical(
                state.VelocityPxPerTick.Y, dirY,
                DemonVerticalFastDamp, DemonVerticalCounterDamp);
        }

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

        // Vanilla AI_014 ai[1]/ai[2] erratic drift while the player is wet or line of
        // sight is blocked: line 19812 checks Main.player[target].wet, independent of
        // the NPC self wet block. playerWet defaults to wet for older callers/tests.
        bool playerWetNow = playerWet ?? wet;
        state.HoverTimer += 1f;
        if (state.HoverTimer > 200f)
        {
            if (!playerWetNow && canHit)
                state.HoverTimer = 0f;
            ApplyDemonDriftBody(ref state, harpyOrDemonCoefficients);
        }
        return state;
    }

    private static void ApplyDemonDriftBody(ref DemonState state,
        bool harpyOrDemonCoefficients)
    {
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

    private static float SteerVampireBatAxis(float value, float direction)
    {
        // NPC.cs 19503-19543: max 7, accel 0.2, extra 0.1 while over 4 in the
        // direction of travel, 0.05 counter-steer while still drifting the
        // opposite way, clamped to +/-7. Godot Y-up mirrors vanilla Y.
        if (direction > 0f && value < VampireBatMaxSpeedPx)
        {
            value += VampireBatAccelPx;
            if (value < -VampireBatFastThresholdPx)
                value += VampireBatFastAccelPx;
            else if (value < 0f)
                value -= VampireBatCounterSteerPx;
            if (value > VampireBatMaxSpeedPx)
                value = VampireBatMaxSpeedPx;
        }
        else if (direction < 0f && value > -VampireBatMaxSpeedPx)
        {
            value -= VampireBatAccelPx;
            if (value > VampireBatFastThresholdPx)
                value -= VampireBatFastAccelPx;
            else if (value > 0f)
                value += VampireBatCounterSteerPx;
            if (value < -VampireBatMaxSpeedPx)
                value = -VampireBatMaxSpeedPx;
        }
        return value;
    }

    /// <summary>
    /// VampireBat 158 AI_014 steering (NPC.cs 19497-19543). On the surface in
    /// daytime outside a solar eclipse, directionY is forced to -1 (up) and
    /// direction flips horizontally, making the bat flee away from the player.
    /// </summary>
    public static DemonState StepVampireBatMovement(DemonState state,
        Vector3 toTargetPx, bool daySurface, bool eclipse)
    {
        float dirX = Mathf.Sign(toTargetPx.X);
        float dirZ = Mathf.Sign(toTargetPx.Z);
        float dirY = Mathf.Sign(toTargetPx.Y);
        if (daySurface && !eclipse)
        {
            dirX = -dirX;
            dirZ = -dirZ;
            // Vanilla directionY = -1 is upward in screen coordinates.
            dirY = 1f;
        }
        state.VelocityPxPerTick.X = SteerVampireBatAxis(
            state.VelocityPxPerTick.X, dirX);
        state.VelocityPxPerTick.Z = SteerVampireBatAxis(
            state.VelocityPxPerTick.Z, dirZ);
        state.VelocityPxPerTick.Y = SteerVampireBatAxis(
            state.VelocityPxPerTick.Y, dirY);
        return state;
    }

    /// <summary>
    /// VampireBat 158 AI_014 post-movement timers (NPC.cs 19807-19848):
    /// ai[1] increments twice per tick; after &gt;200 with dry/clear line of
    /// sight it resets and runs the general AI_014 drift body (0.2/0.1, max
    /// 4/1.5).
    /// </summary>
    public static DemonState StepVampireBatDrift(DemonState state,
        bool wet, bool canHit)
    {
        state.HoverTimer += VampireBatHoverIncrement;
        if (state.HoverTimer > 200f)
        {
            if (!wet && canHit)
                state.HoverTimer = 0f;
            ApplyDemonDriftBody(ref state, harpyOrDemonCoefficients: false);
        }
        return state;
    }

    public static bool ShouldVampireBatTransform(float centerDistPx,
        float batBottom, float playerBottom, bool canHit) =>
        centerDistPx < VampireBatTransformDistancePx &&
        batBottom > playerBottom && canHit;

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

    private Vector2 DemonBodyHalfExtentsWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (HitCollider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(0.45f, 0.6f);
    }

    private bool DemonInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla Collision.WetCollision: any liquid across the NPC body.
        Vector2 half = DemonBodyHalfExtentsWorld();
        float hx = Mathf.Max(0.05f, half.X * 0.9f);
        float hy = Mathf.Max(0.05f, half.Y * 0.9f);
        Vector3 center = GlobalPosition;
        if (fluids.GetFluidAt(center) != FluidType.None) return true;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 probe = center + new Vector3(sx * hx, sy * hy, sz * hx);
                    if (fluids.GetFluidAt(probe) != FluidType.None) return true;
                }
            }
        }
        return false;
    }

    private bool DemonTargetInWater(Player target)
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla player.wet covers the full player hitbox in any liquid.
        Vector3 feet = target.GlobalPosition;
        return fluids.GetFluidAt(feet + Vector3.Up * 0.1f) != FluidType.None ||
            fluids.GetFluidAt(feet + Vector3.Up * 0.5f) != FluidType.None ||
            fluids.GetFluidAt(feet + Vector3.Up * 0.8f) != FluidType.None;
    }

    private void TickDemon(float dt)
    {
        if (!_demonActive || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found) return;
        _demonTickAccumulator += dt * 60f;
        int steps = (int)_demonTickAccumulator;
        if (steps <= 0) return;
        _demonTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !_demonActive) return;
            StepDemonTick(aggroTarget.Position, aggroTarget.LocalPlayer);
        }
    }

    private bool Ai014CanHit(Player? target, Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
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

    private void StepDemonTick(Player target) =>
        StepDemonTick(target.GlobalPosition, target);

    private void StepDemonTick(Vector3 targetPos, Player? target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = targetPos + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - selfCenter) / DemonPixel;
        bool wet = DemonInWater();
        bool canHit = Ai014CanHit(target, selfCenter, targetCenter);
        bool targetInWater = target != null && DemonTargetInWater(target);
        if (_ai014VampireBat)
        {
            var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
            bool night = main?.DayCycleNode?.IsNight == true;
            bool daySurface = !night && Ai003TopAboveWorldSurface();
            bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
            _demonState = StepVampireBatMovement(
                _demonState, toTargetPx, daySurface, eclipse);

            // NPC.cs 19798-19805: within 200 px, strictly above the player's
            // feet, and with clear line of sight, Transform(159) happens
            // before movement integration and before ai[1] increments.
            float centerDistPx =
                GlobalPosition.DistanceTo(targetPos) / DemonPixel;
            float batBottom = GlobalPosition.Y - Ai003ColliderHalfHeight();
            float playerBottom = targetPos.Y - (target != null ? target.FeetOffsetY : 0.8f);
            if (ShouldVampireBatTransform(
                    centerDistPx, batBottom, playerBottom, canHit))
            {
                ApplyDemonVampireTransform();
                return;
            }

            Vector3 batMotion = _demonState.VelocityPxPerTick * DemonPixel;
            var batCollision = MoveAndCollide(batMotion);
            if (batCollision != null)
                _demonState = BounceDemonState(_demonState, batCollision.GetNormal());
            _demonState = StepVampireBatDrift(
                _demonState, targetInWater, canHit);
            return;
        }
        _demonState = StepDemonState(_demonState, toTargetPx,
            _ai014WaterBehavior && wet, _ai014Hellbat, canHit,
            _ai014HarpyOrDemonCoefficients, _ai014FlyingSnake,
            _ai014QueenSlimeMinion, targetInWater);

        Vector3 motion = _demonState.VelocityPxPerTick * DemonPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
            _demonState = BounceDemonState(_demonState, collision.GetNormal());

        float distanceToTarget = GlobalPosition.DistanceTo(targetPos);
        _demonState.AttackTimer++;
        int timer = _demonState.AttackTimer;
        if (_ai014Volley == Ai014Volley.DemonSickle)
        {
            if (timer is DemonFirstAttackTick or (DemonFirstAttackTick + DemonAttackInterval)
                    or (DemonFirstAttackTick + 2 * DemonAttackInterval) or DemonLastAttackTick)
            {
                if (canHit)
                    SpawnDemonSickle(targetPos, target, selfCenter);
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
                    SpawnHarpyFeather(targetPos, target, selfCenter);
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
                    SpawnRedDevilTrident(targetPos, target, selfCenter);
            }
            else if (distanceToTarget <= Ai014FiringRangeWorld && timer >= 250 &&
                timer >= 250 + GD.RandRange(0, 249))
            {
                _demonState.AttackTimer = 0;
            }
        }
    }

    private void SpawnDemonSickle(Vector3 targetPos, Player? target, Vector3 origin)
    {
        var spawner = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = targetPos + Vector3.Up * 0.8f;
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

    private void SpawnHarpyFeather(Vector3 targetPos, Player? target, Vector3 origin)
    {
        var spawner = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = targetPos + Vector3.Up * 0.8f;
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

    private void SpawnRedDevilTrident(Vector3 targetPos, Player? target, Vector3 origin)
    {
        var spawner = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.SpawnManager;
        if (spawner == null) return;
        Vector3 targetPoint = targetPos + Vector3.Up * 0.8f;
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

    private void ApplyDemonVampireTransform()
    {
        if (TypeId != "VampireBat" || !_ai014VampireBat)
            return;
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get("Vampire");
        var newStats = NpcDifficultyScaling.ApplyForEntity(this, "Vampire", newData);
        Vector3 preservedVelocity = _demonState.VelocityPxPerTick;
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : NpcDifficultyScaling.ApplyForEntity(this, TypeId, oldData).LifeMax;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(
            oldLife, oldMax, newStats.LifeMax);
        TypeId = "Vampire";
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newStats.Damage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newStats.LifeMax;
            Health.CurrentHealth = newLife;
            Health.Defense = newStats.Defense;
            Health.KnockbackResistance = newStats.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable("Vampire");

        _demonActive = false;
        _ai014VampireBat = false;
        _demonState = default;
        _demonTickAccumulator = 0f;
        _demonVampireTransforms++;

        // Transform(159) swaps sprite/model defaults while keeping the same
        // NPC entity, preserved velocity and preserved health ratio.
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;

        ConfigureAi003Fighter();
        _ai003FighterState.VelocityPx = preservedVelocity;
        // AI_014 continues into its shared ai[1]++ after Transform(159).
        _ai003FighterState.Ai1 = 1f;
        Vector3 horizontal = Horizontal3(preservedVelocity);
        if (horizontal.LengthSquared() > 0.000001f)
            SetAi003Heading(ref _ai003FighterState, horizontal);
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
            if (IsDead || !_demonActive) return;
            StepDemonTick(target);
        }
    }
}
