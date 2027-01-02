using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Solar Eclipse Mothron family (vanilla NPC 477 Mothron AI_088, 478 Mothron Egg AI_089
/// and 479 Baby Mothron AI_090):
/// - Mothron hovers above the player, chooses between a diving charge, a swooping dash
///   pass and laying an egg (max 7 eggs/hatchlings alive), and flies away/despawns when
///   the eclipse ends.
/// - Mothron Eggs rest on the ground, hatch after 900 ticks (600 in Expert/Master) with
///   hits shortening the timer, and bounce near the end.
/// - Baby Mothrons hover/charge-dash at the player and escape upward when the eclipse ends.
/// Stats, sprites/frame counts, sounds and loot follow vanilla NPC.SetDefaults /
/// Main.npcFrameCount / ItemDropDatabase; movement speeds are mapped at 1 px/tick = 1.875 m/s.
/// </summary>
public partial class MothronEnemy : Entity
{
    public readonly record struct MothronInfo(
        int NpcId,
        string NameKey,
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        float KnockbackResistance,
        bool Flying,
        float PixelSize,
        float BottomOffset,
        float WidthPx,
        float HeightPx);

    public static readonly Dictionary<int, MothronInfo> Info = new()
    {
        // NPC 477 Mothron: 80x50, 6000 HP / 30 DEF / 80 DMG, 6 frames, NPC_Hit_44/NPC_Killed_46.
        [477] = new(477, "Mothron", "NPC_477", 6, 6000, 30, 80, 0.20f, true, 0.016f, -0.95f, 80f, 50f),
        // NPC 478 Mothron Egg: 34x34, 200 HP / 30 DEF / 0 DMG, 1 frame, AI_089.
        [478] = new(478, "MothronEgg", "NPC_478", 1, 200, 30, 0, 0.30f, false, 0.045f, -0.55f, 34f, 34f),
        // NPC 479 Baby Mothron: 46x30, 700 HP / 14 DEF / 50 DMG, 3 frames, AI_090.
        [479] = new(479, "MothronSpawn", "NPC_479", 3, 700, 14, 50, 0.70f, true, 0.038f, -0.65f, 46f, 30f),
    };

    private const float PxWorld = 0.03125f;          // 16 px = 1 tile = 0.5 world units.
    private const float PxTickToSpeed = PxWorld * 60f; // 1 px/tick = 1.875 world units/s.
    private const int MaxMothronYoung = 7;

    public int NpcId { get; set; }
    public MothronInfo Data { get; private set; }
    public int AttackDamage { get; private set; }

    // Test/showcase telemetry.
    public int RawStateCode => _state;
    public string StateName => _state switch
    {
        -1 => "Despawn",
        0 => "Hover",
        1 => "Chase",
        2 => "Charge",
        3 => "Swoop",
        31 => "SwoopPrep",
        32 => "SwoopDash",
        4 => "EggSearch",
        41 => "EggApproach",
        42 => "LayEgg",
        21 => "ChargeDash",
        _ => "Unknown",
    };
    public string LastAttackName { get; private set; } = string.Empty;
    public int EggsLaidCount { get; private set; }
    public int ChargeCount { get; private set; }
    public int SwoopDashCount { get; private set; }
    public float HatchTimerTicks => _hatchTimerTicks;
    public bool IsEscaping => _isEscaping;
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int HatchCount { get; private set; }
    public bool IgnoreEclipseDespawnForTest { get; set; }

    private int _state;
    private float _stateTicks;
    private float _stateAux;
    private float _chargeAux;
    private float _swoopAux;
    private float _diveAux;
    private Vector3 _diveDirection = Vector3.Forward;
    private float _hatchTimerTicks;
    private bool _eggSpawnedAtSpot;
    private bool _isEscaping;
    private bool _seedInitialized;
    private float _attackTimerTicks;
    private Node3D? _target;
    private float _retargetTimer;
    private float _animClock;
    private Vector3 _eggGroundWorld;
    private Vector3 _eggHoverWorld;
    private bool _hasEggSpot;
    private float _contactBase;
    private float _bobSeed;
    private enemies.EnemyModel3D? _model3d;

    private static bool IsExpertOrMaster(Main? main) =>
        main?.WorldDifficulty is "Expert" or "Master" or "Legendary";

    public static MothronEnemy? Spawn(Main? main, int npcId, Vector3 worldPos, Vector3? velocity = null)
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
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = data.Damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(data.Damage * damageMult));
        var enemy = new MothronEnemy
        {
            Name = $"MothronEnemy_{npcId}",
            TypeId = data.NameKey,
            SkipRegistryDefaults = true,
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = npcId == 477 ? 4.4f : npcId == 479 ? 3.6f : 1.5f,
            ContactDamage = damage,
            AttackDamage = damage,
            AggroRange = 120f,
            IsFlying = data.Flying,
        };
        enemy._contactBase = damage;
        if (npcId == 477)
            enemy._state = main.WorldEvents?.IsSolarEclipse == true ? 0 : -1;
        if (velocity.HasValue)
            enemy.Velocity = velocity.Value;
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = data.KnockbackResistance,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = npcId == 477 ? 1.05f : npcId == 478 ? 0.55f : 0.65f,
                Height = npcId == 477 ? 2.1f : npcId == 478 ? 1.1f : 1.2f,
            },
        });
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            SheetColumns = 1,
            SheetRows = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = data.Frames > 1 ? data.Frames : 0,
            AnimationFps = 10f,
            PixelWorldSize = data.PixelSize,
            BottomOffsetY = data.BottomOffset,
            AlwaysAnimate = data.Frames > 1,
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
        if (data.Flying)
            enemy.CollisionMask = 0;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("enemy");
        AddToGroup("eclipse_enemy");
        AddToGroup("mothron_enemy");
        if (NpcId is 478 or 479)
            AddToGroup("mothron_young");
        _bobSeed = (float)GD.RandRange(0.0, Mathf.Tau);
        _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
    }

    private static string HitSoundForNpc(int npcId) => npcId == 477 ? "NPC_Hit_44" : "NPC_Hit_1";

    private static string DeathSoundForNpc(int npcId) => npcId == 477 ? "NPC_Killed_46" : "NPC_Killed_1";

    private void PlayEnemySound(string sound)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, GlobalPosition)) return;
        SoundManager.Play(sound, 0f, 0.04f);
    }

    private void SpawnDust(int count, Color? color = null, float speed = 1.8f, float scale = 0.10f)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, count,
            color ?? new Color(0.96f, 0.34f, 0.58f), speed, 0.8f, 0.42f, scale, "mothron_dust");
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

    private bool IsEclipseActive()
    {
        if (IgnoreEclipseDespawnForTest) return true;
        var main = GetTree()?.CurrentScene as Main;
        return main?.WorldEvents?.IsSolarEclipse == true;
    }

    private int CountMothronYoung()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("mothron_young"))
            if (node is MothronEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() && enemy != this)
                count++;
        return count;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _animClock += dt;
        _retargetTimer -= dt;
        if (_retargetTimer <= 0f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 0.5f;
            RefreshTarget();
        }
        if (NpcId == 478)
        {
            TickEgg(dt);
            _model3d?.Update(dt);
            return;
        }
        if (_target == null) return;
        if (NpcId == 479)
        {
            TickMothronSpawn(dt);
            _model3d?.Update(dt);
            return;
        }
        TickMothron(dt);
        _model3d?.Update(dt);
    }

    // ── NPC 478 Mothron Egg (AI_089) ─────────────────────────────────
    private void TickEgg(float dt)
    {
        if (!_seedInitialized)
        {
            _seedInitialized = true;
            _hatchTimerTicks = 0f;
        }
        if (dt <= 0f) return;
        _ai089TickAccumulator += dt * 60f;
        int steps = (int)_ai089TickAccumulator;
        if (steps <= 0) return;
        _ai089TickAccumulator -= steps;
        if (steps > 8) steps = 8;

        int threshold = IsExpertOrMaster(GetTree()?.CurrentScene as Main)
            ? MothronEggHatchTicksExpert
            : MothronEggHatchTicksClassic;
        bool grounded = IsOnFloor();
        var state = new MothronEggAi089State
        {
            Ai0 = _hatchTimerTicks,
            VelocityXPx = Velocity.X / MothronEggPixelToSpeed,
            VelocityYScreenPx = -Velocity.Y / MothronEggPixelToSpeed,
            Rotation = _eggRotationRadians,
        };
        bool jittered = false;
        for (int i = 0; i < steps; i++)
        {
            bool groundedNow = IsOnFloor();
            var ctx = new MothronEggAi089Context
            {
                Grounded = groundedNow,
                HatchTicksThreshold = threshold,
                JustHitReductionTicks = 0f,
                JitterRollP10To119 = GD.RandRange(-10, 119),
                JitterRandomY20To40 = GD.RandRange(20, 40),
                JitterRandomXNeg20To20 = GD.RandRange(-20, 20),
            };
            state = StepMothronEggAi089State(state, ctx);
            if (state.JitteredThisTick) jittered = true;
            if (state.Finished) break;
        }
        _hatchTimerTicks = state.Ai0;
        _eggRotationRadians = state.Rotation;
        Velocity = new Vector3(
            state.VelocityXPx * MothronEggPixelToSpeed,
            -state.VelocityYScreenPx * MothronEggPixelToSpeed,
            Velocity.Z * (grounded ? 0.9f : 0.99f));
        if (jittered)
            SpawnDust(2, null, 1.2f, 0.07f);
        if (state.Finished)
        {
            HatchIntoMothronSpawn();
            return;
        }
        if (!grounded)
            Velocity += GetGravity() * dt;
        MoveAndSlide();
    }

    private void HatchIntoMothronSpawn()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main != null)
        {
            var spawned = Spawn(main, 479, GlobalPosition, Velocity);
            if (spawned?.Health != null && Health != null && Health.MaxHealth > 0)
            {
                float ratio = Health.CurrentHealth / (float)Health.MaxHealth;
                spawned.Health.CurrentHealth = Mathf.Clamp(
                    Mathf.RoundToInt(ratio * spawned.Health.MaxHealth), 1, spawned.Health.MaxHealth);
            }
            HatchCount++;
        }
        QueueFree();
    }

    // ── NPC 479 Baby Mothron (AI_090) ────────────────────────────────
    private void TickMothronSpawn(float dt)
    {
        EnsureAi090State();
        if (_state != _ai090State.Ai0)
            _ai090State.Ai0 = _state;
        if (dt <= 0f) return;
        _ai090TickAccumulator += dt * 60f;
        int steps = (int)_ai090TickAccumulator;
        if (steps <= 0) return;
        _ai090TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool eclipse = IsEclipseActive() || IgnoreEclipseDespawnForTest;

        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            _ai090State.Ai0 = _state;
            _ai090State.Escaping = _isEscaping || _ai090State.Escaping;
            _ai090State.VelocityPx = Velocity / PxTickToSpeed;
            Vector3 siblingPush = ComputeSpawnSiblingPushPx();
            Vector3 targetCenter = _target!.GlobalPosition + Vector3.Up * 0.85f;
            Vector3 targetDeltaPx = (targetCenter - GlobalPosition) / PxWorld;
            var ctx = new MothronSpawnAi090Context
            {
                TargetDeltaPx = targetDeltaPx,
                SiblingPushPx = siblingPush,
                EclipseActive = eclipse,
                BodySolid = MothronBodySolid(),
            };
            _ai090State = StepMothronSpawnAi090State(_ai090State, ctx);
            if (_ai090State.SpawnDashedThisTick)
            {
                SwoopDashCount++;
                LastAttackName = "ChargeDash";
            }
            _state = _ai090State.Ai0;
            _isEscaping = _ai090State.Escaping;
            _stateTicks = _ai090State.Escaping
                ? _ai090State.EscapingTicks
                : _ai090State.Ai1;
            _stateAux = _ai090State.Escaping
                ? _ai090State.Ai1
                : _ai090State.Ai0 == 1
                    ? _ai090State.Ai2
                    : _ai090State.Ai1;
            if (_ai090State.NoTileCollide)
                CollisionMask = 0;
            Velocity = _ai090State.VelocityPx * PxTickToSpeed;
            GlobalPosition += _ai090State.VelocityPx * PxWorld;
            if (_isEscaping &&
                (_ai090State.EscapingTicks >= 120f ||
                 (_target != null &&
                  GlobalPosition.DistanceTo(_target.GlobalPosition) > 45f)))
            {
                QueueFree();
                return;
            }
        }
    }

    // ── NPC 477 Mothron (AI_088) ────────────────────────────────────
    private void EnterState(int state)
    {
        _state = state;
        _stateTicks = 0f;
        _stateAux = 0f;
        if (state == 2)
            _chargeAux = 0f;
        if (state == 3)
            _swoopAux = 0f;
        if (state == 32)
            _diveAux = 0f;
        if (state == 4)
        {
            _hasEggSpot = false;
            _eggSpawnedAtSpot = false;
        }
        if (NpcId == 477)
        {
            ContactDamage = state switch
            {
                2 => Math.Max(1, (int)Math.Round(_contactBase * 0.5f)),
                32 => Math.Max(1, (int)Math.Round(_contactBase * 1.3f)),
                _ => Mathf.RoundToInt(_contactBase),
            };
        }
        if (NpcId == 479)
            InitializeAi090State(state);
    }

    public void ForceMothronAttackForTest(string kind)
    {
        if (NpcId == 479)
        {
            if (kind == "Charge")
            {
                IgnoreEclipseDespawnForTest = true;
                EnterState(2);
                _stateAux = 9f;
                _ai090State.Ai1 = 9f;
                ChargeCount++;
                LastAttackName = "Charge";
            }
            else if (kind == "Hover")
            {
                IgnoreEclipseDespawnForTest = true;
                EnterState(0);
            }
            return;
        }
        if (NpcId != 477) return;
        IgnoreEclipseDespawnForTest = true;
        switch (kind)
        {
            case "Charge":
                EnterState(2);
                ChargeCount++;
                LastAttackName = "Charge";
                break;
            case "Swoop":
                EnterState(3);
                LastAttackName = "Swoop";
                break;
            case "LayEgg":
                EnterState(4);
                LastAttackName = "LayEgg";
                break;
            case "Far":
                EnterState(1);
                break;
            case "Despawn":
                EnterState(-1);
                _isEscaping = true;
                break;
            default:
                EnterState(0);
                break;
        }
    }

    private void TickMothron(float dt)
    {
        float ticks = dt * 60f;
        if (!IsEclipseActive() && _state != -1)
        {
            EnterState(-1);
            _isEscaping = true;
            CollisionMask = 0;
        }
        Vector3 targetCenter = _target!.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();
        switch (_state)
        {
            case -1:
                {
                    // Vanilla state -1: noTileCollide/dontTakeDamage, drift upward and disappear.
                    Vector3 upward = new(0f, ResolveMothronAi088DespawnUpWorld(), 0f);
                    Velocity = (Velocity * 9f + upward) / 10f;
                    _stateTicks += ticks;
                    GlobalPosition += Velocity * dt;
                    if (_stateTicks >= 150f ||
                        (!IgnoreEclipseDespawnForTest && _target != null &&
                         GlobalPosition.DistanceTo(_target.GlobalPosition) > 40f))
                        QueueFree();
                    break;
                }
            case 0:
                {
                    Vector3 destination = targetCenter + Vector3.Up * (200f * PxWorld);
                    Vector3 delta = destination - GlobalPosition;
                    if (delta.Length() > 800f * PxWorld)
                    {
                        EnterState(1);
                        break;
                    }
                    if (delta.Length() > 80f * PxWorld)
                    {
                        Vector3 desired = delta.Normalized() * 6f * PxTickToSpeed;
                        Velocity = Velocity.Lerp(desired, 1f - Mathf.Pow(1f - 1f / 30f, ticks));
                    }
                    else if (Velocity.Length() > 2f * PxTickToSpeed)
                    {
                        Velocity *= Mathf.Pow(0.95f, ticks);
                    }
                    else if (Velocity.Length() < PxTickToSpeed)
                    {
                        Velocity *= Mathf.Pow(1.05f, ticks);
                    }
                    _attackTimerTicks += ticks;
                    if (_attackTimerTicks >= 180f)
                    {
                        _attackTimerTicks = 0f;
                        ChooseNextAttack(dist);
                    }
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 1:
                {
                    if (dist < 300f * PxWorld)
                    {
                        EnterState(0);
                        break;
                    }
                    float speedPx = 7f + (dist / PxWorld) / 100f;
                    Vector3 desired = to.Normalized() * speedPx * PxTickToSpeed;
                    Velocity = Velocity.Lerp(desired, 1f - Mathf.Pow(1f - 1f / 25f, ticks));
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 2:
                {
                    Vector3 aim = ResolveMothronAi088ChargeAim(to, PxWorld);
                    float distPx = aim.Length() / PxWorld;
                    _chargeAux += ticks * (IsExpertOrMaster(GetTree()?.CurrentScene as Main) ? 1f / 45f + 1f / 60f : 1f / 45f);
                    float speedPx = 4f + _chargeAux + distPx / 120f;
                    Vector3 desired = aim.LengthSquared() > 0.0001f ? aim.Normalized() * speedPx * PxTickToSpeed : Velocity;
                    Velocity = Velocity.Lerp(desired, 1f - Mathf.Pow(1f - 1f / 20f, ticks));
                    _stateTicks += ticks;
                    if (_stateTicks > 240f)
                        EnterState(0);
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 3:
                {
                    Vector3 destination = ResolveMothronAi088SwoopDestination(
                        targetCenter, GlobalPosition, PxWorld);
                    Vector3 delta = destination - GlobalPosition;
                    if (Mathf.Abs(GlobalPosition.X - targetCenter.X) > 350f * PxWorld &&
                        Mathf.Abs(GlobalPosition.Y - targetCenter.Y) < 20f * PxWorld)
                    {
                        EnterState(31);
                        break;
                    }
                    _swoopAux += ticks / 30f;
                    float speedPx = 8f + _swoopAux;
                    Vector3 desired = delta.LengthSquared() > 0.0001f
                        ? delta.Normalized() * speedPx * PxTickToSpeed
                        : Velocity;
                    Velocity = Velocity.Lerp(desired, 1f - Mathf.Pow(1f - 1f / 4f, ticks));
                    _stateTicks += ticks;
                    if (_stateTicks > 210f)
                        EnterState(31);
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 31:
                {
                    Vector3 destination = ResolveMothronAi088SwoopDestination(
                        targetCenter, GlobalPosition, PxWorld);
                    Vector3 delta = destination - GlobalPosition;
                    Vector3 desired = delta.LengthSquared() > 0.0001f
                        ? delta.Normalized() * 16f * PxTickToSpeed
                        : Velocity;
                    Velocity = Velocity.Lerp(desired, 1f - Mathf.Pow(1f - 1f / 8f, ticks));
                    _stateTicks += ticks;
                    if (_stateTicks > 10f)
                    {
                        _diveDirection = delta.LengthSquared() > 0.0001f
                            ? delta.Normalized()
                            : (to.LengthSquared() > 0.0001f ? to.Normalized() : Vector3.Forward);
                        Velocity = _diveDirection * 16f * PxTickToSpeed;
                        EnterState(32);
                        SwoopDashCount++;
                        LastAttackName = "SwoopDash";
                    }
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 32:
                {
                    _diveAux += ticks / 30f;
                    Velocity = _diveDirection * (16f + _diveAux) * PxTickToSpeed;
                    _stateTicks += ticks;
                    Vector3 flatFromPlayer = GlobalPosition - targetCenter;
                    flatFromPlayer.Y = 0f;
                    float passed = flatFromPlayer.Dot(_diveDirection);
                    if (passed > 260f * PxWorld || _stateTicks > 240f)
                        EnterState(GlobalPosition.DistanceTo(targetCenter) > 800f * PxWorld ? 1 : 0);
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 4:
                {
                    Velocity *= Mathf.Pow(0.9f, ticks);
                    if (!TryFindEggSpot(targetCenter, out _eggGroundWorld, out _eggHoverWorld))
                    {
                        if (dist > 800f * PxWorld) EnterState(1);
                        else EnterState(0);
                        break;
                    }
                    _hasEggSpot = true;
                    EnterState(41);
                    LastAttackName = "LayEgg";
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 41:
                {
                    Vector3 delta = _eggHoverWorld - GlobalPosition;
                    float hoverDist = delta.Length();
                    Velocity = StepMothronAi088EggApproachVelocity(
                        Velocity, delta, PxWorld);
                    _stateTicks += ticks;
                    if (hoverDist < 10f * PxWorld || _stateTicks > 360f)
                    {
                        if (hoverDist < 10f * PxWorld)
                            EnterState(42);
                        else
                            EnterState(0);
                    }
                    GlobalPosition += Velocity * dt;
                    break;
                }
            case 42:
                {
                    Vector3 eggDelta = _eggGroundWorld - GlobalPosition;
                    float eggDist = eggDelta.Length();
                    Velocity = StepMothronAi088EggLayVelocity(
                        Velocity, eggDelta, PxWorld);
                    if (eggDist < 4f * PxWorld)
                        _stateTicks += ticks;
                    int layThreshold = ResolveMothronAi088EggLayTicks(
                        IsExpertOrMaster(GetTree()?.CurrentScene as Main));
                    if (!_eggSpawnedAtSpot && _stateTicks >= layThreshold)
                    {
                        _eggSpawnedAtSpot = true;
                        var main = GetTree()?.CurrentScene as Main;
                        if (main != null)
                        {
                            var egg = Spawn(main, 478, _eggGroundWorld);
                            if (egg != null)
                            {
                                EggsLaidCount++;
                                SpawnDust(4, null, 1.5f, 0.09f);
                            }
                        }
                    }
                    if (_stateTicks >= layThreshold * 2)
                    {
                        if (CountMothronYoung() < MaxMothronYoung && GD.RandRange(0, 2) != 0)
                            EnterState(4);
                        else if (dist > 800f * PxWorld)
                            EnterState(1);
                        else
                            EnterState(0);
                    }
                    GlobalPosition += Velocity * dt;
                    break;
                }
            default:
                EnterState(0);
                break;
        }
    }

    private void ChooseNextAttack(float dist)
    {
        int roll = GD.RandRange(0, 2);
        int eggCount = CountMothronYoung();
        bool canReach = dist > 1.5f;
        if (roll == 0 && canReach)
        {
            EnterState(2);
            ChargeCount++;
            LastAttackName = "Charge";
        }
        else if (roll == 1)
        {
            EnterState(3);
            LastAttackName = "Swoop";
        }
        else if (roll == 2 && eggCount < MaxMothronYoung)
        {
            EnterState(4);
            LastAttackName = "LayEgg";
        }
        else if (canReach)
        {
            EnterState(2);
            ChargeCount++;
            LastAttackName = "Charge";
        }
        else
        {
            EnterState(3);
            LastAttackName = "Swoop";
        }
    }

    private bool TryFindEggSpot(Vector3 playerWorldCenter, out Vector3 groundWorld, out Vector3 hoverWorld)
    {
        groundWorld = default;
        hoverWorld = default;
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        var terrain = main.Terrain;
        Vector3 localPlayer = terrain.ToLocal(playerWorldCenter);
        int px = Mathf.FloorToInt(localPlayer.X);
        int pz = Mathf.FloorToInt(localPlayer.Z);
        for (int attempt = 0; attempt < 80; attempt++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            float radiusBlocks = (float)GD.RandRange(6.0, 24.0);
            int lx = px + Mathf.RoundToInt(Mathf.Cos(angle) * radiusBlocks);
            int lz = pz + Mathf.RoundToInt(Mathf.Sin(angle) * radiusBlocks);
            int surface = BiomeDetector.GetPlayableSurfaceHeight(lx, lz);
            Vector3 groundTop = terrain.ToGlobal(new Vector3(lx + 0.5f, surface + 1f, lz + 0.5f));
            Vector3 flat = groundTop - playerWorldCenter;
            flat.Y = 0f;
            if (flat.Length() > 18f) continue;
            if (main.FluidSystem != null)
            {
                var fluid = main.FluidSystem.GetFluidAt(groundTop + Vector3.Up * 0.5f);
                if (fluid is FluidType.Lava or FluidType.Honey) continue;
            }
            groundWorld = groundTop + Vector3.Up * 0.62f;
            hoverWorld = groundTop + Vector3.Up * 2.3f;
            return true;
        }
        // Fallback directly under the player if terrain sampling fails (e.g. test arena).
        groundWorld = playerWorldCenter - Vector3.Up * 1.2f;
        hoverWorld = groundWorld + Vector3.Up * 1.7f;
        return true;
    }

    public void SetHatchTimerForTest(float ticks)
    {
        _hatchTimerTicks = Mathf.Max(0f, ticks);
        _seedInitialized = true;
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlayEnemySound(HitSoundForNpc(NpcId));
        HurtSoundCount++;
        if (NpcId == 477)
        {
            // Vanilla AI_088 state 0 justHit: ai[1] += Main.rand.Next(10, 30).
            _attackTimerTicks += GD.RandRange(10, 29);
        }
        if (NpcId == 478)
        {
            // Vanilla AI_089 justHit: hatch counter loses 10..20 ticks twice in non-expert.
            var main = GetTree()?.CurrentScene as Main;
            int reduction = GD.RandRange(10, 20) * (IsExpertOrMaster(main) ? 1 : 2);
            _hatchTimerTicks = Mathf.Max(0f, _hatchTimerTicks - reduction);
        }
        if (NpcId != 478)
            SpawnDust(2, null, 1.2f, 0.08f);
        else
            SpawnDust(2, new Color(0.98f, 0.55f, 0.72f), 1.0f, 0.07f);
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        PlayEnemySound(DeathSoundForNpc(NpcId));
        DeathSoundCount++;
        SpawnDust(50, null, 2.2f, 0.12f);
        base.OnDeath();
    }
}
