using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 153 Giant Tortoise, NPC 154 Ice Tortoise, NPC 496/497 Giant
/// Shelly (NPC.cs SetDefaults 8827-8855 / 12310-12321, AI_039 24572-25015).
/// Ground walker with a 400 counter that builds while line of sight / distance
/// bonuses apply, a 30 tick windup, then a 90 tick aimed charge that doubles
/// defense and boosts contact damage (2x Classic, 1.8x Expert+) and leaves a
/// short spin-down recovery. Shelly uses slower .5 px/tick walk, .75x charge
/// speed, 0.5/tick windup and rest timers, and no wet instant charge.
/// 2D X maps to the 3D horizontal plane using a normalized heading vector and
/// Godot Y-up pixels (1 px = 0.03125 world units, 60 ticks/second).
/// </summary>
public partial class Enemy
{
    public const float TortoisePixel = 0.03125f;
    public const float TortoiseGravityPxPerTickSq = 0.3f;
    public const float TortoiseMaxFallSpeedPx = 10f;
    public const float TortoiseWalkAccelPxPerTick = 0.07f;
    public const float TortoiseWalkMaxSpeedPx = 1f;
    public const float TortoiseFarMaxSpeedPx = 1.5f;
    public const float TortoiseShellyMaxSpeedPx = 0.5f;
    public const float TortoiseTurnTriggerTicks = 400f;
    public const float TortoiseWindupTicks = 30f;
    public const float TortoiseShellyStepHalf = 0.5f;
    public const int TortoiseChargeEndTick = 90;
    public const float TortoiseChargeUpAccelPx = 0.22f;
    public const float TortoiseChargeSlowUpPx = 0.2f;
    public const float TortoiseChargeRecoverDrag = 0.96f;
    public const float TortoiseSpinIncrement = 0.3f;
    public const float TortoiseSpinDecay = 0.01f;
    public const float TortoiseRange400Px = 400f;
    public const float TortoiseBonusRangePx = 200f;
    public const float TortoiseFarBonusRangePx = 600f;
    public const float TortoisePlayerHalfHeightPx = 21f;
    public const float TortoiseHalfHeightPx = 16f;
    public const float TortoiseShellyHalfHeightPx = 11f;
    public const float TortoiseHalfWidthPx = 23f;
    public const float TortoiseShellyHalfWidthPx = 14f;
    public const float TortoisePlayerHalfWidthPx = 10f;
    public const float TortoiseChargeCanHitSpeedPx = 10f;
    public const float TortoiseChargeBlindSpeedPx = 6f;
    public const float TortoiseChargeBlindLiftPx = 10f;
    public const float TortoiseShellyChargeSpeedScale = 0.75f;
    public const float TortoiseShellyChargeDamageFactor = 1.5f;
    public const float TortoiseChargeDamageClassicScale = 2f;
    public const float TortoiseChargeDamageExpertScale = 1.8f;
    public const float TortoiseChargeDefenseScale = 2f;
    public const float TortoiseCliffProbeAheadPx = 48f;
    public const float TortoiseCliffProbeDownPx = 80f;
    public const float TortoiseSolarSrollerHalfHeightPx = 26f;
    public const float TortoiseSolarSrollerRollHalfHeightPx = 16f;
    public const float TortoiseSolarSrollerRollDamageClassicScale = 1.8f;
    public const float TortoiseSolarSrollerRollDamageExpertScale = 1.4f;
    public const float TortoiseSolarSrollerRollMaxTicks = 1200f;
    public const float TortoiseSolarSrollerRollCanHitSpeedPx = 16f;
    public const float TortoiseSolarSrollerRollBlindSpeedPx = 10f;
    public const float TortoiseSolarSrollerRollBlindLiftPx = 12f;
    public const float TortoiseSolarSrollerRollOverlapDamp = 0.9f;
    public const float TortoiseSolarSrollerRollOverlapLift = 0.2f;

