using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 NebulaPredictor / Predictor 424 runtime
/// (SetDefaults 12750-12761; flag8/flag10 48338-48380; movement inside
/// ranged block 49828-50418; NotDiscouraged/busy action 50825-50858;
/// frame 59277; DoDeathEvents 66122-66127; HitEffect 69563; Projectile
/// 573 AI_102 28541-28745).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003PredictorNpcId = 424;
    public const float LunarAi003PredictorBaseKnockbackResist = 0.6f;
    public const float LunarAi003PredictorProjectileLifeSeconds = 10f;
    public const int LunarAi003PredictorProjectileTimeLeftUpdates = 600;
    public const float LunarAi003PredictorProjectilePixelSize = 0.03125f;
    public const float LunarAi003PredictorProjectileRadius = 0.28125f;
    public const float LunarAi003PredictorProjectileWidthPx = 18f;
    public const float LunarAi003PredictorProjectileHeightPx = 30f;
    public const float LunarAi003PredictorProjectileSpeedPx = 20f;
    public const float LunarAi003PredictorProjectileChargeTicks = 90f;
    public const float LunarAi003PredictorShotDamageNormal = 60f;
    public const float LunarAi003PredictorShotDamageExpert = 45f;
    public const string LunarAi003PredictorProjectileSprite = "Projectile_573";

    public static float ResolveLunarAi003PredictorKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003PredictorBaseKnockbackResist * difficultyMult;
    }

    /// <summary>
    /// Vanilla GetAttackDamage_ForProjectiles(60,45) followed by
    /// HostileProjectileDamageMultiplier: Journey .5, Classic 1, Expert 2,
    /// Master/Legendary 3.
    /// </summary>
    public static int ResolveLunarAi003PredictorShotDamage(string? difficulty)
    {
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        float preShot = expertTier
            ? LunarAi003PredictorShotDamageExpert
            : LunarAi003PredictorShotDamageNormal;
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(preShot * multiplier));
    }

    /// <summary>Projectile 573 has extraUpdates=0 (1 update per 60 Hz tick).</summary>
    public static Vector3 LunarAi003PredictorProjectileWorldVelocity(
        Vector3 velocityPerTickPx) =>
        velocityPerTickPx * (Enemy.Ai003FighterPixel * 60f);

    private static Vector3 PredictorHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 PredictorNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static void SetPredictorHeading(
        ref Enemy.Ai003FighterState state, Vector3 targetHeading)
    {
        Vector3 normalized = PredictorNormalize(targetHeading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    /// <summary>Vanilla num168/num176 ai[2] direction code (NPC.cs 50265-50279).</summary>
    private static float PredictorDirectionCode(float horizontal,
        float verticalScreenDown)
    {
        float absH = Mathf.Abs(horizontal);
        float absV = Mathf.Abs(verticalScreenDown);
        if (absV > absH * 2f)
            return verticalScreenDown > 0f ? 1f : 5f;
        if (absH > absV * 2f)
            return 3f;
        return verticalScreenDown > 0f ? 2f : 4f;
    }

    /// <summary>
    /// Vanilla 424 aim calculation (NPC.cs 50016-50091 / 50305-50353):
    /// horizontal toward target + lead .1*|dx| + jitter, vertical screen delta
    /// with lead up and jitter; horizontal axis is the 3D local target axis.
    /// </summary>
    private static void ComputePredictorAim(
        in Enemy.Ai003FighterContext ctx, out float rawHorizontal,
        out float verticalScreenDown)
    {
        Vector3 toTarget = ctx.ToTargetCenterPx;
        Vector3 flat = PredictorHorizontal(toTarget);
        float flatLen = flat.Length();
        float lead = Mathf.Abs(flatLen) *
            Enemy.Ai003FighterNebulaPredictorAttackLead;
        rawHorizontal = flatLen + ctx.NebulaPredictorAimJitterPx.X;
        verticalScreenDown = -toTarget.Y - lead +
            ctx.NebulaPredictorAimJitterPx.Y;
    }

    private static Vector3 PredictorFanVelocity(Vector3 heading, int index,
        float roll)
    {
        float x = (Enemy.Ai003FighterNebulaPredictorFanXMinStep +
            Enemy.Ai003FighterNebulaPredictorFanXStep * index) *
            Enemy.Ai003FighterNebulaPredictorFanSpeedScale;
        float up = Enemy.Ai003FighterNebulaPredictorFanUpBasePx +
            Enemy.Ai003FighterNebulaPredictorFanUpStepPx * roll;
        return heading * x + Vector3.Up * up;
    }

    /// <summary>
    /// Pure vanilla 424 AI_003 ranged block (NPC.cs 49828-50418) plus its
    /// 1/.07/.8 movement branch 50358-50418. Ordering: ai1 decrement,
    /// justHit cooldown, active attack aim/fire + cleanup, grounded visible
    /// trigger, then movement only while ai2<=0.
    /// </summary>
    public static Enemy.Ai003FighterState StepLunarAi003PredictorTick(
        Enemy.Ai003FighterState state,
        in Enemy.Ai003FighterContext ctx, bool justHit)
    {
        state.NebulaPredictorShotTriggered = false;
        state.NebulaPredictorShotOriginOffsetPx = Vector3.Zero;
        state.NebulaPredictorShotVelocity0Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity1Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity2Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity3Px = Vector3.Zero;

        Vector3 targetHeading = PredictorNormalize(ctx.TargetHeading);
        Vector3 heading = PredictorNormalize(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = heading.X < -0.0001f ? -1 : 1;

        if (state.Ai1 > 0f)
            state.Ai1 -= 1f;
        if (justHit)
        {
            state.Ai1 =
                Enemy.Ai003FighterNebulaPredictorJustHitCooldownTicks;
            state.Ai2 = 0f;
        }

        if (state.Ai2 > 0f)
        {
            if (ctx.TargetValid &&
                targetHeading.LengthSquared() > 0.000001f)
            {
                SetPredictorHeading(ref state, targetHeading);
                heading = PredictorNormalize(state.Heading);
            }

            if (state.Ai1 ==
                Enemy.Ai003FighterNebulaPredictorFireTick)
            {
                ComputePredictorAim(in ctx, out float rawHorizontal,
                    out float verticalScreenDown);
                Vector3 originOffset =
                    heading * Enemy.Ai003FighterNebulaPredictorFanForwardPx +
                    Vector3.Down *
                        Enemy.Ai003FighterNebulaPredictorFanDownPx;
                state.NebulaPredictorShotOriginOffsetPx = originOffset;
                state.NebulaPredictorShotVelocity0Px =
                    PredictorFanVelocity(heading, 0,
                        ctx.NebulaPredictorFanRoll0);
                state.NebulaPredictorShotVelocity1Px =
                    PredictorFanVelocity(heading, 1,
                        ctx.NebulaPredictorFanRoll1);
                state.NebulaPredictorShotVelocity2Px =
                    PredictorFanVelocity(heading, 2,
                        ctx.NebulaPredictorFanRoll2);
                state.NebulaPredictorShotVelocity3Px =
                    PredictorFanVelocity(heading, 3,
                        ctx.NebulaPredictorFanRoll3);
                state.NebulaPredictorShotTriggered = true;
                state.Ai2 = PredictorDirectionCode(
                    rawHorizontal, verticalScreenDown);
            }

            if (state.VelocityPx.Y != 0f || state.Ai1 <= 0f)
            {
                state.Ai2 = 0f;
                state.Ai1 = 0f;
            }
            else
            {
                state.VelocityPx.X *=
                    Enemy.Ai003FighterNebulaPredictorAttackDecay;
                state.VelocityPx.Z *=
                    Enemy.Ai003FighterNebulaPredictorAttackDecay;
            }
        }

        if (state.Ai2 <= 0f && state.VelocityPx.Y == 0f &&
            state.Ai1 <= 0f && ctx.TargetValid &&
            !ctx.NebulaPredictorTargetHidden &&
            ctx.AttackLineOfSight)
        {
            ComputePredictorAim(in ctx, out float rawHorizontal,
                out float verticalScreenDown);
            float length = Mathf.Sqrt(rawHorizontal * rawHorizontal +
                verticalScreenDown * verticalScreenDown);
            if (length <
                Enemy.Ai003FighterNebulaPredictorAttackRangePx)
            {
                Vector3 slowed = PredictorHorizontal(state.VelocityPx) *
                    Enemy.Ai003FighterNebulaPredictorAttackSlow;
                state.VelocityPx.X = slowed.X;
                state.VelocityPx.Z = slowed.Z;
                state.Ai2 = PredictorDirectionCode(
                    rawHorizontal, verticalScreenDown);
                state.Ai1 =
                    Enemy.Ai003FighterNebulaPredictorAttackCycleTicks;
            }
        }

        if (state.Ai2 <= 0f)
        {
            heading = PredictorNormalize(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = targetHeading.LengthSquared() > 0.000001f
                    ? targetHeading
                    : Vector3.Right;
            Vector3 flatVelocity = PredictorHorizontal(state.VelocityPx);
            float along = flatVelocity.Dot(heading);
            Vector3 lateral = flatVelocity - heading * along;
            if (Mathf.Abs(along) >
                Enemy.Ai003FighterNebulaPredictorMaxSpeedPx)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= Enemy.Ai003FighterNebulaPredictorDrag;
                    lateral *= Enemy.Ai003FighterNebulaPredictorDrag;
                }
            }
            else if (along <
                Enemy.Ai003FighterNebulaPredictorMaxSpeedPx)
            {
                along = Mathf.Min(
                    Enemy.Ai003FighterNebulaPredictorMaxSpeedPx,
                    along + Enemy.Ai003FighterNebulaPredictorAccelPx);
            }
            Vector3 hv = heading * along + lateral;
            state.VelocityPx.X = hv.X;
            state.VelocityPx.Z = hv.Z;
        }

        return state;
    }

    private bool _lunarAi003PredictorActive;
    private Enemy.Ai003FighterProfile _lunarAi003PredictorProfile;
    private Enemy.Ai003FighterState _lunarAi003PredictorState;
    private float _lunarAi003PredictorAccumulator;
    private bool _lunarAi003PredictorJustHit;
    private bool _lunarAi003PredictorHasLastPos;
    private Vector3 _lunarAi003PredictorLastPos;
    private bool _lunarAi003PredictorGrounded;
    private int _lunarAi003PredictorStepUps;
    private int _lunarAi003PredictorShotsFired;
    private int _lunarAi003PredictorProjectilesFired;
    private Vector3 _lunarAi003PredictorLastShotOriginPx;
    private Vector3 _lunarAi003PredictorLastShotVelocityPx;

    public bool IsLunarAi003Predictor => _lunarAi003PredictorActive;
    public float LunarAi003PredictorAi0 => _lunarAi003PredictorState.Ai0;
    public float LunarAi003PredictorAi1 => _lunarAi003PredictorState.Ai1;
    public float LunarAi003PredictorAi2 => _lunarAi003PredictorState.Ai2;
    public float LunarAi003PredictorAi3 => _lunarAi003PredictorState.Ai3;
    public Vector3 LunarAi003PredictorVelocityPx =>
        _lunarAi003PredictorState.VelocityPx;
    public Vector3 LunarAi003PredictorHeading =>
        _lunarAi003PredictorState.Heading;
    public int LunarAi003PredictorFacingSign =>
        _lunarAi003PredictorState.FacingSign;
    public float LunarAi003PredictorMaxSpeedPx =>
        _lunarAi003PredictorProfile.BaseMaxSpeedPx;
    public bool LunarAi003PredictorDoorPushAllowed =>
        _lunarAi003PredictorProfile.DoorPushAllowed;
    public bool LunarAi003PredictorGrounded => _lunarAi003PredictorGrounded;
    public bool LunarAi003PredictorDespawnEncouraged =>
        _lunarAi003PredictorState.DespawnEncouraged;
    public int LunarAi003PredictorStepUps => _lunarAi003PredictorStepUps;
    public int LunarAi003PredictorShotsFired =>
        _lunarAi003PredictorShotsFired;
    public int LunarAi003PredictorProjectilesFired =>
        _lunarAi003PredictorProjectilesFired;
    public Vector3 LunarAi003PredictorLastShotOriginPx =>
        _lunarAi003PredictorLastShotOriginPx;
    public Vector3 LunarAi003PredictorLastShotVelocityPx =>
        _lunarAi003PredictorLastShotVelocityPx;

    private void ConfigureLunarAi003Predictor()
    {
        _lunarAi003PredictorActive = TypeId is
            "NebulaPredictor" or "NebulaSoldier" or "LunarEnemy_424";
        if (!_lunarAi003PredictorActive) return;
        _lunarAi003PredictorProfile =
            Enemy.ResolveAi003FighterProfile("NebulaPredictor");
        if (!_lunarAi003PredictorProfile.Valid)
        {
            _lunarAi003PredictorActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003PredictorKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003PredictorPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003PredictorState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003PredictorAccumulator = 0f;
        _lunarAi003PredictorJustHit = false;
        _lunarAi003PredictorHasLastPos = false;
        _lunarAi003PredictorLastPos = GlobalPosition;
        _lunarAi003PredictorGrounded = true;
        _lunarAi003PredictorStepUps = 0;
        _lunarAi003PredictorShotsFired = 0;
        _lunarAi003PredictorProjectilesFired = 0;
        _lunarAi003PredictorLastShotOriginPx = Vector3.Zero;
        _lunarAi003PredictorLastShotVelocityPx = Vector3.Zero;
    }

    private void SyncLunarAi003PredictorKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003PredictorKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003PredictorPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    /// <summary>Target selection used by Projectile 573 while the owner lives.</summary>
    public Player? ResolveLunarAi003PredictorPlayerForProjectile() =>
        ResolveLunarAi003PredictorPlayer();

    private float LunarAi003PredictorHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.75f;
    }

    private float LunarAi003PredictorRadius()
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
        return 0.75f;
    }

    private bool ProbeLunarAi003PredictorGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003PredictorHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003PredictorTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003PredictorHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003PredictorWorldCanHit(Player target)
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

    private void ProbeLunarAi003PredictorAhead(Vector3 heading,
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

        float halfHeight = LunarAi003PredictorHalfHeight();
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

    private bool TryTickLunarAi003Predictor(float dt)
    {
        if (!_lunarAi003PredictorActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003PredictorPlayer();
        if (target == null) return true;
        _lunarAi003PredictorAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003PredictorAccumulator);
        if (steps <= 0) return true;
        _lunarAi003PredictorAccumulator -= steps;
        bool justHit = _lunarAi003PredictorJustHit;
        _lunarAi003PredictorJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003PredictorTickRuntime(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003PredictorTickRuntime(Player target,
        bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003PredictorKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003PredictorGrounded();
        float halfHeight = LunarAi003PredictorHalfHeight();
        float radius = LunarAi003PredictorRadius();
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
            targetHeading = PredictorNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
            toTargetCenterPx = delta / Enemy.Ai003FighterPixel;
            targetVelocityPx = target.Velocity /
                (Enemy.Ai003FighterPixel * 60f);
            centerLineOfSight = LunarAi003PredictorWorldCanHit(target);
            if (targetValid)
            {
                bool usingItem = target.IsSwingingForSync ||
                    !target.ItemTimeIsZero;
                targetHidden = target.Stealth <= 0.0001f && !usingItem;
            }
        }

        bool moved = _lunarAi003PredictorHasLastPos &&
            PredictorHorizontal(GlobalPosition - _lunarAi003PredictorLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003PredictorLastPos = GlobalPosition;
        _lunarAi003PredictorHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003PredictorTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003PredictorProfile.DayDiscouragedImmune;

        Vector3 heading = PredictorNormalize(_lunarAi003PredictorState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003PredictorState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003PredictorAhead(probeHeading, radius,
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

        Vector2 aimJitter = new(
            (float)GD.RandRange(
                -(int)Enemy.Ai003FighterNebulaPredictorAttackJitterPx,
                (int)Enemy.Ai003FighterNebulaPredictorAttackJitterPx),
            (float)GD.RandRange(
                -(int)Enemy.Ai003FighterNebulaPredictorAttackJitterPx,
                (int)Enemy.Ai003FighterNebulaPredictorAttackJitterPx));
        float fanRoll0 = (float)GD.RandRange(0, 2);
        float fanRoll1 = (float)GD.RandRange(0, 2);
        float fanRoll2 = (float)GD.RandRange(0, 2);
        float fanRoll3 = (float)GD.RandRange(0, 2);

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
            AttackLineOfSight = centerLineOfSight,
            ToTargetCenterPx = toTargetCenterPx,
            TargetVelocityPx = targetVelocityPx,
            NebulaPredictorAimJitterPx = aimJitter,
            NebulaPredictorFanRoll0 = fanRoll0,
            NebulaPredictorFanRoll1 = fanRoll1,
            NebulaPredictorFanRoll2 = fanRoll2,
            NebulaPredictorFanRoll3 = fanRoll3,
            NebulaPredictorTargetHidden = targetHidden,
        };

        _lunarAi003PredictorGrounded = onFloor;
        _lunarAi003PredictorState = Enemy.StepAi003FighterState(
            _lunarAi003PredictorState, _lunarAi003PredictorProfile, ctx);
        if (_lunarAi003PredictorState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003PredictorState.NebulaPredictorShotTriggered)
        {
            SpawnLunarAi003PredictorVolley(
                _lunarAi003PredictorState.NebulaPredictorShotOriginOffsetPx,
                _lunarAi003PredictorState.NebulaPredictorShotVelocity0Px,
                _lunarAi003PredictorState.NebulaPredictorShotVelocity1Px,
                _lunarAi003PredictorState.NebulaPredictorShotVelocity2Px,
                _lunarAi003PredictorState.NebulaPredictorShotVelocity3Px,
                target, main);
        }

        Vector3 stateHeading = PredictorNormalize(
            _lunarAi003PredictorState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003PredictorState(ref _lunarAi003PredictorState,
            stateHeading, radius, onFloor, stepPossible);
    }

    private void MoveLunarAi003PredictorState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = PredictorNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = PredictorHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003PredictorStepUps++;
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
                Vector3 normalHorizontal = PredictorHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = PredictorHorizontal(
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

    private void SpawnLunarAi003PredictorVolley(
        Vector3 originOffsetPx, Vector3 velocity0Px, Vector3 velocity1Px,
        Vector3 velocity2Px, Vector3 velocity3Px, Player target, Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        int damage = ResolveLunarAi003PredictorShotDamage(
            main?.WorldDifficulty);
        Vector3 origin = GlobalPosition +
            originOffsetPx * Enemy.Ai003FighterPixel;
        Color color = new(0.78f, 0.35f, 1f);
        SpawnLunarAi003PredictorBolt(spawner, origin, velocity0Px, damage,
            target, color);
        SpawnLunarAi003PredictorBolt(spawner, origin, velocity1Px, damage,
            target, color);
        SpawnLunarAi003PredictorBolt(spawner, origin, velocity2Px, damage,
            target, color);
        SpawnLunarAi003PredictorBolt(spawner, origin, velocity3Px, damage,
            target, color);
        _lunarAi003PredictorShotsFired++;
        _lunarAi003PredictorProjectilesFired += 4;
        _lunarAi003PredictorLastShotOriginPx = originOffsetPx;
        _lunarAi003PredictorLastShotVelocityPx = velocity0Px;
    }

    private void SpawnLunarAi003PredictorBolt(
        spawning.SpawnManager spawner, Vector3 origin,
        Vector3 velocityPerTickPx, int damage, Player target, Color color)
    {
        Vector3 worldVelocity =
            LunarAi003PredictorProjectileWorldVelocity(velocityPerTickPx);
        var projectile = spawner.SpawnHostileProjectile(
            origin,
            worldVelocity,
            color,
            damage,
            LunarAi003PredictorProjectileRadius,
            LunarAi003PredictorProjectileLifeSeconds,
            target,
            LunarAi003PredictorProjectileSprite,
            1,
            LunarAi003PredictorProjectilePixelSize,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
        projectile.ConfigureVanillaProjectile573(this);
    }

    public void ResetLunarAi003PredictorStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003PredictorPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003PredictorState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003PredictorAccumulator = 0f;
        _lunarAi003PredictorJustHit = false;
        _lunarAi003PredictorHasLastPos = false;
        _lunarAi003PredictorLastPos = GlobalPosition;
        _lunarAi003PredictorGrounded = true;
        _lunarAi003PredictorStepUps = 0;
        _lunarAi003PredictorShotsFired = 0;
        _lunarAi003PredictorProjectilesFired = 0;
        _lunarAi003PredictorLastShotOriginPx = Vector3.Zero;
        _lunarAi003PredictorLastShotVelocityPx = Vector3.Zero;
    }

    public void SetLunarAi003PredictorStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003PredictorStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003PredictorStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003PredictorState.Ai0 = ai0;
        _lunarAi003PredictorState.Ai1 = ai1;
        _lunarAi003PredictorState.Ai2 = ai2;
        _lunarAi003PredictorState.Ai3 = ai3;
        _lunarAi003PredictorState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003PredictorState.Heading = h.Normalized();
                _lunarAi003PredictorState.FacingSign =
                    _lunarAi003PredictorState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003PredictorForTest(int ticks)
    {
        if (!_lunarAi003PredictorActive || IsDead) return;
        var target = ResolveLunarAi003PredictorPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003PredictorJustHit;
            _lunarAi003PredictorJustHit = false;
            StepLunarAi003PredictorTickRuntime(target, justHit);
        }
    }
}
