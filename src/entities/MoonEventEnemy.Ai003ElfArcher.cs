using System;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_003 ranged branch for NPC 350 Elf Archer (NPC.cs 49828-50426):
/// 110-tick attack cycle fires at tick 55, Projectile 82 damage 45 at 11
/// px/tick with 10% horizontal lead and +-40px jitter, 700px LOS range,
/// attack start x0.5 slow, drawing drag x0.9, 1 px/tick walk with .07 accel
/// and floor x0.8 drag, and justHit resets timer to 30 with no attack.
/// </summary>
public partial class MoonEventEnemy
{
    public const float ElfArcherPixel = Enemy.FighterRangedPixel;
    public const float ElfArcherCenterHeightPx = 20f;
    public const float ElfArcherMoveMaxSpeedPx = 1f;
    public const float ElfArcherMoveAccelPx = 0.07f;
    public const float ElfArcherMoveGroundDrag = 0.8f;
    public const float ElfArcherAttackCycleTicks = 110f;
    public const float ElfArcherFireTick = 55f;
    public const float ElfArcherAttackStartSlow = 0.5f;
    public const float ElfArcherDrawDrag = 0.9f;
    public const int ElfArcherJustHitCooldownTicks = 30;
    public const float ElfArcherMaxRangePx = 700f;
    public const float ElfArcherLeadFactor = 0.1f;
    public const int ElfArcherJitterPx = 40;
    public const float ElfArcherProjectileSpeedPx = 11f;
    public const int ElfArcherProjectileDamage = 45;
    public const int ElfArcherProjectileFrames = 4;
    public const float ElfArcherProjectilePixelSize = 0.045f;
    public const float ElfArcherProjectileRadius = 0.2f;
    public const float ElfArcherProjectileLifeSeconds = 60f;
    public const float ElfArcherOnFireChance = 1f / 3f;
    public const float ElfArcherOnFireSeconds = 420f / 60f;
    public const float ElfArcherGravityPx = 0.3f;
    public const float ElfArcherMaxFallPx = 10f;
    public const float ElfArcherWaterGravityPx = 0.2f;
    public const float ElfArcherWaterMaxFallPx = 7f;

    public struct ElfArcherState
    {
        public Vector3 VelocityPx; // Godot axes, horizontal X/Z + Y-up, pixels/tick
        public Vector3 Heading;    // horizontal XZ facing/steering axis, pixels/tick
        public int FacingSign;
        public float AttackCooldown; // vanilla ai[1]
        public int AttackDirection;  // vanilla ai[2] (1..5 while drawing)
        public bool FireThisTick;
        public Vector3 ShotOriginPx;
        public Vector3 ShotVelocityPx;
        public int ShotDamage;
        public bool AttackStartedThisTick;
    }

    public struct ElfArcherContext
    {
        public bool TargetValid;
        public Vector3 PlayerCenterPx;
        public bool Grounded;
        public bool CanHit;
        public bool JustHit;
    }

    public static ElfArcherState StepElfArcherState(ElfArcherState state,
        in ElfArcherContext ctx, Vector3 selfCenterPx, Func<int, int, int> nextInt)
    {
        state.FireThisTick = false;
        state.AttackStartedThisTick = false;
        state.ShotDamage = 0;
        if (state.AttackCooldown > 0f)
            state.AttackCooldown -= 1f;
        if (ctx.JustHit)
        {
            state.AttackCooldown = ElfArcherJustHitCooldownTicks;
            state.AttackDirection = 0;
        }
        Vector3 toTargetPx = ctx.PlayerCenterPx - selfCenterPx;
        Vector3 flatTarget = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (ctx.TargetValid && flatTarget.LengthSquared() > 0.000001f)
        {
            state.Heading = flatTarget.Normalized();
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        }
        Vector3 heading = state.Heading.LengthSquared() > 0.000001f
            ? new Vector3(state.Heading.X, 0f, state.Heading.Z).Normalized()
            : new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);

