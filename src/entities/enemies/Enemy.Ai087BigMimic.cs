using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla Biome Mimics: NPC 473 Corrupt Mimic, 474 Crimson Mimic,
/// 475 Hallowed Mimic and 476 Jungle Mimic. NPC.cs SetDefaults 12157-12169,
/// AI_087 31646-31941 (Terraria 1.4.6.2):
/// - Top resets knockBackResist to 0.2, dontTakeDamage=false, noTileCollide=false,
///   noGravity=false, reflectsProjectiles=false; dead target enters state 7.
/// - State 0 dormant disguise: faces target and wakes (state 1) on horizontal
///   velocity, falling faster than 100 px/tick, justHit, or center distance &lt;80.
/// - State 1 wake animation: 36 ticks then state 2.
/// - State 2 ground chase/jumps: far target &gt;600 px -> state 5; grounded waits
///   15+30*(life/lifeMax) ticks then jumps with horizontal 3+4*(1-lifeRatio),
///   height 4 (+2 no LOS), every third jump doubling height and halving speed;
///   airborne damps horizontal *0.99 with min 1 px/tick toward facing. ai[2]
///   increments every tick; after &gt;210 while grounded chooses state 3 / 4 (up
///   velocity 8) / 6. TenthAnniversary Jungle Mimic 50% upgrades state 3 to 8.
/// - State 3 blocks/reflects for 180 ticks (dontTakeDamage; reflects in Expert).
/// - State 4 flies above the player (350 px), aligns within 40 px X / 300 px
///   above then state 4.1 homing at 8 px/tick; state 4.1 falls with explicit
///   +0.2 gravity (cap 16), noTileCollide/noGravity while unable to hit, exits
///   after 10 ticks below player top or while rising to state 2 (state 5 if
///   solid overlap).
/// - State 5 noTileCollide/noGravity 10 px/tick homing toward player center +4,
///   exits to state 2 when within 200 px and not inside solid.
/// - State 6 triple jump: grounded damp *0.8, after 5 ticks launches upward
///   with 4 + player-height bonuses (up to +9.25) and horizontal 12, or +2
///   no LOS; airborne damp *0.98 with min 8; after 3 jumps at floor -> state 2.
/// - State 7 dead-target fade: alpha +7, damage 0, full life, defense 9999,
///   noTileCollide, horizontal *0.98.
/// - State 8 tenth-anniversary taunt: horizontal *0.85, 180 ticks, stuff-cannon
///   burst request every 20 ticks, then state 2.
/// Global gravity is +0.3 px/tick^2 down capped 10 when !NoGravity.
/// 2D X maps to 3D horizontal X/Z heading, Y maps to Godot Y-up.
/// </summary>
public partial class Enemy
{
    public struct Ai087BigMimicState
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading; // horizontal facing unit vector (XZ)
        public int Direction;
        public float Alpha; // state 7 fade 0..255
        public float KnockbackResist; // vanilla knockBackResist 0.2 or 0
        public bool NoGravity;
        public bool NoTileCollide;
        public bool Invulnerable;
        public bool ReflectsProjectiles;
        public bool FireCannonBurst;
    }

    public struct Ai087BigMimicContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public Vector3 PlayerTopPx;
        public Vector3 PlayerBottomPx;
        public bool TargetValid;
        public bool OnFloor;
        public bool SolidOverlap;
        public bool CanHit;
        public bool JustHit;
        public bool ExpertMode;
        public bool TenthAnniversary;
        public bool IsJungleMimic;
        public float HealthRatio;
        public int Random3;
        public int TenthAnniversaryRoll;
    }

    public const float Ai087Pixel = 0.03125f;
    public const float Ai087WidthPx = 28f;
    public const float Ai087HeightPx = 44f;
    public const float Ai087GravityPxPerTickSq = 0.3f;
    public const float Ai087MaxFallPx = 10f;
    public const float Ai087DefaultKnockbackResist = 0.2f;
    public const float Ai087WakeTicks = 36f;
    public const float Ai087WakeDistancePx = 80f;
    public const float Ai087WakeFallSpeedPx = 100f;

    public const float Ai087FarLeapDistancePx = 600f;
    public const float Ai087ActionTimerLimit = 210f;
    public const float Ai087GroundSlow = 0.85f;
    public const float Ai087WaitBaseTicks = 15f;
    public const float Ai087WaitHealthTicks = 30f;
    public const float Ai087JumpSpeedBasePx = 3f;
    public const float Ai087JumpSpeedMissingPx = 4f;
    public const float Ai087JumpHeightPx = 4f;
    public const float Ai087NoLosJumpBonusPx = 2f;
    public const float Ai087ThirdJumpCount = 3f;
    public const float Ai087JumpHeightMultiplier = 2f;
    public const float Ai087JumpSpeedDivisor = 2f;
    public const float Ai087AirSlow = 0.99f;
    public const float Ai087AirMinSpeedPx = 1f;
    public const float Ai087TransitionUpVelocityPx = 8f;

    public const float Ai087BlockTicks = 180f;
    public const float Ai087BlockSlow = 0.85f;

    public const float Ai087HoverAbovePx = 350f;
    public const float Ai087HoverAlignX = 40f;
    public const float Ai087HoverAboveAlignPx = 300f;
    public const float Ai087DiveSpeedPx = 8f;
    public const float Ai087DiveLockTicks = 6f;
    public const float Ai087HoverSpeedPx = 12f;
    public const float Ai087DiveGravityPx = 0.2f;
    public const float Ai087DiveMaxFallPx = 16f;
    public const float Ai087DiveExitTicks = 10f;

    public const float Ai087ApproachRangePx = 200f;
    public const float Ai087ApproachAimOffsetPx = 4f;
    public const float Ai087ApproachMinDistancePx = 10f;
    public const float Ai087ApproachSpeedPx = 10f;

    public const float Ai087TripleGroundSlow = 0.8f;
    public const float Ai087TripleWaitTicks = 5f;
    public const float Ai087TripleBaseUpPx = 4f;
    public const float Ai087TripleAboveStepPx = 40f;
    public const float Ai087TripleUpBonus1 = 1.25f;
    public const float Ai087TripleUpBonus2 = 1.5f;
    public const float Ai087TripleUpBonus3 = 1.75f;
    public const float Ai087TripleUpBonus4 = 2f;
    public const float Ai087TripleUpBonus5 = 2.25f;
    public const float Ai087TripleUpBonus6 = 2.5f;
    public const float Ai087TripleNoLosBonus = 2f;
    public const float Ai087TripleHorizontalPx = 12f;
    public const float Ai087TripleAirSlow = 0.98f;
    public const float Ai087TripleAirMinSpeedPx = 8f;
    public const float Ai087TripleJumpCount = 3f;

    public const float Ai087FadeAlphaStep = 7f;
    public const float Ai087FadeSlow = 0.98f;
    public const float Ai087CannonTicks = 180f;
    public const float Ai087CannonBurstInterval = 20f;
    public const float Ai087CannonSlow = 0.85f;

    private bool _ai087Active;
    private Ai087BigMimicState _ai087State;
    private float _ai087TickAccumulator;
    private bool _ai087OnFloor;
    private bool _ai087JustHit;
    private int _ai087BaseContactDamage;
    private int _ai087BaseDefense;
    private float _ai087LastOpacity = 1f;
    private float _ai087BaseKnockbackResistance = 0.9f;
    private static readonly System.Reflection.PropertyInfo? TenthAnniversaryProperty =
        typeof(WorldPlan).GetProperty("TenthAnniversaryWorld",
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.Static);

    private static bool Ai087TenthAnniversaryWorld() =>
        TenthAnniversaryProperty?.GetValue(null) is bool value && value;

    public bool IsAi087BigMimic => _ai087Active;
    public Ai087BigMimicState Ai087Snapshot => _ai087State;
    public float Ai087Ai0 => _ai087State.Ai0;
    public float Ai087Ai1 => _ai087State.Ai1;
    public float Ai087Ai2 => _ai087State.Ai2;
    public float Ai087Ai3 => _ai087State.Ai3;
    public Vector3 Ai087VelocityPx => _ai087State.VelocityPx;
    public Vector3 Ai087Heading => _ai087State.Heading;
    public int Ai087Direction => _ai087State.Direction;
    public float Ai087Alpha => _ai087State.Alpha;
    public bool Ai087NoGravity => _ai087State.NoGravity;
    public bool Ai087NoTileCollide => _ai087State.NoTileCollide;
    public bool Ai087Invulnerable => _ai087State.Invulnerable;
    public bool Ai087ReflectsProjectiles => _ai087State.ReflectsProjectiles;
    public bool Ai087FireCannonBurst => _ai087State.FireCannonBurst;
    public bool Ai087OnFloor => _ai087OnFloor;
    public int Ai087CannonBursts { get; private set; }
    public int Ai087Steps { get; private set; }

    private void ConfigureAi087BigMimic()
    {
        _ai087Active = TypeId is "BigMimicCorruption" or "BigMimicCrimson" or
            "BigMimicHallow" or "BigMimicJungle";
        if (!_ai087Active) return;
        _ai087State = new Ai087BigMimicState
        {
            Heading = Vector3.Right,
            Direction = 1,
            KnockbackResist = Ai087DefaultKnockbackResist,
        };
        _ai087TickAccumulator = 0f;
        _ai087OnFloor = false;
        _ai087JustHit = false;
        _ai087BaseContactDamage = ContactDamage;
        _ai087BaseDefense = Health?.Defense ?? 34;
        _ai087BaseKnockbackResistance = Health?.KnockbackResistance ?? 0.9f;
        _ai087LastOpacity = 1f;
        Ai087CannonBursts = 0;
        Ai087Steps = 0;
        IsFlying = false;
        CollisionMask = 1;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void Ai087FaceTarget(ref Ai087BigMimicState state,
        Ai087BigMimicContext ctx)
    {
        if (!ctx.TargetValid) return;
        Vector3 flat = new(
            ctx.PlayerCenterPx.X - ctx.SelfCenterPx.X, 0f,
            ctx.PlayerCenterPx.Z - ctx.SelfCenterPx.Z);
        state.Direction = flat.X < 0f ? -1 : 1;
        if (flat.LengthSquared() > 0.0000001f)
            state.Heading = flat.Normalized();
    }

    private static float Ai087ClampHealthRatio(float ratio) =>
        Mathf.Clamp(ratio, 0f, 1f);

    private static Vector3 Ai087Horizontal(Vector3 velocity) =>
        new(velocity.X, 0f, velocity.Z);

    private static Vector3 Ai087SetHorizontal(Vector3 velocity, Vector3 horizontal) =>
        new(horizontal.X, velocity.Y, horizontal.Z);

    /// <summary>One fixed 60 Hz AI_087 Big Mimic tick (pure).</summary>
    public static Ai087BigMimicState StepAi087BigMimicState(
        Ai087BigMimicState state, Ai087BigMimicContext ctx)
    {
        state.FireCannonBurst = false;
        state.NoGravity = false;
        state.NoTileCollide = false;
        state.Invulnerable = false;
        state.ReflectsProjectiles = false;
        state.KnockbackResist = Ai087DefaultKnockbackResist;

        if (state.Direction == 0) state.Direction = 1;
        if (state.Heading.LengthSquared() < 0.0000001f)
            state.Heading = Vector3.Right;
        else
            state.Heading = state.Heading.Normalized();

        if (state.Ai0 != 7f && !ctx.TargetValid)
        {
            state.Ai0 = 7f;
            state.Ai1 = 0f;
            state.Ai2 = 0f;
            state.Ai3 = 0f;
        }

        float mode = state.Ai0;

        if (mode == 0f)
        {
            Ai087FaceTarget(ref state, ctx);
            Vector3 toPlayer = ctx.PlayerCenterPx - ctx.SelfCenterPx;
            Vector3 horizontal = Ai087Horizontal(state.VelocityPx);
            if (ctx.TargetValid && (
                horizontal.LengthSquared() > 0.0000001f ||
                state.VelocityPx.Y < -Ai087WakeFallSpeedPx ||
                ctx.JustHit ||
                toPlayer.Length() < Ai087WakeDistancePx))
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
            }
        }
        else if (mode == 1f)
        {
            state.Ai1 += 1f;
            if (state.Ai1 > Ai087WakeTicks)
            {
                state.Ai0 = 2f;
                state.Ai1 = 0f;
            }
        }
        else if (mode == 2f)
        {
            Vector3 toPlayer = ctx.PlayerCenterPx - ctx.SelfCenterPx;
            if (toPlayer.Length() > Ai087FarLeapDistancePx)
            {
                state.Ai0 = 5f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }

            if (ctx.OnFloor)
            {
                Ai087FaceTarget(ref state, ctx);
                Vector3 horizontal = Ai087Horizontal(state.VelocityPx) *
                    Ai087GroundSlow;
                state.VelocityPx = Ai087SetHorizontal(state.VelocityPx, horizontal);
                state.Ai1 += 1f;
                float ratio = Ai087ClampHealthRatio(ctx.HealthRatio);
                float waitTicks = Ai087WaitBaseTicks +
                    Ai087WaitHealthTicks * ratio;
                float jumpSpeedX = Ai087JumpSpeedBasePx +
                    Ai087JumpSpeedMissingPx * (1f - ratio);
                float jumpHeight = Ai087JumpHeightPx;
                if (!ctx.CanHit)
                    jumpHeight += Ai087NoLosJumpBonusPx;

                if (state.Ai1 > waitTicks)
                {
                    state.Ai3 += 1f;
                    if (state.Ai3 >= Ai087ThirdJumpCount)
                    {
                        state.Ai3 = 0f;
                        jumpHeight *= Ai087JumpHeightMultiplier;
                        jumpSpeedX /= Ai087JumpSpeedDivisor;
                    }
                    state.Ai1 = 0f;
                    state.VelocityPx.Y += jumpHeight;
                    Vector3 newHorizontal = state.Heading * jumpSpeedX;
                    state.VelocityPx = Ai087SetHorizontal(
                        state.VelocityPx, newHorizontal);
                }
            }
            else
            {
                state.KnockbackResist = 0f;
                Vector3 horizontal = Ai087Horizontal(state.VelocityPx) *
                    Ai087AirSlow;
                float signed = horizontal.Dot(state.Heading);
                if (signed < Ai087AirMinSpeedPx)
                {
                    horizontal += state.Heading *
                        (Ai087AirMinSpeedPx - signed);
                }
                state.VelocityPx = Ai087SetHorizontal(state.VelocityPx, horizontal);
            }

            state.Ai2 += 1f;
            if (state.Ai2 > Ai087ActionTimerLimit &&
                Mathf.Abs(state.VelocityPx.Y) < 0.0001f)
            {
                switch (ctx.Random3)
                {
                    case 0:
                        state.Ai0 = 3f;
                        break;
                    case 1:
                        state.Ai0 = 4f;
                        state.NoTileCollide = true;
                        state.VelocityPx.Y = Ai087TransitionUpVelocityPx;
                        break;
                    default:
                        state.Ai0 = 6f;
                        break;
                }
                if (ctx.TenthAnniversary && ctx.IsJungleMimic &&
                    state.Ai0 == 3f && ctx.TenthAnniversaryRoll == 0)
                    state.Ai0 = 8f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }
        else if (mode == 3f)
        {
            state.VelocityPx = Ai087SetHorizontal(state.VelocityPx,
                Ai087Horizontal(state.VelocityPx) * Ai087BlockSlow);
            state.Invulnerable = true;
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai087BlockTicks)
            {
                state.Ai0 = 2f;
                state.Ai1 = 0f;
            }
            if (ctx.ExpertMode)
                state.ReflectsProjectiles = true;
        }
        else if (mode == 4f)
        {
            state.NoTileCollide = true;
            state.NoGravity = true;
            state.KnockbackResist = 0f;
            state.Direction = state.VelocityPx.X < 0f ? -1 : 1;
            Ai087FaceTarget(ref state, ctx);

            Vector3 playerCenter = ctx.PlayerCenterPx;
            Vector3 hoverTarget = playerCenter + new Vector3(0f, Ai087HoverAbovePx, 0f);
            Vector3 toHover = hoverTarget - ctx.SelfCenterPx;

            if (state.Ai2 == 1f)
            {
                state.Ai1 += 1f;
                Vector3 toPlayer = playerCenter - ctx.SelfCenterPx;
                float length = toPlayer.Length();
                Vector3 diveVector = length > 0.0001f
                    ? toPlayer / length * Ai087DiveSpeedPx
                    : Vector3.Zero;
                state.VelocityPx =
                    (state.VelocityPx * 4f + diveVector) / 5f;
                if (state.Ai1 > Ai087DiveLockTicks)
                {
                    state.Ai1 = 0f;
                    state.Ai0 = 4.1f;
                    state.Ai2 = 0f;
                    state.VelocityPx = diveVector;
                }
            }
            else if (Mathf.Abs(ctx.SelfCenterPx.X - playerCenter.X) <
                Ai087HoverAlignX &&
                ctx.SelfCenterPx.Y > playerCenter.Y + Ai087HoverAboveAlignPx)
            {
                state.Ai1 = 0f;
                state.Ai2 = 1f;
            }
            else
            {
                float length = toHover.Length();
                Vector3 approach = length > 0.0001f
                    ? toHover / length * Ai087HoverSpeedPx
                    : Vector3.Zero;
                state.VelocityPx =
                    (state.VelocityPx * 5f + approach) / 6f;
            }
        }
        else if (mode == 4.1f)
        {
            state.KnockbackResist = 0f;
            if (state.Ai2 == 0f && ctx.CanHit && !ctx.SolidOverlap)
                state.Ai2 = 1f;

            float selfBottomY = ctx.SelfCenterPx.Y - Ai087HeightPx * 0.5f;
            if (selfBottomY <= ctx.PlayerTopPx.Y ||
                state.VelocityPx.Y >= 0f)
            {
                state.Ai1 += 1f;
                if (state.Ai1 > Ai087DiveExitTicks)
                {
                    state.Ai0 = 2f;
                    state.Ai1 = 0f;
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                    if (ctx.SolidOverlap)
                        state.Ai0 = 5f;
                }
            }
            else if (state.Ai2 == 0f)
            {
                state.NoTileCollide = true;
                state.NoGravity = true;
                state.KnockbackResist = 0f;
            }

            state.VelocityPx.Y -= Ai087DiveGravityPx;
            if (state.VelocityPx.Y < -Ai087DiveMaxFallPx)
                state.VelocityPx.Y = -Ai087DiveMaxFallPx;
        }
        else if (mode == 5f)
        {
            state.Direction = state.VelocityPx.X > 0f ? 1 : -1;
            state.NoTileCollide = true;
            state.NoGravity = true;
            state.KnockbackResist = 0f;
            Vector3 toPlayer = ctx.PlayerCenterPx - ctx.SelfCenterPx +
                new Vector3(0f, Ai087ApproachAimOffsetPx, 0f);
            if (toPlayer.Length() < Ai087ApproachRangePx && !ctx.SolidOverlap)
            {
                state.Ai0 = 2f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
            if (toPlayer.Length() > Ai087ApproachMinDistancePx)
            {
                float length = toPlayer.Length();
                toPlayer = toPlayer / length * Ai087ApproachSpeedPx;
            }
            state.VelocityPx =
                (state.VelocityPx * 4f + toPlayer) / 5f;
        }
        else if (mode == 6f)
        {
            state.KnockbackResist = 0f;
            if (ctx.OnFloor)
            {
                Ai087FaceTarget(ref state, ctx);
                Vector3 horizontal = Ai087Horizontal(state.VelocityPx) *
                    Ai087TripleGroundSlow;
                state.VelocityPx = Ai087SetHorizontal(state.VelocityPx, horizontal);
                state.Ai1 += 1f;
                if (state.Ai1 > Ai087TripleWaitTicks)
                {
                    state.Ai1 = 0f;
                    state.VelocityPx.Y += Ai087TripleBaseUpPx;
                    if (ctx.PlayerBottomPx.Y > ctx.SelfCenterPx.Y)
                        state.VelocityPx.Y += Ai087TripleUpBonus1;
                    if (ctx.PlayerBottomPx.Y >
                        ctx.SelfCenterPx.Y + Ai087TripleAboveStepPx)
                        state.VelocityPx.Y += Ai087TripleUpBonus2;
                    if (ctx.PlayerBottomPx.Y >
                        ctx.SelfCenterPx.Y + Ai087TripleAboveStepPx * 2f)
                        state.VelocityPx.Y += Ai087TripleUpBonus3;
                    if (ctx.PlayerBottomPx.Y >
                        ctx.SelfCenterPx.Y + Ai087TripleAboveStepPx * 3f)
                        state.VelocityPx.Y += Ai087TripleUpBonus4;
                    if (ctx.PlayerBottomPx.Y >
                        ctx.SelfCenterPx.Y + Ai087TripleAboveStepPx * 4f)
                        state.VelocityPx.Y += Ai087TripleUpBonus5;
                    if (ctx.PlayerBottomPx.Y >
                        ctx.SelfCenterPx.Y + Ai087TripleAboveStepPx * 5f)
                        state.VelocityPx.Y += Ai087TripleUpBonus6;
                    if (!ctx.CanHit)
                        state.VelocityPx.Y += Ai087TripleNoLosBonus;
                    state.VelocityPx = Ai087SetHorizontal(state.VelocityPx,
                        state.Heading * Ai087TripleHorizontalPx);
                    state.Ai2 += 1f;
                }
            }
            else
            {
                Vector3 horizontal = Ai087Horizontal(state.VelocityPx) *
                    Ai087TripleAirSlow;
                float signed = horizontal.Dot(state.Heading);
                if (signed < Ai087TripleAirMinSpeedPx)
                {
                    horizontal += state.Heading *
                        (Ai087TripleAirMinSpeedPx - signed);
                }
                state.VelocityPx = Ai087SetHorizontal(state.VelocityPx, horizontal);
            }

            if (state.Ai2 >= Ai087TripleJumpCount &&
                Mathf.Abs(state.VelocityPx.Y) < 0.0001f)
            {
                state.Ai0 = 2f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }
        else if (mode == 7f)
        {
            state.NoTileCollide = true;
            state.Alpha += Ai087FadeAlphaStep;
            if (state.Alpha > 255f)
                state.Alpha = 255f;
            state.VelocityPx = Ai087SetHorizontal(state.VelocityPx,
                Ai087Horizontal(state.VelocityPx) * Ai087FadeSlow);
        }
        else if (mode == 8f)
        {
            state.VelocityPx = Ai087SetHorizontal(state.VelocityPx,
                Ai087Horizontal(state.VelocityPx) * Ai087CannonSlow);
            state.Ai1 += 1f;
            if (!ctx.TenthAnniversary || state.Ai1 >= Ai087CannonTicks)
            {
                state.Ai0 = 2f;
                state.Ai1 = 0f;
            }
            else if (Mathf.PosMod(state.Ai1, Ai087CannonBurstInterval) <
                0.0001f)
            {
                state.FireCannonBurst = true;
            }
        }

        if (Ai087Horizontal(state.VelocityPx).LengthSquared() <
            0.000025f)
        {
            state.VelocityPx = new Vector3(0f, state.VelocityPx.Y, 0f);
        }

        if (!state.NoGravity)
        {
            state.VelocityPx.Y -= Ai087GravityPxPerTickSq;
            if (state.VelocityPx.Y < -Ai087MaxFallPx)
                state.VelocityPx.Y = -Ai087MaxFallPx;
        }

        return state;
    }

    private bool Ai087WorldCanHit(Vector3 fromWorld, Vector3 toWorld)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = toWorld - fromWorld;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(fromWorld, delta / dist, castDist);
        return hit == null;
    }

    private bool Ai087SolidOverlapAt(Vector3 worldPos)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = Ai087WidthPx * 0.5f * Ai087Pixel;
        float halfY = Ai087HeightPx * 0.5f * Ai087Pixel;
        float halfZ = halfX;
        float[] offsets = [-0.85f, 0f, 0.85f];
        foreach (float ox in offsets)
        {
            foreach (float oy in offsets)
            {
                foreach (float oz in offsets)
                {
                    Vector3 sample = worldPos + new Vector3(
                        ox * halfX, oy * halfY, oz * halfZ);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    int model = (int)tool.GetVoxel(cell);
                    if (model > 0 && Blocks.IsSolidModel(model)) return true;
                }
            }
        }
        return false;
    }

    private void ApplyAi087StateSideEffects()
    {
        DamageImmune = _ai087State.Invulnerable;
        bool vanishing = Mathf.IsEqualApprox(_ai087State.Ai0, 7f);
        if (vanishing)
        {
            ContactDamage = 0;
            if (Health != null)
            {
                if (Health.CurrentHealth < Health.MaxHealth)
                    Health.CurrentHealth = Health.MaxHealth;
                Health.Defense = 9999;
            }
        }
        else
        {
            ContactDamage = _ai087BaseContactDamage;
            if (Health != null)
                Health.Defense = _ai087BaseDefense;
        }
        if (Health != null)
        {
            // Vanilla AI_087 overrides knockBackResist to 0.2 at the top of the
            // active AI tick; keep the SetDefaults registry value while dormant
            // chest state 0 has not yet woken so spawn-stat inspection matches.
            Health.KnockbackResistance = Mathf.IsEqualApprox(_ai087State.Ai0, 0f)
                ? _ai087BaseKnockbackResistance
                : Mathf.Clamp(1f - _ai087State.KnockbackResist, 0f, 1f);
        }
        float opacity = 1f - _ai087State.Alpha / 255f;
        if (!Mathf.IsEqualApprox(opacity, _ai087LastOpacity))
        {
            _ai087LastOpacity = opacity;
            _model3d?.SetOpacity(opacity);
        }
        if (_ai087State.FireCannonBurst)
            Ai087CannonBursts++;
    }

    private void StepAi087RuntimeTick(bool justHit)
    {
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        Player? target = aggroTarget.LocalPlayer;
        bool targetValid = aggroTarget.Found && !aggroTarget.NoAggroForNpc;
        Vector3 self = GlobalPosition;
        Vector3 selfPx = self / Ai087Pixel;
        Vector3 playerCenter = targetValid
            ? aggroTarget.Position + Vector3.Up * 0.8f
            : self;
        Vector3 playerTop = targetValid
            ? aggroTarget.Position + Vector3.Up * 1.525f
            : self;
        Vector3 playerBottom = targetValid
            ? aggroTarget.Position + Vector3.Up * 0.075f
            : self;
        Vector3 playerCenterPx = playerCenter / Ai087Pixel;
        Vector3 playerTopPx = playerTop / Ai087Pixel;
        Vector3 playerBottomPx = playerBottom / Ai087Pixel;
        bool canHit = targetValid && Ai087WorldCanHit(self, playerCenter);
        bool solidOverlap = Ai087SolidOverlapAt(self);
        float healthRatio = 1f;
        if (Health != null && Health.MaxHealth > 0)
            healthRatio = (float)Health.CurrentHealth / Health.MaxHealth;

        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        bool tenth = Ai087TenthAnniversaryWorld();
        var ctx = new Ai087BigMimicContext
        {
            SelfCenterPx = selfPx,
            PlayerCenterPx = playerCenterPx,
            PlayerTopPx = playerTopPx,
            PlayerBottomPx = playerBottomPx,
            TargetValid = targetValid,
            OnFloor = _ai087OnFloor,
            SolidOverlap = solidOverlap,
            CanHit = canHit,
            JustHit = justHit,
            ExpertMode = main?.IsExpertOrMaster == true,
            TenthAnniversary = tenth,
            IsJungleMimic = TypeId == "BigMimicJungle",
            HealthRatio = healthRatio,
            Random3 = GD.RandRange(0, 2),
            TenthAnniversaryRoll = GD.RandRange(0, 1),
        };
        _ai087State = StepAi087BigMimicState(_ai087State, ctx);
        ApplyAi087StateSideEffects();
        MoveAi087Tick();
    }

    private void MoveAi087Tick()
    {
        Vector3 motion = _ai087State.VelocityPx * Ai087Pixel;
        if (_ai087State.NoTileCollide)
        {
            GlobalPosition += motion;
            _ai087OnFloor = false;
            return;
        }
        if (motion.LengthSquared() < 0.0000000001f)
        {
            _ai087OnFloor = false;
            return;
        }
        Vector3 preVelocity = _ai087State.VelocityPx;
        var collision = MoveAndCollide(motion);
        if (collision == null)
        {
            _ai087OnFloor = false;
            return;
        }
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && preVelocity.Y <= 0f)
        {
            _ai087State.VelocityPx.Y = 0f;
            _ai087OnFloor = true;
        }
        else if (normal.Y < -0.5f && preVelocity.Y >= 0f)
        {
            _ai087State.VelocityPx.Y = 0f;
            _ai087OnFloor = false;
        }
        else
        {
            _ai087OnFloor = false;
            Vector3 horizontal = Ai087Horizontal(_ai087State.VelocityPx);
            Vector3 horizontalNormal = new(normal.X, 0f, normal.Z);
            if (horizontalNormal.LengthSquared() > 0.001f)
            {
                horizontalNormal = horizontalNormal.Normalized();
                float into = horizontal.Dot(horizontalNormal);
                if (into < 0f)
                    horizontal -= horizontalNormal * into;
                _ai087State.VelocityPx = Ai087SetHorizontal(
                    _ai087State.VelocityPx, horizontal);
            }
        }
    }

    private void TickAi087BigMimic(float dt)
    {
        if (!_ai087Active || IsDead || dt <= 0f) return;
        _ai087TickAccumulator += dt * 60f;
        int steps = (int)_ai087TickAccumulator;
        if (steps <= 0) return;
        _ai087TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool justHit = _ai087JustHit;
        _ai087JustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi087RuntimeTick(justHit && i == 0);
            Ai087Steps++;
        }
    }

    public void ResetAi087BigMimicForTest()
    {
        _ai087State = new Ai087BigMimicState
        {
            Heading = Vector3.Right,
            Direction = 1,
            KnockbackResist = Ai087DefaultKnockbackResist,
        };
        _ai087TickAccumulator = 0f;
        _ai087OnFloor = false;
        _ai087JustHit = false;
        _ai087LastOpacity = 1f;
        Ai087CannonBursts = 0;
        Ai087Steps = 0;
        DamageImmune = false;
        ContactDamage = _ai087BaseContactDamage;
        if (Health != null)
        {
            Health.Defense = _ai087BaseDefense;
            Health.KnockbackResistance = _ai087BaseKnockbackResistance;
        }
        _model3d?.SetOpacity(1f);
    }

    public void SetAi087BigMimicStateForTest(float ai0, float ai1, float ai2,
        float ai3, Vector3 velocityPx, int direction = 1,
        Vector3 headingPx = default, float alpha = 0f, bool onFloor = false)
    {
        _ai087State.Ai0 = ai0;
        _ai087State.Ai1 = ai1;
        _ai087State.Ai2 = ai2;
        _ai087State.Ai3 = ai3;
        _ai087State.VelocityPx = velocityPx;
        _ai087State.Direction = direction == 0 ? 1 : direction;
        _ai087State.Heading = headingPx.LengthSquared() > 0.0000001f
            ? headingPx.Normalized()
            : Vector3.Right;
        _ai087State.Alpha = alpha;
        _ai087State.KnockbackResist = Ai087DefaultKnockbackResist;
        _ai087State.NoGravity = false;
        _ai087State.NoTileCollide = false;
        _ai087State.Invulnerable = false;
        _ai087State.ReflectsProjectiles = false;
        _ai087OnFloor = onFloor;
        _ai087JustHit = false;
    }

    public void TriggerAi087BigMimicHitForTest() => _ai087JustHit = true;

    public void AdvanceAi087BigMimicForTest(int ticks)
    {
        if (!_ai087Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _ai087JustHit;
            _ai087JustHit = false;
            StepAi087RuntimeTick(justHit);
            Ai087Steps++;
        }
    }
}
