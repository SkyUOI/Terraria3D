using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 Selenian 419 runtime (runtime TypeId
/// "SolarSolenian", SetDefaults 12971-12981; type-419 pre-AI branch
/// 48033-48089; speed branch 49145-49188; NotDiscouraged case 419 at
/// 50833; speed/jump flags at 48338/48346/50548+).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003SolenianNpcId = 419;
    public const float LunarAi003SolenianBaseKnockbackResist = 0.4f;
    public const float LunarAi003SolenianWindupTicks = 6f;
    public const float LunarAi003SolenianExtraGravityDelayTicks = 10f;
    public const float LunarAi003SolenianDashSpeedPx = 16f;
    public const float LunarAi003SolenianDashCooldownTicks = 60f;
    public const float LunarAi003SolenianAimAboveTopPx = 30f;
    public const float LunarAi003SolenianWindupDecay = 0.9f;
    public const float LunarAi003SolenianExtraGravityPx = 0.15f;
    public const float LunarAi003SolenianDashMaxFallPx = 24f;
    public const float LunarAi003SolenianReflectDamageMultiplier = 3f;

    public struct LunarAi003SolenianPreContext
    {
        public bool TargetAvailable;
        public Vector3 ToTargetCenterPx;
        public Vector3 ToAimPointPx;
        public bool TargetCenterLineOfSight;
        public bool JustHit;
        public bool OnFloor;
    }

    public struct LunarAi003SolenianPreResult
    {
        public Enemy.Ai003FighterState State;
        public bool ShortCircuit;
        public bool ReflectsProjectiles;
        public float TakenDamageMultiplier;
        public bool DashTriggered;
        public bool DashLaunched;
        public bool DashStoppedOnLanding;
        public bool DashStoppedByJustHit;
    }

    /// <summary>
    /// Vanilla AI_003 type-419 pre-AI block (NPC.cs 48033-48089). Returns the
    /// updated state plus whether the vanilla AI method returned early
    /// (skipping the generic target/speed/jump/step-up code) and the
    /// reflectsProjectiles/takenDamageMultiplier flags for this tick.
    /// UpdateNPC still applies gravity and collision after an early return;
    /// those post-AI gravity steps are folded in here.
    /// </summary>
    public static LunarAi003SolenianPreResult StepLunarAi003SolenianPreAi(
        Enemy.Ai003FighterState state, in LunarAi003SolenianPreContext ctx)
    {
        var result = new LunarAi003SolenianPreResult
        {
            State = state,
            ReflectsProjectiles = false,
            TakenDamageMultiplier = 1f,
        };
        Enemy.Ai003FighterState s = state;

        if (s.Ai2 > 0f)
            s.Ai2 -= 1f;

        if (s.Ai2 > 0f)
        {
            result.State = s;
            return result;
        }

        if (s.Ai2 == 0f)
        {
            if (ctx.TargetAvailable && ctx.TargetCenterLineOfSight)
            {
                Vector3 horizontal = LunarAi003SolenianHorizontal(
                    ctx.ToTargetCenterPx);
                float lengthSq = horizontal.LengthSquared();
                if (lengthSq > 0.000001f)
                {
                    Vector3 targetDirection = horizontal / Mathf.Sqrt(lengthSq);
                    Vector3 heading = LunarAi003SolenianNormalize(s.Heading);
                    if (heading.LengthSquared() < 0.000001f)
                        heading = Vector3.Right;
                    if (heading.Dot(targetDirection) > 0.0001f)
                    {
                        s.Ai2 = -1f;
                        SetLunarAi003SolenianHeadingTowardTarget(
                            ref s, tangential: targetDirection);
                        result.DashTriggered = true;
                    }
                }
            }
            result.State = s;
            return result;
        }

        if (s.Ai2 < 0f && s.Ai2 > -LunarAi003SolenianWindupTicks)
        {
            s.Ai2 -= 1f;
            s.VelocityPx.X *= LunarAi003SolenianWindupDecay;
            s.VelocityPx.Z *= LunarAi003SolenianWindupDecay;
            result.ShortCircuit = true;
            s = ApplyLunarAi003SolenianWindupGravity(s, ctx.OnFloor);
            result.State = s;
            return result;
        }

        if (s.Ai2 == -LunarAi003SolenianWindupTicks)
        {
            s.Ai2 -= 1f;
            if (ctx.TargetAvailable)
            {
                Vector3 horizontal = LunarAi003SolenianHorizontal(
                    ctx.ToTargetCenterPx);
                if (horizontal.LengthSquared() > 0.000001f)
                    SetLunarAi003SolenianHeadingTowardTarget(
                        ref s, tangential: horizontal.Normalized());
            }
            Vector3 direction = LunarAi003SolenianNormalize3(ctx.ToAimPointPx);
            if (direction.LengthSquared() < 0.000001f)
            {
                float fallbackX = s.FacingSign < 0 ? -1f : 1f;
                direction = LunarAi003SolenianNormalize3(
                    new Vector3(fallbackX, 1f, 0f));
            }
            s.VelocityPx = direction * LunarAi003SolenianDashSpeedPx;
            result.DashLaunched = true;
            result.ShortCircuit = true;
            s = ApplyLunarAi003SolenianLaunchGravity(s);
            result.State = s;
            return result;
        }

        if (s.Ai2 < -LunarAi003SolenianWindupTicks)
        {
            s.Ai2 -= 1f;
            if (s.VelocityPx.Y == 0f)
            {
                s.Ai2 = LunarAi003SolenianDashCooldownTicks;
                result.DashStoppedOnLanding = true;
            }
            else if (s.Ai2 < -(LunarAi003SolenianWindupTicks +
                LunarAi003SolenianExtraGravityDelayTicks))
            {
                s.VelocityPx.Y -= LunarAi003SolenianExtraGravityPx;
                if (s.VelocityPx.Y < -LunarAi003SolenianDashMaxFallPx)
                    s.VelocityPx.Y = -LunarAi003SolenianDashMaxFallPx;
            }

            result.ReflectsProjectiles = true;
            result.TakenDamageMultiplier =
                LunarAi003SolenianReflectDamageMultiplier;
            if (ctx.JustHit)
            {
                s.Ai2 = LunarAi003SolenianDashCooldownTicks;
                result.DashStoppedByJustHit = true;
            }
            result.ShortCircuit = true;
            s = ApplyLunarAi003SolenianDashGravity(s, ctx.OnFloor);
            result.State = s;
            return result;
        }

        result.State = s;
        return result;
    }

    private static void SetLunarAi003SolenianHeadingTowardTarget(
        ref Enemy.Ai003FighterState state, Vector3 tangential)
    {
        Vector3 normalized = LunarAi003SolenianNormalize(tangential);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    private static Enemy.Ai003FighterState ApplyLunarAi003SolenianWindupGravity(
        Enemy.Ai003FighterState state, bool onFloor)
    {
        if (onFloor && state.VelocityPx.Y <= 0f)
        {
            state.VelocityPx.Y = 0f;
        }
        else
        {
            state.VelocityPx.Y -= Enemy.Ai003FighterGravityPx;
            if (state.VelocityPx.Y < -Enemy.Ai003FighterMaxFallPx)
                state.VelocityPx.Y = -Enemy.Ai003FighterMaxFallPx;
        }
        return state;
    }

    private static Enemy.Ai003FighterState ApplyLunarAi003SolenianLaunchGravity(
        Enemy.Ai003FighterState state)
    {
        state.VelocityPx.Y -= Enemy.Ai003FighterGravityPx;
        if (state.VelocityPx.Y < -Enemy.Ai003FighterMaxFallPx)
            state.VelocityPx.Y = -Enemy.Ai003FighterMaxFallPx;
        return state;
    }

    private static Enemy.Ai003FighterState ApplyLunarAi003SolenianDashGravity(
        Enemy.Ai003FighterState state, bool onFloor)
    {
        // Landing (velocity.Y == 0) resets the cooldown inside the branch;
        // like the windup ticks, post-AI gravity keeps grounded bodies at 0.
        if (onFloor && state.VelocityPx.Y <= 0f)
        {
            state.VelocityPx.Y = 0f;
        }
        else
        {
            state.VelocityPx.Y -= Enemy.Ai003FighterGravityPx;
            if (state.VelocityPx.Y < -Enemy.Ai003FighterMaxFallPx)
                state.VelocityPx.Y = -Enemy.Ai003FighterMaxFallPx;
        }
        return state;
    }

    public static float ResolveLunarAi003SolenianKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003SolenianBaseKnockbackResist * difficultyMult;
    }

    private bool _lunarAi003SolenianActive;
    private Enemy.Ai003FighterProfile _lunarAi003SolenianProfile;
    private Enemy.Ai003FighterState _lunarAi003SolenianState;
    private float _lunarAi003SolenianAccumulator;
    private bool _lunarAi003SolenianJustHit;
    private bool _lunarAi003SolenianHasLastPos;
    private Vector3 _lunarAi003SolenianLastPos;
    private bool _lunarAi003SolenianGrounded;
    private int _lunarAi003SolenianStepUps;
    private bool _lunarAi003SolenianReflectsProjectiles;
    private float _lunarAi003SolenianTakenDamageMultiplier = 1f;
    private int _lunarAi003SolenianDashTriggers;
    private int _lunarAi003SolenianDashLaunches;
    private int _lunarAi003SolenianDashLandingStops;
    private int _lunarAi003SolenianDashJustHitStops;

    public override float DamageTakenMultiplier =>
        _lunarAi006CrawltipedeSegmentActive &&
            _lunarAi006CrawltipedeIsTail
            ? LunarAi006CrawltipedeTailTakenDamageMultiplier
            : _lunarAi003SolenianActive
                ? _lunarAi003SolenianTakenDamageMultiplier
                : 1f;

    public bool IsLunarAi003Solenian => _lunarAi003SolenianActive;
    public float LunarAi003SolenianAi0 => _lunarAi003SolenianState.Ai0;
    public float LunarAi003SolenianAi1 => _lunarAi003SolenianState.Ai1;
    public float LunarAi003SolenianAi2 => _lunarAi003SolenianState.Ai2;
    public float LunarAi003SolenianAi3 => _lunarAi003SolenianState.Ai3;
    public Vector3 LunarAi003SolenianVelocityPx =>
        _lunarAi003SolenianState.VelocityPx;
    public Vector3 LunarAi003SolenianHeading =>
        _lunarAi003SolenianState.Heading;
    public int LunarAi003SolenianFacingSign =>
        _lunarAi003SolenianState.FacingSign;
    public float LunarAi003SolenianMaxSpeedPx =>
        _lunarAi003SolenianProfile.BaseMaxSpeedPx;
    public bool LunarAi003SolenianDoorPushAllowed =>
        _lunarAi003SolenianProfile.DoorPushAllowed;
    public bool LunarAi003SolenianGrounded => _lunarAi003SolenianGrounded;
    public bool LunarAi003SolenianDespawnEncouraged =>
        _lunarAi003SolenianState.DespawnEncouraged;
    public bool LunarAi003SolenianReflectsProjectiles =>
        _lunarAi003SolenianReflectsProjectiles;
    public float LunarAi003SolenianTakenDamageMultiplier =>
        _lunarAi003SolenianTakenDamageMultiplier;
    public int LunarAi003SolenianStepUps => _lunarAi003SolenianStepUps;
    public int LunarAi003SolenianDashTriggers =>
        _lunarAi003SolenianDashTriggers;
    public int LunarAi003SolenianDashLaunches =>
        _lunarAi003SolenianDashLaunches;
    public int LunarAi003SolenianDashLandingStops =>
        _lunarAi003SolenianDashLandingStops;
    public int LunarAi003SolenianDashJustHitStops =>
        _lunarAi003SolenianDashJustHitStops;

    private void ConfigureLunarAi003Solenian()
    {
        _lunarAi003SolenianActive =
            TypeId is "SolarSolenian" or "Selenian";
        if (!_lunarAi003SolenianActive) return;
        _lunarAi003SolenianProfile =
            Enemy.ResolveAi003FighterProfile("SolarSolenian");
        if (!_lunarAi003SolenianProfile.Valid)
        {
            _lunarAi003SolenianActive = false;
            return;
        }
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003SolenianKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003SolenianPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003SolenianState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003SolenianAccumulator = 0f;
        _lunarAi003SolenianJustHit = false;
        _lunarAi003SolenianHasLastPos = false;
        _lunarAi003SolenianLastPos = GlobalPosition;
        _lunarAi003SolenianGrounded = true;
        _lunarAi003SolenianStepUps = 0;
        _lunarAi003SolenianReflectsProjectiles = false;
        _lunarAi003SolenianTakenDamageMultiplier = 1f;
        _lunarAi003SolenianDashTriggers = 0;
        _lunarAi003SolenianDashLaunches = 0;
        _lunarAi003SolenianDashLandingStops = 0;
        _lunarAi003SolenianDashJustHitStops = 0;
    }

    private void SyncLunarAi003SolenianKnockback(Main? main)
    {
        if (Health == null) return;
        float resist = ResolveLunarAi003SolenianKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003SolenianPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003SolenianHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.75f;
    }

    private float LunarAi003SolenianRadius()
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

    private bool ProbeLunarAi003SolenianGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003SolenianHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003SolenianTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * LunarAi003SolenianHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003SolenianWorldCanHit(Player target)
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

    private void ProbeLunarAi003SolenianAhead(Vector3 heading, float radius,
        out bool footSolid, out bool torsoBlocked, out bool headBlocked,
        out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor)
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

        float halfHeight = LunarAi003SolenianHalfHeight();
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

    private static Vector3 LunarAi003SolenianHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 LunarAi003SolenianNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static Vector3 LunarAi003SolenianNormalize3(Vector3 value) =>
        value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;

    private bool TryTickLunarAi003Solenian(float dt)
    {
        if (!_lunarAi003SolenianActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003SolenianPlayer();
        if (target == null) return true;
        _lunarAi003SolenianAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003SolenianAccumulator);
        if (steps <= 0) return true;
        _lunarAi003SolenianAccumulator -= steps;
        bool justHit = _lunarAi003SolenianJustHit;
        _lunarAi003SolenianJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003SolenianTick(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003SolenianTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003SolenianKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003SolenianGrounded();
        float halfHeight = LunarAi003SolenianHalfHeight();
        float radius = LunarAi003SolenianRadius();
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
        Vector3 toAimPointPx = Vector3.Zero;
        bool centerLineOfSight = false;
        if (targetAvailable)
        {
            targetHeading = LunarAi003SolenianNormalize(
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
            Vector3 aimPoint = target.GlobalPosition +
                Vector3.Up * (target.FeetOffsetY +
                    LunarAi003SolenianAimAboveTopPx *
                        Enemy.Ai003FighterPixel);
            toAimPointPx = (aimPoint - GlobalPosition) /
                Enemy.Ai003FighterPixel;
            centerLineOfSight = LunarAi003SolenianWorldCanHit(target);
        }

        bool moved = _lunarAi003SolenianHasLastPos &&
            LunarAi003SolenianHorizontal(
                GlobalPosition - _lunarAi003SolenianLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003SolenianLastPos = GlobalPosition;
        _lunarAi003SolenianHasLastPos = true;

        var preCtx = new LunarAi003SolenianPreContext
        {
            TargetAvailable = targetAvailable,
            ToTargetCenterPx = toTargetCenterPx,
            ToAimPointPx = toAimPointPx,
            TargetCenterLineOfSight = centerLineOfSight,
            JustHit = justHit,
            OnFloor = onFloor,
        };
        LunarAi003SolenianPreResult pre =
            StepLunarAi003SolenianPreAi(_lunarAi003SolenianState, in preCtx);
        _lunarAi003SolenianState = pre.State;
        _lunarAi003SolenianReflectsProjectiles = pre.ReflectsProjectiles;
        _lunarAi003SolenianTakenDamageMultiplier = pre.TakenDamageMultiplier;
        if (pre.DashTriggered) _lunarAi003SolenianDashTriggers++;
        if (pre.DashLaunched) _lunarAi003SolenianDashLaunches++;
        if (pre.DashStoppedOnLanding) _lunarAi003SolenianDashLandingStops++;
        if (pre.DashStoppedByJustHit) _lunarAi003SolenianDashJustHitStops++;
        _lunarAi003SolenianGrounded = onFloor;
        if (pre.ShortCircuit)
        {
            MoveLunarAi003SolenianState(ref _lunarAi003SolenianState,
                allowStepUp: false, Vector3.Zero, radius, onFloor,
                stepPossible: false);
            return;
        }

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003SolenianTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003SolenianProfile.DayDiscouragedImmune;

        Vector3 heading = LunarAi003SolenianNormalize(
            _lunarAi003SolenianState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003SolenianState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003SolenianAhead(probeHeading, radius,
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
                LunarAi003SolenianWorldCanHit(target))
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
        };

        _lunarAi003SolenianGrounded = onFloor;
        _lunarAi003SolenianState = Enemy.StepAi003FighterState(
            _lunarAi003SolenianState, _lunarAi003SolenianProfile, ctx);
        if (_lunarAi003SolenianState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);

        Vector3 stateHeading = LunarAi003SolenianNormalize(
            _lunarAi003SolenianState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003SolenianState(ref _lunarAi003SolenianState,
            allowStepUp: true, stateHeading, radius, onFloor, stepPossible);
    }

    private void MoveLunarAi003SolenianState(
        ref Enemy.Ai003FighterState state, bool allowStepUp,
        Vector3 stepHeading, float radius, bool onFloor, bool stepPossible)
    {
        if (allowStepUp && onFloor && stepPossible &&
            state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = LunarAi003SolenianNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = LunarAi003SolenianHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003SolenianStepUps++;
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
                Vector3 normalHorizontal =
                    LunarAi003SolenianHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = LunarAi003SolenianHorizontal(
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

    public void ResetLunarAi003SolenianStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003SolenianPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f) heading = flat.Normalized();
        }
        _lunarAi003SolenianState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003SolenianAccumulator = 0f;
        _lunarAi003SolenianJustHit = false;
        _lunarAi003SolenianHasLastPos = false;
        _lunarAi003SolenianLastPos = GlobalPosition;
        _lunarAi003SolenianGrounded = true;
        _lunarAi003SolenianStepUps = 0;
        _lunarAi003SolenianReflectsProjectiles = false;
        _lunarAi003SolenianTakenDamageMultiplier = 1f;
        _lunarAi003SolenianDashTriggers = 0;
        _lunarAi003SolenianDashLaunches = 0;
        _lunarAi003SolenianDashLandingStops = 0;
        _lunarAi003SolenianDashJustHitStops = 0;
    }

    public void SetLunarAi003SolenianStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003SolenianStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003SolenianStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx, Vector3 heading)
    {
        _lunarAi003SolenianState.Ai0 = ai0;
        _lunarAi003SolenianState.Ai1 = ai1;
        _lunarAi003SolenianState.Ai2 = ai2;
        _lunarAi003SolenianState.Ai3 = ai3;
        _lunarAi003SolenianState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003SolenianState.Heading = h.Normalized();
                _lunarAi003SolenianState.FacingSign =
                    _lunarAi003SolenianState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void AdvanceLunarAi003SolenianForTest(int ticks)
    {
        if (!_lunarAi003SolenianActive || IsDead) return;
        var target = ResolveLunarAi003SolenianPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003SolenianJustHit;
            _lunarAi003SolenianJustHit = false;
            StepLunarAi003SolenianTick(target, justHit);
        }
    }
}
