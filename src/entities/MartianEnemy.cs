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
/// Martian Madness ground/sky enemies (vanilla NPC 381/382/383/385/386/387/388/389/390/391/520).
/// Classic stats and frame grids come from NPC.SetDefaults / Main.npcFrameCount; Tesla Turret
/// 387 uses pure AI_073, Martian Drone 388 uses pure AI_074, Scutlix Gunner 390 uses pure
/// AI_075 over the Scutlix mount 391 AI_003 profile, and 381/382/383/385/386/389/391/520
/// use the shared pure AI_003 core with a fixed-60Hz Martian runtime (520 takes the special
/// ranged/flag17 branch). Regular Martians scale by EnemyMaxLifeMultiplier and
/// EnemyDamageMultiplier with no life tweak.
/// </summary>
public partial class MartianEnemy : Entity
{
    public enum MartianBehavior
    {
        GroundMelee,
        GroundRanged,
        FlyingMelee,
        StationaryRanged,
    }

    public readonly record struct MartianEnemyInfo(
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int ContactDamage,
        int ShotClassic,
        int ShotExpert,
        float Speed,
        MartianBehavior Behavior,
        float PixelSize,
        float WidthPx,
        float HeightPx,
        string Projectile = "",
        string NameKey = "",
        string RiderSprite = "",
        int RiderFrames = 0);

    public static readonly Dictionary<int, MartianEnemyInfo> Info = new()
    {
        // NPC 381 Brain Scrambler (Projectile 436, 24 damage -> 24*0.8 remap).
        [381] = new("NPC_381", 9, 350, 25, 50, 24, 19, 4.2f, MartianBehavior.GroundRanged, 0.03125f, 18f, 40f,
            "Projectile_436", "BrainScrambler"),
        // NPC 382 Ray Gunner (Projectile 438, 30 damage -> *0.8 remap).
        [382] = new("NPC_382", 9, 350, 25, 50, 30, 24, 3.6f, MartianBehavior.GroundRanged, 0.03125f, 18f, 40f,
            "Projectile_438", "RayGunner"),
        // NPC 383 Martian Officer (melee; vanilla deploys NPC 384 Force Bubble).
        [383] = new("NPC_383", 9, 300, 50, 75, 0, 0, 3.4f, MartianBehavior.GroundMelee, 0.03125f, 18f, 40f,
            "", "MartianOfficer"),
        // NPC 385 Gray Grunt / 386 Martian Engineer / 387 Tesla Turret (deployed by engineers).
        [385] = new("NPC_385", 9, 750, 30, 80, 0, 0, 3.2f, MartianBehavior.GroundMelee, 0.03125f, 18f, 40f,
            "", "GrayGrunt"),
        [386] = new("NPC_386", 11, 400, 34, 40, 0, 0, 3.5f, MartianBehavior.GroundMelee, 0.03125f, 18f, 40f,
            "", "MartianEngineer"),
        [387] = new("NPC_387", 2, 200, 40, 10, 35, 28, 0f, MartianBehavior.StationaryRanged, 0.03125f, 20f, 50f,
            "Projectile_435", "MartianTurret"),
        // NPC 388 Martian Drone (2-frame flying dive bomber).
        [388] = new("NPC_388", 2, 300, 16, 60, 0, 0, 6.5f, MartianBehavior.FlyingMelee, 0.03125f, 40f, 30f,
            "", "MartianDrone"),
        // NPC 389 Gigazapper (Projectile 437 fixed 25 damage).
        [389] = new("NPC_389", 9, 600, 38, 75, 25, 25, 4.4f, MartianBehavior.GroundRanged, 0.03125f, 18f, 40f,
            "Projectile_437", "GigaZapper"),
        // NPC 390 Scutlix Gunner (rider NPC_390 above mount NPC_391; combined actor).
        [390] = new("NPC_391", 6, 350, 30, 65, 30, 30, 4.2f, MartianBehavior.GroundRanged, 0.03125f, 60f, 40f,
            "Projectile_438", "ScutlixRider", "NPC_390", 5),
        [391] = new("NPC_391", 6, 600, 30, 85, 0, 0, 4.2f, MartianBehavior.GroundMelee, 0.03125f, 60f, 40f,
            "", "Scutlix"),
        // NPC 520 Martian Walker (34x110 hitbox, 8 sprite frames, fires
        // Projectile 592). Raw shot damage 35; outside 381..392 x0.8 remap.
        [520] = new("NPC_520", 8, 2000, 40, 60, 35, 35, 2.2f, MartianBehavior.GroundRanged, 0.03125f, 34f, 110f,
            "Projectile_592", "MartianWalker"),
    };

