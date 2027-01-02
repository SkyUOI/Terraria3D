using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_009 Solar Flare 516 runtime (SetDefaults 12982-12995:
/// 1 HP / 0 DEF / 100 DMG / knockBackResist 0, 26x26, aiStyle 9,
/// noGravity, noTileCollide=false, alpha 0; AI style 9 18227-18350;
/// frame animation 59393-59405; HitEffect death dust 69311).
/// Spawned by Drakomire 415 at ai2 == -18 / -26 / -34. Each tick fades
/// alpha +40 up to >=220, initializes a random fan velocity 6..10 px/tick
/// toward the player on ai0 == 0, self-destructs on tile collision or within
/// 20 px of the player center, rotates 0.1*direction per tick, and homes with
/// velocity = (velocity*14 + dir*(speed + 1/12)) / 15, multiplying x1.05
/// while below 6 px/tick.
/// </summary>
public partial class LunarEnemy
{
    public const float LunarAi009BaseKnockbackResist = 0f;
    public const float LunarAi009AlphaStep = 40f;
    public const float LunarAi009AlphaFadeStartLimit = 220f;
    public const float LunarAi009InitialSpeedMinPx = 6f;
    public const float LunarAi009InitialSpeedRangePx = 4f;
    public const float LunarAi009RotationRandomMax = 1.5707964f;
    public const float LunarAi009RotationOffset = -0.7853982f;
    public const float LunarAi009InitialUpwardClampPx = 0.2f;
    public const float LunarAi009CollisionExplodeDistancePx = 20f;
    public const float LunarAi009RotationStep = 0.1f;
    public const float LunarAi009VelocityBlendOldWeight = 14f;
    public const float LunarAi009VelocityBlendDivisor = 15f;
    public const float LunarAi009HomingSpeedBiasPx = 1f / 12f;
    public const float LunarAi009MinSpeedPx = 6f;
    public const float LunarAi009MinSpeedBoost = 1.05f;
    public const int LunarAi009FrameCount = 4;
    public const float LunarAi009FrameStepTicks = 3f;
    public const int LunarAi009DustTypeMain = 6;
    public const int LunarAi009DustTypeGlow = 259;
    public const int LunarAi009DeathDustCount = 20;

    public struct LunarAi009SolarFlareState
    {
        public float Ai0;
        public float LocalAi1;
        public int FrameIndex;
        public float FrameCounter;
        public float Alpha;
        public float RotationRadians;
        public int Direction;
        public Vector3 VelocityPx; // Godot X/up/Z pixels per tick
        public bool CollideX;
        public bool CollideY;
        public bool ExplodeTriggered;
        public bool InitializedThisTick;
        public bool FrameAdvanced;
    }

    public struct LunarAi009SolarFlareContext
    {
        public bool TargetAvailable;
        public Vector3 ToTargetCenterPx; // Godot delta in pixels
        public float TargetCenterDistancePx;
        public float RotateRandA;
        public float RotateRandB;
        public float InitialSpeedRand;
        public int InitialFrameRand;
        public int FrameCounterRand;
    }

    private static Vector2 LunarAi009RotateScreen(Vector2 value, float radians)
    {
        float c = Mathf.Cos(radians);
        float s = Mathf.Sin(radians);
        return new Vector2(value.X * c - value.Y * s,
            value.X * s + value.Y * c);
    }

    /// <summary>One fixed 60 Hz vanilla AI_009 / 516 tick (pure).</summary>
    public static LunarAi009SolarFlareState StepLunarAi009SolarFlareState(
        LunarAi009SolarFlareState state,
        in LunarAi009SolarFlareContext ctx)
    {
        state.ExplodeTriggered = false;
        state.InitializedThisTick = false;
        state.FrameAdvanced = false;

        if (state.Alpha < LunarAi009AlphaFadeStartLimit)
            state.Alpha += LunarAi009AlphaStep;

        if (state.Ai0 == 0f)
        {
            state.Ai0 = 1f;
            state.InitializedThisTick = true;
            // Terraria Y-down screen coordinates, converted from Godot Y-up.
            Vector2 screen = new(ctx.ToTargetCenterPx.X,
                -ctx.ToTargetCenterPx.Y);
            if (!ctx.TargetAvailable || screen.LengthSquared() < 0.000001f)
                screen = new Vector2(0f, -1f); // -Vector2.UnitY (up)
            else
                screen = screen.Normalized();
            float randomAngle =
                (ctx.RotateRandA - ctx.RotateRandB) *
                    LunarAi009RotationRandomMax +
                LunarAi009RotationOffset;
            screen = LunarAi009RotateScreen(screen, randomAngle);
            if (screen.Y > LunarAi009InitialUpwardClampPx)
                screen.Y = LunarAi009InitialUpwardClampPx;
            float speed = LunarAi009InitialSpeedMinPx +
                ctx.InitialSpeedRand * LunarAi009InitialSpeedRangePx;
            screen *= speed;
            // Convert screen Y-down velocity back to Godot Y-up.
            state.VelocityPx = new Vector3(screen.X, -screen.Y, 0f);
        }

        bool hit = state.CollideX || state.CollideY ||
            (ctx.TargetAvailable &&
             ctx.TargetCenterDistancePx <
                LunarAi009CollisionExplodeDistancePx);
        if (hit)
            state.ExplodeTriggered = true;

        // Terraria EncourageDespawn(100) is handled by the caller as a hook;
        // it does not alter the per-tick flare trajectory.

        state.RotationRadians += LunarAi009RotationStep * state.Direction;

        Vector3 homing = Vector3.Zero;
        if (ctx.TargetAvailable &&
            ctx.ToTargetCenterPx.LengthSquared() > 0.000001f)
            homing = ctx.ToTargetCenterPx.Normalized();
        else if (ctx.TargetAvailable)
            homing = new Vector3(state.Direction, 0f, 0f);
        if (homing.LengthSquared() < 0.000001f)
            homing = new Vector3(state.Direction, 0f, 0f);
        if (state.VelocityPx.LengthSquared() > 0.00000001f ||
            homing.LengthSquared() > 0.00000001f)
        {
            float speed = state.VelocityPx.Length();
            Vector3 blended = (state.VelocityPx *
                    LunarAi009VelocityBlendOldWeight +
                homing * (speed + LunarAi009HomingSpeedBiasPx)) /
                LunarAi009VelocityBlendDivisor;
            if (blended.Length() < LunarAi009MinSpeedPx)
                blended *= LunarAi009MinSpeedBoost;
            state.VelocityPx = blended;
        }

        if (state.LocalAi1 == 0f)
        {
            state.LocalAi1 = 1f;
            state.FrameIndex = ((ctx.InitialFrameRand % 3) + 3) % 3;
            state.FrameCounter += ((ctx.FrameCounterRand % 3) + 3) % 3;
        }
        state.FrameCounter += 1f;
        if (state.FrameCounter > LunarAi009FrameStepTicks)
        {
            state.FrameCounter = 0f;
            state.FrameIndex++;
            if (state.FrameIndex > LunarAi009FrameCount - 1)
                state.FrameIndex = 0;
            state.FrameAdvanced = true;
        }
        return state;
    }

    private bool _lunarAi009SolarFlareActive;
    private LunarAi009SolarFlareState _lunarAi009State;
    private float _lunarAi009Accumulator;
    private int _lunarAi009Explosions;
    private int _lunarAi009EncourageDespawnCalls;
    private bool _lunarAi009EncourageDespawnFlag;
    private Vector3 _lunarAi009LastMoveWorld;

    public bool IsLunarAi009SolarFlare => _lunarAi009SolarFlareActive;
    public float LunarAi009Ai0 => _lunarAi009State.Ai0;
    public float LunarAi009LocalAi1 => _lunarAi009State.LocalAi1;
    public int LunarAi009FrameIndex => _lunarAi009State.FrameIndex;
    public float LunarAi009FrameCounter => _lunarAi009State.FrameCounter;
    public float LunarAi009Alpha => _lunarAi009State.Alpha;
    public float LunarAi009RotationRadians => _lunarAi009State.RotationRadians;
    public int LunarAi009Direction => _lunarAi009State.Direction;
    public Vector3 LunarAi009VelocityPx => _lunarAi009State.VelocityPx;
    public bool LunarAi009CollideX => _lunarAi009State.CollideX;
    public bool LunarAi009CollideY => _lunarAi009State.CollideY;
    public bool LunarAi009ExplodedThisTick { get; private set; }
    public int LunarAi009Explosions => _lunarAi009Explosions;
    public int LunarAi009EncourageDespawnCalls =>
        _lunarAi009EncourageDespawnCalls;
    public bool LunarAi009EncourageDespawnActive =>
        _lunarAi009EncourageDespawnFlag;
    public Vector3 LunarAi009LastMoveWorld =>
        _lunarAi009LastMoveWorld;

    private void ConfigureLunarAi009SolarFlare()
    {
        _lunarAi009SolarFlareActive = TypeId is "SolarFlare" or
            "LunarEnemy_516";
        if (!_lunarAi009SolarFlareActive) return;
        AddToGroup("enemy");
        EnsureLunarNpcRuntimeId();
        IsFlying = true;
        CollisionMask = 1;
        CollisionLayer = 1;
        if (Health != null)
        {
            // Repository Health.KnockbackResistance is inverted: 1 - vanilla
            // knockBackResist 0 => 1 (immune to knockback displacement).
            Health.KnockbackResistance = 1f -
                LunarAi009BaseKnockbackResist;
        }
        _lunarAi009State = new LunarAi009SolarFlareState
        {
            Direction = 1,
        };
        _lunarAi009Accumulator = 0f;
        _lunarAi009Explosions = 0;
        _lunarAi009EncourageDespawnCalls = 0;
        _lunarAi009EncourageDespawnFlag = false;
        _lunarAi009LastMoveWorld = Vector3.Zero;
        LunarAi009ExplodedThisTick = false;
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
        {
            sprite.SpriteName = "NPC_516";
            sprite.TotalFrames = LunarAi009FrameCount;
            sprite.IdleFrame = 0;
            sprite.WalkStartFrame = 0;
            sprite.WalkFrameCount = LunarAi009FrameCount - 1;
            sprite.PixelWorldSize = 0.042f;
            sprite.BottomOffsetY = -0.50f;
            sprite.AlwaysAnimate = false;
            sprite.ShowFrame(0);
        }
    }

    private Player? ResolveLunarAi009Player()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private bool TryTickLunarAi009SolarFlare(float dt)
    {
        if (!_lunarAi009SolarFlareActive || IsDead) return false;
        if (dt <= 0f) return true;
        _lunarAi009Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi009Accumulator);
        if (steps <= 0) return true;
        _lunarAi009Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi009RuntimeTick();
            if (IsDead || IsQueuedForDeletion()) return true;
        }
        return true;
    }

    private void StepLunarAi009RuntimeTick()
    {
        Player? target = ResolveLunarAi009Player();
        bool targetAvailable = target != null &&
            GodotObject.IsInstanceValid(target);
        Vector3 toTargetPx = Vector3.Zero;
        float distancePx = 99999f;
        if (targetAvailable && target != null)
        {
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            toTargetPx = delta / Enemy.Ai003FighterPixel;
            distancePx = toTargetPx.Length();
        }
        if (_lunarAi009State.Direction == 0)
        {
            int dir = 1;
            if (targetAvailable && target != null &&
                target.GlobalPosition.X < GlobalPosition.X)
                dir = -1;
            _lunarAi009State.Direction = dir;
        }
        var ctx = new LunarAi009SolarFlareContext
        {
            TargetAvailable = targetAvailable,
            ToTargetCenterPx = toTargetPx,
            TargetCenterDistancePx = distancePx,
            RotateRandA = (float)GD.RandRange(0.0, 1.0),
            RotateRandB = (float)GD.RandRange(0.0, 1.0),
            InitialSpeedRand = (float)GD.RandRange(0.0, 1.0),
            InitialFrameRand = GD.RandRange(0, 2),
            FrameCounterRand = GD.RandRange(0, 2),
        };
        _lunarAi009State = StepLunarAi009SolarFlareState(
            _lunarAi009State, in ctx);
        LunarAi009ExplodedThisTick = _lunarAi009State.ExplodeTriggered;
        _lunarAi009EncourageDespawnCalls++;
        _lunarAi009EncourageDespawnFlag = true;
        RequestLunarDespawnEncourage(100);

        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.ShowFrame(_lunarAi009State.FrameIndex);

        if (_lunarAi009State.ExplodeTriggered)
        {
            ExplodeLunarAi009SolarFlare();
            return;
        }

        Vector3 move = _lunarAi009State.VelocityPx *
            Enemy.Ai003FighterPixel;
        _lunarAi009LastMoveWorld = move;
        var collision = MoveAndCollide(move);
        _lunarAi009State.CollideX = false;
        _lunarAi009State.CollideY = false;
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (Mathf.Abs(normal.X) > 0.5f ||
                Mathf.Abs(normal.Z) > 0.5f)
                _lunarAi009State.CollideX = true;
            if (Mathf.Abs(normal.Y) > 0.5f)
                _lunarAi009State.CollideY = true;
            if (!_lunarAi009State.CollideX && !_lunarAi009State.CollideY)
                _lunarAi009State.CollideX = true;
        }
        Velocity = _lunarAi009State.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    private void ExplodeLunarAi009SolarFlare()
    {
        _lunarAi009Explosions++;
        LunarAi009ExplodedThisTick = true;
        var health = Health;
        if (health != null && !health.IsDead)
            health.ApplyTrueDamage(9999);
        else
            QueueFree();
    }

    public void ResetLunarAi009StateForTest()
    {
        _lunarAi009State = new LunarAi009SolarFlareState
        {
            Direction = 1,
        };
        _lunarAi009Accumulator = 0f;
        _lunarAi009Explosions = 0;
        _lunarAi009EncourageDespawnCalls = 0;
        _lunarAi009EncourageDespawnFlag = false;
        _lunarAi009LastMoveWorld = Vector3.Zero;
        LunarAi009ExplodedThisTick = false;
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.ShowFrame(0);
    }

    public void SetLunarAi009StateForTest(float ai0, float localAi1,
        int frameIndex, float frameCounter, float alpha, float rotation,
        int direction, Vector3 velocityPx, bool collideX = false,
        bool collideY = false)
    {
        _lunarAi009State = new LunarAi009SolarFlareState
        {
            Ai0 = ai0,
            LocalAi1 = localAi1,
            FrameIndex = frameIndex,
            FrameCounter = frameCounter,
            Alpha = alpha,
            RotationRadians = rotation,
            Direction = direction == 0 ? 1 : direction,
            VelocityPx = velocityPx,
            CollideX = collideX,
            CollideY = collideY,
        };
    }

    public void SetLunarAi009StateSimpleForTest(float ai0, float localAi1,
        float alpha, int direction, Vector3 velocityPx) =>
        SetLunarAi009StateForTest(ai0, localAi1, 0, 0f, alpha, 0f,
            direction, velocityPx);

    public void AdvanceLunarAi009ForTest(int ticks)
    {
        if (!_lunarAi009SolarFlareActive || IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi009RuntimeTick();
        }
    }
}
