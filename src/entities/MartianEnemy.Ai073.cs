using System;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_073 (NPC.cs 29587-29697) for Martian Turret 387. Pure state
/// uses vanilla screen pixels (X right, Y down). The 120-tick deploy phase
/// (ai[1] 0..120) is invulnerable, spins a light/dust focus, and fades in
/// during ai[1] 61..120; then the turret counts ai[0] toward 60 (resetting to
/// -120 while out of firing bounds or after firing, or -30 when just hit) and
/// fires Projectile 435 with the exact six-call random spread, speed 14 px/tick.
/// </summary>
public partial class MartianEnemy
{
    public const float Ai073Pixel = 0.03125f;
    public const float Ai073VelocityDamp = 0.93f;
    public const float Ai073VelocityStopPx = 0.1f;
    public const float Ai073FiringHalfWidthPx = 910f;
    public const float Ai073FiringHalfHeightPx = 550f;
    public const int Ai073DeployTicks = 120;
    public const int Ai073FadeStartTick = 60;
    public const float Ai073LightR = 0.1f;
    public const float Ai073LightG = 0.5f;
    public const float Ai073LightB = 0.7f;
    public const int Ai073AttackMax = 60;
    public const int Ai073AttackReset = -120;
    public const int Ai073JustHitReset = -30;
    public const float Ai073ShotSpeedPx = 14f;
    public const int Ai073NormalDamage = 35;
    public const float Ai073ExpertDamageMultiplier = 0.8f;
    public const int Ai073DustId = 226;
    public const float Ai073MuzzleUpPx = 10f;

