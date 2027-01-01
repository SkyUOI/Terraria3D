using System;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla NPC-like Lunatic Cultist hazards:
/// - Ancient Light 522 (NPC.cs SetDefaults 13340-13353, AI_100 33800-33867):
///   first tick initializes velocity from ai[2]/ai[3] with dust; rotation is
///   atan2(vY,vX)-pi/2; ai[0] increments each tick, velocity rotates by ai[1]
///   after 60 ticks, scales by 0.98 after 120 ticks, stops below 0.2 px/tick;
///   vertical velocity exactly 0 triggers ai[0]=-1 and a five-tick fade.
/// - Ancient Doom 523 (SetDefaults 13354-13370, AI_101 33868-33940):
///   owner NPC 439 life thresholds raise ai[1] increment 1/2/3; scale grows
///   0..1 and alpha fades 255..0 over ai[1]/120; at ai[1] >= 420 spawns four
///   Projectile 593 shots at 4 px/tick and vanishes. Invalid/non-cultist owner
///   vanishes immediately (still running the vanilla growth/420 check first).
///
/// 2D side-view coordinates map to a 3D vertical plane at fixed Z for Ancient
/// Light (screen X = horizontal unit direction toward the target, screen Y down
/// = world -Y). Ancient Doom is stationary and its four 593 shots use a 3D
/// horizontal X/Z cardinal cross (documented 3D mapping deviation). Both are
/// hazard projectiles rather than damageable NPC entities.
/// </summary>
public partial class BossHazardProjectile
{
    public const float Npc522Pixel = 1f / 32f;
    public const float Npc522WidthPx = 26f;
    public const float Npc522HeightPx = 26f;
    public const float Npc522InitialSpeedPx = 8f;
    public const float Npc522FanStepRadians = MathF.PI * 2f / 25f;
    public const float Npc522FanSpanRadians = MathF.PI * 2f / 5f;
    public const float Npc522FadeTicks = 5f;
    public const float Npc522SpinMaxRadiansPerTick = 0.3f * MathF.PI * 2f / 60f;
    public const float Npc522WidthWorld = Npc522WidthPx * Npc522Pixel;
    public const float Npc522HalfWidthWorld = Npc522WidthWorld * 0.5f;

    public const int Npc523OwnerTypeId = 439;
    public const int Npc523RampTicks = 120;
    public const int Npc523DurationTicks = 420;
    public const int Npc523ProjectileId = 593;
    public const float Npc523ProjectileSpeedPx = 4f;
    public const float Npc523WidthPx = 42f;
    public const float Npc523HeightPx = 42f;

    public struct Npc522State
    {
        public float Ai0;
        public float Ai1; // spin per tick in radians
        public float Ai2; // initial velocity X
        public float Ai3; // initial velocity screen Y (down)
        public float LocalAi0;
        public float Alpha;
        public float Rotation;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public bool Finished;
        public bool InitialDust;
    }

    public struct Npc523State
    {
        public float Ai1;
        public float Scale;
        public float Alpha;
        public float LocalAi0;
        public float LocalAi1;
        public bool Finished;
        public bool SpawnProjectiles;
    }

    public struct Npc523OwnerContext
    {
        public bool OwnerActive;
        public bool OwnerIsLunaticCultist;
        public float OwnerLifeFraction;
    }

    public bool VanillaNpc522 { get; private set; }
    public float Npc522Ai0 => _npc522State.Ai0;
    public float Npc522Ai1 => _npc522State.Ai1;
    public float Npc522Ai2 => _npc522State.Ai2;
    public float Npc522Ai3 => _npc522State.Ai3;
    public float Npc522LocalAi0 => _npc522State.LocalAi0;
    public float Npc522Alpha => _npc522State.Alpha;
    public float Npc522RotationRadians => _npc522State.Rotation;
    public float Npc522VelocityXPx => _npc522State.VelocityXPx;
    public float Npc522VelocityYScreenPx => _npc522State.VelocityYScreenPx;
    public bool Npc522Finished => _npc522State.Finished;
    public bool Npc522InitialDust => _npc522State.InitialDust;
    public float Npc522HitboxWidthPx => Npc522WidthPx;
    public float Npc522HitboxHeightPx => Npc522HeightPx;
    public int Npc522Ticks { get; private set; }
    public int Npc522InitialDustBursts { get; private set; }

