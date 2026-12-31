using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Pumpkin Moon / Frost Moon event bosses (NPC 325 Mourning Wood, 327 Pumpking,
/// 344 Everscream, 345 Ice Queen, 346 Santa-NK1). 3D-adapted from vanilla aiStyle
/// 57/58/60/61 and difficulty-scaled by BossCatalog like other programmatic bosses.
/// </summary>
public partial class Boss
{
    public bool IsMoonEventBoss => TypeId is "MourningWood" or "Pumpking" or "Everscream" or "IceQueen" or "SantaNK1";
    public string LastMoonEventAttack { get; private set; } = "";
    public int MoonEventAttackCount { get; private set; }
    public int MoonEventHazardsSpawned { get; private set; }
    public int MoonEventProjectilesSpawned => MoonEventHazardsSpawned;
    public int MoonEventHurtSoundCount { get; private set; }
    public int MoonEventDeathSoundCount { get; private set; }
    public int MoonEventAttackSoundCount { get; private set; }
    public int MoonEventDustBurstsSpawned { get; private set; }
    public bool HasMoonEventAudio =>
        MoonEventHurtSoundCount > 0 || MoonEventDeathSoundCount > 0 || MoonEventAttackSoundCount > 0;
    public int MoonEventAttackState => _moonAttackState;
    public int MoonEventAttackMode => _moonAttackMode;

    private bool _moonInitialized;
    private float _moonAnimClock;
    private float _moonAttackTimer;
    private float _moonAttackTick;
    private float _moonShotTimer;
    private int _moonAttackState;
    private int _moonAttackMode;
    private float _moonAttackDuration;
    private int _moonShotCounter;
    private int _moonCycleCounter;
    private Vector3 _moonFacing = Vector3.Right;
    private readonly List<Hd2dSprite> _moonArms = new();

    private void InitializeMoonEventBoss()
    {
        if (_moonInitialized) return;
        _moonInitialized = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        IsFlying = true;
        Velocity = Vector3.Zero;
        _moonAnimClock = 0f;
        _moonAttackTimer = 0f;
        _moonAttackTick = 0f;
        _moonShotTimer = 0f;
        _moonAttackState = 0;
        _moonAttackMode = 0;
        _moonAttackDuration = 0f;
        _moonShotCounter = 0;
        _moonCycleCounter = 0;
        LastMoonEventAttack = string.Empty;
        MoonEventAttackCount = 0;
        MoonEventHazardsSpawned = 0;
        MoonEventHurtSoundCount = 0;
        MoonEventDeathSoundCount = 0;
        MoonEventAttackSoundCount = 0;
        MoonEventDustBurstsSpawned = 0;
        if (TypeId == "Pumpking")
            SetupMoonPumpkingArms();
        EnsureMoonBossLight();
        MainSprite?.ShowFrame(0);
    }

    private void EnsureMoonBossLight()
    {
        if (GetNodeOrNull<OmniLight3D>("MoonBossLight") != null) return;
        Color lightColor = TypeId switch
        {
            "MourningWood" => new Color(1f, 0.52f, 0.20f),
            "Pumpking" => new Color(1f, 0.72f, 0.25f),
            "Everscream" => new Color(0.52f, 0.78f, 0.82f),
            "IceQueen" => new Color(0.55f, 0.80f, 1f),
            "SantaNK1" => new Color(1f, 0.45f, 0.32f),
            _ => Colors.White,
        };
        AddChild(new OmniLight3D
        {
            Name = "MoonBossLight",
            Position = Vector3.Up * 0.4f,
            LightColor = lightColor,
            LightEnergy = 1.25f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
        });
    }

    private Color MoonBossDustColor => TypeId switch
    {
        "MourningWood" => new Color(1f, 0.52f, 0.20f),
        "Pumpking" => new Color(1f, 0.68f, 0.24f),
        "Everscream" => new Color(0.68f, 0.88f, 1f),
        "IceQueen" => new Color(0.55f, 0.82f, 1f),
        "SantaNK1" => new Color(1f, 0.56f, 0.32f),
        _ => new Color(0.9f, 0.9f, 0.9f),
    };

    private string MoonBossHitSound => TypeId switch
    {
        "MourningWood" or "Everscream" or "IceQueen" => "NPC_Hit_7",
        "Pumpking" => "NPC_Hit_1",
        "SantaNK1" => "NPC_Hit_4",
        _ => "NPC_Hit_1",
    };

    private string MoonBossDeathSound => TypeId switch
    {
        "MourningWood" or "Everscream" or "IceQueen" => "NPC_Killed_5",
        "Pumpking" => "NPC_Killed_1",
        "SantaNK1" => "NPC_Killed_14",
        _ => "NPC_Killed_1",
    };

    private string MoonBossAttackSound(int mode)
    {
        if (TypeId == "SantaNK1") return "Item_14";
        if (TypeId == "Pumpking" && mode == 1) return "Roar_0";
        if (TypeId == "Pumpking" && mode == 2) return "Item_1";
        if (TypeId == "MourningWood" && mode == 3) return "Roar_0";
        return "Item_8";
    }

    private void PlayMoonBossSound(string sound, float volumeDb)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (audio.SoundManager.TryPlayNpcLegacySoundName(sound, GlobalPosition)) return;
        if (LocalAssets.Sound(sound) == null) return;
        audio.SoundManager.Play(sound, volumeDb, 0.04f);
    }

    private void SpawnMoonBossDust(Vector3 worldPos, int count, float speed = 1.8f)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, worldPos, count, MoonBossDustColor, speed, 2.4f,
            0.55f, 0.18f, "moon_boss_dust");
        MoonEventDustBurstsSpawned++;
    }

    private void PlayMoonEventDamageSfx()
    {
        if (IsDead) return;
        PlayMoonBossSound(MoonBossHitSound, -7f);
        MoonEventHurtSoundCount++;
        SpawnMoonBossDust(GlobalPosition + Vector3.Up * 0.25f, 3, 1.15f);
    }

    private void PlayMoonEventDeathSfx()
    {
        PlayMoonBossSound(MoonBossDeathSound, -2f);
        MoonEventDeathSoundCount++;
        SpawnMoonBossDust(GlobalPosition, 16, 2.6f);
    }

    private void SetupMoonPumpkingArms()
    {
        if (_moonArms.Count > 0) return;
        foreach (string armName in new[] { "PumpkingArmLeft", "PumpkingArmRight" })
        {
            var arm = new Hd2dSprite
            {
                Name = armName,
                SpriteName = "NPC_328",
                TotalFrames = 1,
                PixelWorldSize = 0.03125f,
                WalkFrameCount = 0,
                AlwaysAnimate = false,
            };
            if (GetNodeOrNull<Node3D>("Model/Model3D") != null)
                arm.SuppressMesh = true;
            AddChild(arm);
            _moonArms.Add(arm);
        }
    }

    public int MoonEventArmCount => _moonArms.Count;

    private float MoonHpFraction() =>
        Health == null || Health.MaxHealth <= 0 ? 1f : Health.CurrentHealth / (float)Health.MaxHealth;

    private int MoonHazardDamage(int classicDamage)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return Math.Max(1, (int)Math.Round(classicDamage * scale));
    }

    private BossHazardProjectile? SpawnMoonHazard(Vector3 origin, Vector3 velocity, int classicDamage,
        string spriteName, Color color, float pixel = 0.06f, float radius = 0.55f, float life = 5f)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = $"{TypeId}MoonHazard",
            Velocity = velocity,
            Damage = MoonHazardDamage(classicDamage),
            Radius = radius,
            LifeSeconds = life,
            TargetPlayer = Player,
            BoltColor = color,
            SpriteName = spriteName,
            SpriteFrames = 1,
            SpritePixelWorldSize = pixel,
            SpriteFps = 10f,
            DisableTerrainCollision = true,
        };
        projectile.AddToGroup("moon_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        MoonEventHazardsSpawned++;
        return projectile;
    }

    private Vector3 MoonAimAtPlayer(Vector3 origin, float spread = 0f)
    {
        Vector3 target = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.8f
            : origin + Vector3.Forward * 5f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        if (spread > 0f) dir = dir.Rotated(Vector3.Up, (float)GD.RandRange(-spread, spread));
        return dir;
    }

    private void FireMoonAimed(int classicDamage, float speed, string sprite, Color color, float pixel,
        float spread = 0f, float radius = 0.55f, Vector3? originOffset = null)
    {
        Vector3 origin = GlobalPosition + (originOffset ?? Vector3.Up * 0.3f);
        SpawnMoonHazard(origin, MoonAimAtPlayer(origin, spread) * speed, classicDamage, sprite, color, pixel, radius);
    }

    private void FireMoonFromSky(int classicDamage, string sprite, Color color, float pixel, float radius = 0.6f)
    {
        Vector3 around = Player?.GlobalPosition ?? GlobalPosition;
        Vector3 origin = around + new Vector3((float)GD.RandRange(-3.2f, 3.2f), (float)GD.RandRange(6.5f, 8.5f),
            (float)GD.RandRange(-3.2f, 3.2f));
        Vector3 target = around + new Vector3((float)GD.RandRange(-1.4f, 1.4f), 0.4f, (float)GD.RandRange(-1.4f, 1.4f));
        Vector3 dir = (target - origin);
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Down;
        float speed = sprite is "Projectile_346" ? 7.5f : 8.5f;
        SpawnMoonHazard(origin, dir.Normalized() * speed, classicDamage, sprite, color, pixel, radius);
    }

    private void FireMoonRadial(int count, int classicDamage, float speed, string sprite, Color color, float pixel,
        float radius = 0.55f, float startAngle = 0f)
    {
        Vector3 origin = GlobalPosition + Vector3.Up * 0.25f;
        for (int i = 0; i < count; i++)
        {
            float angle = startAngle + i * Mathf.Tau / Math.Max(1, count);
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            SpawnMoonHazard(origin, dir * speed, classicDamage, sprite, color, pixel, radius);
        }
    }

    private void BeginMoonAttack(int mode, string name, float duration)
    {
        _moonAttackState = 1;
        _moonAttackMode = mode;
        _moonAttackDuration = duration;
        _moonAttackTick = 0f;
        _moonShotTimer = 0f;
        _moonShotCounter = 0;
        LastMoonEventAttack = name;
        MoonEventAttackCount++;
        PlayMoonBossSound(MoonBossAttackSound(mode), -5f);
        MoonEventAttackSoundCount++;
        SpawnMoonBossDust(GlobalPosition + Vector3.Up * 0.2f, 4, 1.5f);
    }

    private bool TickMoonAttackClock(float dt, float interval, float windowStart = 0f, float windowEnd = 999f)
    {
        _moonAttackTick += dt;
        _moonShotTimer -= dt;
        if (_moonShotTimer <= 0f)
        {
            _moonShotTimer += interval;
            if (_moonAttackTick >= windowStart && _moonAttackTick <= windowEnd)
                return true;
        }
        if (_moonAttackTick >= _moonAttackDuration)
        {
            _moonAttackState = 0;
            _moonAttackTimer = 0f;
            _moonAttackTick = 0f;
        }
        return false;
    }

    /// <summary>Test/showcase helper: force the next attack mode immediately.</summary>
    public void ForceMoonEventAttack(string kind)
    {
        if (!IsMoonEventBoss || IsDead) return;
        EnsureComInitialized();
        string k = (kind ?? string.Empty).ToLowerInvariant();
        if (TypeId == "MourningWood")
        {
            int mode = k switch
            {
                "rain" or "flamingrain" => 2,
                "burst" or "infernoburst" => 3,
                "barrage" or "infernobarrage" => 4,
                _ => 1,
            };
            BeginMoonAttack(mode, mode switch { 2 => "MourningWoodFlamingRain", 3 => "MourningWoodInfernoBurst", 4 => "MourningWoodInfernoBarrage", _ => "MourningWoodFlameVolley" }, mode switch { 2 => 5f, 4 => 4f, _ => 2f });
        }
        else if (TypeId == "Everscream")
        {
            int mode = k is "rain" or "ornamentrain" ? 2 : 1;
            BeginMoonAttack(mode, mode == 2 ? "EverscreamOrnamentRain" : "EverscreamSporeVolley", mode == 2 ? 5f : 3f);
        }
        else if (TypeId == "Pumpking")
        {
            int mode = k switch
            {
                "charge" or "rush" => 1,
                "blades" or "bladebarrage" => 2,
                _ => 0,
            };
            BeginMoonAttack(mode, mode switch { 1 => "PumpkingCharge", 2 => "PumpkingBlades", _ => "PumpkingVolley" }, mode == 0 ? 5f : 4f);
        }
        else if (TypeId == "IceQueen")
        {
            int mode = k switch
            {
                "rain" or "icerain" => 1,
                "spin" => 2,
                _ => 0,
            };
            BeginMoonAttack(mode, mode switch { 1 => "IceQueenIceRain", 2 => "IceQueenSpin", _ => "IceQueenIcicles" }, 4f);
        }
        else if (TypeId == "SantaNK1")
        {
            int mode = k is "machinegun" or "minigun" or "gun" ? 1 : 0;
            BeginMoonAttack(mode, mode == 1 ? "SantaMachineGun" : "SantaMissiles", mode == 1 ? 4f : 3f);
        }
    }

    private void TickMoonEventBoss(float dt)
    {
        if (!_moonInitialized) InitializeMoonEventBoss();
        _moonAnimClock += dt;
        switch (TypeId)
        {
            case "MourningWood": TickMourningWood(dt); break;
            case "Everscream": TickEverscream(dt); break;
            case "Pumpking": TickPumpking(dt); break;
            case "IceQueen": TickIceQueen(dt); break;
            case "SantaNK1": TickSantaNK1(dt); break;
        }
    }

    private Vector3 MoonPlayerPos() =>
        Player != null && GodotObject.IsInstanceValid(Player) ? Player.GlobalPosition : GlobalPosition;

    // ===== Mourning Wood (NPC 325), aiStyle 57 =====
    private void TickMourningWood(float dt)
    {
        float hp = MoonHpFraction();
        float speed = hp < 0.5f ? 7f : hp < 0.75f ? 5.5f : 4f;
        Vector3 playerPos = MoonPlayerPos();
        if (_moonAttackState == 1)
        {
            speed *= 0.25f;
        }
        Vector3 desired = playerPos + new Vector3(Mathf.Sin(_moonAnimClock * 0.8f) * 2.2f, 2.6f, Mathf.Cos(_moonAnimClock * 0.6f) * 0.8f);
        MoveMoonBossKinematic(desired, speed, dt);
        UpdateMoonFacing();
        MainSprite?.ShowFrame((int)(_moonAnimClock * 8f) % 10);
        if (_moonAttackState == 0)
        {
            _moonAttackTimer += dt * (hp < 0.5f ? 1.4f : hp < 0.75f ? 1.1f : 1f);
            if (_moonAttackTimer >= 5f)
            {
                int mode = hp < 0.25f && GD.Randf() < 0.55f ? GD.RandRange(3, 4) : GD.RandRange(1, 2);
                BeginMoonAttack(mode, mode switch { 2 => "MourningWoodFlamingRain", 3 => "MourningWoodInfernoBurst", 4 => "MourningWoodInfernoBarrage", _ => "MourningWoodFlameVolley" }, mode switch { 2 => 5f, 4 => 4f, _ => 2f });
            }
            return;
        }
        float interval = _moonAttackMode switch
        {
            2 => 8f / 60f,
            3 => 30f / 60f,
            4 => 10f / 60f,
            _ => 15f / 60f,
        };
        if (_moonAttackMode is 2 or 4)
        {
            if (TickMoonAttackClock(dt, interval, 0.9f, 4.2f))
                FireMoonFromSky(40, $"Projectile_{326 + (_moonShotCounter++ % 3)}", new Color(1f, 0.45f, 0.15f), 0.09f);
        }
        else
        {
            if (TickMoonAttackClock(dt, interval))
            {
                int dmg = _moonAttackMode == 3 ? 75 : 50;
                float spd = _moonAttackMode == 3 ? 19f : 15f;
                FireMoonAimed(dmg, spd, "Projectile_325", new Color(1f, 0.48f, 0.14f), 0.055f, 0.07f, 0.5f);
            }
        }
    }

    // ===== Everscream (NPC 344), aiStyle 57 =====
    private void TickEverscream(float dt)
    {
        float hp = MoonHpFraction();
        float speed = hp < 0.5f ? 5.5f : hp < 0.75f ? 4.5f : 3.8f;
        Vector3 playerPos = MoonPlayerPos();
        if (_moonAttackState == 1) speed *= 0.25f;
        Vector3 desired = playerPos + new Vector3(Mathf.Sin(_moonAnimClock * 0.7f) * 2.5f,
            2.8f, Mathf.Cos(_moonAnimClock * 0.9f) * 1.0f);
        MoveMoonBossKinematic(desired, speed, dt);
        UpdateMoonFacing();
        MainSprite?.ShowFrame((int)(_moonAnimClock * 8f) % 10);
        if (_moonAttackState == 0)
        {
            _moonAttackTimer += dt;
            if (_moonAttackTimer >= 5f)
            {
                int mode = GD.RandRange(1, 2);
                BeginMoonAttack(mode, mode == 2 ? "EverscreamOrnamentRain" : "EverscreamSporeVolley", mode == 2 ? 5f : 3f);
            }
            return;
        }
        if (_moonAttackMode == 2)
        {
            if (TickMoonAttackClock(dt, 0.25f, 1f, 4f))
                FireMoonFromSky(57, "Projectile_346", new Color(0.75f, 0.9f, 1f), 0.055f);
        }
        else
        {
            if (TickMoonAttackClock(dt, 0.1f))
                FireMoonAimed(43, 12f, "Projectile_345", new Color(0.68f, 0.9f, 1f), 0.09f, 0.4f, 0.12f);
        }
    }

    // ===== Pumpking (NPC 327), aiStyle 58; blades use NPC_328 =====
    private void TickPumpking(float dt)
    {
        float hp = MoonHpFraction();
        Vector3 playerPos = MoonPlayerPos();
        if (_moonAttackState == 1 && _moonAttackMode == 1)
        {
            Vector3 desired = playerPos + Vector3.Up * 1.1f;
            MoveMoonBossKinematic(desired, 12.5f, dt);
        }
        else if (_moonAttackState == 1 && _moonAttackMode == 2)
        {
            float angle = _moonAnimClock * 1.8f;
            Vector3 desired = playerPos + new Vector3(Mathf.Cos(angle) * 4.8f, 4.6f, Mathf.Sin(angle) * 4.8f);
            MoveMoonBossKinematic(desired, 5f, dt);
        }
        else
        {
            Vector3 desired = playerPos + new Vector3(Mathf.Sin(_moonAnimClock * 0.8f) * 4.2f,
                5.2f + Mathf.Sin(_moonAnimClock * 2.1f) * 0.35f, Mathf.Cos(_moonAnimClock * 0.6f) * 2.2f);
            MoveMoonBossKinematic(desired, 4.5f, dt);
        }
        UpdateMoonFacing();
        MainSprite?.ShowFrame((int)(_moonAnimClock * 10f) % 12);
        UpdatePumpkingArms();
        if (_moonAttackState == 0)
        {
            _moonAttackTimer += dt * (hp < 0.5f ? 1.25f : 1f);
            if (_moonAttackTimer >= 5f)
            {
                int mode = GD.RandRange(0, 2);
                BeginMoonAttack(mode, mode switch { 1 => "PumpkingCharge", 2 => "PumpkingBlades", _ => "PumpkingVolley" },
                    mode == 0 ? 5f : 4f);
            }
            return;
        }
        if (_moonAttackMode == 1)
        {
            // Charge mode simply closes the distance at high speed for its duration.
            _moonAttackTick += dt;
            if (_moonAttackTick >= _moonAttackDuration)
            {
                _moonAttackState = 0;
                _moonAttackTimer = 0f;
                _moonAttackTick = 0f;
            }
            return;
        }
        if (_moonAttackMode == 2)
        {
            if (TickMoonAttackClock(dt, 0.5f))
                FireMoonRadial(8, 60, 9.5f, "Projectile_329", new Color(1f, 0.55f, 0.18f), 0.035f, 0.7f,
                    _moonShotCounter++ * 0.2f);
            return;
        }
        if (TickMoonAttackClock(dt, 0.5f))
        {
            for (int i = -1; i <= 1; i++)
            {
                string sprite = $"Projectile_{326 + (_moonShotCounter % 3)}";
                Vector3 origin = GlobalPosition + Vector3.Up * 0.25f;
                Vector3 dir = MoonAimAtPlayer(origin).Rotated(Vector3.Up, i * 0.16f);
                SpawnMoonHazard(origin, dir * 15f, 40, sprite, new Color(1f, 0.52f, 0.16f), 0.085f, 0.55f);
            }
            _moonShotCounter++;
        }
    }

    private void UpdatePumpkingArms()
    {
        if (_moonArms.Count < 2) return;
        float speed = _moonAttackState == 1 && _moonAttackMode == 2 ? 5.5f : 1.8f;
        float angle = _moonAnimClock * speed;
        for (int i = 0; i < 2; i++)
        {
            float a = angle + i * Mathf.Pi;
            _moonArms[i].Position = new Vector3(Mathf.Cos(a) * 2.15f, 0.35f + Mathf.Sin(a * 1.4f) * 0.35f,
                Mathf.Sin(a) * 1.15f);
        }
    }

    // ===== Ice Queen (NPC 345), aiStyle 60 =====
    private void TickIceQueen(float dt)
    {
        float hp = MoonHpFraction();
        float baseSpeed = hp < 0.25f ? 9f : hp < 0.5f ? 8f : hp < 0.75f ? 6.5f : 5.5f;
        Vector3 playerPos = MoonPlayerPos();
        int frame = 0;
        if (_moonAttackState == 1 && _moonAttackMode == 1)
        {
            Vector3 desired = playerPos + new Vector3(Mathf.Sin(_moonAnimClock * 0.7f) * 2.0f, 5.6f,
                Mathf.Cos(_moonAnimClock * 0.7f) * 2.0f);
            MoveMoonBossKinematic(desired, 4.5f, dt);
            frame = 3 + (int)(_moonAnimClock * 8f) % 2;
        }
        else if (_moonAttackState == 1 && _moonAttackMode == 2)
        {
            float angle = _moonAnimClock * 2.4f;
            Vector3 desired = playerPos + new Vector3(Mathf.Cos(angle) * 4.6f, 4.4f, Mathf.Sin(angle) * 4.6f);
            MoveMoonBossKinematic(desired, 6f, dt);
            frame = 5;
        }
        else
        {
            float angle = _moonAnimClock * (_moonAttackState == 1 ? 0.9f : 0.5f);
            Vector3 desired = playerPos + new Vector3(Mathf.Cos(angle) * 7.2f, 4.6f + Mathf.Sin(_moonAnimClock * 1.6f) * 0.35f,
                Mathf.Sin(angle) * 7.2f);
            MoveMoonBossKinematic(desired, _moonAttackState == 1 ? baseSpeed : baseSpeed * 0.65f, dt);
            frame = Mathf.Abs(Velocity.X) > 0.01f ? 0 : (Mathf.Sin(_moonAnimClock * 2f) > 0 ? 1 : 2);
        }
        UpdateMoonFacing();
        MainSprite?.ShowFrame(Mathf.Clamp(frame, 0, 5));
        if (_moonAttackState == 0)
        {
            _moonAttackTimer += dt * (hp < 0.5f ? 1.25f : 1f);
            if (_moonAttackTimer >= 4.5f)
            {
                int mode = _moonCycleCounter++ % 3;
                BeginMoonAttack(mode, mode switch { 1 => "IceQueenIceRain", 2 => "IceQueenSpin", _ => "IceQueenIcicles" }, 4f);
            }
            return;
        }
        if (_moonAttackMode == 0)
        {
            if (TickMoonAttackClock(dt, 0.4f))
                FireMoonAimed(42, 15f, "Projectile_348", new Color(0.7f, 0.92f, 1f), 0.035f, 0.65f, 0.06f);
        }
        else if (_moonAttackMode == 1)
        {
            if (TickMoonAttackClock(dt, 0.25f))
                FireMoonFromSky(37, "Projectile_349", new Color(0.62f, 0.88f, 1f), 0.04f, 0.5f);
        }
        else
        {
            if (TickMoonAttackClock(dt, 0.35f))
                FireMoonRadial(10, 35, 8.5f, "Projectile_349", new Color(0.62f, 0.88f, 1f), 0.04f, 0.5f,
                    _moonShotCounter++ * 0.25f);
        }
    }

    // ===== Santa-NK1 (NPC 346), aiStyle 61 =====
    private void TickSantaNK1(float dt)
    {
        float hp = MoonHpFraction();
        float speed = hp < 0.25f ? 7.2f : hp < 0.5f ? 6f : hp < 0.75f ? 4.8f : 3.5f;
        Vector3 playerPos = MoonPlayerPos();
        Vector3 flat = playerPos - GlobalPosition;
        flat.Y = 0f;
        float flatDist = flat.Length();
        Vector3 move = flatDist > 4f && flat.LengthSquared() > 0.001f ? flat.Normalized() : Vector3.Zero;
        Vector3 desired = GlobalPosition + move * (speed * dt);
        desired.Y = playerPos.Y + 2.75f + Mathf.Sin(_moonAnimClock * 1.8f) * 0.2f;
        GlobalPosition = new Vector3(desired.X, Mathf.Lerp(GlobalPosition.Y, desired.Y, Mathf.Clamp(dt * 4f, 0f, 1f)), desired.Z);
        Velocity = Vector3.Zero;
        UpdateMoonFacing();
        if (_moonAttackState == 1 && _moonAttackMode == 1)
            MainSprite?.ShowFrame(6 + (int)(_moonAnimClock * 10f) % 3);
        else
            MainSprite?.ShowFrame((int)(_moonAnimClock * 7f) % 6);
        if (_moonAttackState == 0)
        {
            _moonAttackTimer += dt * (hp < 0.5f ? 1.3f : 1f);
            if (_moonAttackTimer >= 4.5f)
            {
                int mode = _moonCycleCounter++ % 2;
                BeginMoonAttack(mode, mode == 1 ? "SantaMachineGun" : "SantaMissiles", mode == 1 ? 4f : 3f);
            }
            return;
        }
        if (_moonAttackMode == 0)
        {
            _moonAttackTick += dt;
            _moonShotTimer -= dt;
            if (_moonShotTimer <= 0f)
            {
                _moonShotTimer = 0.5f;
                FireMoonAimed(80, 11f, "Projectile_352", new Color(1f, 0.72f, 0.28f), 0.09f, 0.75f, 0.06f);
                if (_moonShotCounter++ % 2 == 1)
                    FireMoonAimed(50, 9f, "Projectile_351", new Color(1f, 0.48f, 0.25f), 0.045f, 0.7f, 0.1f);
            }
            if (_moonAttackTick >= _moonAttackDuration)
            {
                _moonAttackState = 0;
                _moonAttackTimer = 0f;
                _moonAttackTick = 0f;
            }
            return;
        }
        float interval = hp < 0.25f ? 0.135f : hp < 0.5f ? 0.185f : hp < 0.75f ? 0.235f : 0.27f;
        if (TickMoonAttackClock(dt, interval))
            FireMoonAimed(36, 23f, "Projectile_180", new Color(1f, 0.8f, 0.28f), 0.1f, 0.35f, 0.09f,
                Vector3.Up * 0.35f + _moonFacing * 0.5f);
    }

    private void MoveMoonBossKinematic(Vector3 desired, float speed, float dt)
    {
        GlobalPosition = GlobalPosition.MoveToward(desired, speed * dt);
        Velocity = Vector3.Zero;
    }

    private void UpdateMoonFacing()
    {
        Vector3 playerPos = MoonPlayerPos();
        float dx = playerPos.X - GlobalPosition.X;
        if (Mathf.Abs(dx) > 0.05f)
            _moonFacing = new Vector3(Mathf.Sign(dx), 0f, 0f);
        // Facing is tracked logically for muzzle offsets only. Do not mirror the Model node:
        // Hd2dSprite uses FixedY billboarding, which collapses under negative parent X scale.
        var model = GetNodeOrNull<Node3D>("Model");
        if (model != null && model.Scale.X < 0f)
            model.Scale = new Vector3(1f, model.Scale.Y, model.Scale.Z);
    }

    private void SpawnMoonBossDrops(Main main)
    {
        var moon = main.WorldEvents;
        bool eventActive = moon != null &&
            ((moon.PumpkinMoonActive && (TypeId is "MourningWood" or "Pumpking")) ||
             (moon.FrostMoonActive && (TypeId is "Everscream" or "IceQueen" or "SantaNK1")));
        int wave = eventActive ? moon!.MoonEventWave : 0;
        int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        var drops = MoonBossDropCatalog.Roll(TypeId, main.WorldDifficulty ?? "Classic", wave, eventActive,
            NextRoll, main.Player?.Luck ?? 0f);
        foreach (var drop in drops)
            SpawnItemDrop(drop.ItemId, drop.Amount, TypeId);
    }
}