    public struct Ai073State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public bool JustHit;
        public bool Invulnerable;
        public float Alpha;
        public float LightFactor;
        public float ChargeProgress;
        public float SpinAngle;
        public bool ShotRequested;
        public float ShotDirXPx;
        public float ShotDirYPx;
        public float ShotSpeedPx;
    }

    public struct Ai073Context
    {
        public bool TargetActiveAlive;
        public bool TargetInFiringBounds;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
    }

    public static Ai073State InitialAi073State(float centerXPx,
        float centerYPx) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Ai0 = 0f,
            Ai1 = 0f,
            Direction = 1,
            SpriteDirection = 1,
            Invulnerable = true,
        };

    public static bool Ai073InFiringBounds(float selfXPx, float selfYPx,
        float targetXPx, float targetYPx) =>
        MathF.Abs(selfXPx - targetXPx) <= Ai073FiringHalfWidthPx &&
        MathF.Abs(selfYPx - targetYPx) <= Ai073FiringHalfHeightPx;

    public static Ai073State StepAi073State(Ai073State state,
        in Ai073Context ctx, Func<int, int, int> nextInt)
    {
        state.ShotRequested = false;
        state.VelocityXPx *= Ai073VelocityDamp;
        if (state.VelocityXPx > -Ai073VelocityStopPx &&
            state.VelocityXPx < Ai073VelocityStopPx)
            state.VelocityXPx = 0f;
        state.SpriteDirection = state.Direction;

        bool flag75 = ctx.TargetActiveAlive && ctx.TargetInFiringBounds;
        if (state.Ai1 < Ai073DeployTicks)
        {
            state.Ai1 += 1f;
            if (state.Ai1 > Ai073FadeStartTick)
            {
                float num1084 = (state.Ai1 - Ai073FadeStartTick) /
                    (Ai073DeployTicks - Ai073FadeStartTick);
                state.Alpha = (int)((1f - num1084) * 255f);
            }
            else
            {
                state.Alpha = 255f;
            }
            state.Invulnerable = true;
            float num1085 = state.Ai1 / Ai073FadeStartTick;
            state.ChargeProgress = num1085;
            state.LightFactor = num1085;
            state.SpinAngle = num1085 * 1.5f * (MathF.PI * 2f);
            state.JustHit = false;
            return state;
        }

        if (state.Ai1 == Ai073DeployTicks)
            state.Ai1 += 1f;
        state.LightFactor = 1f;
        state.Invulnerable = false;
        state.Alpha = 0f;

        if (state.Ai0 == 0f && !flag75)
            state.Ai0 = Ai073AttackReset;
        if (state.Ai0 < Ai073AttackMax)
            state.Ai0 += 1f;
        if (state.JustHit)
            state.Ai0 = Ai073JustHitReset;
        state.JustHit = false;

        if (state.Ai0 == Ai073AttackMax)
        {
            state.Ai0 = Ai073AttackReset;
            float muzzleX = state.PositionXPx;
            float muzzleY = state.PositionYPx - Ai073MuzzleUpPx;
            float aimX = ctx.TargetCenterXPx - muzzleX;
            float aimY = ctx.TargetCenterYPx - muzzleY;
            aimX += nextInt(-100, 101);
            aimY += nextInt(-100, 101);
            aimX *= nextInt(70, 131) * 0.01f;
            aimY *= nextInt(70, 131) * 0.01f;
            float len = MathF.Sqrt(aimX * aimX + aimY * aimY);
            if (len > 0.000001f && !float.IsNaN(len) &&
                !float.IsInfinity(len))
            {
                aimX /= len;
                aimY /= len;
            }
            else
            {
                aimX = 0f;
                aimY = -1f;
            }
            state.ShotRequested = true;
            state.ShotDirXPx = aimX;
            state.ShotDirYPx = aimY;
            state.ShotSpeedPx = Ai073ShotSpeedPx;
        }
        return state;
    }

    private bool _isAi073;
    private Ai073State _ai073;
    private float _ai073Accumulator;
    private bool _ai073Initialized;
    private bool _ai073PendingHit;
    private OmniLight3D? _ai073Light;

    public bool IsAi073ForTest => NpcId == 387;
    public float Ai073Ai0 => _ai073.Ai0;
    public float Ai073Ai1 => _ai073.Ai1;
    public float Ai073Alpha => _ai073.Alpha;
    public bool Ai073Invulnerable => _ai073.Invulnerable;
    public float Ai073LightFactor => _ai073.LightFactor;
    public float Ai073ChargeProgress => _ai073.ChargeProgress;
    public float Ai073SpinAngle => _ai073.SpinAngle;
    public int Ai073TicksProcessed { get; private set; }
    public int Ai073ShotsFired { get; private set; }
    public float Ai073LastShotDirXPx { get; private set; }
    public float Ai073LastShotDirYPx { get; private set; }
    public bool Ai073LastTargetInFiringBounds { get; private set; }
    public bool Ai073LightVisible =>
        _ai073Light != null && _ai073Light.Visible &&
        GodotObject.IsInstanceValid(_ai073Light);

    public void SetAi073StateForTest(float ai0, float ai1, int direction,
        float velocityXPx, bool justHit)
    {
        EnsureAi073Initialized();
        _ai073.Ai0 = ai0;
        _ai073.Ai1 = ai1;
        _ai073.Direction = direction == 0 ? 1 : direction;
        _ai073.SpriteDirection = _ai073.Direction;
        _ai073.VelocityXPx = velocityXPx;
        _ai073.JustHit = justHit;
        _ai073.Invulnerable = ai1 < Ai073DeployTicks;
        _ai073.Alpha = ai1 > Ai073FadeStartTick && ai1 < Ai073DeployTicks
            ? (int)((1f - (ai1 - Ai073FadeStartTick) /
                (Ai073DeployTicks - Ai073FadeStartTick)) * 255f) : 0f;
        _ai073PendingHit = false;
        DamageImmune = _ai073.Invulnerable;
    }

    public void AdvanceAi073ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi073RuntimeTick();
    }

    private void EnsureAi073Initialized()
    {
        if (_ai073Initialized) return;
        _isAi073 = true;
        _ai073 = InitialAi073State(GlobalPosition.X / Ai073Pixel,
            -GlobalPosition.Y / Ai073Pixel);
        _ai073Initialized = true;
    }

    private OmniLight3D EnsureAi073Light()
    {
        if (_ai073Light != null && GodotObject.IsInstanceValid(_ai073Light))
            return _ai073Light;
        _ai073Light = new OmniLight3D
        {
            Name = "Ai073Glow",
            Position = Vector3.Up * 0.2f,
            LightColor = new Color(Ai073LightR, Ai073LightG, Ai073LightB),
            LightEnergy = 1f,
            OmniRange = 3f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_ai073Light);
        return _ai073Light;
    }

    private void TickAi073Runtime(float dt)
    {
        if (IsDead) return;
        EnsureAi073Initialized();
        _ai073Accumulator += dt * 60f;
        int steps = Mathf.Min(4, (int)_ai073Accumulator);
        _ai073Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi073RuntimeTick();
    }

    private void StepAi073RuntimeTick()
    {
        if (IsDead) return;
        EnsureAi073Initialized();
        float px = Ai073Pixel;
        _ai073.PositionXPx = GlobalPosition.X / px;
        _ai073.PositionYPx = -GlobalPosition.Y / px;
        var target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target))
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0)
                target = players[0] as Player;
        }
        bool targetAlive = target != null && !target.IsDead;
        float targetXPx = 0f;
        float targetYPx = 0f;
        if (targetAlive)
        {
            targetXPx = target!.GlobalPosition.X / px;
            targetYPx = -target.GlobalPosition.Y / px;
        }
        bool inBounds = targetAlive && Ai073InFiringBounds(
            _ai073.PositionXPx, _ai073.PositionYPx, targetXPx, targetYPx);
        var ctx = new Ai073Context
        {
            TargetActiveAlive = targetAlive,
            TargetInFiringBounds = inBounds,
            TargetCenterXPx = targetXPx,
            TargetCenterYPx = targetYPx,
        };
        Ai073LastTargetInFiringBounds = inBounds;
        _ai073.JustHit = _ai073PendingHit;
        _ai073PendingHit = false;
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        _ai073 = StepAi073State(_ai073, ctx, NextInt);
        Ai073TicksProcessed++;
        DamageImmune = _ai073.Invulnerable;
        if (Mathf.Abs(_ai073.VelocityXPx) > 0.0001f)
            GlobalPosition += new Vector3(_ai073.VelocityXPx * px, 0f, 0f);
        Velocity = Vector3.Zero;
        var light = EnsureAi073Light();
        light.Visible = true;
        float factor = _ai073.LightFactor;
        light.LightColor = new Color(Ai073LightR * factor,
            Ai073LightG * factor, Ai073LightB * factor);
        if (_ai073.ShotRequested)
            FireAi073Shot();
    }

    private void FireAi073Shot()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true ||
            string.IsNullOrEmpty(Data.Projectile)) return;
        Vector3 origin = GlobalPosition +
            Vector3.Up * (Ai073MuzzleUpPx * Ai073Pixel);
        Vector3 dirWorld = new(_ai073.ShotDirXPx, -_ai073.ShotDirYPx, 0f);
        Vector3 velocity = dirWorld *
            (Ai073ShotSpeedPx * Ai073Pixel * 60f);
        var proj = new BossHazardProjectile
        {
            Name = "MartianEnemyBolt",
            Velocity = velocity,
            Damage = ShotDamage,
            Radius = 0.32f,
            LifeSeconds = 4f,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = new Color(0.45f, 0.88f, 1f),
            SpriteName = Data.Projectile,
            SpriteFrames = 2,
            SpritePixelWorldSize = 0.04f,
            DisableTerrainCollision = true,
            HitBuffId = "Electrified",
            HitBuffDurationSeconds = 5f,
            HitBuffChance = 2f / 3f,
        };
        proj.AddToGroup("martian_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        AttackCount++;
        Ai073ShotsFired++;
        Ai073LastShotDirXPx = _ai073.ShotDirXPx;
        Ai073LastShotDirYPx = _ai073.ShotDirYPx;
    }
}