    public bool VanillaNpc523 { get; private set; }
    public float Npc523Ai1 => _npc523State.Ai1;
    public float Npc523Scale => _npc523State.Scale;
    public float Npc523Alpha => _npc523State.Alpha;
    public float Npc523LocalAi0 => _npc523State.LocalAi0;
    public float Npc523LocalAi1 => _npc523State.LocalAi1;
    public bool Npc523Finished => _npc523State.Finished;
    public int Npc523Ticks { get; private set; }
    public int Npc523ProjectileSpawns { get; private set; }
    public bool Npc523OwnerLinked =>
        _npc523Owner != null && GodotObject.IsInstanceValid(_npc523Owner);

    private Npc522State _npc522State;
    private float _npc522Accumulator;
    private Vector3 _npc522ScreenRight = Vector3.Right;
    private Npc523State _npc523State;
    private float _npc523Accumulator;
    private Boss? _npc523Owner;

    /// <summary>True when the two AI_100 termination conditions fire this tick.</summary>
    public static bool Npc522StartsFade(Npc522State state) =>
        state.VelocityYScreenPx == 0f && state.Ai0 >= 0f;

    /// <summary>One fixed 60 Hz vanilla AI_100 tick for NPC 522 Ancient Light.</summary>
    public static Npc522State StepNpc522State(Npc522State state)
    {
        state.Finished = false;
        state.InitialDust = false;

        if (state.VelocityYScreenPx == 0f && state.Ai0 >= 0f)
        {
            state.Ai0 = -1f;
            state.Ai1 = 0f;
            return state;
        }
        if (state.Ai0 == -1f)
        {
            state.VelocityXPx = 0f;
            state.VelocityYScreenPx = 0f;
            state.Ai1 += 1f;
            if (state.Ai1 >= Npc522FadeTicks)
                state.Finished = true;
            return state;
        }

        state.Rotation = MathF.Atan2(state.VelocityYScreenPx, state.VelocityXPx) -
            MathF.PI / 2f;

        if (state.LocalAi0 == 0f)
        {
            state.LocalAi0 = 1f;
            state.VelocityXPx = state.Ai2;
            state.VelocityYScreenPx = state.Ai3;
            state.InitialDust = true;
        }

        if (state.Ai0 >= 0f)
        {
            state.Ai0 += 1f;
            if (state.Ai0 > 60f)
            {
                float c = MathF.Cos(state.Ai1);
                float s = MathF.Sin(state.Ai1);
                float vx = state.VelocityXPx;
                float vy = state.VelocityYScreenPx;
                state.VelocityXPx = vx * c - vy * s;
                state.VelocityYScreenPx = vx * s + vy * c;
            }
            if (state.Ai0 > 120f)
            {
                state.VelocityXPx *= 0.98f;
                state.VelocityYScreenPx *= 0.98f;
            }
            float length = MathF.Sqrt(
                state.VelocityXPx * state.VelocityXPx +
                state.VelocityYScreenPx * state.VelocityYScreenPx);
            if (length < 0.2f)
            {
                state.VelocityXPx = 0f;
                state.VelocityYScreenPx = 0f;
            }
        }
        return state;
    }

    /// <summary>One fixed 60 Hz vanilla AI_101 tick for NPC 523 Ancient Doom.</summary>
    public static Npc523State StepNpc523State(Npc523State state,
        in Npc523OwnerContext ctx)
    {
        state.SpawnProjectiles = false;
        state.Finished = false;

        bool flag111 = !ctx.OwnerActive || !ctx.OwnerIsLunaticCultist;
        int increment = 1;
        if (ctx.OwnerIsLunaticCultist)
        {
            if (ctx.OwnerLifeFraction < 0.5f)
                increment = 2;
            if (ctx.OwnerLifeFraction < 0.25f)
                increment = 3;
        }

        state.Ai1 += increment;
        float progress = Mathf.Clamp(state.Ai1 / Npc523RampTicks, 0f, 1f);
        state.Scale = progress;
        state.Alpha = 255f - progress * 255f;
        state.LocalAi0 += MathF.PI / 60f;
        state.LocalAi1 = 0.25f +
            MathF.Cos(state.Ai1 * (MathF.PI * 2f) / 60f) * 0.25f;

        if (state.Ai1 >= Npc523DurationTicks)
        {
            flag111 = true;
            state.SpawnProjectiles = true;
        }
        if (flag111)
            state.Finished = true;
        return state;
    }

