using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_040 wall-clinging crawler/spider forms (NPC.cs 25001-25190):
/// Wall Creeper (165), Jungle Creeper (237), Black Recluse (238), Blood Crawler
/// (240) and Sand Poacher / Desert Scorpion (531). noGravity flyers whose target
/// and own center are snapped to an 8 px grid. Each type accelerates toward the
/// snapped player center with its own max speed/accel (2/0.08, Jungle 3/0.12,
/// Sand Poacher 4/0.16). Without line of sight, ai[0] advances and drives a
/// vertical +/-0.023 oscillation plus a horizontal +/-0.023 sweep (reset -200
/// after 200), desired velocity is added at *0.007, >1.5 components damp *0.9
/// and components clamp to +/-3. With line of sight, each axis accelerates by
/// the type accel (twice when crossing zero). Collisions bounce using previous
/// tick oldVelocity * -0.5 with minimum 2 px/tick horizontal / 1.5 vertical
/// rebounds. Expert+ Black Recluse and Jungle Creeper with line of sight count
/// localAI[0] (justHit rolls 20..60 off, clamped 0) and fire Projectile 472 at
/// 8 px/tick for 18 damage when localAI[0] exceeds a 180..899 roll, inflicting
/// Venom for 30..150 ticks. 2D X/Y maps to 3D X/Y-up/Z with grid snap on all
/// axes and DirectionZ/Z-collision mirroring the X rules.
/// </summary>
public partial class Enemy
{
    public enum WallCreeperAi040Kind
    {
        None,
        WallCreeper,
        JungleCreeper,
        BlackRecluse,
        BloodCrawler,
        DesertScorpion,
    }

    public struct WallCreeperAi040State
    {
        public float Ai0;
        public float LocalAi0;
        public float LocalAi1;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public float Direction;
        public float DirectionZ;
        public float Rotation;
        public bool SpawnProjectile;
        public bool ReverseTransformRequested;
    }

