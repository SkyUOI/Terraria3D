using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 110 Skeleton Archer and NPC 111 Goblin Archer (NPC.cs aiStyle 3,
/// AI_003_Fighters shared ranged block 49826-50360). Ground fighters accelerate
/// horizontally at 0.07 px/tick up to 1 px/tick, stop while drawing, and fire
/// hostile arrows: Skeleton Archer cycle 70 ticks (shot at 35) fires Projectile 82
/// FlamingArrow for 35 damage at 11 px/tick; Goblin Archer cycle 180 (shot at 90)
/// fires Projectile 81 WoodenArrowHostile for 11 damage at 9 px/tick. Both aim
/// with a 10% horizontal-distance upward lead and +/-40 px jitter per axis, within
/// a 700 px range and line of sight.
/// </summary>
public partial class Enemy
{
    public enum FighterRangedArchetype
    {
        None,
        SkeletonArcher,
        GoblinArcher,
        BoneThrowingSkeleton,
        GreekSkeleton,
        Salamander,
        SkeletonSniper,
        TacticalSkeleton,
        SkeletonCommando,
        IcyMerman,
        CultistArcher,
        DrManFly,
        Paladin,
    }

    public readonly record struct FighterRangedSpec(
        string TypeId,
        int AttackCycleTicks,
        int FireTick,
        int Damage,
        float SpeedPxPerTick,
        string ProjectileSprite,
        int ProjectileFrames,
        float ProjectilePixelSize,
        float ProjectileRadius,
        float ProjectileLifeSeconds,
        float CenterHeightPx,
        float MaxRangePx,
        int LeadRollMin,
        int LeadRollMax,
        float LeadRollScale,
        float JitterMultiplier,
        float DelayedGravityPxPerTickSq,
        int DelayedGravityStartTick,
        float DelayedDragPerTick,
        int DelayedDragStartTick,
        float ProjectileSpeedMultiplier,
        int VolleyProjectileCount,
        float VolleySpeedPxPerTick,
        float VolleySpeedMultiplier,
        float VolleyJitterPx)
    {
        public float LeadFactorMin => LeadRollMin * LeadRollScale;
        public float LeadFactorMax => LeadRollMax * LeadRollScale;
        public bool DelayedArrowGravity => DelayedGravityPxPerTickSq > 0f;
        /// <summary>GetAttackDamage_ForProjectiles expert damage multiplier.</summary>
        public float ExpertDamageFactor { get; init; } = 1f;

        /// <summary>
        /// Vanilla GetAttackDamage_ForProjectiles(normal, expert): Classic/Journey
        /// use normal, Expert and above use expert (Utils.Remap clamped).
        /// </summary>
        public int ResolveDamage(string? difficulty) =>
            difficulty is "Expert" or "Master" or "Legendary"
                ? (int)(Damage * ExpertDamageFactor)
                : Damage;
    }

    public const float FighterRangedPixel = 0.03125f;
    public const float FighterRangedMoveAccelPxPerTick = 0.07f;
    public const float FighterRangedMoveMaxSpeedPxPerTick = 1f;
    public const float FighterRangedAttackDrag = 0.9f;
    public const float FighterRangedGroundDrag = 0.8f;
    public const float FighterRangedAttackStartSlow = 0.5f;
    public const float FighterRangedMaxRangePx = 700f;
    public const float BoneThrowingSkeletonMaxRangePx = 200f;
    public const float BoneThrowingSkeletonLeadFactorMin = 0.10f;
    public const float BoneThrowingSkeletonLeadFactorMax = 0.49f;
    public const float GreekSkeletonMaxRangePx = 400f;
    public const float GreekSkeletonLeadScale = 0.0035f;
    public const float GreekSkeletonJitterMultiplier = 0.4f;
    public const float SalamanderMaxRangePx = 190f;
    public const float SalamanderLeadScale = 0.0025f;
    public const float SalamanderJitterMultiplier = 0.3f;
    public const float SalamanderProjectileLifeSeconds = 3f;
    public const float FighterRangedAimJitterPx = 40f;
    public const float FighterRangedVerticalLeadFactor = 0.1f;
    public const float FighterRangedProjectileLifeSeconds = 60f;
    public const float FighterRangedProjectilePixelSize = 0.045f;
    public const float WoodenArrowHostileGravityPxPerTickSq = 0.07f;
    public const int WoodenArrowHostileGravityStartTick = 20;
    public const float JavelinHostileGravityPxPerTickSq = 0.3f;
    public const float JavelinHostileDragPerTick = 0.98f;
    public const int JavelinHostileFallStartTick = 60;
    public const int FighterRangedHitCooldownTicks = 30;

    private bool _fighterRangedActive;
    private FighterRangedArchetype _fighterRangedKind;
    private FighterRangedSpec _fighterRangedSpec;
    private int _fighterAttackDirection;   // vanilla ai[2]
    private float _fighterAttackCooldown; // vanilla ai[1]
    private Vector3 _fighterVelocityPxPerTick; // horizontal X/Z in vanilla pixels/tick
    private float _fighterTickAccumulator;
    private bool? _fighterGroundedOverride;
    private Vector3? _fighterJitterOverride;
    private float _fighterVerticalVelocityPx;
    private float _fighterStuckTicks;
    private bool _fighterRangedJustHit;
    private Vector3 _fighterLastPosition;
    private bool _fighterHasLastPosition;
    private int _fighterRangedJumps;
    private int _fighterRangedStepUps;
    private FighterRangedJumpKind _fighterLastJumpKind;

    public bool IsFighterRanged => _fighterRangedActive;
    public FighterRangedArchetype FighterRangedKind => _fighterRangedKind;
    public int FighterRangedAttackDirection => _fighterAttackDirection;
    public float FighterRangedAttackCooldown => _fighterAttackCooldown;
    public Vector3 FighterRangedVelocityPxPerTick => _fighterVelocityPxPerTick;
    public float FighterRangedVerticalVelocityPx => _fighterVerticalVelocityPx;
    public Vector3 FighterRangedVelocity3DPxPerTick => new(
        _fighterVelocityPxPerTick.X, _fighterVerticalVelocityPx,
        _fighterVelocityPxPerTick.Z);
    public float FighterRangedStuckTicks => _fighterStuckTicks;
    public int FighterRangedJumps => _fighterRangedJumps;
    public int FighterRangedStepUps => _fighterRangedStepUps;
    public FighterRangedJumpKind FighterRangedLastJumpKind =>
        _fighterLastJumpKind;
    public int FighterRangedShotsFired { get; private set; }
    public int FighterRangedLastShotDamage { get; private set; }
    public string FighterRangedLastShotSprite { get; private set; } = string.Empty;
    public Vector3 FighterRangedLastShotVelocityPxPerTick { get; private set; }

    public static FighterRangedSpec GetFighterRangedSpec(FighterRangedArchetype kind) => kind switch
    {
        FighterRangedArchetype.SkeletonArcher => new(
            "SkeletonArcher", 70, 35, 35, 11f, "Projectile_82", 4, FighterRangedProjectilePixelSize,
            0.20f, FighterRangedProjectileLifeSeconds, 20f, FighterRangedMaxRangePx, 10, 10, 0.01f,
            1f, 0f, 0, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.GoblinArcher => new(
            "GoblinArcher", 180, 90, 11, 9f, "Projectile_81", 4, FighterRangedProjectilePixelSize,
            0.20f, FighterRangedProjectileLifeSeconds, 19f, FighterRangedMaxRangePx, 10, 10, 0.01f,
            1f, WoodenArrowHostileGravityPxPerTickSq, WoodenArrowHostileGravityStartTick, 1f, 0,
            1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.BoneThrowingSkeleton => new(
            "BoneThrowingSkeleton", 70, 35, 15, 7f, "Projectile_471", 1, 0.0375f,
            0.25f, FighterRangedProjectileLifeSeconds, 20f, BoneThrowingSkeletonMaxRangePx, 10, 49, 0.01f,
            1f, 0f, 0, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.GreekSkeleton => new(
            "GreekSkeleton", 100, 50, 18, 8f, "Projectile_508", 4, 0.04f,
            0.22f, FighterRangedProjectileLifeSeconds, 34f, GreekSkeletonMaxRangePx, -10, 10,
            GreekSkeletonLeadScale, GreekSkeletonJitterMultiplier, JavelinHostileGravityPxPerTickSq,
            JavelinHostileFallStartTick, JavelinHostileDragPerTick, JavelinHostileFallStartTick,
            1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.Salamander => new(
            "Salamander", 70, 35, 14, 7f, "Projectile_572", 1, 0.04f,
            0.20f, SalamanderProjectileLifeSeconds, 22f, SalamanderMaxRangePx, 1, 10,
            SalamanderLeadScale, SalamanderJitterMultiplier, 0f, 0, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.SkeletonSniper => new(
            "SkeletonSniper", 200, 100, 100, 11f, "Projectile_302", 1, 0.035f,
            0.10f, 5f, 20f, 700f, 0, 0, 0.01f, 0.2f, 0f, 0, 1f, 0, 8f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.TacticalSkeleton => new(
            "TacticalSkeleton", 120, 60, 50, 11f, "Projectile_180", 1, 0.06f,
            0.14f, 3f, 20f, 700f, 0, 0, 0.01f, 0f, 0f, 0, 1f, 0, 1f, 4, 12f, 2f, 40f),
        FighterRangedArchetype.SkeletonCommando => new(
            "SkeletonCommando", 90, 45, 60, 4f, "Projectile_303", 1, 0.045f,
            0.30f, 60f, 20f, 700f, 10, 10, 0.01f, 1f, 0f, 0, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.IcyMerman => new(
            "IcyMerman", 50, 25, 37, 7f, "Projectile_177", 1, 0.05f,
            0.25f, 60f, 30f, 700f, 10, 10, 0.01f, 1f, 0f, 0, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.CultistArcher => new(
            "CultistArcher", 70, 35, 40, 11f, "Projectile_81", 4, 0.045f,
            0.20f, 60f, 20f, 700f, 10, 10, 0.01f, 1f, WoodenArrowHostileGravityPxPerTickSq,
            WoodenArrowHostileGravityStartTick, 1f, 0, 1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.DrManFly => new(
            "DrManFly", 70, 35, 50, 7.5f, "Projectile_501", 1, 0.05f,
            0.25f, 60f, 20f, 400f, 10, 49, 0.01f, 1f, 0.2f, 18, 0.995f, 18,
            1f, 1, 0f, 1f, 0f),
        FighterRangedArchetype.Paladin => new(
            "Paladin", 30, 15, 60, 9f, "Projectile_300", 1, 0.033f,
            0.59375f, 60f, 41f, 700f, 10, 10, 0.01f, 1f, 0.2f, 60,
            0.99f, 60, 1f, 1, 0f, 1f, 0f)
        {
            ExpertDamageFactor = 0.75f,
        },
        _ => default,
    };

    private void ConfigureFighterRanged()
    {
        _fighterRangedKind = TypeId switch
        {
            "SkeletonArcher" => FighterRangedArchetype.SkeletonArcher,
            "GoblinArcher" => FighterRangedArchetype.GoblinArcher,
            "BoneThrowingSkeleton" or "BoneThrowingSkeleton2" or "BoneThrowingSkeleton3" or
                "BoneThrowingSkeleton4" => FighterRangedArchetype.BoneThrowingSkeleton,
            "GreekSkeleton" => FighterRangedArchetype.GreekSkeleton,
            "Salamander" or "Salamander2" or "Salamander3" or "Salamander4" or "Salamander5" or
                "Salamander6" or "Salamander7" or "Salamander8" or "Salamander9" =>
                FighterRangedArchetype.Salamander,
            "SkeletonSniper" => FighterRangedArchetype.SkeletonSniper,
            "TacticalSkeleton" => FighterRangedArchetype.TacticalSkeleton,
            "SkeletonCommando" => FighterRangedArchetype.SkeletonCommando,
            "IcyMerman" => FighterRangedArchetype.IcyMerman,
            "CultistArcherBlue" or "CultistArcherWhite" => FighterRangedArchetype.CultistArcher,
            "DrManFly" => FighterRangedArchetype.DrManFly,
            "Paladin" => FighterRangedArchetype.Paladin,
            _ => FighterRangedArchetype.None,
        };
        _fighterRangedActive = _fighterRangedKind != FighterRangedArchetype.None;
        _fighterRangedSpec = GetFighterRangedSpec(_fighterRangedKind);
        _fighterAttackDirection = 0;
        _fighterAttackCooldown = 0f;
        _fighterVelocityPxPerTick = Vector3.Zero;
        _fighterTickAccumulator = 0f;
        _fighterGroundedOverride = null;
        _fighterJitterOverride = null;
        _fighterVerticalVelocityPx = 0f;
        _fighterStuckTicks = 0f;
        _fighterRangedJustHit = false;
        _fighterLastPosition = GlobalPosition;
        _fighterHasLastPosition = false;
        _fighterRangedJumps = 0;
        _fighterRangedStepUps = 0;
        _fighterLastJumpKind = FighterRangedJumpKind.None;
        FighterRangedShotsFired = 0;
        FighterRangedLastShotDamage = 0;
        FighterRangedLastShotSprite = string.Empty;
        FighterRangedLastShotVelocityPxPerTick = Vector3.Zero;
        if (Health != null)
            Health.Damaged += OnFighterRangedDamaged;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
            // Palworld rescue guards re-enable Ai on release; keep the generic AiController
            // inert for this custom state machine while the node itself stays valid.
            Ai.Entity = null!;
        }
    }

    private void OnFighterRangedDamaged(int damage, Vector3 knockbackDir,
        float knockbackForce)
    {
        if (_fighterRangedActive)
            _fighterRangedJustHit = true;
    }

    /// <summary>Vanilla NPC.cs 50295-50303: player.stealth==0 &amp;&amp; itemAnimation==0
    /// disables the ranged attack start; firing is allowed when stealth != 0 or the
    /// player is using an item (IsSwingingForSync approximates itemAnimation &gt; 0).</summary>
    public static bool FighterRangedPlayerStealthFireGate(float playerStealth,
        bool playerItemAnimating) => playerStealth != 0f || playerItemAnimating;

    /// <summary>Vanilla AI_003 ranged aim: horizontal-distance upward lead plus jitter.</summary>
    public static Vector3 ComputeFighterRangedAim(Vector3 toTargetPx, Vector3 jitterPx,
        float leadFactor = FighterRangedVerticalLeadFactor)
    {
        float horizontal = new Vector2(toTargetPx.X, toTargetPx.Z).Length();
        return new Vector3(
            toTargetPx.X + jitterPx.X,
            toTargetPx.Y + horizontal * leadFactor + jitterPx.Y,
            toTargetPx.Z + jitterPx.Z);
    }

    public static Vector3 ComputeFighterRangedVelocity(Vector3 aimPx, float speedPxPerTick)
    {
        float length = aimPx.Length();
        if (length <= 0.0001f || speedPxPerTick <= 0f)
            return Vector3.Zero;
        return aimPx / length * speedPxPerTick;
    }

    /// <summary>Vanilla ai[2] attack direction code (1 down, 2 down-diag, 3 side, 4 up-diag, 5 up).</summary>
    public static int FighterRangedAttackDirCode(Vector3 aimPx)
    {
        float horizontal = new Vector2(aimPx.X, aimPx.Z).Length();
        float down = -aimPx.Y; // Terraria Y-down positive downward
        if (Mathf.Abs(down) > horizontal * 2f)
            return down > 0f ? 1 : 5;
        if (horizontal > Mathf.Abs(down) * 2f)
            return 3;
        return down > 0f ? 2 : 4;
    }

    private bool IsFighterRangedGrounded() => _fighterGroundedOverride ?? IsOnFloor();

    private Vector3 NextFighterRangedJitter()
    {
        if (_fighterJitterOverride.HasValue)
            return _fighterJitterOverride.Value;
        float scale = _fighterRangedSpec.JitterMultiplier;
        return new Vector3(
            GD.RandRange(-40, 40),
            GD.RandRange(-40, 40),
            GD.RandRange(-40, 40)) * scale;
    }

    private float NextFighterRangedLead()
    {
        var spec = _fighterRangedSpec;
        // Vanilla rand.Next(min, max + 1) * LeadRollScale.
        int roll = spec.LeadRollMin == spec.LeadRollMax
            ? spec.LeadRollMin
            : GD.RandRange(spec.LeadRollMin, spec.LeadRollMax);
        return roll * spec.LeadRollScale;
    }

    private Vector3 FighterRangedCenter() =>
        GlobalPosition + Vector3.Up * (_fighterRangedSpec.CenterHeightPx * FighterRangedPixel);

    private Vector3 FighterRangedTargetCenter(Player target) =>
        target.GlobalPosition + Vector3.Up * 0.8f;

    private void TickFighterRanged(float dt)
    {
        if (!_fighterRangedActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            ApplyFighterRangedVelocity(dt);
            return;
        }
        _fighterTickAccumulator += dt * 60f;
        int steps = (int)_fighterTickAccumulator;
        if (steps <= 0)
        {
            ApplyFighterRangedVelocity(dt);
            return;
        }
        _fighterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFighterRangedTick(target);
        }
        ApplyFighterRangedVelocity(dt);
    }

    private void ApplyFighterRangedVelocity(float delta = 0f)
    {
        float scale = FighterRangedPixel * 60f;
        float verticalWorld = _fighterVerticalVelocityPx * scale;
        // Entity._PhysicsProcess adds project gravity unless grounded; pre-subtract
        // it so base Movement carries the exact vanilla 0.3 px/tick^2 state.
        if (delta > 0f && !IsFlying && !IsOnFloor())
            verticalWorld -= GetGravity().Y * delta;
        Velocity = new Vector3(
            _fighterVelocityPxPerTick.X * scale,
            verticalWorld,
            _fighterVelocityPxPerTick.Z * scale);
    }

    private void StepFighterRangedTick(Player target)
    {
        var spec = _fighterRangedSpec;
        bool grounded = IsFighterRangedGrounded();
        bool justHit = _fighterRangedJustHit;
        _fighterRangedJustHit = false;
        Vector3 entryHorizontal = _fighterVelocityPxPerTick;
        bool startedAtRest =
            entryHorizontal.X * entryHorizontal.X +
            entryHorizontal.Z * entryHorizontal.Z < 0.00000001f;
        bool movedHorizontally = _fighterHasLastPosition &&
            (GlobalPosition.X - _fighterLastPosition.X) *
                (GlobalPosition.X - _fighterLastPosition.X) +
            (GlobalPosition.Z - _fighterLastPosition.Z) *
                (GlobalPosition.Z - _fighterLastPosition.Z) > 0.00000001f;
        _fighterLastPosition = GlobalPosition;
        _fighterHasLastPosition = true;

        Vector3 center = FighterRangedCenter();
        Vector3 targetCenter = FighterRangedTargetCenter(target);
        Vector3 flatTarget = new(targetCenter.X - center.X, 0f,
            targetCenter.Z - center.Z);
        Vector3 targetHeading = flatTarget.LengthSquared() > 0.000001f
            ? flatTarget.Normalized()
            : Vector3.Zero;
        Vector3 deltaToTarget = target.GlobalPosition - GlobalPosition;
        float targetHorizontal = new Vector2(
            deltaToTarget.X, deltaToTarget.Z).Length();
        bool playerOverlap = targetHorizontal < 0.85f &&
            Mathf.Abs(deltaToTarget.Y) < 1.5f;
        bool updateStuck = _fighterAttackDirection <= 0 ||
            FighterRangedUpdatesStuckWhileAttacking(_fighterRangedKind);
        _fighterStuckTicks = StepFighterRangedStuckCounter(
            _fighterStuckTicks, _fighterVelocityPxPerTick, targetHeading,
            grounded, movedHorizontally, justHit, playerOverlap, updateStuck);

        // Vanilla NPC.cs 50290: type 468 sets flag17 outside Solar Eclipse, so movement
        // and acceleration continue while the attack timer counts down.
        bool movesWhileAttacking = spec.TypeId == "DrManFly" &&
            Player?.MainScene?.WorldEvents?.IsSolarEclipse != true;
        if (_fighterAttackCooldown > 0f)
            _fighterAttackCooldown -= 1f;

        if (_fighterAttackDirection > 0)
        {
            if (Mathf.IsEqualApprox(_fighterAttackCooldown, spec.FireTick))
                FireFighterRangedArrow(target);
            if (!grounded || _fighterAttackCooldown <= 0f)
            {
                _fighterAttackDirection = 0;
                _fighterAttackCooldown = 0f;
            }
            else if (!movesWhileAttacking)
            {
                _fighterVelocityPxPerTick *= FighterRangedAttackDrag;
            }
        }

        if (_fighterAttackDirection <= 0 && grounded && _fighterAttackCooldown <= 0f &&
            !target.IsDead &&
            FighterRangedPlayerStealthFireGate(target.Stealth, target.IsSwingingForSync))
        {
            Vector3 toTargetPx = (targetCenter - center) / FighterRangedPixel;
            Vector3 jitter = NextFighterRangedJitter();
            Vector3 aimPx = ComputeFighterRangedAim(toTargetPx, jitter, NextFighterRangedLead());
            if (aimPx.Length() < spec.MaxRangePx &&
                FighterRangedCanHit(center, targetCenter))
            {
                _fighterAttackDirection = FighterRangedAttackDirCode(aimPx);
                _fighterAttackCooldown = spec.AttackCycleTicks;
                _fighterVelocityPxPerTick *= FighterRangedAttackStartSlow;
            }
        }

        if (_fighterAttackDirection <= 0 || movesWhileAttacking)
        {
            Vector3 targetVelocity = targetHeading *
                FighterRangedMoveMaxSpeedPxPerTick;
            _fighterVelocityPxPerTick = _fighterVelocityPxPerTick.MoveToward(
                targetVelocity, FighterRangedMoveAccelPxPerTick);
            float speed = new Vector2(_fighterVelocityPxPerTick.X, _fighterVelocityPxPerTick.Z).Length();
            if (speed > FighterRangedMoveMaxSpeedPxPerTick && grounded)
                _fighterVelocityPxPerTick *= FighterRangedGroundDrag;
        }

        Vector3 horizontalVelocity = new(
            _fighterVelocityPxPerTick.X, 0f, _fighterVelocityPxPerTick.Z);
        bool movingForward = targetHeading.LengthSquared() > 0.000001f &&
            horizontalVelocity.Dot(targetHeading) > 0.0001f;
        var jumpContext = BuildFighterRangedJumpContext(
            target, grounded, movingForward, justHit, startedAtRest,
            targetHeading, out bool stepPossible);
        var jumpState = new FighterRangedJumpState
        {
            VelocityPx = new Vector3(
                _fighterVelocityPxPerTick.X, _fighterVerticalVelocityPx,
                _fighterVelocityPxPerTick.Z),
            StuckTicks = _fighterStuckTicks,
        };
        jumpState = StepFighterRangedJump(jumpState, jumpContext);
        _fighterVelocityPxPerTick = new Vector3(
            jumpState.VelocityPx.X, 0f, jumpState.VelocityPx.Z);
        _fighterVerticalVelocityPx = jumpState.VelocityPx.Y;
        _fighterStuckTicks = jumpState.StuckTicks;
        _fighterLastJumpKind = jumpState.JumpKind;
        if (jumpState.JumpedThisTick)
            _fighterRangedJumps++;

        // Vanilla snaps the NPC up one tile (<= 16.1 px) before movement
        // when a one-tile step with 3 tiles of headroom is ahead.
        float along = horizontalVelocity.Dot(targetHeading);
        if (grounded && stepPossible && jumpState.VelocityPx.Y <= 0.001f &&
            along > 0.05f && targetHeading.LengthSquared() > 0.000001f)
        {
            float radius = Ai003ColliderRadius();
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                targetHeading * (radius + 0.08f);
            _fighterRangedStepUps++;
        }
    }

    private bool FighterRangedCanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        // Same shortened voxel ray used by SmartInteractSystem/Ai014CanHit.
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void FireFighterRangedArrow(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        var spec = _fighterRangedSpec;
        Vector3 center = FighterRangedCenter();
        Vector3 targetCenter = FighterRangedTargetCenter(target);
        Vector3 toTargetPx = (targetCenter - center) / FighterRangedPixel;
        Vector3 jitter = NextFighterRangedJitter();
        Vector3 aimPx = ComputeFighterRangedAim(toTargetPx, jitter, NextFighterRangedLead());
        Vector3 initialVelocityPx = ComputeFighterRangedVelocity(aimPx, spec.SpeedPxPerTick);
        // Vanilla moves chaserPosition2 one tick along the shot velocity before spawn.
        Vector3 origin = center + initialVelocityPx * FighterRangedPixel;
        Color color = spec.ProjectileSprite switch
        {
            "Projectile_81" => new Color(0.72f, 0.58f, 0.38f),
            "Projectile_82" => new Color(1f, 0.6f, 0.24f),
            "Projectile_508" => new Color(0.78f, 0.82f, 0.9f),
            "Projectile_572" => new Color(0.55f, 0.90f, 0.25f),
            "Projectile_180" => new Color(1f, 0.72f, 0.28f),
            "Projectile_302" => new Color(0.88f, 0.92f, 1f),
            "Projectile_303" => new Color(1f, 0.45f, 0.22f),
            "Projectile_177" => new Color(0.55f, 0.85f, 1f),
            "Projectile_501" => new Color(0.60f, 0.88f, 0.30f),
            "Projectile_300" => new Color(0.92f, 0.92f, 0.96f),
            _ => new Color(0.86f, 0.82f, 0.72f),
        };
        int shotDamage = spec.ResolveDamage(Player?.MainScene?.WorldDifficulty);
        int shotCount = spec.VolleyProjectileCount > 1 ? spec.VolleyProjectileCount : 1;
        for (int shot = 0; shot < shotCount; shot++)
        {
            Vector3 velocityPx = initialVelocityPx;
            float speedMultiplier = spec.ProjectileSpeedMultiplier;
            if (shotCount > 1)
            {
                Vector3 shotAimPx = (targetCenter - origin) / FighterRangedPixel;
                Vector3 shotJitter = _fighterJitterOverride ?? new Vector3(
                    GD.RandRange(-40, 40) * (spec.VolleyJitterPx / 40f),
                    GD.RandRange(-40, 40) * (spec.VolleyJitterPx / 40f),
                    GD.RandRange(-40, 40) * (spec.VolleyJitterPx / 40f));
                shotAimPx += shotJitter;
                velocityPx = ComputeFighterRangedVelocity(shotAimPx, spec.VolleySpeedPxPerTick);
                speedMultiplier = spec.VolleySpeedMultiplier;
            }
            var projectile = spawner.SpawnHostileProjectile(
                origin,
                velocityPx * (FighterRangedPixel * 60f * speedMultiplier),
                color,
                shotDamage,
                spec.ProjectileRadius,
                spec.ProjectileLifeSeconds,
                target,
                spec.ProjectileSprite,
                spec.ProjectileFrames,
                spec.ProjectilePixelSize,
                12f,
                false,
                TypeId,
                this);
            if (spec.ProjectileSprite == "Projectile_177")
            {
                // Vanilla Projectile 177 IcewaterSpit: cold damage, Chilled 1500 ticks,
                // and 10% Frozen for rand(30,120) ticks (75-tick average here).
                projectile.HitDamageType = DamageType.Cold;
                projectile.HitBuffId = "Chilled";
                projectile.HitBuffDurationSeconds = 25f;
                projectile.HitBuffChance = 1f;
                projectile.SecondaryHitBuffId = "Frozen";
                projectile.SecondaryHitBuffDurationSeconds = 75f / 60f;
                projectile.SecondaryHitBuffChance = 0.1f;
            }
            if (spec.DelayedGravityPxPerTickSq > 0f)
            {
                // Terraria Y-down positive acceleration maps to Godot downward ArcGravity.
                projectile.ArcGravity = spec.DelayedGravityPxPerTickSq * FighterRangedPixel * 60f * 60f;
                projectile.ArcGravityDelaySeconds = spec.DelayedGravityStartTick / 60f;
            }
            if (spec.DelayedDragPerTick > 0f && spec.DelayedDragPerTick < 1f)
            {
                projectile.DragPerSecond = -60f * Mathf.Log(spec.DelayedDragPerTick);
                projectile.DragStartSeconds = spec.DelayedDragStartTick / 60f;
            }
            if (spec.ProjectileSprite == "Projectile_300")
            {
                // Projectile 300: ignoreWater, tileCollide=false, 38px hitbox.
                projectile.DisableTerrainCollision = true;
            }
            FighterRangedShotsFired++;
            FighterRangedLastShotDamage = shotDamage;
            FighterRangedLastShotSprite = spec.ProjectileSprite;
            FighterRangedLastShotVelocityPxPerTick = velocityPx;
        }
    }

    public void ResetFighterRangedStateForTest()
    {
        _fighterAttackDirection = 0;
        _fighterAttackCooldown = 0f;
        _fighterVelocityPxPerTick = Vector3.Zero;
        _fighterVerticalVelocityPx = 0f;
        _fighterStuckTicks = 0f;
        _fighterRangedJustHit = false;
        _fighterLastPosition = GlobalPosition;
        _fighterHasLastPosition = false;
        _fighterRangedJumps = 0;
        _fighterRangedStepUps = 0;
        _fighterLastJumpKind = FighterRangedJumpKind.None;
        _fighterTickAccumulator = 0f;
        FighterRangedShotsFired = 0;
        FighterRangedLastShotDamage = 0;
        FighterRangedLastShotSprite = string.Empty;
        FighterRangedLastShotVelocityPxPerTick = Vector3.Zero;
    }

    public void ForceFighterRangedGroundedForTest(bool grounded) =>
        _fighterGroundedOverride = grounded;

    public void ClearFighterRangedGroundedOverrideForTest() =>
        _fighterGroundedOverride = null;

    public void SetFighterRangedJitterForTest(float x, float y, float z) =>
        _fighterJitterOverride = new Vector3(x, y, z);

    public void ClearFighterRangedJitterForTest() =>
        _fighterJitterOverride = null;

    public void SetFighterRangedJumpStateForTest(
        Vector3 horizontalVelocityPx, float verticalVelocityPx,
        float stuckTicks)
    {
        _fighterVelocityPxPerTick = new Vector3(
            horizontalVelocityPx.X, 0f, horizontalVelocityPx.Z);
        _fighterVerticalVelocityPx = verticalVelocityPx;
        _fighterStuckTicks = stuckTicks;
        _fighterLastPosition = GlobalPosition;
        _fighterHasLastPosition = true;
    }

    public void AdvanceFighterRangedForTest(int ticks)
    {
        if (!_fighterRangedActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) break;
            StepFighterRangedTick(target);
        }
        ApplyFighterRangedVelocity();
    }
}