    public struct TortoiseState
    {
        public float State;                    // vanilla ai[0]: 0 walk, 1 windup, 3 charge, 4 recover, 5 rest
        public float Timer;                    // vanilla ai[1]: charge counter / phase timer
        public float Spin;                     // vanilla ai[2]: rotation speed
        public Vector3 VelocityPx;             // Godot axes, pixels per tick (Y up)
        public Vector3 ChargeHorizontalPx;     // vanilla ai[3] mapped to 3D horizontal velocity
        public Vector3 Heading;                // normalized horizontal facing heading (XZ)
        public int FacingSign;                 // vanilla direction (+1 right / -1 left) X projection
        public int DirectionY;                 // vanilla directionY (+1 target below, -1 above)
        public float RotationRadians;          // vanilla rotation (state only; model not rotated)
        public bool Grounded;
    }

    private bool _tortoiseActive;
    private bool _tortoiseIsShelly;
    private bool _tortoiseIsIce;
    private TortoiseState _tortoiseState;
    private float _tortoiseTickAccumulator;
    private bool _tortoiseJustHit;
    private bool _tortoiseWallHitNext;
    private int _tortoiseBaseContactDamage;
    private int _tortoiseBaseDefense;

    /// <summary>
    /// Vanilla AI_039 state 3 charge contact damage: num616 = 1.5 for Giant
    /// Shelly 496/497 else 2; GetAttackDamage_LerpBetweenFinalValues(base*num616,
    /// base*num616*0.9) yields the normal value in Classic/Journey and the
    /// x0.9 Expert value in Expert/Master/Legendary.
    /// </summary>
    public static int TortoiseChargeContactDamage(int baseDamage,
        bool isShelly, bool expert)
    {
        float factor = isShelly
            ? TortoiseShellyChargeDamageFactor
            : TortoiseChargeDamageClassicScale;
        float damage = baseDamage * factor;
        if (expert) damage *= 0.9f;
        return (int)damage;
    }

    /// <summary>Vanilla AI_039 state 6 Solar Sroller contact damage 1.8x/1.4x.</summary>
    public static int TortoiseRollContactDamage(int baseDamage, bool expert) =>
        (int)(baseDamage * (expert
            ? TortoiseSolarSrollerRollDamageExpertScale
            : TortoiseSolarSrollerRollDamageClassicScale));

    /// <summary>
    /// Vanilla NPC.GetKnockbackMultiplier_ScaledByDifficulty(normal) =
    /// normal * KnockbackToEnemiesMultiplier.Sample(difficulty).
    /// </summary>
    public static float TortoiseScaledKnockbackResist(float normalResist,
        string? difficulty) =>
        normalResist * NpcDifficultyScaling.KnockbackToEnemiesMultiplier(
            NpcDifficultyScaling.DifficultyLevel(difficulty));

    public bool IsTortoise => _tortoiseActive;
    public bool IsShellyTortoise => _tortoiseIsShelly;
    public bool IsIceTortoise => _tortoiseIsIce;
    public float TortoiseStateNumber => _tortoiseState.State;
    public float TortoiseTimer => _tortoiseState.Timer;
    public float TortoiseSpin => _tortoiseState.Spin;
    public Vector3 TortoiseVelocityPx => _tortoiseState.VelocityPx;
    public Vector3 TortoiseChargeHorizontalPx => _tortoiseState.ChargeHorizontalPx;
    public Vector3 TortoiseHeading => _tortoiseState.Heading;
    public int TortoiseFacingSign => _tortoiseState.FacingSign;
    public int TortoiseDirectionY => _tortoiseState.DirectionY;
    public float TortoiseRotationRadians => _tortoiseState.RotationRadians;
    public bool TortoiseGrounded => _tortoiseState.Grounded;