        if (state.AttackDirection > 0)
        {
            if (state.AttackCooldown == ElfArcherFireTick)
            {
                Vector3 jitter = NextElfArcherJitter(nextInt);
                Vector3 aimPx = Enemy.ComputeFighterRangedAim(
                    toTargetPx, jitter, ElfArcherLeadFactor);
                Vector3 velocityPx = Enemy.ComputeFighterRangedVelocity(
                    aimPx, ElfArcherProjectileSpeedPx);
                state.ShotOriginPx = selfCenterPx + velocityPx;
                state.ShotVelocityPx = velocityPx;
                state.ShotDamage = ElfArcherProjectileDamage;
                state.FireThisTick = true;
                int code = Enemy.FighterRangedAttackDirCode(velocityPx);
                state.AttackDirection = code > 0 ? code : 3;
            }
            if (!ctx.Grounded || state.AttackCooldown <= 0f)
            {
                state.AttackDirection = 0;
                state.AttackCooldown = 0f;
            }
            else
            {
                state.VelocityPx.X *= ElfArcherDrawDrag;
                state.VelocityPx.Z *= ElfArcherDrawDrag;
            }
        }

        if (state.AttackDirection <= 0 && ctx.Grounded &&
            state.AttackCooldown <= 0f && ctx.TargetValid && ctx.CanHit)
        {
            Vector3 jitter = NextElfArcherJitter(nextInt);
            Vector3 aimPx = Enemy.ComputeFighterRangedAim(
                toTargetPx, jitter, ElfArcherLeadFactor);
            if (aimPx.Length() < ElfArcherMaxRangePx)
            {
                state.VelocityPx.X *= ElfArcherAttackStartSlow;
                state.VelocityPx.Z *= ElfArcherAttackStartSlow;
                int code = Enemy.FighterRangedAttackDirCode(aimPx);
                state.AttackDirection = code > 0 ? code : 3;
                state.AttackCooldown = ElfArcherAttackCycleTicks;
                state.AttackStartedThisTick = true;
            }
        }

