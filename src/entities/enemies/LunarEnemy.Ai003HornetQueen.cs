using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 VortexHornetQueen 426 runtime (SetDefaults
/// 12836-12846; special 426 block 49529-49612; attack/movement block
/// 49828-50418; gravity 76295-76299; Projectile 581 5596-5604, 48518-48533).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003HornetQueenNpcId = 426;
    public const float LunarAi003HornetQueenBaseKnockbackResist = 0.3f;
    public const float LunarAi003HornetQueenAttackCycleTicks = 60f;
    public const float LunarAi003HornetQueenFireTick = 59f;
    public const float LunarAi003HornetQueenJustHitCooldownTicks = 30f;
    public const float LunarAi003HornetQueenSpeedPx = 4f;
    public const float LunarAi003HornetQueenSpeedAccelPx = 0.6f;
    public const float LunarAi003HornetQueenSpeedDrag = 0.95f;
    public const float LunarAi003HornetQueenHoverOffsetPx = 300f;
    public const float LunarAi003HornetQueenHoverDeadzonePx = 40f;
    public const float LunarAi003HornetQueenHoverMaxSpeedPx = 6f;
    public const float LunarAi003HornetQueenJumpUpPx = 6f;
    public const float LunarAi003HornetQueenJumpTargetAbovePx = 131f;
    public const float LunarAi003HornetQueenFallDamp = 0.85f;
    public const float LunarAi003HornetQueenAttackRangePx = 700f;
    public const float LunarAi003HornetQueenAttackJitterPx = 40f;
    public const float LunarAi003HornetQueenAttackLead = 0.1f;
    public const float LunarAi003HornetQueenAttackSlow = 0.5f;
    public const float LunarAi003HornetQueenAttackDecay = 0.9f;
    public const float LunarAi003HornetQueenFireSpeedPx = 7f;
    public const float LunarAi003HornetQueenFireJitterMaxPx = 9f;
    public const float LunarAi003HornetQueenMuzzleForwardPx = 2f;
    public const float LunarAi003HornetQueenMuzzleUpPx = 12f;
    public const float LunarAi003HornetQueenChaseLenienceTicks = 15f;
    public const float LunarAi003HornetQueenChaseDescentPx = 0.1f;
    public const float LunarAi003HornetQueenProjectileLifeSeconds = 60f;
    public const float LunarAi003HornetQueenProjectilePixelSize = 0.03125f;
    public const float LunarAi003HornetQueenProjectileRadius = 0.2f;
    public const int LunarAi003HornetQueenProjectileDamageNormal = 60;
    public const int LunarAi003HornetQueenProjectileDamageExpert = 45;
    public const string LunarAi003HornetQueenProjectileSprite = "Projectile_581";

    private static readonly Vector3[] EmptyNeighborDeltas = [];

    public static float ResolveLunarAi003HornetQueenKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003HornetQueenBaseKnockbackResist * difficultyMult;
    }

    /// <summary>
    /// Vanilla GetAttackDamage_ForProjectiles(60,45) followed by
    /// HostileProjectileDamageMultiplier: Journey .5, Classic 1, Expert 2,
    /// Master/Legendary 3.
    /// </summary>
    public static int ResolveLunarAi003HornetQueenShotDamage(
        string? difficulty)
    {
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        int preShot = expertTier
            ? LunarAi003HornetQueenProjectileDamageExpert
            : LunarAi003HornetQueenProjectileDamageNormal;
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
    public static bool TryLunarAi003HornetQueenChase(
        Vector3 chaserPosPx, float chaserSpeed, Vector3 runnerPosPx,
        Vector3 runnerVelPx, out Vector3 chaserVelPx,
        out float interceptionTime)
    {
        chaserVelPx = Vector3.Zero;
        interceptionTime = 0f;
        Vector3 value = chaserPosPx - runnerPosPx;
        if (value.LengthSquared() <= 0.000001f)
            return true;
        if (chaserSpeed <= 0f) return false;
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

    /// <summary>
    /// Vanilla Utils.FactorAcceleration with descent expressed in Godot Y-up
    /// coordinates (screen down (0,0.1) becomes (0,-0.1,0)).
    /// </summary>
    public static Vector3 FactorLunarAi003HornetQueenAcceleration(
        Vector3 currentVelocityPx, float timeToInterception,
        float descendGodotY = -LunarAi003HornetQueenChaseDescentPx,
        float framesOfLenience = LunarAi003HornetQueenChaseLenienceTicks)
    {
        if (timeToInterception <= 0.000001f) return currentVelocityPx;
        float num = MathF.Max(0f, timeToInterception - framesOfLenience);
        Vector3 descend = new(0f, descendGodotY, 0f);
        Vector3 vector = descend * (num * num) / 2f / timeToInterception;
        return currentVelocityPx - vector;
    }

    private static Vector3 QueenHorizontal(Vector3 value) => new(value.X, 0f, value.Z);

    private static Vector3 QueenNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static float QueenDirectionCode(float absHorizontal, float verticalScreen)
    {
        float absV = Mathf.Abs(verticalScreen);
        if (absV > absHorizontal * 2f)
            return verticalScreen > 0f ? 1f : 5f;
        if (absHorizontal > absV * 2f)
            return 3f;
        return verticalScreen > 0f ? 2f : 4f;
    }

    private static void SetQueenHeadingTowardTarget(
        ref Enemy.Ai003FighterState state, Vector3 targetHeading)
    {
        Vector3 normalized = QueenNormalize(targetHeading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    /// <summary>
    /// Pure vanilla 426 special (49529-49612) + attack/movement block
    /// (49828-50418) tick. Ground scan/jumps and post-AI gravity remain in
    /// Enemy.StepAi003FighterState.
    /// </summary>
    public static Enemy.Ai003FighterState StepLunarAi003HornetQueenTick(
        Enemy.Ai003FighterState state, in Enemy.Ai003FighterContext ctx,
        bool justHit)
    {
        state.VortexHornetQueenShotTriggered = false;
        state.VortexHornetQueenShotVelocityPx = Vector3.Zero;
        state.VortexHornetQueenShotOffsetPx = Vector3.Zero;

        Vector3 targetHeading = QueenNormalize(ctx.TargetHeading);
        Vector3 heading = QueenNormalize(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = heading.X < -0.0001f ? -1 : 1;

        Vector3 toTarget = ctx.ToTargetCenterPx;
        if (toTarget.LengthSquared() <= 0.000001f)
        {
            toTarget = targetHeading * ctx.HorizontalDistanceToTargetPx +
                Vector3.Up * ctx.VerticalCenterDeltaPx;
        }
        Vector3 flatTarget = QueenHorizontal(toTarget);
        float targetHorizDist = flatTarget.Length();
        Vector3 flatTargetDir = targetHorizDist > 0.000001f
            ? flatTarget / targetHorizDist
            : (targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : heading);

        // Type 426 special block (NPC.cs 49529-49612).

        if (state.Ai1 > 0f && state.VelocityPx.Y < 0f)
        {
            state.VelocityPx.Y *= LunarAi003HornetQueenFallDamp;
            if (state.VelocityPx.Y == 0f)
                state.VelocityPx.Y = 0.4f;
        }

        if (state.VelocityPx.Y != 0f)
        {
            if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
            {
                SetQueenHeadingTowardTarget(ref state, targetHeading);
                heading = QueenNormalize(state.Heading);
            }
            if (ctx.VortexHornetCenterLineOfSight)
            {
                float along = QueenHorizontal(state.VelocityPx).Dot(heading);
                Vector3 lateral = QueenHorizontal(state.VelocityPx) -
                    heading * along;
                float err = targetHorizDist -
                    LunarAi003HornetQueenHoverOffsetPx;
                if (err < LunarAi003HornetQueenHoverDeadzonePx && along > 0f)
                    along *= 0.98f;
                else if (err > LunarAi003HornetQueenHoverDeadzonePx &&
                    along < 0f)
                    along *= 0.98f;
                if (err < LunarAi003HornetQueenHoverDeadzonePx &&
                    along > -LunarAi003HornetQueenHoverMaxSpeedPx)
                    along -= 0.2f;
                else if (err > LunarAi003HornetQueenHoverDeadzonePx &&
                    along < LunarAi003HornetQueenHoverMaxSpeedPx)
                    along += 0.2f;
                along = Mathf.Clamp(along,
                    -LunarAi003HornetQueenHoverMaxSpeedPx,
                    LunarAi003HornetQueenHoverMaxSpeedPx);
                Vector3 hv = heading * along + lateral;
                state.VelocityPx.X = hv.X;
                state.VelocityPx.Z = hv.Z;
            }
        }
        else if (ctx.TargetValid && ctx.VortexHornetCenterLineOfSight &&
            ctx.VerticalCenterDeltaPx >
                LunarAi003HornetQueenJumpTargetAbovePx)
        {
            state.VelocityPx.Y = LunarAi003HornetQueenJumpUpPx;
            state.JumpedThisTick = true;
            if (!ctx.OnFloor)
                state.VelocityPx.Y = 0f;
        }

        // Same-type neighbor separation (425 width = 50px, +-0.1).
        var neighbors = ctx.VortexHornetNeighborDeltasPx;
        if (neighbors != null)
        {
            for (int i = 0; i < neighbors.Count; i++)
            {
                Vector3 delta = neighbors[i];
                Vector3 flatDelta = new(delta.X, 0f, delta.Z);
                float separation = Mathf.Abs(flatDelta.X) +
                    Mathf.Abs(flatDelta.Z) + Mathf.Abs(delta.Y);
                if (separation >=
                    Enemy.Ai003FighterVortexHornetQueenSeparationWidthPx)
                    continue;
                if (flatDelta.LengthSquared() > 0.000001f)
                {
                    Vector3 dir = flatDelta.Normalized();
                    state.VelocityPx.X -=
                        dir.X * Enemy.Ai003FighterVortexHornetQueenSeparationPushPx;
                    state.VelocityPx.Z -=
                        dir.Z * Enemy.Ai003FighterVortexHornetQueenSeparationPushPx;
                }
                else
                {
                    state.VelocityPx.X +=
                        Enemy.Ai003FighterVortexHornetQueenSeparationPushPx;
                }
                if (delta.Y < 0f)
                    state.VelocityPx.Y +=
                        Enemy.Ai003FighterVortexHornetQueenSeparationPushPx;
                else
                    state.VelocityPx.Y -=
                        Enemy.Ai003FighterVortexHornetQueenSeparationPushPx;
            }
        }

        // Attack/movement block (NPC.cs 49828-50418) for type 426:
        // flag17=false, flag18=true, flag19=true, num162=60, num164=59.

        if (state.Ai1 > 0f)
            state.Ai1 -= 1f;
        if (justHit)
        {
            state.Ai1 = LunarAi003HornetQueenJustHitCooldownTicks;
            state.Ai2 = 0f;
        }

        if (state.Ai2 > 0f)
        {
            if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
            {
                SetQueenHeadingTowardTarget(ref state, targetHeading);
                heading = QueenNormalize(state.Heading);
            }
            if (state.Ai1 == LunarAi003HornetQueenFireTick)
            {
                Vector3 originOffset =
                    heading * LunarAi003HornetQueenMuzzleForwardPx +
                    Vector3.Up * LunarAi003HornetQueenMuzzleUpPx;
                Vector3 targetFromChaser = toTarget - originOffset;
                Vector3 chaserFlat = QueenHorizontal(targetFromChaser);
                float chaserFlatDist = chaserFlat.Length();
                Vector3 aimFlatDir = chaserFlatDist > 0.000001f
                    ? chaserFlat / chaserFlatDist
                    : flatTargetDir;
                float lead = chaserFlatDist *
                    LunarAi003HornetQueenAttackLead;
                Vector2 fireJitter = ctx.VortexHornetQueenFireJitterPx;
                Vector3 rawAim =
                    aimFlatDir * (chaserFlatDist + fireJitter.X) +
                    Vector3.Up * (targetFromChaser.Y + lead + fireJitter.Y);
                Vector3 aimVelocity = rawAim.LengthSquared() > 0.000001f
                    ? rawAim.Normalized() *
                        LunarAi003HornetQueenFireSpeedPx
                    : aimFlatDir * LunarAi003HornetQueenFireSpeedPx;

                Vector2 sample = ctx.VortexHornetQueenHitboxSamplePx;
                Vector3 runnerPos = toTarget +
                    aimFlatDir * sample.X + Vector3.Up * sample.Y;
                Vector3 shotVelocity = aimVelocity;
                if (TryLunarAi003HornetQueenChase(originOffset,
                    LunarAi003HornetQueenFireSpeedPx, runnerPos,
                    ctx.TargetVelocityPx, out Vector3 chaseVel,
                    out float interceptionTime))
                {
                    shotVelocity =
                        FactorLunarAi003HornetQueenAcceleration(
                            chaseVel, interceptionTime);
                }
                state.VortexHornetQueenShotTriggered = true;
                state.VortexHornetQueenShotVelocityPx = shotVelocity;
                state.VortexHornetQueenShotOffsetPx =
                    originOffset + shotVelocity;
                float horizontalShot = QueenHorizontal(shotVelocity)
                    .Dot(heading);
                state.Ai2 = QueenDirectionCode(
                    Mathf.Abs(horizontalShot), -shotVelocity.Y);
            }

            if (state.Ai1 <= 0f)
            {
                state.Ai2 = 0f;
                state.Ai1 = 0f;
            }
            else
            {
                state.VelocityPx.X *= LunarAi003HornetQueenAttackDecay;
                state.VelocityPx.Z *= LunarAi003HornetQueenAttackDecay;
            }
        }

        // Attack start (NPC.cs 50295-50356).
        if (state.Ai2 <= 0f && state.Ai1 <= 0f && ctx.TargetValid &&
            !ctx.VortexHornetQueenTargetHidden &&
            ctx.VortexHornetCenterLineOfSight)
        {
            Vector2 jitter = ctx.VortexHornetQueenAttackJitterPx;
            float lead = targetHorizDist *
                LunarAi003HornetQueenAttackLead;
            float horizontalRaw = targetHorizDist + jitter.X;
            float verticalRawGodot = toTarget.Y + lead + jitter.Y;
            Vector3 raw = flatTargetDir * horizontalRaw +
                Vector3.Up * verticalRawGodot;
            if (raw.Length() < LunarAi003HornetQueenAttackRangePx)
            {
                state.VelocityPx.X *= LunarAi003HornetQueenAttackSlow;
                state.VelocityPx.Z *= LunarAi003HornetQueenAttackSlow;
                state.Ai1 = LunarAi003HornetQueenAttackCycleTicks;
                state.Ai2 = QueenDirectionCode(
                    Mathf.Abs(horizontalRaw), -verticalRawGodot);
            }
        }

        // Movement branch (NPC.cs 50358-50418) active only while ai2 <= 0.
        if (state.Ai2 <= 0f)
        {
            heading = QueenNormalize(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = targetHeading.LengthSquared() > 0.000001f
                    ? targetHeading
                    : Vector3.Right;
            Vector3 flatVel = QueenHorizontal(state.VelocityPx);
            float along = flatVel.Dot(heading);
            Vector3 lateral = flatVel - heading * along;
            if (Mathf.Abs(along) > LunarAi003HornetQueenSpeedPx)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= LunarAi003HornetQueenSpeedDrag;
                    lateral *= LunarAi003HornetQueenSpeedDrag;
                }
            }
            else if (along < LunarAi003HornetQueenSpeedPx)
            {
                along = Mathf.Min(LunarAi003HornetQueenSpeedPx,
                    along + LunarAi003HornetQueenSpeedAccelPx);
            }
            Vector3 hv = heading * along + lateral;
            state.VelocityPx.X = hv.X;
            state.VelocityPx.Z = hv.Z;
        }

        return state;
    }

    private bool _lunarAi003HornetQueenActive;
    private Enemy.Ai003FighterProfile _lunarAi003HornetQueenProfile;
    private Enemy.Ai003FighterState _lunarAi003HornetQueenState;
    private float _lunarAi003HornetQueenAccumulator;
    private bool _lunarAi003HornetQueenJustHit;
    private bool _lunarAi003HornetQueenHasLastPos;
    private Vector3 _lunarAi003HornetQueenLastPos;
    private bool _lunarAi003HornetQueenGrounded;
    private int _lunarAi003HornetQueenStepUps;
    private int _lunarAi003HornetQueenShotsFired;
    private Vector3 _lunarAi003HornetQueenLastShotVelocityPx;
    private Vector3 _lunarAi003HornetQueenLastShotOriginPx;
    private readonly List<Vector3> _lunarAi003HornetQueenNeighborDeltas = [];

    public bool IsLunarAi003HornetQueen => _lunarAi003HornetQueenActive;
    public float LunarAi003HornetQueenAi0 => _lunarAi003HornetQueenState.Ai0;
    public float LunarAi003HornetQueenAi1 => _lunarAi003HornetQueenState.Ai1;
    public float LunarAi003HornetQueenAi2 => _lunarAi003HornetQueenState.Ai2;
    public float LunarAi003HornetQueenAi3 => _lunarAi003HornetQueenState.Ai3;
    public Vector3 LunarAi003HornetQueenVelocityPx =>
        _lunarAi003HornetQueenState.VelocityPx;
    public Vector3 LunarAi003HornetQueenHeading =>
        _lunarAi003HornetQueenState.Heading;
    public int LunarAi003HornetQueenFacingSign =>
        _lunarAi003HornetQueenState.FacingSign;
    public float LunarAi003HornetQueenMaxSpeedPx =>
        _lunarAi003HornetQueenProfile.BaseMaxSpeedPx;
    public bool LunarAi003HornetQueenDoorPushAllowed =>
        _lunarAi003HornetQueenProfile.DoorPushAllowed;
    public bool LunarAi003HornetQueenGrounded => _lunarAi003HornetQueenGrounded;
    public bool LunarAi003HornetQueenDespawnEncouraged =>
        _lunarAi003HornetQueenState.DespawnEncouraged;
    public int LunarAi003HornetQueenStepUps => _lunarAi003HornetQueenStepUps;
    public int LunarAi003HornetQueenShotsFired =>
        _lunarAi003HornetQueenShotsFired;
    public Vector3 LunarAi003HornetQueenLastShotVelocityPx =>
        _lunarAi003HornetQueenLastShotVelocityPx;
    public Vector3 LunarAi003HornetQueenLastShotOriginPx =>
        _lunarAi003HornetQueenLastShotOriginPx;

    private void ConfigureLunarAi003HornetQueen()
    {
        _lunarAi003HornetQueenActive = TypeId == "VortexHornetQueen";
        if (!_lunarAi003HornetQueenActive) return;
        _lunarAi003HornetQueenProfile =
            Enemy.ResolveAi003FighterProfile("VortexHornetQueen");
        if (!_lunarAi003HornetQueenProfile.Valid)
        {
            _lunarAi003HornetQueenActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003HornetQueenKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003HornetQueenPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003HornetQueenState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003HornetQueenAccumulator = 0f;
        _lunarAi003HornetQueenJustHit = false;
        _lunarAi003HornetQueenHasLastPos = false;
        _lunarAi003HornetQueenLastPos = GlobalPosition;
        _lunarAi003HornetQueenGrounded = true;
        _lunarAi003HornetQueenStepUps = 0;
        _lunarAi003HornetQueenShotsFired = 0;
        _lunarAi003HornetQueenLastShotVelocityPx = Vector3.Zero;
        _lunarAi003HornetQueenLastShotOriginPx = Vector3.Zero;
        _lunarAi003HornetQueenNeighborDeltas.Clear();
    }

    private void SyncLunarAi003HornetQueenKnockback(Main? main)
    {
        if (Health == null) return;
        float resist = ResolveLunarAi003HornetQueenKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003HornetQueenPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003HornetQueenHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 1.25f;
    }

    private float LunarAi003HornetQueenRadius()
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
        return 1.25f;
    }

    private bool ProbeLunarAi003HornetQueenGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003HornetQueenHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003HornetQueenTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003HornetQueenHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003HornetQueenWorldCanHit(Player target)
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

    private void ProbeLunarAi003HornetQueenAhead(Vector3 heading,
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

        float halfHeight = LunarAi003HornetQueenHalfHeight();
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

    private void CollectLunarAi003HornetQueenNeighbors()
    {
        _lunarAi003HornetQueenNeighborDeltas.Clear();
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("lunar_enemy"))
        {
            if (ReferenceEquals(node, this)) continue;
            if (node is not LunarEnemy other ||
                !other._lunarAi003HornetQueenActive ||
                other.IsDead || other.IsQueuedForDeletion()) continue;
            Vector3 delta = other.GlobalPosition - GlobalPosition;
            _lunarAi003HornetQueenNeighborDeltas.Add(
                delta / Enemy.Ai003FighterPixel);
        }
    }

    private bool TryTickLunarAi003HornetQueen(float dt)
    {
        if (!_lunarAi003HornetQueenActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003HornetQueenPlayer();
        if (target == null) return true;
        _lunarAi003HornetQueenAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003HornetQueenAccumulator);
        if (steps <= 0) return true;
        _lunarAi003HornetQueenAccumulator -= steps;
        bool justHit = _lunarAi003HornetQueenJustHit;
        _lunarAi003HornetQueenJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003HornetQueenTickRuntime(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003HornetQueenTickRuntime(Player target,
        bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003HornetQueenKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003HornetQueenGrounded();
        float halfHeight = LunarAi003HornetQueenHalfHeight();
        float radius = LunarAi003HornetQueenRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;

        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        Vector3 toTargetCenterPx = Vector3.Zero;
        Vector3 targetVelocityPx = Vector3.Zero;
        bool centerLineOfSight = false;
        bool targetHidden = false;
        if (targetAvailable)
        {
            targetHeading = QueenNormalize(target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 1.0f && Mathf.Abs(delta.Y) < 2.2f;
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
            toTargetCenterPx = delta / Enemy.Ai003FighterPixel;
            targetVelocityPx = target.Velocity /
                (Enemy.Ai003FighterPixel * 60f);
            centerLineOfSight = LunarAi003HornetQueenWorldCanHit(target);
            if (targetValid)
            {
                bool usingItem = target.IsSwingingForSync ||
                    !target.ItemTimeIsZero;
                targetHidden = target.Stealth <= 0.0001f && !usingItem;
            }
        }

        bool moved = _lunarAi003HornetQueenHasLastPos &&
            QueenHorizontal(GlobalPosition - _lunarAi003HornetQueenLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003HornetQueenLastPos = GlobalPosition;
        _lunarAi003HornetQueenHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003HornetQueenTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003HornetQueenProfile.DayDiscouragedImmune;

        Vector3 heading = QueenNormalize(_lunarAi003HornetQueenState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003HornetQueenState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003HornetQueenAhead(probeHeading, radius,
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

        CollectLunarAi003HornetQueenNeighbors();
        MaybeSpawnLunarAi003HornetQueenDust(main);

        Vector2 attackJitter = new(
            (float)GD.RandRange(-LunarAi003HornetQueenAttackJitterPx,
                LunarAi003HornetQueenAttackJitterPx),
            (float)GD.RandRange(-LunarAi003HornetQueenAttackJitterPx,
                LunarAi003HornetQueenAttackJitterPx));
        Vector2 fireJitter = new(
            (float)GD.RandRange(-LunarAi003HornetQueenFireJitterMaxPx,
                LunarAi003HornetQueenFireJitterMaxPx),
            (float)GD.RandRange(-LunarAi003HornetQueenFireJitterMaxPx,
                LunarAi003HornetQueenFireJitterMaxPx));
        Vector2 hitboxSample = new(
            (float)GD.RandRange(-10.0, 10.0),
            (float)GD.RandRange(-21.0, 21.0));

        var ctx = new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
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
                _lunarAi003HornetQueenNeighborDeltas.Count > 0
                    ? _lunarAi003HornetQueenNeighborDeltas
                    : EmptyNeighborDeltas,
            ToTargetCenterPx = toTargetCenterPx,
            TargetVelocityPx = targetVelocityPx,
            VortexHornetQueenAttackJitterPx = attackJitter,
            VortexHornetQueenFireJitterPx = fireJitter,
            VortexHornetQueenHitboxSamplePx = hitboxSample,
            VortexHornetQueenTargetHidden = targetHidden,
        };

        _lunarAi003HornetQueenGrounded = onFloor;
        _lunarAi003HornetQueenState = Enemy.StepAi003FighterState(
            _lunarAi003HornetQueenState, _lunarAi003HornetQueenProfile, ctx);
        if (_lunarAi003HornetQueenState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003HornetQueenState.VortexHornetQueenShotTriggered)
            SpawnLunarAi003HornetQueenProjectile(target,
                _lunarAi003HornetQueenState.VortexHornetQueenShotVelocityPx,
                _lunarAi003HornetQueenState.VortexHornetQueenShotOffsetPx,
                main);

        Vector3 stateHeading = QueenNormalize(
            _lunarAi003HornetQueenState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003HornetQueenState(ref _lunarAi003HornetQueenState,
            stateHeading, radius, onFloor, stepPossible);
    }

    private void MoveLunarAi003HornetQueenState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = QueenNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = QueenHorizontal(state.VelocityPx).Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003HornetQueenStepUps++;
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
                Vector3 normalHorizontal = QueenHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = QueenHorizontal(state.VelocityPx);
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

    private void SpawnLunarAi003HornetQueenProjectile(Player target,
        Vector3 velocityPx, Vector3 originOffsetPx, Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        int damage = ResolveLunarAi003HornetQueenShotDamage(
            main?.WorldDifficulty);
        Vector3 origin = GlobalPosition +
            originOffsetPx * Enemy.Ai003FighterPixel;
        Vector3 worldVelocity = velocityPx *
            (Enemy.Ai003FighterPixel * 60f);
        var projectile = spawner.SpawnHostileProjectile(
            origin,
            worldVelocity,
            new Color(0.72f, 0.45f, 1f),
            damage,
            LunarAi003HornetQueenProjectileRadius,
            LunarAi003HornetQueenProjectileLifeSeconds,
            target,
            LunarAi003HornetQueenProjectileSprite,
            1,
            LunarAi003HornetQueenProjectilePixelSize,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
        _lunarAi003HornetQueenShotsFired++;
        _lunarAi003HornetQueenLastShotVelocityPx = velocityPx;
        _lunarAi003HornetQueenLastShotOriginPx = originOffsetPx;
    }

    private void MaybeSpawnLunarAi003HornetQueenDust(Main? main)
    {
        if (main == null || main.Network?.IsClient == true) return;
        float facing = _lunarAi003HornetQueenState.FacingSign < 0 ? -1f : 1f;
        if (GD.RandRange(0, 5) == 0 &&
            _lunarAi003HornetQueenState.Ai1 <= 20f)
        {
            Vector3 pos = GlobalPosition + new Vector3(
                (facing > 0f ? 8f : -20f) * Enemy.Ai003FighterPixel,
                20f * Enemy.Ai003FighterPixel, 0f);
            Terraria3D.entities.VanillaDustBurst.Spawn(main, pos,
                229, 1, 0.3f, 0.55f, 0.35f, 1f, "lunar_enemy_dust", true);
        }
        if (_lunarAi003HornetQueenState.Ai1 >= 57f)
        {
            int dust = GD.RandRange(0, 1) == 0 ? 161 : 229;
            Vector3 pos = GlobalPosition + new Vector3(
                (facing > 0f ? 8f : -20f) * Enemy.Ai003FighterPixel,
                20f * Enemy.Ai003FighterPixel, 0f);
            Terraria3D.entities.VanillaDustBurst.Spawn(main, pos,
                dust, 1, 0.4f, 0.65f, 0.4f, 1f, "lunar_enemy_dust", true);
        }
        if (GD.RandRange(0, 5) == 0)
        {
            Vector3 pos = GlobalPosition + new Vector3(
                (facing > 0f ? 26f : -26f) * Enemy.Ai003FighterPixel,
                -24f * Enemy.Ai003FighterPixel, 0f);
            Terraria3D.entities.VanillaDustBurst.Spawn(main, pos,
                229, 1, 0.3f, 0.55f, 0.35f, 1f, "lunar_enemy_dust", true);
        }
    }

    public void ResetLunarAi003HornetQueenStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003HornetQueenPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003HornetQueenState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003HornetQueenAccumulator = 0f;
        _lunarAi003HornetQueenJustHit = false;
        _lunarAi003HornetQueenHasLastPos = false;
        _lunarAi003HornetQueenLastPos = GlobalPosition;
        _lunarAi003HornetQueenGrounded = true;
        _lunarAi003HornetQueenStepUps = 0;
        _lunarAi003HornetQueenShotsFired = 0;
        _lunarAi003HornetQueenLastShotVelocityPx = Vector3.Zero;
        _lunarAi003HornetQueenLastShotOriginPx = Vector3.Zero;
        _lunarAi003HornetQueenNeighborDeltas.Clear();
    }

    public void SetLunarAi003HornetQueenStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003HornetQueenStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003HornetQueenStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003HornetQueenState.Ai0 = ai0;
        _lunarAi003HornetQueenState.Ai1 = ai1;
        _lunarAi003HornetQueenState.Ai2 = ai2;
        _lunarAi003HornetQueenState.Ai3 = ai3;
        _lunarAi003HornetQueenState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003HornetQueenState.Heading = h.Normalized();
                _lunarAi003HornetQueenState.FacingSign =
                    _lunarAi003HornetQueenState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003HornetQueenForTest(int ticks)
    {
        if (!_lunarAi003HornetQueenActive || IsDead) return;
        var target = ResolveLunarAi003HornetQueenPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003HornetQueenJustHit;
            _lunarAi003HornetQueenJustHit = false;
            StepLunarAi003HornetQueenTickRuntime(target, justHit);
        }
    }
}