    private void ConfigureTortoise()
    {
        _tortoiseActive = TypeId is "GiantTortoise" or "IceTortoise" or "GiantShelly" or "GiantShelly2";
        if (!_tortoiseActive) return;
        _tortoiseIsShelly = TypeId is "GiantShelly" or "GiantShelly2";
        _tortoiseIsIce = TypeId == "IceTortoise";
        // Vanilla AI_039 references defDamage/defDefense captured in SetDefaults
        // before ScaleStats; Entity._Ready already applied difficulty scaling,
        // so recover the unscaled Classic registry values.
        _tortoiseBaseContactDamage = ContactDamage;
        _tortoiseBaseDefense = Health?.Defense ?? 0;
        if (EntityRegistry.Exists(TypeId))
        {
            var data = EntityRegistry.Get(TypeId);
            _tortoiseBaseContactDamage = data.ContactDamage;
            _tortoiseBaseDefense = data.Defense;
        }
        _tortoiseState = default;
        _tortoiseState.State = 0f;
        _tortoiseState.Timer = 0f;
        _tortoiseState.Spin = 0f;
        _tortoiseState.Heading = new Vector3(-1f, 0f, 0f);
        _tortoiseState.FacingSign = -1;
        _tortoiseState.DirectionY = 1;
        _tortoiseState.Grounded = true;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 toTargetPx = (targetCenter - GlobalPosition) / TortoisePixel;
            FaceTortoiseTarget(ref _tortoiseState, toTargetPx);
        }
        _tortoiseTickAccumulator = 0f;
        _tortoiseJustHit = false;
        _tortoiseWallHitNext = false;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void FaceTortoiseTarget(ref TortoiseState state, Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
        // Vanilla SetTargetTrackingValues: player center below self => directionY = 1.
        state.DirectionY = toTargetPx.Y < 0f ? 1 : -1;
    }