        if (state.AttackDirection <= 0)
        {
            Vector3 horizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            float along = horizontal.Dot(heading);
            Vector3 lateral = horizontal - heading * along;
            bool groundedZeroY = ctx.Grounded && state.VelocityPx.Y == 0f;
            bool overspeed = along > ElfArcherMoveMaxSpeedPx ||
                along < -ElfArcherMoveMaxSpeedPx;
            if (overspeed)
            {
                if (groundedZeroY)
                {
                    along *= ElfArcherMoveGroundDrag;
                    lateral *= ElfArcherMoveGroundDrag;
                }
            }
            else if (along < ElfArcherMoveMaxSpeedPx)
            {
                along = Mathf.Min(ElfArcherMoveMaxSpeedPx,
                    along + ElfArcherMoveAccelPx);
            }
            if (groundedZeroY && !overspeed && lateral.LengthSquared() > 0.00000001f)
                lateral *= ElfArcherMoveGroundDrag;
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
        }
        return state;
    }

    /// <summary>
    /// Vanilla projectile 82 hostile damage scaling (Projectile.hostileDamageScaling:
    /// Journey 0.5, Classic 1, Expert 2, Master/Legendary 3).
    /// </summary>
    public static int ResolveElfArcherProjectileDamage(string? difficulty)
    {
        int raw = difficulty switch
        {
            "Journey" => (int)(ElfArcherProjectileDamage * 0.5f),
            "Expert" => ElfArcherProjectileDamage * 2,
            "Master" or "Legendary" => ElfArcherProjectileDamage * 3,
            _ => ElfArcherProjectileDamage,
        };
        return Math.Max(1, raw);
    }

    private static Vector3 NextElfArcherJitter(Func<int, int, int> nextInt)
    {
        static int Roll(Func<int, int, int> rng, int min, int maxExclusive) =>
            maxExclusive <= min ? min : rng(min, maxExclusive);
        int x = Roll(nextInt, -ElfArcherJitterPx, ElfArcherJitterPx + 1);
        int y = Roll(nextInt, -ElfArcherJitterPx, ElfArcherJitterPx + 1);
        return new Vector3(x, y, 0f);
    }

    // ===== Runtime =====
    private bool _elfArcherInitialized;
    private ElfArcherState _elfArcherState;
    private float _elfArcherAccumulator;
    private bool _elfArcherJustHit;
    private bool _elfArcherGrounded;

    public bool IsMoonElfArcher => NpcId == 350;
    public float MoonElfArcherAi1 => _elfArcherState.AttackCooldown;
    public int MoonElfArcherAi2 => _elfArcherState.AttackDirection;
    public Vector3 MoonElfArcherVelocityPx => _elfArcherState.VelocityPx;
    public int MoonElfArcherFacingSign => _elfArcherState.FacingSign;
    public bool MoonElfArcherGrounded => _elfArcherGrounded;
    public int MoonElfArcherShotsFired { get; private set; }
    public int MoonElfArcherLastShotDamage { get; private set; }
    public Vector3 MoonElfArcherLastShotVelocityPx { get; private set; }
    public Vector3 MoonElfArcherLastShotOriginPx { get; private set; }

    private void EnsureElfArcherInitialized()
    {
        if (_elfArcherInitialized) return;
        _elfArcherInitialized = true;
        _elfArcherState = new ElfArcherState
        {
            Heading = Vector3.Right,
            FacingSign = 1,
            AttackCooldown = 0f,
            AttackDirection = 0,
            VelocityPx = Vector3.Zero,
        };
        _elfArcherAccumulator = 0f;
        _elfArcherJustHit = false;
        MoonElfArcherShotsFired = 0;
        MoonElfArcherLastShotDamage = 0;
        MoonElfArcherLastShotVelocityPx = Vector3.Zero;
        MoonElfArcherLastShotOriginPx = Vector3.Zero;
    }

    private void TickVanillaElfArcher(float dt)
    {
        if (IsDead || dt <= 0f) return;
        if (NpcId != 350) return;
        EnsureElfArcherInitialized();
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        _elfArcherAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_elfArcherAccumulator);
        if (steps <= 0) return;
        _elfArcherAccumulator -= steps;
        bool justHit = _elfArcherJustHit;
        _elfArcherJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepElfArcherRuntimeTick(target, justHit && i == 0);
            if (StepVanillaAiDespawnClock(target)) return;
        }
    }

    private float ElfArcherColliderHalfHeight()
    {
        var node = HitCollider ?? GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (node?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(node.Scale.Y);
        if (node?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(node.Scale.Y);
        return 0.6f;
    }

    private bool ProbeElfArcherGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = ElfArcherColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool ElfArcherCanHit(Vector3 from, Vector3 to)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void StepElfArcherRuntimeTick(Player target, bool justHit)
    {
        if (!_elfArcherInitialized) EnsureElfArcherInitialized();
        bool grounded = ProbeElfArcherGrounded();
        _elfArcherGrounded = grounded;
        if (!grounded)
        {
            FluidType fluid = MainScene?.FluidSystem?.GetFluidAt(GlobalPosition) ?? FluidType.None;
            float gravity = fluid switch
            {
                FluidType.Water => ElfArcherWaterGravityPx,
                FluidType.Honey => 0.1f,
                FluidType.Shimmer => 0.15f,
                _ => ElfArcherGravityPx,
            };
            float maxFall = fluid switch
            {
                FluidType.Water => ElfArcherWaterMaxFallPx,
                FluidType.Honey => 4f,
                FluidType.Shimmer => 5.5f,
                _ => ElfArcherMaxFallPx,
            };
            _elfArcherState.VelocityPx.Y -= gravity;
            if (_elfArcherState.VelocityPx.Y < -maxFall)
                _elfArcherState.VelocityPx.Y = -maxFall;
        }
        else if (_elfArcherState.VelocityPx.Y < 0f)
        {
            _elfArcherState.VelocityPx.Y = 0f;
        }

        Vector3 centerWorld = GlobalPosition +
            Vector3.Up * (ElfArcherCenterHeightPx * ElfArcherPixel);
        Vector3 targetWorld = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 selfCenterPx = centerWorld / ElfArcherPixel;
        Vector3 targetCenterPx = targetWorld / ElfArcherPixel;
        bool targetValid = GodotObject.IsInstanceValid(target) && !target.IsDead;
        bool canHit = targetValid && ElfArcherCanHit(centerWorld, targetWorld);
        var ctx = new ElfArcherContext
        {
            TargetValid = targetValid,
            PlayerCenterPx = targetCenterPx,
            Grounded = grounded,
            CanHit = canHit,
            JustHit = justHit,
        };
        _elfArcherState = StepElfArcherState(_elfArcherState, in ctx,
            selfCenterPx, NextElfArcherInt);
        if (_elfArcherState.FireThisTick)
            SpawnElfArcherArrow(_elfArcherState, target);

        Vector3 motion = _elfArcherState.VelocityPx * ElfArcherPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _elfArcherState.VelocityPx.Y <= 0f)
        {
            _elfArcherState.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _elfArcherState.VelocityPx.Y > 0f)
        {
            _elfArcherState.VelocityPx.Y = 0f;
        }
        Vector3 flatNormal = new(normal.X, 0f, normal.Z);
        if (flatNormal.LengthSquared() > 0.01f)
        {
            flatNormal = flatNormal.Normalized();
            Vector3 horizontal = new(_elfArcherState.VelocityPx.X, 0f,
                _elfArcherState.VelocityPx.Z);
            float into = horizontal.Dot(flatNormal);
            if (into < 0f)
            {
                horizontal -= flatNormal * into;
                _elfArcherState.VelocityPx.X = horizontal.X;
                _elfArcherState.VelocityPx.Z = horizontal.Z;
            }
        }
    }

    private int NextElfArcherInt(int min, int maxExclusive) =>
        maxExclusive <= min ? min : GD.RandRange(min, maxExclusive - 1);

    private void SpawnElfArcherArrow(ElfArcherState state, Player target)
    {
        var main = MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || main.Network?.IsClient == true || spawner == null) return;
        Vector3 origin = state.ShotOriginPx * ElfArcherPixel;
        Vector3 velocity = state.ShotVelocityPx * (ElfArcherPixel * 60f);
        int damage = ResolveElfArcherProjectileDamage(main.WorldDifficulty);
        var projectile = spawner.SpawnHostileProjectile(
            origin, velocity, new Color(1f, 0.6f, 0.24f),
            damage, ElfArcherProjectileRadius,
            ElfArcherProjectileLifeSeconds, target, "Projectile_82",
            ElfArcherProjectileFrames, ElfArcherProjectilePixelSize, 12f,
            false, TypeId, this);
        if (projectile == null) return;
        projectile.HitBuffId = "OnFire";
        projectile.HitBuffDurationSeconds = ElfArcherOnFireSeconds;
        projectile.HitBuffChance = ElfArcherOnFireChance;
        projectile.AddToGroup("moon_projectile");
        main.Network?.TrackHostBossProjectile(projectile);
        MoonElfArcherShotsFired++;
        MoonElfArcherLastShotDamage = damage;
        MoonElfArcherLastShotVelocityPx = state.ShotVelocityPx;
        MoonElfArcherLastShotOriginPx = state.ShotOriginPx;
        AttackCount++;
        AttackSoundCount++;
        LastAttackName = "Arrow";
        // Vanilla Projectile 82 plays Item_5 on its first AI tick at this origin.
        SpawnDust(2, FactionDustColor(NpcId), 1.1f, 0.07f);
    }
}