    /// <summary>Configure vanilla AI_100 for an Ancient Light 522 hazard.</summary>
    public void ConfigureVanillaNpc522(float spinPerTickRadians, float initialVxPx,
        float initialVyScreenPx, Vector3 screenRightWorld)
    {
        VanillaNpc522 = true;
        VanillaNpc523 = false;
        _npc522State = new Npc522State
        {
            Ai0 = 0f,
            Ai1 = spinPerTickRadians,
            Ai2 = initialVxPx,
            Ai3 = initialVyScreenPx,
            LocalAi0 = 0f,
            Alpha = 0f,
            Rotation = 0f,
            VelocityXPx = initialVxPx,
            VelocityYScreenPx = initialVyScreenPx,
            Finished = false,
            InitialDust = false,
        };
        _npc522ScreenRight = screenRightWorld.LengthSquared() > 0.0001f
            ? screenRightWorld.Normalized()
            : Vector3.Right;
        _npc522Accumulator = 0f;
        Npc522Ticks = 0;
        Npc522InitialDustBursts = 0;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
    }

    private void ConfigureVanillaNpc522FromCurrentVelocity()
    {
        float pxPerSecond = Npc522Pixel * 60f;
        Vector3 horizontal = new(Velocity.X, 0f, Velocity.Z);
        Vector3 screenRight = horizontal.LengthSquared() > 0.0001f
            ? horizontal.Normalized()
            : Vector3.Right;
        float vxPx = horizontal.Length() / pxPerSecond;
        float vyScreenPx = -Velocity.Y / pxPerSecond;
        float spin = (GD.Randf() - 0.5f) *
            Npc522SpinMaxRadiansPerTick;
        ConfigureVanillaNpc522(spin, vxPx, vyScreenPx, screenRight);
    }

    /// <summary>Configure vanilla AI_101 for an Ancient Doom 523 hazard.</summary>
    public void ConfigureVanillaNpc523(Boss? owner)
    {
        VanillaNpc523 = true;
        VanillaNpc522 = false;
        _npc523Owner = owner;
        _npc523State = new Npc523State
        {
            Ai1 = 0f,
            Scale = 0f,
            Alpha = 255f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            Finished = false,
            SpawnProjectiles = false,
        };
        _npc523Accumulator = 0f;
        Npc523Ticks = 0;
        Npc523ProjectileSpawns = 0;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Scale = new Vector3(0.001f, 0.001f, 0.001f);
    }

