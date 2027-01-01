using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_026_Unicorns (NPC.cs 52560-53018) for the two Celestial Pillar
/// ground variants: NPC 410 Twinkle (StardustTwinkle) and NPC 423 Evolution
/// Beast (NebulaBeast). Shared stuck counter ai[3] (wrong-way pre-increment
/// plus main increment, 30 limit, 300 reset, close &lt;200 reset, justHit reset,
/// direction flip after two stalled floor ticks), speed caps 6 (Twinkle) /
/// 10 (Evolution Beast), acceleration 0.2 px/tick, wrong-way damping
/// *0.9 / *0.85, floor over-speed velocity *0.8, obstacle jumps
/// 8.5/7.5/7/6 px/tick, gravity 0.3 px/tick^2 capped at 10 px/tick.
/// Twinkle: ai[1] increments to 240 or when standing on the floor with a
/// living player &lt;800 px away, above the enemy, and within 20 px horizontally;
/// then fires three upward Projectile 538 shards (damage 50) and despawns.
/// Evolution Beast: ai[1] increments to 180 while grounded within 500 px to
/// enter ai[2]=1 charge windup; while charging horizontal velocity *= 0.7
/// and is zeroed under 0.5 px/tick, at ai[1]==30 it fires Projectile 575
/// (50 Classic / 35 Expert) backward at 7 px/tick from 20 px behind, and at
/// ai[1]&gt;=60 rolls a 320..600 tick cooldown stored as negative ai[1].
/// Otherwise, while grounded within 100 px and moving &gt;3 px/tick toward the
/// player it hops +4 px/tick. 2D X maps to the 3D horizontal heading and Y to
/// Godot Y-up; Z extends the horizontal plane.
/// </summary>
public partial class LunarEnemy
{
    public enum LunarAi026Kind
    {
        None,
        StardustTwinkle,
        NebulaBeast,
    }

