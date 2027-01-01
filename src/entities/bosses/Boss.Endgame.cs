using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

// Vanilla 1.4.6.2 endgame boss AI refinements (NPC.cs aiStyle 69 / 84 / 94 / 77-81):
// Duke Fishron three-phase timing/counter parity, Lunatic Cultist natural attack cycle
// with true/false clone ritual and Phantasm Dragon, Celestial Pillar shields/enemy
// spawning, plus shared helpers used by the Moon Lord and Empress refinements.
// Timings are 60 ticks per second; 2D pixel distances are mapped to readable 3D meters.
public partial class Boss
{
    private const float EndgameTicksPerSecond = 60f;

    // ===== Duke Fishron (NPC 370, vanilla AI_069) =====
    private int _dukeBubblesThisState;
    private float _dukeVortexSign = 1f;
    private int _dukeDashDurationTicks = 30;

    public float DukeStateElapsedSeconds => _dukeStateTimer;
    public int DukeStateTicksElapsed => Mathf.FloorToInt(_dukeStateTimer * EndgameTicksPerSecond + 0.0001f);
    public int DukeDashDurationTicks => _dukeDashDurationTicks;

    private bool DukeExpertModeNow() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private float DukeHealthFraction()
    {
        if (Health == null || Health.MaxHealth <= 0) return 1f;
        return Health.CurrentHealth / (float)Health.MaxHealth;
    }

    private int DukeCurrentHoverDurationTicks()
    {
        bool expert = DukeExpertModeNow();
        int duration = expert ? 40 : 60;
        if (_dukeState == 10)
            duration = 30;
        else if (_dukeState == 5)
        {
            // Vanilla AI_069: flag5 = ai[3] < 6 once in phase 2 (num2 = 3, * 2).
            if (_dukeAttackCounter < 6)
                duration = expert ? 40 : 20;
        }
        else if (_dukeState == 0 && _dukeAttackCounter < 10)
            duration = 30;
        return duration;
    }

    private void MoveDukeTowardEndgame(Vector3 target, float speed, float accel, float dt)
    {
        Vector3 to = target - GlobalPosition;
        Vector3 desired = to.LengthSquared() > 0.0001f
            ? to.Normalized() * Mathf.Min(speed, to.Length() * 2.5f)
            : Vector3.Zero;
        _dukeVelocity = _dukeVelocity.Lerp(desired, 1f - Mathf.Exp(-Mathf.Max(0.1f, accel * 9f) * dt));
        GlobalPosition += _dukeVelocity * dt;
        Velocity = Vector3.Zero;
    }