    private void StepVanillaNpc522Runtime(float dt)
    {
        if (!VanillaNpc522) return;
        if (dt <= 0f) return;
        _npc522Accumulator += dt * 60f;
        int steps = (int)_npc522Accumulator;
        if (steps <= 0) return;
        _npc522Accumulator -= steps;
        if (steps > 10) steps = 10;
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc522Tick()) return;
        }
    }

    private bool StepVanillaNpc522Tick()
    {
        _npc522State = StepNpc522State(_npc522State);
        Npc522Ticks++;
        if (_npc522State.InitialDust)
            Npc522InitialDustBursts++;

        if (_npc522State.Finished)
        {
            RecordImpact(GlobalPosition, false);
            PlayKillCueOnce();
            QueueFree();
            return false;
        }

        Vector3 stepWorld = (_npc522ScreenRight * _npc522State.VelocityXPx +
            Vector3.Down * _npc522State.VelocityYScreenPx) * Npc522Pixel;
        GlobalPosition += stepWorld;
        Velocity = stepWorld * 60f;

        if (Damage > 0 && TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.75f)
            {
                Vector3 dir = stepWorld.LengthSquared() > 0.000001f
                    ? stepWorld.Normalized()
                    : Vector3.Forward;
                TargetPlayer.TakeDamage(
                    TargetPlayer.BannerDamage(BannerSource, Damage, incoming: true),
                    dir, 3.5f, HitDamageType,
                    VanillaDeathMessages.ForHazardProjectile(this));
                if (!TargetPlayer.IsDead)
                    ApplyHitBuffs(TargetPlayer);
                RecordImpact(GlobalPosition, true);
            }
        }
        return true;
    }

    private void StepVanillaNpc523Runtime(float dt)
    {
        if (!VanillaNpc523) return;
        if (dt <= 0f) return;
        _npc523Accumulator += dt * 60f;
        int steps = (int)_npc523Accumulator;
        if (steps <= 0) return;
        _npc523Accumulator -= steps;
        if (steps > 10) steps = 10;
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc523Tick()) return;
        }
    }

    private bool StepVanillaNpc523Tick()
    {
        bool ownerExists = _npc523Owner != null &&
            GodotObject.IsInstanceValid(_npc523Owner);
        bool ownerActive = ownerExists && !_npc523Owner!.IsQueuedForDeletion() &&
            !Npc523OwnerIsDead(_npc523Owner);
        bool ownerIsCultist = ownerExists &&
            _npc523Owner!.TypeId == "LunaticCultist";
        float lifeFraction = 1f;
        if (ownerExists && _npc523Owner!.Health != null &&
            _npc523Owner.Health.MaxHealth > 0)
            lifeFraction = _npc523Owner.Health.CurrentHealth /
                (float)_npc523Owner.Health.MaxHealth;

        var ctx = new Npc523OwnerContext
        {
            OwnerActive = ownerActive,
            OwnerIsLunaticCultist = ownerIsCultist,
            OwnerLifeFraction = lifeFraction,
        };
        _npc523State = StepNpc523State(_npc523State, ctx);
        Npc523Ticks++;

        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            float scale = Mathf.Max(0.001f, _npc523State.Scale);
            _sprite.Scale = new Vector3(scale, scale, scale);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = Mathf.Max(0.05f, 1.35f * _npc523State.Scale);

        if (_npc523State.SpawnProjectiles)
            SpawnNpc523AncientDoomProjectiles();

        if (Damage > 0 && TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.75f)
            {
                TargetPlayer.TakeDamage(
                    TargetPlayer.BannerDamage(BannerSource, Damage, incoming: true),
                    Vector3.Up, 3.5f, HitDamageType,
                    VanillaDeathMessages.ForHazardProjectile(this));
                if (!TargetPlayer.IsDead)
                    ApplyHitBuffs(TargetPlayer);
                RecordImpact(GlobalPosition, true);
            }
        }

        if (_npc523State.Finished)
        {
            RecordImpact(GlobalPosition, false);
            PlayKillCueOnce();
            QueueFree();
            return false;
        }
        return true;
    }

    private static bool Npc523OwnerIsDead(Boss owner)
    {
        // Boss exposes IsDead through Entity; queued-for-deletion is checked separately.
        return !GodotObject.IsInstanceValid(owner) || owner.IsDead;
    }

    private void SpawnNpc523AncientDoomProjectiles()
    {
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true) return;
        float speedWorld = Npc523ProjectileSpeedPx * Npc522Pixel * 60f;
        Vector3[] directions =
        {
            Vector3.Right,
            Vector3.Left,
            Vector3.Forward,
            Vector3.Back,
        };
        foreach (Vector3 dir in directions)
        {
            var shot = spawner.SpawnHostileProjectile(
                GlobalPosition, dir * speedWorld, new Color(0.55f, 0.25f, 0.82f),
                Mathf.Max(1, Damage), 8f * Npc522Pixel, 5f, TargetPlayer,
                "Projectile_593", 4, 0.03f, 8f, false, BannerSource, this);
            if (shot != null)
                Npc523ProjectileSpawns++;
        }
    }

    public void SetNpc522StateForTest(float ai0, float ai1, float vxPx,
        float vyScreenPx)
    {
        if (!VanillaNpc522)
            ConfigureVanillaNpc522(ai1, vxPx, vyScreenPx, _npc522ScreenRight);
        _npc522State.Ai0 = ai0;
        _npc522State.Ai1 = ai1;
        _npc522State.Ai2 = vxPx;
        _npc522State.Ai3 = vyScreenPx;
        _npc522State.LocalAi0 = 1f;
        _npc522State.VelocityXPx = vxPx;
        _npc522State.VelocityYScreenPx = vyScreenPx;
        _npc522State.Finished = false;
        _npc522State.InitialDust = false;
        _npc522Accumulator = 0f;
        Npc522Ticks = 0;
    }

    public void AdvanceNpc522ForTest(int ticks)
    {
        if (!VanillaNpc522) ConfigureVanillaNpc522(0f, 0f, 1f, Vector3.Right);
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc522Tick()) return;
        }
    }

    public void SetNpc523Ai1ForTest(float ai1)
    {
        if (!VanillaNpc523) ConfigureVanillaNpc523(null);
        if (_npc523State.Finished) return;
        _npc523State.Ai1 = ai1;
        _npc523Accumulator = 0f;
    }

    public void AdvanceNpc523ForTest(int ticks)
    {
        if (!VanillaNpc523) ConfigureVanillaNpc523(null);
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepVanillaNpc523Tick()) return;
        }
    }
}
