using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

public partial class Boss
{
    // ===== Empress of Light (NPC 636), vanilla 1.4.6.2 AI_120 =====
    private void CaptureEmpressBaseStats()
    {
        if (_empressStatsCaptured) return;
        _empressStatsCaptured = true;
        _empressBaseDamage = ContactDamage;
        _empressBaseDefense = Health?.Defense ?? 0;
    }

    private bool EmpressIsNight() => MainScene?.DayCycleNode?.IsNight ?? false;
    private bool EmpressShouldEnrage() => !EmpressIsNight();
    private bool EmpressUsesExpertPattern() =>
        _empressGenuinelyEnraged ||
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";
    private int EmpressNum17 => (_empressPhase2 ? 15 : 0) + (EmpressUsesExpertPattern() ? 5 : 0);
    private Vector3 EmpressPlayerPos => Player?.GlobalPosition ?? GlobalPosition;
    private Vector3 EmpressPlayerCenter => EmpressPlayerPos + Vector3.Up * 0.9f;

    private static Vector3 LimitEmpressVector(Vector3 value, float maxLength)
    {
        float lengthSq = value.LengthSquared();
        if (lengthSq <= maxLength * maxLength || lengthSq < 0.000001f) return value;
        return value * (maxLength / Mathf.Sqrt(lengthSq));
    }

    private void MoveEmpressToward(Vector3 target, float speed, float accel, float dt)
    {
        Vector3 to = target - GlobalPosition;
        Vector3 desired = to.LengthSquared() > 0.0001f
            ? to.Normalized() * Mathf.Min(speed, to.Length() * 2.5f)
            : Vector3.Zero;
        _empressVelocity = _empressVelocity.Lerp(desired, 1f - Mathf.Exp(-Mathf.Max(0.1f, accel) * dt));
        GlobalPosition += _empressVelocity * dt;
        Velocity = Vector3.Zero;
    }

    private int EmpressHazardDamage(int classicBase)
    {
        if (_empressGenuinelyEnraged) return 9999;
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private static string EmpressStateName(int state) => state switch
    {
        0 => "Intro",
        1 => "Dash",
        2 => "PrismaticBolts",
        3 => "DeathAurora",
        4 => "EtherealLances",
        5 => "EverlastingRainbow",
        6 => "SunDance",
        7 => "EtherealLanceWall",
        8 => "SwordDashLeft",
        9 => "SwordDashRight",
        10 => "PhaseTransition",
        11 => "LanceSpiral",
        12 => "PrismaticBoltsArc",
        13 => "Despawn",
        _ => "Dash",
    };

    private int EmpressStateDuration(int state)
    {
        int num17 = EmpressNum17;
        bool expert = EmpressUsesExpertPattern();
        return state switch
        {
            0 => 180,
            1 => _empressPhase2 ? 20 : 45,
            2 or 12 => 150 - num17,
            3 => 120,
            4 => 120 - num17,
            5 => 72 - num17,
            6 => 300 - num17,
            7 => 240 + (expert ? 40 : 20) - num17,
            8 or 9 => 110 - num17,
            10 => 200 - num17,
            11 => 120 - num17,
            13 => 20,
            _ => 60,
        };
    }

    private void EnterEmpressState(int state, string attackName = "")
    {
        _empressState = state;
        _empressStateTimer = 0f;
        _empressNextCadenceTick = state == 12 ? 12f : 0f;
        _empressVolleyIndex = 0;
        _empressHazardFired = false;
        _empressTeleported = false;
        if (MainSprite != null)
        {
            MainSprite.Scale = Vector3.One;
            MainSprite.Visible = true;
        }
        if (state is 8 or 9)
            _empressDashSide = state == 8 ? -1 : 1;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastEmpressAttack = attackName;
            EmpressAttackCount++;
        }
    }

