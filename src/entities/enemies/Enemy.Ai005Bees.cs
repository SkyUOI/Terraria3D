using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_005_EaterOfSouls (NPC.cs 42551-43090) specialized flight/attack
/// branches for NPC 42 Hornet, 231 HornetFatty, 232-235 Hornet variants,
/// 176 MossHornet, 210 Bee and 211 BeeSmall.
/// noGravity tile-colliding flyers with centers snapped to an 8 px grid:
/// - Hornet / 232-235: speed 3.5, accel 0.021; HornetFatty 231: 3.0 / 0.017;
///   MossHornet 176: 4.0 / 0.017; intermediate Hornet variants have flag5
///   extra acceleration while crossing zero.
/// - Bees: ai[1] increments; ramp = (ai[1]-60)/60 capped at 1; while ramp &lt;= 1
///   clamp velocity to +-6; speed 5, accel 0.1*ramp (negative during first 60
///   ticks, matching vanilla); flag5 extra acceleration.
/// - All types use ai[0] wobble (+-0.023 vertical/horizontal, wrap &gt;200 to
///   -200), and -0.7 collision bounce with 2/1.5 px/tick minimum bounce speed.
/// - Hornets / MossHornet: wet lift +0.5 capped +4 up, high-altitude surface
///   damping *0.97, attack timer ai[1] += 0.5..1.9 (MossHornet twice), reset
///   when target is fully stealthed and not using an item, reset on firing;
///   at ai[1] &gt;= 130 with line of sight and moving toward the target fires
///   Projectile 55 (8 px/tick, 300 ticks, 10 damage; 30 on MossHornet), then
///   sets ai[1] = 101 (next tick resets to 0 and plays the refire sound).
/// 2D X maps to 3D X/Z horizontal plane and Y to Godot Y-up; the horizontal
/// wobble basis is perpendicular to the horizontal target direction.
/// </summary>
public partial class Enemy
{
    public enum Ai005BeeKind
    {
        None,
        Hornet,
        HornetFatty,
        MossHornet,
        Bee,
        Corruptor,
    }

    public readonly record struct Ai005BeeSpec(
        float MaxSpeedPx,
        float AccelPx,
        bool Flag5ExtraAccel,
        bool WetLift,
        float WetLiftPx,
        float WetMaxRisePx,
        bool CloseBoost,
        bool AboveSurfaceDamp,
        bool BeeRamp,
        bool DoubleTimerRoll,
        int StingerDamage,
        bool SpawnsVileSpit);

    public struct Ai005BeeState
    {
        public float Phase;        // vanilla ai[0] wobble oscillator (-200..200)
        public float Timer;        // vanilla ai[1]: attack timer or bee ramp
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public int FacingSign;     // vanilla direction (+1 right / -1 left)
        public int SpriteDirection;
        public float Rotation;
        public bool SpawnProjectile;
        public bool SpawnVileSpit;
        public bool RefireSound;
        public bool AttackTimerReset;
    }