    public int NpcId { get; set; }
    public MartianEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public int ShotDamage { get; private set; }
    public int AttackCount { get; private set; }
    public int TurretsDeployed { get; private set; }
    public string ProjectileSprite => Data.Projectile;
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasMartianAudio => HurtSoundCount > 0 || DeathSoundCount > 0;
    public MartianForceBubble? ForceBubble => _forceBubble;
    public bool HasForceBubble =>
        _forceBubble != null && GodotObject.IsInstanceValid(_forceBubble) && !_forceBubble.IsDead &&
        !_forceBubble.IsQueuedForDeletion();
    public int ForceBubblesSpawned { get; private set; }
    public float ForceBubbleRespawnTicks => _forceBubbleState.LocalAi0;

    private float _attackTimer = 1.2f;
    private float _retargetTimer;
    private float _turretTimer = 1.8f;
    private Node3D? _target;
    private MartianForceBubble? _forceBubble;
    private MartianForceBubble.OfficerBubbleState _forceBubbleState;
    private readonly MartianForceBubble.OfficerBubbleEvents _forceBubbleEvents = new();
    private enemies.EnemyModel3D? _model3d;

    // Vanilla NPC.CheckActive (NPC.cs 64907-65000) / EncourageDespawn
    // (5327-5341) shared despawn clock for every Martian Madness NPC.
    private readonly AiDespawnClock _martianDespawnClock = new();
    private float _martianDespawnAccumulator;
    private bool _martianDespawnEncourageRequested;
    private int _martianDespawnEncourageTicks = 10;
    private bool _martianDespawnDiscourageRequested;
    private int _martianDespawnDiscourageTicks;

    public int AiDespawnTimeLeft => _martianDespawnClock.TimeLeft;
    public bool AiDespawnEncouraged => _martianDespawnClock.DespawnEncouraged;
    public bool AiDespawnRemoved { get; private set; }

    public void SetAiDespawnClockForTest(int timeLeft, bool encouraged)
    {
        _martianDespawnClock.SetState(timeLeft, encouraged);
        AiDespawnRemoved = false;
    }

    public void ResetAiDespawnClockForTest()
    {
        _martianDespawnClock.Reset();
        AiDespawnRemoved = false;
        _martianDespawnAccumulator = 0f;
    }

    public void AdvanceAiDespawnClockForTest(int ticks)
    {
        ApplyMartianDespawnRequests();
        for (int i = 0; i < Math.Max(0, ticks) && !AiDespawnRemoved; i++)
            StepMartianDespawnClockOnce();
    }

    private void ApplyMartianDespawnRequests()
    {
        if (_martianDespawnEncourageRequested)
        {
            _martianDespawnClock.Encourage(_martianDespawnEncourageTicks);
            _martianDespawnEncourageRequested = false;
            _martianDespawnEncourageTicks = 10;
        }
        if (_martianDespawnDiscourageRequested)
        {
            _martianDespawnClock.Discourage(_martianDespawnDiscourageTicks);
            _martianDespawnDiscourageRequested = false;
        }
    }

    private void RequestMartianDespawnEncourage(int ticks)
    {
        if (ticks > 0) _martianDespawnEncourageTicks = ticks;
        _martianDespawnEncourageRequested = true;
    }

    private void RequestMartianDespawnDiscourage(int ticks)
    {
        if (ticks > 0) _martianDespawnDiscourageTicks = ticks;
        _martianDespawnDiscourageRequested = true;
    }

    private Vector2 MartianDespawnColliderHalfExtents()
    {
        var collider = HitCollider ?? GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (collider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (collider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
                box.Size.Y * 0.5f);
        if (collider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(Mathf.Max(0.35f, Data.WidthPx * 0.03125f * 0.42f),
            Mathf.Max(0.5f, Data.HeightPx * 0.03125f * 0.5f));
    }

    private Player? ResolveMartianDespawnPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0
            ? players[0] as Player
            : null;
    }

    private void StepMartianDespawnClock(float dt)
    {
        if (IsDead || IsQueuedForDeletion() || dt <= 0f) return;
        ApplyMartianDespawnRequests();
        _martianDespawnAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_martianDespawnAccumulator);
        if (steps <= 0) return;
        _martianDespawnAccumulator -= steps;
        for (int i = 0; i < steps && !AiDespawnRemoved; i++)
            StepMartianDespawnClockOnce();
    }

