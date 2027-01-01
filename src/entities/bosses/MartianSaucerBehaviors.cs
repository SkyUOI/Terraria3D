using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Martian Saucer boss (vanilla NPC 395 core, NPC 392 body, two NPC 393 turrets and two
/// NPC 394 cannons, aiStyle 75/76). Core is invulnerable until all four parts are destroyed:
/// in Classic it then crashes and dies; in Expert/Master it spins for 150 ticks and enters
/// the enraged phase (deathray loop every 120 ticks) with 10,000 base HP scaled by 0.85 life.
/// </summary>
public partial class Boss
{
    private bool _martianSaucerInitialized;
    private int _martianSaucerState; // 0 = normal, 1 = spin, 2 = enraged, 3 = crashing
    private float _martianLoopTicks;
    private float _martianSpinTicks;
    private int _martianLastAttackPhase = -1;
    private float _martianTurretTimer;
    private float _martianCannonTimer;
    private float _martianScrapTimer;
    private float _martianSweepOffsetX;
    private float _martianSweepDir = 1f;
    private Ai075CoreState _saucerCore;
    private readonly Ai075Events _saucerEvents = new();

    public bool IsMartianSaucerBoss => TypeId == "MartianSaucer";
    public int MartianSaucerState => _martianSaucerState;
    public float MartianSaucerCoreRotation => _saucerCore.Rotation;
    public int MartianSaucerLoopTick => (int)Mathf.Floor(_martianLoopTicks);
    public bool MartianSaucerEnraged => _martianSaucerState == 2;
    public string LastMartianSaucerAttack { get; private set; } = string.Empty;
    public int MartianSaucerAttackCount { get; private set; }
    public int MartianSaucerHazardsSpawned { get; private set; }
    public int MartianSaucerScrapSpawned { get; private set; }
    public int MartianSaucerTurretVolleys { get; private set; }
    public int MartianSaucerCannonVolleys { get; private set; }
    public int MartianSaucerTurretCount => CountBossParts("MartianSaucerTurret");
    public int MartianSaucerCannonCount => CountBossParts("MartianSaucerCannon");

    public int MartianSaucerPartsAlive
    {
        get
        {
            int count = 0;
            foreach (var part in _parts)
            {
                if (part is MartianSaucerPart && GodotObject.IsInstanceValid(part) &&
                    !part.IsDead && !part.IsQueuedForDeletion())
                    count++;
            }
            return count;
        }
    }

    private void InitializeMartianSaucer()
    {
        if (_martianSaucerInitialized) return;
        _martianSaucerInitialized = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        IsFlying = true;
        Velocity = Vector3.Zero;
        _martianSaucerState = 0;
        _saucerCore = new Ai075CoreState { Ai0 = 0, SpawnedParts = true };
        _martianLoopTicks = 0f;
        _martianSpinTicks = 0f;
        _martianLastAttackPhase = -1;
        _martianTurretTimer = 0f;
        _martianCannonTimer = 0f;
        _martianScrapTimer = 0.8f;
        _martianSweepOffsetX = 0f;
        _martianSweepDir = 1f;
        LastMartianSaucerAttack = string.Empty;
        MartianSaucerAttackCount = 0;
        MartianSaucerHazardsSpawned = 0;
        MartianSaucerScrapSpawned = 0;
        MartianSaucerTurretVolleys = 0;
        MartianSaucerCannonVolleys = 0;
        ResetMartianSaucerAudioCounters();
        // NPC 395 SetDefaults: dontTakeDamage until the parts are gone / enraged phase begins.
        DamageImmune = true;
        MainSprite?.ShowFrame(0);

        var spawner = MainScene?.SpawnManager;
        if (spawner != null)
        {
            const float px = 0.03125f;
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 1;
                float side = right ? 1f : -1f;
                spawner.SpawnMartianSaucerPart(this, true, right,
                    GlobalPosition + new Vector3(side * 60f * px, -29f * px, 0.35f));
                spawner.SpawnMartianSaucerPart(this, false, right,
                    GlobalPosition + new Vector3(side * 49f * px, 13f * px, 0.35f));
            }
        }
    }

    public void NotifyMartianSaucerPartDestroyed(MartianSaucerPart part)
    {
        // Vanilla body 392 notices the missing part on its next tick; completion is handled
        // in CheckMartianSaucerParts so simultaneous kills resolve deterministically.
    }

    private int MartianProjectileDamage(int classicValue, int expertValue)
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        float hostileMult = diff switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        float pre = diff switch
        {
            "Expert" or "Master" or "Legendary" => expertValue,
            _ => classicValue,
        };
        return Math.Max(1, (int)(pre * hostileMult));
    }

    private Vector3 MartianPlayerCenter()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player.GlobalPosition + Vector3.Up * 0.8f;
        return GlobalPosition + Vector3.Down * 3f;
    }

    private Vector3 MartianAimAtPlayer(Vector3 origin)
    {
        Vector3 dir = MartianPlayerCenter() - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        return dir.Normalized();
    }

    private void MoveMartianSaucerToward(Vector3 target, float speed, float dt)
    {
        Vector3 to = target - GlobalPosition;
        if (to.LengthSquared() > 0.0001f)
            GlobalPosition += to.Normalized() * Mathf.Min(speed, to.Length() * 3f) * dt;
        Velocity = Vector3.Zero;
    }

    private BossHazardProjectile? SpawnMartianSaucerProjectile(string name, Vector3 origin,
        Vector3 velocity, int damage, string sprite, int frames, float pixel, float radius,
        float lifeSeconds, float homingDelay = 0f, float homingTurnRate = 0f, float homingSpeed = 0f)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var proj = new BossHazardProjectile
        {
            Name = name,
            Velocity = velocity,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            BoltColor = new Color(0.45f, 0.9f, 1f),
            SpriteName = sprite,
            SpriteFrames = frames,
            SpritePixelWorldSize = pixel,
            SpriteFps = 12f,
            DisableTerrainCollision = true,
            HomingDelaySeconds = homingDelay,
            HomingTurnRatePerSecond = homingTurnRate,
            HomingTargetSpeed = homingSpeed,
        };
        proj.AddToGroup("martian_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        MartianSaucerHazardsSpawned++;
        return proj;
    }

    private MartianDeathrayHazard? SpawnMartianDeathrayHazard(int damage)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var hazard = new MartianDeathrayHazard
        {
            Name = "MartianSaucerDeathray",
            OwnerBoss = this,
            TargetPlayer = Player,
            Damage = damage,
            LifetimeSeconds = 4f,
        };
        main.AddChild(hazard);
        hazard.GlobalPosition = GlobalPosition + new Vector3(0f, 0.35f, 0f);
        MartianSaucerHazardsSpawned++;
        PlayMartianSaucerAttackCue("Deathray");
        return hazard;
    }

    private void FireMartianTurretVolley()
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        int damage = MartianProjectileDamage(35, 30);
        bool fired = false;
        foreach (var part in _parts)
        {
            if (part is not MartianSaucerPart sp || !sp.IsTurret) continue;
            if (!GodotObject.IsInstanceValid(sp) || sp.IsDead || sp.IsQueuedForDeletion()) continue;
            Vector3 origin = sp.GlobalPosition + new Vector3(0f, 0.1f, 0.2f);
            Vector3 dir = MartianAimAtPlayer(origin);
            SpawnMartianSaucerProjectile("MartianSaucerLaser", origin, dir * 26f, damage,
                "Projectile_449", 1, 0.075f, 0.28f, 3.6f);
            fired = true;
        }
        if (fired)
        {
            MartianSaucerTurretVolleys++;
            PlayMartianSaucerAttackCue("Turret");
        }
    }

    private void FireMartianCannonVolley()
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        int damage = MartianProjectileDamage(50, 37);
        bool fired = false;
        foreach (var part in _parts)
        {
            if (part is not MartianSaucerPart sp || sp.IsTurret) continue;
            if (!GodotObject.IsInstanceValid(sp) || sp.IsDead || sp.IsQueuedForDeletion()) continue;
            float sideSign = sp.IsRightSide ? 1f : -1f;
            Vector3 origin = sp.GlobalPosition + new Vector3(sideSign * 0.35f, -0.05f, 0.25f);
            Vector3 aim = MartianAimAtPlayer(origin);
            Vector3 dir = aim.Rotated(Vector3.Up, sideSign * 0.9f + (float)GD.RandRange(-0.18, 0.18));
            SpawnMartianSaucerProjectile("MartianSaucerMissile", origin, dir * 13f, damage,
                "Projectile_448", 6, 0.06f, 0.36f, 4.5f, homingDelay: 0.33f, homingTurnRate: 2.9f, homingSpeed: 19f);
            fired = true;
        }
        if (fired)
        {
            MartianSaucerCannonVolleys++;
            PlayMartianSaucerAttackCue("Cannon");
        }
    }

    private void SpawnMartianScrapAt(Vector3 origin, float sideSign)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        int damage = MartianProjectileDamage(30, 25);
        Vector3 velocity = new(
            sideSign * (float)GD.RandRange(2.0, 4.5),
            (float)GD.RandRange(2.2, 4.2),
            (float)GD.RandRange(-1.2, 1.2));
        SpawnMartianSaucerProjectile("MartianSaucerScrap", origin, velocity, damage,
            "Projectile_450", 5, 0.06f, 0.36f, 4.5f);
        MartianSaucerScrapSpawned++;
        PlayMartianSaucerAttackCue("Scrap");
    }

    private List<(Vector3 Position, float Side)> MartianScrapSources()
    {
        var sources = new List<(Vector3, float)>();
        bool turretL = false, turretR = false, cannonL = false, cannonR = false;
        foreach (var part in _parts)
        {
            if (part is not MartianSaucerPart sp || !GodotObject.IsInstanceValid(sp) ||
                sp.IsDead || sp.IsQueuedForDeletion())
                continue;
            if (sp.IsTurret)
            {
                if (sp.IsRightSide) turretR = true; else turretL = true;
            }
            else
            {
                if (sp.IsRightSide) cannonR = true; else cannonL = true;
            }
        }
        const float px = 0.03125f;
        if (!turretL) sources.Add((GlobalPosition + new Vector3(-60f * px, -29f * px, 0.2f), -1f));
        if (!turretR) sources.Add((GlobalPosition + new Vector3(60f * px, -29f * px, 0.2f), 1f));
        if (!cannonL) sources.Add((GlobalPosition + new Vector3(-49f * px, 13f * px, 0.2f), -1f));
        if (!cannonR) sources.Add((GlobalPosition + new Vector3(49f * px, 13f * px, 0.2f), 1f));
        return sources;
    }

    private void SpawnRandomMartianScrap()
    {
        var sources = MartianScrapSources();
        if (sources.Count == 0) return;
        var source = sources[GD.RandRange(0, sources.Count - 1)];
        SpawnMartianScrapAt(source.Position, source.Side);
    }

    private void TickMartianScrap(float dt, bool attackWindow)
    {
        if (!attackWindow) return;
        if (MartianScrapSources().Count == 0) return;
        _martianScrapTimer -= dt;
        if (_martianScrapTimer > 0f) return;
        _martianScrapTimer = _martianSaucerState == 2 ? 0.32f : 0.55f;
        SpawnRandomMartianScrap();
    }

    private static int MartianState0AttackPhase(int tick)
    {
        if (tick >= 20 && tick < 260) return 1;  // deathray sweep window
        if (tick >= 280 && tick < 420) return 2; // turret laser window
        if (tick >= 440 && tick < 580) return 3; // cannon missile window
        return 0;
    }

    private void CheckMartianSaucerParts()
    {
        if (_martianSaucerState != 0) return;
        if (MartianSaucerPartsAlive > 0) return;
        if (MainScene?.Network?.IsClient == true) return;
        bool expert = MainScene?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        if (!expert)
        {
            // Vanilla body 392 sets core ai[0] = 3 -> StrikeNPCNoInteraction(9999).
            _martianSaucerState = 3;
            DamageImmune = false;
            if (Health != null && !Health.IsDead)
                Health.Kill();
            return;
        }
        // Expert/Master: core ai[0] = 1, spins for 150 ticks, becomes damageable.
        _martianSaucerState = 1;
        _martianSpinTicks = 0f;
        _martianLastAttackPhase = -1;
        DamageImmune = false;
        LastMartianSaucerAttack = "Spin";
        MartianSaucerAttackCount++;
    }

    private static int SaucerNextInt(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private static float SaucerNextFloat() => GD.Randf();

    private static int SaucerPartUnitPartSide(int side) => side == 1 ? 1 : 0;

    private (bool leftTurret, bool rightTurret, bool leftCannon, bool rightCannon)
        MartianSaucerPartAliveFlags()
    {
        bool lt = false, rt = false, lc = false, rc = false;
        foreach (var part in _parts)
        {
            if (part is not MartianSaucerPart sp || !GodotObject.IsInstanceValid(sp) ||
                sp.IsDead || sp.IsQueuedForDeletion())
                continue;
            if (sp.IsTurret)
            {
                if (sp.IsRightSide) rt = true; else lt = true;
            }
            else
            {
                if (sp.IsRightSide) rc = true; else lc = true;
            }
        }
        return (lt, rt, lc, rc);
    }

    private void TickMartianSaucer(float dt)
    {
        if (!_martianSaucerInitialized) InitializeMartianSaucer();
        if (IsDead) return;
        const float px = Ai075Pixel;
        bool hasPlayer = Player != null && GodotObject.IsInstanceValid(Player);
        Vector3 playerCenter = hasPlayer
            ? Player!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + Vector3.Down * 3f;
        float bossCx = GlobalPosition.X / px;
        float bossCy = -GlobalPosition.Y / px;
        float targetCx = playerCenter.X / px;
        float targetCy = -playerCenter.Y / px;
        float distPx = new Vector2(targetCx - bossCx, targetCy - bossCy).Length();
        var (leftTurret, rightTurret, leftCannon, rightCannon) = MartianSaucerPartAliveFlags();
        bool allPartsDestroyed = !leftTurret && !rightTurret && !leftCannon && !rightCannon;
        var coreCtx = new Ai075CoreContext
        {
            ExpertMode = MainScene?.WorldDifficulty is "Expert" or "Master" or "Legendary",
            TargetValid = hasPlayer,
            TargetAlive = hasPlayer && !Player!.IsDead,
            TargetDistancePx = distPx,
            TargetRightOfBoss = targetCx > bossCx,
            AllPartsDestroyed = allPartsDestroyed,
            InWorldBounds = true,
            BossCenterXPx = bossCx,
            TargetCenterXPx = targetCx,
        };
        _saucerCore = StepAi075Core(_saucerCore, coreCtx, _saucerEvents);
        _martianSaucerState = _saucerCore.Ai0;
        _martianSpinTicks = _saucerCore.Ai1;
        _martianLoopTicks = _saucerCore.Ai3;

        if (_saucerEvents.CrashDeath)
        {
            DamageImmune = false;
            _martianSaucerState = 3;
            if (!IsDead && Health != null && !Health.IsDead)
                Health.Kill();
            return;
        }
        if (_saucerEvents.EnterSpin)
        {
            DamageImmune = false;
            _martianSpinTicks = 0f;
            LastMartianSaucerAttack = "Spin";
            MartianSaucerAttackCount++;
            MainSprite?.ShowFrame(1);
        }
        if (_saucerEvents.EnterEnraged)
        {
            DamageImmune = false;
            _martianSaucerState = 2;
            _martianLoopTicks = 0f;
            _martianSweepOffsetX = 0f;
            _martianSweepDir = targetCx >= bossCx ? 1f : -1f;
            LastMartianSaucerAttack = "Enraged";
            MartianSaucerAttackCount++;
            MainSprite?.ShowFrame(0);
        }
        if (_saucerCore.Ai0 == 1)
        {
            DamageImmune = false;
            Velocity = Vector3.Zero;
            int spinFrame = 1 + ((int)(_saucerCore.Ai1 / 10f) % 3);
            MainSprite?.ShowFrame(Mathf.Clamp(spinFrame, 0, 3));
            return;
        }
        if (_saucerCore.Ai0 == -1 || _saucerCore.Ai0 == -2)
        {
            // NPC.cs 30520: screen velocity.Y -= 0.4 -> world upward climb.
            GlobalPosition += Vector3.Up * (0.4f * px * 60f * dt);
            Velocity = Vector3.Zero;
            return;
        }
        if (_saucerCore.Ai0 == 3)
            return;

        // AI_075 body 392 + turrets 393 + cannons 394 append projectile events.
        var bodyCtx = new Ai075BodyContext
        {
            CoreAlive = true,
            CoreAi0 = _saucerCore.Ai0,
            CoreAi3 = _saucerCore.Ai3,
            CoreCenterXPx = bossCx,
            CoreCenterYScreenPx = bossCy,
            LeftTurretAlive = leftTurret,
            RightTurretAlive = rightTurret,
            LeftCannonAlive = leftCannon,
            RightCannonAlive = rightCannon,
        };
        StepAi075Body(bodyCtx, _saucerEvents, SaucerNextInt, SaucerNextFloat);

        foreach (var part in _parts)
        {
            if (part is not MartianSaucerPart sp || !GodotObject.IsInstanceValid(sp) ||
                sp.IsDead || sp.IsQueuedForDeletion())
                continue;
            int side = sp.IsRightSide ? 1 : 0;
            float partCx = sp.GlobalPosition.X / px;
            float partCy = -sp.GlobalPosition.Y / px;
            var state = new Ai075PartState
            {
                Ai2 = sp.Ai075Ai2,
                Ai3 = sp.Ai075Ai3,
                Rotation = sp.Ai075Rotation,
            };
            if (sp.IsTurret)
            {
                var tctx = new Ai075TurretContext
                {
                    CoreAi0 = _saucerCore.Ai0,
                    CoreAi3 = _saucerCore.Ai3,
                    CoreRotation = _saucerCore.Rotation,
                    PartCenterXPx = partCx,
                    PartCenterYScreenPx = partCy,
                    TargetDeltaXPx = targetCx - partCx,
                    TargetDeltaYScreenPx = targetCy - partCy,
                };
                state = StepAi075Turret(state, tctx, _saucerEvents, SaucerNextFloat);
            }
            else
            {
                var cctx = new Ai075CannonContext
                {
                    CoreAi0 = _saucerCore.Ai0,
                    CoreAi3 = _saucerCore.Ai3,
                    CoreRotation = _saucerCore.Rotation,
                    Side = side,
                    PartCenterXPx = partCx,
                    PartCenterYScreenPx = partCy,
                };
                state = StepAi075Cannon(state, cctx, _saucerEvents, SaucerNextFloat);
            }
            sp.SetAi075PartState(state);
        }

        bool spawnedTurret = false;
        bool spawnedCannon = false;
        foreach (var shot in _saucerEvents.Projectiles)
        {
            Vector3 origin = new(shot.OriginXPx * px, -shot.OriginYScreenPx * px,
                GlobalPosition.Z + 0.05f);
            Vector3 velocity = new(shot.VelocityXPx * px * 60f,
                -shot.VelocityYScreenPx * px * 60f, 0f);
            int damage = MartianProjectileDamage(shot.DamageClassic, shot.DamageExpert);
            switch (shot.ProjectileId)
            {
                case 447:
                    SpawnMartianDeathrayHazard(damage);
                    LastMartianSaucerAttack = _saucerCore.Ai0 == 2
                        ? "EnragedDeathray" : "Deathray";
                    MartianSaucerAttackCount++;
                    break;
                case 449:
                    SpawnMartianSaucerProjectile("MartianSaucerLaser", origin, velocity,
                        damage, "Projectile_449", 1, 0.075f, 0.28f, 3.6f);
                    spawnedTurret = true;
                    break;
                case 448:
                    SpawnMartianSaucerProjectile("MartianSaucerMissile", origin, velocity,
                        damage, "Projectile_448", 6, 0.06f, 0.36f, 4.5f,
                        homingDelay: 0.33f, homingTurnRate: 2.9f, homingSpeed: 19f);
                    spawnedCannon = true;
                    break;
                case 450:
                    SpawnMartianSaucerProjectile("MartianSaucerScrap", origin, velocity,
                        damage, "Projectile_450", 5, 0.06f, 0.36f, 4.5f);
                    MartianSaucerScrapSpawned++;
                    PlayMartianSaucerAttackCue("Scrap");
                    break;
            }
        }
        if (spawnedTurret)
        {
            LastMartianSaucerAttack = "Turret";
            MartianSaucerAttackCount++;
            MartianSaucerTurretVolleys++;
            PlayMartianSaucerAttackCue("Turret");
        }
        if (spawnedCannon)
        {
            LastMartianSaucerAttack = "Cannon";
            MartianSaucerAttackCount++;
            MartianSaucerCannonVolleys++;
            PlayMartianSaucerAttackCue("Cannon");
        }

        if (_saucerCore.Ai0 == 0)
            MoveMartianSaucerNormal(dt);
        else if (_saucerCore.Ai0 == 2)
            MoveMartianSaucerEnraged(dt, _saucerEvents.EnragedAttackPhase);
    }

    private void MoveMartianSaucerNormal(float dt)
    {
        int phase = Ai075NormalPhaseForTick(_saucerCore.Ai3);
        Vector3 playerPos = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition : GlobalPosition - Vector3.Up * 5f;
        float targetY = 5.5f + Mathf.Sin(_specialTimer * 1.8f) * 0.25f;
        float speed;
        if (phase == 1)
        {
            if (_saucerCore.Ai2 != 0f)
                _martianSweepDir = _saucerCore.Ai2 > 0f ? 1f : -1f;
            _martianSweepOffsetX += _martianSweepDir * 6.2f * dt;
            if (Mathf.Abs(_martianSweepOffsetX) > 7.2f)
            {
                _martianSweepOffsetX = Mathf.Clamp(_martianSweepOffsetX, -7.2f, 7.2f);
                _martianSweepDir *= -1f;
            }
            speed = 8.5f;
        }
        else
        {
            _martianSweepOffsetX = Mathf.MoveToward(_martianSweepOffsetX, 0f, 4.5f * dt);
            if (phase is 3 or 4 or 5)
                targetY += Mathf.Sin(_specialTimer * 2.4f) * 0.2f;
            speed = 7.5f;
        }
        MoveMartianSaucerToward(playerPos + new Vector3(_martianSweepOffsetX, targetY, 0f),
            speed, dt);
        MainSprite?.ShowFrame(0);
    }

    private void MoveMartianSaucerEnraged(float dt, int attackPhase)
    {
        if (_saucerCore.Ai2 != 0f)
            _martianSweepDir = _saucerCore.Ai2 > 0f ? 1f : -1f;
        bool attacking = attackPhase == 1;
        Vector3 playerPos = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition : GlobalPosition - Vector3.Up * 5f;
        float targetY = 5.7f + Mathf.Sin(_specialTimer * 2.1f) * 0.32f;
        Vector3 target;
        float speed;
        if (attacking)
        {
            _martianSweepOffsetX += _martianSweepDir * 5.5f * dt;
            if (Mathf.Abs(_martianSweepOffsetX) > 6.5f)
            {
                _martianSweepOffsetX = Mathf.Clamp(_martianSweepOffsetX, -6.5f, 6.5f);
                _martianSweepDir *= -1f;
            }
            target = playerPos + new Vector3(_martianSweepOffsetX, targetY, 0f);
            speed = 6.2f;
        }
        else
        {
            _martianSweepOffsetX = Mathf.MoveToward(_martianSweepOffsetX, 0f, 4f * dt);
            target = playerPos + new Vector3(_martianSweepDir * 5.0f, targetY, 0f);
            speed = 9.0f;
        }
        MoveMartianSaucerToward(target, speed, dt);
        MainSprite?.ShowFrame(0);
    }

    private void TriggerMartianEnragedDeathray()
    {
        LastMartianSaucerAttack = "EnragedDeathray";
        MartianSaucerAttackCount++;
        SpawnMartianDeathrayHazard(MartianProjectileDamage(80, 80));
    }

    /// <summary>Test/showcase helper: force a specific Martian Saucer attack immediately.</summary>
    public void ForceMartianSaucerAttack(string kind)
    {
        if (!IsMartianSaucerBoss || IsDead) return;
        EnsureComInitialized();
        if (!_martianSaucerInitialized) InitializeMartianSaucer();
        string k = (kind ?? string.Empty).ToLowerInvariant();
        switch (k)
        {
            case "deathray":
                if (_martianSaucerState == 0)
                {
                    _martianLoopTicks = 20f;
                    _saucerCore.Ai3 = 20f;
                    _martianLastAttackPhase = 1;
                }
                LastMartianSaucerAttack = "Deathray";
                MartianSaucerAttackCount++;
                SpawnMartianDeathrayHazard(MartianProjectileDamage(50, 50));
                break;
            case "turret":
            case "laser":
                if (_martianSaucerState == 0)
                {
                    _martianLoopTicks = 280f;
                    _saucerCore.Ai3 = 280f;
                    _martianLastAttackPhase = 2;
                }
                LastMartianSaucerAttack = "Turret";
                MartianSaucerAttackCount++;
                _martianTurretTimer = 6f / 60f;
                FireMartianTurretVolley();
                break;
            case "cannon":
            case "missile":
                if (_martianSaucerState == 0)
                {
                    _martianLoopTicks = 440f;
                    _saucerCore.Ai3 = 440f;
                    _martianLastAttackPhase = 3;
                }
                LastMartianSaucerAttack = "Cannon";
                MartianSaucerAttackCount++;
                _martianCannonTimer = 20f / 60f;
                FireMartianCannonVolley();
                break;
            case "scrap":
                LastMartianSaucerAttack = "Scrap";
                MartianSaucerAttackCount++;
                SpawnMartianScrapAt(GlobalPosition + new Vector3(-60f * 0.03125f, -29f * 0.03125f, 0.2f), -1f);
                break;
            case "enrageddeathray":
                if (_martianSaucerState == 2)
                    TriggerMartianEnragedDeathray();
                else
                {
                    LastMartianSaucerAttack = "Deathray";
                    MartianSaucerAttackCount++;
                    SpawnMartianDeathrayHazard(MartianProjectileDamage(50, 50));
                }
                break;
            default:
                if (_martianSaucerState == 0)
                {
                    _martianLoopTicks = 280f;
                    _saucerCore.Ai3 = 280f;
                    _martianLastAttackPhase = 2;
                }
                LastMartianSaucerAttack = "Turret";
                MartianSaucerAttackCount++;
                _martianTurretTimer = 6f / 60f;
                FireMartianTurretVolley();
                break;
        }
    }

    /// <summary>Test/showcase helper: skip the remaining Expert/Master spin transition.</summary>
    public void SkipMartianSaucerSpinForTest()
    {
        if (_martianSaucerState == 1)
        {
            _martianSpinTicks = 150f;
            _saucerCore.Ai1 = 150f;
        }
    }

    /// <summary>Test/showcase helper: destroy all parts and jump straight to the enraged phase.</summary>
    public void ForceMartianSaucerEnragedForTest()
    {
        if (!IsMartianSaucerBoss || IsDead) return;
        EnsureComInitialized();
        if (!_martianSaucerInitialized) InitializeMartianSaucer();
        foreach (var part in new List<BossPart>(_parts))
        {
            if (part is MartianSaucerPart sp && GodotObject.IsInstanceValid(sp))
            {
                if (sp.Health != null && !sp.Health.IsDead)
                    sp.Health.Kill();
            }
        }
        _martianSaucerState = 2;
        _saucerCore = new Ai075CoreState { Ai0 = 2, SpawnedParts = true };
        _martianLoopTicks = 0f;
        _martianLastAttackPhase = -1;
        _martianSpinTicks = 150f;
        _martianScrapTimer = 0.25f;
        DamageImmune = false;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            _martianSweepDir = Player.GlobalPosition.X >= GlobalPosition.X ? 1f : -1f;
        MainSprite?.ShowFrame(1);
    }

    private void SpawnMartianSaucerDrops(Main main)
    {
        int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        var drops = MartianDropCatalog.RollSaucerDrops(main.WorldDifficulty ?? "Classic", NextRoll);
        foreach (var drop in drops)
            SpawnItemDrop(drop.ItemId, drop.Amount, TypeId);
    }
}