    public struct Ai005BeeStepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 TargetCenterPx;
        public bool TargetAvailable;
        public bool TargetDead;
        public bool Wet;
        public bool AboveSurface;
        public bool CanHitForShot;
        public bool ResetHornetTimer;
        public bool JustHit;
        public int TimerRoll1;
        public int TimerRoll2;
    }

    public const float Ai005BeePixel = 0.03125f;
    public const float Ai005BeeWobbleAccelPx = 0.023f;
    public const float Ai005BeeWobblePhaseLimit = 200f;
    public const float Ai005BeeWaterDamp = 0.95f;
    public const float Ai005BeeWaterLiftPx = 0.5f;
    public const float Ai005BeeWaterMaxRisePx = 4f;
    public const float Ai005BeeBounceFactor = -0.7f;
    public const float Ai005BeeBounceMinXyPx = 2f;
    public const float Ai005BeeBounceMinYPx = 2f;
    public const float Ai005BeeBounceYThresholdPx = 1.5f;
    public const float Ai005HornetAltitudeFarBelowPx = 300f;
    public const float Ai005HornetAltitudeNearPx = 80f;
    public const float Ai005HornetAltitudeDamp = 0.97f;
    public const float Ai005BeeMaxRampVelocityPx = 6f;
    public const float Ai005BeeRampTicks = 60f;
    public const float Ai005BeeAccelPx = 0.1f;
    public const float Ai005BeeMaxSpeedPx = 5f;
    public const float Ai005HornetStingerSpeedPx = 8f;
    public const float Ai005HornetStingerLifeTicks = 300f;
    public const float Ai005HornetStingerPixelSize = 0.03125f;
    public const int Ai005HornetStingerJitterPx = 20;
    public const float Ai005HornetTimerFireThreshold = 130f;
    public const float Ai005HornetTimerRefireValue = 101f;
    public const float Ai005FiringHalfWidthPx = 910f;  // 1920/2 - 50
    public const float Ai005FiringHalfHeightPx = 550f; // 1200/2 - 50
    public const float Ai005CorruptorCloseBoostFactor = 0.007f;
    public const float Ai005CorruptorCloseRangePx = 150f;
    public const float Ai005CorruptorSpitPeriodTicks = 180f;
    public const float Ai005CorruptorWaterLiftPx = 0.3f;
    public const float Ai005CorruptorWaterMaxRisePx = 2f;

    private bool _ai005BeesActive;
    private Ai005BeeKind _ai005BeeKind;
    private Ai005BeeSpec _ai005BeeSpec;
    private Ai005BeeState _ai005BeeState;
    private float _ai005BeeTickAccumulator;
    private bool _ai005BeeCapturedInitialVelocity;
    private bool _ai005BeeJustHit;

    public bool IsAi005BeesActive => _ai005BeesActive;
    public bool IsAi005Hornet => _ai005BeeKind is Ai005BeeKind.Hornet or
        Ai005BeeKind.HornetFatty or Ai005BeeKind.MossHornet;
    public bool IsAi005MossHornet => _ai005BeeKind == Ai005BeeKind.MossHornet;
    public bool IsAi005Bee => _ai005BeeKind == Ai005BeeKind.Bee;
    public bool IsAi005Corruptor => _ai005BeeKind == Ai005BeeKind.Corruptor;
    public Ai005BeeKind Ai005BeeKindValue => _ai005BeeKind;
    public float Ai005BeePhase => _ai005BeeState.Phase;
    public float Ai005BeeTimer => _ai005BeeState.Timer;
    public Vector3 Ai005BeeVelocityPx => _ai005BeeState.VelocityPx;
    public int Ai005BeeFacingSign => _ai005BeeState.FacingSign;
    public float Ai005BeeRotationRadians => _ai005BeeState.Rotation;
    public int Ai005HornetStingersFired { get; private set; }
    public int Ai005HornetRefireSounds { get; private set; }
    public int Ai005VileSpitsSpawned { get; private set; }

    public static Ai005BeeSpec GetAi005BeeSpec(Ai005BeeKind kind) => kind switch
    {
        Ai005BeeKind.Hornet => new(3.5f, 0.021f, false, true, 0.5f, 4f, false, true,
            false, false, 10, false),
        Ai005BeeKind.HornetFatty => new(3f, 0.017f, false, true, 0.5f, 4f, false, true,
            false, false, 10, false),
        Ai005BeeKind.MossHornet => new(4f, 0.017f, true, true, 0.5f, 4f, false, false,
            false, true, 30, false),
        Ai005BeeKind.Bee => new(Ai005BeeMaxSpeedPx, Ai005BeeAccelPx, true, false, 0f, 0f,
            false, false, true, false, 0, false),
        Ai005BeeKind.Corruptor => new(4.2f, 0.022f, false, true,
            Ai005CorruptorWaterLiftPx, Ai005CorruptorWaterMaxRisePx, true, false,
            false, false, 0, true),
        _ => default,
    };

    private void ConfigureAi005Bees()
    {
        _ai005BeeKind = TypeId switch
        {
            "Hornet" or "HornetHoney" or "HornetLeafy" or "HornetSpikey" or "HornetStingy"
                => Ai005BeeKind.Hornet,
            "HornetFatty" => Ai005BeeKind.HornetFatty,
            "MossHornet" => Ai005BeeKind.MossHornet,
            "Bee" or "BeeSmall" => Ai005BeeKind.Bee,
            "Corruptor" => Ai005BeeKind.Corruptor,
            _ => Ai005BeeKind.None,
        };
        _ai005BeesActive = _ai005BeeKind != Ai005BeeKind.None;
        if (!_ai005BeesActive) return;
        _ai005BeeSpec = GetAi005BeeSpec(_ai005BeeKind);
        _ai005BeeState = new Ai005BeeState { FacingSign = 1, SpriteDirection = 1 };
        _ai005BeeTickAccumulator = 0f;
        _ai005BeeCapturedInitialVelocity = false;
        _ai005BeeJustHit = false;
        Ai005HornetStingersFired = 0;
        Ai005HornetRefireSounds = 0;
        Ai005VileSpitsSpawned = 0;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float Ai005Round8(float px) => (int)(px / 8f) * 8f;

    private static Vector3 Ai005Round8(Vector3 px) => new(
        Ai005Round8(px.X),
        Ai005Round8(px.Y),
        Ai005Round8(px.Z));

    private static float Ai005SteerComponent(float current, float desired, float accel,
        bool flag5ExtraAccel)
    {
        if (current < desired)
        {
            current += accel;
            if (flag5ExtraAccel && current < 0f && desired > 0f)
                current += accel;
        }
        else if (current > desired)
        {
            current -= accel;
            if (flag5ExtraAccel && current > 0f && desired < 0f)
                current -= accel;
        }
        return current;
    }

    /// <summary>One fixed 60 Hz AI_005 tick for Hornets, MossHornet, Bee and BeeSmall.</summary>
    public static Ai005BeeState StepAi005BeeState(Ai005BeeState state, Ai005BeeKind kind,
        Ai005BeeStepContext ctx)
    {
        state.SpawnProjectile = false;
        state.SpawnVileSpit = false;
        state.RefireSound = false;
        state.AttackTimerReset = false;
        if (kind == Ai005BeeKind.None) return state;
        if (state.FacingSign == 0) state.FacingSign = 1;
        if (state.SpriteDirection == 0) state.SpriteDirection = state.FacingSign;
        if (ctx.TargetAvailable && !ctx.TargetDead)
            state.FacingSign = ctx.TargetCenterPx.X < ctx.SelfCenterPx.X ? -1 : 1;

        Ai005BeeSpec spec = GetAi005BeeSpec(kind);
        float maxSpeed = spec.MaxSpeedPx;
        float accel = spec.AccelPx;

        if (spec.BeeRamp)
        {
            state.Timer += 1f;
            float ramp = (state.Timer - Ai005BeeRampTicks) / Ai005BeeRampTicks;
            if (ramp > 1f)
            {
                ramp = 1f;
            }
            else
            {
                state.VelocityPx.X = Mathf.Clamp(state.VelocityPx.X,
                    -Ai005BeeMaxRampVelocityPx, Ai005BeeMaxRampVelocityPx);
                state.VelocityPx.Y = Mathf.Clamp(state.VelocityPx.Y,
                    -Ai005BeeMaxRampVelocityPx, Ai005BeeMaxRampVelocityPx);
                state.VelocityPx.Z = Mathf.Clamp(state.VelocityPx.Z,
                    -Ai005BeeMaxRampVelocityPx, Ai005BeeMaxRampVelocityPx);
            }
            accel = Ai005BeeAccelPx * ramp;
        }

        // Vanilla type 42 / 231-235 surface-altitude damping (MossHornet excluded).
        if (spec.AboveSurfaceDamp && ctx.AboveSurface && ctx.TargetAvailable && !ctx.TargetDead)
        {
            float targetAboveSelfPx = ctx.TargetCenterPx.Y - ctx.SelfCenterPx.Y;
            if (targetAboveSelfPx < -Ai005HornetAltitudeFarBelowPx &&
                state.VelocityPx.Y > 0f)
                state.VelocityPx.Y *= Ai005HornetAltitudeDamp;
            if (targetAboveSelfPx > -Ai005HornetAltitudeNearPx &&
                state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= Ai005HornetAltitudeDamp;
        }

        Vector3 snappedSelf = Ai005Round8(ctx.SelfCenterPx);
        Vector3 snappedTarget = Ai005Round8(ctx.TargetCenterPx);
        Vector3 delta = snappedTarget - snappedSelf;
        float distance = delta.Length();
        Vector3 desired;
        if (!ctx.TargetAvailable || ctx.TargetDead)
            desired = new Vector3(state.FacingSign * maxSpeed * 0.5f,
                maxSpeed * 0.5f, 0f);
        else if (distance <= 0.0001f)
            desired = state.VelocityPx;
        else
            desired = delta / distance * maxSpeed;

        // Vanilla ai[0] wobble. Horizontal axis uses the 3D perpendicular basis.
        state.Phase += 1f;
        if (state.Phase > 0f)
            state.VelocityPx.Y -= Ai005BeeWobbleAccelPx;
        else
            state.VelocityPx.Y += Ai005BeeWobbleAccelPx;
        Vector3 flat = new(delta.X, 0f, delta.Z);
        Vector3 perp = flat.LengthSquared() > 0.0001f
            ? new Vector3(-flat.Z, 0f, flat.X).Normalized()
            : new Vector3(1f, 0f, 0f);
        if (state.Phase < -100f || state.Phase > 100f)
            state.VelocityPx += perp * Ai005BeeWobbleAccelPx;
        else
            state.VelocityPx -= perp * Ai005BeeWobbleAccelPx;
        if (state.Phase > Ai005BeeWobblePhaseLimit)
            state.Phase = -Ai005BeeWobblePhaseLimit;

        if (spec.CloseBoost && ctx.TargetAvailable && !ctx.TargetDead &&
            distance < Ai005CorruptorCloseRangePx)
            state.VelocityPx += desired * Ai005CorruptorCloseBoostFactor;

        state.VelocityPx.X = Ai005SteerComponent(state.VelocityPx.X, desired.X, accel,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Y = Ai005SteerComponent(state.VelocityPx.Y, desired.Y, accel,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Z = Ai005SteerComponent(state.VelocityPx.Z, desired.Z, accel,
            spec.Flag5ExtraAccel);

        if (kind is Ai005BeeKind.Hornet or Ai005BeeKind.HornetFatty or Ai005BeeKind.MossHornet)
        {
            state.SpriteDirection = state.VelocityPx.X > 0f ? 1 : -1;
            state.Rotation = state.VelocityPx.X * 0.1f;
        }
        else if (kind == Ai005BeeKind.Corruptor)
        {
            state.SpriteDirection = state.FacingSign;
            state.Rotation = Mathf.Atan2(-desired.Y, desired.X) - Mathf.Pi * 0.5f;
        }
        else
        {
            state.SpriteDirection = state.FacingSign;
            state.Rotation = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X) -
                Mathf.Pi * 0.5f;
        }

        if (spec.WetLift && ctx.Wet)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= Ai005BeeWaterDamp;
            state.VelocityPx.Y += spec.WetLiftPx;
            if (state.VelocityPx.Y > spec.WetMaxRisePx)
                state.VelocityPx.Y = spec.WetMaxRisePx;
        }

        if (spec.StingerDamage > 0)
        {
            if (Mathf.Abs(state.Timer - Ai005HornetTimerRefireValue) < 0.0001f)
            {
                state.RefireSound = true;
                state.Timer = 0f;
            }
            state.Timer += ctx.TimerRoll1 * 0.1f;
            if (spec.DoubleTimerRoll)
                state.Timer += ctx.TimerRoll2 * 0.1f;
            if (ctx.ResetHornetTimer)
            {
                state.Timer = 0f;
                state.AttackTimerReset = true;
            }
            if (state.Timer >= Ai005HornetTimerFireThreshold)
            {
                Vector3 flatDelta = new(delta.X, 0f, delta.Z);
                Vector3 flatVelocity = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
                bool movingTowardTarget = flatDelta.LengthSquared() > 0.0001f &&
                    flatVelocity.Dot(flatDelta) > 0f;
                if (ctx.TargetAvailable && !ctx.TargetDead && ctx.CanHitForShot &&
                    movingTowardTarget)
                {
                    state.SpawnProjectile = true;
                    state.Timer = Ai005HornetTimerRefireValue;
                }
                else
                {
                    state.Timer = 0f;
                }
            }
        }
        else if (spec.SpawnsVileSpit && !ctx.TargetDead)
        {
            if (ctx.JustHit)
            {
                state.Timer = 0f;
                state.AttackTimerReset = true;
            }
            state.Timer += 1f;
            if (Mathf.Abs(state.Timer - Ai005CorruptorSpitPeriodTicks) < 0.0001f)
            {
                state.Timer = 0f;
                if (ctx.TargetAvailable && ctx.CanHitForShot)
                    state.SpawnVileSpit = true;
            }
        }
        return state;
    }

    /// <summary>Vanilla tile-collision bounce (-0.7, minimum 2 / 1.5 px/tick).</summary>
    public static Ai005BeeState BounceAi005BeeState(Ai005BeeState state,
        Vector3 preCollisionVelocityPx, Vector3 normal)
    {
        if (Mathf.Abs(normal.X) > 0.5f)
        {
            float bounced = preCollisionVelocityPx.X * Ai005BeeBounceFactor;
            if (state.FacingSign == -1 && bounced > 0f && bounced < Ai005BeeBounceMinXyPx)
                bounced = Ai005BeeBounceMinXyPx;
            if (state.FacingSign == 1 && bounced < 0f && bounced > -Ai005BeeBounceMinXyPx)
                bounced = -Ai005BeeBounceMinXyPx;
            state.VelocityPx.X = bounced;
        }
        if (Mathf.Abs(normal.Z) > 0.5f)
        {
            float bounced = preCollisionVelocityPx.Z * Ai005BeeBounceFactor;
            if (bounced > 0f && bounced < Ai005BeeBounceMinXyPx)
                bounced = Ai005BeeBounceMinXyPx;
            else if (bounced < 0f && bounced > -Ai005BeeBounceMinXyPx)
                bounced = -Ai005BeeBounceMinXyPx;
            state.VelocityPx.Z = bounced;
        }
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bounced = preCollisionVelocityPx.Y * Ai005BeeBounceFactor;
            if (bounced > 0f && bounced < Ai005BeeBounceYThresholdPx)
                bounced = Ai005BeeBounceMinYPx;
            else if (bounced < 0f && bounced > -Ai005BeeBounceYThresholdPx)
                bounced = -Ai005BeeBounceMinYPx;
            state.VelocityPx.Y = bounced;
        }
        return state;
    }

    private bool Ai005BeesInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        return fluids.GetFluidAt(GlobalPosition) != FluidType.None;
    }

    private bool Ai005BeesAboveSurface()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        Vector3I cell = FluidSystem.WorldToCell(GlobalPosition);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(cell.X, cell.Z);
        return cell.Y > surface;
    }

    private bool Ai005BeesCanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private static bool Ai005BeesInFiringRange(Vector3 selfCenter, Vector3 targetCenter)
    {
        Vector3 delta = (targetCenter - selfCenter) / Ai005BeePixel;
        return Mathf.Abs(delta.X) <= Ai005FiringHalfWidthPx &&
            Mathf.Abs(delta.Z) <= Ai005FiringHalfWidthPx &&
            Mathf.Abs(delta.Y) <= Ai005FiringHalfHeightPx;
    }

    private void TickAi005Bees(float dt)
    {
        if (!_ai005BeesActive || IsDead) return;
        float scale = Ai005BeePixel * 60f;
        if (!_ai005BeeCapturedInitialVelocity)
        {
            _ai005BeeCapturedInitialVelocity = true;
            if (Velocity.LengthSquared() > 0.000001f)
                _ai005BeeState.VelocityPx += Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _ai005BeeTickAccumulator += dt * 60f;
        int steps = (int)_ai005BeeTickAccumulator;
        if (steps <= 0) return;
        _ai005BeeTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool justHit = _ai005BeeJustHit;
        _ai005BeeJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi005BeeRuntimeTick(target, justHit && i == 0);
        }
    }

    private void StepAi005BeeRuntimeTick(Player target, bool justHit)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 selfCenter = GlobalPosition;
        bool targetValid = GodotObject.IsInstanceValid(target) && !target.IsDead;
        bool wet = Ai005BeesInWater();
        bool aboveSurface = Ai005BeesAboveSurface();
        bool inRange = targetValid && Ai005BeesInFiringRange(selfCenter, targetCenter);
        bool canHit = inRange && Ai005BeesCanHit(selfCenter, targetCenter);
        bool resetHornetTimer = target.Stealth <= 0.0001f &&
            target.UseCooldownRemaining <= 0f;
        var ctx = new Ai005BeeStepContext
        {
            SelfCenterPx = selfCenter / Ai005BeePixel,
            TargetCenterPx = targetCenter / Ai005BeePixel,
            TargetAvailable = GodotObject.IsInstanceValid(target),
            TargetDead = !targetValid,
            Wet = wet,
            AboveSurface = aboveSurface,
            CanHitForShot = canHit,
            ResetHornetTimer = resetHornetTimer,
            JustHit = justHit,
            TimerRoll1 = GD.RandRange(5, 19),
            TimerRoll2 = GD.RandRange(5, 19),
        };
        _ai005BeeState = StepAi005BeeState(_ai005BeeState, _ai005BeeKind, ctx);
        if (_ai005BeeState.RefireSound)
            Ai005HornetRefireSounds++;
        if (_ai005BeeState.SpawnProjectile)
            SpawnAi005HornetStinger(target);
        if (_ai005BeeState.SpawnVileSpit)
            SpawnAi005CorruptorVileSpit();
        Vector3 motion = _ai005BeeState.VelocityPx * Ai005BeePixel;
        if (motion.LengthSquared() <= 0.0000000001f) return;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            // Vanilla collision bounce uses the post-AI velocity before tile resolution.
            Vector3 preCollision = _ai005BeeState.VelocityPx;
            _ai005BeeState = BounceAi005BeeState(_ai005BeeState, preCollision,
                collision.GetNormal());
        }
    }

    private void SpawnAi005CorruptorVileSpit()
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 spawnPos = GlobalPosition + _ai005BeeState.VelocityPx * Ai005BeePixel;
        spawner.SpawnMinion("VileSpit", spawnPos);
        Ai005VileSpitsSpawned++;
    }

    private void SpawnAi005HornetStinger(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 origin = GlobalPosition;
        Vector3 targetPoint = target.GlobalPosition + Vector3.Up * 0.8f;
        targetPoint.X += GD.RandRange(-Ai005HornetStingerJitterPx,
            Ai005HornetStingerJitterPx) * Ai005BeePixel;
        targetPoint.Y += GD.RandRange(-Ai005HornetStingerJitterPx,
            Ai005HornetStingerJitterPx) * Ai005BeePixel;
        Vector3 delta = targetPoint - origin;
        Vector3 direction = delta.LengthSquared() > 0.000001f
            ? delta.Normalized()
            : Vector3.Right;
        spawner.SpawnHostileProjectile(
            origin,
            direction * (Ai005HornetStingerSpeedPx * Ai005BeePixel * 60f),
            new Color(0.9f, 0.82f, 0.28f),
            _ai005BeeSpec.StingerDamage,
            0.2f,
            Ai005HornetStingerLifeTicks / 60f,
            target,
            "Projectile_55",
            1,
            Ai005HornetStingerPixelSize,
            8f,
            false,
            TypeId,
            this);
        Ai005HornetStingersFired++;
    }

    public void ResetAi005BeeStateForTest()
    {
        _ai005BeeState = new Ai005BeeState { FacingSign = 1, SpriteDirection = 1 };
        _ai005BeeTickAccumulator = 0f;
        _ai005BeeCapturedInitialVelocity = true;
        _ai005BeeJustHit = false;
        Ai005HornetStingersFired = 0;
        Ai005HornetRefireSounds = 0;
        Ai005VileSpitsSpawned = 0;
    }

    public void SetAi005BeeStateForTest(float phase, float timer, Vector3 velocityPx,
        int facingSign)
    {
        _ai005BeeState = new Ai005BeeState
        {
            Phase = phase,
            Timer = timer,
            VelocityPx = velocityPx,
            FacingSign = facingSign == 0 ? 1 : facingSign,
            SpriteDirection = facingSign == 0 ? 1 : facingSign,
        };
        _ai005BeeTickAccumulator = 0f;
        _ai005BeeCapturedInitialVelocity = true;
        _ai005BeeJustHit = false;
    }

    public void AdvanceAi005BeesForTest(int ticks)
    {
        if (!_ai005BeesActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        bool justHit = _ai005BeeJustHit;
        _ai005BeeJustHit = false;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi005BeeRuntimeTick(target, justHit && i == 0);
        }
    }
}