    /// <summary>
    /// One fixed 60 Hz AI_039 tick including vanilla 0.3 px/tick^2 gravity.
    /// Terrain collision/flags are supplied by the live tick runtime.
    /// </summary>
    public static TortoiseState StepTortoiseState(
        TortoiseState state,
        Vector3 toTargetPx,
        bool isShelly,
        bool canHit,
        bool wet,
        bool expert,
        bool justHit,
        bool wallHit,
        bool cliffAhead,
        bool grounded,
        bool overlapPlayer,
        bool isSolarSroller = false,
        Func<int, int, int>? nextInt = null)
    {
        state.Grounded = grounded;
        if (state.Heading.LengthSquared() > 0.0001f)
            state.Heading = state.Heading.Normalized();
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        if (justHit && !isSolarSroller)
        {
            state.State = 0f;
            state.Timer = 0f;
            FaceTortoiseTarget(ref state, toTargetPx);
        }
        if (state.Heading.LengthSquared() < 0.0001f)
            FaceTortoiseTarget(ref state, toTargetPx);

        float enemyHalfHeight = isShelly
            ? TortoiseShellyHalfHeightPx
            : isSolarSroller
                ? (state.State == 6f
                    ? TortoiseSolarSrollerRollHalfHeightPx
                    : TortoiseSolarSrollerHalfHeightPx)
                : TortoiseHalfHeightPx;
        float enemyHalfWidth = isShelly ? TortoiseShellyHalfWidthPx : TortoiseHalfWidthPx;
        float lowExtra = isShelly ? TortoiseShellyStepHalf : 1f;
        float distance = toTargetPx.Length();

        if (state.State == 0f)
        {
            state.RotationRadians = 0f;
            Vector3 velocityHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            if (velocityHorizontal.LengthSquared() > 0.0001f)
            {
                state.Heading = velocityHorizontal.Normalized();
                state.FacingSign = velocityHorizontal.X < 0f ? -1 : 1;
            }

            bool verticalBonus = toTargetPx.Y >
                -(enemyHalfHeight + TortoisePlayerHalfHeightPx + TortoiseBonusRangePx);
            if (isShelly)
            {
                if (distance > TortoiseBonusRangePx && canHit)
                    state.Timer += 2f;
                if (distance > TortoiseFarBonusRangePx && (canHit || verticalBonus))
                    state.Timer += 4f;
            }
            else
            {
                if (distance > TortoiseBonusRangePx && canHit)
                    state.Timer += 4f;
                if (distance > TortoiseFarBonusRangePx && (canHit || verticalBonus))
                    state.Timer += 10f;
                if (wet)
                    state.Timer = 1000f;
            }
            state.Timer += 1f;
            if (state.Timer >= TortoiseTurnTriggerTicks)
            {
                state.Timer = 0f;
                state.State = 1f;
            }

            if (!justHit && wallHit)
            {
                state.Heading = -state.Heading;
                state.FacingSign *= -1;
            }

            bool targetAboveFeet = toTargetPx.Y >
                -(enemyHalfHeight + TortoisePlayerHalfHeightPx);
            if (grounded && targetAboveFeet && cliffAhead)
            {
                state.Heading = -state.Heading;
                state.FacingSign *= -1;
                state.VelocityPx.X = state.Heading.X * 0.1f;
                state.VelocityPx.Z = state.Heading.Z * 0.1f;
            }

            float maxSpeed = isShelly
                ? TortoiseShellyMaxSpeedPx
                : distance < TortoiseRange400Px ? TortoiseWalkMaxSpeedPx : TortoiseFarMaxSpeedPx;
            float forward = state.VelocityPx.X * state.Heading.X +
                state.VelocityPx.Z * state.Heading.Z;
            if (Mathf.Abs(forward) > maxSpeed)
            {
                if (grounded)
                {
                    state.VelocityPx.X *= 0.8f;
                    state.VelocityPx.Z *= 0.8f;
                }
            }
            else if (forward < maxSpeed)
            {
                state.VelocityPx.X += state.Heading.X * TortoiseWalkAccelPxPerTick;
                state.VelocityPx.Z += state.Heading.Z * TortoiseWalkAccelPxPerTick;
                float nextForward = state.VelocityPx.X * state.Heading.X +
                    state.VelocityPx.Z * state.Heading.Z;
                if (nextForward > maxSpeed)
                {
                    float excess = nextForward - maxSpeed;
                    state.VelocityPx.X -= state.Heading.X * excess;
                    state.VelocityPx.Z -= state.Heading.Z * excess;
                }
            }
        }
        else if (state.State == 1f)
        {
            state.VelocityPx.X *= 0.5f;
            state.VelocityPx.Z *= 0.5f;
            state.Timer += lowExtra;
            if (state.Timer >= TortoiseWindupTicks)
            {
                FaceTortoiseTarget(ref state, toTargetPx);
                state.Timer = 0f;
                state.Spin = 0f;
                if (isSolarSroller)
                {
                    state.State = 6f;
                    int roll = nextInt != null ? nextInt(2, 5) : 2;
                    state.Spin = Mathf.Clamp(roll, 2, 4);
                }
                else
                {
                    state.State = 3f;
                }
            }
        }
        else if (state.State == 3f)
        {
            state.Timer += 1f;
            if (state.Timer == 1f)
            {
                FaceTortoiseTarget(ref state, toTargetPx);
                state.Spin += TortoiseSpinIncrement;
                state.RotationRadians += state.Spin * state.FacingSign;
                state.Timer += 1f;
                float speed = canHit ? TortoiseChargeCanHitSpeedPx : TortoiseChargeBlindSpeedPx;
                if (isShelly)
                    speed *= TortoiseShellyChargeSpeedScale;
                float horizontalLength = new Vector2(toTargetPx.X, toTargetPx.Z).Length();
                float num619 = state.DirectionY < 0
                    ? horizontalLength * 0.2f
                    : 0f;
                // Vanilla aims at player top (player.position.Y); Godot player top is
                // target center + 21px, and directionY < 0 adds the upward lead.
                float aimY = toTargetPx.Y + TortoisePlayerHalfHeightPx + num619;
                Vector3 aim = new(toTargetPx.X, aimY, toTargetPx.Z);
                float aimLength = aim.Length();
                Vector3 velocity = aimLength > 0.0001f
                    ? aim / aimLength * speed
                    : new Vector3(state.Heading.X * speed, 0f, state.Heading.Z * speed);
                if (!canHit)
                    velocity.Y = TortoiseChargeBlindLiftPx;
                state.VelocityPx = velocity;
                state.ChargeHorizontalPx = new Vector3(velocity.X, 0f, velocity.Z);
            }
            else
            {
                if (overlapPlayer)
                {
                    state.VelocityPx.X *= 0.8f;
                    state.VelocityPx.Z *= 0.8f;
                    state.ChargeHorizontalPx = Vector3.Zero;
                    if (state.VelocityPx.Y > 0f)
                        state.VelocityPx.Y -= TortoiseChargeSlowUpPx;
                }
                if (state.ChargeHorizontalPx.LengthSquared() > 0.0001f)
                {
                    state.VelocityPx.X = state.ChargeHorizontalPx.X;
                    state.VelocityPx.Z = state.ChargeHorizontalPx.Z;
                    state.VelocityPx.Y += TortoiseChargeUpAccelPx;
                }
                if (state.Timer >= TortoiseChargeEndTick)
                {
                    state.Timer = 0f;
                    state.State = 4f;
                }
            }
            if (wet && state.DirectionY < 0)
                state.VelocityPx.Y += 0.3f;
            state.RotationRadians += state.Spin * state.FacingSign;
        }
        else if (state.State == 4f)
        {
            if (wet && state.DirectionY < 0)
                state.VelocityPx.Y += 0.3f;
            state.VelocityPx.X *= TortoiseChargeRecoverDrag;
            state.VelocityPx.Z *= TortoiseChargeRecoverDrag;
            if (state.Spin > 0f)
            {
                state.Spin -= TortoiseSpinDecay;
                state.RotationRadians += state.Spin * state.FacingSign;
            }
            else if (state.VelocityPx.Y <= 0f)
            {
                state.RotationRadians = 0f;
            }
            if (state.Spin <= 0f &&
                (Mathf.Abs(state.VelocityPx.Y) <= 0.0001f || wet))
            {
                state.RotationRadians = 0f;
                state.Spin = 0f;
                state.Timer = 0f;
                state.State = 5f;
            }
        }
        else if (state.State == 6f)
        {
            state.Timer += 1f;
            if (state.Timer == 1f)
            {
                FaceTortoiseTarget(ref state, toTargetPx);
                float speed = canHit
                    ? TortoiseSolarSrollerRollCanHitSpeedPx
                    : TortoiseSolarSrollerRollBlindSpeedPx;
                float horizontalLength = new Vector2(toTargetPx.X, toTargetPx.Z).Length();
                float lead = state.DirectionY < 0 ? horizontalLength * 0.2f : 0f;
                float aimY = toTargetPx.Y + TortoisePlayerHalfHeightPx + lead;
                Vector3 aim = new(toTargetPx.X, aimY, toTargetPx.Z);
                float aimLength = aim.Length();
                Vector3 velocity = aimLength > 0.0001f
                    ? aim / aimLength * speed
                    : new Vector3(state.Heading.X * speed, 0f, state.Heading.Z * speed);
                if (!canHit)
                    velocity.Y = TortoiseSolarSrollerRollBlindLiftPx;
                state.VelocityPx = velocity;
            }
            else
            {
                if (overlapPlayer)
                {
                    state.VelocityPx.X *= TortoiseSolarSrollerRollOverlapDamp;
                    state.VelocityPx.Z *= TortoiseSolarSrollerRollOverlapDamp;
                    if (state.VelocityPx.Y < 0f)
                        state.VelocityPx.Y += TortoiseSolarSrollerRollOverlapLift;
                }
                if (state.Spin == 0f || state.Timer >= TortoiseSolarSrollerRollMaxTicks)
                {
                    state.Timer = 0f;
                    state.State = 5f;
                }
            }
            if (wet && state.DirectionY < 0)
                state.VelocityPx.Y += 0.3f;
            state.RotationRadians += Mathf.Clamp(
                state.VelocityPx.X / 10f * state.FacingSign,
                -MathF.PI / 10f, MathF.PI / 10f);
        }
        else if (state.State == 5f)
        {
            state.RotationRadians = 0f;
            state.VelocityPx.X = 0f;
            state.VelocityPx.Z = 0f;
            state.Timer += lowExtra;
            if (state.Timer >= TortoiseWindupTicks)
            {
                FaceTortoiseTarget(ref state, toTargetPx);
                state.Timer = 0f;
                state.State = 0f;
            }
            if (wet)
            {
                state.State = 3f;
                state.Timer = 0f;
            }
        }

        state.VelocityPx.Y -= TortoiseGravityPxPerTickSq;
        if (state.VelocityPx.Y < -TortoiseMaxFallSpeedPx)
            state.VelocityPx.Y = -TortoiseMaxFallSpeedPx;
        return state;
    }