    public struct LunarAi026State
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading;    // horizontal XZ unit vector
        public int Direction;
        public int SpriteDirection;
        public int DirectionY;     // Terraria sign: -1 up, +1 down
        public bool SpawnProjectile;
        public int ProjectileKind;
        public Vector3 ProjectileOriginOffsetPx;
        public Vector3 ProjectileVelocityPx;
        public bool DespawnRequested;
        public bool ChargeStarted;
    }

    public struct LunarAi026Context
    {
        public Vector3 ToPlayerPx;
        public bool TargetAvailable;
        public bool OnFloor;
        public bool Wet;
        public bool Moved;
        public bool JustHit;
        public float ObstacleJumpPx;
        public int CooldownRoll;
    }

    public const float LunarAi026Pixel = 0.03125f;
    public const float LunarAi026StuckLimit = 30f;
    public const float LunarAi026StuckReset = 300f;
    public const float LunarAi026CloseResetDistancePx = 200f;
    public const float LunarAi026StardustMaxSpeedPx = 6f;
    public const float LunarAi026NebulaMaxSpeedPx = 10f;
    public const float LunarAi026AccelPx = 0.2f;
    public const float LunarAi026StardustWrongWayDamp = 0.9f;
    public const float LunarAi026NebulaWrongWayDamp = 0.85f;
    public const float LunarAi026OverSpeedDamp = 0.8f;
    public const float LunarAi026GravityPx = 0.3f;
    public const float LunarAi026MaxFallPx = 10f;
    public const float LunarAi026CloseHopDistancePx = 100f;
    public const float LunarAi026CloseHopMinSpeedPx = 3f;
    public const float LunarAi026CloseHopPowerPx = 4f;
    public const float LunarAi026StardustExplodeTicks = 240f;
    public const float LunarAi026StardustTriggerRangePx = 800f;
    public const float LunarAi026StardustTriggerWindowPx = 20f;
    public const int LunarAi026StardustProjectileDamage = 50;
    public const int LunarAi026StardustProjectileCount = 3;
    public const float LunarAi026StardustProjectileLifeSeconds = 2f;
    public const float LunarAi026StardustProjectilePixelSize = 0.03125f;
    public const float LunarAi026NebulaChargeTriggerTicks = 180f;
    public const float LunarAi026NebulaChargeRangePx = 500f;
    public const float LunarAi026NebulaChargeDamp = 0.7f;
    public const float LunarAi026NebulaChargeStopPx = 0.5f;
    public const float LunarAi026NebulaFireTick = 30f;
    public const float LunarAi026NebulaChargeEndTick = 60f;
    public const int LunarAi026NebulaCooldownMinTicks = 320;
    public const int LunarAi026NebulaCooldownMaxTicks = 600;
    public const int LunarAi026NebulaProjectileDamageClassic = 50;
    public const int LunarAi026NebulaProjectileDamageExpert = 35;
    public const float LunarAi026NebulaProjectileLifeSeconds = 7f;
    public const float LunarAi026NebulaProjectilePixelSize = 0.03125f;
    public const float LunarAi026NebulaProjectileFps = 12f;
    public const float LunarAi026NebulaProjectileSpeedPx = 5f;
    public const float LunarAi026NebulaProjectileHomingTurnRate = 6f;
    public const float LunarAi026NebulaProjectileHomingMinDistancePx = 40f;
    public const float LunarAi026NebulaProjectileBackOffsetPx = 20f;
    public const float LunarAi026NebulaProjectileBackSpeedPx = 7f;
    public const float LunarAi026StardustWidthPx = 22f;
    public const float LunarAi026StardustHeightPx = 22f;
    public const float LunarAi026NebulaWidthPx = 50f;
    public const float LunarAi026NebulaHeightPx = 44f;

    private bool _lunarAi026Active;
    private LunarAi026Kind _lunarAi026Kind;
    private LunarAi026State _lunarAi026State;
    private float _lunarAi026TickAccumulator;
    private bool _lunarAi026HasLastPos;
    private Vector3 _lunarAi026LastPos;
    private bool _lunarAi026JustHit;

    public bool IsLunarAi026 => _lunarAi026Active;
    public bool IsLunarAi026StardustTwinkle => _lunarAi026Kind == LunarAi026Kind.StardustTwinkle;
    public bool IsLunarAi026NebulaBeast => _lunarAi026Kind == LunarAi026Kind.NebulaBeast;
    public LunarAi026Kind LunarAi026KindValue => _lunarAi026Kind;
    public float LunarAi026Ai0 => _lunarAi026State.Ai0;
    public float LunarAi026Ai1 => _lunarAi026State.Ai1;
    public float LunarAi026Ai2 => _lunarAi026State.Ai2;
    public float LunarAi026Ai3 => _lunarAi026State.Ai3;
    public Vector3 LunarAi026VelocityPx => _lunarAi026State.VelocityPx;
    public Vector3 LunarAi026Heading => _lunarAi026State.Heading;
    public int LunarAi026Direction => _lunarAi026State.Direction;
    public int LunarAi026DirectionY => _lunarAi026State.DirectionY;
    public int LunarAi026ProjectilesFired { get; private set; }
    public int LunarAi026Despawns { get; private set; }
    public int LunarAi026ChargesStarted { get; private set; }

    private void ConfigureLunarAi026()
    {
        _lunarAi026Kind = TypeId switch
        {
            "StardustTwinkle" => LunarAi026Kind.StardustTwinkle,
            "NebulaBeast" => LunarAi026Kind.NebulaBeast,
            _ => LunarAi026Kind.None,
        };
        _lunarAi026Active = _lunarAi026Kind != LunarAi026Kind.None;
        if (!_lunarAi026Active) return;
        _lunarAi026State = new LunarAi026State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            SpriteDirection = 1,
            DirectionY = 1,
        };
        _lunarAi026TickAccumulator = 0f;
        _lunarAi026HasLastPos = false;
        _lunarAi026LastPos = GlobalPosition;
        _lunarAi026JustHit = false;
        LunarAi026ProjectilesFired = 0;
        LunarAi026Despawns = 0;
        LunarAi026ChargesStarted = 0;
        CollisionMask = 1; // grounded CharacterBody collisions for AI_026 walkers
        IsFlying = false;
    }

    /// <summary>One fixed 60 Hz AI_026 tick for StardustTwinkle/NebulaBeast (pure).</summary>
    public static LunarAi026State StepLunarAi026State(LunarAi026State state,
        LunarAi026Kind kind, LunarAi026Context ctx)
    {
        state.SpawnProjectile = false;
        state.ProjectileKind = 0;
        state.ProjectileOriginOffsetPx = Vector3.Zero;
        state.ProjectileVelocityPx = Vector3.Zero;
        state.DespawnRequested = false;
        state.ChargeStarted = false;
        if (kind == LunarAi026Kind.None) return state;

        if (state.Heading.LengthSquared() < 1e-8f)
            state.Heading = new Vector3(state.Direction < 0 ? -1f : 1f, 0f, 0f);
        if (state.Direction == 0) state.Direction = 1;
        if (state.SpriteDirection == 0) state.SpriteDirection = state.Direction;
        if (state.DirectionY == 0) state.DirectionY = 1;

        Vector3 toPlayer = ctx.ToPlayerPx;
        float dist = toPlayer.Length();
        Vector3 flat = new(toPlayer.X, 0f, toPlayer.Z);
        float flatLength = flat.Length();
        Vector3 targetHeading = ctx.TargetAvailable && flatLength > 0.0001f
            ? flat / flatLength
            : state.Heading;
        Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        float speedAlong = horiz.Dot(state.Heading);
        bool onFloor = ctx.OnFloor;

        bool wrongWay = onFloor && speedAlong < -0.0001f;
        if (wrongWay)
            state.Ai3 += 1f;
        bool stuckIncrement = !ctx.Moved || state.Ai3 >= LunarAi026StuckLimit || wrongWay;
        bool flag3 = false;
        if (stuckIncrement)
        {
            state.Ai3 += 1f;
            flag3 = true;
        }
        else if (state.Ai3 > 0f)
        {
            state.Ai3 -= 1f;
        }
        if (state.Ai3 > LunarAi026StuckReset)
            state.Ai3 = 0f;
        if (ctx.JustHit)
            state.Ai3 = 0f;
        if (ctx.TargetAvailable && dist < LunarAi026CloseResetDistancePx && !flag3)
            state.Ai3 = 0f;

        bool skipAccel = false;
        if (kind == LunarAi026Kind.StardustTwinkle)
        {
            state.Ai1 += 1f;
            bool flag5 = state.Ai1 >= LunarAi026StardustExplodeTicks;
            if (!flag5 && ctx.TargetAvailable &&
                Mathf.Abs(state.VelocityPx.Y) < 0.0001f &&
                dist < LunarAi026StardustTriggerRangePx &&
                toPlayer.Y > 0f &&
                flatLength < LunarAi026StardustTriggerWindowPx)
                flag5 = true;
            if (flag5)
            {
                state.SpawnProjectile = true;
                state.ProjectileKind = 538;
                state.DespawnRequested = true;
                return state;
            }
        }
        else if (kind == LunarAi026Kind.NebulaBeast)
        {
            if (state.Ai2 == 1f)
            {
                state.Ai1 += 1f;
                horiz *= LunarAi026NebulaChargeDamp;
                if (horiz.Length() < LunarAi026NebulaChargeStopPx)
                    horiz = Vector3.Zero;
                if (state.Ai1 == LunarAi026NebulaFireTick)
                {
                    state.SpawnProjectile = true;
                    state.ProjectileKind = 575;
                    Vector3 back = -state.Heading;
                    state.ProjectileOriginOffsetPx =
                        back * LunarAi026NebulaProjectileBackOffsetPx;
                    state.ProjectileVelocityPx =
                        back * LunarAi026NebulaProjectileBackSpeedPx;
                }
                if (state.Ai1 >= LunarAi026NebulaChargeEndTick)
                {
                    int roll = ctx.CooldownRoll >= LunarAi026NebulaCooldownMinTicks &&
                        ctx.CooldownRoll <= LunarAi026NebulaCooldownMaxTicks
                        ? ctx.CooldownRoll
                        : LunarAi026NebulaCooldownMinTicks;
                    state.Ai1 = -roll;
                    state.Ai2 = 0f;
                }
            }
            else
            {
                state.Ai1 += 1f;
                if (ctx.TargetAvailable &&
                    state.Ai1 >= LunarAi026NebulaChargeTriggerTicks &&
                    dist < LunarAi026NebulaChargeRangePx && onFloor)
                {
                    skipAccel = true;
                    state.Ai1 = 0f;
                    state.Ai2 = 1f;
                    state.ChargeStarted = true;
                }
                else if (ctx.TargetAvailable && onFloor &&
                    Mathf.Abs(state.VelocityPx.Y) < 0.0001f &&
                    dist < LunarAi026CloseHopDistancePx &&
                    horiz.Dot(targetHeading) > LunarAi026CloseHopMinSpeedPx)
                {
                    state.VelocityPx.Y += LunarAi026CloseHopPowerPx;
                }
            }
        }

        if (state.Ai3 < LunarAi026StuckLimit)
        {
            if (ctx.TargetAvailable && flatLength > 0.0001f)
            {
                state.Heading = targetHeading;
                state.Direction = toPlayer.X < 0f ? -1 : 1;
            }
            state.SpriteDirection = state.Direction;
            state.DirectionY = toPlayer.Y > 0f ? -1 : 1;
        }
        else
        {
            if (horiz.LengthSquared() < 1e-8f)
            {
                if (onFloor)
                {
                    state.Ai0 += 1f;
                    if (state.Ai0 >= 2f)
                    {
                        state.Heading = -state.Heading;
                        state.Direction = -state.Direction;
                        state.SpriteDirection = state.Direction;
                        state.Ai0 = 0f;
                    }
                }
            }
            else
            {
                state.Ai0 = 0f;
            }
            state.DirectionY = -1;
            if (state.Direction == 0) state.Direction = 1;
        }
        if (state.Heading.LengthSquared() < 1e-8f)
            state.Heading = new Vector3(state.Direction < 0 ? -1f : 1f, 0f, 0f);

        speedAlong = horiz.Dot(state.Heading);
        if (!skipAccel && (onFloor || ctx.Wet || speedAlong >= 0f))
        {
            float maxSpeed = kind == LunarAi026Kind.StardustTwinkle
                ? LunarAi026StardustMaxSpeedPx
                : LunarAi026NebulaMaxSpeedPx;
            if (speedAlong < 0f)
            {
                horiz *= kind == LunarAi026Kind.StardustTwinkle
                    ? LunarAi026StardustWrongWayDamp
                    : LunarAi026NebulaWrongWayDamp;
                speedAlong = horiz.Dot(state.Heading);
            }
            if (Mathf.Abs(speedAlong) > maxSpeed)
            {
                if (onFloor)
                {
                    horiz *= LunarAi026OverSpeedDamp;
                    state.VelocityPx.Y *= LunarAi026OverSpeedDamp;
                }
            }
            else if (speedAlong < maxSpeed)
            {
                horiz += state.Heading * LunarAi026AccelPx;
                float newSpeed = horiz.Dot(state.Heading);
                if (newSpeed > maxSpeed)
                    horiz -= state.Heading * (newSpeed - maxSpeed);
            }
        }
        state.VelocityPx.X = horiz.X;
        state.VelocityPx.Z = horiz.Z;

        float currentSpeed = new Vector3(state.VelocityPx.X, 0f, state.VelocityPx.Z)
            .Dot(state.Heading);
        if (ctx.ObstacleJumpPx > 0f && onFloor && currentSpeed > 0.05f &&
            Mathf.Abs(state.VelocityPx.Y) < 0.0001f)
            state.VelocityPx.Y = ctx.ObstacleJumpPx;

        // Vanilla applies gravity after AI right before collision movement.
        if (state.VelocityPx.Y > 0f)
        {
            state.VelocityPx.Y = Mathf.Max(0f, state.VelocityPx.Y - LunarAi026GravityPx);
        }
        else if (!onFloor)
        {
            state.VelocityPx.Y -= LunarAi026GravityPx;
            if (state.VelocityPx.Y < -LunarAi026MaxFallPx)
                state.VelocityPx.Y = -LunarAi026MaxFallPx;
        }
        else
        {
            state.VelocityPx.Y = 0f;
        }
        return state;
    }

    private float LunarAi026WidthPx => _lunarAi026Kind == LunarAi026Kind.NebulaBeast
        ? LunarAi026NebulaWidthPx
        : LunarAi026StardustWidthPx;

    private float LunarAi026HeightPx => _lunarAi026Kind == LunarAi026Kind.NebulaBeast
        ? LunarAi026NebulaHeightPx
        : LunarAi026StardustHeightPx;

    private float ProbeLunarAi026ObstacleJump()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return 0f;
        Vector3 heading = _lunarAi026State.Heading;
        if (heading.LengthSquared() < 0.0001f) return 0f;
        float speedPx = Mathf.Abs(new Vector3(
            _lunarAi026State.VelocityPx.X, 0f, _lunarAi026State.VelocityPx.Z)
            .Dot(heading));
        if (speedPx < 0.05f) return 0f;
        float aheadPx = LunarAi026WidthPx * 0.5f + 2f + speedPx * 5f;
        Vector3 feet = GlobalPosition - Vector3.Up * (LunarAi026HeightPx * 0.5f * LunarAi026Pixel);
        Vector3 probe = feet + heading * (aheadPx * LunarAi026Pixel);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0f;
        bool Solid(float up)
        {
            Vector3I cell = FluidSystem.WorldToCell(probe + Vector3.Up * up);
            return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        }
        if (Solid(1.0f))
            return Solid(1.5f) ? 8.5f : 7.5f;
        if (Solid(0.5f))
            return 7f;
        if (Solid(0.05f))
            return 6f;
        return 0f;
    }

    private bool TryTickLunarAi026(float dt)
    {
        if (!_lunarAi026Active || IsDead) return false;
        _lunarAi026TickAccumulator += dt * 60f;
        int steps = (int)_lunarAi026TickAccumulator;
        if (steps <= 0) return true;
        _lunarAi026TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool justHit = _lunarAi026JustHit;
        _lunarAi026JustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !IsInsideTree()) return true;
            StepLunarAi026RuntimeTick(justHit && i == 0);
            if (IsDead || IsQueuedForDeletion() || !IsInsideTree()) return true;
        }
        _lunarAi026LastPos = GlobalPosition;
        _lunarAi026HasLastPos = true;
        float scale = LunarAi026Pixel * 60f;
        Velocity = _lunarAi026State.VelocityPx * scale;
        MoveAndSlide();
        _lunarAi026State.VelocityPx = Velocity / scale;
        return true;
    }

    private void StepLunarAi026RuntimeTick(bool justHit)
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toPlayerPx = Vector3.Zero;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            toPlayerPx = (targetCenter - GlobalPosition) / LunarAi026Pixel;
        }
        var world = Player?.MainScene;
        bool wet = world?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
        bool onFloor = IsOnFloor();
        bool moved = _lunarAi026HasLastPos &&
            new Vector2(GlobalPosition.X - _lunarAi026LastPos.X,
                GlobalPosition.Z - _lunarAi026LastPos.Z).LengthSquared() > 0.000004f;
        float obstacleJump = onFloor ? ProbeLunarAi026ObstacleJump() : 0f;
        int cooldownRoll = _lunarAi026Kind == LunarAi026Kind.NebulaBeast &&
            _lunarAi026State.Ai2 == 1f && _lunarAi026State.Ai1 >= 59f
            ? GD.RandRange(LunarAi026NebulaCooldownMinTicks, LunarAi026NebulaCooldownMaxTicks)
            : 0;
        var ctx = new LunarAi026Context
        {
            ToPlayerPx = toPlayerPx,
            TargetAvailable = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            Moved = moved,
            JustHit = justHit,
            ObstacleJumpPx = obstacleJump,
            CooldownRoll = cooldownRoll,
        };
        _lunarAi026State = StepLunarAi026State(_lunarAi026State, _lunarAi026Kind, ctx);
        if (_lunarAi026State.ChargeStarted)
            LunarAi026ChargesStarted++;
        if (_lunarAi026State.SpawnProjectile)
            SpawnLunarAi026Projectile(targetValid ? target : null, _lunarAi026State);
        if (_lunarAi026State.DespawnRequested)
        {
            LunarAi026Despawns++;
            QueueFree();
        }
    }

    private void SpawnLunarAi026Projectile(Player? target, LunarAi026State state)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        if (state.ProjectileKind == 538)
        {
            for (int k = 0; k < LunarAi026StardustProjectileCount; k++)
            {
                float xRoll = (float)GD.RandRange(-1.0, 1.0);
                float phi = (float)GD.RandRange(0.0, Mathf.Tau);
                Vector3 horizontal = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi)) * xRoll;
                float vyUpPx = 4f + 10f * (float)GD.RandRange(0.0, 1.0);
                Vector3 velocityPx = horizontal + new Vector3(0f, vyUpPx, 0f);
                var projectile = spawner.SpawnHostileProjectile(
                    GlobalPosition,
                    velocityPx * LunarAi026Pixel * 60f,
                    new Color(0.8f, 0.9f, 1f),
                    LunarAi026StardustProjectileDamage,
                    0.2f,
                    LunarAi026StardustProjectileLifeSeconds,
                    target,
                    "Projectile_538",
                    1,
                    LunarAi026StardustProjectilePixelSize,
                    8f,
                    false,
                    TypeId,
                    this);
                if (projectile == null) continue;
                projectile.VanillaProjectile538 = true;
                LunarAi026ProjectilesFired++;
            }
        }
        else if (state.ProjectileKind == 575)
        {
            string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
            bool expert = difficulty is "Expert" or "Master" or "Legendary";
            int damage = expert ? LunarAi026NebulaProjectileDamageExpert :
                LunarAi026NebulaProjectileDamageClassic;
            Vector3 origin = GlobalPosition + state.ProjectileOriginOffsetPx *
                LunarAi026Pixel;
            var projectile = spawner.SpawnHostileProjectile(
                origin,
                state.ProjectileVelocityPx * LunarAi026Pixel * 60f,
                new Color(0.7f, 0.35f, 1f),
                damage,
                0.35f,
                LunarAi026NebulaProjectileLifeSeconds,
                target,
                "Projectile_575",
                4,
                LunarAi026NebulaProjectilePixelSize,
                LunarAi026NebulaProjectileFps,
                true,
                TypeId,
                this);
            if (projectile == null) return;
            projectile.ArcGravity = 0f;
            projectile.DragPerSecond = 0f;
            projectile.HomingDelaySeconds = 0f;
            projectile.HomingTurnRatePerSecond = LunarAi026NebulaProjectileHomingTurnRate;
            projectile.HomingTargetSpeed = LunarAi026NebulaProjectileSpeedPx *
                LunarAi026Pixel * 60f;
            projectile.HomingMinDistance =
                LunarAi026NebulaProjectileHomingMinDistancePx * LunarAi026Pixel;
            LunarAi026ProjectilesFired++;
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        if (_lunarAi039Active)
        {
            _lunarAi039JustHit = true;
            float scale = Enemy.TortoisePixel * 60f;
            _lunarAi039State.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi026Active)
        {
            _lunarAi026JustHit = true;
            float scale = LunarAi026Pixel * 60f;
            _lunarAi026State.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi074Active)
        {
            float scale = LunarAi074Pixel * 60f;
            _lunarAi074State.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003LarvaActive)
        {
            _lunarAi003LarvaJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003LarvaState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003SoldierActive)
        {
            _lunarAi003SoldierJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003SoldierState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003SolenianActive)
        {
            _lunarAi003SolenianJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003SolenianState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003HornetActive)
        {
            _lunarAi003HornetJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003HornetState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003HornetQueenActive)
        {
            _lunarAi003HornetQueenJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003HornetQueenState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003RiflemanActive)
        {
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003RiflemanState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003PredictorActive)
        {
            _lunarAi003PredictorJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003PredictorState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003TwinklePopperActive)
        {
            _lunarAi003TwinklePopperJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003TwinklePopperState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003DrakanianActive)
        {
            _lunarAi003DrakanianJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003DrakanianState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003StargazerActive)
        {
            _lunarAi003StargazerJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003StargazerState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi003DrakomireActive)
        {
            _lunarAi003DrakomireJustHit = true;
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi003DrakomireState.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi006Active)
        {
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi006State.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        if (_lunarAi006CrawltipedeSegmentActive)
        {
            if (_lunarAi006CrawltipedeIsTail)
            {
                _lunarAi006CrawltipedeTailJustHit = true;
                ApplyLunarAi006CrawltipedeTailDamage(amount);
            }
            Velocity = Vector3.Zero;
        }
        if (_lunarAi075Active)
        {
            Velocity = Vector3.Zero;
        }
        if (_lunarAi009SolarFlareActive)
        {
            float scale = Enemy.Ai003FighterPixel * 60f;
            _lunarAi009State.VelocityPx = Velocity / scale;
            Velocity = Vector3.Zero;
        }
        base.OnDamage(amount, knockbackDir, knockbackForce);
    }

    public void ResetLunarAi026StateForTest(Vector3 heading, Vector3 velocityPx)
    {
        _lunarAi026State = new LunarAi026State
        {
            Heading = heading.LengthSquared() > 0.0001f
                ? new Vector3(heading.X, 0f, heading.Z).Normalized()
                : new Vector3(1f, 0f, 0f),
            Direction = heading.X < 0f ? -1 : 1,
            SpriteDirection = heading.X < 0f ? -1 : 1,
            DirectionY = 1,
            VelocityPx = velocityPx,
        };
        _lunarAi026TickAccumulator = 0f;
        _lunarAi026HasLastPos = false;
        _lunarAi026LastPos = GlobalPosition;
        _lunarAi026JustHit = false;
        LunarAi026ProjectilesFired = 0;
        LunarAi026Despawns = 0;
        LunarAi026ChargesStarted = 0;
    }

    public void SetLunarAi026StateForTest(float ai0, float ai1, float ai2, float ai3,
        Vector3 velocityPx, Vector3 heading) =>
        SetLunarAi026StateWithLastPosForTest(ai0, ai1, ai2, ai3, velocityPx, heading,
            false, Vector3.Zero);

    public void SetLunarAi026StateWithLastPosForTest(float ai0, float ai1, float ai2,
        float ai3, Vector3 velocityPx, Vector3 heading, bool hasLastPos, Vector3 lastPos)
    {
        _lunarAi026State.Ai0 = ai0;
        _lunarAi026State.Ai1 = ai1;
        _lunarAi026State.Ai2 = ai2;
        _lunarAi026State.Ai3 = ai3;
        _lunarAi026State.VelocityPx = velocityPx;
        _lunarAi026State.Heading = heading.LengthSquared() > 0.0001f
            ? new Vector3(heading.X, 0f, heading.Z).Normalized()
            : new Vector3(1f, 0f, 0f);
        _lunarAi026State.Direction = _lunarAi026State.Heading.X < 0f ? -1 : 1;
        _lunarAi026State.SpriteDirection = _lunarAi026State.Direction;
        _lunarAi026HasLastPos = hasLastPos;
        _lunarAi026LastPos = lastPos;
    }

    public void AdvanceLunarAi026ForTest(int ticks)
    {
        if (!_lunarAi026Active) return;
        bool justHit = _lunarAi026JustHit;
        _lunarAi026JustHit = false;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion() || !IsInsideTree()) return;
            StepLunarAi026RuntimeTick(justHit && i == 0);
            if (IsDead || IsQueuedForDeletion() || !IsInsideTree()) return;
        }
        _lunarAi026LastPos = GlobalPosition;
        _lunarAi026HasLastPos = true;
        float scale = LunarAi026Pixel * 60f;
        Velocity = _lunarAi026State.VelocityPx * scale;
        MoveAndSlide();
        _lunarAi026State.VelocityPx = Velocity / scale;
    }
}