    private void EnterDukeEndgameState(int state, string attackName = "")
    {
        _dukeState = state;
        _dukeStateTimer = 1f / EndgameTicksPerSecond;
        _dukeBubblesThisState = 0;
        _dukeHazardFired = false;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastDukeAttack = attackName;
            DukeAttackCount++;
        }
        if (state is 0 or 5 or 10)
            RefreshDukeHoverSide();
    }

    private void StartDukeEndgameDash(int nextState)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool expert = DukeExpertModeNow();
        bool phase2Context = _dukeState > 4;
        bool flag5 = phase2Context ? _dukeAttackCounter < 6 : _dukeAttackCounter < 10;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 dir = Player.GlobalPosition + Vector3.Up * 0.8f - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();

        float speed;
        int durationTicks;
        switch (nextState)
        {
            case 11:
                speed = 27f;
                durationTicks = 25;
                break;
            case 6:
                // Classic: 16 / 30. Expert: 21 px/tick & 27 ticks while ai[3] < 6,
                // otherwise base 17 px/tick with 28 ticks.
                speed = expert ? (flag5 ? 21f : 17f) : 16f;
                durationTicks = flag5 ? (expert ? 27 : 30) : (expert ? 28 : 30);
                break;
            default:
                speed = expert ? 17f : 16f;
                durationTicks = expert ? 28 : 30;
                break;
        }
        _dukeDashDurationTicks = durationTicks;
        _dukeVelocity = dir * speed;
        EnterDukeEndgameState(nextState, "Dash");
        _dukeStateTimer = 1f / EndgameTicksPerSecond;
    }

    private void SpawnDukeBubbleEndgame()
    {
        if (Player == null || MainScene?.SpawnManager == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 dir = Player.GlobalPosition + Vector3.Up * 0.8f - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        Vector3 velocity = (dir + new Vector3(
            (GD.Randf() - 0.5f) * 0.16f,
            (GD.Randf() - 0.5f) * 0.1f,
            (GD.Randf() - 0.5f) * 0.16f)).Normalized() * 7.5f;
        // Vanilla NPC 371 Detonating Bubble: 100 Classic contact damage, 2-frame sprite.
        var bubble = SpawnDukeHazard(origin, velocity, new Color(0.25f, 0.85f, 0.95f), 100, 0.5f, 4f,
            "NPC_371", 2, 0.035f, 10f);
        if (bubble != null) DukeBubblesSpawned++;
    }

    private void SpawnDukeVortexBubbleEndgame()
    {
        if (MainScene?.SpawnManager == null || Player == null) return;
        Vector3 forward = _dukeVelocity.LengthSquared() > 0.01f ? _dukeVelocity.Normalized() : Vector3.Forward;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.3f + forward * 1.25f;
        Vector3 tangent = forward.Rotated(Vector3.Up, Mathf.Pi * 0.5f * _dukeVortexSign);
        Vector3 velocity = (tangent * 6f + Vector3.Up * 0.35f).Normalized() * 6f;
        var bubble = SpawnDukeHazard(origin, velocity, new Color(0.25f, 0.85f, 0.95f), 100, 0.45f, 4f,
            "NPC_371", 2, 0.035f, 10f);
        if (bubble != null) DukeBubblesSpawned++;
    }

    private void FinishDukeEndgameHover()
    {
        bool expert = DukeExpertModeNow();
        float hp = DukeHealthFraction();
        bool flag = hp <= 0.5f;
        bool flag2 = expert && hp <= 0.15f;
        if (_dukeState == 0)
        {
            if (flag)
            {
                _dukePhase2Started = true;
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(4, "PhaseTransition");
                SoundManager.PlayBossRoar();
            }
            else if (_dukeAttackCounter < 10)
            {
                StartDukeEndgameDash(1);
            }
            else if (_dukeAttackCounter == 10)
            {
                _dukeAttackCounter = 1;
                EnterDukeEndgameState(2, "BubbleSpit");
            }
            else
            {
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(3, "Sharknado");
            }
        }
        else if (_dukeState == 5)
        {
            if (flag2)
            {
                _dukeFinalStarted = true;
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(9, "FinalEnrage");
                SoundManager.PlayBossRoar();
            }
            else if (_dukeAttackCounter < 6)
            {
                StartDukeEndgameDash(6);
            }
            else if (_dukeAttackCounter == 6)
            {
                _dukeAttackCounter = 1;
                EnterDukeEndgameState(7, "BubbleVortex");
            }
            else
            {
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(8, "Cthulhunado");
            }
        }
        else if (_dukeState == 10)
        {
            int slot = ((_dukeAttackCounter % 9) + 9) % 9;
            if (slot is 1 or 4 or 8)
                EnterDukeEndgameState(12, "Teleport");
            else
                StartDukeEndgameDash(11);
        }
    }

    private void TickDukeEndgame(float dt)
    {
        if (!_dukeStatsCaptured) CaptureDukeBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool expert = DukeExpertModeNow();
        _dukeStateTimer += dt;
        float tickF = _dukeStateTimer * EndgameTicksPerSecond;
        int ticks = Mathf.FloorToInt(tickF + 0.0001f);

        switch (_dukeState)
        {
            case 0:
            case 5:
            case 10:
                {
                    float hoverSpeed;
                    float hoverAccel;
                    if (_dukeState == 10)
                    {
                        hoverSpeed = 12f;
                        hoverAccel = 0.7f;
                    }
                    else if (_dukeState == 5)
                    {
                        bool shortHover = _dukeAttackCounter < 6;
                        hoverSpeed = expert ? (shortHover ? 10f : 8.5f) : (shortHover ? 8f : 7.5f);
                        hoverAccel = expert ? (shortHover ? 0.6f : 0.55f) : (shortHover ? 0.5f : 0.45f);
                    }
                    else
                    {
                        hoverSpeed = expert ? 8.5f : 7.5f;
                        hoverAccel = expert ? 0.55f : 0.45f;
                    }
                    MoveDukeTowardEndgame(DukeHoverTargetPoint(), hoverSpeed, hoverAccel, dt);
                    AnimateDukeSwim(dt);
                    if (ticks >= DukeCurrentHoverDurationTicks())
                        FinishDukeEndgameHover();
                    break;
                }
            case 1:
            case 6:
            case 11:
                {
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    MainSprite?.ShowFrame(ticks < 10 ? 6 : 7);
                    if (ticks >= _dukeDashDurationTicks)
                    {
                        if (_dukeState == 1)
                        {
                            _dukeAttackCounter += 2;
                            EnterDukeEndgameState(0);
                        }
                        else if (_dukeState == 6)
                        {
                            _dukeAttackCounter += 2;
                            EnterDukeEndgameState(5);
                        }
                        else
                        {
                            _dukeAttackCounter += 1;
                            EnterDukeEndgameState(10);
                        }
                    }
                    break;
                }
            case 2:
                {
                    MoveDukeTowardEndgame(DukeHoverTargetPoint(), 5f, 0.3f, dt);
                    int due = Mathf.Min(20, Mathf.FloorToInt(tickF / 4f) + 1);
                    while (_dukeBubblesThisState < due)
                    {
                        SpawnDukeBubbleEndgame();
                        _dukeBubblesThisState++;
                    }
                    MainSprite?.ShowFrame(ticks < 10 ? 6 : 7);
                    if (ticks >= 80)
                        EnterDukeEndgameState(0);
                    break;
                }
            case 3:
                {
                    _dukeVelocity *= Mathf.Pow(0.98f, dt * EndgameTicksPerSecond);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    if (!_dukeHazardFired && ticks >= 60)
                    {
                        _dukeHazardFired = true;
                        SpawnDukeSharknadoPair();
                        MainSprite?.ShowFrame(6);
                    }
                    else if (!_dukeHazardFired)
                    {
                        AnimateDukeSwim(dt);
                    }
                    if (ticks >= 90)
                        EnterDukeEndgameState(0);
                    break;
                }
            case 4:
            case 9:
                {
                    _dukeVelocity *= Mathf.Exp(-dt * 3f);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    AnimateDukeSwim(dt);
                    if (ticks >= 180)
                    {
                        if (_dukeState == 4)
                        {
                            _dukeAttackCounter = 0;
                            _dukePhase2Started = true;
                            EnterDukeEndgameState(5);
                        }
                        else
                        {
                            _dukeFinalStarted = true;
                            if (Phases.Length > 2 && CurrentPhaseIndex < 2)
                            {
                                CurrentPhaseIndex = 2;
                                OnPhaseChanged(2);
                                EmitSignal(SignalName.PhaseChanged, 2, Phases[2].Name);
                            }
                            _dukeAttackCounter = 0;
                            EnterDukeEndgameState(10);
                        }
                    }
                    break;
                }
            case 7:
                {
                    // Vanilla ai[0] == 7: spin velocity in a circle, emitting NPC 371 every
                    // 4 ticks while orbiting (30 bubbles across 120 ticks).
                    if (_dukeBubblesThisState == 0 && !_dukeHazardFired)
                    {
                        _dukeHazardFired = true;
                        Vector3 toPlayer = Player.GlobalPosition - GlobalPosition;
                        toPlayer.Y = 0f;
                        _dukeVortexSign = toPlayer.X >= 0f ? 1f : -1f;
                        _dukeVelocity = (toPlayer.LengthSquared() > 0.001f ? toPlayer.Normalized() : Vector3.Forward) * 20f;
                    }
                    float tickDelta = dt * EndgameTicksPerSecond;
                    float angle = (-Mathf.Pi / 30f) * _dukeVortexSign * tickDelta;
                    _dukeVelocity = _dukeVelocity.Rotated(Vector3.Up, angle);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    int due = Mathf.Min(30, Mathf.FloorToInt(tickF / 4f) + 1);
                    while (_dukeBubblesThisState < due)
                    {
                        SpawnDukeVortexBubbleEndgame();
                        _dukeBubblesThisState++;
                    }
                    MainSprite?.ShowFrame(ticks < 10 ? 6 : 7);
                    if (ticks >= 120)
                        EnterDukeEndgameState(5);
                    break;
                }
            case 8:
                {
                    _dukeVelocity *= Mathf.Pow(0.98f, dt * EndgameTicksPerSecond);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    if (!_dukeHazardFired && ticks >= 60)
                    {
                        _dukeHazardFired = true;
                        SpawnDukeCthulhunado();
                        MainSprite?.ShowFrame(6);
                    }
                    else if (!_dukeHazardFired)
                    {
                        AnimateDukeSwim(dt);
                    }
                    if (ticks >= 90)
                        EnterDukeEndgameState(5);
                    break;
                }
            case 12:
                {
                    _dukeVelocity *= Mathf.Exp(-dt * 5f);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    MainSprite?.ShowFrame(ticks < 15 ? 6 : 7);
                    if (!_dukeHazardFired && ticks >= 15)
                    {
                        _dukeHazardFired = true;
                        float side = Mathf.Sign(GlobalPosition.X - Player.GlobalPosition.X);
                        if (side == 0f) side = 1f;
                        GlobalPosition = Player.GlobalPosition + new Vector3(-side * 7f, 4f, 0f);
                        _dukeVelocity = Vector3.Zero;
                        RefreshDukeHoverSide();
                    }
                    if (ticks >= 30)
                    {
                        _dukeAttackCounter += 1;
                        if (_dukeAttackCounter >= 9)
                            _dukeAttackCounter = 0;
                        EnterDukeEndgameState(10);
                    }
                    break;
                }
            default:
                EnterDukeEndgameState(0);
                break;
        }

        // Vanilla AI_069 damage/defense modifiers: states 5..9 = 1.2x damage and 80%
        // defense; states 10..13 = 1.1x damage and zero defense; Expert multiplies the
        // AI damage by 1.2. States 4, 9 and 12 set dontTakeDamage (chaseable false).
        bool phase2Stats = _dukeState > 4 && _dukeState <= 9;
        bool finalStats = _dukeState > 9;
        float damageMult = finalStats ? 1.1f * (expert ? 1.2f : 1f)
            : phase2Stats ? 1.2f * (expert ? 1.2f : 1f)
            : 1f;
        if (Health != null)
            Health.Defense = finalStats ? 0 : phase2Stats ? Mathf.RoundToInt(_dukeBaseDefense * 0.8f) : _dukeBaseDefense;
        ContactDamage = Mathf.Max(1, Mathf.RoundToInt(_dukeBaseDamage * damageMult));
        DamageImmune = _dukeState is 4 or 9 or 12;
    }

    private void ForceDukeEndgameAttack(string kind)
    {
        if (TypeId != "DukeFishron" || IsDead) return;
        if (!_dukeStatsCaptured) CaptureDukeBaseStats();
        switch (kind)
        {
            case "Dash":
                _dukeState = _dukePhase2Started ? (_dukeFinalStarted ? 10 : 5) : 0;
                StartDukeEndgameDash(_dukePhase2Started ? (_dukeFinalStarted ? 11 : 6) : 1);
                break;
            case "BubbleSpit":
                _dukeAttackCounter = 1;
                EnterDukeEndgameState(2, "BubbleSpit");
                break;
            case "Sharknado":
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(3, "Sharknado");
                break;
            case "PhaseTransition":
                _dukePhase2Started = true;
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(4, "PhaseTransition");
                break;
            case "BubbleVortex":
                _dukeAttackCounter = 1;
                EnterDukeEndgameState(7, "BubbleVortex");
                break;
            case "Cthulhunado":
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(8, "Cthulhunado");
                break;
            case "FinalTransition":
                _dukeFinalStarted = true;
                _dukeAttackCounter = 0;
                EnterDukeEndgameState(9, "FinalEnrage");
                break;
            case "Teleport":
                EnterDukeEndgameState(12, "Teleport");
                break;
        }
    }

    // ===== Lunatic Cultist (NPC 439 / clones 440, vanilla AI_084) =====
    private bool _cultistEndgameInitialized;
    private int _cultistAiState;
    private float _cultistStateClockTicks;
    private float _cultistNextEventTick;
    private int _cultistAiCycleStep;
    private int _cultistBaseDefense;
    private int _cultistOrbitCount;
    private Vector3 _cultistOrbitStart;
    private Vector3 _cultistOrbitTarget;
    private float _cultistOrbitDurationTicks;
    private bool _cultistNaturalRitual;
    private bool _cultistRitualTick30Done;
    private bool _cultistNaturalDragonSpawned;
    private CultistRitualEffect? _cultistRitualEffect;
    private int _cultistNaturalRitualClonesCreated;
    private int _cultistNaturalRitualCompletions;
    private int _cultistNaturalRitualInterrupts;
    private int _cultistCloneHitInterrupts;
    private int _cultistNaturalClonesTotal;
    private int _cultistProjectileSpawns;
    private int _cultistIceMistVolleys;
    private int _cultistFireballVolleys;
    private int _cultistLightningOrbs;
    private int _cultistAncientLightSpawns;
    private int _cultistAncientDoomSpawns;
    private int _cultistCloneProjectileSpawns;
    private int _cultistAncientVisionSpawns;
    private int _cultistAttackExecutions;

    public int CultistAiState => _cultistAiState;
    public int CultistAiCycleStep => _cultistAiCycleStep;
    public int CultistAiTimerTicks => Mathf.FloorToInt(_cultistStateClockTicks + 0.0001f);
    public bool CultistNaturalRitualActive => _cultistNaturalRitual;
    public int CultistNaturalRitualTicks => Mathf.FloorToInt(_cultistStateClockTicks + 0.0001f);
    public int CultistNaturalRitualClonesCreated => _cultistNaturalRitualClonesCreated;
    public int CultistNaturalRitualCompletions => _cultistNaturalRitualCompletions;
    public int CultistNaturalRitualInterrupts => _cultistNaturalRitualInterrupts;
    public int CultistCloneHitInterrupts => _cultistCloneHitInterrupts;
    public int CultistNaturalClonesTotal => _cultistNaturalClonesTotal;
    public bool CultistNaturalDragonSpawned => _cultistNaturalDragonSpawned;
    public bool CultistRitualEffectActive =>
        _cultistRitualEffect != null && GodotObject.IsInstanceValid(_cultistRitualEffect) &&
        !_cultistRitualEffect.IsQueuedForDeletion();
    public float CultistRitualRingRadius { get; set; } = 5.0f;
    public int CultistOrbitCount => _cultistOrbitCount;
    public int CultistProjectileSpawns => _cultistProjectileSpawns;
    public int CultistIceMistVolleys => _cultistIceMistVolleys;
    public int CultistFireballVolleys => _cultistFireballVolleys;
    public int CultistLightningOrbs => _cultistLightningOrbs;
    public int CultistAncientLightSpawns => _cultistAncientLightSpawns;
    public int CultistAncientDoomSpawns => _cultistAncientDoomSpawns;
    public int CultistCloneProjectileSpawns => _cultistCloneProjectileSpawns;
    public int CultistAncientVisionSpawns => _cultistAncientVisionSpawns;
    public int CultistAttackExecutions => _cultistAttackExecutions;
    public int CultistNaturalClonesAlive
    {
        get
        {
            int count = 0;
            foreach (var clone in _cultistClones)
                if (clone != null && GodotObject.IsInstanceValid(clone) && !clone.IsQueuedForDeletion() &&
                    clone.NaturalClone)
                    count++;
            return count;
        }
    }

    private bool CultistExpertModeNow() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private bool CultistPhase2Now() =>
        Health != null && Health.MaxHealth > 0 && Health.CurrentHealth <= Health.MaxHealth / 2;

    private int ScaleCultistProjectileDamage(int classicNormal, int expertBase)
    {
        string difficulty = MainScene?.WorldDifficulty ?? "Classic";
        float raw;
        if (difficulty == "Journey")
            raw = classicNormal * 0.5f;
        else if (difficulty is "Master" or "Legendary")
            raw = expertBase * 3f;
        else if (difficulty == "Expert")
            raw = expertBase * 2f;
        else
            raw = classicNormal;
        return Mathf.Max(1, Mathf.RoundToInt(raw));
    }

    private void InitializeCultistEndgame()
    {
        if (_cultistEndgameInitialized) return;
        _cultistEndgameInitialized = true;
        // Vanilla Cultist (NPC 439) flies freely with no tile collision; zero the
        // CharacterBody mask so ritual teleports/generated flight are never displaced
        // by terrain or entity collision resolution.
        IsFlying = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        _cultistBaseDefense = Health?.Defense ?? 42;
        _cultistAiCycleStep = 0;
        EnterCultistIdleState();
    }

    private void EnterCultistIdleState()
    {
        _cultistAiState = 0;
        _cultistStateClockTicks = 0f;
        _cultistNextEventTick = 0f;
        _cultistNaturalRitual = false;
        DamageImmune = false;
        Velocity = Vector3.Zero;
    }

    private void EnterCultistCombatState(int state, string attackName)
    {
        _cultistAiState = state;
        _cultistStateClockTicks = 0f;
        _cultistNextEventTick = state switch
        {
            2 or 3 or 7 or 8 => 4f,
            4 => 20f,
            _ => 0f,
        };
        _cultistNaturalRitual = false;
        DamageImmune = false;
        Velocity = Vector3.Zero;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastCultistAttack = attackName;
            CultistAttackCount++;
            _cultistAttackExecutions++;
        }
    }

    private void AdvanceCultistCycle()
    {
        _cultistAiCycleStep++;
        if (_cultistAiCycleStep > 20)
            _cultistAiCycleStep = 0;
    }

    private int SelectCultistAction(bool phase2)
    {
        if (phase2)
        {
            int step = ((_cultistAiCycleStep % 14) + 14) % 14;
            return step switch
            {
                0 => 0,
                1 => 1,
                2 => 0,
                3 => 5,
                4 => 0,
                5 => 3,
                6 => 0,
                7 => 5,
                8 => 0,
                9 => 2,
                10 => 0,
                11 => 3,
                12 => 0,
                13 => 4,
                _ => 0,
            };
        }
        int p1Step = ((_cultistAiCycleStep % 12) + 12) % 12;
        return p1Step switch
        {
            0 => 0,
            1 => 1,
            2 => 0,
            3 => 2,
            4 => 0,
            5 => 3,
            6 => 0,
            7 => 1,
            8 => 0,
            9 => 2,
            10 => 0,
            11 => 4,
            _ => 0,
        };
    }

    private Vector3 CultistOrbitTargetPoint()
    {
        Vector3 playerPos = Player?.GlobalPosition ?? GlobalPosition;
        int n = _cultistAiCycleStep + _cultistOrbitCount;
        float side = Mathf.Sin(n * 0.9f + 0.6f) * 2.6f;
        float depth = Mathf.Cos(n * 0.7f + 0.3f) * 2.0f;
        return playerPos + new Vector3(side, 4.8f, depth);
    }

    private void StartCultistAction(int action)
    {
        switch (action)
        {
            case 0:
                StartCultistOrbit();
                break;
            case 1:
                EnterCultistCombatState(3, "Fireball");
                break;
            case 2:
                EnterCultistCombatState(2, "IceMist");
                break;
            case 3:
                EnterCultistCombatState(4, "Lightning");
                break;
            case 4:
                StartCultistNaturalRitual();
                break;
            case 5:
                EnterCultistCombatState(7, "AncientLight");
                break;
            default:
                EnterCultistCombatState(8, "AncientDoom");
                break;
        }
    }

    /// <summary>Test/showcase hook: directly begin one vanilla AI_084 action (1..6).</summary>
    public void ForceCultistActionForTest(int action)
    {
        if (TypeId != "LunaticCultist" || IsDead) return;
        InitializeCultistEndgame();
        CancelCultistNaturalStateForForceAttack();
        StartCultistAction(action);
    }

    private void StartCultistOrbit()
    {
        _cultistAiState = 1;
        _cultistStateClockTicks = 0f;
        _cultistNaturalRitual = false;
        _cultistOrbitCount++;
        _cultistOrbitStart = GlobalPosition;
        _cultistOrbitTarget = CultistOrbitTargetPoint();
        float distance = _cultistOrbitStart.DistanceTo(_cultistOrbitTarget);
        _cultistOrbitDurationTicks = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(distance, 14f) / 2.0f) * 2f, 10f, 18f);
        Velocity = Vector3.Zero;
    }

    private Vector3 CultistFlatAim(float leadSeconds = 0.35f)
    {
        Vector3 target = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.75f + Player.Velocity * leadSeconds
            : GlobalPosition + Vector3.Forward;
        Vector3 dir = target - (GlobalPosition + Vector3.Up * 0.5f);
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        return dir.Normalized();
    }

    private BossHazardProjectile? SpawnCultistProjectile(string spriteName, int spriteFrames, float spritePixel,
        Vector3 origin, Vector3 velocity, int damage, float radius, float lifeSeconds, float spriteFps = 10f,
        Color? tint = null)
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return null;
        var hazard = main.SpawnManager.SpawnHostileProjectile(origin, velocity,
            tint ?? new Color(1f, 0.55f, 0.28f), Mathf.Max(1, damage), radius, lifeSeconds, Player,
            spriteName, spriteFrames, spritePixel, spriteFps, true);
        if (hazard != null) _cultistProjectileSpawns++;
        return hazard;
    }

    private void SpawnCultistCloneFireballs(int countPerClone, float spreadRadians = 0.52f)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        foreach (var clone in _cultistClones)
        {
            if (clone == null || !GodotObject.IsInstanceValid(clone) || clone.IsQueuedForDeletion() ||
                !clone.NaturalClone || clone.IsDead)
                continue;
            for (int i = 0; i < countPerClone; i++)
            {
                Vector3 origin = clone.GlobalPosition + Vector3.Up * 0.45f;
                Vector3 dir = Player.GlobalPosition + Vector3.Up * 0.75f - origin;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
                dir = dir.Normalized().Rotated(Vector3.Up, (GD.Randf() - 0.5f) * spreadRadians);
                float speed = 6f + GD.Randf() * 4f;
                var fireball = SpawnCultistProjectile("Projectile_468", 4, 0.025f, origin, dir * speed,
                    ScaleCultistProjectileDamage(18, 18), 0.45f, 4f, 12f, new Color(1f, 0.45f, 0.3f));
                if (fireball != null) _cultistCloneProjectileSpawns++;
            }
        }
    }

    private void SpawnCultistIceMistVolley()
    {
        _cultistIceMistVolleys++;
        Vector3 dir = CultistFlatAim();
        Vector3 origin = GlobalPosition + Vector3.Up * 0.5f + dir * 0.9f;
        SpawnCultistProjectile("Projectile_464", 1, 0.022f, origin, dir * 7.5f,
            ScaleCultistProjectileDamage(35, 25), 1.05f, 2.5f, 10f, new Color(0.6f, 0.92f, 1f));
        SpawnCultistCloneFireballs(1);
    }

    private void SpawnCultistFireballVolley(int volleyIndex)
    {
        _cultistFireballVolleys++;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.5f;
        Vector3 baseDir = CultistFlatAim();
        baseDir = baseDir.Rotated(Vector3.Up, (GD.Randf() - 0.5f) * 0.5236f);
        float speed = 6f + GD.Randf() * 4f;
        SpawnCultistProjectile("Projectile_467", 4, 0.03f, origin, baseDir * speed,
            ScaleCultistProjectileDamage(30, 20), 0.55f, 5f, 12f, new Color(1f, 0.42f, 0.22f));
        if (volleyIndex == 2)
            SpawnCultistCloneFireballs(1);
    }

    private void SpawnCultistLightningOrb()
    {
        _cultistLightningOrbs++;
        Vector3 origin = GlobalPosition + Vector3.Down * 3.0f;
        SpawnCultistProjectile("Projectile_465", 4, 0.03f, origin, Vector3.Zero,
            ScaleCultistProjectileDamage(45, 30), 1.25f, 3.2f, 10f, new Color(0.62f, 0.55f, 1f));
        SpawnCultistCloneFireballs(1);
    }

    private void SpawnCultistAncientLightVolley()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float px = BossHazardProjectile.Npc522Pixel;
        Vector3 forward = CultistFlatAim(20f / 60f);
        forward.Y = 0f;
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 center = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.75f +
            Player.Velocity * (20f / 60f);
        Vector3 toTarget = target - center;
        float aimX2D = toTarget.Dot(forward);
        float aimYScreen = -toTarget.Y;
        float aimLength = MathF.Sqrt(aimX2D * aimX2D + aimYScreen * aimYScreen);
        if (aimLength > 0.0001f)
        {
            aimX2D /= aimLength;
            aimYScreen /= aimLength;
        }
        else
        {
            aimX2D = 1f;
            aimYScreen = 0f;
        }
        Vector3 origin = center + forward * (30f * px) + Vector3.Down * (12f * px);
        float fanOffset = (BossHazardProjectile.Npc522FanSpanRadians -
            BossHazardProjectile.Npc522FanStepRadians) * 0.5f;
        int damage = Mathf.RoundToInt(120f * (CultistExpertModeNow() ? 1.5f : 1f));
        for (int i = 0; i < 5; i++)
        {
            float angle = BossHazardProjectile.Npc522FanStepRadians * i - fanOffset;
            float c = MathF.Cos(angle);
            float s = MathF.Sin(angle);
            float vx = (aimX2D * c - aimYScreen * s) *
                BossHazardProjectile.Npc522InitialSpeedPx;
            float vyScreen = (aimX2D * s + aimYScreen * c) *
                BossHazardProjectile.Npc522InitialSpeedPx;
            Vector3 initialWorld = forward * (vx * px * 60f) +
                Vector3.Down * (vyScreen * px * 60f);
            var orb = SpawnCultistProjectile("NPC_522", 1, 0.03f, origin, initialWorld,
                damage, BossHazardProjectile.Npc522HalfWidthWorld, 20f, 10f,
                new Color(1f, 0.85f, 0.42f));
            if (orb == null) continue;
            float spin = (GD.Randf() - 0.5f) *
                BossHazardProjectile.Npc522SpinMaxRadiansPerTick;
            orb.ConfigureVanillaNpc522(spin, vx, vyScreen, forward);
            _cultistAncientLightSpawns++;
        }
    }

    private bool CultistAncientDoomCellFree(Vector3 worldPos)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 local = terrain.ToLocal(worldPos);
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        int model = (int)tool.GetVoxel(new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z)));
        return !Blocks.IsSolidModel(model);
    }

    private void SpawnCultistAncientDoomVolley()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float px = BossHazardProjectile.Npc522Pixel;
        float tileWorld = 0.5f;
        int count = Mathf.Clamp(CultistNaturalClonesAlive + 1, 1, 3);
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 bossCenter = GlobalPosition + Vector3.Up * 0.5f;
        for (int i = 0; i < count; i++)
        {
            Vector3 pos = playerCenter + new Vector3(6.5f, 0f, 0f);
            bool found = false;
            for (int attempt = 0; attempt < 100; attempt++)
            {
                float angle = GD.Randf() * Mathf.Tau;
                float radius = (7f + GD.Randf() * 13f) * tileWorld;
                Vector3 candidate = playerCenter + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 toPlayer = candidate - playerCenter;
                toPlayer.Y = 0f;
                if (toPlayer.Length() < 7f * tileWorld) continue;
                Vector3 toBoss = candidate - bossCenter;
                toBoss.Y = 0f;
                if (toBoss.Length() < 3f * tileWorld) continue;
                if (!CultistAncientDoomCellFree(candidate)) continue;
                pos = candidate;
                found = true;
                break;
            }
            if (!found)
            {
                float fallbackAngle = GD.Randf() * Mathf.Tau;
                float fallbackRadius = 14f * tileWorld;
                pos = playerCenter + new Vector3(
                    Mathf.Cos(fallbackAngle) * fallbackRadius, 0f,
                    Mathf.Sin(fallbackAngle) * fallbackRadius);
            }
            var doom = SpawnCultistProjectile("NPC_523", 5, 0.035f, pos, Vector3.Zero,
                Mathf.RoundToInt(30f * (CultistExpertModeNow() ? 1.5f : 1f)),
                21f * px, 20f, 8f, new Color(0.55f, 0.25f, 0.82f));
            if (doom == null) continue;
            doom.ConfigureVanillaNpc523(this);
            _cultistAncientDoomSpawns++;
        }
    }

    private void CleanupCultistRitualEffect()
    {
        if (_cultistRitualEffect != null && GodotObject.IsInstanceValid(_cultistRitualEffect))
            _cultistRitualEffect.QueueFree();
        _cultistRitualEffect = null;
    }

    private List<CultistClone> CollectNaturalCultistClones()
    {
        var result = new List<CultistClone>();
        for (int i = _cultistClones.Count - 1; i >= 0; i--)
        {
            var clone = _cultistClones[i];
            if (clone == null || !GodotObject.IsInstanceValid(clone) || clone.IsQueuedForDeletion())
            {
                _cultistClones.RemoveAt(i);
                continue;
            }
            if (clone.NaturalClone && !clone.IsDead)
                result.Add(clone);
        }
        result.Reverse();
        return result;
    }

    private void StartCultistNaturalRitual()
    {
        _cultistAiState = 5;
        _cultistStateClockTicks = 0f;
        _cultistNextEventTick = 0f;
        _cultistNaturalRitual = true;
        _cultistRitualTick30Done = false;
        _cultistNaturalDragonSpawned = false;
        _cultistNaturalRitualClonesCreated = 0;
        _cultistAiCycleStep = -1;
        _cultistAttackExecutions++;
        LastCultistAttack = "CloneRitual";
        CultistAttackCount++;
        DamageImmune = true;
        Velocity = Vector3.Zero;
    }

    private void SpawnCultistRitualRingAndClones()
    {
        _cultistRitualTick30Done = true;
        var spawner = MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 ringCenter = GlobalPosition;
        var existing = CollectNaturalCultistClones();
        int newCount = Mathf.Clamp(6 - existing.Count, 0, 2);
        int totalSlots = existing.Count + newCount + 1;
        float radius = CultistRitualRingRadius;
        var slots = new Vector3[totalSlots];
        for (int i = 0; i < totalSlots; i++)
        {
            float angle = i * Mathf.Tau / totalSlots - Mathf.Pi * 0.5f;
            slots[i] = ringCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
        // Vanilla selects the slot farthest from the player, then offsets by num29/2 so
        // the real Cultist occupies one of the remaining evenly spaced ring positions.
        int farthest = 0;
        float bestDistance = -1f;
        Vector3 playerPos = Player?.GlobalPosition ?? ringCenter;
        for (int i = 0; i < totalSlots; i++)
        {
            float d = slots[i].DistanceSquaredTo(playerPos);
            if (d > bestDistance)
            {
                bestDistance = d;
                farthest = i;
            }
        }
        int realSlot = farthest >= totalSlots / 2 ? farthest - totalSlots / 2 : farthest + totalSlots / 2;
        GlobalPosition = slots[realSlot];
        Velocity = Vector3.Zero;

        var remainingSlots = new List<int>();
        for (int i = 0; i < totalSlots; i++)
            if (i != realSlot) remainingSlots.Add(i);

        int nextSlot = 0;
        for (int i = 0; i < newCount && nextSlot < remainingSlots.Count; i++, nextSlot++)
        {
            int slotIndex = remainingSlots[nextSlot];
            Vector3 pos = slots[slotIndex];
            var clone = spawner.SpawnCultistClone(this, slotIndex, pos);
            if (clone == null) continue;
            clone.NaturalClone = true;
            clone.SlotIndex = slotIndex;
            clone.DamageImmune = true;
            _cultistClones.Add(clone);
            _cultistNaturalRitualClonesCreated++;
            _cultistNaturalClonesTotal++;
            clone.GlobalPosition = pos;
            clone.FormationOffset = pos - GlobalPosition;
        }
        for (int i = 0; i < existing.Count && nextSlot < remainingSlots.Count; i++, nextSlot++)
        {
            var clone = existing[i];
            Vector3 pos = slots[remainingSlots[nextSlot]];
            clone.SlotIndex = remainingSlots[nextSlot];
            clone.GlobalPosition = pos;
            clone.FormationOffset = pos - GlobalPosition;
            clone.DamageImmune = true;
        }

        if (_cultistRitualEffect == null || !GodotObject.IsInstanceValid(_cultistRitualEffect))
        {
            var main = MainScene;
            if (main != null)
            {
                var effect = new CultistRitualEffect
                {
                    OwnerBoss = this,
                    MaxAgeTicks = 320,
                };
                main.AddChild(effect);
                effect.GlobalPosition = ringCenter + Vector3.Up * 0.15f;
                _cultistRitualEffect = effect;
            }
        }
        SoundManager.PlayLegacyNamedCue("Item_123");
    }

    private void SpawnCultistRitualDragon()
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null) return;
        _cultistNaturalDragonSpawned = true;
        if (_cultistRitualEffect != null && GodotObject.IsInstanceValid(_cultistRitualEffect))
            _cultistRitualEffect.DragonSpawned = true;
        Vector3 spawnPos = _cultistRitualEffect != null && GodotObject.IsInstanceValid(_cultistRitualEffect)
            ? _cultistRitualEffect.GlobalPosition + Vector3.Up * 1.5f
            : GlobalPosition + Vector3.Up * 1.5f;
        if (CountBossParts("CultistDragon") == 0)
        {
            spawner.SpawnCultistDragon(this, spawnPos);
            GD.Print("[Boss] Lunatic Cultist clone ritual complete; Phantasm Dragon summoned.");
        }
        else
        {
            // Vanilla Projectile 490: if a Phantasm Dragon already exists, summon NPC 521
            // Ancient Vision instead.
            _cultistAncientVisionSpawns++;
            SpawnCultistProjectile("NPC_521", 1, 0.03f, spawnPos, Vector3.Zero,
                ScaleCultistProjectileDamage(70, 70), 1.0f, 8f, 8f, new Color(0.55f, 0.45f, 0.85f));
        }
        SoundManager.PlayBossRoar();
    }

    private void CleanupCultistNaturalRitualForLegacyHook()
    {
        CleanupCultistRitualEffect();
        bool hadNatural = _cultistNaturalRitual || CultistNaturalClonesAlive > 0;
        _cultistNaturalRitual = false;
        _cultistNaturalDragonSpawned = false;
        if (!hadNatural) return;
        for (int i = _cultistClones.Count - 1; i >= 0; i--)
        {
            var clone = _cultistClones[i];
            if (clone == null || !GodotObject.IsInstanceValid(clone)) continue;
            if (!clone.NaturalClone) continue;
            _parts.Remove(clone);
            _cultistClones.RemoveAt(i);
            clone.Dismiss();
        }
        _cultistAiState = 0;
        _cultistStateClockTicks = 389f; // finish idle choice quickly after the legacy hook ends
        DamageImmune = false;
        Velocity = Vector3.Zero;
    }

    private void CancelCultistNaturalStateForForceAttack()
    {
        CleanupCultistRitualEffect();
        _cultistNaturalRitual = false;
        _cultistAiState = 0;
        _cultistStateClockTicks = 0f;
        _cultistNextEventTick = 0f;
        DamageImmune = false;
        Velocity = Vector3.Zero;
    }

    private void FinishCultistNaturalRitual()
    {
        CleanupCultistRitualEffect();
        _cultistNaturalRitual = false;
        _cultistNaturalRitualCompletions++;
        foreach (var clone in _cultistClones)
            if (clone != null && GodotObject.IsInstanceValid(clone) && clone.NaturalClone)
                clone.DamageImmune = true;
        AdvanceCultistCycle();
        EnterCultistIdleState();
    }

    private void InterruptCultistNaturalRitualByRealHit()
    {
        if (!_cultistNaturalRitual || _cultistAiState != 5) return;
        CleanupCultistRitualEffect();
        _cultistNaturalRitual = false;
        _cultistNaturalRitualInterrupts++;
        int killCap = CultistExpertModeNow() ? 3 : 10;
        int killed = 0;
        for (int i = _cultistClones.Count - 1; i >= 0 && killed < killCap; i--)
        {
            var clone = _cultistClones[i];
            if (clone == null || !GodotObject.IsInstanceValid(clone) || !clone.NaturalClone) continue;
            _parts.Remove(clone);
            _cultistClones.RemoveAt(i);
            clone.Dismiss();
            killed++;
        }
        foreach (var clone in _cultistClones)
            if (clone != null && GodotObject.IsInstanceValid(clone) && clone.NaturalClone)
                clone.DamageImmune = true;
        AdvanceCultistCycle();
        EnterCultistIdleState();
    }

    private void HandleNaturalCultistCloneHit(CultistClone clone)
    {
        if (clone == null || !_cultistNaturalRitual || _cultistAiState != 5) return;
        CleanupCultistRitualEffect();
        _cultistNaturalRitual = false;
        _cultistCloneHitInterrupts++;
        foreach (var other in _cultistClones)
            if (other != null && GodotObject.IsInstanceValid(other) && other != clone && other.NaturalClone)
                other.DamageImmune = true;
        // Vanilla clone ai[0]==5 hit sends the real Cultist into state 6 (120-tick cooldown).
        _cultistAiState = 6;
        _cultistStateClockTicks = 0f;
        _cultistNextEventTick = 0f;
        DamageImmune = false;
        Velocity = Vector3.Zero;
    }

    private void SyncCultistNaturalClones()
    {
        foreach (var clone in _cultistClones)
        {
            if (clone == null || !GodotObject.IsInstanceValid(clone) || clone.IsQueuedForDeletion() ||
                !clone.NaturalClone || clone.IsDead)
                continue;
            clone.GlobalPosition = GlobalPosition + clone.FormationOffset;
        }
    }

    private void TickCultistRitual(float step)
    {
        _cultistStateClockTicks += step;
        Velocity = Vector3.Zero;
        if (!_cultistRitualTick30Done && _cultistStateClockTicks + 0.001f >= 30f)
            SpawnCultistRitualRingAndClones();
        if (_cultistRitualTick30Done && !_cultistNaturalDragonSpawned &&
            _cultistStateClockTicks + 0.001f >= 330f)
            SpawnCultistRitualDragon();
        bool vulnerable = _cultistStateClockTicks >= 120f && _cultistStateClockTicks < 420f;
        DamageImmune = !vulnerable;
        foreach (var clone in _cultistClones)
            if (clone != null && GodotObject.IsInstanceValid(clone) && !clone.IsQueuedForDeletion() &&
                clone.NaturalClone)
                clone.DamageImmune = !vulnerable;
        if (_cultistStateClockTicks + 0.001f >= 420f)
            FinishCultistNaturalRitual();
    }

    /// <summary>Test/showcase hook: jump the natural AI_084 cycle to a given ai[3] step.</summary>
    public void ForceCultistCycleStepForTest(int cycleStep)
    {
        if (TypeId != "LunaticCultist" || IsDead) return;
        InitializeCultistEndgame();
        CancelCultistNaturalStateForForceAttack();
        _cultistAiCycleStep = cycleStep;
        _cultistStateClockTicks = 39.5f;
    }

    /// <summary>Test/showcase hook: start the vanilla two-clone CloneRitual state directly.</summary>
    public void ForceCultistNaturalRitualForTest()
    {
        if (TypeId != "LunaticCultist" || IsDead) return;
        InitializeCultistEndgame();
        CancelCultistNaturalStateForForceAttack();
        StartCultistNaturalRitual();
    }

    private void TickCultistEndgame(float dt)
    {
        if (IsDead) return;
        if (!_cultistEndgameInitialized)
            InitializeCultistEndgame();
        if (_cultistRitualActive)
        {
            TickCultistCloneRitual(dt);
            Velocity = Vector3.Zero;
            return;
        }
        if (Health != null)
            Health.Defense = CultistPhase2Now()
                ? Mathf.RoundToInt(_cultistBaseDefense * 0.65f)
                : _cultistBaseDefense;
        MainSprite?.ShowFrame((int)(_specialTimer * 9f) % 16);
        float step = dt * EndgameTicksPerSecond;
        switch (_cultistAiState)
        {
            case 0:
                {
                    _cultistStateClockTicks += step;
                    Velocity = Vector3.Zero;
                    if (_cultistStateClockTicks + 0.001f >= 40f)
                    {
                        bool phase2 = CultistPhase2Now();
                        int action = SelectCultistAction(phase2);
                        if (CultistExpertModeNow() && phase2 && action is 1 or 2 or 3 or 6 &&
                            CountActiveHazardSprites("NPC_523") < 10)
                        {
                            int maxValue = 6;
                            if (Health != null && Health.CurrentHealth < Health.MaxHealth / 3)
                                maxValue = 4;
                            if (Health != null && Health.CurrentHealth < Health.MaxHealth / 4)
                                maxValue = 3;
                            if (GD.RandRange(0, maxValue - 1) == 0)
                                action = 6;
                        }
                        StartCultistAction(action);
                    }
                    break;
                }
            case 1:
                {
                    _cultistStateClockTicks += step;
                    float t = _cultistOrbitDurationTicks <= 0f
                        ? 1f
                        : Mathf.Clamp(_cultistStateClockTicks / _cultistOrbitDurationTicks, 0f, 1f);
                    GlobalPosition = _cultistOrbitStart.Lerp(_cultistOrbitTarget, t);
                    Velocity = Vector3.Zero;
                    DamageImmune = true;
                    if (_cultistStateClockTicks + 0.001f >= _cultistOrbitDurationTicks)
                    {
                        DamageImmune = false;
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 2:
                {
                    _cultistStateClockTicks += step;
                    int num = CultistExpertModeNow() ? 90 : 120;
                    float duration = 4f + num;
                    while (_cultistNextEventTick < duration - 0.001f &&
                           _cultistStateClockTicks + 0.001f >= _cultistNextEventTick)
                    {
                        SpawnCultistIceMistVolley();
                        _cultistNextEventTick += num;
                    }
                    if (_cultistStateClockTicks + 0.001f >= duration)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 3:
                {
                    _cultistStateClockTicks += step;
                    int num2 = CultistExpertModeNow() ? 12 : 18;
                    int num3 = CultistExpertModeNow() ? 4 : 3;
                    float duration = 4f + num2 * num3;
                    while (_cultistNextEventTick < duration - 0.001f &&
                           _cultistStateClockTicks + 0.001f >= _cultistNextEventTick)
                    {
                        int volley = Mathf.RoundToInt((_cultistNextEventTick - 4f) / num2);
                        SpawnCultistFireballVolley(volley);
                        _cultistNextEventTick += num2;
                    }
                    if (_cultistStateClockTicks + 0.001f >= duration)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 4:
                {
                    _cultistStateClockTicks += step;
                    int num4 = CultistExpertModeNow() ? 40 : 80;
                    float duration = 20f + num4;
                    while (_cultistNextEventTick < duration - 0.001f &&
                           _cultistStateClockTicks + 0.001f >= _cultistNextEventTick)
                    {
                        SpawnCultistLightningOrb();
                        _cultistNextEventTick += num4;
                    }
                    if (_cultistStateClockTicks + 0.001f >= duration)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 5:
                TickCultistRitual(step);
                break;
            case 6:
                {
                    _cultistStateClockTicks += step;
                    Velocity = Vector3.Zero;
                    if (_cultistStateClockTicks + 0.001f >= 120f)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 7:
                {
                    _cultistStateClockTicks += step;
                    int num5 = CultistExpertModeNow() ? 30 : 20;
                    int num6 = 2;
                    float duration = 4f + num5 * num6;
                    while (_cultistNextEventTick < duration - 0.001f &&
                           _cultistStateClockTicks + 0.001f >= _cultistNextEventTick)
                    {
                        int volley = Mathf.RoundToInt((_cultistNextEventTick - 4f) / num5);
                        SpawnCultistAncientLightVolley();
                        if (volley == 2)
                            SpawnCultistCloneFireballs(5, 1.2f);
                        _cultistNextEventTick += num5;
                    }
                    if (_cultistStateClockTicks + 0.001f >= duration)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
            case 8:
                {
                    _cultistStateClockTicks += step;
                    const int num7 = 20;
                    const int num8 = 3;
                    float duration = 4f + num7 * num8;
                    while (_cultistNextEventTick < duration - 0.001f &&
                           _cultistStateClockTicks + 0.001f >= _cultistNextEventTick)
                    {
                        SpawnCultistAncientDoomVolley();
                        _cultistNextEventTick += num7;
                    }
                    if (_cultistStateClockTicks + 0.001f >= duration)
                    {
                        AdvanceCultistCycle();
                        EnterCultistIdleState();
                    }
                    break;
                }
        }
        SyncCultistNaturalClones();
    }

    private int CountActiveHazardSprites(string spriteName)
    {
        int count = 0;
        if (!IsInsideTree()) return 0;
        foreach (Node node in GetTree().GetNodesInGroup("boss_projectile"))
        {
            if (node is Terraria3D.items.BossHazardProjectile hazard &&
                GodotObject.IsInstanceValid(hazard) && !hazard.IsQueuedForDeletion() &&
                hazard.SpriteName == spriteName)
                count++;
        }
        return count;
    }

    // ===== Celestial Pillars (NPC 517 / 422 / 507 / 493, aiStyle 94) =====
    private bool _pillarEndgameInitialized;
    private MeshInstance3D? _pillarShieldAura;
    private StandardMaterial3D? _pillarShieldMaterial;
    private OmniLight3D? _pillarShieldLight;
    private int _pillarEnemiesSpawned;
    private int _pillarHealedTotal;
    private int _pillarShieldBreakEvents;
    private int _pillarShieldSpawns;
    private float _pillarEndgameClock;
    private float _pillarRegenTimer;
    private bool _pillarShieldVisualWasActive;

    public int PillarEnemiesSpawned => _pillarEnemiesSpawned;
    public int PillarHealedTotal => _pillarHealedTotal;
    public int PillarShieldBreakEvents => _pillarShieldBreakEvents;
    public int PillarShieldSpawns => _pillarShieldSpawns;
    public bool PillarShieldVisualActive =>
        _pillarShieldAura != null && GodotObject.IsInstanceValid(_pillarShieldAura) && _pillarShieldAura.Visible;

    private Color PillarAuraColor() => TypeId switch
    {
        "SolarPillar" => new Color(1f, 0.58f, 0.18f),
        "VortexPillar" => new Color(0.25f, 0.88f, 1f),
        "NebulaPillar" => new Color(0.86f, 0.36f, 1f),
        "StardustPillar" => new Color(0.42f, 0.62f, 1f),
        _ => Colors.White,
    };

    private void EnsurePillarEndgameVisual()
    {
        if (_pillarEndgameInitialized) return;
        _pillarEndgameInitialized = true;
        _pillarEndgameClock = 0f;
        _pillarRegenTimer = 0f;
        _pillarShieldVisualWasActive = ShieldStrength > 0;
        if (GetNodeOrNull<MeshInstance3D>("PillarShieldAura") != null) return;
        Color color = PillarAuraColor();
        _pillarShieldMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, 0.12f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = 0.1f,
        };
        _pillarShieldAura = new MeshInstance3D
        {
            Name = "PillarShieldAura",
            Mesh = new SphereMesh
            {
                Radius = 3.2f,
                Height = 6.4f,
                RadialSegments = 36,
                Rings = 18,
            },
            MaterialOverride = _pillarShieldMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = ShieldStrength > 0,
        };
        AddChild(_pillarShieldAura);
        _pillarShieldLight = new OmniLight3D
        {
            Name = "PillarShieldLight",
            Position = Vector3.Up * 0.8f,
            LightColor = color,
            LightEnergy = 1.2f,
            OmniRange = 9f,
            ShadowEnabled = false,
            Visible = ShieldStrength > 0,
        };
        AddChild(_pillarShieldLight);
        _pillarShieldSpawns++;
    }

    private void TickCelestialPillarEndgame(float dt)
    {
        if (!_pillarEndgameInitialized) EnsurePillarEndgameVisual();
        if (!_pillarBaseYSet)
        {
            _pillarBaseY = GlobalPosition.Y;
            _pillarBaseYSet = true;
        }
        _pillarEndgameClock += dt;
        Velocity = Vector3.Zero;
        GlobalPosition = new Vector3(GlobalPosition.X,
            _pillarBaseY + Mathf.Sin(_pillarEndgameClock * 1.4f) * 0.25f, GlobalPosition.Z);

        bool shieldActive = ShieldStrength > 0;
        if (_pillarShieldAura != null && GodotObject.IsInstanceValid(_pillarShieldAura))
            _pillarShieldAura.Visible = shieldActive;
        if (_pillarShieldLight != null && GodotObject.IsInstanceValid(_pillarShieldLight))
            _pillarShieldLight.Visible = shieldActive;
        if (_pillarShieldVisualWasActive && !shieldActive)
            _pillarShieldBreakEvents++;
        _pillarShieldVisualWasActive = shieldActive;
        if (shieldActive)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_pillarEndgameClock * 2.4f);
            if (_pillarShieldMaterial != null)
            {
                Color baseColor = PillarAuraColor();
                _pillarShieldMaterial.AlbedoColor = new Color(baseColor.R, baseColor.G, baseColor.B,
                    0.09f + 0.06f * pulse);
                _pillarShieldMaterial.EmissionEnergyMultiplier = 1.15f + pulse * 0.85f;
            }
            if (_pillarShieldAura != null && GodotObject.IsInstanceValid(_pillarShieldAura))
            {
                _pillarShieldAura.Scale = Vector3.One * (1f + Mathf.Sin(_pillarEndgameClock * 1.8f) * 0.025f);
                _pillarShieldAura.RotateY(dt * 0.35f);
            }
            if (_pillarShieldLight != null && GodotObject.IsInstanceValid(_pillarShieldLight))
                _pillarShieldLight.LightEnergy = 1.0f + pulse * 0.6f;
        }

        _hazardTimer += dt;
        if (_hazardTimer >= 2.4f && Player != null && GodotObject.IsInstanceValid(Player) &&
            GlobalPosition.DistanceTo(Player.GlobalPosition) < 55f)
        {
            _hazardTimer = 0f;
            var enemy = MainScene?.SpawnManager?.SpawnLunarEnemyForPillar(this);
            if (enemy != null) _pillarEnemiesSpawned++;
        }

        // Vanilla aiStyle 94: while no player is within 2000 px (60 m in 3D), the pillar
        // recovers 200 life per second up to its maximum.
        if (Player != null && GodotObject.IsInstanceValid(Player) &&
            GlobalPosition.DistanceTo(Player.GlobalPosition) > 60f)
        {
            _pillarRegenTimer += dt;
            while (_pillarRegenTimer >= 1f)
            {
                _pillarRegenTimer -= 1f;
                if (Health != null && Health.CurrentHealth < Health.MaxHealth)
                {
                    int heal = Mathf.Min(200, Health.MaxHealth - Health.CurrentHealth);
                    Health.Heal(heal);
                    _pillarHealedTotal += heal;
                }
            }
        }
        else
        {
            _pillarRegenTimer = 0f;
        }
    }

    private void CleanupEndgameBossNodes()
    {
        CleanupCultistRitualEffect();
        _cultistNaturalRitual = false;
        _cultistNaturalDragonSpawned = false;
        if (_pillarShieldAura != null && GodotObject.IsInstanceValid(_pillarShieldAura))
            _pillarShieldAura.QueueFree();
        if (_pillarShieldLight != null && GodotObject.IsInstanceValid(_pillarShieldLight))
            _pillarShieldLight.QueueFree();
        _pillarShieldAura = null;
        _pillarShieldLight = null;
        _pillarShieldMaterial = null;
    }
}