    /// <summary>Force an Empress of Light AI state (used by tests/showcase).</summary>
    public void ForceEmpressAttack(string kind)
    {
        if (TypeId != "EmpressOfLight" || IsDead) return;
        if (!_empressStatsCaptured) CaptureEmpressBaseStats();
        switch (kind)
        {
            case "Intro": EnterEmpressState(0, "Intro"); break;
            case "Dash": EnterEmpressState(1, "Dash"); break;
            case "PrismaticBolts": EnterEmpressState(2, "PrismaticBolts"); break;
            case "DeathAurora": EnterEmpressState(3, "DeathAurora"); break;
            case "EtherealLances": EnterEmpressState(4, "EtherealLances"); break;
            case "EverlastingRainbow": EnterEmpressState(5, "EverlastingRainbow"); break;
            case "SunDance": EnterEmpressState(6, "SunDance"); break;
            case "EtherealLanceWall": EnterEmpressState(7, "EtherealLanceWall"); break;
            case "SwordDash":
                EnterEmpressState(Player != null && Player.GlobalPosition.X > GlobalPosition.X ? 9 : 8, "SwordDash");
                break;
            case "PhaseTransition": EnterEmpressState(10, "PhaseTransition"); break;
            case "LanceSpiral": EnterEmpressState(11, "LanceSpiral"); break;
            case "PrismaticBoltsArc": EnterEmpressState(12, "PrismaticBoltsArc"); break;
            case "Despawn": EnterEmpressState(13, "Despawn"); break;
        }
    }

    /// <summary>Force the Empress into her second phase (optionally genuinely day-enraged).</summary>
    public void ForceEmpressPhase2(bool enraged)
    {
        if (TypeId != "EmpressOfLight" || IsDead) return;
        if (!_empressStatsCaptured) CaptureEmpressBaseStats();
        _empressPhase2 = true;
        if (enraged) _empressGenuinelyEnraged = true;
        _empressAttackCounter = 0;
        if (CurrentPhaseIndex < 1 && Phases.Length > 1)
        {
            CurrentPhaseIndex = 1;
            OnPhaseChanged(1);
            EmitSignal(SignalName.PhaseChanged, 1, Phases[1].Name);
        }
        MainSprite?.ShowFrame(1);
        ContactDamage = _empressGenuinelyEnraged ? 9999 : System.Math.Max(1, (int)System.Math.Round(_empressBaseDamage));
        if (Health != null)
            Health.Defense = (int)System.Math.Round(_empressBaseDefense * 1.2f);
    }

    private int SelectEmpressNextState()
    {
        float hpFraction = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;
        bool expert = EmpressUsesExpertPattern();
        int next;
        if (!_empressPhase2)
        {
            int[] cycle = [2, 8, 6, 8, 5, 2, 8, 4, 8, 5];
            next = cycle[_empressAttackCounter % cycle.Length];
            if (hpFraction <= 0.5f) next = 10;
        }
        else
        {
            int[] cycle = expert
                ? [7, 2, 8, 11, 5, 2, 6, 4, 8, 12]
                : [7, 2, 8, 5, 2, 6, 4, 8, 12];
            next = cycle[_empressAttackCounter % cycle.Length];
        }
        _empressAttackCounter++;
        if (next == 8 && Player != null && GodotObject.IsInstanceValid(Player) &&
            Player.GlobalPosition.X > GlobalPosition.X)
            next = 9;
        return next;
    }

    private void CompleteEmpressState()
    {
        switch (_empressState)
        {
            case 0:
                if (EmpressShouldEnrage()) _empressGenuinelyEnraged = true;
                EnterEmpressState(1, "Dash");
                break;
            case 1:
                {
                    int next = SelectEmpressNextState();
                    EnterEmpressState(next, EmpressStateName(next));
                    break;
                }
            case 10:
                _empressAttackCounter = 0;
                EnterEmpressState(1, "Dash");
                break;
            case 13:
                QueueFree();
                break;
            default:
                EnterEmpressState(1, "Dash");
                break;
        }
    }

