using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 StardustStargazer / Stargazer 411 runtime
/// (SetDefaults 12662-12672; flag8/flag10 48338-48380; ranged block
/// 49828-50418 with Projectile 537 at 50151/50248; movement 50379-50385;
/// day-discouraged window 50825; busy action 50854; frame 59318-59351;
/// DoDeathEvents 66132; HitEffect 69872). Projectile 537 AI_084 lives in
/// BossHazardProjectile.Projectile537.cs.
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003StargazerNpcId = 411;
    public const float LunarAi003StargazerBaseKnockbackResist = 0.4f;
    public const int LunarAi003StargazerProjectileId = 537;
    public const float LunarAi003StargazerProjectilePixelSize = 0.03125f;
    public const float LunarAi003StargazerProjectileLifeSeconds = 4f;
    public const int LunarAi003StargazerShotDamageNormal = 60;
    public const int LunarAi003StargazerShotDamageExpert = 45;
    public const string LunarAi003StargazerProjectileSprite = "Projectile_537";

    public static float ResolveLunarAi003StargazerKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003StargazerBaseKnockbackResist * difficultyMult;
    }

    /// <summary>
    /// Vanilla GetAttackDamage_ForProjectiles(60,45) followed by
    /// HostileProjectileDamageMultiplier: Journey .5, Classic 1, Expert 2,
    /// Master/Legendary 3.
    /// </summary>
    public static int ResolveLunarAi003StargazerShotDamage(string? difficulty)
    {
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        int preShot = expertTier
            ? LunarAi003StargazerShotDamageExpert
            : LunarAi003StargazerShotDamageNormal;
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(preShot * multiplier));
    }

    /// <summary>Vanilla Projectile 537 has extraUpdates=0.</summary>
    public static Vector3 LunarAi003StargazerProjectileWorldVelocity(
        Vector3 velocityPerTickPx) =>
        velocityPerTickPx * (Enemy.Ai003FighterPixel * 60f);

    private static Vector3 StargazerHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 StargazerNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static void SetStargazerHeading(
        ref Enemy.Ai003FighterState state, Vector3 targetHeading)
    {
        Vector3 normalized = StargazerNormalize(targetHeading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    /// <summary>Vanilla num168/num166 ai[2] direction code (NPC.cs 50265-50279).</summary>
    private static float StargazerDirectionCode(float horizontal,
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
    /// Vanilla 411 aim calculation (NPC.cs 50016-50091 / 50305-50353):
    /// horizontal distance toward target + 10% vertical lead + +-40
    /// screen-space jitter; projectile speed is normalized to 1 px/tick.
    /// </summary>
    private static void ComputeStargazerAim(
        in Enemy.Ai003FighterContext ctx, out float rawHorizontal,
        out float verticalScreenDown)
    {
        Vector3 toTarget = ctx.ToTargetCenterPx;
        float flatLength = StargazerHorizontal(toTarget).Length();
        float lead = Mathf.Abs(flatLength) *
            Enemy.Ai003FighterStargazerAttackLead;
        rawHorizontal = flatLength + ctx.StargazerAimJitterPx.X;
        verticalScreenDown = -toTarget.Y - lead +
            ctx.StargazerAimJitterPx.Y;
    }

    private static Vector3 StargazerShotVelocity(Vector3 heading,
        float rawHorizontal, float verticalScreenDown)
    {
        float length = Mathf.Sqrt(rawHorizontal * rawHorizontal +
            verticalScreenDown * verticalScreenDown);
        if (length <= 0.000001f)
            return Vector3.Up; // AI_084 fallback: -screen UnitY
        float vx = rawHorizontal / length *
            Enemy.Ai003FighterStargazerShotSpeedPx;
        float vyScreen = verticalScreenDown / length *
            Enemy.Ai003FighterStargazerShotSpeedPx;
        return heading * vx + Vector3.Up * (-vyScreen);
    }

    /// <summary>
    /// Vanilla NotDiscouraged special case for 411
    /// (DespawnEncouragement_AIStyle3_Fighters_NotDiscouraged at NPC.cs
    /// 50825): normally day-immune, but discouraged on the surface during
    /// daytime while 90 <= ai1 < 180.
    /// </summary>
    public static bool ShouldLunarAi003StargazerDayDiscouraged(
        bool dayAboveSurface, bool graveyard, bool eclipse, float ai1) =>
        dayAboveSurface && !graveyard && !eclipse &&
        ai1 >= Enemy.Ai003FighterStargazerDayDiscourageStartTicks &&
        ai1 < Enemy.Ai003FighterStargazerDayDiscourageEndTicks;

    /// <summary>
    /// Pure vanilla 411 AI_003 ranged block (NPC.cs 49828-50418):
    /// flag17=true num160=120 num161=120 num162=330 num164=220 num165=1.
    /// Ordering: flag19 capture, ai1 decrement, justHit cooldown, active
    /// attack TargetClosest/fire Projectile 537 at ai1==220/airborne or
    /// timeout cleanup/window x.9 decay, grounded visible trigger, then
    /// 2/.5/.8 movement while ai2<=0 or ai1 outside [120,240).
    /// </summary>
    public static Enemy.Ai003FighterState StepLunarAi003StargazerTick(
        Enemy.Ai003FighterState state,
        in Enemy.Ai003FighterContext ctx, bool justHit)
    {
        state.StargazerShotTriggered = false;
        state.StargazerShotVelocityPx = Vector3.Zero;
        state.StargazerShotOriginOffsetPx = Vector3.Zero;

        Vector3 targetHeading = StargazerNormalize(ctx.TargetHeading);
        Vector3 heading = StargazerNormalize(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = heading.X < -0.0001f ? -1 : 1;

        // flag19 is captured before ai1 decrements (NPC.cs 49838-49843).
        bool flag19 = state.Ai1 >
            Enemy.Ai003FighterStargazerFireTick;
        if (state.Ai1 > 0f)
            state.Ai1 -= 1f;
        if (justHit)
        {
            state.Ai1 =
                Enemy.Ai003FighterStargazerJustHitCooldownTicks;
            state.Ai2 = 0f;
        }

        if (state.Ai2 > 0f)
        {
            if (flag19 && ctx.TargetValid &&
                targetHeading.LengthSquared() > 0.000001f)
            {
                SetStargazerHeading(ref state, targetHeading);
                heading = StargazerNormalize(state.Heading);
                if (heading.LengthSquared() < 0.000001f)
                    heading = targetHeading;
            }

            if (state.Ai1 ==
                Enemy.Ai003FighterStargazerFireTick)
            {
                ComputeStargazerAim(in ctx, out float rawHorizontal,
                    out float verticalScreenDown);
                state.StargazerShotVelocityPx = StargazerShotVelocity(
                    heading, rawHorizontal, verticalScreenDown);
                state.StargazerShotOriginOffsetPx = Vector3.Zero;
                state.StargazerShotTriggered = true;
                state.Ai2 = StargazerDirectionCode(
                    rawHorizontal, verticalScreenDown);
            }

            if (state.VelocityPx.Y != 0f || state.Ai1 <= 0f)
            {
                state.Ai2 = 0f;
                state.Ai1 = 0f;
            }
            else if (state.Ai1 >=
                    Enemy.Ai003FighterStargazerAttackWindowStartTicks &&
                state.Ai1 <
                    Enemy.Ai003FighterStargazerAttackWindowEndTicks)
            {
                state.VelocityPx.X *=
                    Enemy.Ai003FighterStargazerAttackDecay;
                state.VelocityPx.Z *=
                    Enemy.Ai003FighterStargazerAttackDecay;
            }
        }

        if (state.Ai2 <= 0f && state.VelocityPx.Y == 0f &&
            state.Ai1 <= 0f && ctx.TargetValid &&
            !ctx.StargazerTargetHidden &&
            ctx.AttackLineOfSight)
        {
            ComputeStargazerAim(in ctx, out float rawHorizontal,
                out float verticalScreenDown);
            float length = Mathf.Sqrt(rawHorizontal * rawHorizontal +
                verticalScreenDown * verticalScreenDown);
            if (length <
                Enemy.Ai003FighterStargazerAttackRangePx)
            {
                Vector3 slowed = StargazerHorizontal(state.VelocityPx) *
                    Enemy.Ai003FighterStargazerAttackSlow;
                state.VelocityPx.X = slowed.X;
                state.VelocityPx.Z = slowed.Z;
                state.Ai2 = StargazerDirectionCode(
                    rawHorizontal, verticalScreenDown);
                state.Ai1 =
                    Enemy.Ai003FighterStargazerAttackCycleTicks;
            }
        }

        bool movementActive = state.Ai2 <= 0f ||
            state.Ai1 <
                Enemy.Ai003FighterStargazerAttackWindowStartTicks ||
            state.Ai1 >=
                Enemy.Ai003FighterStargazerAttackWindowEndTicks;
        if (movementActive)
        {
            heading = StargazerNormalize(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = targetHeading.LengthSquared() > 0.000001f
                    ? targetHeading
                    : Vector3.Right;
            Vector3 flatVelocity = StargazerHorizontal(state.VelocityPx);
            float along = flatVelocity.Dot(heading);
            Vector3 lateral = flatVelocity - heading * along;
            if (Mathf.Abs(along) >
                Enemy.Ai003FighterStargazerMaxSpeedPx)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= Enemy.Ai003FighterStargazerDrag;
                    lateral *= Enemy.Ai003FighterStargazerDrag;
                }
            }
            else if (along <
                Enemy.Ai003FighterStargazerMaxSpeedPx)
            {
                along = Mathf.Min(
                    Enemy.Ai003FighterStargazerMaxSpeedPx,
                    along + Enemy.Ai003FighterStargazerAccelPx);
            }
            Vector3 hv = heading * along + lateral;
            state.VelocityPx.X = hv.X;
            state.VelocityPx.Z = hv.Z;
        }

        return state;
    }

    private bool _lunarAi003StargazerActive;
    private Enemy.Ai003FighterProfile _lunarAi003StargazerProfile;
    private Enemy.Ai003FighterState _lunarAi003StargazerState;
    private float _lunarAi003StargazerAccumulator;
    private bool _lunarAi003StargazerJustHit;
    private bool _lunarAi003StargazerHasLastPos;
    private Vector3 _lunarAi003StargazerLastPos;
    private bool _lunarAi003StargazerGrounded;
    private int _lunarAi003StargazerStepUps;
    private int _lunarAi003StargazerShotsFired;
    private int _lunarAi003StargazerProjectilesFired;
    private Vector3 _lunarAi003StargazerLastShotOriginOffsetPx;
    private Vector3 _lunarAi003StargazerLastShotVelocityPx;

    public bool IsLunarAi003Stargazer => _lunarAi003StargazerActive;
    public float LunarAi003StargazerAi0 => _lunarAi003StargazerState.Ai0;
    public float LunarAi003StargazerAi1 => _lunarAi003StargazerState.Ai1;
    public float LunarAi003StargazerAi2 => _lunarAi003StargazerState.Ai2;
    public float LunarAi003StargazerAi3 => _lunarAi003StargazerState.Ai3;
    public Vector3 LunarAi003StargazerVelocityPx =>
        _lunarAi003StargazerState.VelocityPx;
    public Vector3 LunarAi003StargazerHeading =>
        _lunarAi003StargazerState.Heading;
    public int LunarAi003StargazerFacingSign =>
        _lunarAi003StargazerState.FacingSign;
    public float LunarAi003StargazerMaxSpeedPx =>
        _lunarAi003StargazerProfile.BaseMaxSpeedPx;
    public bool LunarAi003StargazerDoorPushAllowed =>
        _lunarAi003StargazerProfile.DoorPushAllowed;
    public bool LunarAi003StargazerGrounded =>
        _lunarAi003StargazerGrounded;
    public bool LunarAi003StargazerDespawnEncouraged =>
        _lunarAi003StargazerState.DespawnEncouraged;
    public int LunarAi003StargazerStepUps =>
        _lunarAi003StargazerStepUps;
    public int LunarAi003StargazerShotsFired =>
        _lunarAi003StargazerShotsFired;
    public int LunarAi003StargazerProjectilesFired =>
        _lunarAi003StargazerProjectilesFired;
    public Vector3 LunarAi003StargazerLastShotOriginOffsetPx =>
        _lunarAi003StargazerLastShotOriginOffsetPx;
    public Vector3 LunarAi003StargazerLastShotVelocityPx =>
        _lunarAi003StargazerLastShotVelocityPx;

    private void ConfigureLunarAi003Stargazer()
    {
        _lunarAi003StargazerActive = TypeId is
            "StardustStargazer" or "Stargazer" or "StardustSoldier" or
            "LunarEnemy_411";
        if (!_lunarAi003StargazerActive) return;
        _lunarAi003StargazerProfile =
            Enemy.ResolveAi003FighterProfile("StardustStargazer");
        if (!_lunarAi003StargazerProfile.Valid)
        {
            _lunarAi003StargazerActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003StargazerKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003StargazerPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003StargazerState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003StargazerAccumulator = 0f;
        _lunarAi003StargazerJustHit = false;
        _lunarAi003StargazerHasLastPos = false;
        _lunarAi003StargazerLastPos = GlobalPosition;
        _lunarAi003StargazerGrounded = true;
        _lunarAi003StargazerStepUps = 0;
        _lunarAi003StargazerShotsFired = 0;
        _lunarAi003StargazerProjectilesFired = 0;
        _lunarAi003StargazerLastShotOriginOffsetPx = Vector3.Zero;
        _lunarAi003StargazerLastShotVelocityPx = Vector3.Zero;
    }

    private void SyncLunarAi003StargazerKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003StargazerKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003StargazerPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003StargazerHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.75f;
    }

    private float LunarAi003StargazerRadius()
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

    private bool ProbeLunarAi003StargazerGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003StargazerHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003StargazerTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up *
                LunarAi003StargazerHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003StargazerWorldCanHit(Player target)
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

    private void ProbeLunarAi003StargazerAhead(Vector3 heading,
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

        float halfHeight = LunarAi003StargazerHalfHeight();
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

    private bool TryTickLunarAi003Stargazer(float dt)
    {
        if (!_lunarAi003StargazerActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003StargazerPlayer();
        if (target == null) return true;
        _lunarAi003StargazerAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003StargazerAccumulator);
        if (steps <= 0) return true;
        _lunarAi003StargazerAccumulator -= steps;
        bool justHit = _lunarAi003StargazerJustHit;
        _lunarAi003StargazerJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003StargazerTickRuntime(target,
                justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003StargazerTickRuntime(Player target,
        bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003StargazerKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003StargazerGrounded();
        float halfHeight = LunarAi003StargazerHalfHeight();
        float radius = LunarAi003StargazerRadius();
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
            targetHeading = StargazerNormalize(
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
            centerLineOfSight = LunarAi003StargazerWorldCanHit(target);
            if (targetValid)
            {
                bool usingItem = target.IsSwingingForSync ||
                    !target.ItemTimeIsZero;
                targetHidden = target.Stealth <= 0.0001f && !usingItem;
            }
        }

        bool moved = _lunarAi003StargazerHasLastPos &&
            StargazerHorizontal(GlobalPosition -
                _lunarAi003StargazerLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003StargazerLastPos = GlobalPosition;
        _lunarAi003StargazerHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003StargazerTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = ShouldLunarAi003StargazerDayDiscouraged(
            dayAboveSurface, graveyard, eclipse,
            _lunarAi003StargazerState.Ai1);

        Vector3 heading = StargazerNormalize(
            _lunarAi003StargazerState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003StargazerState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003StargazerAhead(probeHeading, radius,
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
                -(int)Enemy.Ai003FighterStargazerAttackJitterPx,
                (int)Enemy.Ai003FighterStargazerAttackJitterPx),
            (float)GD.RandRange(
                -(int)Enemy.Ai003FighterStargazerAttackJitterPx,
                (int)Enemy.Ai003FighterStargazerAttackJitterPx));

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
            StargazerAimJitterPx = aimJitter,
            StargazerTargetHidden = targetHidden,
        };

        _lunarAi003StargazerGrounded = onFloor;
        _lunarAi003StargazerState = Enemy.StepAi003FighterState(
            _lunarAi003StargazerState,
            _lunarAi003StargazerProfile, ctx);
        if (_lunarAi003StargazerState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003StargazerState.StargazerShotTriggered)
        {
            SpawnLunarAi003StargazerBeam(
                _lunarAi003StargazerState.StargazerShotOriginOffsetPx,
                _lunarAi003StargazerState.StargazerShotVelocityPx,
                target, main);
        }

        Vector3 stateHeading = StargazerNormalize(
            _lunarAi003StargazerState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003StargazerState(
            ref _lunarAi003StargazerState, stateHeading, radius,
            onFloor, stepPossible);
    }

    private void SpawnLunarAi003StargazerBeam(
        Vector3 originOffsetPx, Vector3 velocityPerTickPx, Player target,
        Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        int damage = ResolveLunarAi003StargazerShotDamage(
            main?.WorldDifficulty);
        Vector3 origin = GlobalPosition +
            originOffsetPx * Enemy.Ai003FighterPixel;
        Vector3 worldVelocity =
            LunarAi003StargazerProjectileWorldVelocity(velocityPerTickPx);
        Color color = new(0.55f, 0.9f, 1f);
        var projectile = spawner.SpawnHostileProjectile(
            origin,
            worldVelocity,
            color,
            damage,
            0.35f,
            LunarAi003StargazerProjectileLifeSeconds,
            target,
            LunarAi003StargazerProjectileSprite,
            1,
            LunarAi003StargazerProjectilePixelSize,
            8f,
            true,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
        projectile.ConfigureVanillaProjectile537(this);
        _lunarAi003StargazerShotsFired++;
        _lunarAi003StargazerProjectilesFired++;
        _lunarAi003StargazerLastShotOriginOffsetPx = originOffsetPx;
        _lunarAi003StargazerLastShotVelocityPx = velocityPerTickPx;
    }

    private void MoveLunarAi003StargazerState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = StargazerNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = StargazerHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003StargazerStepUps++;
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
                Vector3 normalHorizontal = StargazerHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = StargazerHorizontal(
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

    public void ResetLunarAi003StargazerStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003StargazerPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003StargazerState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003StargazerAccumulator = 0f;
        _lunarAi003StargazerJustHit = false;
        _lunarAi003StargazerHasLastPos = false;
        _lunarAi003StargazerLastPos = GlobalPosition;
        _lunarAi003StargazerGrounded = true;
        _lunarAi003StargazerStepUps = 0;
        _lunarAi003StargazerShotsFired = 0;
        _lunarAi003StargazerProjectilesFired = 0;
        _lunarAi003StargazerLastShotOriginOffsetPx = Vector3.Zero;
        _lunarAi003StargazerLastShotVelocityPx = Vector3.Zero;
    }

    public void SetLunarAi003StargazerStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003StargazerStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003StargazerStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003StargazerState.Ai0 = ai0;
        _lunarAi003StargazerState.Ai1 = ai1;
        _lunarAi003StargazerState.Ai2 = ai2;
        _lunarAi003StargazerState.Ai3 = ai3;
        _lunarAi003StargazerState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003StargazerState.Heading = h.Normalized();
                _lunarAi003StargazerState.FacingSign =
                    _lunarAi003StargazerState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003StargazerForTest(int ticks)
    {
        if (!_lunarAi003StargazerActive || IsDead) return;
        var target = ResolveLunarAi003StargazerPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003StargazerJustHit;
            _lunarAi003StargazerJustHit = false;
            StepLunarAi003StargazerTickRuntime(target, justHit);
        }
    }
}
