using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla 1.4.6.2 pure fixed-60Hz state machines and runtime bindings for the
/// Frost/Pumpkin Moon auxiliaries that use dedicated shared AI styles:
///   330 Poltergeist       -> NPC.AI_022 (NPC.cs 20880-21339, type 330 branches)
///   341 Present Mimic     -> NPC.AI_025 (NPC.cs 21577-21654, type 341 branches)
///   347 Elf Copter        -> NPC.AI_062 (NPC.cs 28609-28658)
///   352 Flocko            -> NPC.AI_063 (NPC.cs 28659-28702)
/// </summary>
public partial class MoonEventEnemy
{
    public const float VanillaMoonPixel = 0.03125f;

    private Main? MainScene => GetTree()?.CurrentScene as Main;

    /// <summary>Last world origin passed to <see cref="PlayLegacyMoonEventCue"/> (test telemetry).</summary>
    public Vector3 LastVanillaAiCuePosition { get; private set; }

    /// <summary>
    /// Resolve vanilla SoundID legacy/trackable cues through LegacySoundPlayer rules
    /// (source volume, pitch jitter, restart/single-instance) at the supplied origin,
    /// falling back to the entity position for zero-argument call sites.
    /// </summary>
    private void PlayLegacyMoonEventCue(string sound, Vector3? position = null)
    {
        if (string.IsNullOrEmpty(sound)) return;
        Vector3 origin = position ?? GlobalPosition;
        LastVanillaAiCuePosition = origin;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, origin)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, origin)) return;
        if (LocalAssets.Sound(sound) == null) return;
        SoundManager.Play(sound, 0f, 0.04f);
    }

    // ===== Vanilla AI_062 Elf Copter =====
    public const float Ai062TargetSpeedPx = 7f;
    public const float Ai062FarRangePx = 600f;
    public const float Ai062HoverDamp = 0.98f;
    public const float Ai062ShotSpeedPx = 10f;
    public const int Ai062ShotDelayTicks = 15;
    public const int Ai062JitterPx = 35;
    public const float Ai062AimJitterScale = 0.015f;
    public const float Ai062ShotJitterScale = 0.0125f;
    public const float Ai062MuzzleForwardPx = 20f;
    public const float Ai062MuzzleDownPx = 6f;
    public const float Ai062ShotPixelSize = 0.06f;
    public const int Ai062ShotDamageClassic = 32;
    public const int Ai062ShotFrames = 1;

    public struct Ai062Context
    {
        public bool PlayerActive;
        public bool PlayerDead;
        public float PlayerLeftXPx;
        public float PlayerTopYPx;
        public float PlayerCenterXPx;
        public float PlayerCenterYPx;
        public bool DayTime;
        public bool CanHit;
    }

    public struct Ai062State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public int Direction;
        public float LocalAi0;
        public float Rotation;
        public bool FireArrowThisTick;
        public float ArrowOriginXPx;
        public float ArrowOriginYPx;
        public float ArrowVelocityXPx;
        public float ArrowVelocityYPx;
        public bool EncourageDespawn;
    }

    /// <summary>One fixed 60 Hz vanilla AI_062 tick (coordinates in screen pixels).</summary>
    public static Ai062State StepAi062State(Ai062State state, in Ai062Context ctx,
        Func<int, int, int> nextInt)
    {
        state.FireArrowThisTick = false;
        state.EncourageDespawn = false;
        if (ctx.PlayerActive && !ctx.PlayerDead)
            state.Direction = ctx.PlayerCenterXPx >= state.CenterXPx ? 1 : -1;
        state.Rotation = MathF.Abs(state.VelocityXPx) * state.Direction * 0.1f;

        float muzzleX = state.CenterXPx + state.Direction * Ai062MuzzleForwardPx;
        float muzzleY = state.CenterYPx + Ai062MuzzleDownPx;
        float dx = ctx.PlayerCenterXPx - muzzleX;
        float dy = ctx.PlayerTopYPx - muzzleY;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        float targetVx = 0f;
        float targetVy = 0f;
        if (distance > 0.0001f)
        {
            float scale = Ai062TargetSpeedPx / distance;
            targetVx = dx * scale;
            targetVy = dy * scale;
        }

        if (ctx.DayTime)
        {
            state.VelocityXPx = (state.VelocityXPx * 59f - targetVx) / 60f;
            state.VelocityYPx = (state.VelocityYPx * 59f - targetVy) / 60f;
            state.EncourageDespawn = true;
            state.CenterXPx += state.VelocityXPx;
            state.CenterYPx += state.VelocityYPx;
            return state;
        }

        if (distance > Ai062FarRangePx || !ctx.CanHit)
        {
            state.VelocityXPx = (state.VelocityXPx * 59f + targetVx) / 60f;
            state.VelocityYPx = (state.VelocityYPx * 59f + targetVy) / 60f;
            state.CenterXPx += state.VelocityXPx;
            state.CenterYPx += state.VelocityYPx;
            return state;
        }

        state.VelocityXPx *= Ai062HoverDamp;
        state.VelocityYPx *= Ai062HoverDamp;
        if (MathF.Abs(state.VelocityXPx) < 1f && MathF.Abs(state.VelocityYPx) < 1f)
        {
            state.LocalAi0 += 1f;
            if (state.LocalAi0 >= Ai062ShotDelayTicks)
            {
                state.LocalAi0 = 0f;
                float shotDx = ctx.PlayerCenterXPx - muzzleX;
                float shotDy = ctx.PlayerCenterYPx - muzzleY;
                shotDx += PickAiRandom(nextInt, -Ai062JitterPx, Ai062JitterPx + 1);
                shotDy += PickAiRandom(nextInt, -Ai062JitterPx, Ai062JitterPx + 1);
                shotDx *= 1f + PickAiRandom(nextInt, -20, 21) * Ai062AimJitterScale;
                shotDy *= 1f + PickAiRandom(nextInt, -20, 21) * Ai062AimJitterScale;
                float shotLen = MathF.Sqrt(shotDx * shotDx + shotDy * shotDy);
                if (shotLen > 0.0001f)
                {
                    float shotScale = Ai062ShotSpeedPx / shotLen;
                    shotDx *= shotScale;
                    shotDy *= shotScale;
                }
                else
                {
                    shotDx = 0f;
                    shotDy = 0f;
                }
                shotDx *= 1f + PickAiRandom(nextInt, -20, 21) * Ai062ShotJitterScale;
                shotDy *= 1f + PickAiRandom(nextInt, -20, 21) * Ai062ShotJitterScale;
                state.ArrowOriginXPx = muzzleX;
                state.ArrowOriginYPx = muzzleY;
                state.ArrowVelocityXPx = shotDx;
                state.ArrowVelocityYPx = shotDy;
                state.FireArrowThisTick = true;
            }
        }
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    // ===== Vanilla AI_063 Flocko =====
    public const float Ai063TargetSpeedPx = 11f;
    public const float Ai063CloseRangePx = 200f;
    public const float Ai063MidRangePx = 350f;
    public const float Ai063NearRangePx = 300f;
    public const float Ai063SpinTicks = 20f;
    public const float Ai063SpinRadiansPerTick = 0.3f;

    public struct Ai063Context
    {
        public bool PlayerActive;
        public bool PlayerDead;
        public float PlayerCenterXPx;
        public float PlayerCenterYPx;
        public bool DayTime;
    }

    public struct Ai063State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public int Direction;
        public float Ai0;
        public float Rotation;
        public bool InSpin;
        public bool SpinEnteredThisTick;
    }

    /// <summary>One fixed 60 Hz vanilla AI_063 tick (coordinates in screen pixels).</summary>
    public static Ai063State StepAi063State(Ai063State state, in Ai063Context ctx)
    {
        bool wasSpin = state.InSpin;
        state.SpinEnteredThisTick = false;
        if (ctx.PlayerActive && !ctx.PlayerDead)
            state.Direction = ctx.PlayerCenterXPx >= state.CenterXPx ? 1 : -1;
        float muzzleX = state.CenterXPx + state.Direction * Ai062MuzzleForwardPx;
        float muzzleY = state.CenterYPx + Ai062MuzzleDownPx;
        float dx = ctx.PlayerCenterXPx - muzzleX;
        float dy = ctx.PlayerCenterYPx - muzzleY;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        float targetVx = 0f;
        float targetVy = 0f;
        if (distance > 0.0001f)
        {
            float scale = Ai063TargetSpeedPx / distance;
            targetVx = dx * scale;
            targetVy = dy * scale;
        }
        if (ctx.DayTime)
        {
            targetVx = -targetVx;
            targetVy = -targetVy;
        }

        state.Ai0 -= 1f;
        if (distance < Ai063CloseRangePx || state.Ai0 > 0f)
        {
            if (distance < Ai063CloseRangePx)
                state.Ai0 = Ai063SpinTicks;
            state.Direction = state.VelocityXPx < 0f ? -1 : 1;
            state.Rotation += state.Direction * Ai063SpinRadiansPerTick;
            state.InSpin = true;
            state.SpinEnteredThisTick = !wasSpin;
            state.CenterXPx += state.VelocityXPx;
            state.CenterYPx += state.VelocityYPx;
            return state;
        }

        state.VelocityXPx = (state.VelocityXPx * 50f + targetVx) / 51f;
        state.VelocityYPx = (state.VelocityYPx * 50f + targetVy) / 51f;
        if (distance < Ai063MidRangePx)
        {
            state.VelocityXPx = (state.VelocityXPx * 10f + targetVx) / 11f;
            state.VelocityYPx = (state.VelocityYPx * 10f + targetVy) / 11f;
        }
        if (distance < Ai063NearRangePx)
        {
            state.VelocityXPx = (state.VelocityXPx * 7f + targetVx) / 8f;
            state.VelocityYPx = (state.VelocityYPx * 7f + targetVy) / 8f;
        }
        state.Rotation = state.VelocityXPx * 0.15f;
        state.InSpin = false;
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    private static int PickAiRandom(Func<int, int, int> nextInt, int min, int maxExclusive)
    {
        if (maxExclusive <= min) return min;
        int value = nextInt(min, maxExclusive);
        return Math.Clamp(value, min, maxExclusive - 1);
    }

    private int MoonEnemyNextInt(int min, int maxExclusive) =>
        maxExclusive <= min ? min : GD.RandRange(min, maxExclusive - 1);

    // ===== Runtime state =====
    private readonly AiDespawnClock _vanillaAiDespawnClock = new();

    public int AiDespawnTimeLeft => _vanillaAiDespawnClock.TimeLeft;
    public bool AiDespawnEncouraged => _vanillaAiDespawnClock.DespawnEncouraged;
    public bool AiDespawnRemoved { get; private set; }

    public void SetAiDespawnClockForTest(int timeLeft, bool encouraged)
    {
        _vanillaAiDespawnClock.SetState(timeLeft, encouraged);
        AiDespawnRemoved = false;
    }

    public void ResetAiDespawnClockForTest()
    {
        _vanillaAiDespawnClock.Reset();
        AiDespawnRemoved = false;
    }

    private Vector2 VanillaAiColliderHalfExtents()
    {
        var shapeNode = GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (shapeNode?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (shapeNode?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (shapeNode?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(Mathf.Max(0.2f, Data.WidthPx * VanillaMoonPixel * 0.5f),
            VanillaAiColliderHalfHeight());
    }

    private bool StepVanillaAiDespawnClock(Player? target)
    {
        if (AiDespawnRemoved) return true;
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target);
        Vector3 playerCenter = hasTarget
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + new Vector3(10000f, 0f, 0f);
        Vector2 half = VanillaAiColliderHalfExtents();
        if (!_vanillaAiDespawnClock.Step(GlobalPosition, playerCenter, half.X, half.Y))
            return false;
        AiDespawnRemoved = true;
        QueueFree();
        return true;
    }

    private bool _vanillaAi025Initialized;
    private Enemy.MimicState _vanillaAi025State;
    private float _vanillaAi025Accumulator;

    private bool _vanillaAi022Initialized;
    private Enemy.Ai022State _vanillaAi022State;
    private float _vanillaAi022Accumulator;

    private bool _vanillaAi062Initialized;
    private Ai062State _vanillaAi062State;
    private float _vanillaAi062Accumulator;

    private bool _vanillaAi063Initialized;
    private Ai063State _vanillaAi063State;
    private float _vanillaAi063Accumulator;

    private float _vanillaAiZLock;

    public Enemy.MimicState PresentMimicStateSnapshot => _vanillaAi025State;
    public float PresentMimicAwakeValue => _vanillaAi025State.Awake;
    public int PresentMimicJumpCycleValue => _vanillaAi025State.JumpCycle;
    public float PresentMimicGroundTimerValue => _vanillaAi025State.GroundTimer;
    public bool PresentMimicGroundedValue => _vanillaAi025State.Grounded;
    public Vector3 PresentMimicVelocityPx => _vanillaAi025State.VelocityPx;
    public Enemy.Ai022State PoltergeistStateSnapshot => _vanillaAi022State;
    public float PoltergeistCycle => _vanillaAi022State.Cycle;
    public float PoltergeistAi3 => _vanillaAi022State.Ai3;
    public int PoltergeistFacingSign => _vanillaAi022State.FacingSign;
    public Vector3 PoltergeistVelocityPx => _vanillaAi022State.VelocityPx;
    public bool PoltergeistIdleFlag => _vanillaAi022State.IdleFlag31;
    public Ai062State ElfCopterStateSnapshot => _vanillaAi062State;
    public float ElfCopterLocalAi0 => _vanillaAi062State.LocalAi0;
    public Vector3 ElfCopterVelocityPx => new(_vanillaAi062State.VelocityXPx, -_vanillaAi062State.VelocityYPx, 0f);
    public Ai063State FlockoStateSnapshot => _vanillaAi063State;
    public float FlockoAi0 => _vanillaAi063State.Ai0;
    public bool FlockoInSpin => _vanillaAi063State.InSpin;
    public Vector3 FlockoVelocityPx => new(_vanillaAi063State.VelocityXPx, -_vanillaAi063State.VelocityYPx, 0f);

    private Player? ResolveVanillaAiPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
            return Player;
        if (_target is Player target && GodotObject.IsInstanceValid(target) && !target.IsDead)
            return target;
        return null;
    }

    private Vector3 VanillaAiPlayerCenter(Player player, float upOffset = 0.8f) =>
        player.GlobalPosition + Vector3.Up * upOffset;

    private bool VanillaAiFrostMoonActive => MainScene?.WorldEvents?.FrostMoonActive == true;
    private bool VanillaAiPumpkinMoonActive => MainScene?.WorldEvents?.PumpkinMoonActive == true;
    private bool VanillaAiDayTime => MainScene == null || !MainScene.IsNight;

    private bool VanillaAiCanHitTerrain(Vector3 from, Vector3 to)
    {
        var main = MainScene;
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

    private float VanillaAiColliderHalfHeight()
    {
        var shapeNode = GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (shapeNode?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(shapeNode.Scale.Y);
        if (shapeNode?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(shapeNode.Scale.Y);
        if (shapeNode?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(shapeNode.Scale.Y);
        return Mathf.Max(0.2f, Data.HeightPx * VanillaMoonPixel * 0.5f);
    }

    private bool VanillaAiProbeGrounded(float halfHeightWorld)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeightWorld + 0.08f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private BossHazardProjectile? SpawnVanillaMoonEnemyHazard(Vector3 origin, Vector3 velocity,
        int damage, float radius, float lifeSeconds, string sprite, float pixelSize,
        bool disableTerrainCollision)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = $"{TypeId}VanillaHazard",
            Velocity = velocity,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = ResolveVanillaAiPlayer(),
            BannerSource = TypeId,
            BoltColor = new Color(1f, 0.78f, 0.32f),
            SpriteName = sprite,
            SpriteFrames = Ai062ShotFrames,
            SpritePixelWorldSize = pixelSize,
            SpriteFps = 12f,
            DisableTerrainCollision = disableTerrainCollision,
        };
        projectile.AddToGroup("moon_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private void TickVanillaPresentMimic(float dt)
    {
        if (IsDead || dt <= 0f) return;
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        EnsureVanillaPresentMimicInitialized(target);
        _vanillaAi025Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_vanillaAi025Accumulator);
        if (steps <= 0) return;
        _vanillaAi025Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepVanillaPresentMimicTick(target);
        }
    }

    private void EnsureVanillaPresentMimicInitialized(Player target)
    {
        if (_vanillaAi025Initialized) return;
        _vanillaAi025Initialized = true;
        _vanillaAiZLock = GlobalPosition.Z;
        // Vanilla AI_025 ai[3]==0 setup: position.X += 8px before band assignment.
        GlobalPosition += Vector3.Right * Enemy.MimicInitialXOffsetWorld;
        _vanillaAi025State = new Enemy.MimicState
        {
            DepthBand = Enemy.ResolveMimicDepthBand("PresentMimic", 1),
            FacingSign = target.GlobalPosition.X >= GlobalPosition.X ? 1 : -1,
            VelocityPx = Vector3.Zero,
            Awake = 0f,
            JumpCycle = 0,
            GroundTimer = 0f,
        };
    }

    private void StepVanillaPresentMimicTick(Player target)
    {
        bool grounded = VanillaAiProbeGrounded(VanillaAiColliderHalfHeight());
        Vector3 targetCenter = VanillaAiPlayerCenter(target, 0.8f);
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Enemy.MimicPixel;
        bool inTrigger = Mathf.Abs(toTargetPx.X) <=
                Enemy.MimicHalfSizePx + Enemy.MimicTriggerBoxPx + Enemy.MimicPlayerHalfWidthPx &&
            Mathf.Abs(toTargetPx.Z) <=
                Enemy.MimicHalfSizePx + Enemy.MimicTriggerBoxPx + Enemy.MimicPlayerHalfWidthPx &&
            Mathf.Abs(toTargetPx.Y) <=
                Enemy.MimicHalfSizePx + Enemy.MimicTriggerBoxPx + Enemy.MimicPlayerHalfHeightPx;
        bool damaged = Health != null && Health.CurrentHealth < Health.MaxHealth;

        if (!grounded)
        {
            _vanillaAi025State.VelocityPx.Y -= Enemy.MimicGravityPxPerTickSq;
            if (_vanillaAi025State.VelocityPx.Y < -Enemy.MimicMaxFallSpeedPx)
                _vanillaAi025State.VelocityPx.Y = -Enemy.MimicMaxFallSpeedPx;
        }
        _vanillaAi025State = Enemy.StepMimicState(_vanillaAi025State, toTargetPx, grounded,
            damaged, inTrigger, noTargetAcquire: !VanillaAiFrostMoonActive);
        _hasAggro = _vanillaAi025State.Awake != 0f;
        if (grounded && _vanillaAi025State.VelocityPx.Y < 0f)
            _vanillaAi025State.VelocityPx.Y = 0f;

        if (_vanillaAi025State.JumpedThisTick)
        {
            _jumpCount++;
            AttackCount++;
            LastAttackName = "PresentMimicJump";
            SpawnDust(4, FactionDustColor(NpcId), 1.2f, 0.08f);
        }

        Vector3 motion = _vanillaAi025State.VelocityPx * Enemy.MimicPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _vanillaAi025State.VelocityPx.Y <= 0f)
        {
            _vanillaAi025State.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _vanillaAi025State.VelocityPx.Y > 0f)
        {
            _vanillaAi025State.VelocityPx.Y = 0f;
        }
        else if (Mathf.Abs(normal.Y) < 0.5f)
        {
            Vector3 n = new(normal.X, 0f, normal.Z);
            if (n.LengthSquared() > 0.01f)
            {
                n = n.Normalized();
                float into = _vanillaAi025State.VelocityPx.X * n.X +
                    _vanillaAi025State.VelocityPx.Z * n.Z;
                if (into < 0f)
                {
                    _vanillaAi025State.VelocityPx.X -= into * n.X;
                    _vanillaAi025State.VelocityPx.Z -= into * n.Z;
                }
            }
        }
    }

    private void TickVanillaPoltergeist(float dt)
    {
        if (IsDead || dt <= 0f) return;
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        EnsureVanillaPoltergeistInitialized(target);
        _vanillaAi022Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_vanillaAi022Accumulator);
        if (steps <= 0) return;
        _vanillaAi022Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepVanillaPoltergeistTick(target);
        }
    }

    private void EnsureVanillaPoltergeistInitialized(Player target)
    {
        if (_vanillaAi022Initialized) return;
        _vanillaAi022Initialized = true;
        _vanillaAiZLock = GlobalPosition.Z;
        Vector3 targetCenter = VanillaAiPlayerCenter(target, 0.8f);
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Enemy.Ai022Pixel;
        _vanillaAi022State = new Enemy.Ai022State
        {
            Anchor = GlobalPosition,
            Heading = new Vector3(toTargetPx.X, 0f, toTargetPx.Z).LengthSquared() > 0.0001f
                ? new Vector3(toTargetPx.X, 0f, toTargetPx.Z).Normalized()
                : new Vector3(-1f, 0f, 0f),
            FacingSign = toTargetPx.X >= 0f ? 1 : -1,
            DirectionY = toTargetPx.Y > 0f ? -1 : 1,
            Opacity = 1f,
            VelocityPx = Vector3.Zero,
        };
    }

    private void StepVanillaPoltergeistTick(Player target)
    {
        Vector3 targetCenter = VanillaAiPlayerCenter(target, 0.8f);
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Enemy.Ai022Pixel;
        Vector3 anchorDeltaPx = (GlobalPosition - _vanillaAi022State.Anchor) / Enemy.Ai022Pixel;
        int idleSign = GD.RandRange(-1, 1);
        float prevCycle = _vanillaAi022State.Cycle;
        Enemy.Ai022State next = Enemy.StepAi022State(
            _vanillaAi022State,
            toTargetPx,
            anchorDeltaPx,
            Enemy.Ai022Kind.Poltergeist,
            VanillaAiPumpkinMoonActive, // AI_022: Main.pumpkinMoon gate for type 330.
            wet: false,
            collideX: false,
            collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: false, // Poltergeist branch derives flag34 from bottom vs player top.
            immediateSolidAhead: false,
            idleRandomSign: idleSign,
            ghostFarOrDead: false);
        _vanillaAi022State = next;
        if (_vanillaAi022State.ResetAnchorThisTick)
            _vanillaAi022State.Anchor = GlobalPosition;
        if (_vanillaAi022State.Finished)
        {
            QueueFree();
            return;
        }
        // The vanilla positive-cycle wrap to -200 is the spectral phase shift.
        if (prevCycle >= 0f && _vanillaAi022State.Cycle < 0f)
        {
            AttackCount++;
            LastAttackName = "SpectralShift";
            SpawnDust(4, FactionDustColor(NpcId), 1.2f, 0.075f);
        }
        GlobalPosition += _vanillaAi022State.VelocityPx * Enemy.Ai022Pixel;
        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y, _vanillaAiZLock);
        if (_vanillaAi022State.EncourageDespawn) _vanillaAiDespawnClock.Encourage(10);
        StepVanillaAiDespawnClock(target);
    }

    private void TickVanillaElfCopter(float dt)
    {
        if (IsDead || dt <= 0f) return;
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        EnsureVanillaElfCopterInitialized(target);
        _vanillaAi062Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_vanillaAi062Accumulator);
        if (steps <= 0) return;
        _vanillaAi062Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepVanillaElfCopterTick(target);
        }
    }

    private void EnsureVanillaElfCopterInitialized(Player target)
    {
        if (_vanillaAi062Initialized) return;
        _vanillaAi062Initialized = true;
        _vanillaAiZLock = GlobalPosition.Z;
        float cx = GlobalPosition.X / VanillaMoonPixel;
        float cy = -GlobalPosition.Y / VanillaMoonPixel;
        float playerCenterX = target.GlobalPosition.X / VanillaMoonPixel;
        _vanillaAi062State = new Ai062State
        {
            CenterXPx = cx,
            CenterYPx = cy,
            Direction = playerCenterX >= cx ? 1 : -1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
            LocalAi0 = 0f,
        };
    }

    private Ai062Context BuildVanillaAi062Context(Player target)
    {
        Vector3 centerWorld = target.GlobalPosition;
        float centerXPx = centerWorld.X / VanillaMoonPixel;
        float centerYPx = -centerWorld.Y / VanillaMoonPixel;
        Vector3 enemyCenter = new(_vanillaAi062State.CenterXPx * VanillaMoonPixel,
            -_vanillaAi062State.CenterYPx * VanillaMoonPixel, _vanillaAiZLock);
        return new Ai062Context
        {
            PlayerActive = true,
            PlayerDead = target.IsDead,
            PlayerLeftXPx = centerXPx - Enemy.MimicPlayerHalfWidthPx,
            PlayerTopYPx = centerYPx - Enemy.MimicPlayerHalfHeightPx,
            PlayerCenterXPx = centerXPx,
            PlayerCenterYPx = centerYPx,
            DayTime = VanillaAiDayTime,
            CanHit = VanillaAiCanHitTerrain(enemyCenter, centerWorld),
        };
    }

    private void StepVanillaElfCopterTick(Player target)
    {
        Ai062Context ctx = BuildVanillaAi062Context(target);
        _vanillaAi062State = StepAi062State(_vanillaAi062State, in ctx, MoonEnemyNextInt);
        GlobalPosition = new Vector3(_vanillaAi062State.CenterXPx * VanillaMoonPixel,
            -_vanillaAi062State.CenterYPx * VanillaMoonPixel, _vanillaAiZLock);
        if (_vanillaAi062State.EncourageDespawn) _vanillaAiDespawnClock.Encourage(10);
        if (StepVanillaAiDespawnClock(target)) return;
        if (!_vanillaAi062State.FireArrowThisTick) return;

        Vector3 origin = new(_vanillaAi062State.ArrowOriginXPx * VanillaMoonPixel,
            -_vanillaAi062State.ArrowOriginYPx * VanillaMoonPixel, _vanillaAiZLock);
        // Projectile 180 has extraUpdates=1: two update steps per game tick, so its
        // effective speed/lifetime are doubled relative to a plain 60 Hz hazard.
        Vector3 velocity = new(
            _vanillaAi062State.ArrowVelocityXPx * VanillaMoonPixel * 60f * 2f,
            -_vanillaAi062State.ArrowVelocityYPx * VanillaMoonPixel * 60f * 2f,
            0f);
        int damage = Math.Max(1, (int)Math.Round(Ai062ShotDamageClassic * _damageMultiplier));
        var projectile = SpawnVanillaMoonEnemyHazard(origin, velocity, damage, 0.32f,
            180f / 120f, "Projectile_180", Ai062ShotPixelSize, disableTerrainCollision: false);
        if (projectile == null) return;

        AttackCount++;
        AttackSoundCount++;
        LastAttackName = "Arrow";
        // Vanilla Projectile 180 plays Item_11 on its first AI tick at this origin.
        SpawnDust(2, FactionDustColor(NpcId), 1.1f, 0.07f);
    }

    private void TickVanillaFlocko(float dt)
    {
        if (IsDead || dt <= 0f) return;
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        EnsureVanillaFlockoInitialized(target);
        _vanillaAi063Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_vanillaAi063Accumulator);
        if (steps <= 0) return;
        _vanillaAi063Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepVanillaFlockoTick(target);
            if (StepVanillaAiDespawnClock(target)) return;
        }
    }

    private void EnsureVanillaFlockoInitialized(Player target)
    {
        if (_vanillaAi063Initialized) return;
        _vanillaAi063Initialized = true;
        _vanillaAiZLock = GlobalPosition.Z;
        float cx = GlobalPosition.X / VanillaMoonPixel;
        float cy = -GlobalPosition.Y / VanillaMoonPixel;
        float playerCenterX = target.GlobalPosition.X / VanillaMoonPixel;
        _vanillaAi063State = new Ai063State
        {
            CenterXPx = cx,
            CenterYPx = cy,
            Direction = playerCenterX >= cx ? 1 : -1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
            Ai0 = 0f,
        };
    }

    private void StepVanillaFlockoTick(Player target)
    {
        float centerXPx = target.GlobalPosition.X / VanillaMoonPixel;
        float centerYPx = -target.GlobalPosition.Y / VanillaMoonPixel;
        var ctx = new Ai063Context
        {
            PlayerActive = true,
            PlayerDead = target.IsDead,
            PlayerCenterXPx = centerXPx,
            PlayerCenterYPx = centerYPx,
            DayTime = VanillaAiDayTime,
        };
        _vanillaAi063State = StepAi063State(_vanillaAi063State, in ctx);
        GlobalPosition = new Vector3(_vanillaAi063State.CenterXPx * VanillaMoonPixel,
            -_vanillaAi063State.CenterYPx * VanillaMoonPixel, _vanillaAiZLock);
        _state = _vanillaAi063State.InSpin ? 1 : 0;
        if (_vanillaAi063State.SpinEnteredThisTick)
        {
            AttackCount++;
            LastAttackName = "FlockoSpin";
            SpawnDust(4, FactionDustColor(NpcId), 1.4f, 0.075f);
        }
    }

    // ===== Vanilla AI_026 Hellhound (329) / Headless Horseman (315) runtime =====
    private bool _vanillaAi026Initialized;
    private Enemy.Ai026Kind _vanillaAi026Kind;
    private Enemy.Ai026State _vanillaAi026State;
    private float _vanillaAi026Accumulator;
    private bool _vanillaAi026HasLastPos;
    private Vector3 _vanillaAi026LastPos;
    private bool _vanillaAi026JustHit;

    public Vector3 Ai026VelocityPx => _vanillaAi026State.VelocityPx;
    public float Ai026LocalAi0 => _vanillaAi026State.LocalAi0;
    public float Ai026StuckCounter => _vanillaAi026State.Ai3;
    public bool Ai026DespawnEncouraged => _vanillaAi026State.DespawnEncouraged;
    public int HorsemanPumpkinsSpawned { get; private set; }
    public int LastHorsemanPumpkinDamage { get; private set; }
    public float LastHorsemanPumpkinSpeed { get; private set; }

    private float NextVanillaFloat() => GD.Randf();

    private void EnsureVanillaAi026Initialized(Player target)
    {
        if (_vanillaAi026Initialized) return;
        _vanillaAi026Initialized = true;
        _vanillaAi026Kind = NpcId == 329 ? Enemy.Ai026Kind.Hellhound
            : Enemy.Ai026Kind.HeadlessHorseman;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 delta = targetCenter - GlobalPosition;
        Vector3 flat = new(delta.X, 0f, delta.Z);
        Vector3 heading = flat.LengthSquared() > 0.0001f
            ? flat.Normalized()
            : new Vector3(1f, 0f, 0f);
        _vanillaAi026State = new Enemy.Ai026State
        {
            Heading = heading,
            Direction = heading.X >= 0f ? 1f : -1f,
            SpriteDirection = heading.X >= 0f ? 1f : -1f,
            VelocityPx = Velocity / (Enemy.Ai026Pixel * 60f),
            LocalAi0 = 0f,
        };
        _vanillaAi026LastPos = GlobalPosition;
        _vanillaAi026HasLastPos = false;
        _vanillaAi026JustHit = false;
        HorsemanPumpkinsSpawned = 0;
        LastHorsemanPumpkinDamage = 0;
        LastHorsemanPumpkinSpeed = 0f;
        _vanillaAi026Accumulator = 0f;
    }

    private void TickVanillaAi026(float dt)
    {
        if (IsDead || dt <= 0f) return;
        var target = ResolveVanillaAiPlayer();
        if (target == null) return;
        EnsureVanillaAi026Initialized(target);
        _vanillaAi026Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_vanillaAi026Accumulator);
        if (steps <= 0) return;
        _vanillaAi026Accumulator -= steps;
        bool justHit = _vanillaAi026JustHit;
        _vanillaAi026JustHit = false;
        bool leaped = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            Vector3 toPlayerPx = (targetCenter - GlobalPosition) / Enemy.Ai026Pixel;
            bool targetValid = GodotObject.IsInstanceValid(target) && !target.IsDead;
            var main = MainScene;
            var fluid = main?.FluidSystem?.GetFluidAt(GlobalPosition) ?? FluidType.None;
            bool wet = fluid != FluidType.None;
            bool onFloor = IsOnFloor();
            bool moved = _vanillaAi026HasLastPos &&
                new Vector2(GlobalPosition.X - _vanillaAi026LastPos.X,
                    GlobalPosition.Z - _vanillaAi026LastPos.Z).LengthSquared() > 0.000004f;
            if (!onFloor)
            {
                _vanillaAi026State.VelocityPx.Y -= 0.3f;
                if (_vanillaAi026State.VelocityPx.Y < -10f)
                    _vanillaAi026State.VelocityPx.Y = -10f;
            }
            else if (_vanillaAi026State.VelocityPx.Y < 0f)
            {
                _vanillaAi026State.VelocityPx.Y = 0f;
            }
            float obstacleJump = onFloor ? ProbeVanillaAi026ObstacleJump() : 0f;
            _vanillaAi026State = Enemy.StepAi026State(
                _vanillaAi026State, _vanillaAi026Kind, toPlayerPx, targetValid,
                onFloor, wet, moved, justHit && i == 0, obstacleJump,
                windSpeedTarget: 0f, desertZone: true, separationPx: Vector3.Zero,
                pumpkinMoonActive: VanillaAiPumpkinMoonActive,
                nextFloat: NextVanillaFloat);
            if (_vanillaAi026State.CloseJump && NpcId == 329)
                leaped = true;
            if (_vanillaAi026State.FireHorsemanPumpkin)
                SpawnHorsemanPumpkinFromState(_vanillaAi026State);
            if (_vanillaAi026State.DespawnEncouraged) _vanillaAiDespawnClock.Encourage(10);
            if (StepVanillaAiDespawnClock(target)) return;
        }
        Velocity = _vanillaAi026State.VelocityPx * (Enemy.Ai026Pixel * 60f);
        MoveAndSlide();
        _vanillaAi026State.VelocityPx = Velocity / (Enemy.Ai026Pixel * 60f);
        _vanillaAi026LastPos = GlobalPosition;
        _vanillaAi026HasLastPos = true;
        if (leaped)
        {
            AttackCount++;
            LastAttackName = "HellhoundLeap";
            SpawnDust(5, FactionDustColor(NpcId), 1.6f, 0.09f);
        }
    }

    private float ProbeVanillaAi026ObstacleJump()
    {
        var main = MainScene;
        if (main?.Terrain == null) return 0f;
        Vector3 heading = _vanillaAi026State.Heading;
        if (heading.LengthSquared() < 0.0001f) return 0f;
        float speedPx = Mathf.Abs(new Vector3(_vanillaAi026State.VelocityPx.X, 0f,
            _vanillaAi026State.VelocityPx.Z).Dot(heading));
        if (speedPx < 0.05f) return 0f;
        float widthPx = NpcId == 329 ? Enemy.Ai026HellhoundWidthPx : Enemy.Ai026HorsemanWidthPx;
        float heightPx = NpcId == 329 ? Enemy.Ai026HellhoundHeightPx : Enemy.Ai026HorsemanHeightPx;
        float aheadPx = widthPx * 0.5f + 2f + speedPx * 5f;
        Vector3 feet = GlobalPosition - Vector3.Up * (heightPx * Enemy.Ai026Pixel * 0.5f);
        Vector3 probe = feet + heading * (aheadPx * Enemy.Ai026Pixel);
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

    private int ResolveHorsemanPumpkinDamage()
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        bool expertTier = diff is "Expert" or "Master" or "Legendary";
        float baseDamage = expertTier
            ? Enemy.Ai026HorsemanPumpkinExpertBaseDamage
            : Enemy.Ai026HorsemanPumpkinClassicDamage;
        float mult = diff switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Math.Max(1, (int)Math.Round(baseDamage * mult));
    }

    private void SpawnHorsemanPumpkinFromState(Enemy.Ai026State state)
    {
        const float px = Enemy.Ai026Pixel;
        Vector3 origin = GlobalPosition + new Vector3(
            state.PumpkinOffsetXPx * px, -state.PumpkinOffsetYPx * px, 0f);
        Vector3 velocity = new(
            state.PumpkinVelocityScreenXPx * px * 60f,
            -state.PumpkinVelocityScreenYPx * px * 60f, 0f);
        int damage = ResolveHorsemanPumpkinDamage();
        var projectile = SpawnVanillaMoonEnemyHazard(origin, velocity, damage, 0.42f,
            6f, "Projectile_1001", 0.03125f, disableTerrainCollision: true);
        if (projectile == null) return;
        projectile.VanillaProjectile1001 = true;
        projectile.SpriteFps = 1f;
        HorsemanPumpkinsSpawned++;
        LastHorsemanPumpkinDamage = damage;
        LastHorsemanPumpkinSpeed = velocity.Length();
        AttackCount++;
        LastAttackName = "HorsemanPumpkin";
        SpawnDust(4, FactionDustColor(NpcId), 1.6f, 0.09f);
    }
}