    private void StepMartianDespawnClockOnce()
    {
        if (IsDead || IsQueuedForDeletion() || AiDespawnRemoved) return;
        Player? target = ResolveMartianDespawnPlayer();
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target);
        Vector3 playerCenter = hasTarget
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + new Vector3(10000f, 0f, 0f);
        Vector2 half = MartianDespawnColliderHalfExtents();
        if (!_martianDespawnClock.Step(GlobalPosition, playerCenter,
            half.X, half.Y))
            return;
        AiDespawnRemoved = true;
        QueueFree();
    }

    public static MartianEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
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
        // Vanilla hostile projectile damage scaling (HostileProjectileDamageMultiplier):
        // Journey 0.5, Classic 1, Expert 2, Master 3; GetAttackDamage_ForProjectiles maps
        // Classic->Expert inputs before that multiplier.
        float projMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        float preShot = difficulty is "Expert" or "Master" or "Legendary"
            ? data.ShotExpert
            : data.ShotClassic;
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = Math.Max(1, (int)Math.Round(data.ContactDamage * damageMult));
        int shotDamage = data.ShotClassic > 0
            ? Math.Max(1, (int)(preShot * projMult))
            : 0;
        bool flying = data.Behavior == MartianBehavior.FlyingMelee;
        bool stationary = data.Behavior == MartianBehavior.StationaryRanged;
        var enemy = new MartianEnemy
        {
            Name = $"MartianEnemy_{npcId}",
            TypeId = $"MartianEnemy_{npcId}",
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            ShotDamage = shotDamage,
            AggroRange = 120f,
            IsFlying = flying,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            // Vanilla knockBackResist 0 (Martian Walker 520) maps to full
            // resistance in this repo's inverted KnockbackResistance scale.
            KnockbackResistance = npcId == 520 ? 1f : flying ? 0.25f : 0.2f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.35f, data.WidthPx * 0.03125f * 0.42f),
                Height = Mathf.Max(1.0f, data.HeightPx * 0.03125f),
            },
        });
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
        if (!string.IsNullOrEmpty(data.RiderSprite) && data.RiderFrames > 0)
        {
            var riderRaw = LocalAssets.RawImage(data.RiderSprite);
            float riderFrameH = riderRaw == null ? 46f : riderRaw.GetHeight() / (float)data.RiderFrames;
            enemy.AddChild(new Hd2dSprite
            {
                Name = "RiderSprite",
                SpriteName = data.RiderSprite,
                TotalFrames = data.RiderFrames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = data.RiderFrames,
                AnimationFps = 10f,
                PixelWorldSize = data.PixelSize,
                BottomOffsetY = -riderFrameH * data.PixelSize * 0.5f,
                Position = new Vector3(0f, frameWorldH * 0.22f, 0f),
                AlwaysAnimate = true,
            });
        }
        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        if (flying || stationary)
            enemy.CollisionMask = 0;
        if (npcId == 387)
        {
            // Tesla turret is invulnerable during its 120-tick deploy (ai[1] 0..120).
            enemy.DamageImmune = true;
        }
        if (npcId == 383)
            // Vanilla NPC 383 creates NPC 384 on its first AI tick (ai[2] == 0, localAI[0] == 0).
            enemy._forceBubbleState = new MartianForceBubble.OfficerBubbleState();
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_enemy");
        AddToGroup("enemy");
        if (NpcId == 390)
        {
            // Combined Scutlix Gunner (NPC 390): the 2D host draws the mount (NPC_391)
            // plus an offset RiderSprite (NPC_390). Mount both packed models, keeping
            // the rider above the mount saddle instead of dropping the mount model.
            _model3d = enemies.EnemyModel3D.TryAttach(this, "Scutlix");
            if (_model3d != null && GetNodeOrNull<Node3D>("Enemy3dModel") is { } mountRoot)
            {
                enemies.EnemyModel3D.AttachChildModel(mountRoot, "ScutlixRider",
                    new Vector3(0f, 0.40f, 0f), "RiderModel");
            }
        }
        else
        {
            _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
        }
        if (IsAi003MartianNpc(NpcId))
            EnsureAi003MartianConfigured();
        if (NpcId == 390)
            EnsureAi075Initialized();
    }

    private static string HitSoundForNpc(int npcId) => npcId switch
    {
        387 => "NPC_Hit_53",
        388 => "NPC_Hit_42",
        391 => "NPC_Hit_51",
        520 => "NPC_Hit_4",
        _ => "NPC_Hit_39",
    };

    private static string DeathSoundForNpc(int npcId) => npcId switch
    {
        387 => "NPC_Killed_56",
        388 => "NPC_Killed_44",
        391 => "NPC_Killed_54",
        520 => "NPC_Killed_14",
        _ => "NPC_Killed_57",
    };

    private void PlayEnemySound(string sound)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, GlobalPosition)) return;
        SoundManager.Play(sound, 0f, 0.04f);
    }

    private void SpawnDust(int count, int dustId, float speed = 1.6f, float scale = 1f, bool noGravity = false)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, dustId, count,
                speed, 0.82f, 0.55f, scale, "martian_enemy_dust", noGravity) != null)
            DustBurstsSpawned++;
    }

    private void SpawnForceBubbleInternal(Main? main = null)
    {
        main ??= GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var bubble = MartianForceBubble.Spawn(main, this, GlobalPosition);
        if (bubble == null) return;
        _forceBubble = bubble;
        ForceBubblesSpawned++;
    }

    private void TickOfficerBubble()
    {
        if (NpcId != 383) return;
        var main = GetTree()?.CurrentScene as Main;
        var ctx = new MartianForceBubble.OfficerBubbleContext
        {
            BubbleActive = HasForceBubble,
            CanSpawn = main != null && main.Network?.IsClient != true,
        };
        _forceBubbleState = MartianForceBubble.StepOfficerBubble(
            _forceBubbleState, ctx, _forceBubbleEvents);
        if (_forceBubbleEvents.SpawnBubble)
        {
            SpawnForceBubbleInternal(main);
            if (!HasForceBubble)
            {
                // Deployment failed (e.g. no scene/network client): mirror an inactive
                // bubble slot so the next tick enters the 180-tick cooldown.
                _forceBubbleState.BubbleSlotAssigned = false;
                _forceBubbleState.LocalAi0 = -1f;
                _forceBubbleState.Immune = false;
                _forceBubbleEvents.Immune = false;
            }
        }
        DamageImmune = _forceBubbleEvents.Immune;
    }

    public void NotifyForceBubbleDestroyed(MartianForceBubble bubble)
    {
        if (!ReferenceEquals(bubble, _forceBubble)) return;
        _forceBubble = null;
        if (IsDead) return;
        DamageImmune = false;
        // Vanilla 383 observes the dead slot on its next AI tick and starts
        // localAI[0]=180 before decrementing to 179. Pre-arm the same 180 here
        // so the next tick's decrement lands on 179 even if physics is paused
        // (test/off-screen) and observers see the pending cooldown immediately.
        _forceBubbleState.BubbleSlotAssigned = false;
        _forceBubbleState.Immune = false;
        if (_forceBubbleState.LocalAi0 == -1f)
            _forceBubbleState.LocalAi0 = MartianForceBubble.Ai072RespawnCooldownTicks;
    }

    /// <summary>Deterministic test helper: advance the 180-tick Force Bubble respawn cooldown.</summary>
    public void AdvanceForceBubbleRespawnForTest(float seconds)
    {
        if (NpcId != 383 || HasForceBubble) return;
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds * 60f));
        for (int i = 0; i < steps && !HasForceBubble; i++)
            TickOfficerBubble();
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
        if (!TickEntityBaseStatus((float)delta)) return;
        try
        {
            TickMartianAi(delta);
        }
        finally
        {
            StepMartianDespawnClock((float)delta);
        }
    }

    private void TickMartianAi(double delta)
    {
        float dt = (float)delta;
        if (NpcId == 383)
            TickOfficerBubble();
        if (NpcId == 387)
        {
            TickAi073Runtime(dt);
            _model3d?.Update(dt);
            return;
        }
        if (NpcId == 388)
        {
            TickAi074Runtime(dt);
            _model3d?.Update(dt);
            Velocity = Vector3.Zero;
            return;
        }
        if (IsAi003MartianNpc(NpcId))
        {
            TickAi003Martian(dt);
            _model3d?.Update(dt);
            Velocity = Vector3.Zero;
            return;
        }
        if (NpcId == 390)
        {
            TickAi075ScutlixGunner(dt);
            _model3d?.Update(dt);
            Velocity = Vector3.Zero;
            return;
        }
        _retargetTimer -= dt;
        if (_retargetTimer <= 0f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 1.0f;
            RefreshTarget();
        }
        if (_target == null) return;
        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();

        if (Data.Behavior == MartianBehavior.StationaryRanged)
        {
            Velocity = Vector3.Zero;
            TickRanged(dt, dist, targetCenter, Vector3.Up * 0.75f);
            _model3d?.Update(dt);
            return;
        }
        if (NpcId == 386)
            TickEngineerTurret(dt);

        if (Data.Behavior == MartianBehavior.FlyingMelee)
        {
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
            Velocity = dir * MoveSpeed;
            MoveAndSlide();
            _model3d?.Update(dt);
            return;
        }

        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        if (Data.Behavior == MartianBehavior.GroundRanged)
        {
            if (flatDist > 10f)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < 5f)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.7f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.7f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            TickRanged(dt, dist, targetCenter, Vector3.Up * 0.55f);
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

    private void TickEngineerTurret(float dt)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        _turretTimer -= dt;
        if (_turretTimer > 0f) return;
        _turretTimer = 3.0f;
        int turrets = 0;
        int engineers = 0;
        foreach (Node node in GetTree().GetNodesInGroup("martian_enemy"))
        {
            if (node is not MartianEnemy e || !GodotObject.IsInstanceValid(e) || e.IsDead || e.IsQueuedForDeletion())
                continue;
            if (e.NpcId == 387) turrets++;
            else if (e.NpcId == 386) engineers++;
        }
        // Vanilla NPC 386 cap: CountNPCS(387) >= 4 * CountNPCS(386) blocks deployment.
        if (turrets >= Math.Max(1, engineers) * 4) return;
        SpawnTurretNearby();
    }

    private MartianEnemy? SpawnTurretNearby()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return null;
        float side = GD.Randf() < 0.5f ? -1.2f : 1.2f;
        var turret = Spawn(main, 387, GlobalPosition + new Vector3(side, 0.2f, (GD.Randf() - 0.5f) * 0.8f));
        if (turret != null) TurretsDeployed++;
        return turret;
    }

    private void TickRanged(float dt, float dist, Vector3 targetCenter, Vector3 muzzleOffset)
    {
        if (string.IsNullOrEmpty(Data.Projectile) || dist > 24f) return;
        _attackTimer -= dt;
        if (_attackTimer > 0f) return;
        _attackTimer = NpcId switch
        {
            381 or 382 => 1.8f,
            387 => 3.0f,
            389 => 0.8f,
            390 => 1.6f,
            520 => 1.8f,
            _ => 1.8f,
        };
        FireRangedProjectile(targetCenter, muzzleOffset);
    }

    private void FireRangedProjectile(Vector3 targetCenter, Vector3 muzzleOffset)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || string.IsNullOrEmpty(Data.Projectile)) return;
        Vector3 origin = GlobalPosition + muzzleOffset;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        float speed = NpcId switch
        {
            381 => 15f,
            382 => 13f,
            387 => 22f,
            389 => 12f,
            390 => 13f,
            520 => 15f,
            _ => 13f,
        };
        var proj = new BossHazardProjectile
        {
            Name = "MartianEnemyBolt",
            Velocity = aim * speed,
            Damage = ShotDamage,
            Radius = NpcId == 520 ? 0.5f : 0.32f,
            LifeSeconds = 4.0f,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = new Color(0.45f, 0.88f, 1f),
            SpriteName = Data.Projectile,
            SpriteFrames = NpcId switch { 435 or 436 => 2, _ => 1 },
            SpritePixelWorldSize = NpcId switch
            {
                435 => 0.04f,
                436 => 0.05f,
                437 => 0.07f,
                438 => 0.06f,
                592 => 0.06f,
                _ => 0.045f,
            },
            DisableTerrainCollision = true,
        };
        if (NpcId == 387)
        {
            // Vanilla Projectile 435 MartianTurretBolt: 2/3 chance Electrified 300 ticks.
            proj.HitBuffId = "Electrified";
            proj.HitBuffDurationSeconds = 5f;
            proj.HitBuffChance = 2f / 3f;
        }
        else if (NpcId == 389)
        {
            // Vanilla Projectile 437 GigaZapperSpear: Electrified for 4..8 seconds.
            proj.HitBuffId = "Electrified";
            proj.HitBuffDurationSeconds = GD.RandRange(4, 8);
            proj.HitBuffChance = 1f;
        }
        proj.AddToGroup("martian_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        AttackCount++;
    }

    /// <summary>Test/showcase helper: fire a projectile immediately.</summary>
    public void ForceAttackNowForTest()
    {
        if (NpcId == 387)
        {
            EnsureAi073Initialized();
            _ai073.Ai0 = 0f;
            _ai073.Ai1 = Ai073DeployTicks + 1f;
            _ai073.Invulnerable = false;
            _ai073.Alpha = 0f;
            _ai073.JustHit = false;
            _ai073PendingHit = false;
        }
        DamageImmune = false;
        Vector3 targetCenter = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition + Vector3.Forward;
        FireRangedProjectile(targetCenter, Vector3.Up * 0.55f);
    }

    /// <summary>Test/showcase helper: deploy a Tesla Turret (NPC 387) immediately.</summary>
    public MartianEnemy? ForceDeployTurretForTest() => SpawnTurretNearby();

    private static (int DustId, float Scale) HitDustProfile(int npcId) => npcId switch
    {
        387 or 520 => (226, 0.5f),
        388 => (226, 0.5f),
        _ => (227, 1f),
    };

    private int HitDustCount(int npcId, int amount)
    {
        int hp = Math.Max(1, Health?.MaxHealth ?? Data.Life);
        double perHit = npcId switch
        {
            387 or 520 => amount / (double)hp * 20.0,
            388 => amount / (double)hp * 50.0,
            _ => amount / (double)(hp * 50.0),
        };
        return Math.Max(1, (int)Math.Ceiling(perHit));
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        if (NpcId == 387)
            _ai073PendingHit = true;
        if (NpcId == 388)
        {
            if (_ai074Initialized && _ai074State.Ai0 != 3)
                _ai074State.VelocityPx += Velocity / (Ai074Pixel * 60f);
            Velocity = Vector3.Zero;
        }
        if (IsAi003MartianNpc(NpcId))
        {
            EnsureAi003MartianConfigured();
            if (_ai003MartianActive)
                _ai003MartianState.VelocityPx +=
                    Velocity / (enemies.Enemy.Ai003FighterPixel * 60f);
            _ai003MartianJustHit = true;
            Velocity = Vector3.Zero;
        }
        if (NpcId == 390)
        {
            EnsureAi075Initialized();
            _ai075MountState.VelocityPx +=
                Velocity / (enemies.Enemy.Ai003FighterPixel * 60f);
            _ai075JustHit = true;
            Velocity = Vector3.Zero;
        }
        PlayEnemySound(HitSoundForNpc(NpcId));
        HurtSoundCount++;
        var (dustId, scale) = HitDustProfile(NpcId);
        SpawnDust(HitDustCount(NpcId, amount), dustId, 1.2f, scale);
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (_ai074SelfDestructed)
        {
            // Vanilla AI_074 state 3: HitEffect + active=false after Item_14,
            // without normal death sound, loot, or world-event kill credit.
            main?.Network?.NotifyEntityDied(this);
            QueueFree();
            return;
        }
        PlayEnemySound(DeathSoundForNpc(NpcId));
        DeathSoundCount++;
        var (hitDust, hitScale) = HitDustProfile(NpcId);
        int deathDust = NpcId == 388 ? 10 : 30;
        SpawnDust(deathDust, hitDust, 2.0f, hitScale);
        if (_forceBubble != null && GodotObject.IsInstanceValid(_forceBubble))
        {
            if (!_forceBubble.IsDead && !_forceBubble.IsQueuedForDeletion())
                _forceBubble.VanishWithOwner();
        }
        _forceBubble = null;
        var events = main?.WorldEvents;
        events?.NotifyMartianEnemyKilled(NpcId);
        if (main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
            var drops = MartianDropCatalog.RollEnemyDrops(NpcId, NextRoll);
            foreach (var drop in drops)
                main.SpawnManager.SpawnDroppedItem(drop.ItemId, drop.Amount, GlobalPosition + Vector3.Up * 0.4f);
        }
        base.OnDeath();
    }
}
