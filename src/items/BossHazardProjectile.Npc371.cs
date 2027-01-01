using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla NPC 371 Detonating Bubble (NPC.cs SetDefaults 11419-11432, AI_070
/// 29404-29469) for Duke Fishron's NPC_371 bubble hazards. Pure state uses
/// Godot 3D pixel/tick velocity (Y-up); 2D screen X/Y mapping:
/// velocity.X/Z world horizontal, velocity.Y = -screen velocity.Y.
/// First tick: ai[3] random scale 0.8..1.2 and velocity toward player with
/// +-100 px jitter at (165..265)/15 px/tick (11..17.67).
/// Each tick: velocity = (velocity*40 + toTarget*20)/41; scale=ai[3];
/// alpha=50; velocity.X = (v*50 + windSpeedCurrent*2 + rand(-10..10)*0.1)/51;
/// velocity.Y Godot = (v*50 + 0.25 - rand(-10..10)*0.2)/51; if moving
/// screen-down (Godot y<0) add +0.04 up; 40px-inflated bubble rect intersect
/// player sets ai[0]=1, ai[1]=4; ai[0]==0 ai[1]++ at >=150 also sets fuse;
/// ai[0]==1 decrements ai[1] then finishes at <=0 (life=0 active=false).
/// justHit or ai[0]==1: dontTakeDamage, 100x100 body, EncourageDespawn(3).
/// </summary>
public partial class BossHazardProjectile
{
    public const float Npc371Pixel = 0.03125f;
    public const float Npc371WidthPx = 36f;
    public const float Npc371HeightPx = 36f;
    public const float Npc371BodyInflatePx = 40f;
    public const float Npc371FuseTicks = 150f;
    public const float Npc371FuseCountdown = 4f;
    public const float Npc371AlphaFloor = 50f;
    public const float Npc371SpeedBlendOld = 40f;
    public const float Npc371SpeedBlendNew = 20f;
    public const float Npc371SpeedBlendDenom = 41f;

    public struct Npc371State
    {
        public float Ai0;        // 0 drifting, 1 fuse/exploding
        public float Ai1;        // fuse timer
        public float Ai3;        // random scale 0.8..1.2
        public float Alpha;      // clamped to 50 by AI
        public Vector3 VelocityPx; // Godot 3D pixels/tick (Y up)
        public bool Finished;    // life=0 active=false
        public bool Invulnerable; // justHit or ai0==1
        public bool DespawnEncouraged;
        public float HitboxWidthPx;
        public float HitboxHeightPx;
    }

    public struct Npc371Context
    {
        public Vector3 TargetDeltaPx;
        public Vector3 InitialJitterPx;
        public float InitialSpeedPx;
        public float Scale;
        public float WindSpeedCurrent;
        public float JitterXPx;
        public float JitterYScreenPx;
        public bool FirstTick;
        public bool PlayerInInflatedRect;
        public bool JustHit;
    }

    public bool VanillaNpc371 { get; private set; }
    public float Npc371Ai0 => _npc371State.Ai0;
    public float Npc371Ai1 => _npc371State.Ai1;
    public float Npc371Scale => _npc371State.Ai3;
    public float Npc371Alpha => _npc371State.Alpha;
    public Vector3 Npc371VelocityPx => _npc371State.VelocityPx;
    public bool Npc371Finished => _npc371State.Finished;
    public bool Npc371Invulnerable => _npc371State.Invulnerable;
    public bool Npc371DespawnEncouraged => _npc371State.DespawnEncouraged;
    public float Npc371HitboxWidthPx => _npc371State.HitboxWidthPx;
    public float Npc371HitboxHeightPx => _npc371State.HitboxHeightPx;
    public int Npc371Ticks { get; private set; }

    private Npc371State _npc371State;
    private float _npc371Accumulator;

    /// <summary>One fixed 60 Hz vanilla AI_070 tick for NPC 371.</summary>
    public static Npc371State StepNpc371State(Npc371State state, in Npc371Context ctx)
    {
        state.Finished = false;
        state.Invulnerable = false;
        state.DespawnEncouraged = false;
        state.HitboxWidthPx = Npc371WidthPx;
        state.HitboxHeightPx = Npc371HeightPx;

        if (ctx.FirstTick)
        {
            state.Ai3 = ctx.Scale;
            Vector3 initial = ctx.TargetDeltaPx + ctx.InitialJitterPx;
            float initialLength = initial.Length();
            Vector3 initialDir = initialLength > 0.000001f
                ? initial / initialLength
                : Vector3.Down;
            state.VelocityPx = initialDir * ctx.InitialSpeedPx;
        }

        Vector3 targetDir = Vector3.Zero;
        float targetLength = ctx.TargetDeltaPx.Length();
        if (targetLength > 0.000001f)
            targetDir = ctx.TargetDeltaPx / targetLength;

        state.VelocityPx = (state.VelocityPx * Npc371SpeedBlendOld +
            targetDir * Npc371SpeedBlendNew) / Npc371SpeedBlendDenom;

        // scale = ai[3]; alpha -= 30; if alpha < 50 alpha = 50; alpha = 50.
        state.Alpha -= 30f;
        if (state.Alpha < Npc371AlphaFloor) state.Alpha = Npc371AlphaFloor;
        state.Alpha = Npc371AlphaFloor;

        // Vanilla wind/jitter X and Y blends. Godot Y is -vanilla screen Y.
        state.VelocityPx.X = (state.VelocityPx.X * 50f +
            ctx.WindSpeedCurrent * 2f + ctx.JitterXPx) / 51f;
        state.VelocityPx.Y = (state.VelocityPx.Y * 50f +
            0.25f - ctx.JitterYScreenPx) / 51f;
        if (state.VelocityPx.Y < 0f)
            state.VelocityPx.Y += 0.04f;

        if (state.Ai0 == 0f && ctx.PlayerInInflatedRect)
        {
            state.Ai0 = 1f;
            state.Ai1 = Npc371FuseCountdown;
        }
        if (state.Ai0 == 0f)
        {
            state.Ai1 += 1f;
            if (state.Ai1 >= Npc371FuseTicks)
            {
                state.Ai0 = 1f;
                state.Ai1 = Npc371FuseCountdown;
            }
        }
        if (state.Ai0 == 1f)
        {
            state.Ai1 -= 1f;
            if (state.Ai1 <= 0f)
            {
                state.Finished = true;
                return state;
            }
        }
        if (ctx.JustHit || state.Ai0 == 1f)
        {
            state.Invulnerable = true;
            state.HitboxWidthPx = 100f;
            state.HitboxHeightPx = 100f;
            state.DespawnEncouraged = true;
        }
        return state;
    }

    public void ConfigureVanillaNpc371()
    {
        if (VanillaNpc371) return;
        VanillaNpc371 = true;
        _npc371State = new Npc371State
        {
            Ai0 = 0f,
            Ai1 = 0f,
            Ai3 = 1f,
            Alpha = 255f,
            VelocityPx = Vector3.Zero,
            HitboxWidthPx = Npc371WidthPx,
            HitboxHeightPx = Npc371HeightPx,
        };
        _npc371Accumulator = 0f;
        Npc371Ticks = 0;
    }

    private float Npc371PixelWorld() =>
        SpritePixelWorldSize > 0.0001f ? SpritePixelWorldSize : Npc371Pixel;

    private static bool Npc371PlayerRectOverlap(Vector3 deltaPx,
        float bubbleWidthPx, float bubbleHeightPx)
    {
        float halfW = bubbleWidthPx * 0.5f + Npc371BodyInflatePx + 10f;
        float halfH = bubbleHeightPx * 0.5f + Npc371BodyInflatePx + 21f;
        float horizontal = new Vector2(deltaPx.X, deltaPx.Z).Length();
        return horizontal < halfW && Mathf.Abs(deltaPx.Y) < halfH;
    }

    private void StepVanillaNpc371Runtime(float dt)
    {
        if (!VanillaNpc371) ConfigureVanillaNpc371();
        if (dt <= 0f) return;
        _npc371Accumulator += dt * 60f;
        int steps = (int)_npc371Accumulator;
        if (steps <= 0) return;
        _npc371Accumulator -= steps;
        if (steps > 10) steps = 10;
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc371Tick()) return;
        }
    }

    private bool StepVanillaNpc371Tick()
    {
        float pxWorld = Npc371PixelWorld();
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var target = TargetPlayer;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 targetCenter = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        Vector3 deltaPx = (targetCenter - GlobalPosition) / pxWorld;
        bool firstTick = Npc371Ticks == 0;
        float scale = GD.RandRange(80, 120) / 100f;
        float speed = GD.RandRange(165, 265) / 15f;
        int jitterInitX = GD.RandRange(-100, 100);
        int jitterInitY = GD.RandRange(-100, 100);
        Vector3 initialJitter = new(jitterInitX, -jitterInitY, 0f);
        float wind = main?.WorldEvents?.WindSpeedCurrent ?? 0f;
        float jitterX = GD.RandRange(-10, 10) * 0.1f;
        float jitterYScreen = GD.RandRange(-10, 10) * 0.2f;
        bool overlap = targetValid &&
            Npc371PlayerRectOverlap(deltaPx, _npc371State.HitboxWidthPx,
                _npc371State.HitboxHeightPx);
        var ctx = new Npc371Context
        {
            TargetDeltaPx = deltaPx,
            InitialJitterPx = initialJitter,
            InitialSpeedPx = speed,
            Scale = scale,
            WindSpeedCurrent = wind,
            JitterXPx = jitterX,
            JitterYScreenPx = jitterYScreen,
            FirstTick = firstTick,
            PlayerInInflatedRect = overlap,
            JustHit = false,
        };
        _npc371State = StepNpc371State(_npc371State, ctx);
        Npc371Ticks++;

        if (_sprite != null && GodotObject.IsInstanceValid(_sprite) &&
            _npc371State.Ai3 > 0.0001f)
            _sprite.Scale = Vector3.One * _npc371State.Ai3;

        if (_npc371State.Finished)
        {
            RecordImpact(GlobalPosition, false);
            PlayKillCueOnce();
            QueueFree();
            return false;
        }

        Vector3 motion = _npc371State.VelocityPx * pxWorld;
        GlobalPosition += motion;
        Velocity = _npc371State.VelocityPx * pxWorld * 60f;

        if (Damage > 0 && targetValid && target != null)
        {
            Vector3 center = target.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + Npc371WidthPx * 0.5f * pxWorld + 0.35f)
            {
                Vector3 dir = _npc371State.VelocityPx.LengthSquared() > 0.000001f
                    ? _npc371State.VelocityPx.Normalized()
                    : Vector3.Forward;
                target.TakeDamage(
                    target.BannerDamage(BannerSource, Damage, incoming: true),
                    dir, 3.5f, HitDamageType,
                    VanillaDeathMessages.ForHazardProjectile(this));
                if (!target.IsDead)
                    ApplyHitBuffs(target);
                RecordImpact(GlobalPosition, true);
            }
        }
        return true;
    }

    public void SetNpc371StateForTest(float ai0, float ai1, float scale,
        Vector3 velocityPx, bool firstTick = false)
    {
        if (!VanillaNpc371) ConfigureVanillaNpc371();
        _npc371State.Ai0 = ai0;
        _npc371State.Ai1 = ai1;
        _npc371State.Ai3 = scale;
        _npc371State.Alpha = Npc371AlphaFloor;
        _npc371State.VelocityPx = velocityPx;
        _npc371State.Finished = false;
        _npc371State.HitboxWidthPx = Npc371WidthPx;
        _npc371State.HitboxHeightPx = Npc371HeightPx;
        Npc371Ticks = firstTick ? 0 : 1;
        _npc371Accumulator = 0f;
    }

    public void SetNpc371TicksForTest(int ticks) => Npc371Ticks = Math.Max(0, ticks);

    public void AdvanceNpc371ForTest(int ticks)
    {
        if (!VanillaNpc371) ConfigureVanillaNpc371();
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc371Tick()) return;
        }
    }
}
