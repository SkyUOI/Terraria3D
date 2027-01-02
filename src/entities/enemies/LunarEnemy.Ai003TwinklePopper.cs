using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 TwinklePopper / Twinkle Popper 409 runtime
/// (SetDefaults 12673-12684; flag8/flag10 48338-48380; ranged block
/// 49828-50418 with child NewNPC(410) at 50256-50259; movement 50383-50385;
/// NotDiscouraged/busy action 50831/50854; frame 59352; DoDeathEvents
/// 66131; HitEffect 69742; NewNPC Bottom placement 67338-67360).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003TwinklePopperNpcId = 409;
    public const int LunarAi003TwinklePopperChildNpcId = 410;
    public const float LunarAi003TwinklePopperBaseKnockbackResist = 0.4f;
    public const float LunarAi003TwinklePopperChildHeightPx = 22f;
    public const float LunarAi003TwinklePopperChildSpawnUpPx = 11f;
    public const float LunarAi003TwinklePopperChildLaunchUpPx = 6f;

    public static float ResolveLunarAi003TwinklePopperKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003TwinklePopperBaseKnockbackResist * difficultyMult;
    }

    private static Vector3 TwinklePopperHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 TwinklePopperNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static void SetTwinklePopperHeading(
        ref Enemy.Ai003FighterState state, Vector3 targetHeading)
    {
        Vector3 normalized = TwinklePopperNormalize(targetHeading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    private static float TwinklePopperDirectionCode(float horizontal,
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
    /// Vanilla 409 aim calculation (NPC.cs 50016-50091 / 50305-50353):
    /// horizontal toward target + lead .1*|dx| + jitter, vertical screen
    /// delta with lead up + jitter; aim velocity normalized to num165=4.
    /// </summary>
    private static void ComputeTwinklePopperAim(
        in Enemy.Ai003FighterContext ctx, Vector3 heading,
        out Vector3 flatDir, out float horizontalVelocityPx,
        out float verticalScreenVelocityPx,
        out float rawHorizontal, out float verticalScreenDown)
    {
        Vector3 toTarget = ctx.ToTargetCenterPx;
        Vector3 flat = TwinklePopperHorizontal(toTarget);
        float flatLen = flat.Length();
        Vector3 normalizedHeading = TwinklePopperNormalize(heading);
        if (normalizedHeading.LengthSquared() < 0.000001f)
            normalizedHeading = Vector3.Right;
        flatDir = flatLen > 0.000001f
            ? flat / flatLen
            : normalizedHeading;
        float lead = flatLen *
            Enemy.Ai003FighterTwinklePopperAttackLead;
        rawHorizontal = flatLen + ctx.TwinklePopperAimJitterPx.X;
        verticalScreenDown = -toTarget.Y - lead +
            ctx.TwinklePopperAimJitterPx.Y;
        float len = Mathf.Sqrt(rawHorizontal * rawHorizontal +
            verticalScreenDown * verticalScreenDown);
        if (len > 0.000001f)
        {
            float scale = Enemy.Ai003FighterTwinklePopperFireSpeedPx /
                len;
            horizontalVelocityPx = rawHorizontal * scale;
            verticalScreenVelocityPx = verticalScreenDown * scale;
        }
        else
        {
            // Vanilla 0/0 would produce NaN; fall back to a straight-up
            // launch with zero aim velocity.
            horizontalVelocityPx = 0f;
            verticalScreenVelocityPx = 0f;
        }
    }

    /// <summary>
    /// Pure vanilla 409 AI_003 ranged block (NPC.cs 49828-50418) plus its
    /// 2/.5/.8 movement branch 50358-50418. Ordering: ai1 decrement,
    /// justHit cooldown, active attack child-spawn + cleanup, grounded
    /// visible trigger, then movement only while ai2<=0.
    /// </summary>
    public static Enemy.Ai003FighterState StepLunarAi003TwinklePopperTick(
        Enemy.Ai003FighterState state,
        in Enemy.Ai003FighterContext ctx, bool justHit)
    {
        state.TwinklePopperSpawnTriggered = false;
        state.TwinklePopperSpawnOffsetPx = Vector3.Zero;
        state.TwinklePopperSpawnVelocityPx = Vector3.Zero;

        Vector3 targetHeading = TwinklePopperNormalize(ctx.TargetHeading);
        Vector3 heading = TwinklePopperNormalize(state.Heading);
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
                Enemy.Ai003FighterTwinklePopperJustHitCooldownTicks;
            state.Ai2 = 0f;
        }

        if (state.Ai2 > 0f)
        {
            if (ctx.TargetValid &&
                targetHeading.LengthSquared() > 0.000001f)
            {
                SetTwinklePopperHeading(ref state, targetHeading);
                heading = TwinklePopperNormalize(state.Heading);
            }

            if (state.Ai1 ==
                Enemy.Ai003FighterTwinklePopperFireTick)
            {
                ComputeTwinklePopperAim(in ctx, heading,
                    out Vector3 flatDir,
                    out float horizontalVelocityPx,
                    out float verticalScreenVelocityPx,
                    out float rawHorizontal,
                    out float verticalScreenDown);
                state.TwinklePopperSpawnOffsetPx = Vector3.Up *
                    LunarAi003TwinklePopperChildSpawnUpPx;
                state.TwinklePopperSpawnVelocityPx =
                    flatDir * horizontalVelocityPx +
                    Vector3.Up *
                        (LunarAi003TwinklePopperChildLaunchUpPx -
                            verticalScreenVelocityPx);
                state.TwinklePopperSpawnTriggered = true;
                state.Ai2 = TwinklePopperDirectionCode(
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
                    Enemy.Ai003FighterTwinklePopperAttackDecay;
                state.VelocityPx.Z *=
                    Enemy.Ai003FighterTwinklePopperAttackDecay;
            }
        }

        if (state.Ai2 <= 0f && state.VelocityPx.Y == 0f &&
            state.Ai1 <= 0f && ctx.TargetValid &&
            !ctx.TwinklePopperTargetHidden &&
            ctx.AttackLineOfSight)
        {
            ComputeTwinklePopperAim(in ctx, heading,
                out _, out _, out _,
                out float rawHorizontal, out float verticalScreenDown);
            float length = Mathf.Sqrt(rawHorizontal * rawHorizontal +
                verticalScreenDown * verticalScreenDown);
            if (length <
                Enemy.Ai003FighterTwinklePopperAttackRangePx)
            {
                Vector3 slowed = TwinklePopperHorizontal(state.VelocityPx) *
                    Enemy.Ai003FighterTwinklePopperAttackSlow;
                state.VelocityPx.X = slowed.X;
                state.VelocityPx.Z = slowed.Z;
                state.Ai2 = TwinklePopperDirectionCode(
                    rawHorizontal, verticalScreenDown);
                state.Ai1 =
                    Enemy.Ai003FighterTwinklePopperAttackCycleTicks;
            }
        }

        if (state.Ai2 <= 0f)
        {
            heading = TwinklePopperNormalize(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = targetHeading.LengthSquared() > 0.000001f
                    ? targetHeading
                    : Vector3.Right;
            Vector3 flatVelocity = TwinklePopperHorizontal(state.VelocityPx);
            float along = flatVelocity.Dot(heading);
            Vector3 lateral = flatVelocity - heading * along;
            if (Mathf.Abs(along) >
                Enemy.Ai003FighterTwinklePopperMaxSpeedPx)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= Enemy.Ai003FighterTwinklePopperDrag;
                    lateral *= Enemy.Ai003FighterTwinklePopperDrag;
                }
            }
            else if (along <
                Enemy.Ai003FighterTwinklePopperMaxSpeedPx)
            {
                along = Mathf.Min(
                    Enemy.Ai003FighterTwinklePopperMaxSpeedPx,
                    along + Enemy.Ai003FighterTwinklePopperAccelPx);
            }
            Vector3 hv = heading * along + lateral;
            state.VelocityPx.X = hv.X;
            state.VelocityPx.Z = hv.Z;
        }

        return state;
    }

    private bool _lunarAi003TwinklePopperActive;
    private Enemy.Ai003FighterProfile _lunarAi003TwinklePopperProfile;
    private Enemy.Ai003FighterState _lunarAi003TwinklePopperState;
    private float _lunarAi003TwinklePopperAccumulator;
    private bool _lunarAi003TwinklePopperJustHit;
    private bool _lunarAi003TwinklePopperHasLastPos;
    private Vector3 _lunarAi003TwinklePopperLastPos;
    private bool _lunarAi003TwinklePopperGrounded;
    private int _lunarAi003TwinklePopperStepUps;
    private int _lunarAi003TwinklePopperSpawns;
    private Vector3 _lunarAi003TwinklePopperLastChildOffsetPx;
    private Vector3 _lunarAi003TwinklePopperLastChildVelocityPx;

    public bool IsLunarAi003TwinklePopper => _lunarAi003TwinklePopperActive;
    public float LunarAi003TwinklePopperAi0 =>
        _lunarAi003TwinklePopperState.Ai0;
    public float LunarAi003TwinklePopperAi1 =>
        _lunarAi003TwinklePopperState.Ai1;
    public float LunarAi003TwinklePopperAi2 =>
        _lunarAi003TwinklePopperState.Ai2;
    public float LunarAi003TwinklePopperAi3 =>
        _lunarAi003TwinklePopperState.Ai3;
    public Vector3 LunarAi003TwinklePopperVelocityPx =>
        _lunarAi003TwinklePopperState.VelocityPx;
    public Vector3 LunarAi003TwinklePopperHeading =>
        _lunarAi003TwinklePopperState.Heading;
    public int LunarAi003TwinklePopperFacingSign =>
        _lunarAi003TwinklePopperState.FacingSign;
    public float LunarAi003TwinklePopperMaxSpeedPx =>
        _lunarAi003TwinklePopperProfile.BaseMaxSpeedPx;
    public bool LunarAi003TwinklePopperDoorPushAllowed =>
        _lunarAi003TwinklePopperProfile.DoorPushAllowed;
    public bool LunarAi003TwinklePopperGrounded =>
        _lunarAi003TwinklePopperGrounded;
    public bool LunarAi003TwinklePopperDespawnEncouraged =>
        _lunarAi003TwinklePopperState.DespawnEncouraged;
    public int LunarAi003TwinklePopperStepUps =>
        _lunarAi003TwinklePopperStepUps;
    public int LunarAi003TwinklePopperSpawns =>
        _lunarAi003TwinklePopperSpawns;
    public Vector3 LunarAi003TwinklePopperLastChildOffsetPx =>
        _lunarAi003TwinklePopperLastChildOffsetPx;
    public Vector3 LunarAi003TwinklePopperLastChildVelocityPx =>
        _lunarAi003TwinklePopperLastChildVelocityPx;

    private void ConfigureLunarAi003TwinklePopper()
    {
        _lunarAi003TwinklePopperActive = TypeId is
            "StardustTwinklePopper" or "TwinklePopper" or
            "LunarEnemy_409";
        if (!_lunarAi003TwinklePopperActive) return;
        _lunarAi003TwinklePopperProfile =
            Enemy.ResolveAi003FighterProfile("StardustTwinklePopper");
        if (!_lunarAi003TwinklePopperProfile.Valid)
        {
            _lunarAi003TwinklePopperActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003TwinklePopperKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003TwinklePopperPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003TwinklePopperState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003TwinklePopperAccumulator = 0f;
        _lunarAi003TwinklePopperJustHit = false;
        _lunarAi003TwinklePopperHasLastPos = false;
        _lunarAi003TwinklePopperLastPos = GlobalPosition;
        _lunarAi003TwinklePopperGrounded = true;
        _lunarAi003TwinklePopperStepUps = 0;
        _lunarAi003TwinklePopperSpawns = 0;
        _lunarAi003TwinklePopperLastChildOffsetPx = Vector3.Zero;
        _lunarAi003TwinklePopperLastChildVelocityPx = Vector3.Zero;
    }

    private void SyncLunarAi003TwinklePopperKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003TwinklePopperKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003TwinklePopperPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003TwinklePopperHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.85f;
    }

    private float LunarAi003TwinklePopperRadius()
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
        return 0.85f;
    }

    private bool ProbeLunarAi003TwinklePopperGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003TwinklePopperHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003TwinklePopperTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up *
                LunarAi003TwinklePopperHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003TwinklePopperWorldCanHit(Player target)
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

    private void ProbeLunarAi003TwinklePopperAhead(Vector3 heading,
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

        float halfHeight = LunarAi003TwinklePopperHalfHeight();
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

    private bool TryTickLunarAi003TwinklePopper(float dt)
    {
        if (!_lunarAi003TwinklePopperActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003TwinklePopperPlayer();
        if (target == null) return true;
        _lunarAi003TwinklePopperAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003TwinklePopperAccumulator);
        if (steps <= 0) return true;
        _lunarAi003TwinklePopperAccumulator -= steps;
        bool justHit = _lunarAi003TwinklePopperJustHit;
        _lunarAi003TwinklePopperJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003TwinklePopperTickRuntime(target,
                justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003TwinklePopperTickRuntime(Player target,
        bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003TwinklePopperKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003TwinklePopperGrounded();
        float halfHeight = LunarAi003TwinklePopperHalfHeight();
        float radius = LunarAi003TwinklePopperRadius();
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
            targetHeading = TwinklePopperNormalize(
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
            centerLineOfSight = LunarAi003TwinklePopperWorldCanHit(target);
            if (targetValid)
            {
                bool usingItem = target.IsSwingingForSync ||
                    !target.ItemTimeIsZero;
                targetHidden = target.Stealth <= 0.0001f && !usingItem;
            }
        }

        bool moved = _lunarAi003TwinklePopperHasLastPos &&
            TwinklePopperHorizontal(GlobalPosition -
                _lunarAi003TwinklePopperLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003TwinklePopperLastPos = GlobalPosition;
        _lunarAi003TwinklePopperHasLastPos = true;

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003TwinklePopperTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003TwinklePopperProfile.DayDiscouragedImmune;

        Vector3 heading = TwinklePopperNormalize(
            _lunarAi003TwinklePopperState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003TwinklePopperState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003TwinklePopperAhead(probeHeading, radius,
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
                -(int)Enemy.Ai003FighterTwinklePopperAttackJitterPx,
                (int)Enemy.Ai003FighterTwinklePopperAttackJitterPx),
            (float)GD.RandRange(
                -(int)Enemy.Ai003FighterTwinklePopperAttackJitterPx,
                (int)Enemy.Ai003FighterTwinklePopperAttackJitterPx));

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
            TwinklePopperAimJitterPx = aimJitter,
            TwinklePopperTargetHidden = targetHidden,
        };

        _lunarAi003TwinklePopperGrounded = onFloor;
        _lunarAi003TwinklePopperState = Enemy.StepAi003FighterState(
            _lunarAi003TwinklePopperState,
            _lunarAi003TwinklePopperProfile, ctx);
        if (_lunarAi003TwinklePopperState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        if (_lunarAi003TwinklePopperState.TwinklePopperSpawnTriggered)
        {
            SpawnLunarAi003TwinklePopperChild(
                _lunarAi003TwinklePopperState.TwinklePopperSpawnOffsetPx,
                _lunarAi003TwinklePopperState.TwinklePopperSpawnVelocityPx,
                target, main);
        }

        Vector3 stateHeading = TwinklePopperNormalize(
            _lunarAi003TwinklePopperState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003TwinklePopperState(
            ref _lunarAi003TwinklePopperState, stateHeading, radius,
            onFloor, stepPossible);
    }

    private void SpawnLunarAi003TwinklePopperChild(
        Vector3 spawnOffsetPx, Vector3 velocityPx, Player target, Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        Vector3 spawnPos = GlobalPosition +
            spawnOffsetPx * Enemy.Ai003FighterPixel;
        var child = spawner.SpawnLunarEnemy("StardustTwinkle",
            spawnPos, PillarTypeId);
        if (child == null) return;
        // Vanilla NewNPC(410) runs SetDefaults then sets velocity directly
        // on the spawned NPC (NPC.cs 50257-50259). Inject the launch velocity
        // into the existing AI_026 runtime state before its first tick.
        if (child._lunarAi026Active)
        {
            child._lunarAi026State.VelocityPx = velocityPx;
            child._lunarAi026State.Heading = new Vector3(1f, 0f, 0f);
            child._lunarAi026State.Direction = 1;
            child._lunarAi026State.SpriteDirection = 1;
            child._lunarAi026LastPos = child.GlobalPosition;
            child._lunarAi026HasLastPos = false;
        }
        child.Velocity = velocityPx * (Enemy.Ai003FighterPixel * 60f);
        _lunarAi003TwinklePopperSpawns++;
        _lunarAi003TwinklePopperLastChildOffsetPx = spawnOffsetPx;
        _lunarAi003TwinklePopperLastChildVelocityPx = velocityPx;
    }

    private void MoveLunarAi003TwinklePopperState(
        ref Enemy.Ai003FighterState state, Vector3 stepHeading,
        float radius, bool onFloor, bool stepPossible)
    {
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = TwinklePopperNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = TwinklePopperHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003TwinklePopperStepUps++;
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
                Vector3 normalHorizontal = TwinklePopperHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = TwinklePopperHorizontal(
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

    public void ResetLunarAi003TwinklePopperStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003TwinklePopperPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003TwinklePopperState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003TwinklePopperAccumulator = 0f;
        _lunarAi003TwinklePopperJustHit = false;
        _lunarAi003TwinklePopperHasLastPos = false;
        _lunarAi003TwinklePopperLastPos = GlobalPosition;
        _lunarAi003TwinklePopperGrounded = true;
        _lunarAi003TwinklePopperStepUps = 0;
        _lunarAi003TwinklePopperSpawns = 0;
        _lunarAi003TwinklePopperLastChildOffsetPx = Vector3.Zero;
        _lunarAi003TwinklePopperLastChildVelocityPx = Vector3.Zero;
    }

    public void SetLunarAi003TwinklePopperStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003TwinklePopperStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003TwinklePopperStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003TwinklePopperState.Ai0 = ai0;
        _lunarAi003TwinklePopperState.Ai1 = ai1;
        _lunarAi003TwinklePopperState.Ai2 = ai2;
        _lunarAi003TwinklePopperState.Ai3 = ai3;
        _lunarAi003TwinklePopperState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003TwinklePopperState.Heading = h.Normalized();
                _lunarAi003TwinklePopperState.FacingSign =
                    _lunarAi003TwinklePopperState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003TwinklePopperForTest(int ticks)
    {
        if (!_lunarAi003TwinklePopperActive || IsDead) return;
        var target = ResolveLunarAi003TwinklePopperPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003TwinklePopperJustHit;
            _lunarAi003TwinklePopperJustHit = false;
            StepLunarAi003TwinklePopperTickRuntime(target, justHit);
        }
    }
}