    private float TortoiseColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.5f;
    }

    private bool ProbeTortoiseGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = TortoiseColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Down * (halfHeight - 0.08f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool TortoiseCliffAhead(Vector3 heading)
    {
        Vector3 flat = new(heading.X, 0f, heading.Z);
        if (flat.LengthSquared() < 0.0001f) return false;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        flat = flat.Normalized();
        float halfHeight = TortoiseColliderHalfHeight();
        Vector3 start = GlobalPosition + Vector3.Down * (halfHeight - 0.1f) +
            flat * (3f * Constants.BlockSize);
        Vector3 end = start + Vector3.Down * (4f * Constants.BlockSize);
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            start, end, uint.MaxValue, exclude));
        if (hit.Count == 0) return true;
        return hit["collider"].AsGodotObject() is Entity;
    }

    private bool TortoiseInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        float halfHeight = TortoiseColliderHalfHeight();
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * (halfHeight * 0.8f)) == FluidType.Water;
    }

    private bool TortoiseCanHit(Vector3 from, Vector3 to)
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

    private static bool TortoiseOverlapsPlayer(Vector3 toTargetPx, bool isShelly)
    {
        float halfHeight = isShelly ? TortoiseShellyHalfHeightPx : TortoiseHalfHeightPx;
        float halfWidth = isShelly ? TortoiseShellyHalfWidthPx : TortoiseHalfWidthPx;
        float horizontalReach = halfWidth + TortoisePlayerHalfWidthPx;
        if (Mathf.Abs(toTargetPx.X) >= horizontalReach) return false;
        if (Mathf.Abs(toTargetPx.Z) >= horizontalReach) return false;
        // Vanilla checks only enemy top vs player bottom (position.Y < player.Y + height),
        // which is targetAboveCondition in Godot Y-up pixels.
        return toTargetPx.Y < halfHeight + TortoisePlayerHalfHeightPx;
    }

    private void ApplyTortoiseCombatStats(float branchState, string difficulty)
    {
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        if (branchState == 0f)
        {
            ContactDamage = _tortoiseBaseContactDamage;
            if (Health != null)
            {
                Health.Defense = _tortoiseBaseDefense;
                float vanillaResist = TortoiseScaledKnockbackResist(
                    _tortoiseIsShelly ? 0.75f : 0.3f, difficulty);
                Health.KnockbackResistance = 1f - vanillaResist;
            }
        }
        else if (branchState == 3f)
        {
            ContactDamage = TortoiseChargeContactDamage(
                _tortoiseBaseContactDamage, _tortoiseIsShelly, expert);
            if (Health != null)
                Health.Defense = (int)(_tortoiseBaseDefense * TortoiseChargeDefenseScale);
        }
        else if (branchState == 6f)
        {
            ContactDamage = TortoiseRollContactDamage(
                _tortoiseBaseContactDamage, expert);
            if (Health != null)
            {
                Health.Defense = (int)(_tortoiseBaseDefense * TortoiseChargeDefenseScale);
                Health.KnockbackResistance = 1f; // vanilla knockBackResist = 0
            }
        }
    }

    private void TickTortoise(float dt)
    {
        if (!_tortoiseActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _tortoiseTickAccumulator += dt * 60f;
        int steps = (int)_tortoiseTickAccumulator;
        if (steps <= 0) return;
        _tortoiseTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepTortoiseTick(target);
        }
    }

    private void StepTortoiseTick(Player target)
    {
        bool justHit = _tortoiseJustHit;
        _tortoiseJustHit = false;
        float branchState = justHit ? 0f : _tortoiseState.State;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / TortoisePixel;
        bool wet = TortoiseInWater();
        bool canHit = TortoiseCanHit(GlobalPosition, targetCenter);
        bool grounded = ProbeTortoiseGrounded();
        bool overlap = TortoiseOverlapsPlayer(toTargetPx, _tortoiseIsShelly);
        string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";

        Vector3 effectiveHeading = _tortoiseState.Heading;
        if (_tortoiseState.Heading.LengthSquared() < 0.0001f)
            effectiveHeading = new Vector3(toTargetPx.X, 0f, toTargetPx.Z);
        if (effectiveHeading.LengthSquared() < 0.0001f)
            effectiveHeading = new Vector3(_tortoiseState.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        if (justHit || _tortoiseState.State == 0f)
        {
            Vector3 mult = new(_tortoiseState.VelocityPx.X, 0f, _tortoiseState.VelocityPx.Z);
            if (mult.LengthSquared() > 0.0001f)
                effectiveHeading = mult;
        }
        if (effectiveHeading.LengthSquared() > 0.0001f)
            effectiveHeading = effectiveHeading.Normalized();
        if (!justHit && _tortoiseState.State == 0f && _tortoiseWallHitNext)
            effectiveHeading = -effectiveHeading;
        bool cliffAhead = TortoiseCliffAhead(effectiveHeading);

        _tortoiseState = StepTortoiseState(_tortoiseState, toTargetPx,
            _tortoiseIsShelly, canHit, wet, expert, justHit,
            _tortoiseWallHitNext, cliffAhead, grounded, overlap);
        _tortoiseWallHitNext = false;
        ApplyTortoiseCombatStats(branchState, difficulty);
        _model3d?.SetRollRadians(-_tortoiseState.RotationRadians);

        Vector3 motion = _tortoiseState.VelocityPx * TortoisePixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f)
        {
            if (_tortoiseState.VelocityPx.Y < 0f)
                _tortoiseState.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f)
        {
            if (_tortoiseState.VelocityPx.Y > 0f)
                _tortoiseState.VelocityPx.Y = 0f;
        }
        else
        {
            Vector3 flatNormal = new(normal.X, 0f, normal.Z);
            if (flatNormal.LengthSquared() > 0.0001f)
            {
                flatNormal = flatNormal.Normalized();
                float into = _tortoiseState.VelocityPx.X * flatNormal.X +
                    _tortoiseState.VelocityPx.Z * flatNormal.Z;
                if (into < 0f)
                {
                    _tortoiseState.VelocityPx.X -= into * flatNormal.X;
                    _tortoiseState.VelocityPx.Z -= into * flatNormal.Z;
                    _tortoiseWallHitNext = true;
                }
            }
        }
    }

    public void ResetTortoiseStateForTest()
    {
        _tortoiseState = default;
        _tortoiseState.State = 0f;
        _tortoiseState.Heading = new Vector3(-1f, 0f, 0f);
        _tortoiseState.FacingSign = -1;
        _tortoiseState.DirectionY = 1;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceTortoiseTarget(ref _tortoiseState, (targetCenter - GlobalPosition) / TortoisePixel);
        }
        _tortoiseTickAccumulator = 0f;
        _tortoiseJustHit = false;
        _tortoiseWallHitNext = false;
        _model3d?.SetRollRadians(0f);
    }

    public void SetTortoiseStateForTest(float state, float timer, float spin)
    {
        _tortoiseState.State = state;
        _tortoiseState.Timer = timer;
        _tortoiseState.Spin = spin;
    }

    public void SetTortoiseVelocityForTest(Vector3 velocityPx) =>
        _tortoiseState.VelocityPx = velocityPx;

    public void SetTortoiseHeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _tortoiseState.Heading = flat.Normalized();
        _tortoiseState.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceTortoiseForTest(int ticks)
    {
        if (!_tortoiseActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepTortoiseTick(target);
        }
        _tortoiseWallHitNext = false;
    }
}
