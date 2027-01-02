using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Frost Legion enemies (vanilla NPC 143 Snowman Gangsta, 144 Mister Stabby,
/// 145 Snow Balla). Classic stats come from NPC.SetDefaults; the movement and
/// firing state machine is a direct port of vanilla AI_038 (NPC.cs 24438-24576):
/// - Speed cap 143/144/145 = 3/4/3.5 px/tick, acceleration = 0.7/1/0.8 px/tick.
/// - Grounded hop cadence: three grounded ticks per hop; ai[0] 0->1->2 then
///   ai[0]=0 and ai[1]++ on the third tick. Small hops set vy=+6 px/tick and
///   vx += dir*accel*0.9; the third hop sets vy=+8.2 and vx += dir*accel*1.1.
///   Airborne ticks only add dir*accel*0.01. Gravity 0.3 px/tick², max fall 10.
/// - Standing at the same horizontal position as the previous grounded tick
///   flips direction and sets ai[3]=60. ai[3] decrements every tick; when it
///   reaches 0 at the start of a grounded tick TargetClosest aims at the player.
/// - 143 Snowman Gangsta: ai[2]++ every tick; at 120 fires a horizontal
///   Projectile 109 (25 damage, 12 px/tick, origin 12 px behind center) only
///   while the target is alive inside the 910x550 px firing rectangle.
/// - 144 Mister Stabby: with ai[1]>=3 while grounded skids vx*0.9 (stop under
///   0.3), counts ai[2] to 200 then clears ai[1]/ai[2].
/// - 145 Snow Balla: with ai[1]>=3 skids/counts ai[2] to 16; fires aimed
///   Projectile 109 (35 damage, 10 px/tick) at ai[2]==8 from 12 px behind and
///   25% below the top; if ai[2]==0 and the target is outside firing range it
///   immediately ends the pause.
/// 2D X maps to the 3D horizontal heading axis toward the last target; Z uses
/// the same signed axis projection. Collision is resolved with MoveAndCollide
/// on the 1.8 m capsule instead of 2D tile collision.
/// </summary>
public partial class FrostLegionEnemy : Entity
{
    public readonly record struct FrostEnemyInfo(
        int NpcId,
        string NameKey,
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        float Speed,
        float PixelSize,
        float BottomOffset,
        float WidthPx,
        float HeightPx);

    public static readonly Dictionary<int, FrostEnemyInfo> Info = new()
    {
        // NPC 143 Snowman Gangsta: 200 HP / 20 DEF / 50 DMG, 4 frames.
        [143] = new(143, "SnowmanGangsta", "NPC_143", 4, 200, 20, 50, 3.0f, 0.038f, -0.80f, 26f, 40f),
        // NPC 144 Mister Stabby: 240 HP / 26 DEF / 65 DMG, 5 frames.
        [144] = new(144, "MisterStabby", "NPC_144", 5, 240, 26, 65, 4.0f, 0.038f, -0.80f, 26f, 40f),
        // NPC 145 Snow Balla: 220 HP / 22 DEF / 55 DMG, 7 frames.
        [145] = new(145, "SnowBalla", "NPC_145", 7, 220, 22, 55, 3.5f, 0.038f, -0.80f, 26f, 40f),
    };

    public const float FrostPixel = 0.03125f;
    public const float FrostGravityPxPerTickSq = 0.3f;
    public const float FrostMaxFallPxPerTick = 10f;
    public const float SnowmanGangstaMaxSpeedPx = 3f;
    public const float MisterStabbyMaxSpeedPx = 4f;
    public const float SnowBallaMaxSpeedPx = 3.5f;
    public const float SnowmanGangstaAccelPx = 0.7f;
    public const float MisterStabbyAccelPx = 1f;
    public const float SnowBallaAccelPx = 0.8f;
    public const float SmallHopVelocityPx = 6f;
    public const float BigHopVelocityPx = 8.2f;
    public const float HopSmallAccelMultiplier = 0.9f;
    public const float HopBigAccelMultiplier = 1.1f;
    public const float AirAccelMultiplier = 0.01f;
    public const float PauseSkidFactor = 0.9f;
    public const float PauseStopThresholdPx = 0.3f;
    public const int StuckFlipTicks = 60;
    public const int SnowmanGangstaMaxSpeedRoll = 120;
    public const int StabbyPauseTicks = 200;
    public const int BallaPauseTicks = 16;
    public const int BallaFireTick = 8;
    public const float HorizontalSnowballSpeed = 12f;
    public const float AimedSnowballSpeed = 10f;
    public const float SnowballLifeSeconds = 300f / 60f;
    public const float SnowballOriginBackPx = 12f;
    public const float FiringHalfWidthPx = 910f;
    public const float FiringHalfHeightPx = 550f;

    public enum Ai038Shot
    {
        None,
        Horizontal,
        Aimed,
    }

    public struct Ai038State
    {
        public int Ai0;
        public int Ai1;
        public int Ai2;
        public int Ai3;
        public float LocalAi2X;
        public float LocalAi2Z;
        public bool HasLocalAi2;
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool HoppedThisTick;
        public Ai038Shot Shot;
    }

    public int NpcId { get; set; }
    public FrostEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public int Shot25Damage { get; private set; }
    public int Shot35Damage { get; private set; }

    // Test/showcase telemetry.
    public int AttackCount { get; private set; }
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int HopCount { get; private set; }
    public int PauseCount { get; private set; }
    public int Ai0 => _state.Ai0;
    public int Ai1 => _state.Ai1;
    public int Ai2 => _state.Ai2;
    public int Ai3 => _state.Ai3;
    public int Direction => _state.Direction;
    public int SpriteDirection => _state.SpriteDirection;
    public float LocalAi2X => _state.LocalAi2X;
    public float LocalAi2Z => _state.LocalAi2Z;
    public float VelocityXPx => _state.VelocityXPx;
    public float VelocityYPx => _state.VelocityYPx;
    public bool IsInPauseState => _state.Ai1 >= 3;
    public bool IsGroundedForTest => _grounded;
    public string LastProjectileSprite { get; private set; } = string.Empty;

    private Node3D? _target;
    private Vector3 _axis = Vector3.Right;
    private Ai038State _state;
    private bool _grounded;
    private bool _simInitialized;
    private float _simGroundY;
    private float _aiTickAccumulator;
    private enemies.EnemyModel3D? _model3d;

    private static int NpcIdForType(string typeId) => typeId switch
    {
        "SnowmanGangsta" => 143,
        "MisterStabby" => 144,
        "SnowBalla" => 145,
        _ => 0,
    };

    public static float MaxSpeedPxFor(int npcId) => npcId switch
    {
        143 => SnowmanGangstaMaxSpeedPx,
        145 => SnowBallaMaxSpeedPx,
        _ => MisterStabbyMaxSpeedPx,
    };

    public static float AccelPxFor(int npcId) => npcId switch
    {
        143 => SnowmanGangstaAccelPx,
        145 => SnowBallaAccelPx,
        _ => MisterStabbyAccelPx,
    };

    /// <summary>One fixed 60 Hz AI_038 tick (pure; no gravity or collision).</summary>
    public static Ai038State StepAi038State(Ai038State state, int npcId,
        bool targetValid, bool targetInFiringBounds,
        float positionX, float positionZ)
    {
        state.Shot = Ai038Shot.None;
        state.HoppedThisTick = false;
        float maxSpeed = MaxSpeedPxFor(npcId);
        float accel = AccelPxFor(npcId);
        if (state.Direction == 0) state.Direction = 1;
        if (state.SpriteDirection == 0)
            state.SpriteDirection = state.Direction;

        if (npcId == 143)
        {
            state.Ai2++;
            if (state.Ai2 >= SnowmanGangstaMaxSpeedRoll)
            {
                state.Ai2 = 0;
                if (targetValid && targetInFiringBounds)
                    state.Shot = Ai038Shot.Horizontal;
            }
        }

        if (npcId == 144 && state.Ai1 >= 3)
        {
            if (targetValid) state.Direction = 1;
            state.SpriteDirection = state.Direction;
            if (state.VelocityYPx == 0f)
            {
                state.VelocityXPx *= PauseSkidFactor;
                state.Ai2++;
                if (Mathf.Abs(state.VelocityXPx) < PauseStopThresholdPx)
                    state.VelocityXPx = 0f;
                if (state.Ai2 >= StabbyPauseTicks)
                {
                    state.Ai2 = 0;
                    state.Ai1 = 0;
                }
            }
        }
        else if (npcId == 145 && state.Ai1 >= 3)
        {
            if (targetValid) state.Direction = 1;
            state.SpriteDirection = state.Direction;
            if (state.VelocityYPx == 0f && state.Ai2 == 0 &&
                !targetInFiringBounds)
            {
                state.Ai1 = 0;
            }
            else if (state.VelocityYPx == 0f)
            {
                state.Ai2++;
                state.VelocityXPx *= PauseSkidFactor;
                if (Mathf.Abs(state.VelocityXPx) < PauseStopThresholdPx)
                    state.VelocityXPx = 0f;
                if (state.Ai2 >= BallaPauseTicks)
                {
                    state.Ai2 = 0;
                    state.Ai1 = 0;
                }
            }
            if (state.Ai2 == BallaFireTick)
                state.Shot = Ai038Shot.Aimed;
        }
        else
        {
            if (state.VelocityYPx == 0f)
            {
                if (state.HasLocalAi2 &&
                    state.LocalAi2X == positionX &&
                    state.LocalAi2Z == positionZ)
                {
                    state.Direction *= -1;
                    state.Ai3 = StuckFlipTicks;
                }
                state.LocalAi2X = positionX;
                state.LocalAi2Z = positionZ;
                state.HasLocalAi2 = true;
                if (state.Ai3 == 0 && targetValid)
                    state.Direction = 1;
                state.Ai0++;
                if (state.Ai0 > 2)
                {
                    state.Ai0 = 0;
                    state.Ai1++;
                    state.VelocityYPx = BigHopVelocityPx;
                    state.VelocityXPx += state.Direction * accel *
                        HopBigAccelMultiplier;
                }
                else
                {
                    state.VelocityYPx = SmallHopVelocityPx;
                    state.VelocityXPx += state.Direction * accel *
                        HopSmallAccelMultiplier;
                }
                state.SpriteDirection = state.Direction;
                state.HoppedThisTick = true;
            }
            state.VelocityXPx += state.Direction * accel *
                AirAccelMultiplier;
        }

        if (state.Ai3 > 0)
            state.Ai3--;
        if (state.Direction > 0 && state.VelocityXPx > maxSpeed)
            state.VelocityXPx = maxSpeed;
        if (state.Direction < 0 && state.VelocityXPx < -maxSpeed)
            state.VelocityXPx = -maxSpeed;
        return state;
    }

    public static FrostLegionEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true || !Info.TryGetValue(npcId, out var data))
            return null;
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        float damageMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        // Vanilla hostile projectile scaling (Projectile.hostileDamageScaling).
        float projMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = Math.Max(1, (int)Math.Round(data.Damage * damageMult));
        int shot25 = Math.Max(1, (int)(25 * projMult));
        int shot35 = Math.Max(1, (int)(35 * projMult));
        var enemy = new FrostLegionEnemy
        {
            Name = $"FrostLegionEnemy_{npcId}",
            // Registry key keeps Bestiary, banner and default loot tables wired to the
            // vanilla NPC; SkipRegistryDefaults preserves the scaled stats computed here.
            TypeId = data.NameKey,
            SkipRegistryDefaults = true,
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            Shot25Damage = shot25,
            Shot35Damage = shot35,
            AggroRange = 120f,
            IsFlying = false,
            _state = new Ai038State { Direction = 1, SpriteDirection = 1 },
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = 0.60f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = 0.42f,
                Height = 1.8f,
            },
        });
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 1,
            WalkFrameCount = data.Frames - 1,
            AnimationFps = 12f,
            PixelWorldSize = data.PixelSize,
            BottomOffsetY = data.BottomOffset,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var loot = new LootComponent
        {
            Name = "Loot",
            LootTable = LootComponent.GetDefaultTable(data.NameKey),
        };
        enemy.AddChild(loot);
        enemy.Loot = loot;
        enemy.DroppedItemScene = main.SpawnManager?.DroppedItemScene;
        enemy.DropParent = main.SpawnManager?.EntitiesContainer as Node3D;
        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    /// <summary>Map a registry type ID back to the vanilla NPC id for SpawnManager routing.</summary>
    public static int NpcIdForTypeId(string typeId) => NpcIdForType(typeId);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("frost_enemy");
        AddToGroup("enemy");
        _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
    }

    private void PlayEnemySound(string sound)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, GlobalPosition)) return;
        SoundManager.Play(sound, 0f, 0.04f);
    }

    private void SpawnSnowDust(int count)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.45f, 76, count,
                1.5f, 0.8f, 0.6f, 1.0f, "frost_enemy_dust") != null)
            DustBurstsSpawned++;
    }

    public override void OnTargetPlayerDied(Player deadPlayer, bool anyAlivePlayerRemains)
    {
        base.OnTargetPlayerDied(deadPlayer, anyAlivePlayerRemains);
        if (_target == deadPlayer)
            _target = null;
        if (anyAlivePlayerRemains)
            RefreshTarget();
    }

    public override void OnRemotePlayerDied(long peerId, bool anyAlivePlayerRemains)
    {
        base.OnRemotePlayerDied(peerId, anyAlivePlayerRemains);
        _target = null;
        if (anyAlivePlayerRemains)
            RefreshTarget();
    }

    private void RefreshTarget()
    {
        AggroTarget target = ResolveAggroTarget(hasOldTarget: true);
        _target = target.Found ? (target.LocalPlayer ?? (Node3D?)target.RemotePlayer) : null;
    }

    private bool TargetValid =>
        _target != null && GodotObject.IsInstanceValid(_target) &&
        !(_target is Entity entity && entity.IsDead);

    private bool UpdateAxis()
    {
        if (!TargetValid || _target == null) return false;
        Vector3 delta = _target.GlobalPosition - GlobalPosition;
        delta.Y = 0f;
        if (delta.LengthSquared() < 0.000001f) return false;
        _axis = delta.Normalized();
        return true;
    }

    private void UpdateTargetAxisBeforeStep()
    {
        if (!TargetValid) return;
        bool pauseBranch = NpcId is 144 or 145 && _state.Ai1 >= 3;
        bool hopTarget = !pauseBranch && _state.VelocityYPx == 0f &&
            _state.Ai3 == 0;
        if (pauseBranch || hopTarget)
            UpdateAxis();
    }

    private bool TargetInFiringBounds()
    {
        if (!TargetValid || _target == null) return false;
        Vector3 delta = _target.GlobalPosition - GlobalPosition;
        float horizontal = new Vector2(delta.X, delta.Z).Length() / FrostPixel;
        float vertical = Mathf.Abs(delta.Y) / FrostPixel;
        return horizontal <= FiringHalfWidthPx &&
            vertical <= FiringHalfHeightPx;
    }

    private float ColliderHalfHeight()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f;
        return 0.9f;
    }

    private void ApplyStepResult()
    {
        if (_state.HoppedThisTick)
            HopCount++;
        if (_state.Shot == Ai038Shot.Horizontal)
            FireHorizontalSnowball();
        else if (_state.Shot == Ai038Shot.Aimed)
            FireAimedSnowball();
    }

    private void StepAi038RuntimeTick()
    {
        RefreshTarget();
        UpdateTargetAxisBeforeStep();
        int previousAi1 = _state.Ai1;
        _state = StepAi038State(_state, NpcId, TargetValid,
            TargetInFiringBounds(), GlobalPosition.X, GlobalPosition.Z);
        if (previousAi1 < 3 && _state.Ai1 >= 3)
            PauseCount++;
        ApplyStepResult();

        // NPC.Update gravity after AI (Godot Y-up: subtract 0.3 px/tick²).
        _state.VelocityYPx = Mathf.Max(-FrostMaxFallPxPerTick,
            _state.VelocityYPx - FrostGravityPxPerTickSq);
        Vector3 motion = (_axis * _state.VelocityXPx +
            Vector3.Up * _state.VelocityYPx) * FrostPixel;
        _grounded = false;
        if (motion.LengthSquared() > 0.00000001f)
        {
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (normal.Y > 0.5f && _state.VelocityYPx <= 0f)
                {
                    _state.VelocityYPx = 0f;
                    _grounded = true;
                }
                else if (normal.Y < -0.5f && _state.VelocityYPx > 0f)
                {
                    _state.VelocityYPx = 0f;
                }
            }
        }
        Velocity = Vector3.Zero;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _aiTickAccumulator += dt * 60f;
        int ticks = Math.Min(4, (int)_aiTickAccumulator);
        _aiTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
        {
            if (IsDead) break;
            StepAi038RuntimeTick();
        }
        _model3d?.Update(dt);
    }

    private void FireSnowballProjectile(Vector3 origin, Vector3 velocityPx,
        int damage)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || damage <= 0) return;
        var proj = FrostSnowballProjectile.Spawn(main, Player, origin,
            velocityPx, damage, TypeId);
        if (proj == null) return;
        AttackCount++;
        LastProjectileSprite = "Projectile_109";
    }

    private void FireHorizontalSnowball()
    {
        if (NpcId != 143 || Shot25Damage <= 0) return;
        Vector3 origin = GlobalPosition - _axis *
            (_state.Direction * SnowballOriginBackPx * FrostPixel);
        Vector3 velocityPx = _axis *
            (_state.SpriteDirection * HorizontalSnowballSpeed);
        FireSnowballProjectile(origin, velocityPx, Shot25Damage);
    }

    private void FireAimedSnowball()
    {
        if (NpcId != 145 || Shot35Damage <= 0) return;
        float halfHeight = ColliderHalfHeight();
        Vector3 origin = GlobalPosition -
            _axis * (_state.Direction * SnowballOriginBackPx * FrostPixel) +
            Vector3.Up * (halfHeight - Data.HeightPx * 0.25f * FrostPixel);
        Vector3 targetPoint;
        if (_target != null && GodotObject.IsInstanceValid(_target))
        {
            targetPoint = _target.GlobalPosition;
            if (_target is Player targetPlayer)
                targetPoint.Y += targetPlayer.FeetOffsetY;
        }
        else
        {
            targetPoint = origin + _axis * 4f;
        }
        Vector3 aim = targetPoint - origin;
        if (aim.LengthSquared() < 0.000001f) aim = _axis;
        Vector3 velocityPx = aim.Normalized() * AimedSnowballSpeed;
        FireSnowballProjectile(origin, velocityPx, Shot35Damage);
    }

    /// <summary>Test/showcase helper: fire the normal ranged snowball immediately.</summary>
    public void ForceAttackNowForTest()
    {
        if (NpcId == 143) FireHorizontalSnowball();
    }

    /// <summary>Test/showcase helper: fire the 145 aimed snowball immediately.</summary>
    public void ForceAimedAttackNowForTest()
    {
        if (NpcId == 145) FireAimedSnowball();
    }

    public void SetAiStateForTest(int ai0, int ai1, int ai2)
    {
        _state.Ai0 = ai0;
        _state.Ai1 = ai1;
        _state.Ai2 = ai2;
        _state.Ai3 = 0;
        _state.VelocityYPx = 0f;
        _state.VelocityXPx = 0f;
        _grounded = true;
    }

    /// <summary>
    /// Deterministic AI simulation for regression tests (physics process should be
    /// disabled by the test before calling this). Runs fixed 60 Hz AI_038 ticks
    /// with the vanilla 0.3 gravity against a flat ground at the spawn height.
    /// </summary>
    public void AdvanceForTest(float seconds)
    {
        if (seconds <= 0f) return;
        if (!_simInitialized)
        {
            _simInitialized = true;
            _simGroundY = GlobalPosition.Y;
        }
        int steps = Math.Max(1, Mathf.RoundToInt(seconds * 60f));
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) break;
            RefreshTarget();
            UpdateTargetAxisBeforeStep();
            int previousAi1 = _state.Ai1;
            _state = StepAi038State(_state, NpcId, TargetValid,
                TargetInFiringBounds(), GlobalPosition.X, GlobalPosition.Z);
            if (previousAi1 < 3 && _state.Ai1 >= 3)
                PauseCount++;
            ApplyStepResult();
            _state.VelocityYPx = Mathf.Max(-FrostMaxFallPxPerTick,
                _state.VelocityYPx - FrostGravityPxPerTickSq);
            Vector3 next = GlobalPosition + (_axis * _state.VelocityXPx +
                Vector3.Up * _state.VelocityYPx) * FrostPixel;
            if (next.Y <= _simGroundY && _state.VelocityYPx <= 0f)
            {
                next.Y = _simGroundY;
                _state.VelocityYPx = 0f;
                _grounded = true;
            }
            else
            {
                _grounded = false;
            }
            GlobalPosition = next;
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        // Fold engine knockback into the vanilla px/tick state velocities.
        Vector3 knock = Velocity;
        Vector2 flat = new(knock.X, knock.Z);
        _state.VelocityXPx += flat.Dot(new Vector2(_axis.X, _axis.Z)) /
            (FrostPixel * 60f);
        _state.VelocityYPx += knock.Y / (FrostPixel * 60f);
        Velocity = Vector3.Zero;
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlayEnemySound("NPC_Hit_11");
        HurtSoundCount++;
        int hp = Math.Max(1, Health?.MaxHealth ?? Data.Life);
        int count = Math.Max(1, (int)Math.Ceiling(amount / (double)hp * 100.0));
        SpawnSnowDust(Math.Min(count, 50));
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        PlayEnemySound("NPC_Killed_15");
        DeathSoundCount++;
        SpawnSnowDust(50);
        base.OnDeath();
    }
}