    private void TickEmpressOfLight(float dt)
    {
        if (!_empressStatsCaptured) CaptureEmpressBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;

        // Vanilla ai[3] += 2: full-health Empress becomes genuinely enraged in daylight.
        if (!_empressGenuinelyEnraged && _empressState != 13 && Health != null &&
            Health.CurrentHealth == Health.MaxHealth && EmpressShouldEnrage())
            _empressGenuinelyEnraged = true;

        // Vanilla state 13: a genuinely enraged Empress despawns once daytime ends.
        if (_empressGenuinelyEnraged && EmpressIsNight() && _empressState != 13)
            EnterEmpressState(13, "Despawn");

        int durationTicks = EmpressStateDuration(_empressState);
        int tick = Mathf.FloorToInt(_empressStateTimer * 60f + 0.0001f);
        bool immune = _empressState is 0 or 13;
        bool expert = EmpressUsesExpertPattern();

        switch (_empressState)
        {
            case 0:
                {
                    if (tick == 0)
                    {
                        _empressVelocity = new Vector3(0f, 2.2f, 0f);
                        SpawnEmpressAurora(0, GlobalPosition + Vector3.Up * 2.4f);
                    }
                    _empressVelocity *= Mathf.Pow(0.95f, Mathf.Clamp(dt * 60f, 0f, 4f));
                    GlobalPosition += _empressVelocity * dt;
                    float progress = Mathf.Clamp(tick / 180f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(0.25f, 1f, progress);
                    immune = true;
                    break;
                }
            case 1:
                {
                    if (tick <= 10)
                    {
                        Vector3 target = EmpressPlayerPos + new Vector3(0f, 5.2f, 0f);
                        Vector3 to = target - GlobalPosition;
                        float dist = to.Length();
                        if (dist > 2.2f) target -= to / dist * 1.2f;
                        Vector3 desired = LimitEmpressVector(target - GlobalPosition, 11f);
                        _empressVelocity = _empressVelocity.Lerp(desired, 1f - Mathf.Exp(-16f * dt));
                    }
                    else
                    {
                        _empressVelocity *= Mathf.Pow(0.92f, Mathf.Clamp(dt * 60f, 0f, 6f));
                    }
                    GlobalPosition += _empressVelocity * dt;
                    Velocity = Vector3.Zero;
                    break;
                }
            case 2:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(-3.6f, 4.8f, 0f), 7.5f, 5f, dt);
                    int interval = expert ? 2 : 3;
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 60f)
                    {
                        float eventTick = _empressNextCadenceTick;
                        _empressNextCadenceTick += interval;
                        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                        Vector3 dir = new Vector3(Mathf.Cos(angle), 0.35f + GD.Randf() * 0.55f, Mathf.Sin(angle)).Normalized();
                        SpawnEmpressBolt(GlobalPosition + new Vector3(-1.6f, 0.9f, 0f), dir * 5.4f, eventTick / 60f,
                            EmpressHazardDamage(_empressPhase2 ? 50 : 45));
                    }
                    break;
                }
            case 3:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(3.6f, 4.8f, 0f), 7.5f, 5f, dt);
                    if (!_empressHazardFired)
                    {
                        _empressHazardFired = true;
                        SpawnEmpressAurora(40, EmpressPlayerCenter + Vector3.Up * 2.8f);
                    }
                    break;
                }
            case 4:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(0f, 5.8f, 0f), 4.8f, 5f, dt);
                    int orientationCount = expert ? 5 : 4;
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 100f)
                    {
                        float eventTick = _empressNextCadenceTick;
                        _empressNextCadenceTick += 4f;
                        int index = (int)Mathf.Round(eventTick / 4f);
                        float angle = Mathf.Pi / (orientationCount * 2f) + index * (Mathf.Pi / orientationCount);
                        Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        float radius = expert ? 4.2f : 3.3f;
                        Vector3 center = EmpressPlayerCenter;
                        Vector3 origin = center + radial * radius;
                        Vector3 dir = (center - origin).Normalized();
                        SpawnEmpressLance(origin, dir, EmpressHazardDamage(_empressPhase2 ? 60 : 50), 0.55f);
                    }
                    break;
                }
            case 5:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(0f, 4.8f, 0f), 4.5f, 5f, dt);
                    if (!_empressHazardFired)
                    {
                        _empressHazardFired = true;
                        SpawnEmpressRainbowRing();
                    }
                    break;
                }
            case 6:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(0f, 7.4f, 0f), 3.6f, 4f, dt);
                    int rayCount = expert ? 8 : 6;
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 180f)
                    {
                        float eventTick = _empressNextCadenceTick;
                        _empressNextCadenceTick += 60f;
                        int wave = (int)Mathf.Round(eventTick / 60f);
                        int sideTurn = Player.GlobalPosition.X > GlobalPosition.X ? 1 : 0;
                        float step = 1f / rayCount;
                        for (int i = 0; i < rayCount; i++)
                        {
                            float normalized = (i * step + step * 0.5f + wave * step * 0.5f) % 1f;
                            float angle = Mathf.Tau * (normalized + sideTurn);
                            SpawnEmpressSunRay(angle, EmpressHazardDamage(_empressPhase2 ? 60 : 50));
                        }
                    }
                    break;
                }
            case 7:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(-1.5f, 7.2f, 0f), 3.6f, 4f, dt);
                    int interval = expert ? 40 : 60;
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 240f)
                    {
                        _empressNextCadenceTick += interval;
                        int pattern = _empressVolleyIndex++ % 6;
                        SpawnEmpressLanceWall(pattern);
                    }
                    break;
                }
            case 8:
            case 9:
                {
                    immune = tick >= 6 && tick <= 40;
                    Vector3 center = EmpressPlayerCenter;
                    Vector3 destination = center + Vector3.Right * (-_empressDashSide * 8.5f);
                    if (tick <= 40)
                    {
                        Vector3 to = destination - GlobalPosition;
                        Vector3 desired = to.Length() > 0.4f ? to.Normalized() * 17.5f : Vector3.Zero;
                        _empressVelocity = _empressVelocity.Lerp(desired, 1f - Mathf.Exp(-9f * dt));
                        if (tick == 40) _empressVelocity *= 0.3f;
                    }
                    else if (tick <= 90)
                    {
                        Vector3 drift = new Vector3(_empressDashSide * 2.2f, 0f, 0f);
                        _empressVelocity = _empressVelocity.Lerp(drift, 1f - Mathf.Exp(-3f * dt));
                        if (tick == 90) _empressVelocity *= 0.7f;
                    }
                    else
                    {
                        _empressVelocity *= Mathf.Pow(0.92f, Mathf.Clamp(dt * 60f, 0f, 6f));
                    }
                    GlobalPosition += _empressVelocity * dt;
                    Velocity = Vector3.Zero;
                    break;
                }
            case 10:
                {
                    immune = tick >= 30 && tick <= 170;
                    _empressVelocity *= Mathf.Exp(-3f * dt);
                    GlobalPosition += _empressVelocity * dt;
                    Velocity = Vector3.Zero;
                    if (!_empressTeleported && tick >= 90)
                    {
                        _empressTeleported = true;
                        _empressPhase2 = true;
                        _empressAttackCounter = 0;
                        if (CurrentPhaseIndex < 1 && Phases.Length > 1)
                        {
                            CurrentPhaseIndex = 1;
                            OnPhaseChanged(1);
                            EmitSignal(SignalName.PhaseChanged, 1, Phases[1].Name);
                        }
                        GlobalPosition = EmpressPlayerPos + new Vector3(0f, 8.4f, 0f);
                        _empressVelocity = Vector3.Zero;
                        MainSprite?.ShowFrame(1);
                        SoundManager.PlayBossRoar();
                    }
                    break;
                }
            case 11:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(0f, 6.2f, 0f), 4.2f, 5f, dt);
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 100f)
                    {
                        float eventTick = _empressNextCadenceTick;
                        _empressNextCadenceTick += 3f;
                        int index = (int)Mathf.Round(eventTick / 3f);
                        float angle = index * (Mathf.Tau / 34f);
                        Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        Vector3 center = EmpressPlayerCenter;
                        Vector3 origin = center + radial * 3.2f;
                        Vector3 target = center + Player.Velocity * 0.25f;
                        Vector3 dir = target - origin;
                        if (dir.LengthSquared() < 0.001f) dir = -radial;
                        SpawnEmpressLance(origin, dir.Normalized(), EmpressHazardDamage(_empressPhase2 ? 60 : 50), 0.5f);
                    }
                    break;
                }
            case 12:
                {
                    MoveEmpressToward(EmpressPlayerPos + new Vector3(-3.6f, 5.2f, 0f), 6.8f, 5f, dt);
                    int interval = expert ? 4 : 6;
                    while (_empressNextCadenceTick <= tick + 0.001f && _empressNextCadenceTick < 60f)
                    {
                        float eventTick = _empressNextCadenceTick;
                        _empressNextCadenceTick += interval;
                        float normalized = (eventTick - 10f) / 50f;
                        float angle = Mathf.Tau * normalized;
                        Vector3 dir = new Vector3(Mathf.Cos(angle), 0.45f, Mathf.Sin(angle)).Normalized();
                        SpawnEmpressBolt(GlobalPosition + new Vector3(-1.6f, 0.9f, 0f), dir * 5.6f, normalized,
                            EmpressHazardDamage(_empressPhase2 ? 50 : 45));
                    }
                    break;
                }
            case 13:
                {
                    immune = true;
                    _empressVelocity *= Mathf.Exp(-5f * dt);
                    GlobalPosition += _empressVelocity * dt;
                    Velocity = Vector3.Zero;
                    float progress = Mathf.Clamp((_empressStateTimer * 60f) / 20f, 0f, 1f);
                    if (MainSprite != null)
                    {
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(1f, 0.05f, progress);
                        MainSprite.Visible = progress < 0.95f;
                    }
                    break;
                }
        }

        DamageImmune = immune;
        bool swordDashBonus = _empressState is 8 or 9 && tick > 40 && tick <= 90;
        if (_empressGenuinelyEnraged)
            ContactDamage = 9999;
        else
            ContactDamage = System.Math.Max(1, (int)System.Math.Round(_empressBaseDamage * (swordDashBonus ? 1.5f : 1f)));
        if (Health != null)
            Health.Defense = _empressPhase2 ? (int)System.Math.Round(_empressBaseDefense * 1.2f) : _empressBaseDefense;
        if (MainSprite != null && _empressState != 13)
            MainSprite.ShowFrame(_empressPhase2 ? 1 : 0);

        _empressStateTimer += dt;
        if (_empressState == 13)
        {
            if (_empressStateTimer + 0.0001f >= durationTicks / 60f)
            {
                QueueFree();
                return;
            }
        }
        else if (_empressStateTimer + 0.0001f >= durationTicks / 60f)
        {
            CompleteEmpressState();
        }
    }

    private EmpressBossProjectile? SpawnEmpressProjectile(string kind, Vector3 origin, Vector3 velocity,
        int damage, float radius, float life, string spriteName, int spriteFrames,
        System.Action<EmpressBossProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new EmpressBossProjectile
        {
            Name = $"Empress{kind}",
            Kind = kind,
            Velocity = velocity,
            Damage = damage,
            Radius = radius,
            LifeSeconds = life,
            TargetPlayer = Player,
            BoltColor = new Color(1f, 0.82f, 1f),
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = 0.03f,
            DisableTerrainCollision = true,
        };
        configure?.Invoke(projectile);
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private void SpawnEmpressBolt(Vector3 origin, Vector3 velocity, float hue, int damage)
    {
        var projectile = SpawnEmpressProjectile("Bolt", origin, velocity, damage, 0.42f, 200f / 60f,
            "Projectile_873", 1, p =>
            {
                p.HomingDelay = 1.0f;
                p.HomingSpeed = 9.5f;
                p.HomingTurnRate = 3.4f;
                p.HomingDriftDrag = 0.45f;
                p.Hue = hue;
            });
        if (projectile == null) return;
        EmpressBoltsSpawned++;
    }

    private void SpawnEmpressAurora(int damage, Vector3? explicitOrigin = null)
    {
        Vector3 origin = explicitOrigin ?? (EmpressPlayerCenter + Vector3.Up * 2.8f);
        var projectile = SpawnEmpressProjectile("Aurora", origin, Vector3.Zero, damage, 0.85f, 3.5f,
            "Projectile_874", 1, p => p.HitCooldownSeconds = 0.65f);
        if (projectile == null) return;
        EmpressAurorasSpawned++;
    }

    private void SpawnEmpressRainbowRing()
    {
        Vector3 center = GlobalPosition + Vector3.Up * 0.5f;
        const int count = 13;
        for (int i = 0; i < count; i++)
        {
            float frac = i / (float)count;
            float angle = Mathf.Tau * frac + (float)GD.RandRange(0.0, Mathf.Tau);
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 tangent = new Vector3(-radial.Z, 0f, radial.X);
            Vector3 origin = center + radial * 1.3f;
            Vector3 velocity = radial * 2.2f + tangent * 1.3f;
            var projectile = SpawnEmpressProjectile("Rainbow", origin, velocity,
                EmpressHazardDamage(_empressPhase2 ? 50 : 45), 0.45f, 11f, "Projectile_872", 1, p =>
                {
                    p.Hue = frac;
                    p.AngularVelocity = 0.52f;
                    p.HitCooldownSeconds = 0.7f;
                });
            if (projectile == null) continue;
            EmpressRainbowsSpawned++;
        }
    }

    private void SpawnEmpressLance(Vector3 origin, Vector3 direction, int damage, float waitSeconds)
    {
        Vector3 dir = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Forward;
        var projectile = SpawnEmpressProjectile("Lance", origin, Vector3.Zero, damage, 0.35f, 4.5f,
            "Projectile_919", 1, p =>
            {
                p.FiringDirection = dir;
                p.FiringSpeed = 17f;
                p.WaitSeconds = waitSeconds;
                p.HitCooldownSeconds = 0.5f;
            });
        if (projectile == null) return;
        EmpressLancesSpawned++;
    }

    private void SpawnEmpressSunRay(float baseAngle, int damage)
    {
        var projectile = SpawnEmpressProjectile("SunRay", GlobalPosition + Vector3.Up * 0.45f, Vector3.Zero,
            damage, 0.55f, 3f, "Projectile_923", 2, p =>
            {
                p.AttachToOwner = true;
                p.OwnerBoss = this;
                p.BaseAngle = baseAngle;
                p.BeamLength = 20f;
                p.BeamWidth = 1.6f;
                p.HitCooldownSeconds = 0.55f;
            });
        if (projectile == null) return;
        EmpressRaysSpawned++;
    }

    /// <summary>Spawn one Ethereal Lance wall pattern directly (tests/showcase helper).</summary>
    public void ForceEmpressLancePattern(int pattern)
    {
        if (TypeId != "EmpressOfLight" || IsDead) return;
        if (!_empressStatsCaptured) CaptureEmpressBaseStats();
        SpawnEmpressLanceWall(((pattern % 6) + 6) % 6);
    }

    private void SpawnEmpressLanceWall(int pattern)
    {
        Vector3 center = EmpressPlayerCenter;
        bool expert = EmpressUsesExpertPattern();
        int count = (expert ? 18 : 13) + 1;
        float spacing = 0.9f;
        float span = count * spacing;
        float h = span * 0.13f;
        Vector2 offset;
        Vector2 line;
        Vector2 dir2;
        switch (pattern)
        {
            case 0:
                offset = new Vector2(-span * 0.5f, 0f);
                line = new Vector2(0f, span);
                dir2 = new Vector2(1f, 0f);
                break;
            case 1:
                offset = new Vector2(span * 0.5f, h);
                line = new Vector2(0f, span);
                dir2 = new Vector2(-1f, 0f);
                break;
            case 2:
                offset = new Vector2(-span * 0.4f, -span * 0.4f);
                line = new Vector2(span * 1.4f, 0f);
                dir2 = new Vector2(1f, 1f).Normalized();
                break;
            case 3:
                offset = new Vector2(span * 0.4f + h, -span * 0.4f);
                line = new Vector2(-span * 1.4f, 0f);
                dir2 = new Vector2(-1f, 1f).Normalized();
                break;
            case 4:
                offset = new Vector2(-span * 0.4f, span * 0.4f);
                line = new Vector2(span * 1.4f, 0f);
                dir2 = (-offset).Normalized();
                break;
            default:
                offset = new Vector2(span * 0.4f + h, span * 0.4f);
                line = new Vector2(-span * 1.4f, 0f);
                dir2 = (-offset).Normalized();
                break;
        }
        static Vector3 ToPlane(Vector2 v) => new(v.X, 0f, v.Y);
        Vector3 center3 = center + ToPlane(offset);
        Vector3 lineVec = ToPlane(line);
        Vector3 baseDir = ToPlane(dir2).Normalized();
        int damage = EmpressHazardDamage(_empressPhase2 ? 65 : 70);
        for (int i = 0; i < count; i++)
        {
            float progress = count <= 1 ? 0.5f : i / (float)(count - 1);
            Vector3 origin = center3 + lineVec * (progress - 0.5f);
            Vector3 dir = baseDir;
            if (expert && Player != null)
            {
                Vector3 lead = center + Player.Velocity * 0.2f - origin;
                if (lead.LengthSquared() > 0.0001f)
                    dir = baseDir.Lerp(lead.Normalized(), 0.35f).Normalized();
            }
            SpawnEmpressLance(origin, dir, damage, 0.55f);
        }
    }

    /// <summary>
    /// Vanilla 1.4.6.2 RegisterBoss_HallowBoss + RegisterBossTrophies normal drops:
    /// 1/10 trophy in all modes; one random weapon (Starlight/Nightglow/Eventide/Kaleidoscope),
    /// 1/15 Empress Wings, 1/4 Prismatic Dye x3, 1/50 Stellar Tune, 1/7 mask, 1/20 Rainbow
    /// Cursor outside Expert/Master (those move into Treasure Bag 4782); Terraprisma always
    /// drops if the Empress was genuinely day-enraged when defeated.
    /// </summary>
    private void SpawnEmpressOfLightDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("FairyQueenTrophy", 1, "EmpressOfLight");
        if (_empressGenuinelyEnraged)
            SpawnItemDrop("EmpressBlade", 1, "EmpressOfLight");
        string difficulty = main.WorldDifficulty;
        if (difficulty is "Expert" or "Master" or "Legendary") return;
        string[] weapons =
        [
            "PiercingStarlight", "FairyQueenMagicItem", "FairyQueenRangedItem", "RainbowWhip",
        ];
        SpawnItemDrop(weapons[GD.RandRange(0, weapons.Length - 1)], 1, "EmpressOfLight");
        if (GD.Randi() % 15 == 0) SpawnItemDrop("RainbowWings", 1, "EmpressOfLight");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("HallowBossDye", 3, "EmpressOfLight");
        if (GD.Randi() % 50 == 0) SpawnItemDrop("SparkleGuitar", 1, "EmpressOfLight");
        if (GD.Randi() % 7 == 0) SpawnItemDrop("FairyQueenMask", 1, "EmpressOfLight");
        if (GD.Randi() % 20 == 0) SpawnItemDrop("RainbowCursor", 1, "EmpressOfLight");
    }

    /// <summary>
    /// Vanilla 1.4.6.2 RegisterBoss_DukeFishron normal drops: 1/10 trophy in all modes;
    /// outside Expert/Master also 1/7 mask, 1/15 Fishron Wings and one random weapon from
    /// the seven-item options pool (Expert+ receives those via Treasure Bag 3330 instead).
    /// </summary>
    private void SpawnDukeFishronDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("DukeFishronTrophy", 1, "DukeFishron");
        string difficulty = main.WorldDifficulty;
        if (difficulty is "Expert" or "Master" or "Legendary") return;
        if (GD.Randi() % 7 == 0)
            SpawnItemDrop("DukeFishronMask", 1, "DukeFishron");
        if (GD.Randi() % 15 == 0)
            SpawnItemDrop("FishronWings", 1, "DukeFishron");
        string[] weapons =
        [
            "FlaironFlail", "Tsunami", "RazorbladeTyphoon", "TempestStaff",
            "EelWhip", "Kraken", "BubbleGun",
        ];
        SpawnItemDrop(weapons[GD.RandRange(0, weapons.Length - 1)], 1, "DukeFishron");
    }

    private static bool IsMechdusaTarget(string? typeId) =>
        typeId is "SkeletronPrime" or "TheDestroyer" or "Retinazer" or "Spazmatism";

    private bool OtherMechdusaBossAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node == this || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && !boss.IsDead && IsMechdusaTarget(boss.TypeId)) return true;
        }
        return false;
    }

    private void SpawnDifficultyBonusDrops(Main main)
    {
        string difficulty = main.WorldDifficulty;
        if (!BossCatalog.IsExpertOrHigher(difficulty)) return;
        if (!BossCatalog.TryGetBagInfo(TypeId, out var info)) return;
        // Vanilla ItemDropDatabase.RegisterBoss_AncientCultist has no Treasure Bag:
        // Lunatic Cultist only receives its mask/crafting station plus Master relic/pet.
        if (TypeId != "LunaticCultist")
            SpawnBonusItem(info.BagItem, 1);
        if (BossCatalog.IsMasterOrHigher(difficulty))
        {
            SpawnBonusItem(info.RelicItem, 1);
            // Vanilla RegisterBoss_EOC MasterModeCommonDrop(3763) Aviator Sunglasses.
            if (TypeId == "EyeOfCthulhu")
                SpawnBonusItem("AviatorSunglasses", 1);
            if (GD.Randf() < 0.25f) SpawnBonusItem(info.PetItem, 1);
        }
    }

    /// <summary>
    /// Vanilla DropOneByOne("-LunarTower"): 12-20 chunks of 1-3 fragments in Classic,
    /// with slightly larger stacks in Expert/Master.
    /// </summary>
    private void SpawnPillarFragmentDrops(Main main)
    {
        string fragment = BossCatalog.PillarFragmentItem(TypeId);
        if (string.IsNullOrEmpty(fragment)) return;
        bool hard = main.WorldDifficulty is "Expert" or "Master" or "Legendary";
        int chunks = GD.RandRange(12, 20);
        for (int i = 0; i < chunks; i++)
        {
            int stack = GD.RandRange(1, hard ? 4 : 3);
            SpawnItemDrop(fragment, stack, "Pillar");
        }
    }

    /// <summary>
    /// Vanilla 1.4.6.2 Moon Lord normal drop table (RegisterBoss_MoonLord):
    /// Luminite 70-90, Portal Gun, two distinct weapons from the 10-item pool,
    /// 1/7 Moon Lord Mask, 1/10 Meowmere Minecart, 1/10 Moon Lord Trophy.
    /// </summary>
    private void SpawnMoonLordDrops(Main main)
    {
        // RegisterBossTrophies is unconditional; the listed NotExpert (ByCondition) drops
        // move into MoonLordBossBag 3332 in Expert/Master/Legendary.
        if (GD.Randi() % 10 == 0) SpawnItemDrop("MoonLordTrophy", 1, "MoonLord");
        if (GD.Randi() % 2 == 0) SpawnItemDrop("PlatinumCoin", GD.RandRange(1, 2), "MoonLord");
        if (BossCatalog.IsExpertOrHigher(main.WorldDifficulty)) return;
        SpawnItemDrop("LunarOre", GD.RandRange(70, 90), "MoonLord");
        SpawnItemDrop("PortalGun", 1, "MoonLord");
        var pool = new List<string>(BossCatalog.MoonLordWeaponPool);
        for (int i = 0; i < 2; i++)
        {
            int pick = GD.RandRange(0, pool.Count - 1);
            string weapon = pool[pick];
            pool.RemoveAt(pick);
            SpawnItemDrop(weapon, 1, "MoonLord");
        }
        if (GD.Randi() % 7 == 0) SpawnItemDrop("BossMaskMoonlord", 1, "MoonLord");
        if (GD.Randi() % 10 == 0) SpawnItemDrop("MeowmereMinecart", 1, "MoonLord");
    }

    private void SpawnBonusItem(string itemId, int amount) => SpawnItemDrop(itemId, amount, "Bonus");

    private void SpawnItemDrop(string itemId, int amount, string source)
    {
        if (DroppedItemScene == null || string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return;
        var item = DroppedItemScene.Instantiate<DroppedItem>();
        item.ItemId = itemId;
        item.Amount = amount;
        item.Target = Player;
        var parent = DropParent ?? GetParent();
        item.Position = parent is Node3D p3d ? p3d.ToLocal(GlobalPosition) : GlobalPosition;
        parent.AddChild(item);
        (GetTree()?.CurrentScene as Main)?.Network?.TrackHostDrop(item);
        GD.Print($"[Boss] {source} drop {amount}x {itemId}");
    }
}
