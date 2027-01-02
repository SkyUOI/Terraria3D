using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Pirate Invasion enemies (vanilla NPC 212 Pirate Deckhand, 213 Pirate Corsair,
/// 214 Pirate Deadeye, 215 Pirate Crossbower, 216 Pirate Captain, 252 Parrot and
/// 662 Pirate's Curse). Classic stats/frame counts come from NPC.SetDefaults and
/// Main.npcFrameCount; AI is a compact 3D adaptation of the fighter/ranged/flying styles.
/// </summary>
public partial class PirateEnemy : enemies.Enemy
{
    public enum PirateBehavior
    {
        GroundMelee,
        GroundRanged,
        CaptainRanged,
        FlyingMelee,
        GhostChase,
    }

    public readonly record struct PirateEnemyInfo(
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int ContactDamage,
        int ShotClassic,
        int HeavyShotClassic,
        float Speed,
        PirateBehavior Behavior,
        float WidthPx,
        float HeightPx,
        string Projectile = "",
        string NameKey = "",
        float PixelSize = 0.03125f);

    public static readonly Dictionary<int, PirateEnemyInfo> Info = new()
    {
        // NPC 212 Pirate Deckhand: 300/17/35, 16 frames, melee.
        [212] = new("NPC_212", 16, 300, 17, 35, 0, 0, 2.5f, PirateBehavior.GroundMelee, 18f, 40f, "", "PirateDeckhand"),
        // NPC 213 Pirate Corsair: 450/22/50, 16 frames, faster melee.
        [213] = new("NPC_213", 16, 450, 22, 50, 0, 0, 3.0f, PirateBehavior.GroundMelee, 18f, 40f, "", "PirateCorsair"),
        // NPC 214 Pirate Deadeye: 225/14/30, 20 frames, Projectile 180 25 damage.
        [214] = new("NPC_214", 20, 225, 14, 30, 25, 0, 3.2f, PirateBehavior.GroundRanged, 18f, 40f, "Projectile_180", "PirateDeadeye"),
        // NPC 215 Pirate Crossbower: 350/20/35, 20 frames, Projectile 82 35 damage.
        [215] = new("NPC_215", 20, 350, 20, 35, 35, 0, 3.0f, PirateBehavior.GroundRanged, 18f, 40f, "Projectile_82", "PirateCrossbower"),
        // NPC 216 Pirate Captain: 3000/30/70, 20 frames, rapid 180 (30) + heavy 240 (100).
        [216] = new("NPC_216", 20, 3000, 30, 70, 30, 100, 2.8f, PirateBehavior.CaptainRanged, 18f, 40f, "Projectile_180", "PirateCaptain"),
        // NPC 252 Parrot: 100/12/80, 5 frames, flying.
        [252] = new("NPC_252", 5, 100, 12, 80, 0, 0, 4.5f, PirateBehavior.FlyingMelee, 32f, 32f, "", "Parrot"),
        // NPC 662 Pirate's Curse (spawned when NPC 216 dies): 500/22/75, 4 frames.
        [662] = new("NPC_662", 4, 500, 22, 75, 0, 0, 6.2f, PirateBehavior.GhostChase, 18f, 40f, "", "PirateGhost"),
    };

    public int NpcId { get; set; }
    public PirateEnemyInfo Data { get; private set; }

    /// <summary>Vanilla NPC 662 Pirate's Curse (PirateGhost, aiStyle 122) constants.</summary>
    public const float PirateGhostPixel = 0.03125f;
    public const float PirateGhostMaxSpeedPx = 4f;
    public const float PirateGhostAccelPx = 2f / 15f;
    public const float PirateGhostSeparationRadiusPx = 50f;
    public const float PirateGhostSeparationPushPx = 0.1f;
    public const float PirateGhostAlphaStep = 5f;
    public const float PirateGhostBaseAlpha = 0.58f;
    public const string PirateGhostSpawnSound = "NPC_Hit_6";

    /// <summary>Pure vanilla AI_122 state (2D velocities mapped to Godot 3D XZ/Y planes).</summary>
    public struct PirateGhostState
    {
        public Vector3 VelocityPx;
        public float Alpha;
        public bool DespawnThisTick;
    }

    private static Vector3 MoveTowardsVector(Vector3 current, Vector3 target, float maxDelta)
    {
        Vector3 delta = target - current;
        float length = delta.Length();
        if (length <= maxDelta || length <= 0.0001f)
            return target;
        return current + delta / length * maxDelta;
    }

    /// <summary>
    /// One vanilla AI_122_PirateGhost tick: velocity/alpha updates, target chase
    /// MoveTowards(target vec capped at 4 px/tick, 2/15 px/tick), same-type
    /// separation within 50 px, and fade-out despawn at alpha >= 255.
    /// </summary>
    public static PirateGhostState StepPirateGhostState(PirateGhostState state,
        Vector3 toTargetPx, bool targetValid, IReadOnlyList<Vector3>? otherSameTypeOffsetsPx = null)
    {
        state.DespawnThisTick = false;
        if (!targetValid)
        {
            state.VelocityPx *= 0.9f;
            state.Alpha = Mathf.Clamp(state.Alpha + PirateGhostAlphaStep, 0f, 255f);
            if (state.Alpha >= 255f)
                state.DespawnThisTick = true;
            return state;
        }

        state.Alpha = Mathf.Clamp(state.Alpha - PirateGhostAlphaStep, 0f, 255f);
        Vector3 targetVelocity = MoveTowardsVector(Vector3.Zero, toTargetPx, PirateGhostMaxSpeedPx);
        state.VelocityPx = MoveTowardsVector(state.VelocityPx, targetVelocity, PirateGhostAccelPx);
        if (otherSameTypeOffsetsPx != null)
        {
            for (int i = 0; i < otherSameTypeOffsetsPx.Count; i++)
            {
                Vector3 offset = otherSameTypeOffsetsPx[i];
                float length = offset.Length();
                if (length >= PirateGhostSeparationRadiusPx || length <= 0.0001f)
                    continue;
                Vector3 push = offset / length * PirateGhostSeparationPushPx;
                state.VelocityPx -= push;
                // Vanilla subtracts the X component a second time.
                state.VelocityPx.X -= push.X;
            }
        }
        return state;
    }

    public float GhostAlpha => _ghostState.Alpha;
    public Vector3 PirateGhostVelocityPx => _ghostState.VelocityPx;
    public int GhostSpawnSoundCount { get; private set; }
    public int GhostDespawnHitSoundCount { get; private set; }
    public bool GhostDespawned => _ghostSilentDespawn;
    public int AttackDamage { get; private set; }
    public int ShotDamage { get; private set; }
    public int HeavyShotDamage { get; private set; }
    public int AttackCount { get; private set; }
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasPirateAudio => HurtSoundCount > 0 || DeathSoundCount > 0;
    public string ProjectileSprite => Data.Projectile;

    private float _attackTimer = 1.1f;
    private float _retargetTimer;
    private Node3D? _target;
    private float _captainTimer = 0.4f;
    private int _captainBurstRemaining = 20;
    private float _animClock;
    private enemies.EnemyModel3D? _model3d;
    private PirateGhostState _ghostState;
    private float _ghostTickAccumulator;
    private bool _ghostSpawnSoundPlayed;
    private bool _ghostSilentDespawn;
    private StandardMaterial3D? _ghostMaterial;
    private readonly List<Vector3> _ghostNeighborOffsets = new();

    public static PirateEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true || !Info.TryGetValue(npcId, out var data))
            return null;
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" => 3f,
            "Legendary" => 4f,
            _ => 1f,
        };
        float damageMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        // Pirate regular enemy projectiles pass their classic damage directly to
        // Projectile.NewProjectile (no 0.8 remap); Projectile hostileDamageScaling then
        // multiplies by 0.5 Journey / 1 Classic / 2 Expert / 3 Master.
        float projMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = Math.Max(1, (int)Math.Round(data.ContactDamage * damageMult));
        int shotDamage = data.ShotClassic > 0 ? Math.Max(1, (int)(data.ShotClassic * projMult)) : 0;
        int heavyShotDamage = data.HeavyShotClassic > 0 ? Math.Max(1, (int)(data.HeavyShotClassic * projMult)) : 0;
        bool flying = data.Behavior is PirateBehavior.FlyingMelee or PirateBehavior.GhostChase;
        float knockbackResistance = npcId == 252
            ? 1f - 0.7f * enemies.NpcDifficultyScaling.KnockbackToEnemiesMultiplier(
                enemies.NpcDifficultyScaling.DifficultyLevel(main.WorldDifficulty))
            : (flying ? 0.25f : 0.2f);
        var enemy = new PirateEnemy
        {
            Name = $"PirateEnemy_{npcId}",
            // Keep the internal TypeId distinct from the bestiary registry key
            // ("PirateGhost"); Entity._Ready applies registry stat defaults only when
            // TypeId matches, which would clobber difficulty-scaled spawn stats.
            TypeId = $"PirateEnemy_{npcId}",
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            ShotDamage = shotDamage,
            HeavyShotDamage = heavyShotDamage,
            AggroRange = 120f,
            IsFlying = flying,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = knockbackResistance,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.32f, data.WidthPx * 0.03125f * 0.42f),
                Height = Mathf.Max(1.0f, data.HeightPx * 0.03125f),
            },
        };
        enemy.AddChild(collider);
        enemy.HitCollider = collider;
        var raw = LocalAssets.RawImage(data.Sprite);
        float frameH = raw == null ? data.HeightPx : raw.GetHeight() / (float)Mathf.Max(1, data.Frames);
        float frameWorldH = frameH * data.PixelSize;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = data.Frames,
            AnimationFps = 11f,
            PixelWorldSize = data.PixelSize,
            BottomOffsetY = -frameWorldH * 0.5f,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        if (flying)
            enemy.CollisionMask = npcId == 252 ? 1u : 0u;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("pirate_enemy");
        AddToGroup("enemy");
        if (NpcId == 662)
            ApplyGhostAppearance();
        _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
        if (NpcId == 252)
            InitializeParrotAi005Runtime();
    }

    private void ApplyGhostAppearance()
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        var mesh = sprite?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (mesh?.MaterialOverride is StandardMaterial3D mat)
        {
            mat.AlbedoColor = new Color(0.78f, 0.95f, 1f, PirateGhostBaseAlpha);
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            mat.EmissionEnabled = true;
            mat.Emission = new Color(0.35f, 0.8f, 1f);
            mat.EmissionEnergyMultiplier = 0.85f;
            _ghostMaterial = mat;
        }
        UpdateGhostVisualAlpha();
    }

    private void UpdateGhostVisualAlpha()
    {
        if (_ghostMaterial == null) return;
        float opacity = Mathf.Clamp(1f - _ghostState.Alpha / 255f, 0f, 1f);
        var color = _ghostMaterial.AlbedoColor;
        color.A = PirateGhostBaseAlpha * opacity;
        _ghostMaterial.AlbedoColor = color;
    }

    private static string HitSoundForNpc(int npcId) => npcId switch
    {
        252 => "NPC_Hit_46",
        _ => "NPC_Hit_1",
    };

    private static string DeathSoundForNpc(int npcId) => npcId switch
    {
        252 => "NPC_Killed_48",
        662 => "NPC_Killed_6",
        _ => "NPC_Killed_1",
    };

    private void PlayEnemySound(string sound)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, GlobalPosition)) return;
        SoundManager.Play(sound, 0f, 0.04f);
    }

    private void SpawnDust(int count, int dustId, float speed = 1.5f, float scale = 1f, bool noGravity = false)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, dustId, count,
                speed, 0.8f, 0.6f, scale, "pirate_enemy_dust", noGravity) != null)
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

    public override void _PhysicsProcess(double delta)
    {
        if (NpcId is 212 or 213)
        {
            base._PhysicsProcess(delta);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            Velocity = Ai003FighterDisplayVelocity;
            _model3d?.Update((float)delta);
            Velocity = Vector3.Zero;
            return;
        }
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _animClock += dt;
        _retargetTimer -= dt;
        if (_retargetTimer <= 0f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 1.0f;
            RefreshTarget();
        }
        if (_target == null) return;
        if (NpcId == 662)
        {
            TickPirateGhost(dt);
            _model3d?.Update(dt);
            return;
        }
        if (NpcId == 252)
        {
            TickParrotAi005(dt);
            _model3d?.Update(dt);
            return;
        }
        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();

        if (Data.Behavior is PirateBehavior.FlyingMelee or PirateBehavior.GhostChase)
        {
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
            Vector3 wobble = Data.Behavior == PirateBehavior.FlyingMelee
                ? new Vector3(0f, Mathf.Sin(_animClock * 4.2f + NpcId) * 0.15f, 0f)
                : Vector3.Zero;
            Velocity = dir * MoveSpeed + wobble;
            MoveAndSlide();
            _model3d?.Update(dt);
            return;
        }

        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        if (Data.Behavior is PirateBehavior.GroundRanged or PirateBehavior.CaptainRanged)
        {
            float preferredMin = NpcId == 216 ? 11f : 8f;
            float preferredMax = NpcId == 216 ? 17f : 13f;
            if (flatDist > preferredMax)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < preferredMin)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.7f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.7f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            if (NpcId == 216)
                TickCaptainFiring(dt, targetCenter, dist);
            else
                TickRanged(dt, dist, targetCenter);
        }
        else
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
        _model3d?.Update(dt);
    }

    private void EnsureGhostSpawnSound()
    {
        if (_ghostSpawnSoundPlayed) return;
        _ghostSpawnSoundPlayed = true;
        GhostSpawnSoundCount++;
        PlayEnemySound(PirateGhostSpawnSound);
    }

    private void TickPirateGhost(float dt)
    {
        if (IsDead) return;
        EnsureGhostSpawnSound();
        _ghostTickAccumulator += dt * 60f;
        int steps = (int)_ghostTickAccumulator;
        if (steps <= 0) return;
        _ghostTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepPirateGhostTick();
        }
    }

    private void StepPirateGhostTick()
    {
        var target = _target as Node3D;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            target.IsInsideTree() && !(target is Player { IsDead: true });
        Vector3 toTargetPx = Vector3.Zero;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            toTargetPx = (targetCenter - GlobalPosition) / PirateGhostPixel;
        }

        _ghostNeighborOffsets.Clear();
        foreach (Node node in GetTree().GetNodesInGroup("pirate_enemy"))
        {
            if (node == this || node is not PirateEnemy other) continue;
            if (!GodotObject.IsInstanceValid(other) || other.IsDead) continue;
            if (other.NpcId != 662) continue;
            _ghostNeighborOffsets.Add((other.GlobalPosition - GlobalPosition) / PirateGhostPixel);
        }

        _ghostState = StepPirateGhostState(_ghostState, toTargetPx, targetValid, _ghostNeighborOffsets);
        UpdateGhostVisualAlpha();
        if (_ghostState.DespawnThisTick)
        {
            _ghostSilentDespawn = true;
            Health?.Kill();
            return;
        }
        GlobalPosition += _ghostState.VelocityPx * PirateGhostPixel;
        Velocity = _ghostState.VelocityPx * PirateGhostPixel * 60f;
    }

    public void RefreshPirateGhostTargetForTest()
    {
        _retargetTimer = 1f;
        RefreshTarget();
    }

    public void ResetPirateGhostStateForTest()
    {
        _ghostState = default;
        _ghostTickAccumulator = 0f;
        _ghostSilentDespawn = false;
        UpdateGhostVisualAlpha();
    }

    public void SetPirateGhostVelocityForTest(Vector3 velocityPx) =>
        _ghostState.VelocityPx = velocityPx;

    public void SetPirateGhostTargetForTest(Node3D? target) => _target = target;

    public void SetPirateGhostAlphaForTest(float alpha)
    {
        _ghostState.Alpha = Mathf.Clamp(alpha, 0f, 255f);
        UpdateGhostVisualAlpha();
    }

    public void AdvancePirateGhostForTest(int ticks)
    {
        if (NpcId != 662 || IsDead) return;
        EnsureGhostSpawnSound();
        for (int i = 0; i < ticks; i++)
        {
            if (IsDead) return;
            StepPirateGhostTick();
        }
    }

    private void TickRanged(float dt, float dist, Vector3 targetCenter)
    {
        if (string.IsNullOrEmpty(Data.Projectile) || dist > 26f) return;
        _attackTimer -= dt;
        if (_attackTimer > 0f) return;
        _attackTimer = NpcId == 215 ? 1.7f : 1.4f;
        FireProjectile(Data.Projectile, ShotDamage, NpcId == 215 ? 24f : 18f, 0.12f);
    }

    private void TickCaptainFiring(float dt, Vector3 targetCenter, float dist)
    {
        if (dist > 28f) return;
        _captainTimer -= dt;
        if (_captainTimer > 0f) return;
        if (_captainBurstRemaining > 0)
        {
            FireProjectile("Projectile_180", ShotDamage, 16f, 0.08f);
            _captainBurstRemaining--;
            _captainTimer = _captainBurstRemaining > 0 ? 0.16f : 3.0f;
        }
        else
        {
            FireProjectile("Projectile_240", HeavyShotDamage, 26f, 0f);
            _captainBurstRemaining = 20;
            _captainTimer = 0.25f;
        }
    }

    private void FireProjectile(string sprite, int damage, float speed, float spreadRadians)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || damage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.75f;
        Vector3 targetCenter = _target != null && GodotObject.IsInstanceValid(_target)
            ? _target.GlobalPosition + Vector3.Up * 0.85f
            : origin + Vector3.Forward * 5f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        if (spreadRadians > 0f)
            aim = aim.Rotated(Vector3.Up, (float)GD.RandRange(-spreadRadians, spreadRadians));
        var proj = new BossHazardProjectile
        {
            Name = sprite == "Projectile_240" ? "PirateCannonball" : "PirateProjectile",
            Velocity = aim * speed,
            Damage = damage,
            Radius = sprite == "Projectile_240" ? 0.42f : (sprite == "Projectile_82" ? 0.3f : 0.26f),
            LifeSeconds = 4.5f,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = sprite == "Projectile_240" ? new Color(0.45f, 0.45f, 0.48f) : new Color(1f, 0.62f, 0.28f),
            SpriteName = sprite,
            SpriteFrames = sprite == "Projectile_82" ? 4 : 1,
            SpritePixelWorldSize = sprite switch
            {
                "Projectile_82" => 0.045f,
                "Projectile_180" => 0.06f,
                "Projectile_240" => 0.06f,
                _ => 0.05f,
            },
            SpriteFps = 12f,
            DisableTerrainCollision = true,
        };
        proj.AddToGroup("pirate_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        AttackCount++;
    }

    public void NotifyPirateAiAttackFired() => AttackCount++;

    /// <summary>Test/showcase helper: fire the normal projectile immediately.</summary>
    public void ForceAttackNowForTest()
    {
        if (string.IsNullOrEmpty(Data.Projectile) || ShotDamage <= 0) return;
        FireProjectile(Data.Projectile, ShotDamage, NpcId == 215 ? 24f : 18f, 0f);
    }

    /// <summary>Test/showcase helper: Pirate Captain heavy cannonball (Projectile 240).</summary>
    public void ForceHeavyAttackNowForTest()
    {
        if (NpcId != 216 || HeavyShotDamage <= 0) return;
        FireProjectile("Projectile_240", HeavyShotDamage, 26f, 0f);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        if (NpcId == 252 && _isParrotAi005)
            FoldParrotAi005Knockback();
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlayEnemySound(HitSoundForNpc(NpcId));
        HurtSoundCount++;
        int hp = Math.Max(1, Health?.MaxHealth ?? Data.Life);
        int count = Math.Max(1, (int)Math.Ceiling(amount / (double)hp * 100.0));
        if (NpcId == 662)
            SpawnDust(count, 180, 1.8f, 1.4f, true);
        else
            SpawnDust(count, 5, 1.2f);
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (_ghostSilentDespawn)
        {
            // Vanilla AI_122 invalid-target branch calls StrikeNPCNoInteraction(9999):
            // NPC_Hit_1, HitEffect 50x dust 180 (scale 1.4 noGravity), checkDead
            // NPC_Killed_6, without player interaction/rewards.
            PlayEnemySound(HitSoundForNpc(NpcId));
            GhostDespawnHitSoundCount++;
            PlayEnemySound(DeathSoundForNpc(NpcId));
            DeathSoundCount++;
            SpawnDust(50, 180, 2.2f, 1.4f, true);
            main?.Network?.NotifyEntityDied(this);
            QueueFree();
            return;
        }
        PlayEnemySound(DeathSoundForNpc(NpcId));
        DeathSoundCount++;
        if (NpcId == 662)
            SpawnDust(50, 180, 2.2f, 1.4f, true);
        else
            SpawnDust(50, 5, 2.5f);
        var events = main?.WorldEvents;
        events?.NotifyPirateEnemyKilled(NpcId);
        if (NpcId == 216 && main != null && main.Network?.IsClient != true)
        {
            // Vanilla DoDeathEvents case 216: SpawnBoss(x, y, 662, target) — Pirate's Curse.
            Spawn(main, 662, GlobalPosition + Vector3.Up * 0.2f);
        }
        if (main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
            var drops = PirateDropCatalog.RollEnemyDrops(NpcId, NextRoll);
            foreach (var drop in drops)
                main.SpawnManager.SpawnDroppedItem(drop.ItemId, drop.Amount, GlobalPosition + Vector3.Up * 0.4f);
        }
        base.OnDeath();
    }
}