    public struct WallCreeperAi040Context
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool TargetAvailable;
        public bool CanHitPlayer;
        public bool ExpertMode;
        public bool JustHit;
        public int AttackThresholdRoll; // vanilla Rand.Next(180, 900)
        public int HitCooldownRoll;     // vanilla Rand.Next(20, 60)
        public bool CollideX;
        public bool CollideY;
        public bool CollideZ;
        public Vector3 OldVelocityPx;
        public bool GroundTransformAvailable;
    }

    public const float WallCreeperPixel = 0.03125f;
    public const float WallCreeperGridPx = 8f;
    public const float WallCreeperBaseSpeedPx = 2f;
    public const float WallCreeperBaseAccelPx = 0.08f;
    public const float WallCreeperJungleSpeedPx = 3f;
    public const float WallCreeperJungleAccelPx = 0.12f;
    public const float WallCreeperScorpionSpeedPx = 4f;
    public const float WallCreeperScorpionAccelPx = 0.16f;
    public const float WallCreeperNoLosOscillationPx = 0.023f;
    public const float WallCreeperNoLosDesiredFactor = 0.007f;
    public const float WallCreeperNoLosAi0Limit = 100f;
    public const float WallCreeperNoLosAi0Reset = 200f;
    public const float WallCreeperNoLosDampThresholdPx = 1.5f;
    public const float WallCreeperNoLosDamp = 0.9f;
    public const float WallCreeperVelocityCapPx = 3f;
    public const float WallCreeperBounceFactor = -0.5f;
    public const float WallCreeperMinBounceX = 2f;
    public const float WallCreeperMinBounceY = 1.5f;
    public const float WallCreeperBounceResetY = 2f;
    public const int WallCreeperExpertAttackMinRoll = 180;
    public const int WallCreeperExpertAttackMaxRoll = 900;
    public const int WallCreeperExpertHitMinRoll = 20;
    public const int WallCreeperExpertHitMaxRoll = 60;
    public const int WallCreeperProjectileDamage = 18;
    public const float WallCreeperProjectileSpeedPx = 8f;
    public const float WallCreeperProjectileLifeSeconds = 1f;
    public const float WallCreeperProjectilePixelSize = 0.03125f;
    public const int WallCreeperProjectileFrames = 1;
    public const int WallCreeperVenomMinTicks = 30;
    public const int WallCreeperVenomMaxTicks = 150;

    private bool _wallCreeperAi040Active;
    private int _wallCreeperGroundTransforms;
    private WallCreeperAi040Kind _wallCreeperKind;
    private WallCreeperAi040State _wallCreeperState;
    private float _wallCreeperTickAccumulator;
    private bool _wallCreeperJustHit;
    private bool _wallCreeperPrevCollideX;
    private bool _wallCreeperPrevCollideY;
    private bool _wallCreeperPrevCollideZ;
    private Vector3 _wallCreeperOldVelocityPx;

    public bool IsWallCreeperAi040 => _wallCreeperAi040Active;
    public WallCreeperAi040Kind WallCreeperKind => _wallCreeperKind;
    public WallCreeperAi040State WallCreeperSnapshot => _wallCreeperState;
    public float WallCreeperAi0 => _wallCreeperState.Ai0;
    public float WallCreeperLocalAi0 => _wallCreeperState.LocalAi0;
    public float WallCreeperLocalAi1 => _wallCreeperState.LocalAi1;
    public Vector3 WallCreeperVelocityPx => _wallCreeperState.VelocityPx;
    public float WallCreeperDirection => _wallCreeperState.Direction;
    public float WallCreeperRotationRadians => _wallCreeperState.Rotation;
    public int WallCreeperProjectilesFired { get; private set; }
    public int WallCreeperGroundTransforms => _wallCreeperGroundTransforms;

    /// <summary>Test hook: -1 uses vanilla random rolls; otherwise forces the roll.</summary>
    public int WallCreeperAttackThresholdOverride { get; set; } = -1;
    public int WallCreeperHitRollOverride { get; set; } = -1;

    private static WallCreeperAi040Kind ResolveWallCreeperKind(string typeId) => typeId switch
    {
        "WallCreeperWall" => WallCreeperAi040Kind.WallCreeper,
        "JungleCreeperWall" => WallCreeperAi040Kind.JungleCreeper,
        "BlackRecluseWall" => WallCreeperAi040Kind.BlackRecluse,
        "BloodCrawlerWall" => WallCreeperAi040Kind.BloodCrawler,
        "DesertScorpionWall" => WallCreeperAi040Kind.DesertScorpion,
        _ => WallCreeperAi040Kind.None,
    };

    public static string GroundTypeIdForWallCreeperKind(WallCreeperAi040Kind kind) =>
        kind switch
        {
            WallCreeperAi040Kind.WallCreeper => "WallCreeper",
            WallCreeperAi040Kind.JungleCreeper => "JungleCreeper",
            WallCreeperAi040Kind.BlackRecluse => "BlackRecluse",
            WallCreeperAi040Kind.BloodCrawler => "BloodCrawler",
            WallCreeperAi040Kind.DesertScorpion => "DesertScorpionWalk",
            _ => string.Empty,
        };

    private void ConfigureWallCreeperAi040()
    {
        _wallCreeperKind = ResolveWallCreeperKind(TypeId);
        _wallCreeperAi040Active = _wallCreeperKind != WallCreeperAi040Kind.None;
        if (!_wallCreeperAi040Active) return;
        _wallCreeperState = new WallCreeperAi040State { Direction = 1f, DirectionZ = 1f };
        _wallCreeperTickAccumulator = 0f;
        _wallCreeperJustHit = false;
        _wallCreeperPrevCollideX = false;
        _wallCreeperPrevCollideY = false;
        _wallCreeperPrevCollideZ = false;
        _wallCreeperOldVelocityPx = Vector3.Zero;
        WallCreeperProjectilesFired = 0;
        WallCreeperAttackThresholdOverride = -1;
        WallCreeperHitRollOverride = -1;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static Vector3 WallCreeperSnap8(Vector3 value) =>
        new((int)(value.X / WallCreeperGridPx) * WallCreeperGridPx,
            (int)(value.Y / WallCreeperGridPx) * WallCreeperGridPx,
            (int)(value.Z / WallCreeperGridPx) * WallCreeperGridPx);

    private static void WallCreeperSteerAxis(ref float velocity, float desired, float accel)
    {
        if (velocity < desired)
        {
            velocity += accel;
            if (velocity < 0f && desired > 0f)
                velocity += accel;
        }
        else if (velocity > desired)
        {
            velocity -= accel;
            if (velocity > 0f && desired < 0f)
                velocity -= accel;
        }
    }

    private static void WallCreeperDampAndClamp(ref float component)
    {
        if (component > WallCreeperNoLosDampThresholdPx ||
            component < -WallCreeperNoLosDampThresholdPx)
            component *= WallCreeperNoLosDamp;
        if (component > WallCreeperVelocityCapPx)
            component = WallCreeperVelocityCapPx;
        else if (component < -WallCreeperVelocityCapPx)
            component = -WallCreeperVelocityCapPx;
    }

    /// <summary>One fixed 60 Hz AI_040 tick (pure).</summary>
    public static WallCreeperAi040State StepWallCreeperAi040State(WallCreeperAi040State state,
        WallCreeperAi040Kind kind, WallCreeperAi040Context ctx)
    {
        state.SpawnProjectile = false;
        state.ReverseTransformRequested = false;
        if (kind == WallCreeperAi040Kind.None) return state;

        if (state.Direction == 0f) state.Direction = 1f;
        if (state.DirectionZ == 0f) state.DirectionZ = 1f;

        float maxSpeed = kind switch
        {
            WallCreeperAi040Kind.JungleCreeper => WallCreeperJungleSpeedPx,
            WallCreeperAi040Kind.DesertScorpion => WallCreeperScorpionSpeedPx,
            _ => WallCreeperBaseSpeedPx,
        };
        float accel = kind switch
        {
            WallCreeperAi040Kind.JungleCreeper => WallCreeperJungleAccelPx,
            WallCreeperAi040Kind.DesertScorpion => WallCreeperScorpionAccelPx,
            _ => WallCreeperBaseAccelPx,
        };

        Vector3 desired;
        if (!ctx.TargetAvailable)
        {
            // Vanilla dead-player fallback: direction * maxSpeed/2, -maxSpeed/2
            // (Terraria Y-down => upward in Godot Y-up).
            desired = new Vector3(state.Direction * maxSpeed * 0.5f, maxSpeed * 0.5f, 0f);
        }
        else
        {
            Vector3 snappedSelf = WallCreeperSnap8(ctx.SelfCenterPx);
            Vector3 snappedPlayer = WallCreeperSnap8(ctx.PlayerCenterPx);
            Vector3 delta = snappedPlayer - snappedSelf;
            float distance = delta.Length();
            if (distance <= 0.0001f)
            {
                desired = state.VelocityPx;
            }
            else
            {
                desired = delta / distance * maxSpeed;
                if (Mathf.Abs(delta.X) > 0.0001f)
                    state.Direction = delta.X > 0f ? 1f : -1f;
                if (Mathf.Abs(delta.Z) > 0.0001f)
                    state.DirectionZ = delta.Z > 0f ? 1f : -1f;
            }
        }

        bool canHit = ctx.TargetAvailable && ctx.CanHitPlayer;
        if (!canHit)
        {
            state.Ai0 += 1f;
            if (state.Ai0 > 0f)
                state.VelocityPx.Y -= WallCreeperNoLosOscillationPx;
            else
                state.VelocityPx.Y += WallCreeperNoLosOscillationPx;

            float horizontalSign =
                state.Ai0 < -WallCreeperNoLosAi0Limit || state.Ai0 > WallCreeperNoLosAi0Limit
                    ? 1f
                    : -1f;
            Vector3 horizontal = new(
                ctx.PlayerCenterPx.X - ctx.SelfCenterPx.X,
                0f,
                ctx.PlayerCenterPx.Z - ctx.SelfCenterPx.Z);
            horizontal = horizontal.LengthSquared() > 1e-8f
                ? horizontal.Normalized()
                : new Vector3(1f, 0f, 0f);
            state.VelocityPx += horizontal *
                (WallCreeperNoLosOscillationPx * horizontalSign);

            if (state.Ai0 > WallCreeperNoLosAi0Reset)
                state.Ai0 = -WallCreeperNoLosAi0Reset;

            state.VelocityPx += desired * WallCreeperNoLosDesiredFactor;
            state.Rotation = Mathf.Atan2(-state.VelocityPx.Y,
                new Vector2(state.VelocityPx.X, state.VelocityPx.Z).Length());
            WallCreeperDampAndClamp(ref state.VelocityPx.X);
            WallCreeperDampAndClamp(ref state.VelocityPx.Y);
            WallCreeperDampAndClamp(ref state.VelocityPx.Z);
        }
        else
        {
            WallCreeperSteerAxis(ref state.VelocityPx.X, desired.X, accel);
            WallCreeperSteerAxis(ref state.VelocityPx.Y, desired.Y, accel);
            WallCreeperSteerAxis(ref state.VelocityPx.Z, desired.Z, accel);
            state.Rotation = Mathf.Atan2(-desired.Y,
                new Vector2(desired.X, desired.Z).Length());
        }
        if (kind == WallCreeperAi040Kind.DesertScorpion)
            state.Rotation += Mathf.Pi / 2f;

        if (ctx.CollideX)
        {
            state.VelocityPx.X = ctx.OldVelocityPx.X * WallCreeperBounceFactor;
            if (state.Direction == -1f && state.VelocityPx.X > 0f &&
                state.VelocityPx.X < WallCreeperMinBounceX)
                state.VelocityPx.X = WallCreeperMinBounceX;
            if (state.Direction == 1f && state.VelocityPx.X < 0f &&
                state.VelocityPx.X > -WallCreeperMinBounceX)
                state.VelocityPx.X = -WallCreeperMinBounceX;
        }
        if (ctx.CollideZ)
        {
            // 3D extension mirroring vanilla collideX on the Z horizontal axis.
            state.VelocityPx.Z = ctx.OldVelocityPx.Z * WallCreeperBounceFactor;
            if (state.DirectionZ == -1f && state.VelocityPx.Z > 0f &&
                state.VelocityPx.Z < WallCreeperMinBounceX)
                state.VelocityPx.Z = WallCreeperMinBounceX;
            if (state.DirectionZ == 1f && state.VelocityPx.Z < 0f &&
                state.VelocityPx.Z > -WallCreeperMinBounceX)
                state.VelocityPx.Z = -WallCreeperMinBounceX;
        }
        if (ctx.CollideY)
        {
            state.VelocityPx.Y = ctx.OldVelocityPx.Y * WallCreeperBounceFactor;
            if (state.VelocityPx.Y > 0f &&
                state.VelocityPx.Y < WallCreeperMinBounceY)
                state.VelocityPx.Y = WallCreeperBounceResetY;
            if (state.VelocityPx.Y < 0f &&
                state.VelocityPx.Y > -WallCreeperMinBounceY)
                state.VelocityPx.Y = -WallCreeperBounceResetY;
        }

        bool expertAttackKind = kind is WallCreeperAi040Kind.BlackRecluse or
            WallCreeperAi040Kind.JungleCreeper;
        if (ctx.ExpertMode && expertAttackKind && ctx.TargetAvailable && ctx.CanHitPlayer)
        {
            state.LocalAi0 += 1f;
            if (ctx.JustHit)
            {
                state.LocalAi0 -= ctx.HitCooldownRoll;
                if (state.LocalAi0 < 0f)
                    state.LocalAi0 = 0f;
            }
            if (state.LocalAi0 > ctx.AttackThresholdRoll)
            {
                state.LocalAi0 = 0f;
                state.SpawnProjectile = true;
            }
        }

        // NPC.cs 25168-25194: wall forms revert to their ground form when
        // localAI[1] == 0, the ground form cannot stick to walls, and the
        // transformed hitbox fits; cooldown resets 12 and is NOT decremented
        // on the transform tick because the type becomes a ground form.
        if (state.LocalAi1 == 0f && ctx.GroundTransformAvailable)
        {
            state.ReverseTransformRequested = true;
            state.LocalAi1 = Enemy.Ai003FighterWallTransformCooldownTicks;
        }
        else if (state.LocalAi1 > 0f)
        {
            state.LocalAi1 = Mathf.Max(0f, state.LocalAi1 - 1f);
        }
        return state;
    }

    private bool WallCreeperCanHit(Vector3 from, Vector3 to)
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

    private void TickWallCreeperAi040(float dt)
    {
        if (!_wallCreeperAi040Active || IsDead || dt <= 0f) return;
        _wallCreeperTickAccumulator += dt * 60f;
        int steps = (int)_wallCreeperTickAccumulator;
        if (steps <= 0) return;
        _wallCreeperTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepWallCreeperRuntimeTick();
        }
    }

    private void StepWallCreeperRuntimeTick()
    {
        Player? target = Player;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 self = GlobalPosition;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        int attackThreshold = expert
            ? (WallCreeperAttackThresholdOverride >= 0
                ? WallCreeperAttackThresholdOverride
                : GD.RandRange(WallCreeperExpertAttackMinRoll, WallCreeperExpertAttackMaxRoll - 1))
            : 0;
        int hitRoll = WallCreeperHitRollOverride >= 0
            ? WallCreeperHitRollOverride
            : GD.RandRange(WallCreeperExpertHitMinRoll, WallCreeperExpertHitMaxRoll - 1);
        bool justHit = _wallCreeperJustHit;
        _wallCreeperJustHit = false;
        string groundTypeId = GroundTypeIdForWallCreeperKind(_wallCreeperKind);
        bool groundTransformAvailable =
            !string.IsNullOrEmpty(groundTypeId) &&
            !Ai003CanStickToWalls() &&
            Ai003WallTransformSpaceAvailable(groundTypeId);

        var ctx = new WallCreeperAi040Context
        {
            SelfCenterPx = self / WallCreeperPixel,
            PlayerCenterPx = playerCenter / WallCreeperPixel,
            TargetAvailable = targetAvailable,
            CanHitPlayer = targetAvailable && WallCreeperCanHit(self, playerCenter),
            ExpertMode = expert,
            JustHit = justHit,
            AttackThresholdRoll = attackThreshold,
            HitCooldownRoll = hitRoll,
            CollideX = _wallCreeperPrevCollideX,
            CollideY = _wallCreeperPrevCollideY,
            CollideZ = _wallCreeperPrevCollideZ,
            OldVelocityPx = _wallCreeperOldVelocityPx,
            GroundTransformAvailable = groundTransformAvailable,
        };
        _wallCreeperState = StepWallCreeperAi040State(_wallCreeperState, _wallCreeperKind, ctx);
        if (_wallCreeperState.SpawnProjectile && target != null)
            SpawnWallCreeperSpit(target, playerCenter);
        if (_wallCreeperState.ReverseTransformRequested)
        {
            ApplyWallCreeperGroundTransform(groundTypeId);
            return;
        }

        _wallCreeperOldVelocityPx = _wallCreeperState.VelocityPx;
        var collision = MoveAndCollide(_wallCreeperState.VelocityPx * WallCreeperPixel);
        _wallCreeperPrevCollideX = false;
        _wallCreeperPrevCollideY = false;
        _wallCreeperPrevCollideZ = false;
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            if ((normal.Y > 0f && _wallCreeperState.VelocityPx.Y < 0f) ||
                (normal.Y < 0f && _wallCreeperState.VelocityPx.Y > 0f))
            {
                _wallCreeperState.VelocityPx.Y = 0f;
                _wallCreeperPrevCollideY = true;
            }
            return;
        }
        if (Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z))
        {
            if ((normal.X > 0f && _wallCreeperState.VelocityPx.X < 0f) ||
                (normal.X < 0f && _wallCreeperState.VelocityPx.X > 0f))
            {
                _wallCreeperState.VelocityPx.X = 0f;
                _wallCreeperPrevCollideX = true;
            }
        }
        else
        {
            if ((normal.Z > 0f && _wallCreeperState.VelocityPx.Z < 0f) ||
                (normal.Z < 0f && _wallCreeperState.VelocityPx.Z > 0f))
            {
                _wallCreeperState.VelocityPx.Z = 0f;
                _wallCreeperPrevCollideZ = true;
            }
        }
    }

    private void SpawnWallCreeperSpit(Player target, Vector3 targetCenter)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 dir = targetCenter - GlobalPosition;
        dir = dir.LengthSquared() > 1e-8f ? dir.Normalized() : new Vector3(1f, 0f, 0f);
        Vector3 velocityWorld = dir * (WallCreeperProjectileSpeedPx * WallCreeperPixel * 60f);
        int damage = ResolveAi003CreeperRecluseShotDamage(
            Player?.MainScene?.WorldDifficulty);
        var projectile = spawner.SpawnHostileProjectile(
            GlobalPosition,
            velocityWorld,
            new Color(0.55f, 0.85f, 0.35f),
            damage,
            0.18f,
            WallCreeperProjectileLifeSeconds,
            target,
            "Projectile_472",
            WallCreeperProjectileFrames,
            WallCreeperProjectilePixelSize,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.HomingTurnRatePerSecond = 0f;
        projectile.HitBuffId = "Venom";
        projectile.HitBuffDurationSeconds =
            GD.RandRange(WallCreeperVenomMinTicks, WallCreeperVenomMaxTicks - 1) / 60f;
        projectile.HitBuffChance = 1f;
        WallCreeperProjectilesFired++;
    }

    public void ResetWallCreeperStateForTest()
    {
        _wallCreeperState = new WallCreeperAi040State { Direction = 1f, DirectionZ = 1f };
        _wallCreeperTickAccumulator = 0f;
        _wallCreeperJustHit = false;
        _wallCreeperPrevCollideX = false;
        _wallCreeperPrevCollideY = false;
        _wallCreeperPrevCollideZ = false;
        _wallCreeperOldVelocityPx = Vector3.Zero;
        _wallCreeperGroundTransforms = 0;
        WallCreeperProjectilesFired = 0;
        WallCreeperAttackThresholdOverride = -1;
        WallCreeperHitRollOverride = -1;
    }

    public void SetWallCreeperStateForTest(float ai0, float localAi0, float localAi1,
        Vector3 velocityPx, float direction = 1f, float directionZ = 1f)
    {
        _wallCreeperState = new WallCreeperAi040State
        {
            Ai0 = ai0,
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            VelocityPx = velocityPx,
            Direction = direction,
            DirectionZ = directionZ,
        };
    }

    public void SetWallCreeperCooldownForTest(float localAi1) =>
        _wallCreeperState.LocalAi1 = localAi1;

    public void TriggerWallCreeperHitForTest() => _wallCreeperJustHit = true;

    public void AdvanceWallCreeperForTest(int ticks)
    {
        if (!_wallCreeperAi040Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepWallCreeperRuntimeTick();
        }
    }
}
