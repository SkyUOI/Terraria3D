using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 VortexRifleman / Storm Diver 425 runtime
/// (SetDefaults 12791-12801; flag8/flag9 48338-48345; speed branch
/// 48743-48816; special 425 block 49341-49466; flag5 probe 50551;
/// DespawnEncouragement case 425 50834; frame 59076; gravity 76282;
/// Projectile 577 5563-5573, 47693-47706, 48504-48506, 65556).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003RiflemanNpcId = 425;
    public const float LunarAi003RiflemanBaseKnockbackResist = 0.4f;
    public const int LunarAi003RiflemanProjectileCount = 4;
    public const float LunarAi003RiflemanProjectileJitterPx = 0.8f;
    public const float LunarAi003RiflemanProjectileTimeLeftUpdates = 600f;
    public const int LunarAi003RiflemanProjectileExtraUpdates = 2;
    public const float LunarAi003RiflemanProjectileLifeSeconds =
        LunarAi003RiflemanProjectileTimeLeftUpdates /
        ((LunarAi003RiflemanProjectileExtraUpdates + 1) * 60f);
    public const float LunarAi003RiflemanProjectileDamageNormal = 75f;
    public const float LunarAi003RiflemanProjectileDamageExpert = 50f;
    public const float LunarAi003RiflemanProjectilePixelSize = 0.03125f;
    public const float LunarAi003RiflemanProjectileRadius = 0.125f;
    public const string LunarAi003RiflemanProjectileSprite = "Projectile_577";
    public const float LunarAi003RiflemanMuzzleForwardPx =
        Enemy.Ai003FighterVortexRiflemanMuzzleForwardPx;
    public const float LunarAi003RiflemanMuzzleDownPx =
        Enemy.Ai003FighterVortexRiflemanMuzzleDownPx;
    public const float LunarAi003RiflemanFireSpeedPx =
        Enemy.Ai003FighterVortexRiflemanFireFallbackSpeedPx;
    public const float LunarAi003RiflemanFireDivisor = 2f;
    public const float LunarAi003RiflemanRunVelocityScale = 0.5f;

    private static readonly Vector3[] EmptyRiflemanNeighborDeltas = [];

    public static float ResolveLunarAi003RiflemanKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003RiflemanBaseKnockbackResist * difficultyMult;
    }

    /// <summary>
    /// Vanilla GetAttackDamage_ForProjectiles(75,50) followed by
    /// GameDifficultyData.HostileProjectileDamageMultiplier (Journey .5,
    /// Classic 1, Expert 2, Master/Legendary 3), truncated like the cast in
    /// Projectile.cs 12901.
    /// </summary>
    public static int ResolveLunarAi003RiflemanShotDamage(string? difficulty)
    {
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        float preShot = expertTier
            ? LunarAi003RiflemanProjectileDamageExpert
            : LunarAi003RiflemanProjectileDamageNormal;
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(preShot * multiplier));
    }

    /// <summary>Vanilla Utils.GetChaseResults generalized to 3D vectors.</summary>
    public static bool TryLunarAi003RiflemanChase(
        Vector3 chaserPosPx, float chaserSpeed, Vector3 runnerPosPx,
        Vector3 runnerVelPx, out Vector3 chaserVelPx,
        out float interceptionTime)
    {
        chaserVelPx = Vector3.Zero;
        interceptionTime = 0f;
        if (chaserPosPx == runnerPosPx) return true;
        if (chaserSpeed <= 0f) return false;
        Vector3 value = chaserPosPx - runnerPosPx;
        float dist = value.Length();
        float runnerSpeed = runnerVelPx.Length();
        if (runnerSpeed == 0f)
        {
            interceptionTime = dist / chaserSpeed;
            chaserVelPx = (runnerPosPx - chaserPosPx) / interceptionTime;
            return true;
        }
        float a = chaserSpeed * chaserSpeed - runnerSpeed * runnerSpeed;
        float b = 2f * value.Dot(runnerVelPx);
        float c = -dist * dist;
        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;
        float root = Mathf.Sqrt(disc);
        float t1, t2;
        if (Mathf.Abs(a) <= 0.000001f)
        {
            if (Mathf.Abs(b) <= 0.000001f) return false;
            t1 = t2 = -c / b;
        }
        else
        {
            t1 = (-b + root) / (2f * a);
            t2 = (-b - root) / (2f * a);
        }
        if (t1 < 0f && t2 < 0f) return false;
        interceptionTime = t1 > 0f && t2 > 0f
            ? Mathf.Min(t1, t2)
            : Mathf.Max(t1, t2);
        if (interceptionTime <= 0f) return false;
        Vector3 interceptPos = runnerPosPx + runnerVelPx * interceptionTime;
        chaserVelPx = (interceptPos - chaserPosPx) / interceptionTime;
        return true;
    }

    private static Vector3 RiflemanHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 RiflemanNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static void SetRiflemanHeading(
        ref Enemy.Ai003FighterState state, Vector3 targetHeading)
    {
        Vector3 normalized = RiflemanNormalize(targetHeading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    /// <summary>
    /// Maps a vanilla screen-space velocity jitter (X right, Y down) onto the
    /// 3D plane: X along the shot's horizontal velocity axis, screen Y as
    /// -Godot Up.
    /// </summary>
    private static Vector3 MapRiflemanJitter(Vector3 baseVelocityPx,
        Vector3 fallbackHeading, Vector2 screenJitterPx)
    {
        Vector3 flat = RiflemanHorizontal(baseVelocityPx);
        Vector3 axis = flat.LengthSquared() > 0.000001f
            ? flat.Normalized()
            : (fallbackHeading.LengthSquared() > 0.000001f
                ? fallbackHeading
                : Vector3.Right);
        return axis * screenJitterPx.X +
            Vector3.Up * (-screenJitterPx.Y);
    }

    private static void FireRiflemanVolley(
        ref Enemy.Ai003FighterState state, Vector3 heading,
        in Enemy.Ai003FighterContext ctx)
    {
        heading = RiflemanNormalize(heading);
        if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
        Vector3 originOffset =
            heading * LunarAi003RiflemanMuzzleForwardPx +
            Vector3.Down * LunarAi003RiflemanMuzzleDownPx;
        Vector3 toTarget = ctx.ToTargetCenterPx;
        Vector3 baseVelocity = (toTarget.LengthSquared() > 0.000001f
                ? toTarget.Normalized()
                : heading) * LunarAi003RiflemanFireSpeedPx;
        Vector3 runnerVelocityPx =
            ctx.TargetVelocityPx * LunarAi003RiflemanRunVelocityScale /
            LunarAi003RiflemanFireDivisor;
        if (TryLunarAi003RiflemanChase(originOffset,
                LunarAi003RiflemanFireSpeedPx, toTarget,
                runnerVelocityPx, out Vector3 chaseVelocity, out _))
        {
            baseVelocity = chaseVelocity / LunarAi003RiflemanFireDivisor;
        }
        state.VortexRiflemanShotOriginOffsetPx = originOffset;
        state.VortexRiflemanShotVelocity0Px = baseVelocity;
        state.VortexRiflemanShotVelocity1Px = baseVelocity +
            MapRiflemanJitter(baseVelocity, heading,
                ctx.VortexRiflemanShotJitter1Px);
        state.VortexRiflemanShotVelocity2Px = baseVelocity +
            MapRiflemanJitter(baseVelocity, heading,
                ctx.VortexRiflemanShotJitter2Px);
        state.VortexRiflemanShotVelocity3Px = baseVelocity +
            MapRiflemanJitter(baseVelocity, heading,
                ctx.VortexRiflemanShotJitter3Px);
        state.VortexRiflemanShotTriggered = true;
    }

    /// <summary>
    /// Pure vanilla 425 special block (NPC.cs 49341-49466): localAI3 init,
    /// grounded ai2 reset, airborne 300px hover steering / 128px jump /
    /// 30px neighbor separation, and the -150..40 ai3 aim/fire timer that
    /// launches four Projectile 577 bolts at ai3 == 30.
    /// </summary>
    public static Enemy.Ai003FighterState StepLunarAi003RiflemanTick(
        Enemy.Ai003FighterState state,
        in Enemy.Ai003FighterContext ctx)
    {
        state.VortexRiflemanShotTriggered = false;
        state.VortexRiflemanShotOriginOffsetPx = Vector3.Zero;
        state.VortexRiflemanShotVelocity0Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity1Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity2Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity3Px = Vector3.Zero;

        if (state.LocalAi3 == 0f)
        {
            state.LocalAi3 = 1f;
            state.Ai3 = Enemy.Ai003FighterVortexRiflemanInitialAi3;
        }

        Vector3 targetHeading = RiflemanNormalize(ctx.TargetHeading);
        Vector3 heading = RiflemanNormalize(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = heading.X < -0.0001f ? -1 : 1;

        if (state.VelocityPx.Y == 0f)
            state.Ai2 = 0f;

        if (state.VelocityPx.Y != 0f && state.Ai2 == 1f)
        {
            if (ctx.TargetValid &&
                targetHeading.LengthSquared() > 0.000001f)
            {
                SetRiflemanHeading(ref state, targetHeading);
                heading = RiflemanNormalize(state.Heading);
            }

            if (ctx.VortexHornetCenterLineOfSight)
            {
                Vector3 flat = RiflemanHorizontal(state.VelocityPx);
                float along = flat.Dot(heading);
                Vector3 lateral = flat - heading * along;
                float error = ctx.HorizontalDistanceToTargetPx -
                    Enemy.Ai003FighterVortexRiflemanHoverOffsetPx;
                if (error < 0f && along > 0f)
                    along *= Enemy.Ai003FighterVortexRiflemanHoverDamp;
                else if (error > 0f && along < 0f)
                    along *= Enemy.Ai003FighterVortexRiflemanHoverDamp;
                if (error < 0f && along >
                    -Enemy.Ai003FighterVortexRiflemanHoverMaxSpeedPx)
                    along -= Enemy.Ai003FighterVortexRiflemanHoverAccelPx;
                else if (error > 0f && along <
                    Enemy.Ai003FighterVortexRiflemanHoverMaxSpeedPx)
                    along += Enemy.Ai003FighterVortexRiflemanHoverAccelPx;
                along = Mathf.Clamp(along,
                    -Enemy.Ai003FighterVortexRiflemanHoverMaxSpeedPx,
                    Enemy.Ai003FighterVortexRiflemanHoverMaxSpeedPx);
                Vector3 hv = heading * along + lateral;
                state.VelocityPx.X = hv.X;
                state.VelocityPx.Z = hv.Z;

                float vy = state.VelocityPx.Y;
                float bottomDelta = ctx.VerticalBottomDeltaPx;
                if (bottomDelta >
                        Enemy.Ai003FighterVortexRiflemanHoverDeadzonePx &&
                    vy < 0f)
                    vy *= Enemy.Ai003FighterVortexRiflemanHoverVerticalDamp;
                else if (bottomDelta <
                        -Enemy.Ai003FighterVortexRiflemanHoverDeadzonePx &&
                    vy > 0f)
                    vy *= Enemy.Ai003FighterVortexRiflemanHoverVerticalDamp;
                if (bottomDelta >
                        Enemy.Ai003FighterVortexRiflemanHoverDeadzonePx &&
                    vy < Enemy.Ai003FighterVortexRiflemanHoverMaxVerticalSpeedPx)
                    vy += Enemy.Ai003FighterVortexRiflemanHoverAccelPx;
                else if (bottomDelta <
                        -Enemy.Ai003FighterVortexRiflemanHoverDeadzonePx &&
                    vy > -Enemy.Ai003FighterVortexRiflemanHoverMaxVerticalSpeedPx)
                    vy -= Enemy.Ai003FighterVortexRiflemanHoverAccelPx;
                state.VelocityPx.Y = vy;
            }

            var neighbors = ctx.VortexHornetNeighborDeltasPx;
            if (neighbors != null)
            {
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector3 delta = neighbors[i];
                    Vector3 flatDelta = RiflemanHorizontal(delta);
                    float separation = Mathf.Abs(flatDelta.X) +
                        Mathf.Abs(flatDelta.Z) + Mathf.Abs(delta.Y);
                    if (separation >=
                        Enemy.Ai003FighterVortexRiflemanSeparationWidthPx)
                        continue;
                    if (flatDelta.LengthSquared() > 0.000001f)
                    {
                        Vector3 dir = flatDelta.Normalized();
                        state.VelocityPx.X -=
                            dir.X *
                            Enemy.Ai003FighterVortexRiflemanSeparationPushPx;
                        state.VelocityPx.Z -=
                            dir.Z *
                            Enemy.Ai003FighterVortexRiflemanSeparationPushPx;
                    }
                    else
                    {
                        state.VelocityPx.X +=
                            Enemy.Ai003FighterVortexRiflemanSeparationPushPx;
                    }
                    if (delta.Y < 0f)
                        state.VelocityPx.Y +=
                            Enemy.Ai003FighterVortexRiflemanSeparationPushPx;
                    else
                        state.VelocityPx.Y -=
                            Enemy.Ai003FighterVortexRiflemanSeparationPushPx;
                }
            }
        }
        else if (ctx.TargetValid && ctx.VortexHornetCenterLineOfSight &&
            ctx.VerticalCenterDeltaPx >
                Enemy.Ai003FighterVortexRiflemanJumpTargetAbovePx)
        {
            state.VelocityPx.Y = Enemy.Ai003FighterVortexRiflemanJumpUpPx;
            state.Ai2 = 1f;
            state.JumpedThisTick = true;
            if (!ctx.OnFloor)
                state.VelocityPx.Y = 0f;
        }

        if (state.Ai3 < 0f)
            state.Ai3 += 1f;

        if (state.Ai3 >= 0f &&
            state.Ai3 <= Enemy.Ai003FighterVortexRiflemanAimTimerMax)
        {
            bool horizontalAim =
                Mathf.Abs(ctx.VerticalCenterDeltaPx) <=
                    ctx.HorizontalDistanceToTargetPx;
            bool canTrack = ctx.TargetValid &&
                ctx.TargetCenterDistancePx <
                    Enemy.Ai003FighterVortexRiflemanAimRangePx &&
                horizontalAim && ctx.VortexHornetCenterLineOfSight;
            state.Ai3 = Mathf.Clamp(
                state.Ai3 + (canTrack ? 1f : -1f),
                0f, Enemy.Ai003FighterVortexRiflemanAimTimerMax);
        }

        if (state.Ai3 >=
            Enemy.Ai003FighterVortexRiflemanAimTimerMax + 1f)
        {
            state.Ai3 += 1f;
            if (state.Ai3 >= Enemy.Ai003FighterVortexRiflemanAimCycleEnd)
                state.Ai3 = Enemy.Ai003FighterVortexRiflemanCooldownReset;
        }

        if (state.Ai3 == Enemy.Ai003FighterVortexRiflemanAimTimerMax)
        {
            state.Ai3 += 1f;
            FireRiflemanVolley(ref state, heading, in ctx);
        }
        return state;
    }

    /// <summary>
    /// Vanilla Projectile 577 runs extraUpdates=2 (3 AI/movement updates per
    /// 60 Hz tick); BossHazardProjectile advances once per frame, so scale
    /// the per-update pixel velocity by 3 to preserve travel speed.
    /// </summary>
    public static Vector3 LunarAi003RiflemanProjectileWorldVelocity(
        Vector3 velocityPerUpdatePx) =>
        velocityPerUpdatePx *
        ((LunarAi003RiflemanProjectileExtraUpdates + 1) *
            Enemy.Ai003FighterPixel * 60f);

    private bool _lunarAi003RiflemanActive;
    private Enemy.Ai003FighterProfile _lunarAi003RiflemanProfile;
    private Enemy.Ai003FighterState _lunarAi003RiflemanState;
    private float _lunarAi003RiflemanAccumulator;
    private bool _lunarAi003RiflemanHasLastPos;
    private Vector3 _lunarAi003RiflemanLastPos;
    private bool _lunarAi003RiflemanGrounded;
    private int _lunarAi003RiflemanStepUps;
    private int _lunarAi003RiflemanShotsFired;
    private int _lunarAi003RiflemanProjectilesFired;
    private Vector3 _lunarAi003RiflemanLastShotOriginPx;
    private Vector3 _lunarAi003RiflemanLastShotVelocityPx;
    private readonly List<Vector3> _lunarAi003RiflemanNeighborDeltas = [];

    public bool IsLunarAi003Rifleman => _lunarAi003RiflemanActive;
    public float LunarAi003RiflemanAi0 => _lunarAi003RiflemanState.Ai0;
    public float LunarAi003RiflemanAi1 => _lunarAi003RiflemanState.Ai1;
    public float LunarAi003RiflemanAi2 => _lunarAi003RiflemanState.Ai2;
    public float LunarAi003RiflemanAi3 => _lunarAi003RiflemanState.Ai3;
    public Vector3 LunarAi003RiflemanVelocityPx =>
        _lunarAi003RiflemanState.VelocityPx;
    public Vector3 LunarAi003RiflemanHeading =>
        _lunarAi003RiflemanState.Heading;
    public int LunarAi003RiflemanFacingSign =>
        _lunarAi003RiflemanState.FacingSign;
    public float LunarAi003RiflemanMaxSpeedPx =>
        _lunarAi003RiflemanProfile.BaseMaxSpeedPx;
    public bool LunarAi003RiflemanDoorPushAllowed =>
        _lunarAi003RiflemanProfile.DoorPushAllowed;
    public bool LunarAi003RiflemanGrounded => _lunarAi003RiflemanGrounded;
    public bool LunarAi003RiflemanHovering =>
        _lunarAi003RiflemanState.Ai2 == 1f &&
        _lunarAi003RiflemanState.VelocityPx.Y != 0f;
    public bool LunarAi003RiflemanDespawnEncouraged =>
        _lunarAi003RiflemanState.DespawnEncouraged;
    public int LunarAi003RiflemanStepUps => _lunarAi003RiflemanStepUps;
    public int LunarAi003RiflemanShotsFired => _lunarAi003RiflemanShotsFired;
    public int LunarAi003RiflemanProjectilesFired =>
        _lunarAi003RiflemanProjectilesFired;
    public Vector3 LunarAi003RiflemanLastShotOriginPx =>
        _lunarAi003RiflemanLastShotOriginPx;
    public Vector3 LunarAi003RiflemanLastShotVelocityPx =>
        _lunarAi003RiflemanLastShotVelocityPx;

    private void ConfigureLunarAi003Rifleman()
    {
        _lunarAi003RiflemanActive = TypeId is
            "VortexRifleman" or "StormDiver" or "LunarEnemy_425";
        if (!_lunarAi003RiflemanActive) return;
        _lunarAi003RiflemanProfile =
            Enemy.ResolveAi003FighterProfile("VortexRifleman");
        if (!_lunarAi003RiflemanProfile.Valid)
        {
            _lunarAi003RiflemanActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003RiflemanKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003RiflemanPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003RiflemanState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003RiflemanAccumulator = 0f;
        _lunarAi003RiflemanHasLastPos = false;
        _lunarAi003RiflemanLastPos = GlobalPosition;
        _lunarAi003RiflemanGrounded = true;
        _lunarAi003RiflemanStepUps = 0;
        _lunarAi003RiflemanShotsFired = 0;
        _lunarAi003RiflemanProjectilesFired = 0;
        _lunarAi003RiflemanLastShotOriginPx = Vector3.Zero;
        _lunarAi003RiflemanLastShotVelocityPx = Vector3.Zero;
        _lunarAi003RiflemanNeighborDeltas.Clear();
    }

    private void SyncLunarAi003RiflemanKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003RiflemanKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003RiflemanPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003RiflemanHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.8f;
    }

    private float LunarAi003RiflemanRadius()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        return 0.8f;
    }

    private bool ProbeLunarAi003RiflemanGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003RiflemanHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003RiflemanTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003RiflemanHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003RiflemanWorldCanHit(Player target)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = target.GlobalPosition - GlobalPosition;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(GlobalPosition, delta / dist, castDist);
        return hit == null;
    }

    private void ProbeLunarAi003RiflemanAhead(Vector3 heading,
        float radius, out bool footSolid, out bool torsoBlocked,
        out bool headBlocked, out bool aboveHeadBlocked,
        out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        float halfHeight = LunarAi003RiflemanHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 probe = feet + heading * (radius + 0.06f) + Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        footSolid = Solid(feetCell);
        torsoBlocked = Solid(feetCell + Vector3I.Up);
        headBlocked = Solid(feetCell + Vector3I.Up * 2);
        aboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        stepPossible = footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked && !Solid(feetCell + Vector3I.Up * 4);

        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(
            probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private void CollectLunarAi003RiflemanNeighbors()
    {
        _lunarAi003RiflemanNeighborDeltas.Clear();
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("lunar_enemy"))
        {
            if (ReferenceEquals(node, this)) continue;
            if (node is not LunarEnemy other ||
                !other._lunarAi003RiflemanActive ||
                other.IsDead || other.IsQueuedForDeletion()) continue;
            Vector3 delta = other.GlobalPosition - GlobalPosition;
            _lunarAi003RiflemanNeighborDeltas.Add(
                delta / Enemy.Ai003FighterPixel);
        }
    }

    private bool TryTickLunarAi003Rifleman(float dt)
    {
        if (!_lunarAi003RiflemanActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003RiflemanPlayer();
        if (target == null) return true;
        _lunarAi003RiflemanAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003RiflemanAccumulator);
        if (steps <= 0) return true;
        _lunarAi003RiflemanAccumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003RiflemanTickRuntime(target);
        }
        return true;
    }

    private void StepLunarAi003RiflemanTickRuntime(Player target)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003RiflemanKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003RiflemanGrounded();
        float halfHeight = LunarAi003RiflemanHalfHeight();
        float radius = LunarAi003RiflemanRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;

        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float verticalBottomDeltaPx = 0f;
        float playerBottom = GlobalPosition.Y;
        Vector3 toTargetCenterPx = Vector3.Zero;
        Vector3 targetVelocityPx = Vector3.Zero;
        bool centerLineOfSight = false;
        if (targetAvailable)
        {
            targetHeading = RiflemanNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            verticalBottomDeltaPx =
                (playerBottom - selfBottom) / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
            toTargetCenterPx = delta / Enemy.Ai003FighterPixel;
            targetVelocityPx = target.Velocity /
                (Enemy.Ai003FighterPixel * 60f);
            centerLineOfSight = LunarAi003RiflemanWorldCanHit(target);
        }

        bool moved = _lunarAi003RiflemanHasLastPos &&
            RiflemanHorizontal(GlobalPosition - _lunarAi003RiflemanLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003RiflemanLastPos = GlobalPosition;
        _lunarAi003RiflemanHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003RiflemanTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003RiflemanProfile.DayDiscouragedImmune;

        Vector3 heading = RiflemanNormalize(_lunarAi003RiflemanState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003RiflemanState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003RiflemanAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        bool expertJump = false;
        if (targetValid && expert && onFloor &&
            horizontalDistancePx <
                Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx <
                    Enemy.Ai003FighterExpertVerticalLimitPx &&
                centerLineOfSight)
                expertJump = true;
        }

        var fluids = main?.FluidSystem;
        bool wet = fluids != null && (
            fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition -
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition +
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None);
        float maxHealth = Health != null ? Mathf.Max(1, Health.MaxHealth) : 1;
        float lifeFraction = Health != null
            ? Mathf.Clamp((float)Health.CurrentHealth / maxHealth, 0f, 1f)
            : 1f;

        _lunarAi003RiflemanNeighborDeltas.Clear();
        if (_lunarAi003RiflemanState.VelocityPx.Y != 0f &&
            _lunarAi003RiflemanState.Ai2 == 1f)
        {
            CollectLunarAi003RiflemanNeighbors();
            if (!onFloor)
                MaybeSpawnLunarAi003RiflemanDust(main);
        }

        Vector2 jitter1 = new(
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx),
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx));
        Vector2 jitter2 = new(
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx),
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx));
        Vector2 jitter3 = new(
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx),
            (float)GD.RandRange(-LunarAi003RiflemanProjectileJitterPx,
                LunarAi003RiflemanProjectileJitterPx));

        var ctx = new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = false,
            PlayerOverlap = playerOverlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            DoorAhead = false,
            DoorLocked = false,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = false,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
            VortexHornetCenterLineOfSight = centerLineOfSight,
            VortexHornetNeighborDeltasPx =
                _lunarAi003RiflemanNeighborDeltas.Count > 0
                    ? _lunarAi003RiflemanNeighborDeltas
                    : EmptyRiflemanNeighborDeltas,
            ToTargetCenterPx = toTargetCenterPx,
            TargetVelocityPx = targetVelocityPx,
            VerticalBottomDeltaPx = verticalBottomDeltaPx,
            VortexRiflemanShotJitter1Px = jitter1,
            VortexRiflemanShotJitter2Px = jitter2,
            VortexRiflemanShotJitter3Px = jitter3,
        };

        _lunarAi003RiflemanGrounded = onFloor;
        _lunarAi003RiflemanState = Enemy.StepAi003FighterState(
            _lunarAi003RiflemanState, _lunarAi003RiflemanProfile, ctx);
        if (_lunarAi003RiflemanState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003RiflemanState.VortexRiflemanShotTriggered)
        {
            SpawnLunarAi003RiflemanVolley(
                _lunarAi003RiflemanState.VortexRiflemanShotOriginOffsetPx,
                _lunarAi003RiflemanState.VortexRiflemanShotVelocity0Px,
                _lunarAi003RiflemanState.VortexRiflemanShotVelocity1Px,
                _lunarAi003RiflemanState.VortexRiflemanShotVelocity2Px,
                _lunarAi003RiflemanState.VortexRiflemanShotVelocity3Px,
                target, main);
        }

        Vector3 stateHeading = RiflemanNormalize(
            _lunarAi003RiflemanState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003RiflemanState(ref _lunarAi003RiflemanState,
            stateHeading, radius, onFloor, stepPossible);
    }

    private void MoveLunarAi003RiflemanState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = RiflemanNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = RiflemanHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003RiflemanStepUps++;
            }
        }

        Vector3 motion = state.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && state.VelocityPx.Y <= 0f)
                state.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f && state.VelocityPx.Y > 0f)
                state.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal = RiflemanHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = RiflemanHorizontal(
                        state.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = state.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    private void SpawnLunarAi003RiflemanVolley(
        Vector3 originOffsetPx, Vector3 velocity0Px, Vector3 velocity1Px,
        Vector3 velocity2Px, Vector3 velocity3Px, Player target, Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        int damage = ResolveLunarAi003RiflemanShotDamage(
            main?.WorldDifficulty);
        Vector3 origin = GlobalPosition +
            originOffsetPx * Enemy.Ai003FighterPixel;
        Color color = new(0.1f, 0.3f, 0.4f);
        SpawnLunarAi003RiflemanBolt(spawner, origin, velocity0Px, damage,
            target, color);
        SpawnLunarAi003RiflemanBolt(spawner, origin, velocity1Px, damage,
            target, color);
        SpawnLunarAi003RiflemanBolt(spawner, origin, velocity2Px, damage,
            target, color);
        SpawnLunarAi003RiflemanBolt(spawner, origin, velocity3Px, damage,
            target, color);
        _lunarAi003RiflemanShotsFired++;
        _lunarAi003RiflemanProjectilesFired +=
            LunarAi003RiflemanProjectileCount;
        _lunarAi003RiflemanLastShotOriginPx = originOffsetPx;
        _lunarAi003RiflemanLastShotVelocityPx = velocity0Px;
    }

    private void SpawnLunarAi003RiflemanBolt(
        spawning.SpawnManager spawner, Vector3 origin,
        Vector3 velocityPerUpdatePx, int damage, Player target, Color color)
    {
        Vector3 worldVelocity =
            LunarAi003RiflemanProjectileWorldVelocity(velocityPerUpdatePx);
        var projectile = spawner.SpawnHostileProjectile(
            origin,
            worldVelocity,
            color,
            damage,
            LunarAi003RiflemanProjectileRadius,
            LunarAi003RiflemanProjectileLifeSeconds,
            target,
            LunarAi003RiflemanProjectileSprite,
            1,
            LunarAi003RiflemanProjectilePixelSize,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
    }

    private void MaybeSpawnLunarAi003RiflemanDust(Main? main)
    {
        if (main == null || main.Network?.IsClient == true) return;
        if (GD.RandRange(0, 2) != 0) return;
        Vector3 heading = RiflemanNormalize(_lunarAi003RiflemanState.Heading);
        if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
        Vector3 pos = GlobalPosition +
            heading * (-14f * Enemy.Ai003FighterPixel) +
            Vector3.Up * (8f * Enemy.Ai003FighterPixel);
        Terraria3D.entities.VanillaDustBurst.Spawn(main, pos,
            229, 1, 0.6f, 0.35f, 0.5f, 1.15f, "lunar_enemy_dust", true);
    }

    public void ResetLunarAi003RiflemanStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003RiflemanPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003RiflemanState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003RiflemanAccumulator = 0f;
        _lunarAi003RiflemanHasLastPos = false;
        _lunarAi003RiflemanLastPos = GlobalPosition;
        _lunarAi003RiflemanGrounded = true;
        _lunarAi003RiflemanStepUps = 0;
        _lunarAi003RiflemanShotsFired = 0;
        _lunarAi003RiflemanProjectilesFired = 0;
        _lunarAi003RiflemanLastShotOriginPx = Vector3.Zero;
        _lunarAi003RiflemanLastShotVelocityPx = Vector3.Zero;
        _lunarAi003RiflemanNeighborDeltas.Clear();
    }

    public void SetLunarAi003RiflemanStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003RiflemanStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003RiflemanStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003RiflemanState.Ai0 = ai0;
        _lunarAi003RiflemanState.Ai1 = ai1;
        _lunarAi003RiflemanState.Ai2 = ai2;
        _lunarAi003RiflemanState.Ai3 = ai3;
        _lunarAi003RiflemanState.LocalAi3 = 1f;
        _lunarAi003RiflemanState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003RiflemanState.Heading = h.Normalized();
                _lunarAi003RiflemanState.FacingSign =
                    _lunarAi003RiflemanState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003RiflemanForTest(int ticks)
    {
        if (!_lunarAi003RiflemanActive || IsDead) return;
        var target = ResolveLunarAi003RiflemanPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi003RiflemanTickRuntime(target);
        }
    }
}
