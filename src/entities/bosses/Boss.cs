using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>One phase in a boss fight.</summary>
public record BossPhase(
    string Name,
    float HealthThreshold,  // fraction of max HP (0..1) at which this phase activates
    float MoveSpeedMultiplier,
    int ContactDamageMultiplier
);

/// <summary>
/// Boss base class. Adds multi-phase AI and boss-specific UI hooks.
/// Bosses are spawned via summoning items, not the regular spawn system.
/// </summary>
public partial class Boss : Entity
{
    /// <summary>Boss phases. Set programmatically or via JSON data.</summary>
    public BossPhase[] Phases { get; set; } = [];

    /// <summary>Index into Phases for the currently active phase.</summary>
    public int CurrentPhaseIndex { get; protected set; }

    /// <summary>Current active phase data (read-only).</summary>
    public BossPhase CurrentPhase => Phases[CurrentPhaseIndex];

    /// <summary>Emitted when the boss changes phase.</summary>
    [Signal]
    public delegate void PhaseChangedEventHandler(int newPhaseIndex, string phaseName);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("boss");

        // Sort phases by threshold descending so we match highest threshold first
        System.Array.Sort(Phases, (a, b) => b.HealthThreshold.CompareTo(a.HealthThreshold));
        UpdatePhaseVisuals(0);
        string difficulty = MainScene?.WorldDifficulty ?? "Classic";
        if (BossCatalog.TryGet(TypeId, out _))
            BossCatalog.ApplyDifficulty(this, difficulty);
        if (TypeId == "TheDestroyer")
            ScaleDestroyerSegmentDamage(difficulty);
        if (TypeId == "MoonLord" && Health != null)
            Health.Damaged += OnMoonLordCoreDamaged;

        GD.Print($"[Boss] {TypeId} spawned with {Phases.Length} phases");
    }

    /// <summary>
    /// Dungeon site key (<c>"Dungeon:0,0"</c>, <c>"Dungeon:1,-2"</c>, etc.) when Skeletron
    /// was summoned by cursing a specific Dungeon's Old Man. Empty for non-Skeletron bosses.
    /// </summary>
    public string SourceDungeonSiteKey { get; set; } = string.Empty;

    private float _specialTimer;
    private float _dashTimer;
    private Vector3 _dashVelocity;
    private float _hazardTimer;
    private float _hazardTimer2;
    private bool _comInitialized;
    private readonly List<ComBossMinion> _creepers = [];
    private readonly List<Node3D> _destroyerVisuals = [];
    private readonly List<DestroyerSegmentHitbox> _destroyerHitboxes = [];
    private readonly List<Vector3> _destroyerTrail = [];
    private readonly List<BossPart> _parts = [];
    private readonly List<CultistClone> _cultistClones = [];
    private bool _cultistRitualActive;
    private float _cultistRitualTimer;
    private bool _cultistDragonSpawned;
    private int _cultistAttackCycle;
    private float _cultistAttackTimer;
    private bool _moonLordDeathStarted;
    private bool _moonLordDeathCleared;
    private float _moonLordDeathTimer;

    // Duke Fishron (NPC 370) vanilla AI_069 state machine state.
    private float _dukeBaseDamage;
    private int _dukeBaseDefense;
    private bool _dukeStatsCaptured;
    private int _dukeState;
    private float _dukeStateTimer;
    private int _dukeAttackCounter;
    private float _dukeSpawnTimer;
    private float _dukeRingTimer;
    private int _dukeRingIndex;
    private float _dukeAnimClock;
    private float _dukeSideOffset = 5.8f;
    private bool _dukePhase2Started;
    private bool _dukeFinalStarted;
    private bool _dukeHazardFired;
    private Vector3 _dukeVelocity;

    // Empress of Light (NPC 636) vanilla AI_120 state machine state.
    private float _empressBaseDamage;
    private int _empressBaseDefense;
    private bool _empressStatsCaptured;
    private int _empressState;
    private float _empressStateTimer;
    private int _empressAttackCounter;
    private float _empressNextCadenceTick;
    private int _empressVolleyIndex;
    private bool _empressPhase2;
    private bool _empressGenuinelyEnraged;
    private bool _empressHazardFired;
    private bool _empressTeleported;
    private int _empressDashSide = -1;
    private Vector3 _empressVelocity;

    // Queen Slime (NPC 657) vanilla AI_121 state machine state.
    private float _queenBaseDamage;
    private int _queenBaseDefense;
    private bool _queenStatsCaptured;
    private int _queenState;
    private float _queenStateTimer;
    private int _queenSubState;
    private float _queenTeleportCharge;
    private int _queenMinionHealthMarker;
    private bool _queenPhase2;
    private Vector3 _queenVelocity;
    private Vector3 _queenTeleportTarget;
    private float _queenHopChargeTicks;
    private float _queenAnimationClock;
    private float _queenWingsClock;
    private int _queenLastFrame = -1;
    private int _queenLastWingFrame = -1;
    private Node3D? _queenWingsNode;
    private ImageTexture?[] _queenWingFrames = new ImageTexture?[4];
    private readonly List<StandardMaterial3D> _queenWingMaterials = [];
    private MeshInstance3D? _queenGemMesh;

    // Betsy (NPC 551) vanilla AI_110 state machine state.
    private float _betsyBaseDamage;
    private int _betsyBaseDefense;
    private bool _betsyStatsCaptured;
    private int _betsyState;
    private float _betsyStateTimer;
    private int _betsyAttackIndex;
    private Vector3 _betsyVelocity;
    private Vector3 _betsyFacing = Vector3.Right;
    private Vector3 _betsyDashDirection = Vector3.Forward;
    private Vector3 _betsyFireballDirection = Vector3.Forward;
    private Vector3 _betsyBreathDirection = Vector3.Right;
    private bool _betsyFlameSpawned;
    private int _betsyFireballsThisVolley;
    private int _betsySubPhase;
    private int _betsySubTimer;
    private float _betsyAnimClock;
    private int _betsyLastFrame = -1;
    private MeshInstance3D? _betsyWingLeft;
    private MeshInstance3D? _betsyWingRight;
    private StandardMaterial3D? _betsyWingLeftMat;
    private StandardMaterial3D? _betsyWingRightMat;
    private ImageTexture?[] _betsyWingLeftFrames = new ImageTexture?[10];
    private ImageTexture?[] _betsyWingRightFrames = new ImageTexture?[10];
    private int _betsyWingFrame = -1;
    private readonly List<BetsyWyvern> _betsyWyverns = [];

    // Old One's Army Tier 1 Dark Mage / Tier 2 Ogre event bosses.
    private float _dd2BossClock;
    private float _dd2BossCastTimer;
    private int _dd2BossAttackIndex;
    private float _dd2BossDustTimer;
    public int Dd2BossAttacks { get; private set; }
    public int Dd2BossSummons { get; private set; }
    public int Dd2BossProjectilesSpawned { get; private set; }
    public int Dd2BossHurtSoundCount { get; private set; }
    public int Dd2BossDeathSoundCount { get; private set; }
    public int Dd2BossAttackSoundCount { get; private set; }
    public int Dd2BossDustBurstsSpawned { get; private set; }
    public string LastDd2BossAttack { get; private set; } = string.Empty;
    public bool HasDd2BossAudio => Dd2BossAttackSoundCount > 0 || Dd2BossHurtSoundCount > 0 || Dd2BossDeathSoundCount > 0;

    // Deerclops (NPC 668) vanilla AI_123 state machine state.
    private float _deerBaseDamage;
    private int _deerBaseDefense;
    private bool _deerStatsCaptured;
    private int _deerState;
    private float _deerStateTimer;
    private int _deerCloseSpikeCount;
    private float _deerFadeCharge;
    private float _deerShadowClock;
    private float _deerAnimClock;
    private int _deerLastFrame = -1;
    private Vector3 _deerVelocity;
    private Vector3 _deerFacing = Vector3.Right;
    private Vector3 _deerHome;
    private bool _deerHomeSet;
    private float _deerHalfHeight = 2.76f;
    private float _deerTimeLeftTicks = 86400f;

    public const float MoonLordDeathDurationSeconds = 10f;
    public bool MoonLordDeathStarted => _moonLordDeathStarted;
    public bool HideBossHealthBar => TypeId == "MoonLord" && _moonLordDeathStarted;
    private static string DifficultyName(Main? main) => main?.WorldDifficulty ?? "Classic";

    public int DisplayHealthMax
    {
        get
        {
            if (Health == null) return 1;
            if (TypeId == "BrainOfCthulhu")
                return Health.MaxHealth + CreeperSpawnCount * BrainCreeperMaxHealthForDisplay();
            if (TypeId is "Retinazer" or "Spazmatism")
            {
                // Vanilla TwinsBigProgressBar sums the other living twin (NPC 125/126).
                int twinMax = Health.MaxHealth;
                if (LinkedTwin() is { Health: not null } twin)
                    twinMax += twin.Health.MaxHealth;
                return twinMax;
            }
            if (TypeId == "PirateShip")
            {
                // Vanilla PirateShipBigProgressBar: 4 x NPC 492 cannon lifeMax.
                int cannonMax = BossPart.ScaleMaxHealth(2000, DifficultyName(MainScene), 0.85f, 1f);
                return System.Math.Max(1, cannonMax * 4);
            }
            if (TypeId == "MartianSaucer")
            {
                // Vanilla MartianSaucerBigProgressBar: 2 turrets (NPC 393), 2 cannons (NPC 394),
                // plus the saucer core (NPC 395) only in Expert/Master/Legendary.
                string difficulty = DifficultyName(MainScene);
                int turretMax = BossPart.ScaleMaxHealth(5000, difficulty, 0.85f, 1f);
                int cannonMax = BossPart.ScaleMaxHealth(3500, difficulty, 0.85f, 1f);
                int saucerMax = turretMax * 2 + cannonMax * 2;
                if (LootComponent.IsExpertDifficulty(difficulty)) saucerMax += Health.MaxHealth;
                return System.Math.Max(1, saucerMax);
            }
            if (TypeId == "Golem")
            {
                // Vanilla GolemHeadProgressBar: body (NPC 245) + attached head (NPC 246).
                int headMax = BossPart.ScaleMaxHealth(25000, DifficultyName(MainScene), 0.75f, 0.85f);
                return System.Math.Max(1, Health.MaxHealth + headMax);
            }
            if (TypeId != "MoonLord") return Health.MaxHealth;
            int max = Health.MaxHealth;
            foreach (var part in _parts)
            {
                if (part is MoonLordPart ml && (ml.IsHead || ml.IsHand) &&
                    GodotObject.IsInstanceValid(part) && part.Health != null)
                    max += part.Health.MaxHealth;
            }
            return max;
        }
    }
    public int DisplayHealthCurrent
    {
        get
        {
            if (Health == null) return 0;
            if (TypeId == "BrainOfCthulhu")
            {
                int total = Health.CurrentHealth;
                foreach (var creeper in _creepers)
                {
                    if (creeper != null && GodotObject.IsInstanceValid(creeper) && !creeper.IsDead &&
                        creeper.Health != null)
                        total += creeper.Health.CurrentHealth;
                }
                return total;
            }
            if (TypeId is "Retinazer" or "Spazmatism")
            {
                int twinCurrent = Health.CurrentHealth;
                if (LinkedTwin() is { Health: not null } twin)
                    twinCurrent += twin.Health.CurrentHealth;
                return twinCurrent;
            }
            if (TypeId == "PirateShip")
            {
                int pirateCurrent = 0;
                foreach (var part in _parts)
                {
                    if (part is PirateShipCannon && GodotObject.IsInstanceValid(part) &&
                        !part.IsDead && !part.IsQueuedForDeletion() && part.Health != null)
                        pirateCurrent += part.Health.CurrentHealth;
                }
                return System.Math.Clamp(pirateCurrent, 0, DisplayHealthMax);
            }
            if (TypeId == "MartianSaucer")
            {
                int saucerCurrent = 0;
                foreach (var part in _parts)
                {
                    if (part is MartianSaucerPart && GodotObject.IsInstanceValid(part) &&
                        !part.IsDead && !part.IsQueuedForDeletion() && part.Health != null)
                        saucerCurrent += part.Health.CurrentHealth;
                }
                if (LootComponent.IsExpertDifficulty(DifficultyName(MainScene)))
                    saucerCurrent += Health.CurrentHealth;
                return System.Math.Clamp(saucerCurrent, 0, DisplayHealthMax);
            }
            if (TypeId == "Golem")
            {
                int golemCurrent = Health.CurrentHealth;
                foreach (var part in _parts)
                {
                    if (part is GolemPart { GolemPartKind: "Head" } head && GodotObject.IsInstanceValid(head) &&
                        !head.IsDead && !head.IsQueuedForDeletion() && head.Health != null)
                        golemCurrent += head.Health.CurrentHealth;
                }
                return System.Math.Clamp(golemCurrent, 0, DisplayHealthMax);
            }
            if (TypeId != "MoonLord") return Health.CurrentHealth;
            if (_moonLordDeathStarted) return 0;
            int current = Health.CurrentHealth;
            foreach (var part in _parts)
            {
                if (part is MoonLordPart ml && (ml.IsHead || ml.IsHand) && !ml.IsDown &&
                    GodotObject.IsInstanceValid(part) && part.Health != null)
                    current += part.Health.CurrentHealth;
            }
            return current;
        }
    }

    /// <summary>The other living mechanical eye (vanilla TwinsBigProgressBar sums NPC 125 + 126).</summary>
    private Boss? LinkedTwin()
    {
        if (TypeId is not ("Retinazer" or "Spazmatism") || !IsInsideTree()) return null;
        string otherType = TypeId == "Retinazer" ? "Spazmatism" : "Retinazer";
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is Boss other && other != this && GodotObject.IsInstanceValid(other) &&
                !other.IsDead && !other.IsQueuedForDeletion() && other.TypeId == otherType &&
                other.Health != null)
                return other;
        }
        return null;
    }

    public Hd2dSprite? MainSprite { get; set; }
    public int CreepersAlive
    {
        get
        {
            int count = 0;
            foreach (var c in _creepers)
                if (c != null && GodotObject.IsInstanceValid(c) && !c.IsDead) count++;
            return count;
        }
    }
    public int DestroyerVisualCount => _destroyerVisuals.Count;
    public int DestroyerHitboxCount => _destroyerHitboxes.Count;
    public int CreeperSpawnCount { get; private set; }
    public int BossPartCount => _parts.Count;
    public int CultistClonesAlive
    {
        get
        {
            int count = 0;
            foreach (var clone in _cultistClones)
                if (clone != null && GodotObject.IsInstanceValid(clone) && !clone.IsQueuedForDeletion()) count++;
            return count;
        }
    }
    public bool CultistRitualActive => _cultistRitualActive || _cultistNaturalRitual;
    public string LastCultistAttack { get; private set; } = string.Empty;
    public int CultistAttackCount { get; private set; }
    public int DukeFishronState => _dukeState;
    public int DukeFishronAttackCounter => _dukeAttackCounter;
    public bool DukeFishronFinalPhase => _dukeState > 9;
    public string LastDukeAttack { get; private set; } = string.Empty;
    public int DukeAttackCount { get; private set; }
    public int DukeBubblesSpawned { get; private set; }
    public int DukeTornadoesSpawned { get; private set; }
    public int EmpressState => _empressState;
    public int EmpressAttackCounter => _empressAttackCounter;
    public bool EmpressPhase2 => _empressPhase2;
    public bool EmpressEnraged => _empressGenuinelyEnraged;
    public string LastEmpressAttack { get; private set; } = string.Empty;
    public int EmpressAttackCount { get; private set; }
    public int EmpressBoltsSpawned { get; private set; }
    public int EmpressAurorasSpawned { get; private set; }
    public int EmpressRainbowsSpawned { get; private set; }
    public int EmpressLancesSpawned { get; private set; }
    public int EmpressRaysSpawned { get; private set; }
    public int QueenSlimeState => _queenState;
    public int QueenSlimeSubState => _queenSubState;
    public bool QueenSlimePhase2 => _queenPhase2;
    public float QueenSlimeTeleportCharge => _queenTeleportCharge;
    public string LastQueenSlimeAttack { get; private set; } = string.Empty;
    public int QueenSlimeAttackCount { get; private set; }
    public int QueenSlimeMinionsSpawned { get; private set; }
    public int QueenSlimeShockwavesSpawned { get; private set; }
    public int QueenSlimeGelVolleys { get; private set; }
    public int QueenSlimeTeleports { get; private set; }
    public int DeerclopsState => _deerState;
    public float DeerclopsFadeCharge => _deerFadeCharge;
    public int DeerclopsCloseSpikeCount => _deerCloseSpikeCount;
    public string LastDeerclopsAttack { get; private set; } = string.Empty;
    public int DeerclopsAttackCount { get; private set; }
    public int DeerclopsSpikesSpawned { get; private set; }
    public int DeerclopsChunksSpawned { get; private set; }
    public int DeerclopsShadowHandsSpawned { get; private set; }
    public int DeerclopsSlowApplications { get; private set; }
    public int DeerclopsTeleports { get; private set; }
    public float DeerclopsTimeLeftTicks => _deerTimeLeftTicks;
    public float DeerclopsHalfHeight => _deerHalfHeight;
    public int BetsyState => _betsyState;
    public int BetsyAttackIndex => _betsyAttackIndex;
    public string LastBetsyAttack { get; private set; } = string.Empty;
    public int BetsyAttackCount { get; private set; }
    public int BetsyFireballsSpawned { get; private set; }
    public int BetsyFlameBreathsSpawned { get; private set; }
    public int BetsyWyvernsSpawned { get; private set; }
    public int BetsyCircleAttacks { get; private set; }
    public int BetsyWingFrame => _betsyWingFrame;
    public Vector3 BetsyFacingDirection => _betsyBreathDirection;
    public Vector3 BetsyBreathOrigin => GlobalPosition + _betsyFacing * (102f * 0.03125f) - Vector3.Up * (30f * 0.03125f);
    public int BetsyAttackCycleIndex { get => _betsyAttackIndex; set => _betsyAttackIndex = value; }
    public bool IsCelestialPillar => BossCatalog.IsCelestialPillar(TypeId);
    public int MaxShieldStrength => BossCatalog.CelestialShieldMax;
    public int ShieldStrength { get; private set; }
    public bool ShieldActive => IsCelestialPillar && ShieldStrength > 0;
    private float _pillarBaseY;
    private bool _pillarBaseYSet;

    public int CountBossParts(string partKind)
    {
        int count = 0;
        foreach (var part in _parts)
            if (part != null && GodotObject.IsInstanceValid(part) && !part.IsQueuedForDeletion() && part.PartKind == partKind)
                count++;
        return count;
    }

    public void RegisterBossPart(BossPart part)
    {
        if (part != null) _parts.Add(part);
    }

    public void NotifyBossPartDied(BossPart part)
    {
        _parts.Remove(part);
    }

    public void RegisterDestroyerVisual(Node3D visual) => _destroyerVisuals.Add(visual);
    public void RegisterDestroyerHitbox(DestroyerSegmentHitbox hitbox)
    {
        if (hitbox != null) _destroyerHitboxes.Add(hitbox);
    }

    private void ScaleDestroyerSegmentDamage(string difficulty)
    {
        float multiplier = difficulty switch
        {
            "Expert" => 2f * 0.85f,
            "Master" or "Legendary" => 3f * 0.85f,
            _ => 1f,
        };
        foreach (var hitbox in _destroyerHitboxes)
        {
            if (hitbox == null || !GodotObject.IsInstanceValid(hitbox)) continue;
            hitbox.ContactDamage = System.Math.Max(1, (int)System.Math.Round(hitbox.BaseContactDamage * multiplier));
        }
    }

    public void ResetDestroyerTrail()
    {
        ResetMidDestroyerTrail();
    }

    /// <summary>
    /// Vanilla Destroyer body segments have a 1/25 chance to release a Probe when hit
    /// (each body segment can spawn at most one). forceSpawn is used by regression tests.
    /// </summary>
    public bool TrySpawnDestroyerProbeFromHit(DestroyerSegmentHitbox segment, bool forceSpawn)
    {
        if (TypeId != "TheDestroyer" || segment == null || !GodotObject.IsInstanceValid(segment) ||
            segment.IsTail || segment.ProbeSpawned)
            return false;
        if (!forceSpawn && GD.RandRange(0, 24) != 0)
            return false;
        var spawner = MainScene?.SpawnManager;
        if (spawner == null) return false;
        segment.ProbeSpawned = true;
        var probe = spawner.SpawnDestroyerProbe(this, segment.GlobalPosition + Vector3.Up * 0.6f);
        if (probe != null) DestroyerProbesSpawned++;
        return probe != null;
    }

    public void NotifyGolemHeadDestroyed(Vector3 position)
    {
        if (TypeId != "Golem") return;
        DamageImmune = false;
        // Vanilla NPC 249 Golem Head Free has 16000 HP / 32 defense and dontTakeDamage = true.
        MainScene?.SpawnManager?.SpawnGolemHead(this, true, position + Vector3.Up * 0.9f);
        GolemHeadsSpawned++;
        GD.Print("[Boss] Golem head destroyed; body is now vulnerable and the free head continues attacking.");
    }

    /// <summary>
    /// Vanilla Moon Lord death linkage: Head (396) and Hands (397) restore full life and
    /// become invulnerable at 0 HP, each spawning one True Eye (400). Once both hands and
    /// the head are down, the Core (398) becomes vulnerable and enters phase 2.
    /// </summary>
    public void NotifyMoonLordPartDown(MoonLordPart part)
    {
        if (TypeId != "MoonLord" || part == null || _moonLordDeathStarted) return;
        // Vanilla MoonLord_SpawnTrueEyeOfCthulhu(): each new True Eye starts at
        // (HeadLoopTicks - (188 + 400 + 400 * existingEyes)) mod 1200 so the 1200-tick
        // attack cycle is synchronized to the Cosmic Head's global loop timer.
        int existingEyes = CountBossParts("MoonLordTrueEye");
        int headLoopTicks = 0;
        foreach (var candidate in _parts)
        {
            if (candidate is MoonLordPart head && head.IsHead && GodotObject.IsInstanceValid(head))
            {
                headLoopTicks = head.LoopTicks;
                break;
            }
        }
        int startCycleTicks = (headLoopTicks - 588 - 400 * existingEyes) % 1200;
        if (startCycleTicks < 0) startCycleTicks += 1200;
        MainScene?.SpawnManager?.SpawnMoonLordTrueEye(this, part.GlobalPosition, startCycleTicks);
        int downCount = 0;
        foreach (var candidate in _parts)
        {
            if (candidate is MoonLordPart ml && (ml.IsHead || ml.IsHand) && ml.IsDown &&
                GodotObject.IsInstanceValid(ml) && !ml.IsQueuedForDeletion())
                downCount++;
        }
        GD.Print($"[Boss] Moon Lord part down ({downCount}/3); True Eye spawned.");
        if (downCount >= 3 && CurrentPhaseIndex == 0)
        {
            DamageImmune = false;
            EnterPhase(1);
            SoundManager.PlayBossRoar();
            GD.Print("[Boss] Moon Lord core exposed; phase 2 begins!");
        }
    }

    /// <summary>
    /// Vanilla NPC 401 Moon Leech Clot drain: restores up to <paramref name="amount"/> total
    /// living HP to the Moon Lord, distributed in Head -> Core -> left Hand -> right Hand order
    /// (each capped at its missing life). Returns the amount actually healed.
    /// </summary>
    public int HealMoonLordParts(int amount)
    {
        if (TypeId != "MoonLord" || amount <= 0 || _moonLordDeathStarted) return 0;
        MoonLordPart? head = null, leftHand = null, rightHand = null;
        foreach (var candidate in _parts)
        {
            if (candidate is not MoonLordPart ml || !GodotObject.IsInstanceValid(ml)) continue;
            if (ml.IsHead) head = ml;
            else if (ml.IsHand && ml.HandSide < 0) leftHand = ml;
            else if (ml.IsHand && ml.HandSide > 0) rightHand = ml;
        }
        int remaining = amount;
        int healed = 0;
        void HealComponent(HealthComponent? health)
        {
            if (health == null || remaining <= 0) return;
            int missing = System.Math.Max(0, health.MaxHealth - health.CurrentHealth);
            if (missing <= 0) return;
            int add = System.Math.Min(remaining, missing);
            health.Heal(add);
            remaining -= add;
            healed += add;
        }
        HealComponent(head?.Health);
        HealComponent(Health);
        HealComponent(leftHand?.Health);
        HealComponent(rightHand?.Health);
        if (healed > 0)
            GD.Print($"[Boss] Moon Lord absorbed {healed} HP from Moon Leech Clot.");
        return healed;
    }

    private void OnMoonLordCoreDamaged(int damage, Vector3 knockbackDir, float knockbackForce)
    {
        if (TypeId != "MoonLord" || _moonLordDeathStarted || Health == null) return;
        if (Health.CurrentHealth > 0) return;
        // Vanilla checkDead() for NPC 398 starts a 600-tick (10 s) invulnerable death
        // sequence: restore life, ignore damage, then kill the core after the cinematic.
        Health.CurrentHealth = Health.MaxHealth;
        _moonLordDeathStarted = true;
        _moonLordDeathCleared = false;
        _moonLordDeathTimer = 0f;
        DamageImmune = true;
        Velocity = Vector3.Zero;
        foreach (var part in _parts)
            if (part is MoonLordPart ml && GodotObject.IsInstanceValid(ml))
                ml.OnCoreDying();
        SoundManager.PlayBossRoar();
        GD.Print("[Boss] Moon Lord core defeated; 600-tick death sequence started.");
    }

    private bool TickMoonLordDeath(float dt)
    {
        _moonLordDeathTimer += dt;
        GlobalPosition += Vector3.Up * dt * 0.9f;
        MainSprite?.ShowFrame((int)(_moonLordDeathTimer * 10f) % 5);
        if (!_moonLordDeathCleared && _moonLordDeathTimer >= 1f)
        {
            _moonLordDeathCleared = true;
            if (GetTree() != null)
            {
                foreach (Node node in GetTree().GetNodesInGroup("boss_projectile"))
                    if (node is Node3D projectile && GodotObject.IsInstanceValid(projectile))
                        projectile.QueueFree();
                foreach (Node node in GetTree().GetNodesInGroup("phantasmal_deathray"))
                    if (node is Node3D beam && GodotObject.IsInstanceValid(beam))
                        beam.QueueFree();
            }
            foreach (var part in _parts)
                if (part is MoonLordPart { IsTrueEye: true } eye && GodotObject.IsInstanceValid(eye))
                    eye.Dismiss();
        }
        if (_moonLordDeathTimer < MoonLordDeathDurationSeconds) return false;
        _moonLordDeathStarted = false;
        if (Health != null)
        {
            DamageImmune = false;
            Health.CurrentHealth = 0;
            Health.Kill();
        }
        else
        {
            OnDeath();
        }
        return true;
    }

    public void NotifyCultistCloneHit(CultistClone clone)
    {
        if (clone == null) return;
        bool natural = clone.NaturalClone;
        _cultistClones.Remove(clone);
        _parts.Remove(clone);
        if (natural)
            HandleNaturalCultistCloneHit(clone);
    }

    public int PlanteraHooksAnchoredCount
    {
        get
        {
            int count = 0;
            foreach (var part in _parts)
                if (part is PlanteraAppendage { IsHook: true, HookAnchored: true } hook && GodotObject.IsInstanceValid(hook))
                    count++;
            return count;
        }
    }

    public bool TryGetPlanteraHookCenter(out Vector3 center)
    {
        center = Vector3.Zero;
        int count = 0;
        foreach (var part in _parts)
        {
            if (part is PlanteraAppendage { IsHook: true, HookAnchored: true } hook && GodotObject.IsInstanceValid(hook))
            {
                center += hook.HookAnchor;
                count++;
            }
        }
        if (count == 0) return false;
        center /= count;
        return true;
    }

    private void SpawnPlanteraTentacles()
    {
        if (TypeId != "Plantera") return;
        var spawner = MainScene?.SpawnManager;
        if (spawner == null) return;
        const int count = 8;
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.Tau / count;
            Vector3 pos = GlobalPosition + new Vector3(Mathf.Cos(angle) * 2.8f, -0.4f, Mathf.Sin(angle) * 2.8f);
            spawner.SpawnPlanteraTentacle(this, i, pos);
        }
        GD.Print("[Boss] Plantera spawned 8 phase-2 tentacles.");
    }

    /// <summary>Teleport the boss together with all independent parts (used by showcase/tests).</summary>
    public void TeleportWithParts(Vector3 newPosition)
    {
        Vector3 delta = newPosition - GlobalPosition;
        GlobalPosition = newPosition;
        Velocity = Vector3.Zero;
        foreach (var part in _parts)
        {
            if (part != null && GodotObject.IsInstanceValid(part))
                part.GlobalPosition += delta;
        }
    }

    public void ResetDestroyerProbesForTest()
    {
        foreach (var hitbox in _destroyerHitboxes)
            if (hitbox != null && GodotObject.IsInstanceValid(hitbox)) hitbox.ProbeSpawned = false;
    }

    public void RegisterCreeper(ComBossMinion creeper)
    {
        if (creeper != null) _creepers.Add(creeper);
    }

    public void NotifyCreeperDied(ComBossMinion creeper)
    {
        _creepers.Remove(creeper);
        if (TypeId == "BrainOfCthulhu" && !IsDead && CreepersAlive == 0 && CurrentPhaseIndex == 0)
        {
            DamageImmune = false;
            EnterPhase(1);
            SoundManager.PlayBossRoar();
            GD.Print("[Boss] Brain of Cthulhu is now vulnerable!");
        }
    }

    internal void EnterPhase(int index)
    {
        if (Phases.Length == 0) return;
        index = System.Math.Clamp(index, 0, Phases.Length - 1);
        if (index == CurrentPhaseIndex) return;
        CurrentPhaseIndex = index;
        OnPhaseChanged(index);
        EmitSignal(SignalName.PhaseChanged, index, Phases[index].Name);
    }

    protected Main? MainScene => GetTree()?.CurrentScene as Main;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (TypeId == "Betsy" && !IsDead)
            UpdateBetsyWings();
        if (TypeId == "PirateShip" && !IsDead)
            UpdatePirateShipBillboard();
        if (TypeId == "Deerclops")
            UpdateDeerclopsShake((float)delta);
    }

    public override void _ExitTree()
    {
        ResetDeerclopsShakeCamera();
        CleanupPreHardmodeBoss();
        CleanupMidHardmodeBoss();
        base._ExitTree();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        EnsureComInitialized();
        if (_moonLordDeathStarted)
        {
            if (TickMoonLordDeath(dt)) return;
            base._PhysicsProcess(delta);
            return;
        }
        if (!IsDead && Player != null && GodotObject.IsInstanceValid(Player))
            ProcessBossSpecialBehavior(dt);

        base._PhysicsProcess(delta);
        if (IsDead) return;

        UpdateDestroyerVisuals();
        CheckPhaseTransition();
    }

    private void EnsureComInitialized()
    {
        if (_comInitialized) return;
        _comInitialized = true;
        InitializePreHardmodeBoss();
        InitializeMidHardmodeBoss();
        if (TypeId == "DukeFishron")
        {
            CaptureDukeBaseStats();
            _dukeState = 0;
            _dukeStateTimer = 0f;
            _dukeAttackCounter = 0;
            RefreshDukeHoverSide();
        }
        if (TypeId == "EmpressOfLight")
        {
            CaptureEmpressBaseStats();
            _empressState = 0;
            _empressStateTimer = 0f;
            _empressAttackCounter = 0;
            _empressPhase2 = false;
            _empressGenuinelyEnraged = EmpressShouldEnrage();
            MainSprite?.ShowFrame(0);
        }
        if (TypeId == "Betsy")
        {
            CollisionMask = 0;
            CollisionLayer = 1;
            CaptureBetsyBaseStats();
            _betsyState = 0;
            _betsyStateTimer = 0f;
            _betsyAttackIndex = 0;
            _betsyVelocity = Vector3.Zero;
            _betsyFacing = FlatTowardPlayer();
            _betsySubPhase = 0;
            _betsySubTimer = 0;
            _betsyFlameSpawned = false;
            _betsyFireballsThisVolley = 0;
            _betsyLastFrame = -1;
            _betsyWingFrame = -1;
            SetupBetsyWings();
            UpdateBetsyWings();
            MainSprite?.ShowFrame(0);
        }
        if (IsMoonEventBoss)
        {
            InitializeMoonEventBoss();
        }
        if (TypeId == "MartianSaucer")
        {
            InitializeMartianSaucer();
        }
        if (TypeId == "PirateShip")
        {
            InitializePirateShip();
        }
        if (TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3")
        {
            CollisionMask = 0;
            CollisionLayer = 1;
            _dd2BossClock = 0f;
            _dd2BossCastTimer = 1.8f;
            _dd2BossAttackIndex = 0;
            _dd2BossDustTimer = 0f;
            Dd2BossAttacks = 0;
            Dd2BossSummons = 0;
            Dd2BossProjectilesSpawned = 0;
            Dd2BossHurtSoundCount = 0;
            Dd2BossDeathSoundCount = 0;
            Dd2BossAttackSoundCount = 0;
            Dd2BossDustBurstsSpawned = 0;
            LastDd2BossAttack = string.Empty;
            MainSprite?.ShowFrame(0);
        }
        if (TypeId == "Deerclops")
        {
            // AI_123 is driven kinematically in 3D with real voxel terrain collision/jumping
            // (collision stays enabled for hittability).
            CollisionMask = 0;
            CollisionLayer = 1;
            CaptureDeerclopsBaseStats();
            _deerState = 0;
            _deerStateTimer = 0f;
            _deerCloseSpikeCount = 0;
            _deerFadeCharge = 0f;
            _deerShadowClock = 0f;
            _deerVelocity = Vector3.Zero;
            _deerGrounded = false;
            _deerHome = GlobalPosition;
            _deerHomeSet = true;
            _deerLastFrame = 0;
            SetupDeerclopsAura();
            MainSprite?.ShowFrame(0);
        }
        if (TypeId == "QueenSlime")
        {
            // AI_121 is driven kinematically in 3D; do not let MoveAndSlide push the
            // body off our pseudo-ground plane (it stays on physics layer 1 for hits).
            CollisionMask = 0;
            CollisionLayer = 1;
            CaptureQueenSlimeBaseStats();
            _queenState = 0;
            _queenStateTimer = -100f / 60f;
            _queenSubState = 0;
            _queenTeleportCharge = 0f;
            _queenPhase2 = false;
            _queenMinionHealthMarker = Health?.MaxHealth ?? 18000;
            _queenVelocity = Vector3.Zero;
            _queenHopChargeTicks = 0f;
            SetupQueenSlimeAttachments();
            MainSprite?.ShowFrame(0);
            _queenLastFrame = 0;
        }
        if (IsCelestialPillar)
        {
            ShieldStrength = MaxShieldStrength;
            DamageImmune = true;
            _pillarBaseY = GlobalPosition.Y;
            _pillarBaseYSet = true;
        }
        if (TypeId == "BrainOfCthulhu")
        {
            // Creepers and mirror illusions are initialized by InitializePreHardmodeBoss().
        }
        else if (TypeId == "TheDestroyer" && _destroyerVisuals.Count > 0)
        {
            ResetDestroyerTrail();
        }
        else if (TypeId == "SkeletronPrime")
        {
            var spawner = MainScene?.SpawnManager;
            if (spawner != null)
            {
                string[] kinds = ["Cannon", "Saw", "Vice", "Laser"];
                for (int i = 0; i < kinds.Length; i++)
                {
                    Vector3 offset = kinds[i] switch
                    {
                        "Cannon" => new Vector3(2.5f, 0.5f, 0f),
                        "Saw" => new Vector3(-2.5f, 0.5f, 0f),
                        "Vice" => new Vector3(1.9f, -1.25f, 0f),
                        _ => new Vector3(-1.9f, -1.25f, 0f),
                    };
                    spawner.SpawnPrimeArm(this, kinds[i], i, GlobalPosition + offset);
                }
            }
        }
        else if (TypeId == "Plantera")
        {
            var spawner = MainScene?.SpawnManager;
            if (spawner != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    float angle = i * Mathf.Tau / 3f;
                    Vector3 pos = GlobalPosition + new Vector3(Mathf.Cos(angle) * 3.2f, 0.7f, Mathf.Sin(angle) * 3.2f);
                    spawner.SpawnPlanteraHook(this, i, pos);
                }
            }
        }
        else if (TypeId == "Golem")
        {
            var spawner = MainScene?.SpawnManager;
            if (spawner != null)
            {
                var head = spawner.SpawnGolemHead(this, false, GlobalPosition + Vector3.Up * 1.45f);
                spawner.SpawnGolemFist(this, true, GlobalPosition + new Vector3(-2.3f, 0.05f, 0f));
                spawner.SpawnGolemFist(this, false, GlobalPosition + new Vector3(2.3f, 0.05f, 0f));
                // Vanilla Golem's body is immune while its attached head lives.
                if (head != null) DamageImmune = true;
            }
        }
        else if (TypeId == "MoonLord")
        {
            var legacyModel = GetNodeOrNull<Node3D>("Model");
            if (legacyModel != null) legacyModel.Visible = false;
            if (HitCollider?.Shape is SphereShape3D coreShape) coreShape.Radius = 1.4f;

            var coreSprite = new Hd2dSprite
            {
                Name = "MoonLordCoreSprite",
                SpriteName = "NPC_398",
                TotalFrames = 5,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.055f,
                BottomOffsetY = -82f * 0.055f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(coreSprite);
            MainSprite = coreSprite;
            BodyMesh = coreSprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
            if (BossModel3D.AttachPartModel(this, "MoonLordCore", 1.0f) is { } coreModel)
            {
                coreModel.Position = new Vector3(0f, -1.7f, 0f);
                coreSprite.SuppressMesh = true;
            }

            DamageImmune = true;
            var spawner = MainScene?.SpawnManager;
            if (spawner != null)
            {
                spawner.SpawnMoonLordHand(this, false, GlobalPosition + new Vector3(-4.9f, 1.05f, 0f));
                spawner.SpawnMoonLordHand(this, true, GlobalPosition + new Vector3(4.9f, 1.05f, 0f));
                spawner.SpawnMoonLordHead(this, GlobalPosition + new Vector3(0f, 4.85f, 0f));
            }
        }
    }

    private void UpdateDestroyerVisuals()
    {
        UpdateMidDestroyerVisuals();
    }

    private void SpawnHazard(Vector3 origin, Vector3 velocity, Color color, int damage, float radius = 0.35f, float life = 5f)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        float difficultyScale = main.WorldDifficulty switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        int scaledDamage = System.Math.Max(1, (int)System.Math.Round(damage * difficultyScale));
        if (main.SpawnManager != null)
            main.SpawnManager.SpawnHostileProjectile(origin, velocity, color, scaledDamage, radius, life, Player);
    }

    private void SpawnAimedHazard(Color color, float speed, int damage, float radius = 0.35f, float spreadRadians = 0f)
    {
        if (Player == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.7f - origin);
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        if (spreadRadians != 0f)
            dir = dir.Rotated(Vector3.Up, spreadRadians);
        SpawnHazard(origin, dir * speed, color, damage, radius);
    }

    private void SpawnSpreadHazard(Color color, int count, float speed, int damage, float radius, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = count <= 1 ? 0f : (i - (count - 1) * 0.5f) * spread;
            SpawnAimedHazard(color, speed, damage, radius, angle);
        }
    }

    private void TeleportNearPlayer(float height = 4.5f, float radius = 5f)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float angle = (float)GD.RandRange(0, Mathf.Tau);
        Vector3 pos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
        GlobalPosition = pos;
        Velocity = Vector3.Zero;
    }

    private void ProcessBossSpecialBehavior(float dt)
    {
        _specialTimer += dt;
        if (IsPreHardmodeVanillaBoss)
        {
            TickPreHardmodeBoss(dt);
            return;
        }
        if (IsMidHardmodeVanillaBoss)
        {
            TickMidHardmodeBoss(dt);
            return;
        }

        if (IsCelestialPillar)
        {
            TickCelestialPillarEndgame(dt);
            return;
        }

        if (TypeId == "EyeOfCthulhu")
        {
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
                return;
            }

            // Hover & track player altitude gently
            float desiredY = Player.GlobalPosition.Y + (CurrentPhaseIndex == 0 ? 4.0f : 2.2f);
            float dy = desiredY - GlobalPosition.Y;
            Velocity = new Vector3(Velocity.X, Mathf.Clamp(dy * 2.4f, -4f, 4f), Velocity.Z);

            if (CurrentPhaseIndex == 0 && _specialTimer >= 5.5f)
            {
                _specialTimer = 0f;
                var main = GetTree()?.CurrentScene as Main;
                main?.SpawnManager?.SpawnMinion("DemonEye", GlobalPosition + Vector3.Down * 0.8f);
            }
            else if (CurrentPhaseIndex >= 1 && _specialTimer >= 2.6f)
            {
                // Phase 2 enraged lunge dash toward player!
                _specialTimer = 0f;
                _dashTimer = 0.55f;
                Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.6f - GlobalPosition).Normalized();
                _dashVelocity = dir * (MoveSpeed * 2.4f);
            }
        }
        else if (TypeId == "KingSlime")
        {
            // Vanilla King Slime: high jumps toward the player, teleports when far away,
            // and spawns slimes while fighting.
            float distance = GlobalPosition.DistanceTo(Player.GlobalPosition);
            if (distance > 24f && _specialTimer >= 2.2f)
            {
                _specialTimer = 0f;
                TeleportNearPlayer(3.0f, 7.0f);
            }
            else if (IsOnFloor() && _specialTimer >= 2.8f)
            {
                _specialTimer = 0f;
                Vector3 toPlayer = (Player.GlobalPosition - GlobalPosition);
                toPlayer.Y = 0;
                if (toPlayer.LengthSquared() > 0.01f)
                    toPlayer = toPlayer.Normalized();
                Velocity = toPlayer * (MoveSpeed * 1.9f) + Vector3.Up * 9.5f;
            }
            _hazardTimer += dt;
            if (_hazardTimer >= 4.5f)
            {
                _hazardTimer = 0f;
                MainScene?.SpawnManager?.SpawnMinion("BlueSlime", GlobalPosition + new Vector3((float)GD.RandRange(-1.5, 1.5), 1.0f, (float)GD.RandRange(-1.5, 1.5)));
            }
        }
        else if (TypeId == "Skeletron")
        {
            float desiredY = Player.GlobalPosition.Y + (CurrentPhaseIndex == 0 ? 4.2f : 1.6f);
            float dy = desiredY - GlobalPosition.Y;
            Velocity = new Vector3(Velocity.X, Mathf.Clamp(dy * 2.6f, -5f, 5f), Velocity.Z);
            if (CurrentPhaseIndex >= 1)
            {
                // Phase 2 iconic spinning skull rotation + fast rush + homing skull barrage.
                var model = GetNodeOrNull<Node3D>("Model");
                if (model != null) model.RotateZ(dt * 9.0f);
                _hazardTimer += dt;
                if (_hazardTimer >= 1.6f)
                {
                    _hazardTimer = 0f;
                    SpawnSpreadHazard(new Color(0.72f, 0.78f, 0.95f), 3, 9.5f, 25, 0.38f, 0.24f);
                }
            }
        }
        else if (TypeId == "WallOfFlesh")
        {
            Vector3 target = Player.GlobalPosition + new Vector3(0f, 1.2f, 0f);
            Vector3 toTarget = target - GlobalPosition;
            float speed = MoveSpeed * (CurrentPhaseIndex > 0 ? 1.35f : 1f);
            Velocity = toTarget.LengthSquared() > 0.01f ? toTarget.Normalized() * speed : Vector3.Zero;
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 1.05f : 1.8f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(1f, 0.24f, 0.28f), CurrentPhaseIndex > 0 ? 4 : 2, 10f, 30, 0.4f, 0.22f);
            }
        }
        else if (TypeId == "MoonLord")
        {
            // NPC 398 follows the player with a +130 px vertical offset; direct 3D
            // position smoothing lets the core hover on all axes (Entity._PhysicsProcess
            // flattens Y velocity for flying entities).
            Vector3 target = Player.GlobalPosition + new Vector3(0f,
                4.2f + Mathf.Sin(_specialTimer * 1.4f) * 0.35f, 0f);
            Vector3 delta = target - GlobalPosition;
            if (delta.LengthSquared() > 0.01f)
                GlobalPosition += delta.Normalized() * Mathf.Min(MoveSpeed, delta.Length() * 2.2f) * dt;
            Velocity = Vector3.Zero;
            if (CurrentPhaseIndex == 0)
                MainSprite?.ShowFrame(0);
            else
                MainSprite?.ShowFrame(1 + (int)(_specialTimer * 8f) % 4);
        }
        else if (TypeId == "DukeFishron")
        {
            TickDukeEndgame(dt);
        }
        else if (TypeId == "EmpressOfLight")
        {
            TickEmpressOfLight(dt);
        }
        else if (TypeId == "QueenSlime")
        {
            TickQueenSlime(dt);
        }
        else if (TypeId == "Deerclops")
        {
            TickDeerclops(dt);
        }
        else if (TypeId == "Betsy")
        {
            TickBetsy(dt);
        }
        else if (TypeId == "MartianSaucer")
        {
            TickMartianSaucer(dt);
        }
        else if (TypeId == "PirateShip")
        {
            TickPirateShip(dt);
        }
        else if (IsMoonEventBoss)
        {
            TickMoonEventBoss(dt);
        }
        else if (TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3")
        {
            TickOldOnesArmyBoss(dt);
        }
        else if (TypeId == "BrainOfCthulhu")
        {
            int frame = CurrentPhaseIndex == 0 ? (int)(_specialTimer * 5f) % 4 : 4 + (int)(_specialTimer * 7f) % 4;
            MainSprite?.ShowFrame(frame);
            Vector3 hover = Player.GlobalPosition + new Vector3(Mathf.Sin(_specialTimer * 1.3f) * 4.8f, 3.1f + Mathf.Sin(_specialTimer * 2.0f) * 1.2f, Mathf.Cos(_specialTimer * 1.3f) * 4.8f);
            if (CurrentPhaseIndex == 0)
            {
                Vector3 toHover = hover - GlobalPosition;
                Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(MoveSpeed, toHover.Length() * 2f) : Vector3.Zero;
                if (_specialTimer >= 4.2f)
                {
                    _specialTimer = 0f;
                    TeleportNearPlayer(4.2f, 5.5f);
                }
            }
            else if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
            }
            else if (_specialTimer % 1.7f < 0.05f)
            {
                Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition).Normalized();
                _dashVelocity = dir * (MoveSpeed * 2.4f);
                _dashTimer = 0.45f;
            }
            else
            {
                Vector3 toHover = hover - GlobalPosition;
                Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * (MoveSpeed * 1.4f) : Vector3.Zero;
            }
        }
        else if (TypeId == "QueenBee")
        {
            MainSprite?.ShowFrame((int)(_specialTimer * 10f) % 12);
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
            }
            else
            {
                Vector3 hover = Player.GlobalPosition + new Vector3(Mathf.Sin(_specialTimer * 1.2f) * 5.2f, 4.0f + Mathf.Sin(_specialTimer * 2.2f) * 1.3f, Mathf.Cos(_specialTimer * 1.2f) * 5.2f);
                Vector3 toHover = hover - GlobalPosition;
                Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(MoveSpeed * 1.5f, toHover.Length() * 2.5f) : Vector3.Zero;
                float chargeInterval = CurrentPhaseIndex > 0 ? 2.0f : 3.0f;
                if (_specialTimer >= chargeInterval)
                {
                    _specialTimer = 0f;
                    Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition).Normalized();
                    _dashVelocity = dir * (MoveSpeed * 2.5f);
                    _dashTimer = 0.55f;
                }
            }
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 1.1f : 1.8f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(1f, 0.78f, 0.18f), CurrentPhaseIndex > 0 ? 5 : 3, 8.5f, 22, 0.28f, 0.22f);
            }
        }
        else if (TypeId == "Retinazer")
        {
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            Vector3 hover = Player.GlobalPosition + new Vector3(4.4f + Mathf.Sin(_specialTimer * 1.4f) * 1.1f, 4.3f + Mathf.Sin(_specialTimer * 1.9f) * 1.2f, -1.4f + Mathf.Cos(_specialTimer * 1.1f) * 2.2f);
            Vector3 toHover = hover - GlobalPosition;
            Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(MoveSpeed * 1.6f, toHover.Length() * 3.0f) : Vector3.Zero;
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 1.15f : 2.2f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(1f, 0.25f, 0.35f), CurrentPhaseIndex > 0 ? 3 : 1, 13f, 26, 0.32f, 0.16f);
            }
        }
        else if (TypeId == "Spazmatism")
        {
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
            }
            else
            {
                Vector3 hover = Player.GlobalPosition + new Vector3(-4.4f + Mathf.Sin(_specialTimer * 1.3f) * 1.1f, 3.8f + Mathf.Sin(_specialTimer * 1.8f) * 1.3f, -1.4f + Mathf.Cos(_specialTimer * 1.2f) * 2.2f);
                Vector3 toHover = hover - GlobalPosition;
                Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(MoveSpeed * 1.5f, toHover.Length() * 3.0f) : Vector3.Zero;
                if (CurrentPhaseIndex > 0 && _specialTimer >= 2.4f)
                {
                    _specialTimer = 0f;
                    Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition).Normalized();
                    _dashVelocity = dir * (MoveSpeed * 2.6f);
                    _dashTimer = 0.55f;
                }
            }
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 1.35f : 2.4f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(0.35f, 0.95f, 0.3f), CurrentPhaseIndex > 0 ? 3 : 1, 11f, 28, 0.42f, 0.2f);
            }
        }
        else if (TypeId == "TheDestroyer")
        {
            Vector3 target = Player.GlobalPosition + new Vector3(Mathf.Sin(_specialTimer * 1.8f) * 4.0f, 1.2f + Mathf.Sin(_specialTimer * 2.5f) * 1.2f, Mathf.Cos(_specialTimer * 1.5f) * 4.0f);
            Vector3 dir = target - GlobalPosition;
            Vector3 desired = dir.LengthSquared() > 0.01f ? dir.Normalized() * MoveSpeed : Vector3.Zero;
            Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 2.4f));
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 0.75f : 1.6f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(1f, 0.46f, 0.16f), CurrentPhaseIndex > 0 ? 3 : 1, 13f, 24, 0.34f, 0.18f);
            }
        }
        else if (TypeId == "SkeletronPrime")
        {
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            Vector3 hover = Player.GlobalPosition + new Vector3(Mathf.Sin(_specialTimer * 0.9f) * 5.0f, 4.6f + Mathf.Sin(_specialTimer * 1.7f) * 1.4f, Mathf.Cos(_specialTimer * 0.9f) * 5.0f);
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                Velocity = _dashVelocity;
            }
            else
            {
                Vector3 toHover = hover - GlobalPosition;
                Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(MoveSpeed * 1.4f, toHover.Length() * 2.5f) : Vector3.Zero;
            }
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 1.1f : 1.9f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(0.95f, 0.55f, 0.25f), CurrentPhaseIndex > 0 ? 4 : 2, 10.5f, 25, 0.4f, 0.24f);
            }
        }
        else if (TypeId == "Plantera")
        {
            MainSprite?.ShowFrame(CurrentPhaseIndex == 0 ? (int)(_specialTimer * 6f) % 4 : 4 + (int)(_specialTimer * 7f) % 4);
            Vector3 hover;
            if (TryGetPlanteraHookCenter(out Vector3 hookCenter))
            {
                hover = hookCenter + new Vector3(
                    Mathf.Cos(_specialTimer * 1.0f) * 1.1f,
                    1.8f + Mathf.Sin(_specialTimer * 2.0f) * 0.6f,
                    Mathf.Sin(_specialTimer * 1.0f) * 1.1f);
            }
            else
            {
                hover = Player.GlobalPosition + new Vector3(Mathf.Cos(_specialTimer * 1.0f) * 5.2f, 2.8f + Mathf.Sin(_specialTimer * 2.0f) * 1.0f, Mathf.Sin(_specialTimer * 1.0f) * 5.2f);
            }
            Vector3 toHover = hover - GlobalPosition;
            float speed = MoveSpeed * (CurrentPhaseIndex > 0 ? 1.5f : 1.0f);
            Velocity = toHover.LengthSquared() > 0.01f ? toHover.Normalized() * Mathf.Min(speed * 1.4f, toHover.Length() * 2.2f) : Vector3.Zero;
            _hazardTimer += dt;
            float shootInterval = CurrentPhaseIndex > 0 ? 0.8f : 1.5f;
            if (_hazardTimer >= shootInterval)
            {
                _hazardTimer = 0f;
                SpawnSpreadHazard(new Color(0.35f, 0.85f, 0.22f), CurrentPhaseIndex > 0 ? 4 : 2, 9.5f, 22, 0.36f, 0.3f);
            }
        }
        else if (TypeId == "Golem")
        {
            MainSprite?.ShowFrame(CurrentPhaseIndex == 0 ? 0 : 2);
            if (IsOnFloor())
            {
                if (_specialTimer >= (CurrentPhaseIndex > 0 ? 2.0f : 3.0f))
                {
                    _specialTimer = 0f;
                    Vector3 flat = Player.GlobalPosition - GlobalPosition;
                    flat.Y = 0f;
                    if (flat.LengthSquared() > 0.01f) flat = flat.Normalized();
                    Velocity = flat * (MoveSpeed * 1.6f) + Vector3.Up * (CurrentPhaseIndex > 0 ? 10.5f : 8.8f);
                }
                else
                {
                    Velocity = new Vector3(Velocity.X * 0.85f, Velocity.Y, Velocity.Z * 0.85f);
                }
            }
        }
        else if (TypeId == "LunaticCultist")
        {
            TickCultistEndgame(dt);
        }
    }

    private void PerformNextCultistAttack()
    {
        if (_cultistRitualActive || IsDead) return;
        int slot = _cultistAttackCycle % 6;
        _cultistAttackCycle++;
        if (slot == 5)
        {
            StartCultistCloneRitual();
            return;
        }
        string[] attacks = ["Fireball", "IceMist", "Lightning", "AncientLight", "AncientDoom"];
        ForceCultistAttack(attacks[slot]);
    }

    /// <summary>Force one of the vanilla Cultist attack patterns (used by the attack cycle and tests).</summary>
    public void ForceCultistAttack(string kind)
    {
        if (TypeId != "LunaticCultist" || IsDead) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (kind == "CloneRitual")
        {
            StartCultistCloneRitual();
            return;
        }
        CancelCultistNaturalStateForForceAttack();
        LastCultistAttack = kind;
        CultistAttackCount++;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        switch (kind)
        {
            case "Fireball":
                SpawnSpreadHazard(new Color(1f, 0.32f, 0.12f), 3, 9.5f, 30, 0.4f, 0.22f);
                break;
            case "IceMist":
                SpawnSpreadHazard(new Color(0.62f, 0.9f, 1f), 5, 7.6f, 25, 0.34f, 0.25f);
                break;
            case "Lightning":
                SpawnSpreadHazard(new Color(0.68f, 0.42f, 1f), 3, 13.5f, 32, 0.3f, 0.18f);
                SpawnHazard(target, Vector3.Zero, new Color(0.72f, 0.5f, 1f), 30, 1.25f, 0.55f);
                break;
            case "AncientLight":
                SpawnSpreadHazard(new Color(1f, 0.9f, 0.42f), 5, 8.8f, 28, 0.32f, 0.42f);
                break;
            case "AncientDoom":
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.Tau / 4f + _specialTimer * 0.4f;
                    Vector3 pos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 4.2f, 1.6f + (i % 2) * 0.9f, Mathf.Sin(angle) * 4.2f);
                    Vector3 inward = (target - pos);
                    if (inward.LengthSquared() < 0.001f) inward = Vector3.Forward;
                    SpawnHazard(pos, inward.Normalized() * 6.2f, new Color(0.42f, 0.2f, 0.72f), 30, 0.42f, 4.5f);
                }
                break;
        }
    }

    public void StartCultistCloneRitual()
    {
        if (TypeId != "LunaticCultist" || IsDead || _cultistRitualActive) return;
        CleanupCultistNaturalRitualForLegacyHook();
        var main = MainScene;
        var player = Player ?? main?.Player;
        if (main?.SpawnManager == null || player == null) return;
        LastCultistAttack = "CloneRitual";
        CultistAttackCount++;
        _cultistRitualActive = true;
        _cultistRitualTimer = 0f;
        _cultistDragonSpawned = false;
        _cultistAttackTimer = 0f;
        Velocity = Vector3.Zero;
        Vector3 center = player.GlobalPosition + new Vector3(0f, 2.6f, 0f);
        float radius = 5.2f;
        const int slots = 4;
        int realSlot = GD.RandRange(0, slots - 1);
        for (int i = 0; i < slots; i++)
        {
            float angle = -Mathf.Pi / 2f + i * Mathf.Tau / slots;
            Vector3 pos = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            if (i == realSlot)
            {
                GlobalPosition = pos;
            }
            else
            {
                var clone = main.SpawnManager.SpawnCultistClone(this, i, pos);
                if (clone != null) _cultistClones.Add(clone);
            }
        }
        GD.Print("[Boss] Lunatic Cultist started clone ritual.");
    }

    private void TickCultistCloneRitual(float dt)
    {
        MainSprite?.ShowFrame((int)(_specialTimer * 9f) % 16);
        Velocity = Vector3.Zero;
        _cultistRitualTimer += dt;
        if (!_cultistDragonSpawned && _cultistRitualTimer >= 4.6f)
        {
            _cultistDragonSpawned = true;
            var spawner = MainScene?.SpawnManager;
            var player = Player ?? MainScene?.Player;
            if (spawner != null && player != null)
            {
                spawner.SpawnCultistDragon(this, player.GlobalPosition + new Vector3(0f, 4.5f, -6f));
                GD.Print("[Boss] Clone ritual completed; Phantasm Dragon summoned.");
            }
        }
        if (_cultistRitualTimer >= 5.2f)
            EndCultistCloneRitual(false);
    }

    /// <summary>
    /// Vanilla lunar pillar shield: each fallen enemy of the pillar's faction removes
    /// one shield point (100 total). The pillar is immune until the shield reaches 0.
    /// </summary>
    public bool DepletePillarShield(int amount = 1)
    {
        if (!IsCelestialPillar || IsDead || amount <= 0 || ShieldStrength <= 0) return false;
        int before = ShieldStrength;
        ShieldStrength = Mathf.Clamp(ShieldStrength - amount, 0, MaxShieldStrength);
        if (ShieldStrength == 0)
        {
            DamageImmune = false;
            SoundManager.PlayBossRoar();
            GD.Print($"[Boss] {TypeId} shield shattered!");
        }
        return ShieldStrength != before;
    }

    public void EndCultistCloneRitual(bool interruptedByHit)
    {
        if (!_cultistRitualActive) return;
        _cultistRitualActive = false;
        _cultistRitualTimer = 0f;
        foreach (var clone in _cultistClones)
        {
            if (clone != null && GodotObject.IsInstanceValid(clone))
            {
                _parts.Remove(clone);
                clone.Dismiss();
            }
        }
        _cultistClones.Clear();
        _cultistAttackTimer = 0f;
        if (interruptedByHit)
            GD.Print("[Boss] Lunatic Cultist clone ritual interrupted by a hit on the real Cultist.");
    }
    // ── Duke Fishron (NPC 370) vanilla AI_069 ─────────────────────────

    private void CaptureDukeBaseStats()
    {
        if (_dukeStatsCaptured) return;
        _dukeStatsCaptured = true;
        _dukeBaseDamage = ContactDamage;
        _dukeBaseDefense = Health?.Defense ?? 0;
    }

    private bool DukeIsExpertMode() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private void RefreshDukeHoverSide()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float dx = GlobalPosition.X - Player.GlobalPosition.X;
        _dukeSideOffset = (dx >= 0f ? 1f : -1f) * 5.8f;
    }

    private Vector3 DukeHoverTargetPoint()
    {
        Vector3 playerPos = Player?.GlobalPosition ?? GlobalPosition;
        return playerPos + new Vector3(_dukeSideOffset, 3.2f + Mathf.Sin(_dukeStateTimer * 2.2f) * 0.35f, 0f);
    }

    private void MoveDukeToward(Vector3 target, float speed, float accel, float dt)
    {
        Vector3 to = target - GlobalPosition;
        Vector3 desired = to.LengthSquared() > 0.0001f
            ? to.Normalized() * Mathf.Min(speed, to.Length() * 2.5f)
            : Vector3.Zero;
        _dukeVelocity = _dukeVelocity.Lerp(desired, 1f - Mathf.Exp(-Mathf.Max(0.1f, accel) * dt));
        GlobalPosition += _dukeVelocity * dt;
        Velocity = Vector3.Zero;
    }

    private void AnimateDukeSwim(float dt)
    {
        _dukeAnimClock += dt * (DukeIsExpertMode() ? 14f : 12f);
        int frame = ((int)_dukeAnimClock) % 6;
        MainSprite?.ShowFrame(frame);
    }

    private void EnterDukeState(int state, string attackName = "")
    {
        _dukeState = state;
        _dukeStateTimer = 0f;
        _dukeSpawnTimer = 0f;
        _dukeRingTimer = 0f;
        _dukeRingIndex = 0;
        _dukeHazardFired = false;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastDukeAttack = attackName;
            DukeAttackCount++;
        }
        if (state is 0 or 5 or 10)
            RefreshDukeHoverSide();
    }

    private void StartDukeDash(int nextState)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool expert = DukeIsExpertMode();
        if (nextState is 1 or 6)
            _dukeAttackCounter += 2;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        float dashSpeed = nextState switch
        {
            11 => MoveSpeed * 3.6f, // vanilla 27 vs 7.5 hover speed
            6 => MoveSpeed * (expert ? 2.85f : 2.4f), // vanilla 21 Expert / 16-17 Classic
            _ => MoveSpeed * (expert ? 2.3f : 2.15f), // vanilla 17 Expert / 16 Classic
        };
        _dukeVelocity = dir * dashSpeed;
        EnterDukeState(nextState, "Dash");
    }

    private void SpawnDukeBubble()
    {
        if (Player == null || MainScene?.SpawnManager == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.8f - origin);
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        Vector3 velocity = (dir + new Vector3(
            (GD.Randf() - 0.5f) * 0.16f,
            (GD.Randf() - 0.5f) * 0.1f,
            (GD.Randf() - 0.5f) * 0.16f)).Normalized() * 7.5f;
        var bubble = SpawnDukeHazard(origin, velocity, new Color(0.25f, 0.85f, 0.95f), 80, 0.5f, 4f,
            "NPC_371", 2, 0.035f, 10f);
        if (bubble != null) DukeBubblesSpawned++;
    }

    private void SpawnDukeVortexBubble()
    {
        if (MainScene?.SpawnManager == null) return;
        float angle = _dukeRingIndex * Mathf.Tau / 8f;
        _dukeRingIndex++;
        Vector3 dir = new(Mathf.Cos(angle), 0.18f, Mathf.Sin(angle));
        Vector3 origin = GlobalPosition + Vector3.Up * 0.3f + dir * 1.35f;
        Vector3 tangent = new(-dir.Z, 0f, dir.X);
        Vector3 velocity = (dir * 3.2f + tangent * 2.2f).Normalized() * 6.5f;
        var bubble = SpawnDukeHazard(origin, velocity, new Color(0.25f, 0.85f, 0.95f), 80, 0.45f, 4f,
            "NPC_371", 2, 0.035f, 10f);
        if (bubble != null) DukeBubblesSpawned++;
    }

    private void SpawnDukeSharknadoPair()
    {
        if (MainScene?.SpawnManager == null) return;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Vector3 origin = GlobalPosition + new Vector3(side * 3.2f, -0.4f, 0f);
            Vector3 velocity = new(side * 2f, 2.5f, 0f);
            var hazard = SpawnDukeHazard(origin, velocity, new Color(0.25f, 0.72f, 1f), 60, 0.85f, 4f,
                "Projectile_385", 3, 0.05f, 12f);
            if (hazard != null)
            {
                // Vanilla 384 Sharknado AI_64 starts at ai[0]=16, ai[1]=15 (3 Sharkrons).
                hazard.ConfigureDukeTornado(1, 16, 15);
                DukeTornadoesSpawned++;
            }
        }
    }

    private void SpawnDukeCthulhunado()
    {
        if (MainScene?.SpawnManager == null || Player == null) return;
        // Vanilla Cthulhunado (Projectile 386) is a large persistent water vortex. In 3D it
        // appears just in front of the player as a one-hit hostile hazard with the authentic
        // 6-frame Projectile_386 sprite.
        Vector3 center = Player.GlobalPosition + new Vector3(0f, 0.5f, -2.8f);
        var hazard = SpawnDukeHazard(center, new Vector3(0f, 0.35f, 0f), new Color(0.2f, 0.55f, 1f), 100, 1.4f, 5f,
            "Projectile_386", 6, 0.036f, 10f);
        if (hazard != null)
        {
            // Vanilla 386 Cthulhunado AI_64 starts at ai[0]=16, ai[1]=24 (12 Sharkron2).
            hazard.ConfigureDukeTornado(2, 16, 24);
            DukeTornadoesSpawned++;
        }
    }

    private BossHazardProjectile? SpawnDukeHazard(Vector3 origin, Vector3 velocity, Color color, int damage,
        float radius, float life, string spriteName, int spriteFrames, float pixel, float fps)
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return null;
        float difficultyScale = main.WorldDifficulty switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        int scaledDamage = System.Math.Max(1, (int)System.Math.Round(damage * difficultyScale));
        return main.SpawnManager.SpawnHostileProjectile(origin, velocity, color, scaledDamage, radius, life,
            Player, spriteName, spriteFrames, pixel, fps, true);
    }

    private void FinishDukeHover()
    {
        if (_dukeState == 0)
        {
            if (_dukeAttackCounter < 10)
            {
                StartDukeDash(1);
            }
            else if (_dukeAttackCounter == 10)
            {
                _dukeAttackCounter = 1;
                EnterDukeState(2, "BubbleSpit");
            }
            else
            {
                _dukeAttackCounter = 0;
                EnterDukeState(3, "Sharknado");
            }
        }
        else if (_dukeState == 5)
        {
            if (_dukeAttackCounter < 6)
            {
                StartDukeDash(6);
            }
            else if (_dukeAttackCounter == 6)
            {
                _dukeAttackCounter = 1;
                EnterDukeState(7, "BubbleVortex");
            }
            else
            {
                _dukeAttackCounter = 0;
                EnterDukeState(8, "Cthulhunado");
            }
        }
        else if (_dukeState == 10)
        {
            int slot = _dukeAttackCounter % 9;
            _dukeAttackCounter = (slot + 1) % 9;
            if (slot is 1 or 4 or 8)
                EnterDukeState(12, "Teleport");
            else
                StartDukeDash(11);
        }
    }

    private void TickDukeFishron(float dt)
    {
        if (!_dukeStatsCaptured)
            CaptureDukeBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        bool expert = DukeIsExpertMode();
        float hpFraction = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;

        // Vanilla transitions: phase 2 (ai[0]=4, 180 ticks) at <=50% HP; final enrage
        // (ai[0]=9, 180 ticks) at <=15% HP only in Expert/Master.
        if (!_dukePhase2Started && hpFraction <= 0.5f && _dukeState == 0)
        {
            _dukePhase2Started = true;
            _dukeAttackCounter = 0;
            EnterDukeState(4, "PhaseTransition");
            SoundManager.PlayBossRoar();
        }
        else if (!_dukeFinalStarted && expert && hpFraction <= 0.15f && _dukeState == 5)
        {
            _dukeFinalStarted = true;
            _dukeAttackCounter = 0;
            EnterDukeState(9, "FinalEnrage");
            SoundManager.PlayBossRoar();
        }

        _dukeStateTimer += dt;
        switch (_dukeState)
        {
            case 0:
            case 5:
            case 10:
                {
                    bool finalHover = _dukeState == 10;
                    bool phase2Hover = _dukeState == 5;
                    float hoverSeconds = finalHover ? 10f / 60f
                        : phase2Hover ? (expert ? 22f : 30f) / 60f
                        : (expert ? 40f : 60f) / 60f;
                    float hoverSpeed = MoveSpeed * (finalHover ? 1.35f : phase2Hover ? (expert ? 1.13f : 1f) : 1f);
                    float accel = finalHover ? 7.5f : phase2Hover ? (expert ? 6.5f : 5.5f) : (expert ? 6f : 5f);
                    MoveDukeToward(DukeHoverTargetPoint(), hoverSpeed, accel, dt);
                    AnimateDukeSwim(dt);
                    if (_dukeStateTimer >= hoverSeconds)
                        FinishDukeHover();
                    break;
                }
            case 1:
            case 6:
            case 11:
                {
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    MainSprite?.ShowFrame(_dukeStateTimer < 10f / 60f ? 6 : 7);
                    float dashSeconds = _dukeState == 11 ? 25f / 60f
                        : _dukeState == 6 ? 25f / 60f
                        : (expert ? 28f : 30f) / 60f;
                    if (_dukeStateTimer >= dashSeconds)
                    {
                        int next = _dukeState == 1 ? 0 : _dukeState == 6 ? 5 : 10;
                        EnterDukeState(next);
                    }
                    break;
                }
            case 2:
                {
                    MoveDukeToward(DukeHoverTargetPoint(), MoveSpeed * 0.75f, 4.5f, dt);
                    _dukeSpawnTimer -= dt;
                    if (_dukeSpawnTimer <= 0f)
                    {
                        SpawnDukeBubble();
                        _dukeSpawnTimer = 4f / 60f;
                    }
                    MainSprite?.ShowFrame(_dukeStateTimer < 10f / 60f ? 6 : 7);
                    if (_dukeStateTimer >= 80f / 60f)
                        EnterDukeState(0);
                    break;
                }
            case 3:
                {
                    MoveDukeToward(DukeHoverTargetPoint(), MoveSpeed * 0.8f, 4.5f, dt);
                    if (!_dukeHazardFired && _dukeStateTimer >= 60f / 60f)
                    {
                        _dukeHazardFired = true;
                        SpawnDukeSharknadoPair();
                        MainSprite?.ShowFrame(6);
                    }
                    else if (!_dukeHazardFired)
                    {
                        AnimateDukeSwim(dt);
                        if (_dukeStateTimer >= 20f / 60f && _dukeStateTimer < 40f / 60f)
                            MainSprite?.ShowFrame(7);
                    }
                    if (_dukeStateTimer >= 90f / 60f)
                        EnterDukeState(0);
                    break;
                }
            case 4:
            case 9:
                {
                    _dukeVelocity *= Mathf.Exp(-dt * 3f);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    float flashStart = _dukeState == 4 ? 90f / 60f : 120f / 60f;
                    if (_dukeStateTimer >= flashStart && _dukeStateTimer < flashStart + 20f / 60f)
                        MainSprite?.ShowFrame(6);
                    else if (_dukeStateTimer >= flashStart + 20f / 60f && _dukeStateTimer < flashStart + 30f / 60f)
                        MainSprite?.ShowFrame(7);
                    else
                        AnimateDukeSwim(dt);
                    if (_dukeStateTimer >= 180f / 60f)
                    {
                        if (_dukeState == 4)
                        {
                            EnterDukeState(5);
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
                            EnterDukeState(10);
                        }
                    }
                    break;
                }
            case 7:
                {
                    MoveDukeToward(DukeHoverTargetPoint(), MoveSpeed * 0.6f, 4f, dt);
                    _dukeRingTimer -= dt;
                    if (_dukeRingTimer <= 0f && _dukeRingIndex < 8)
                    {
                        SpawnDukeVortexBubble();
                        _dukeRingTimer = 8f / 60f;
                    }
                    MainSprite?.ShowFrame(_dukeStateTimer < 10f / 60f ? 6 : 7);
                    if (_dukeStateTimer >= 120f / 60f)
                        EnterDukeState(5);
                    break;
                }
            case 8:
                {
                    MoveDukeToward(DukeHoverTargetPoint(), MoveSpeed * 0.8f, 4.5f, dt);
                    if (!_dukeHazardFired && _dukeStateTimer >= 60f / 60f)
                    {
                        _dukeHazardFired = true;
                        SpawnDukeCthulhunado();
                        MainSprite?.ShowFrame(6);
                    }
                    else if (!_dukeHazardFired)
                    {
                        AnimateDukeSwim(dt);
                    }
                    if (_dukeStateTimer >= 90f / 60f)
                        EnterDukeState(5);
                    break;
                }
            case 12:
                {
                    _dukeVelocity *= Mathf.Exp(-dt * 5f);
                    GlobalPosition += _dukeVelocity * dt;
                    Velocity = Vector3.Zero;
                    MainSprite?.ShowFrame(_dukeStateTimer < 15f / 60f ? 6 : 7);
                    if (!_dukeHazardFired && _dukeStateTimer >= 15f / 60f)
                    {
                        _dukeHazardFired = true;
                        // Vanilla ai[0]==12 teleports to the opposite side above the player mid-state.
                        float side = -Mathf.Sign(GlobalPosition.X - Player.GlobalPosition.X);
                        if (side == 0f) side = 1f;
                        GlobalPosition = Player.GlobalPosition + new Vector3(side * 7f, 4f, 0f);
                        _dukeVelocity = Vector3.Zero;
                        RefreshDukeHoverSide();
                    }
                    if (_dukeStateTimer >= 30f / 60f)
                        EnterDukeState(10);
                    break;
                }
            default:
                EnterDukeState(0);
                break;
        }

        // Vanilla AI_069 defense/damage modifiers: state >4 = 1.2x damage (x1.2 Expert),
        // 80% defense; state >9 = 1.1x damage (x1.2 Expert), 0 defense.
        bool phase2Stats = _dukeState > 4 && _dukeState <= 9;
        bool finalStats = _dukeState > 9;
        float damageMult = finalStats ? 1.1f * (expert ? 1.2f : 1f)
            : phase2Stats ? 1.2f * (expert ? 1.2f : 1f)
            : 1f;
        if (Health != null)
            Health.Defense = finalStats ? 0 : phase2Stats ? (int)System.Math.Round(_dukeBaseDefense * 0.8f) : _dukeBaseDefense;
        ContactDamage = System.Math.Max(1, (int)System.Math.Round(_dukeBaseDamage * damageMult));
    }

    /// <summary>Force one of the Duke Fishron attack states (used by tests/showcase).</summary>
    public void ForceDukeFishronAttack(string kind)
    {
        ForceDukeEndgameAttack(kind);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (TypeId == "Deerclops")
            PlayDeerclopsHitSfx();
        else if (TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3" or "Betsy")
            PlayDd2BossDamageSfx();
        else if (IsMoonEventBoss)
            PlayMoonEventDamageSfx();
        else if (TypeId == "MartianSaucer")
            PlayMartianSaucerDamageSfx(amount);
        else if (TypeId == "PirateShip")
            PlayPirateShipDamageSfx();
        if (TypeId == "LunaticCultist" && !IsDead)
        {
            if (_cultistRitualActive)
                EndCultistCloneRitual(true);
            else if (_cultistNaturalRitual)
                InterruptCultistNaturalRitualByRealHit();
        }
        if (TypeId == "BrainOfCthulhu" && !IsDead)
            _brainHitFlag = true;
    }

    private void CheckPhaseTransition()
    {
        if (Health == null || Phases.Length == 0) return;
        // Vanilla pre-Hardmode bosses drive their own phase transitions inside their AI
        // (Eye of Cthulhu 50/65%, Brain of Cthulhu creeper kill, etc.).
        if (IsPreHardmodeVanillaBoss) return;
        if (TypeId == "MoonLord") return; // Phase 2 is driven by downing the Head and both Hands.
        if (TypeId == "EmpressOfLight")
        {
            // Phase 2 begins inside AI state 10 tick 90 (vanilla AI_120), not as a passive threshold.
            return;
        }
        if (TypeId == "QueenSlime")
        {
            // Phase 2 is driven by AI_121 at <=50% life (resets state, shows wings).
            return;
        }
        if (TypeId == "Deerclops" || TypeId == "Betsy")
        {
            return;
        }
        if (IsMoonEventBoss)
        {
            return;
        }
        if (TypeId == "DukeFishron")
        {
            // Phase 2 begins at <=50% HP; the final enraged phase is driven by AI state 9
            // (Expert/Master <=15% HP), matching vanilla AI_069.
            float dukeHp = (float)Health.CurrentHealth / Health.MaxHealth;
            if (CurrentPhaseIndex == 0 && Phases.Length > 1 && dukeHp <= Phases[1].HealthThreshold)
            {
                CurrentPhaseIndex = 1;
                OnPhaseChanged(1);
                EmitSignal(SignalName.PhaseChanged, 1, Phases[1].Name);
            }
            return;
        }

        float hpFraction = (float)Health.CurrentHealth / Health.MaxHealth;

        for (int i = CurrentPhaseIndex + 1; i < Phases.Length; i++)
        {
            if (hpFraction <= Phases[i].HealthThreshold)
            {
                CurrentPhaseIndex = i;
                OnPhaseChanged(i);
                EmitSignal(SignalName.PhaseChanged, i, Phases[i].Name);
                break;
            }
        }
    }

    /// <summary>Called when the boss enters a new phase. Override for custom logic.</summary>
    protected virtual void OnPhaseChanged(int phaseIndex)
    {
        var phase = Phases[phaseIndex];
        if (!IsPreHardmodeVanillaBoss)
        {
            MoveSpeed *= phase.MoveSpeedMultiplier;
            ContactDamage *= phase.ContactDamageMultiplier;
        }
        UpdatePhaseVisuals(phaseIndex);
        if (TypeId == "BrainOfCthulhu" && phaseIndex >= 1)
            DamageImmune = false;
        if (TypeId == "Plantera" && phaseIndex >= 1 && CountBossParts("PlanteraTentacle") == 0)
            SpawnPlanteraTentacles();
        GD.Print($"[Boss] {TypeId} entered phase {phaseIndex}: {phase.Name}");
    }

    private void UpdatePhaseVisuals(int phaseIndex)
    {
        var p1 = FindChild("Phase1", true, false) as Node3D;
        var p2 = FindChild("Phase2", true, false) as Node3D;
        if (p1 != null && p2 != null)
        {
            p1.Visible = phaseIndex == 0;
            p2.Visible = phaseIndex >= 1;
        }
    }

    public override void OnDeath()
    {
        GD.Print($"[Boss] {TypeId} defeated!");
        CleanupPreHardmodeBoss();
        CleanupMidHardmodeBoss();
        var main = GetTree()?.CurrentScene as Main;
        if (IsMoonEventBoss)
            PlayMoonEventDeathSfx();
        if (TypeId == "Deerclops")
        {
            PlayDeerclopsDeathSfx();
            ResetDeerclopsShakeCamera();
            if (main != null)
            {
                DeerclopsDustBurst.Spawn(main, GlobalPosition - Vector3.Up * (_deerHalfHeight * 0.4f), 12,
                    new Color(0.92f, 0.97f, 1f), 2.6f, 0.9f, 0.65f, 0.16f);
                DeerclopsDustBurst.Spawn(main, GlobalPosition, 10,
                    new Color(0.38f, 0.64f, 0.95f), 3.0f, 1.0f, 0.55f, 0.14f);
                DeerclopsDustBurstsSpawned += 2;
            }
        }
        if (TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3" or "Betsy")
            PlayDd2BossDeathSfx();
        if (TypeId == "MartianSaucer")
            PlayMartianSaucerDeathSfx();
        if (TypeId == "PirateShip")
            PlayPirateShipDeathSfx();
        bool suppressDrops = false;
        if (TypeId is "Retinazer" or "Spazmatism" && main != null)
        {
            Boss? sibling = null;
            foreach (Node node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is Boss other && other != this && !other.IsDead && !other.IsQueuedForDeletion() &&
                    other.TypeId is "Retinazer" or "Spazmatism" && !string.IsNullOrEmpty(other.TypeId))
                {
                    // Only pair the opposite twin.
                    if ((TypeId == "Retinazer" && other.TypeId == "Spazmatism") || (TypeId == "Spazmatism" && other.TypeId == "Retinazer"))
                        sibling = other;
                }
            }
            if (sibling != null)
            {
                suppressDrops = true;
                if (Loot != null) Loot.LootTable = [];
            }
            else
            {
                main.Persistence?.MarkBossDefeated("TheTwins");
            }
        }
        if (!suppressDrops && main != null)
            SpawnDifficultyBonusDrops(main);
        // Vanilla RegisterBoss_TheDestroyer/SkeletronPrime/Twins: Common(5382, 1)
        // under Conditions.MechdusaKill (SpecialSeedFeatures.Mechdusa and no other
        // target mechanical boss alive).
        if (!suppressDrops && main != null && WorldPlan.Mechdusa && IsMechdusaTarget(TypeId) &&
            !OtherMechdusaBossAlive())
            SpawnItemDrop("WaffleIron", 1, TypeId);
        if (main != null && main.WorldEvents?.RecordBadgerHatBossKill(TypeId) == true)
            SpawnItemDrop("BadgersHat", 1, TypeId);
        if (main != null && IsCelestialPillar)
            SpawnPillarFragmentDrops(main);
        if (main != null && TypeId == "MoonLord")
            SpawnMoonLordDrops(main);
        if (main != null && TypeId == "DukeFishron")
            SpawnDukeFishronDrops(main);
        if (main != null && TypeId == "EmpressOfLight")
            SpawnEmpressOfLightDrops(main);
        if (main != null && TypeId == "QueenSlime")
            SpawnQueenSlimeDrops(main);
        if (main != null && TypeId == "KingSlime")
            SpawnKingSlimeDrops(main);
        if (main != null && TypeId == "Deerclops")
            SpawnDeerclopsDrops(main);
        if (main != null && TypeId == "Betsy")
        {
            SpawnBetsyDrops(main);
            foreach (var wyvern in _betsyWyverns)
                if (wyvern != null && GodotObject.IsInstanceValid(wyvern) && !wyvern.IsDead)
                    wyvern.QueueFree();
            _betsyWyverns.Clear();
            main.WorldEvents?.NotifyOldOnesArmyBossKilled("Betsy");
        }
        if (main != null && TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3")
        {
            SpawnDd2BossDrops(main);
            main.WorldEvents?.NotifyOldOnesArmyBossKilled(TypeId, GlobalPosition);
        }
        if (main != null && IsMoonEventBoss)
        {
            SpawnMoonBossDrops(main);
            main.WorldEvents?.NotifyMoonEventBossKilled(TypeId);
        }
        if (main != null && TypeId == "MartianSaucer")
        {
            SpawnMartianSaucerDrops(main);
            main.WorldEvents?.NotifyMartianSaucerKilled(GlobalPosition);
        }
        if (main != null && TypeId == "PirateShip")
        {
            SpawnPirateShipDrops(main);
            main.WorldEvents?.NotifyPirateShipKilled(GlobalPosition);
        }
        if (main != null && TypeId == "DungeonGuardian")
        {
            // Vanilla ItemDropDatabase.RegisterToNPC(68, CommonDrop(1169)): Bone Key always drops.
            SpawnItemDrop("BoneKey", 1, TypeId);
        }
        if (TypeId == "BrainOfCthulhu")
        {
            foreach (var creeper in _creepers)
                if (creeper != null && GodotObject.IsInstanceValid(creeper) && !creeper.IsDead)
                    creeper.QueueFree();
            _creepers.Clear();
        }
        CleanupEndgameBossNodes();
        _cultistRitualActive = false;
        _cultistClones.Clear();
        foreach (var part in _parts)
        {
            if (part == null || !GodotObject.IsInstanceValid(part) || part.IsQueuedForDeletion())
                continue;
            // Vanilla Destroyer Probes are independent NPC 139 instances; when the
            // Destroyer dies they keep living (and lose the mechQueen invulnerability).
            if (part is DestroyerProbe probe && probe.DetachFromOwner()) continue;
            part.QueueFree();
        }
        _parts.Clear();
        bool isDungeonGuardian = TypeId == "DungeonGuardian";
        bool firstLanternDefeat = !isDungeonGuardian && main?.Persistence != null &&
            !main.Persistence.DefeatedBosses.Contains(TypeId);
        if (!isDungeonGuardian)
        {
            if (TypeId == "Skeletron")
                main?.MarkDungeonCleared(SourceDungeonSiteKey);
            else
                main?.Persistence?.MarkBossDefeated(TypeId);
            main?.WorldEvents?.NotifyBossKilled(TypeId);
            if (firstLanternDefeat)
                main?.WorldEvents?.NotifyFirstBossDefeat();
        }
        achievements.VanillaAchievementTriggers.NotifyNpcDefeated(TypeId);
        string bestiaryKey = world.BestiaryTracker.ResolveKey(TypeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            main?.Persistence?.RecordBestiaryKill(bestiaryKey);
        if (TypeId is "EaterOfWorlds" or "BrainOfCthulhu")
            main?.OnBartenderUnlocked();
        if (TypeId == "WallOfFlesh")
        {
            if (main?.Persistence != null) main.Persistence.IsHardmode = true;
            achievements.AchievementManager.Unlock("STILL_HUNGRY");
            GD.Print("[World] The ancient spirits of light and dark have been released! (Hardmode unlocked)");
        }
        else if (TypeId == "MoonLord")
        {
            achievements.AchievementManager.Unlock("CHAMPION_OF_TERRARIA");
            GD.Print("[World] Champion of Terraria! Moon Lord defeated!");
        }
        else if (TypeId == "Golem" && main?.SpawnManager != null)
        {
            // Vanilla progression: defeating Golem allows the Lunatic Cultist ritual to begin.
            main.SpawnManager.ScheduleBossSpawn("LunaticCultist", 0.9f);
        }
        else if (TypeId == "LunaticCultist")
        {
            // Vanilla progression: the four Celestial Pillars appear after the Cultist falls.
            main?.RefreshCelestialPillars();
        }
        else if (IsCelestialPillar)
        {
            main?.NotifyCelestialPillarDefeated(TypeId);
        }
        base.OnDeath();
    }

    /// <summary>
    /// Old One's Army boss drops (vanilla ItemDropDatabase.RegisterDD2EventDrops /
    /// RegisterBossTrophies): masks, trophies, four dd2 accessories, five weapons,
    /// three pets, and T3 Master relics/pets. No Treasure Bags exist for T1/T2 bosses.
    /// </summary>
    private void SpawnDd2BossDrops(Main main)
    {
        int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        var drops = Dd2BossDropCatalog.RollDd2BossDropStacks(TypeId, main.WorldDifficulty ?? "Classic", NextRoll);
        foreach (var drop in drops)
            SpawnItemDrop(drop.ItemId, drop.Amount, TypeId);
    }

    // ===== Betsy (NPC 551), vanilla 1.4.5.8 AI_110_Betsy (Old One's Army Tier 3) =====
    private const float BetsyPixelMeters = 0.03125f;
    private const float BetsyPxPerTickToMetersPerSecond = BetsyPixelMeters * 60f;

    private void CaptureBetsyBaseStats()
    {
        if (_betsyStatsCaptured) return;
        _betsyStatsCaptured = true;
        _betsyBaseDamage = ContactDamage;
        _betsyBaseDefense = Health?.Defense ?? 0;
    }

    private int BetsyHazardDamage(int classicBase)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private void EnterBetsyState(int state, string attackName = "")
    {
        _betsyState = state;
        _betsyStateTimer = 0f;
        if (state == 6)
        {
            _betsySubPhase = 0;
            _betsySubTimer = 0;
        }
        if (state is 2 or 3 or 4 or 5 or 6 && !string.IsNullOrEmpty(attackName))
        {
            LastBetsyAttack = attackName;
            BetsyAttackCount++;
        }
    }

    /// <summary>Force a Betsy AI_110 attack state (tests/showcase).</summary>
    public void ForceBetsyAttack(string kind)
    {
        if (TypeId != "Betsy" || IsDead) return;
        EnsureComInitialized();
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        switch (kind)
        {
            case "Idle": EnterBetsyState(0); break;
            case "Reposition": EnterBetsyState(1); break;
            case "Dash": InitializeBetsyAttack(2); break;
            case "FlameBreath": InitializeBetsyAttack(3); break;
            case "FireballVolley": InitializeBetsyAttack(4); break;
            case "Circle": InitializeBetsyAttack(5); break;
            case "Summon": InitializeBetsyAttack(6); break;
        }
    }

    private static Vector3 FlatDirection(Vector3 v)
    {
        v.Y = 0f;
        return v.LengthSquared() > 0.0001f ? v.Normalized() : Vector3.Right;
    }

    private void InitializeBetsyAttack(int attack)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        switch (attack)
        {
            case 2:
                {
                    EnterBetsyState(2, "WindDash");
                    Vector3 dashVec = playerCenter - GlobalPosition;
                    if (dashVec.LengthSquared() < 0.001f) dashVec = Vector3.Forward;
                    _betsyDashDirection = dashVec.Normalized();
                    _betsyFacing = FlatDirection(_betsyDashDirection);
                    _betsyVelocity = _betsyDashDirection * (23f * BetsyPxPerTickToMetersPerSecond);
                    PlayDd2BossSound("dd2_betsy_wind_attack", 3, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Dust(GlobalPosition, 5, new Color(1f, 0.42f, 0.22f), 1.6f);
                    break;
                }
            case 3:
                {
                    EnterBetsyState(3, "FlameBreath");
                    _betsyFlameSpawned = false;
                    int side3 = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                    _betsyFacing = FlatDirection(playerCenter + new Vector3(-side3 * 18.75f, 7.8125f, 0f) - GlobalPosition);
                    _betsyBreathDirection = _betsyFacing;
                    _betsyVelocity = new Vector3(_betsyFacing.X, 0f, _betsyFacing.Z) * -3.75f;
                    PlayDd2BossSound("dd2_betsy_scream", 1, -3f);
                    Dd2BossAttackSoundCount++;
                    break;
                }
            case 4:
                EnterBetsyState(4, "FireballVolley");
                _betsyFireballsThisVolley = 0;
                break;
            case 5:
                {
                    EnterBetsyState(5, "FlyingCircle");
                    BetsyCircleAttacks++;
                    Vector3 toPlayer = playerCenter - GlobalPosition;
                    Vector3 flatToPlayer = FlatDirection(toPlayer);
                    _betsyVelocity = flatToPlayer * (32f * BetsyPxPerTickToMetersPerSecond);
                    _betsyFacing = flatToPlayer;
                    PlayDd2BossSound("dd2_betsy_flying_circle_attack", 1, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Dust(GlobalPosition, 4, new Color(1f, 0.42f, 0.22f), 1.4f);
                    break;
                }
            case 6:
                EnterBetsyState(6, "SummonWyverns");
                PlayDd2BossSound("dd2_betsy_summon", 3, -3f);
                Dd2BossAttackSoundCount++;
                break;
        }
    }

    private void BetsySimpleFly(Vector3 desiredVelocity, float accelerationPerTick, float dt)
    {
        float maxDelta = accelerationPerTick * BetsyPxPerTickToMetersPerSecond * 60f * dt;
        Vector3 delta = desiredVelocity - _betsyVelocity;
        float len = delta.Length();
        if (len <= maxDelta || len < 0.0001f)
            _betsyVelocity = desiredVelocity;
        else
            _betsyVelocity += delta / len * maxDelta;
    }

    private void ChooseNextBetsyAttack()
    {
        int slot = _betsyAttackIndex;
        if (slot == 5 && GD.RandRange(0, 2) == 0)
            slot = 6;
        int attack = slot switch
        {
            0 or 1 or 3 => 2,
            2 or 6 => 3,
            4 => 4,
            5 => 5,
            7 => 6,
            _ => 2,
        };
        _betsyAttackIndex = (slot + 1) % 8;
        InitializeBetsyAttack(attack);
    }

    private BetsyBossProjectile? SpawnBetsyProjectile(string kind, Vector3 origin, Vector3 velocity, int damage,
        float lifeSeconds, string spriteName, System.Action<BetsyBossProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BetsyBossProjectile
        {
            Name = kind == "FlameBreath" ? "BetsyFlameBreath" : "BetsyFireball",
            Kind = kind,
            Damage = damage,
            Radius = kind == "FlameBreath" ? 1.0f : 0.5f,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            Velocity = velocity,
            BoltColor = new Color(1f, 0.62f, 0.22f),
            SpriteName = spriteName,
            SpriteFrames = 1,
            DisableTerrainCollision = true,
            OwnerBoss = this,
            FixedOrigin = origin,
            FixedDirection = kind == "FlameBreath" ? _betsyBreathDirection : velocity,
        };
        configure?.Invoke(projectile);
        projectile.AddToGroup("dd2_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private BossHazardProjectile? SpawnDd2Projectile(string name, string sprite, Vector3 origin, Vector3 velocity,
        int damage, float lifeSeconds, float radius = 0.5f)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = name,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            Velocity = velocity,
            BoltColor = new Color(0.7f, 0.35f, 1f),
            SpriteName = sprite,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            DisableTerrainCollision = true,
        };
        projectile.AddToGroup("dd2_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        Dd2BossProjectilesSpawned++;
        return projectile;
    }

    private void PlayDd2BossSound(string prefix, int variants, float volumeDb)
    {
        string sound = variants <= 1 ? prefix : $"{prefix}_{GD.RandRange(0, variants - 1)}";
        if (LocalAssets.Sound(sound) == null && variants > 1)
            sound = $"{prefix}_0";
        if (LocalAssets.Sound(prefix) != null && LocalAssets.Sound(sound) == null)
            sound = prefix;
        SoundManager.Play(sound, volumeDb, 0.04f);
    }

    private void SpawnDd2Dust(Vector3 worldPos, int count, Color color, float speed = 1.8f)
    {
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, worldPos, count, color, speed, 0.65f, 0.45f, 0.13f, "dd2_boss_dust");
        Dd2BossDustBurstsSpawned++;
    }

    private void PlayDd2BossDamageSfx()
    {
        if (IsDead) return;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            PlayDd2BossSound("dd2_dark_mage_hurt", 3, -8f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 3, new Color(0.65f, 0.36f, 1f), 1.1f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_hurt", 3, -8f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.3f, 4, new Color(1f, 0.56f, 0.28f), 1.2f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_hurt", 3, -7f);
            Dd2BossHurtSoundCount++;
            SpawnDd2Dust(GlobalPosition, 3, new Color(1f, 0.42f, 0.22f), 1.3f);
        }
    }

    private void PlayDd2BossDeathSfx()
    {
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            PlayDd2BossSound("dd2_dark_mage_death", 3, -3f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 12, new Color(0.68f, 0.38f, 1f), 2.4f);
        }
        else if (TypeId is "Ogre" or "OgreT3")
        {
            PlayDd2BossSound("dd2_ogre_death", 3, -2f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 14, new Color(1f, 0.56f, 0.28f), 2.6f);
        }
        else if (TypeId == "Betsy")
        {
            PlayDd2BossSound("dd2_betsy_death", 3, -1f);
            Dd2BossDeathSoundCount++;
            SpawnDd2Dust(GlobalPosition, 18, new Color(1f, 0.42f, 0.22f), 3.0f);
        }
    }

    /// <summary>
    /// 3D adaptation of DD2 Dark Mage (AI_109 / NPC 564-565) and Ogre (AI_107 cases
    /// 576-577): hover/chase, manual cast cycles with audible DD2 attack/heal/summon cues,
    /// Projectile 675 bolts / 674 falling rocks, Ogre ground-pound 683 shockwaves + 676 rock
    /// spits, dust bursts, and skeleton summons.
    /// </summary>
    private void TickOldOnesArmyBoss(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        _dd2BossClock += dt;
        _dd2BossDustTimer -= dt;
        if (_dd2BossDustTimer <= 0f)
        {
            _dd2BossDustTimer = 0.8f;
            Color trail = TypeId is "DarkMage" or "DarkMageT3"
                ? new Color(0.62f, 0.34f, 1f) : new Color(1f, 0.56f, 0.28f);
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.2f, 2, trail, 1.0f);
        }
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            Vector3 orbit = new(
                Mathf.Sin(_dd2BossClock * 1.1f) * 4.6f,
                3.2f + Mathf.Sin(_dd2BossClock * 1.7f) * 0.9f,
                Mathf.Cos(_dd2BossClock * 1.1f) * 4.6f);
            Vector3 target = Player.GlobalPosition + orbit;
            GlobalPosition = GlobalPosition.Lerp(target, 1f - Mathf.Exp(-dt * 2.4f));
            bool casting = _dd2BossCastTimer < 0.45f;
            int darkFrame = casting ? Mathf.Clamp(11 + (int)(_dd2BossClock * 9f) % 10, 11, 20) : (int)(_dd2BossClock * 6f) % 9;
            MainSprite?.ShowFrame(darkFrame);
        }
        else
        {
            Vector3 to = playerCenter - GlobalPosition;
            Vector3 flat = new(to.X, 0f, to.Z);
            float dist = flat.Length();
            Vector3 dir = dist > 0.01f ? flat / dist : Vector3.Zero;
            if (dist > 3.2f)
                GlobalPosition += dir * (MoveSpeed * dt);
            float targetY = Player.GlobalPosition.Y + 1.1f;
            GlobalPosition = new Vector3(GlobalPosition.X,
                Mathf.MoveToward(GlobalPosition.Y, targetY, 6f * dt), GlobalPosition.Z);
            bool casting = _dd2BossCastTimer < 0.45f;
            MainSprite?.ShowFrame(casting ? Mathf.Clamp(11 + (int)(_dd2BossClock * 9f) % 10, 11, 20)
                : (int)(_dd2BossClock * 5f) % 10);
        }

        _dd2BossCastTimer -= dt;
        if (_dd2BossCastTimer > 0f) return;
        if (TypeId is "DarkMage" or "DarkMageT3")
        {
            _dd2BossCastTimer = 3.6f;
            Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
            Vector3 aim = playerCenter - origin;
            if (aim.LengthSquared() > 0.001f) aim = aim.Normalized();
            switch (_dd2BossAttackIndex++ % 3)
            {
                case 0:
                    LastDd2BossAttack = "DarkMageBolt";
                    PlayDd2BossSound("dd2_dark_mage_attack", 3, -4f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Projectile("DarkMageBolt", "Projectile_675", origin,
                        aim * 11f, BetsyHazardDamage(40), 4.5f, 0.4f);
                    SpawnDd2Dust(origin, 4, new Color(0.72f, 0.42f, 1f), 1.4f);
                    break;
                case 1:
                    {
                        LastDd2BossAttack = "DarkMageHeal";
                        PlayDd2BossSound("dd2_dark_mage_cast_heal", 3, -4f);
                        Dd2BossAttackSoundCount++;
                        if (Health != null && !Health.IsDead)
                        {
                            int heal = Mathf.Max(1, Health.MaxHealth / 20);
                            Health.CurrentHealth = Mathf.Min(Health.MaxHealth, Health.CurrentHealth + heal);
                        }
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 rockPos = Player.GlobalPosition + new Vector3(i * 2.4f, 5.2f, 0f);
                            SpawnDd2Projectile("DarkMageFallingRock", "Projectile_674", rockPos,
                                Vector3.Down * 16f, BetsyHazardDamage(30), 3.0f, 0.55f);
                        }
                        SpawnDd2Dust(GlobalPosition, 7, new Color(0.78f, 0.42f, 1f), 2.0f);
                        break;
                    }
                default:
                    {
                        LastDd2BossAttack = "DarkMageSummon";
                        PlayDd2BossSound("dd2_dark_mage_summon_skeleton", 3, -4f);
                        Dd2BossAttackSoundCount++;
                        var main = MainScene;
                        if (main != null)
                        {
                            for (int i = 0; i < 2; i++)
                            {
                                Vector3 spawn = GlobalPosition + new Vector3(i == 0 ? -2.2f : 2.2f, -0.4f, 0f);
                                if (OldOnesArmyEnemy.Spawn(main, 566, spawn) != null)
                                    Dd2BossSummons++;
                            }
                        }
                        SpawnDd2Dust(GlobalPosition + Vector3.Down * 0.4f, 6, new Color(0.64f, 0.34f, 1f), 1.8f);
                        break;
                    }
            }
            Dd2BossAttacks++;
        }
        else
        {
            _dd2BossCastTimer = 3.8f;
            Vector3 origin = GlobalPosition + Vector3.Up * 0.2f;
            Vector3 aim = playerCenter - origin;
            Vector3 flatAim = new(aim.X, 0f, aim.Z);
            if (flatAim.LengthSquared() > 0.001f) flatAim = flatAim.Normalized();
            switch (_dd2BossAttackIndex++ % 2)
            {
                case 0:
                    {
                        LastDd2BossAttack = "OgreGroundPound";
                        PlayDd2BossSound("dd2_ogre_ground_pound", 1, -3f);
                        Dd2BossAttackSoundCount++;
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 dir = flatAim.Rotated(Vector3.Up, i * 0.35f);
                            var shock = SpawnDd2Projectile("OgreQuake", "Projectile_683",
                                new Vector3(GlobalPosition.X, Player.GlobalPosition.Y + 0.4f, GlobalPosition.Z),
                                dir * 10f, BetsyHazardDamage(60), 2.0f, 0.55f);
                            if (shock != null) shock.Scale = new Vector3(2.0f, 1.2f, 2.0f);
                        }
                        SpawnDd2Dust(GlobalPosition + Vector3.Down * 0.6f, 10, new Color(1f, 0.56f, 0.28f), 2.4f);
                        break;
                    }
                default:
                    LastDd2BossAttack = "OgreRockSpit";
                    PlayDd2BossSound("dd2_ogre_spit", 1, -3f);
                    Dd2BossAttackSoundCount++;
                    SpawnDd2Projectile("OgreRock", "Projectile_676", origin, aim.Normalized() * 11f,
                        BetsyHazardDamage(40), 4.5f, 0.6f);
                    SpawnDd2Dust(origin, 5, new Color(1f, 0.56f, 0.28f), 1.7f);
                    break;
            }
            Dd2BossAttacks++;
        }
        Velocity = Vector3.Zero;
    }

    private void SpawnBetsyFireball()
    {
        Vector3 origin = GlobalPosition + _betsyFacing * (140f * BetsyPixelMeters) - Vector3.Up * (20f * BetsyPixelMeters);
        var projectile = SpawnBetsyProjectile("Fireball", origin, _betsyFireballDirection * (12f * BetsyPxPerTickToMetersPerSecond),
            BetsyHazardDamage(35), 5.0f, "Projectile_686");
        if (projectile != null)
        {
            BetsyFireballsSpawned++;
            PlayDd2BossSound("dd2_betsy_fireball_shot", 3, -6f);
            Dd2BossAttackSoundCount++;
            SpawnDd2Dust(origin, 3, new Color(1f, 0.5f, 0.22f), 1.2f);
        }
    }

    private void SpawnBetsyFlameBreath()
    {
        if (MainScene?.Network?.IsClient == true) return;
        Vector3 origin = BetsyBreathOrigin;
        var projectile = SpawnBetsyProjectile("FlameBreath", origin, Vector3.Zero,
            BetsyHazardDamage(35), 78f / 60f, "Projectile_687");
        if (projectile != null)
        {
            BetsyFlameBreathsSpawned++;
            PlayDd2BossSound("dd2_betsy_flame_breath", 1, -3f);
            Dd2BossAttackSoundCount++;
            SpawnDd2Dust(origin, 6, new Color(1f, 0.5f, 0.22f), 1.8f);
        }
    }

    private int CountAliveBetsyWyverns()
    {
        _betsyWyverns.RemoveAll(w => w == null || !GodotObject.IsInstanceValid(w) || w.IsDead || w.IsQueuedForDeletion());
        return _betsyWyverns.Count;
    }

    private void SpawnBetsyWyvernNearby()
    {
        if (MainScene?.SpawnManager == null || MainScene.Network?.IsClient == true) return;
        if (CountAliveBetsyWyverns() >= 4 || Player == null) return;
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float radius = 10f + (float)GD.RandRange(0.0, 4.0);
        Vector3 basePos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle) * radius, 2.5f + (float)GD.RandRange(0.0, 1.5), Mathf.Sin(angle) * radius);
        var wyvern = MainScene.SpawnManager.SpawnBetsyWyvern(this, basePos);
        if (wyvern == null) return;
        _betsyWyverns.Add(wyvern);
        BetsyWyvernsSpawned++;
    }

    private const float BetsyWingPixel = 0.022f;

    private void SetupBetsyWings()
    {
        // Vanilla Main.DrawNPCDirect NPC 551 layout:
        // Extra_82 (2 cols x 5 rows, 168x362 px frames) is the right/back wing anchored at
        // frame pixel (16,176); Extra_81 (266x388 px frames) is the left/front wing anchored
        // at (215,170). Both animate through 9 frames (localAI[0] / 4 % 9).
        var rightRaw = LocalAssets.RawImage("Extra_82");
        var leftRaw = LocalAssets.RawImage("Extra_81");
        if (rightRaw == null || leftRaw == null) return;
        int rightW = rightRaw.GetWidth() / 2;
        int rightH = rightRaw.GetHeight() / 5;
        int leftW = leftRaw.GetWidth() / 2;
        int leftH = leftRaw.GetHeight() / 5;
        for (int i = 0; i < 10; i++)
        {
            int col = i / 5;
            int row = i % 5;
            _betsyWingRightFrames[i] = ImageTexture.CreateFromImage(
                rightRaw.GetRegion(new Rect2I(col * rightW, row * rightH, rightW, rightH)));
            _betsyWingLeftFrames[i] = ImageTexture.CreateFromImage(
                leftRaw.GetRegion(new Rect2I(col * leftW, row * leftH, leftW, leftH)));
        }
        _betsyWingRightMat = new StandardMaterial3D
        {
            AlbedoTexture = _betsyWingRightFrames[0],
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        _betsyWingLeftMat = new StandardMaterial3D
        {
            AlbedoTexture = _betsyWingLeftFrames[0],
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        _betsyWingRight = new MeshInstance3D
        {
            Name = "BetsyWingRight",
            Mesh = new QuadMesh { Size = new Vector2(rightW, rightH) * BetsyWingPixel },
            MaterialOverride = _betsyWingRightMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _betsyWingLeft = new MeshInstance3D
        {
            Name = "BetsyWingLeft",
            Mesh = new QuadMesh { Size = new Vector2(leftW, leftH) * BetsyWingPixel },
            MaterialOverride = _betsyWingLeftMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        bool has3dModel = GetNodeOrNull<Node3D>("Model/Model3D") != null;
        _betsyWingRight.Visible = !has3dModel;
        _betsyWingLeft.Visible = !has3dModel;
        AddChild(_betsyWingRight);
        AddChild(_betsyWingLeft);
    }

    private void UpdateBetsyWings()
    {
        if (_betsyWingLeft == null || _betsyWingRight == null) return;
        // Vanilla localAI[0] advances ~1/tick and wing frame = (int)localAI[0] / 4 % 9.
        int wingFrame = Mathf.Clamp((int)(_betsyAnimClock * 15f) % 9, 0, 8);
        if (wingFrame != _betsyWingFrame)
        {
            _betsyWingFrame = wingFrame;
            if (_betsyWingRightMat != null)
                _betsyWingRightMat.AlbedoTexture = _betsyWingRightFrames[wingFrame];
            if (_betsyWingLeftMat != null)
                _betsyWingLeftMat.AlbedoTexture = _betsyWingLeftFrames[wingFrame];
        }
        var camera = GetViewport()?.GetCamera3D();
        Vector3 screenRight = Vector3.Right;
        Vector3 awayFromCamera = Vector3.Back;
        if (camera != null)
        {
            screenRight = camera.GlobalBasis.X;
            screenRight.Y = 0f;
            if (screenRight.LengthSquared() > 0.0001f)
                screenRight = screenRight.Normalized();
            awayFromCamera = GlobalPosition - camera.GlobalPosition;
            awayFromCamera.Y = 0f;
            if (awayFromCamera.LengthSquared() > 0.0001f)
                awayFromCamera = awayFromCamera.Normalized();
        }
        // Pixel offsets relative to the main 302x170 frame center at Boss GlobalPosition
        // (vanilla origin vector15=(150.5,78); frame center=(151,85)):
        // Extra_82 wing-frame center (+147,-28) px; Extra_81 wing-frame center (-62,-17) px.
        // Screen y is down positive, world Up is +Y. Extra_82 is drawn behind the body and
        // Extra_81 in front (vanilla draw order: Extra_82, body, Extra_81).
        Vector3 center = GlobalPosition;
        _betsyWingRight.GlobalPosition = center + screenRight * (147f * BetsyWingPixel)
            + Vector3.Up * (28f * BetsyWingPixel) + awayFromCamera * 0.12f;
        _betsyWingLeft.GlobalPosition = center + screenRight * (-62f * BetsyWingPixel)
            + Vector3.Up * (17f * BetsyWingPixel) - awayFromCamera * 0.04f;
    }

    private void TickBetsy(float dt)
    {
        if (!_betsyStatsCaptured) CaptureBetsyBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float ticks = dt * 60f;
        _betsyStateTimer += dt;
        int tick = Mathf.FloorToInt(_betsyStateTimer * 60f + 0.0001f);
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;

        switch (_betsyState)
        {
            case 0:
                {
                    if (tick >= 10)
                        EnterBetsyState(1);
                    break;
                }
            case 1:
                {
                    Vector3 away = FlatDirection(GlobalPosition - Player.GlobalPosition);
                    Vector3 destination = playerCenter + away * (300f * BetsyPixelMeters) + Vector3.Up * (200f * BetsyPixelMeters);
                    Vector3 desired = destination - GlobalPosition;
                    desired = desired.LengthSquared() > 0.0001f
                        ? desired.Normalized() * (7.5f * BetsyPxPerTickToMetersPerSecond)
                        : Vector3.Zero;
                    BetsySimpleFly(desired, 0.45f, dt);
                    GlobalPosition += _betsyVelocity * dt;
                    _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                    _betsyBreathDirection = _betsyFacing;
                    if (tick >= 30)
                        ChooseNextBetsyAttack();
                    break;
                }
            case 2:
                {
                    GlobalPosition += _betsyVelocity * dt;
                    if (tick >= 30)
                        EnterBetsyState(1);
                    break;
                }
            case 3:
                {
                    if (tick < 40)
                    {
                        int side = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                        Vector3 destination = playerCenter + new Vector3(-side * (600f * BetsyPixelMeters), 250f * BetsyPixelMeters, 0f);
                        Vector3 to = destination - GlobalPosition;
                        float dist = to.Length();
                        if (dist > 0.001f)
                        {
                            float step = 12f * BetsyPxPerTickToMetersPerSecond * dt;
                            GlobalPosition += to / dist * Mathf.Min(dist, step);
                        }
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        if (dist < 16f * BetsyPixelMeters)
                            _betsyStateTimer = 39f / 60f;
                    }
                    if (tick >= 40)
                    {
                        if (!_betsyFlameSpawned)
                        {
                            _betsyFlameSpawned = true;
                            _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                            Vector3 aim = playerCenter - BetsyBreathOrigin;
                            if (aim.LengthSquared() < 0.001f) aim = new Vector3(_betsyFacing.X, 0f, _betsyFacing.Z);
                            _betsyBreathDirection = aim.Normalized();
                            _betsyVelocity = _betsyBreathDirection * (10f * BetsyPxPerTickToMetersPerSecond);
                            SpawnBetsyFlameBreath();
                        }
                        Vector3 toPlayer = playerCenter - GlobalPosition;
                        float hdist = new Vector2(toPlayer.X, toPlayer.Z).Length();
                        float speed = _betsyVelocity.Length();
                        if (hdist > 550f * BetsyPixelMeters && speed < 20f * BetsyPxPerTickToMetersPerSecond)
                            _betsyVelocity += _betsyBreathDirection * (0.5f * BetsyPxPerTickToMetersPerSecond * 60f * dt);
                        GlobalPosition += _betsyVelocity * dt;
                    }
                    if (tick >= 120)
                        EnterBetsyState(1);
                    break;
                }
            case 4:
                {
                    if (tick < 60)
                    {
                        int side = GlobalPosition.X < Player.GlobalPosition.X ? 1 : -1;
                        Vector3 destination = playerCenter + new Vector3(-side * (1500f * BetsyPixelMeters), 350f * BetsyPixelMeters, 0f);
                        Vector3 desired = destination - GlobalPosition;
                        desired = desired.LengthSquared() > 0.0001f
                            ? desired.Normalized() * (13f * BetsyPxPerTickToMetersPerSecond)
                            : Vector3.Zero;
                        float alpha = 1f - Mathf.Pow(1f - 1f / 30f, Mathf.Max(1f, ticks));
                        _betsyVelocity = _betsyVelocity.Lerp(desired, alpha);
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        if (destination.DistanceTo(GlobalPosition) < 16f * BetsyPixelMeters)
                            _betsyStateTimer = 59f / 60f;
                    }
                    if (tick == 60)
                    {
                        Vector3 aim = playerCenter - GlobalPosition;
                        aim.Y *= 0.25f;
                        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
                        _betsyFireballDirection = aim.Normalized();
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsyVelocity = _betsyFireballDirection * (12f * BetsyPxPerTickToMetersPerSecond);
                    }
                    if (tick > 60)
                    {
                        if (_betsyFireballsThisVolley < 6 && (tick - 61) % 10 == 0)
                        {
                            _betsyFireballsThisVolley++;
                            SpawnBetsyFireball();
                        }
                        Vector3 toFlat = new(Player.GlobalPosition.X - GlobalPosition.X, 0f, Player.GlobalPosition.Z - GlobalPosition.Z);
                        if (toFlat.LengthSquared() > 0.0001f)
                            GlobalPosition += toFlat.Normalized() * (7f * BetsyPxPerTickToMetersPerSecond) * dt;
                        float targetY = playerCenter.Y + 400f * BetsyPixelMeters;
                        GlobalPosition = new Vector3(GlobalPosition.X,
                            Mathf.MoveToward(GlobalPosition.Y, targetY, 6f * BetsyPxPerTickToMetersPerSecond * dt),
                            GlobalPosition.Z);
                        if (tick > 120)
                            GlobalPosition += Vector3.Up * (0.1f * BetsyPxPerTickToMetersPerSecond) * dt;
                    }
                    if (tick >= 180)
                        EnterBetsyState(1);
                    break;
                }
            case 5:
                {
                    // 3D adaptation: rotate the 32 px/tick orbit horizontally around the vertical
                    // axis while pulling toward the player, avoiding an off-screen vertical loop.
                    float sign = Player.GlobalPosition.X >= GlobalPosition.X ? 1f : -1f;
                    _betsyVelocity = _betsyVelocity.Rotated(Vector3.Up, -Mathf.Tau / 60f * sign * ticks);
                    Vector3 toTarget = playerCenter - GlobalPosition;
                    if (toTarget.LengthSquared() > 0.0001f)
                        GlobalPosition += toTarget.Normalized() * (10f * BetsyPxPerTickToMetersPerSecond) * dt;
                    GlobalPosition += _betsyVelocity * dt;
                    GlobalPosition += Vector3.Up * (0.1f * BetsyPxPerTickToMetersPerSecond) * dt;
                    if (tick >= 60)
                    {
                        _betsyVelocity *= 0.5f;
                        EnterBetsyState(1);
                    }
                    break;
                }
            case 6:
                {
                    if (_betsySubPhase == 0)
                    {
                        Vector3 destination = playerCenter + Vector3.Up * (200f * BetsyPixelMeters);
                        Vector3 desired = destination - GlobalPosition;
                        desired = desired.LengthSquared() > 0.0001f
                            ? desired.Normalized() * (15f * BetsyPxPerTickToMetersPerSecond)
                            : Vector3.Zero;
                        BetsySimpleFly(desired, 0.9f, dt);
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsySubTimer++;
                        if (GlobalPosition.DistanceTo(playerCenter) < 350f * BetsyPixelMeters || _betsySubTimer >= 180)
                        {
                            _betsySubPhase = 1;
                            _betsySubTimer = 1;
                        }
                    }
                    else
                    {
                        int subTick = _betsySubTimer;
                        if (subTick < 20)
                            _betsyVelocity *= Mathf.Pow(0.95f, Mathf.Clamp(ticks, 0f, 4f));
                        else
                            _betsyVelocity *= Mathf.Pow(0.98f, Mathf.Clamp(ticks, 0f, 4f));
                        if (subTick == 20)
                        {
                            if (_betsyVelocity.Y > 0f) _betsyVelocity.Y /= 3f;
                            _betsyVelocity.Y -= 3f * BetsyPxPerTickToMetersPerSecond;
                        }
                        if (subTick is 20 or 45 or 70)
                            SpawnBetsyWyvernNearby();
                        GlobalPosition += _betsyVelocity * dt;
                        _betsyFacing = FlatDirection(Player.GlobalPosition - GlobalPosition);
                        _betsySubTimer++;
                        if (_betsySubTimer >= 90)
                            EnterBetsyState(1);
                    }
                    break;
                }
        }

        Velocity = Vector3.Zero;
        UpdateBetsyPresentation(dt);
    }

    private static int BetsyBreathFrame(int tick, int attackStart, int recoverStart, int total)
    {
        if (tick < 5) return 5;
        if (tick < attackStart - 6) return 6;
        if (tick < attackStart - 3) return 7;
        if (tick < attackStart) return 8;
        if (tick >= total - recoverStart + 3)
        {
            if (tick >= total - recoverStart + 8) return 0;
            if (tick >= total - recoverStart + 5) return 7;
            return 8;
        }
        return 9 + (tick / 3) % 2;
    }

    private void UpdateBetsyPresentation(float dt)
    {
        _betsyAnimClock += dt;
        UpdateBetsyWings();
        if (MainSprite == null) return;
        int tick = Mathf.FloorToInt(_betsyStateTimer * 60f + 0.0001f);
        int frame;
        switch (_betsyState)
        {
            case 3:
                frame = BetsyBreathFrame(tick, 40, 25, 120);
                break;
            case 4:
                if (tick < 5) frame = 5;
                else if (tick < 54) frame = 6;
                else if (tick < 57) frame = 7;
                else if (tick < 60) frame = 8;
                else if (tick < 123) frame = 9 + (tick / 3) % 2;
                else if (tick < 128) frame = 8;
                else if (tick < 133) frame = 7;
                else frame = 0;
                break;
            case 5:
                frame = 3;
                break;
            case 6:
                {
                    if (_betsySubPhase == 0)
                    {
                        int cycle = (int)(_betsyAnimClock * 8f) % 4;
                        frame = 1 + cycle;
                    }
                    else
                    {
                        int phaseTick = Mathf.Max(0, _betsySubTimer / 8);
                        int[] seq = [1, 2, 3, 4, 3, 4, 3, 2, 1, 2, 3, 4];
                        frame = seq[Mathf.Clamp(phaseTick, 0, seq.Length - 1)];
                    }
                    break;
                }
            default:
                frame = (int)(_betsyAnimClock * 9f) % 5;
                break;
        }
        if (frame != _betsyLastFrame)
        {
            _betsyLastFrame = frame;
            MainSprite.ShowFrame(frame);
        }
    }

    /// <summary>
    /// Vanilla 1.4.5.8 RegisterBoss_Betsy + RegisterBossTrophies normal drops:
    /// 1/10 trophy all modes; Old One's Army Tier 3 victory awards 60 Defender Medals;
    /// Classic/Journey 1/7 mask, 1/4 Betsy's Wings, and one of Aerial Bane /
    /// Flying Dragon / Betsy's Wrath / Sky Dragon's Fury. Expert/Master use bag 3860
    /// in SpawnDifficultyBonusDrops.
    /// </summary>
    private void SpawnBetsyDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("BossTrophyBetsy", 1, "Betsy");
        SpawnItemDrop("DefenderMedal", 60, "Betsy");
        if (main.WorldDifficulty is "Expert" or "Master" or "Legendary") return;
        if (GD.Randi() % 7 == 0) SpawnItemDrop("BossMaskBetsy", 1, "Betsy");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("BetsyWings", 1, "Betsy");
        string[] pool = ["DD2BetsyBow", "DD2SquireBetsySword", "ApprenticeStaffT3", "MonkStaffT3"];
        SpawnItemDrop(pool[GD.RandRange(0, pool.Length - 1)], 1, "Betsy");
    }

    // ===== Deerclops (NPC 668), vanilla 1.4.5.8 AI_123_Deerclops =====
    private static readonly int[] DeerclopsAttack1Frames =
        [12, 13, 14, 13, 14, 13, 14, 13, 14, 15, 16, 17];
    private static readonly int[] DeerclopsAttack2Frames =
        [12, 15, 16, 17, 17, 17, 17, 13, 18, 18, 18, 18, 12];
    private static readonly int[] DeerclopsAttack3Frames =
        [19, 20, 21, 22, 21, 22, 21, 22, 23, 24, 23, 24, 23, 24, 20, 19];

    private const float DeerPixelMeters = 0.03125f; // 16 px tile = 0.5 m
    private const float DeerHorizSpeedScale = DeerPixelMeters * 60f; // px/tick -> m/s

    private void CaptureDeerclopsBaseStats()
    {
        if (_deerStatsCaptured) return;
        _deerStatsCaptured = true;
        _deerBaseDamage = ContactDamage;
        _deerBaseDefense = Health?.Defense ?? 0;
        if (BossCatalog.TryGet(TypeId, out var def))
            _deerHalfHeight = 240f * def.PixelWorldSize * 0.5f;
        _deerTimeLeftTicks = 86400f;
    }

    // Extra terrain/VFX/pet-gap fields for COM-21 Deerclops parity.
    private MeshInstance3D? _deerAuraMesh;
    private StandardMaterial3D? _deerAuraMaterial;
    private readonly Dictionary<int, ImageTexture> _deerAuraFrameCache = new();
    private bool _deerGrounded;
    private float _deerGroundTopWorldY;
    private float _deerAirTime;
    private float _deerShakeTrauma;
    private Camera3D? _deerShakeCamera;
    private float _deerIceSoundCooldown;
    private bool _deerStartShakeDone;
    private bool _deerSecondScreamDone;
    private bool _deerLateScreamDone;
    private bool _deerRubbleSoundDone;
    private bool _deerShadowHandsDone;
    private bool _deerTeleportedDone;
    private const float DeerGravity = 38f;
    private const float DeerJumpSpeed = 13.5f;
    private const float DeerMaxFallSpeed = 24f;
    private const float DeerBodyHalfWidth = 0.72f;

    public bool DeerclopsGrounded => _deerGrounded;
    public int DeerclopsJumps { get; private set; }
    public int DeerclopsTerrainCollisionHits { get; private set; }
    public float DeerclopsLastGroundY => _deerGroundTopWorldY;
    public float DeerclopsLastSpikeOriginY { get; private set; }
    public int DeerclopsDustBurstsSpawned { get; private set; }
    public int DeerclopsScreamCount { get; private set; }
    public int DeerclopsRubbleSoundCount { get; private set; }
    public int DeerclopsStepSoundCount { get; private set; }
    public int DeerclopsIceSoundCount { get; private set; }
    public int DeerclopsHitSoundCount { get; private set; }
    public int DeerclopsDeathSoundCount { get; private set; }
    public int DeerclopsShakeEvents { get; private set; }
    public float DeerclopsShakeTrauma => _deerShakeTrauma;
    public bool DeerclopsAuraVisible => _deerAuraMesh != null && _deerAuraMesh.Visible;
    public string DeerclopsAuraSpriteName => "Extra_245";
    public int DeerclopsAuraFrame { get; private set; }

    /// <summary>Force the fade-charge value (0..30) for deterministic tests/showcases.</summary>
    public void ForceDeerclopsFadeCharge(float value) => _deerFadeCharge = Mathf.Clamp(value, 0f, 30f);

    private void SetupDeerclopsAura()
    {
        if (_deerAuraMesh != null || MainSprite == null) return;
        float pixel = BossCatalog.TryGet(TypeId, out var def) ? def.PixelWorldSize : 0.023f;
        _deerAuraMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.16f, 0.16f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            NoDepthTest = true,
            RenderPriority = 2,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.12f, 0.12f),
            EmissionEnergyMultiplier = 0.8f,
        };
        _deerAuraMesh = new MeshInstance3D
        {
            Name = "DeerclopsEyeAura",
            Mesh = new QuadMesh { Size = new Vector2(218f * pixel, 240f * pixel) },
            MaterialOverride = _deerAuraMaterial,
            Position = MainSprite.Position,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        MainSprite.GetParent()?.AddChild(_deerAuraMesh);
        DeerclopsAuraFrame = -1;
    }

    private ImageTexture? GetDeerclopsAuraTexture(int frame)
    {
        if (_deerAuraFrameCache.TryGetValue(frame, out var cached)) return cached;
        var raw = LocalAssets.RawImage("Extra_245");
        if (raw == null) return null;
        int cellW = raw.GetWidth() / 5;
        int cellH = raw.GetHeight() / 5;
        if (cellW <= 0 || cellH <= 0) return null;
        // NPC_668 / Extra_245 draw rectangles use 5 columns x 5 rows row-major indexing:
        // rectangle = value.Frame(5, 5, frame / 5, frame % 5).
        int col = frame / 5;
        int row = frame % 5;
        if (col < 0 || col >= 5 || row < 0 || row >= 5) return null;
        var region = raw.GetRegion(new Rect2I(col * cellW, row * cellH, cellW, cellH));
        var tex = ImageTexture.CreateFromImage(region);
        _deerAuraFrameCache[frame] = tex;
        return tex;
    }

    private void PlayDeerclopsScreamSfx()
    {
        SoundManager.Play($"deerclops_scream_{GD.RandRange(0, 2)}", -1f, 0.03f);
        DeerclopsScreamCount++;
    }

    private void PlayDeerclopsRubbleSfx()
    {
        SoundManager.Play("deerclops_rubble_attack", -6f, 0.03f);
        DeerclopsRubbleSoundCount++;
    }

    private void PlayDeerclopsStepSfx()
    {
        SoundManager.Play("deerclops_step", -14f, 0.04f);
        DeerclopsStepSoundCount++;
    }

    private void PlayDeerclopsIceSfx()
    {
        SoundManager.Play($"deerclops_ice_attack_{GD.RandRange(0, 2)}", -14f, 0.03f);
        DeerclopsIceSoundCount++;
    }

    private void PlayDeerclopsHitSfx()
    {
        SoundManager.Play($"deerclops_hit_{GD.RandRange(0, 2)}", -9f, 0.04f);
        DeerclopsHitSoundCount++;
    }

    private void PlayDeerclopsDeathSfx()
    {
        SoundManager.Play("deerclops_death", 0f, 0.02f);
        DeerclopsDeathSoundCount++;
    }

    private void SpawnDeerclopsDust(Vector3 worldPosition, int count, Color color,
        float speed = 1.8f, float spread = 0.65f, float duration = 0.5f, float scale = 0.12f)
    {
        var main = MainScene;
        if (main == null) return;
        DeerclopsDustBurst.Spawn(main, worldPosition, count, color, speed, spread, duration, scale);
        DeerclopsDustBurstsSpawned++;
    }

    private void AddDeerclopsShake(float amount)
    {
        if (TypeId != "Deerclops") return;
        float clamped = Mathf.Clamp(amount, 0f, 1f);
        if (clamped <= _deerShakeTrauma) return;
        _deerShakeTrauma = clamped;
        DeerclopsShakeEvents++;
    }

    private void UpdateDeerclopsShake(float dt)
    {
        if (TypeId != "Deerclops") return;
        if (_deerShakeTrauma > 0f)
        {
            _deerShakeTrauma = Mathf.Max(0f, _deerShakeTrauma - dt * 2.4f);
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                if (_deerShakeCamera != null && _deerShakeCamera != cam &&
                    GodotObject.IsInstanceValid(_deerShakeCamera))
                {
                    _deerShakeCamera.HOffset = 0f;
                    _deerShakeCamera.VOffset = 0f;
                }
                _deerShakeCamera = cam;
                float s = _deerShakeTrauma * _deerShakeTrauma;
                cam.HOffset = ((float)GD.RandRange(-1.0, 1.0)) * 0.18f * s;
                cam.VOffset = ((float)GD.RandRange(-1.0, 1.0)) * 0.16f * s;
            }
        }
        else
        {
            ResetDeerclopsShakeCamera();
        }
    }

    private void ResetDeerclopsShakeCamera()
    {
        if (_deerShakeCamera != null && GodotObject.IsInstanceValid(_deerShakeCamera))
        {
            _deerShakeCamera.HOffset = 0f;
            _deerShakeCamera.VOffset = 0f;
        }
        _deerShakeCamera = null;
        _deerShakeTrauma = 0f;
    }

    private static float DeerclopsTerrainScale(VoxelTerrain terrain)
    {
        float scale = Mathf.Abs(terrain.GlobalTransform.Basis.Y.Y);
        return scale > 0.001f ? scale : Constants.BlockSize;
    }

    private static bool DeerclopsCellIsSolidBlock(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        return model != 0 && Blocks.IsSolidModel(model);
    }

    private static float? DeerclopsFindGroundTopWorld(VoxelTerrain terrain, VoxelTool tool,
        Vector3 worldPoint, float bottomWorldY, float maxDownBlocks = 95f)
    {
        Vector3 local = terrain.ToLocal(new Vector3(worldPoint.X, bottomWorldY, worldPoint.Z));
        int cellX = Mathf.FloorToInt(local.X);
        int cellZ = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y + 0.12f);
        int minY = startY - Mathf.CeilToInt(maxDownBlocks);
        for (int y = startY; y >= minY; y--)
        {
            if (!DeerclopsCellIsSolidBlock(tool, new Vector3I(cellX, y, cellZ))) continue;
            Vector3 topLocal = new(local.X, y + 1f, local.Z);
            return terrain.ToGlobal(topLocal).Y;
        }
        return null;
    }

    private bool DeerclopsBodyBlocked(VoxelTerrain terrain, VoxelTool tool, Vector3 center)
    {
        float scale = DeerclopsTerrainScale(terrain);
        Vector3 local = terrain.ToLocal(center);
        float halfLocal = DeerBodyHalfWidth / scale;
        float bottomLocal = local.Y - _deerHalfHeight / scale;
        float[] heights = [0.35f, 1.35f, 2.5f];
        for (int xIndex = -1; xIndex <= 1; xIndex++)
        {
            for (int zIndex = -1; zIndex <= 1; zIndex++)
            {
                float sx = local.X + xIndex * halfLocal;
                float sz = local.Z + zIndex * halfLocal;
                int cx = Mathf.FloorToInt(sx);
                int cz = Mathf.FloorToInt(sz);
                foreach (float hWorld in heights)
                {
                    int cy = Mathf.FloorToInt(bottomLocal + hWorld / scale);
                    if (DeerclopsCellIsSolidBlock(tool, new Vector3I(cx, cy, cz)))
                        return true;
                }
            }
        }
        return false;
    }

    private float DeerclopsGroundCenterY()
    {
        var terrain = MainScene?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, GlobalPosition,
                    GlobalPosition.Y - _deerHalfHeight + 2f, 95f) is { } ground)
                return ground + _deerHalfHeight;
        }
        return GlobalPosition.Y;
    }

    private bool DeerclopsExpertMode() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private int DeerclopsHazardDamage(int classicBase)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private static string DeerclopsStateName(int state) => state switch
    {
        0 => "Idle",
        1 => "ForwardSpikes",
        2 => "GroundSlam",
        3 => "SlowRoar",
        4 => "BothSidesSpikes",
        5 => "ShadowHands",
        6 => "GoHome",
        7 => "TeleportHome",
        8 => "Despawn",
        _ => "Idle",
    };

    private void EnterDeerState(int state, string attackName = "")
    {
        _deerState = state;
        _deerStateTimer = 0f;
        _deerStartShakeDone = false;
        _deerSecondScreamDone = false;
        _deerLateScreamDone = false;
        _deerRubbleSoundDone = false;
        _deerShadowHandsDone = false;
        _deerTeleportedDone = false;
        if (state is 2 or 3 or 5 or 6 or 7 or 8)
            _deerCloseSpikeCount = 0;
        if (state is 1 or 2 or 4)
        {
            _deerFacing = FlatTowardPlayer();
            _deerFacing.Y = 0f;
            if (_deerFacing.LengthSquared() < 0.0001f) _deerFacing = Vector3.Right;
            _deerFacing = _deerFacing.Normalized();
        }
        if (MainSprite != null)
            MainSprite.Scale = Vector3.One;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastDeerclopsAttack = attackName;
            DeerclopsAttackCount++;
        }
        if (state is 1 or 2 or 4)
            PlayDeerclopsScreamSfx();
    }

    /// <summary>Force a Deerclops AI_123 state (tests/showcase).</summary>
    public void ForceDeerclopsAttack(string kind)
    {
        if (TypeId != "Deerclops" || IsDead) return;
        if (!_deerStatsCaptured) CaptureDeerclopsBaseStats();
        switch (kind)
        {
            case "Idle": EnterDeerState(0); break;
            case "ForwardSpikes":
                _deerCloseSpikeCount = 1;
                EnterDeerState(1, "ForwardSpikes");
                break;
            case "GroundSlam": EnterDeerState(2, "GroundSlam"); break;
            case "SlowRoar": EnterDeerState(3, "SlowRoar"); break;
            case "BothSidesSpikes":
                _deerCloseSpikeCount = 2;
                EnterDeerState(4, "BothSidesSpikes");
                break;
            case "ShadowHands": EnterDeerState(5, "ShadowHands"); break;
            case "GoHome": EnterDeerState(6, "GoHome"); break;
            case "TeleportHome": EnterDeerState(7, "TeleportHome"); break;
            case "Despawn": EnterDeerState(8, "Despawn"); break;
        }
    }

    private DeerclopsBossProjectile? SpawnDeerclopsProjectile(string kind, Vector3 origin, int damage,
        float radius, float lifeSeconds, string spriteName, int spriteFrames,
        System.Action<DeerclopsBossProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new DeerclopsBossProjectile
        {
            Name = $"Deerclops{kind}",
            Kind = kind,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            BoltColor = new Color(0.72f, 0.92f, 1f),
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            DisableTerrainCollision = true,
        };
        configure?.Invoke(projectile);
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private void SpawnDeerclopsSpike(Vector3 basePos, Vector3 direction, float distance, Vector3? explicitOrigin = null)
    {
        Vector3 dir = direction; dir.Y = 0f;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Right;
        dir = dir.Normalized();
        Vector3 targetXZ = basePos + dir * distance;
        Vector3 origin = explicitOrigin ?? targetXZ;
        if (!explicitOrigin.HasValue)
        {
            // Vanilla FindBestY: scan the column at the target X for the walkable surface
            // near the encounter ground plane instead of using the boss/player flat Y.
            float fallbackGround = basePos.Y - _deerHalfHeight;
            float groundY = fallbackGround;
            var terrain = MainScene?.Terrain;
            if (terrain != null)
            {
                using var tool = terrain.GetVoxelTool();
                if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, targetXZ,
                        fallbackGround + 3f, 95f) is { } ground)
                    groundY = ground;
            }
            origin = new Vector3(targetXZ.X, groundY + 0.08f, targetXZ.Z);
        }
        DeerclopsLastSpikeOriginY = origin.Y;
        var projectile = SpawnDeerclopsProjectile("IceSpike", origin, DeerclopsHazardDamage(13), 0.45f, 20f / 60f,
            "Projectile_961", 1, p => p.Velocity = Vector3.Zero);
        if (projectile != null)
        {
            DeerclopsSpikesSpawned++;
            SpawnDeerclopsDust(origin + Vector3.Up * 0.1f, 2, new Color(0.72f, 0.90f, 1f),
                1.3f, 0.4f, 0.32f, 0.075f);
            if (_deerIceSoundCooldown <= 0f)
            {
                PlayDeerclopsIceSfx();
                _deerIceSoundCooldown = 0.06f;
            }
        }
    }

    private void SpawnDeerclopsChunk(int offset)
    {
        Vector3 flat = _deerFacing;
        flat.Y = 0f;
        if (flat.LengthSquared() < 0.0001f) flat = FlatTowardPlayer();
        flat = flat.Normalized();
        Vector3 origin = Vector3.Zero;
        bool foundGround = false;
        var terrain = MainScene?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                // Vanilla ShootRubbleUp: source = boss.Top tile, X += direction*3, Y -= 10;
                // scan downward 35 rows for the first solid tile in each column (whichOne = offset).
                float scale = DeerclopsTerrainScale(terrain);
                Vector3 bossLocal = terrain.ToLocal(GlobalPosition);
                Vector3 probeWorld = GlobalPosition + flat * ((3 + offset) * Constants.BlockSize);
                Vector3 probeLocal = terrain.ToLocal(probeWorld);
                int cellX = Mathf.FloorToInt(probeLocal.X);
                int cellZ = Mathf.FloorToInt(probeLocal.Z);
                int topCellY = Mathf.FloorToInt(bossLocal.Y + _deerHalfHeight / scale);
                int startY = topCellY - 10;
                for (int i = 0; i < 35; i++)
                {
                    int cellY = startY + i;
                    if (!DeerclopsCellIsSolidBlock(tool, new Vector3I(cellX, cellY, cellZ))) continue;
                    Vector3 topWorld = terrain.ToGlobal(new Vector3(cellX + 0.5f, cellY + 1f, cellZ + 0.5f));
                    origin = topWorld + Vector3.Up * 0.05f;
                    foundGround = true;
                    break;
                }
            }
        }
        if (!foundGround)
        {
            Vector3 fallbackBase = new(GlobalPosition.X, GlobalPosition.Y - _deerHalfHeight + 0.30f, GlobalPosition.Z);
            origin = fallbackBase + flat * ((3 + offset) * 0.5f);
        }
        // Vanilla: (0,-1).RotatedBy(whichOne * direction * 0.7 * PI/4 / 20).
        float angle = offset * 0.7f * Mathf.Pi / 4f / 20f;
        Vector3 direction = (Vector3.Up * Mathf.Cos(angle) + flat * Mathf.Sin(angle)).Normalized();
        float speed = (8f + GD.Randf() * 8f) * DeerHorizSpeedScale;
        var projectile = SpawnDeerclopsProjectile("IceChunk", origin, DeerclopsHazardDamage(18), 0.55f, 220f / 60f,
            "Projectile_962", 1, p =>
            {
                p.Velocity = direction * speed;
                p.Gravity = 0.15f * 60f * 60f * DeerPixelMeters; // 0.15 px/tick^2
            });
        if (projectile != null)
        {
            DeerclopsChunksSpawned++;
            SpawnDeerclopsDust(origin, 2, new Color(0.88f, 0.95f, 1f), 1.5f, 0.45f, 0.36f, 0.085f);
        }
    }

    private void SpawnDeerclopsShadowHand(int slot = -1)
    {
        if (Player == null || MainScene?.Network?.IsClient == true) return;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.85f;
        // Vanilla RandomizeInsanityShadowFor places hostile Insanity Shadows around the
        // target at 200 px; spread the six state-5 hands evenly around the ring in 3D.
        float angle = slot >= 0
            ? slot * Mathf.Tau / 6f + (float)GD.RandRange(-0.22, 0.22)
            : (float)GD.RandRange(0.0, Mathf.Tau);
        Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 origin = target + dir * (200f * DeerPixelMeters);
        Vector3 dash = -dir;
        var projectile = SpawnDeerclopsProjectile("ShadowHand", origin, DeerclopsHazardDamage(10), 0.9f, 2.2f,
            "Projectile_965", 1, p =>
            {
                p.WaitSeconds = 0.45f + GD.Randf() * 0.2f;
                p.TelegraphDirection = dash;
                p.DashSpeed = 8f * 1.875f; // variation 2 max 8 px/tick
                p.Velocity = Vector3.Zero;
            });
        if (projectile != null) DeerclopsShadowHandsSpawned++;
    }

    private void DeerclopsMoveToward(VoxelTool tool, VoxelTerrain terrain, float dt, bool haltMovement, bool goHome)
    {
        if (Player == null) return;
        float hpFrac = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;
        // Vanilla: speed 3.5 + 1*(1-lifePercent) px/tick, accel lerp 1/4 per tick,
        // stop decel *0.9 per tick, stop when |dx| < 80px (2.5 m).
        float speed = (3.5f + 1f * (1f - hpFrac)) * DeerHorizSpeedScale;
        Vector3 target = goHome ? _deerHome : Player.GlobalPosition;
        Vector3 delta = target - GlobalPosition;
        delta.Y = 0f;
        float distance = delta.Length();
        float ticks = dt * 60f;
        Vector3 horizontal = new(_deerVelocity.X, 0f, _deerVelocity.Z);
        bool flag = distance < 80f * DeerPixelMeters;
        if (haltMovement || flag)
        {
            horizontal *= Mathf.Pow(0.9f, Mathf.Clamp(ticks, 0f, 4f));
            if (horizontal.Length() < 0.1f) horizontal = Vector3.Zero;
        }
        else if (distance > 0.001f)
        {
            Vector3 desired = delta / distance * speed;
            horizontal = horizontal.Lerp(desired, 1f - Mathf.Pow(0.75f, Mathf.Clamp(ticks, 0f, 4f)));
        }
        Vector3 pos = GlobalPosition;
        bool blocked = false;
        if (Mathf.Abs(horizontal.X) > 0.001f)
        {
            Vector3 cand = pos + new Vector3(horizontal.X * dt, 0f, 0f);
            if (DeerclopsBodyBlocked(terrain, tool, cand))
            {
                blocked = true;
                horizontal.X = 0f;
                DeerclopsTerrainCollisionHits++;
            }
            else pos = cand;
        }
        if (Mathf.Abs(horizontal.Z) > 0.001f)
        {
            Vector3 cand = pos + new Vector3(0f, 0f, horizontal.Z * dt);
            if (DeerclopsBodyBlocked(terrain, tool, cand))
            {
                blocked = true;
                horizontal.Z = 0f;
                DeerclopsTerrainCollisionHits++;
            }
            else pos = cand;
        }
        bool wasGroundedBefore = _deerGrounded;
        float vertical = _deerVelocity.Y;
        if (blocked && wasGroundedBefore && vertical <= 21.0f)
        {
            // Real terrain jump: when the boss's voxel body is blocked by a hill/block step,
            // launch upward toward vanilla's -8 px/tick lift (scaled for 3D mass).
            vertical = DeerJumpSpeed;
            DeerclopsJumps++;
            wasGroundedBefore = false;
            SpawnDeerclopsDust(new Vector3(pos.X, pos.Y - _deerHalfHeight + 0.15f, pos.Z), 5,
                new Color(0.90f, 0.96f, 1f), 1.7f, 0.65f, 0.42f, 0.10f);
        }
        bool groundedNow = false;
        float bottomBefore = pos.Y - _deerHalfHeight;
        float? ground = DeerclopsFindGroundTopWorld(terrain, tool, pos, bottomBefore, 95f);
        if (vertical <= 0f)
        {
            if (ground.HasValue && wasGroundedBefore && bottomBefore <= ground.Value + 0.12f &&
                bottomBefore >= ground.Value - 0.35f)
            {
                pos.Y = ground.Value + _deerHalfHeight;
                vertical = 0f;
                groundedNow = true;
                _deerGroundTopWorldY = ground.Value;
            }
            else
            {
                vertical = Mathf.Max(-DeerMaxFallSpeed, vertical - DeerGravity * dt);
                float nextBottom = pos.Y - _deerHalfHeight + vertical * dt;
                if (ground.HasValue && vertical < 0f && nextBottom <= ground.Value)
                {
                    pos.Y = ground.Value + _deerHalfHeight;
                    vertical = 0f;
                    groundedNow = true;
                    _deerGroundTopWorldY = ground.Value;
                }
                else
                {
                    pos.Y += vertical * dt;
                    if (ground.HasValue) _deerGroundTopWorldY = ground.Value;
                }
            }
        }
        else
        {
            vertical = Mathf.Max(-DeerMaxFallSpeed, vertical - DeerGravity * dt);
            pos.Y += vertical * dt;
            if (ground.HasValue) _deerGroundTopWorldY = ground.Value;
        }
        bool wasGrounded = wasGroundedBefore;
        _deerGrounded = groundedNow;
        if (groundedNow && !wasGrounded && _deerAirTime > 0.12f)
        {
            SpawnDeerclopsDust(new Vector3(pos.X, _deerGroundTopWorldY + 0.12f, pos.Z), 6,
                new Color(0.90f, 0.96f, 1f), 2.0f, 0.8f, 0.45f, 0.11f);
            AddDeerclopsShake(0.35f);
            PlayDeerclopsStepSfx();
        }
        _deerAirTime = groundedNow ? 0f : _deerAirTime + dt;
        GlobalPosition = pos;
        _deerVelocity = new Vector3(horizontal.X, vertical, horizontal.Z);
        _deerHorizontal = new Vector2(horizontal.X, horizontal.Z);
    }

    private Vector2 _deerHorizontal;
    private float _deerWalkCounter;

    private void TickDeerclops(float dt)
    {
        if (!_deerStatsCaptured) CaptureDeerclopsBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (!_deerHomeSet)
        {
            _deerHome = GlobalPosition;
            _deerHomeSet = true;
        }
        _deerTimeLeftTicks = Mathf.Max(0f, _deerTimeLeftTicks - dt * 60f);
        _deerIceSoundCooldown = Mathf.Max(0f, _deerIceSoundCooldown - dt);
        float ticks = dt * 60f;

        float hpFrac = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        float distanceToPlayer = GlobalPosition.DistanceTo(playerCenter);
        bool far = distanceToPlayer >= 450f * DeerPixelMeters;
        _deerFadeCharge = Mathf.Clamp(_deerFadeCharge + (far ? ticks : -ticks), 0f, 30f);
        bool immune = _deerFadeCharge >= 30f;

        // Expert/Master SpawnPassiveShadowHands: 80 ticks at full HP down to 40 at 0% HP.
        if (DeerclopsExpertMode())
        {
            _deerShadowClock += ticks;
            float interval = 40f + 40f * hpFrac;
            if (_deerShadowClock >= interval)
            {
                _deerShadowClock = 0f;
                SpawnDeerclopsShadowHand();
            }
        }
        else
        {
            _deerShadowClock = 0f;
        }

        bool haltMovement = false;
        bool goHome = false;
        _deerStateTimer += dt;
        int tick = Mathf.FloorToInt(_deerStateTimer * 60f + 0.0001f);

        switch (_deerState)
        {
            case 0:
                {
                    // Vanilla ShouldRunAway(isChasing:true): dead player or >= 2400 px (75 m).
                    if (Player.IsDead || distanceToPlayer >= 2400f * DeerPixelMeters)
                    {
                        EnterDeerState(6, "GoHome");
                        break;
                    }
                    bool grounded = _deerGrounded;
                    float hdist = new Vector2(Player.GlobalPosition.X - GlobalPosition.X,
                        Player.GlobalPosition.Z - GlobalPosition.Z).Length();
                    float vdiff = Mathf.Abs(playerCenter.Y - GlobalPosition.Y);
                    bool flag4 = hdist >= vdiff * 0.6f || Mathf.Sqrt(hdist * hdist + vdiff * vdiff) < 48f * DeerPixelMeters;
                    bool flag5 = vdiff <= 4.5f;
                    if (grounded && hdist < 120f * DeerPixelMeters && flag5 && _deerCloseSpikeCount >= 2)
                    {
                        EnterDeerState(4, "BothSidesSpikes");
                        break;
                    }
                    if (grounded && hdist < 120f * DeerPixelMeters && flag5 && flag4)
                    {
                        _deerCloseSpikeCount++;
                        EnterDeerState(1, "ForwardSpikes");
                        break;
                    }
                    bool moving = _deerHorizontal.Length() > 0.05f;
                    if (grounded && moving && tick >= 240)
                    {
                        EnterDeerState(2, "GroundSlam");
                        break;
                    }
                    if (grounded && !moving && tick >= 90)
                    {
                        EnterDeerState(5, "ShadowHands");
                        break;
                    }
                    if (grounded && tick >= 120 && !Player.HasBuff("Slow") &&
                        hdist > 100f * DeerPixelMeters)
                    {
                        EnterDeerState(3, "SlowRoar");
                        break;
                    }
                    break;
                }
            case 1:
                {
                    haltMovement = true;
                    // Vanilla MakeSpikesForward: starts at tick 36, 4 spikes per 4 ticks,
                    // xOffset 0..19 placed 3 tiles in front of the boss.
                    if (tick >= 36 && !_deerStartShakeDone)
                    {
                        _deerStartShakeDone = true;
                        AddDeerclopsShake(0.65f);
                    }
                    if (tick >= 36 && tick < 80 && (tick - 36) % 4 == 0)
                    {
                        int groupStart = (tick - 36) / 4 * 4;
                        for (int i = groupStart; i < groupStart + 4 && i < 20; i++)
                            SpawnDeerclopsSpike(GlobalPosition, _deerFacing, (3 + i) * 0.5f);
                    }
                    if (tick >= 80)
                        EnterDeerState(0);
                    break;
                }
            case 2:
                {
                    haltMovement = true;
                    // Vanilla ShootRubbleUp: 20 chunks, one per tick from tick 32..51;
                    // screams at tick 0 and tick 12, rubble sound + downward camera punch at tick 32.
                    if (tick >= 12 && !_deerSecondScreamDone)
                    {
                        _deerSecondScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 32 && !_deerRubbleSoundDone)
                    {
                        _deerRubbleSoundDone = true;
                        PlayDeerclopsRubbleSfx();
                        AddDeerclopsShake(0.8f);
                    }
                    if (tick >= 32 && tick < 52)
                        SpawnDeerclopsChunk(tick - 32);
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 3:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    // Vanilla: ticks 28..60 step 4 apply Slow (buff 32) for 720 ticks (12 s) within 800 px.
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                    {
                        AddDeerclopsShake(0.5f);
                        if (GlobalPosition.DistanceTo(playerCenter) < 800f * DeerPixelMeters &&
                            !Player.HasBuff("Slow"))
                        {
                            Player.ApplyBuff("Slow", 12f);
                            DeerclopsSlowApplications++;
                        }
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 4:
                {
                    haltMovement = true;
                    // Vanilla MakeSpikesBothSides: from tick 56, pairs of xOffset 0..14 on each side.
                    if (tick >= 56 && !_deerStartShakeDone)
                    {
                        _deerStartShakeDone = true;
                        AddDeerclopsShake(0.65f);
                    }
                    if (tick >= 56)
                    {
                        int num4 = tick - 56;
                        if (num4 >= 0 && num4 < 30 && num4 % 2 == 0)
                        {
                            for (int i = num4; i < num4 + 2 && i < 15; i++)
                            {
                                SpawnDeerclopsSpike(GlobalPosition, _deerFacing, i * 0.5f);
                                SpawnDeerclopsSpike(GlobalPosition, -_deerFacing, i * 0.5f);
                            }
                        }
                    }
                    if (tick >= 90)
                        EnterDeerState(0);
                    break;
                }
            case 5:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                        AddDeerclopsShake(0.45f);
                    if (tick >= 30 && !_deerShadowHandsDone)
                    {
                        _deerShadowHandsDone = true;
                        for (int i = 0; i < 6; i++)
                            SpawnDeerclopsShadowHand(i);
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 6:
                {
                    // Vanilla ShouldRunAway(isChasing:false): player alive, within 2400 px, and in
                    // Snow or within 480 px of the boss home -> return to idle/chase.
                    bool playerNear = !Player.IsDead && distanceToPlayer < 2400f * DeerPixelMeters;
                    bool snowOrNearHome = Player.IsInSnowZone() ||
                        Player.GlobalPosition.DistanceTo(_deerHome) <= 480f * DeerPixelMeters;
                    if (playerNear && snowOrNearHome)
                    {
                        EnterDeerState(0);
                        break;
                    }
                    if (_deerTimeLeftTicks <= 0f)
                    {
                        EnterDeerState(8, "Despawn");
                        break;
                    }
                    goHome = true;
                    float homeDist3 = GlobalPosition.DistanceTo(_deerHome);
                    if (homeDist3 < 1020f * DeerPixelMeters &&
                        (_deerStateTimer * 60f % 600f) < 420f)
                        haltMovement = true;
                    if (homeDist3 >= 1020f * DeerPixelMeters && tick >= 1500)
                        EnterDeerState(7, "TeleportHome");
                    break;
                }
            case 7:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                        AddDeerclopsShake(0.45f);
                    if (tick >= 40 && !_deerTeleportedDone)
                    {
                        _deerTeleportedDone = true;
                        float centerY = _deerHome.Y;
                        var terrain = MainScene?.Terrain;
                        if (terrain != null)
                        {
                            using var tool = terrain.GetVoxelTool();
                            if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, _deerHome,
                                    _deerHome.Y - _deerHalfHeight + 2f, 95f) is { } ground)
                                centerY = ground + _deerHalfHeight;
                        }
                        GlobalPosition = new Vector3(_deerHome.X, centerY, _deerHome.Z);
                        _deerVelocity = Vector3.Zero;
                        _deerHorizontal = Vector2.Zero;
                        _deerGrounded = true;
                        DeerclopsTeleports++;
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 8:
                {
                    haltMovement = true;
                    float progress = Mathf.Clamp(tick / 40f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(1f, 0.05f, progress);
                    if (tick >= 40)
                    {
                        SpawnDeerclopsDust(GlobalPosition, 8, new Color(0.9f, 0.96f, 1f),
                            2.0f, 0.8f, 0.5f, 0.13f);
                        // Vanilla state 8 despawns without death drops or a boss-defeat flag.
                        QueueFree();
                        return;
                    }
                    break;
                }
        }

        if (!IsQueuedForDeletion() && _deerState != 8)
        {
            var terrain = MainScene?.Terrain;
            if (terrain != null)
            {
                using var tool = terrain.GetVoxelTool();
                if (tool != null)
                    DeerclopsMoveToward(tool, terrain, dt, haltMovement, goHome);
            }
        }
        if (IsQueuedForDeletion()) return;
        DamageImmune = immune;
        Velocity = Vector3.Zero;
        UpdateDeerclopsPresentation(dt);
    }

    private void UpdateDeerclopsPresentation(float dt)
    {
        if (MainSprite == null) return;
        _deerAnimClock += dt;
        int tick = Mathf.FloorToInt(_deerStateTimer * 60f + 0.0001f);
        int frame;
        switch (_deerState)
        {
            case 1:
            case 4:
                frame = DeerclopsAttack1Frames[Mathf.Min(DeerclopsAttack1Frames.Length - 1, tick / 4)];
                break;
            case 2:
                frame = DeerclopsAttack2Frames[Mathf.Min(DeerclopsAttack2Frames.Length - 1, tick / 4)];
                break;
            case 3:
            case 5:
            case 7:
            case 8:
                frame = DeerclopsAttack3Frames[Mathf.Min(DeerclopsAttack3Frames.Length - 1, tick / 4)];
                break;
            default:
                float speed = _deerHorizontal.Length();
                if (!_deerGrounded || _deerVelocity.Y > 0.5f)
                {
                    _deerWalkCounter = 0f;
                    frame = 1;
                }
                else if (speed < 0.15f)
                {
                    _deerWalkCounter = 0f;
                    frame = 0;
                }
                else
                {
                    // Vanilla frameCounter += |velocity.X| each tick, /15 -> frames 2..9.
                    _deerWalkCounter += speed / DeerPixelMeters * dt;
                    if (_deerWalkCounter < 0f || _deerWalkCounter >= 150f)
                        _deerWalkCounter = 0f;
                    frame = 2 + Mathf.Min(7, (int)(_deerWalkCounter / 15f));
                }
                break;
        }
        if (frame != _deerLastFrame)
        {
            int previousFrame = _deerLastFrame;
            _deerLastFrame = frame;
            MainSprite.ShowFrame(frame);
            if ((frame == 4 || frame == 9) && previousFrame != frame)
            {
                PlayDeerclopsStepSfx();
                SpawnDeerclopsDust(new Vector3(GlobalPosition.X, GlobalPosition.Y - _deerHalfHeight + 0.12f,
                    GlobalPosition.Z), 3, new Color(0.90f, 0.96f, 1f), 1.5f, 0.55f, 0.4f, 0.095f);
            }
        }
        if (_deerAuraMesh != null)
        {
            bool showAura = _deerFadeCharge > 0.01f && _deerState != 8;
            _deerAuraMesh.Visible = showAura;
            if (showAura)
            {
                if (DeerclopsAuraFrame != frame)
                {
                    DeerclopsAuraFrame = frame;
                    if (_deerAuraMaterial != null && GetDeerclopsAuraTexture(frame) is { } tex)
                        _deerAuraMaterial.AlbedoTexture = tex;
                }
                if (_deerAuraMaterial != null)
                {
                    float remap = Mathf.Clamp(_deerFadeCharge / 20f, 0f, 1f);
                    _deerAuraMaterial.AlbedoColor = new Color(1f, 0.16f, 0.16f, 0.65f * remap);
                }
            }
        }
    }

    /// <summary>
    /// Vanilla 1.4.5.8 RegisterBoss_Deerclops + RegisterBossTrophies normal drops:
    /// 1/10 trophy all modes; Classic/Journey 1/7 mask, 1/3 Eye Bone, 1/3 Eyebrella,
    /// 1/3 Radio Thing, 1/14 Dizzy's Rare Gecko Chester, and one of Pew-matic Horn /
    /// Weather Pain / Houndius Shootius / Lucy the Axe. Expert/Master use bag 5111.
    /// </summary>
    private void SpawnDeerclopsDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("DeerclopsTrophy", 1, "Deerclops");
        if (main.WorldDifficulty is "Expert" or "Master" or "Legendary") return;
        if (GD.Randi() % 7 == 0) SpawnItemDrop("DeerclopsMask", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("ChesterPetItem", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("Eyebrella", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("DontStarveShaderItem", 1, "Deerclops");
        if (GD.Randi() % 14 == 0) SpawnItemDrop("DizzyHat", 1, "Deerclops");
        string[] pool = ["PewMaticHorn", "WeatherPain", "HoundiusShootius", "LucyTheAxe"];
        SpawnItemDrop(pool[GD.RandRange(0, pool.Length - 1)], 1, "Deerclops");
    }

    // ===== Queen Slime (NPC 657), vanilla 1.4.5.8 AI_121_QueenSlime =====
    private void CaptureQueenSlimeBaseStats()
    {
        if (_queenStatsCaptured) return;
        _queenStatsCaptured = true;
        _queenBaseDamage = ContactDamage;
        _queenBaseDefense = Health?.Defense ?? 0;
    }

    private float QueenSlimeGroundCenterY() =>
        (Player?.GlobalPosition.Y ?? GlobalPosition.Y) + 1.35f;

    private Vector3 FlatTowardPlayer()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return Vector3.Forward;
        Vector3 flat = Player.GlobalPosition - GlobalPosition;
        flat.Y = 0f;
        return flat.LengthSquared() > 0.0001f ? flat.Normalized() : Vector3.Forward;
    }

    private bool QueenSlimeExpertMode() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private int QueenSlimeHazardDamage(int classicBase)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private static string QueenSlimeStateName(int state) => state switch
    {
        0 => "Idle",
        1 => "Reappear",
        2 => "Teleport",
        3 => "Bounce",
        4 => "Slam",
        5 => "GelRing",
        _ => "Idle",
    };

    private void EnterQueenState(int state, string attackName = "")
    {
        _queenState = state;
        _queenStateTimer = 0f;
        _queenSubState = 0;
        _queenHopChargeTicks = 0f;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastQueenSlimeAttack = attackName;
            QueenSlimeAttackCount++;
        }
        if (state is not (1 or 2) && MainSprite != null)
            MainSprite.Scale = Vector3.One;
    }

    private void EnterQueenPhase2()
    {
        _queenPhase2 = true;
        _queenMinionHealthMarker = Health?.CurrentHealth ?? _queenMinionHealthMarker;
        if (CurrentPhaseIndex < 1 && Phases.Length > 1)
        {
            CurrentPhaseIndex = 1;
            OnPhaseChanged(1);
            EmitSignal(SignalName.PhaseChanged, 1, Phases[1].Name);
        }
        EnterQueenState(0);
        _queenStateTimer = 0f;
        if (_queenWingsNode != null) _queenWingsNode.Visible = true;
        if (MainSprite != null) MainSprite.Scale = Vector3.One;
        SoundManager.PlayBossRoar();
    }

    private void SetupQueenSlimeAttachments()
    {
        if (_queenWingsNode != null) return;

        _queenWingsNode = new Node3D { Name = "QueenSlimeWings", Visible = false };
        AddChild(_queenWingsNode);
        var wingRaw = LocalAssets.RawImage("Extra_185");
        if (wingRaw != null && wingRaw.GetHeight() >= 1160)
        {
            for (int frame = 0; frame < 4; frame++)
            {
                var wingImage = wingRaw.GetRegion(new Rect2I(0, frame * 290, 176, 290));
                _queenWingFrames[frame] = ImageTexture.CreateFromImage(wingImage);
            }
            for (int i = 0; i < 2; i++)
            {
                var wingMaterial = new StandardMaterial3D
                {
                    AlbedoTexture = _queenWingFrames[0],
                    AlbedoColor = new Color(1f, 0.78f, 1f, 0.92f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    EmissionEnabled = true,
                    Emission = new Color(0.86f, 0.56f, 1f),
                    EmissionEnergyMultiplier = 0.55f,
                };
                _queenWingMaterials.Add(wingMaterial);
                _queenWingsNode.AddChild(new MeshInstance3D
                {
                    Name = i == 0 ? "WingLeft" : "WingRight",
                    Mesh = new QuadMesh { Size = new Vector2(2.4f, 3.9f) },
                    MaterialOverride = wingMaterial,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(i == 0 ? -2.05f : 2.05f, 0.55f, -0.12f),
                    Scale = new Vector3(i == 0 ? -1f : 1f, 1f, 1f),
                });
            }
        }

        // The 3D Queen Slime model already carries the painted gem; avoid a floating 2D overlay.
        var gemTexture = GetNodeOrNull<Node3D>("Model/Model3D") == null ? LocalAssets.Image("Extra_186") : null;
        if (gemTexture != null)
        {
            var gemMaterial = new StandardMaterial3D
            {
                AlbedoTexture = gemTexture,
                AlbedoColor = Colors.White,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
            };
            _queenGemMesh = new MeshInstance3D
            {
                Name = "QueenSlimeGem",
                Mesh = new QuadMesh { Size = new Vector2(0.85f, 1.1f) },
                MaterialOverride = gemMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 0.18f, -0.45f),
            };
            AddChild(_queenGemMesh);
        }
    }

    private void QueenFlyMovement(float dt)
    {
        if (Player == null) return;
        Vector3 target = Player.GlobalPosition + new Vector3(0f, 5.8f + Mathf.Sin(_queenAnimationClock * 2f) * 0.3f, 0f);
        Vector3 to = target - GlobalPosition;
        Vector3 desired = to.LengthSquared() > 0.0001f
            ? to.Normalized() * Mathf.Min(8.5f, to.Length() * 2.5f)
            : Vector3.Zero;
        _queenVelocity = _queenVelocity.Lerp(desired, 1f - Mathf.Exp(-4f * dt));
        GlobalPosition += _queenVelocity * dt;
    }

    private Vector3 ChooseQueenTeleportSpot()
    {
        Vector3 p = Player?.GlobalPosition ?? GlobalPosition;
        float side = GlobalPosition.X >= p.X ? -1f : 1f;
        float distance = 5.5f + (float)GD.RandRange(0.0, 2.5);
        float zOffset = (float)GD.RandRange(-2.5, 2.5);
        return new Vector3(p.X + side * distance, QueenSlimeGroundCenterY(), p.Z + zOffset);
    }

    /// <summary>Force a Queen Slime AI_121 state (tests/showcase).</summary>
    public void ForceQueenSlimeAttack(string kind)
    {
        if (TypeId != "QueenSlime" || IsDead) return;
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        switch (kind)
        {
            case "Teleport":
                _queenTeleportTarget = ChooseQueenTeleportSpot();
                EnterQueenState(2, "Teleport");
                break;
            case "Bounce":
                EnterQueenState(3, "Bounce");
                break;
            case "Slam":
                EnterQueenState(4, "Slam");
                break;
            case "GelRing":
                EnterQueenState(5, "GelRing");
                break;
            case "Phase2":
                ForceQueenSlimePhase2();
                break;
            case "Idle":
                EnterQueenState(0);
                break;
        }
    }

    /// <summary>Force Queen Slime into phase 2 (wings, flying behavior).</summary>
    public void ForceQueenSlimePhase2()
    {
        if (TypeId != "QueenSlime" || IsDead) return;
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        if (!_queenPhase2) EnterQueenPhase2();
    }

    /// <summary>Spawn a fixed number of royal slime minions and return how many were created.</summary>
    public int ForceQueenSlimeSummonMinions(int count)
    {
        if (TypeId != "QueenSlime" || IsDead) return 0;
        int before = QueenSlimeMinionsSpawned;
        SpawnQueenSlimeMinions(System.Math.Max(0, count));
        return QueenSlimeMinionsSpawned - before;
    }

    private void SpawnQueenSlimeMinions(int count)
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null || MainScene?.Network?.IsClient == true) return;
        for (int i = 0; i < count; i++)
        {
            string kind = GD.RandRange(0, 2) switch
            {
                0 => "Crystal",
                1 => "Bouncy",
                _ => "Heavenly",
            };
            Vector3 offset = new Vector3(
                (GD.Randf() - 0.5f) * 3.4f,
                0.6f + GD.Randf() * 1.4f,
                (GD.Randf() - 0.5f) * 3.4f);
            var minion = spawner.SpawnQueenSlimeMinion(this, kind, GlobalPosition + offset);
            if (minion != null) QueenSlimeMinionsSpawned++;
        }
    }

    private void SpawnQueenSlimeShockwave()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        Vector3 origin = new(GlobalPosition.X, QueenSlimeGroundCenterY() - 1.0f, GlobalPosition.Z);
        var projectile = main.SpawnManager.SpawnHostileProjectile(origin, Vector3.Zero,
            new Color(1f, 0.45f, 0.92f), QueenSlimeHazardDamage(40), 2.8f, 0.55f, Player,
            "Projectile_922", 1, 0.18f, 8f, true);
        if (projectile != null) QueenSlimeShockwavesSpawned++;
    }

    private void SpawnQueenSlimeGelRing()
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        int count = _queenPhase2 ? 10 : 6;
        int damage = QueenSlimeHazardDamage(30);
        for (int i = 0; i < count; i++)
        {
            float angle = -i * Mathf.Tau / count;
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            main.SpawnManager.SpawnHostileProjectile(GlobalPosition + Vector3.Up * 0.15f,
                dir * 8.0f, new Color(1f, 0.46f, 0.9f), damage, 0.45f, 3.2f, Player,
                "Projectile_926", 1, 0.035f, 8f, true);
        }
        QueenSlimeGelVolleys++;
    }

    private void TickQueenSlime(float dt)
    {
        if (!_queenStatsCaptured) CaptureQueenSlimeBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;

        int currentHp = Health?.CurrentHealth ?? 0;
        int maxHp = Health?.MaxHealth ?? 1;
        bool justEnteredPhase2 = false;
        if (!_queenPhase2 && currentHp > 0 && currentHp <= maxHp / 2)
        {
            EnterQueenPhase2();
            justEnteredPhase2 = true;
        }

        if (!_queenPhase2)
        {
            Vector3 delta = Player.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            float vertical = Mathf.Abs(GlobalPosition.Y - QueenSlimeGroundCenterY());
            if (horizontal > 14f || vertical > 6f)
                _queenTeleportCharge += 1.5f * dt * 60f;
            else
                _queenTeleportCharge = Mathf.Max(0f, _queenTeleportCharge - dt * 60f);
            if (_queenTeleportCharge >= 300f && _queenState == 0 &&
                Mathf.Abs(_queenVelocity.Y) < 0.01f &&
                GlobalPosition.Y <= QueenSlimeGroundCenterY() + 0.08f)
            {
                _queenTeleportTarget = ChooseQueenTeleportSpot();
                EnterQueenState(2, "Teleport");
                SoundManager.PlayMagic();
            }
        }

        bool immune = false;
        switch (_queenState)
        {
            case 0:
                {
                    if (_queenPhase2)
                    {
                        QueenFlyMovement(dt);
                        _queenStateTimer += dt;
                        if (_queenStateTimer >= 2.0f)
                        {
                            _queenStateTimer = 0f;
                            int next = GD.RandRange(0, 1) == 0 ? 4 : 5;
                            Vector3 playerPos = Player.GlobalPosition;
                            float dxz = new Vector2(playerPos.X - GlobalPosition.X, playerPos.Z - GlobalPosition.Z).Length();
                            if (next == 4 && (playerPos.Y > GlobalPosition.Y + 1.0f || dxz > 7.8f))
                                next = 5;
                            EnterQueenState(next, QueenSlimeStateName(next));
                        }
                    }
                    else
                    {
                        float groundY = QueenSlimeGroundCenterY();
                        if (GlobalPosition.Y > groundY + 0.015f)
                        {
                            _queenVelocity.Y -= 18f * dt;
                            GlobalPosition += _queenVelocity * dt;
                            if (GlobalPosition.Y < groundY)
                            {
                                GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                _queenVelocity.Y = 0f;
                            }
                        }
                        else
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity.Y = 0f;
                            float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            _queenVelocity.X *= decay;
                            _queenVelocity.Z *= decay;
                            GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                            _queenStateTimer += dt;
                            if (_queenStateTimer * 60f > 60f)
                            {
                                _queenStateTimer = 0f;
                                int next = GD.RandRange(0, 2) switch
                                {
                                    0 => 3,
                                    1 => 4,
                                    _ => 5,
                                };
                                EnterQueenState(next, QueenSlimeStateName(next));
                            }
                        }
                    }
                    break;
                }
            case 1:
                {
                    _queenStateTimer += dt;
                    float progress = Mathf.Clamp(_queenStateTimer * 60f / 30f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * (0.5f + progress * 0.5f);
                    if (_queenStateTimer * 60f >= 30f)
                    {
                        if (MainSprite != null) MainSprite.Scale = Vector3.One;
                        EnterQueenState(0);
                    }
                    break;
                }
            case 2:
                {
                    immune = true;
                    _queenStateTimer += dt;
                    float progress = Mathf.Clamp(_queenStateTimer * 60f / 60f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(0.5f, 0.04f, progress);
                    if (_queenStateTimer * 60f >= 60f)
                    {
                        GlobalPosition = _queenTeleportTarget;
                        _queenVelocity = Vector3.Zero;
                        _queenTeleportCharge = 0f;
                        QueenSlimeTeleports++;
                        EnterQueenState(1);
                        if (MainSprite != null) MainSprite.Scale = Vector3.One * 0.5f;
                    }
                    break;
                }
            case 3:
                {
                    float groundY = QueenSlimeGroundCenterY();
                    if (GlobalPosition.Y <= groundY + 0.02f && _queenVelocity.Y <= 0f)
                    {
                        GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                        _queenVelocity.Y = 0f;
                        float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                        _queenVelocity.X *= decay;
                        _queenVelocity.Z *= decay;
                        GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                        _queenHopChargeTicks += 4f * dt * 60f;
                        if (Health != null && Health.CurrentHealth < Health.MaxHealth * 0.66f)
                            _queenHopChargeTicks += 4f * dt * 60f;
                        if (Health != null && Health.CurrentHealth < Health.MaxHealth * 0.33f)
                            _queenHopChargeTicks += 4f * dt * 60f;
                        if (_queenHopChargeTicks >= 0f)
                        {
                            Vector3 flat = FlatTowardPlayer();
                            if (_queenSubState == 3)
                            {
                                _queenVelocity = flat * 8.5f + Vector3.Up * 15f;
                                EnterQueenState(0);
                            }
                            else if (_queenSubState == 2)
                            {
                                _queenVelocity = flat * 8.5f + Vector3.Up * 8.5f;
                                _queenHopChargeTicks = -40f;
                                _queenSubState++;
                            }
                            else
                            {
                                _queenVelocity = flat * 7.5f + Vector3.Up * 11f;
                                _queenHopChargeTicks = -40f;
                                _queenSubState++;
                            }
                        }
                    }
                    else
                    {
                        _queenVelocity.Y -= 20f * dt;
                        Vector3 flat = new(_queenVelocity.X, 0f, _queenVelocity.Z);
                        flat = flat.MoveToward(FlatTowardPlayer() * 6f, 14f * dt);
                        _queenVelocity.X = flat.X;
                        _queenVelocity.Z = flat.Z;
                        GlobalPosition += _queenVelocity * dt;
                        if (GlobalPosition.Y < groundY)
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity.Y = 0f;
                        }
                    }
                    break;
                }
            case 4:
                {
                    if (_queenSubState == 0)
                    {
                        _queenStateTimer += dt;
                        Vector3 target = Player.GlobalPosition + Vector3.Up * 8.6f;
                        Vector3 to = target - GlobalPosition;
                        float distance = to.Length();
                        if (distance > 0.1f)
                        {
                            Vector3 dir = to / distance;
                            GlobalPosition += dir * Mathf.Min(distance, 11f * dt);
                            _queenVelocity = dir * 11f;
                        }
                        else
                        {
                            _queenVelocity = new Vector3(0f, 2f, 0f);
                            GlobalPosition += _queenVelocity * dt;
                        }
                        if (_queenStateTimer * 60f >= 60f)
                        {
                            _queenSubState = 1;
                            _queenStateTimer = 0f;
                            _queenVelocity = new Vector3(0f, 2f, 0f);
                        }
                    }
                    else
                    {
                        _queenStateTimer += dt;
                        int slamTick = Mathf.FloorToInt(_queenStateTimer * 60f + 0.0001f);
                        int delayTicks = _queenPhase2 ? 10 : 30;
                        if (slamTick <= delayTicks)
                        {
                            _queenVelocity *= Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            GlobalPosition += _queenVelocity * dt;
                        }
                        else
                        {
                            float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                            _queenVelocity.X *= decay;
                            _queenVelocity.Z *= decay;
                            _queenVelocity.Y = Mathf.Max(-24f, _queenVelocity.Y - 22f * dt);
                            GlobalPosition += _queenVelocity * dt;
                        }
                        float groundY = QueenSlimeGroundCenterY();
                        bool timedOut = _queenPhase2 && slamTick > delayTicks + 120;
                        if (GlobalPosition.Y <= groundY || timedOut)
                        {
                            GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                            _queenVelocity = Vector3.Zero;
                            SpawnQueenSlimeShockwave();
                            SoundManager.PlaySwing();
                            EnterQueenState(0);
                        }
                    }
                    break;
                }
            case 5:
                {
                    if (_queenSubState == 0)
                    {
                        if (_queenPhase2)
                        {
                            QueenFlyMovement(dt);
                            _queenTeleportCharge = 0f;
                        }
                        else
                        {
                            float groundY = QueenSlimeGroundCenterY();
                            if (GlobalPosition.Y > groundY + 0.015f)
                            {
                                _queenVelocity.Y -= 18f * dt;
                                GlobalPosition += _queenVelocity * dt;
                                if (GlobalPosition.Y < groundY)
                                {
                                    GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                    _queenVelocity.Y = 0f;
                                }
                            }
                            else
                            {
                                GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                                _queenVelocity.Y = 0f;
                                float decay = Mathf.Pow(0.8f, Mathf.Clamp(dt * 60f, 0f, 4f));
                                _queenVelocity.X *= decay;
                                _queenVelocity.Z *= decay;
                                GlobalPosition += new Vector3(_queenVelocity.X * dt, 0f, _queenVelocity.Z * dt);
                            }
                        }
                        _queenStateTimer += dt;
                        if (_queenStateTimer * 60f >= 50f)
                        {
                            _queenSubState = 1;
                            _queenStateTimer = 0f;
                        }
                    }
                    else
                    {
                        _queenStateTimer += dt;
                        if (_queenStateTimer * 60f >= 10f)
                        {
                            SpawnQueenSlimeGelRing();
                            EnterQueenState(0);
                        }
                    }
                    break;
                }
        }

        DamageImmune = immune;
        Velocity = Vector3.Zero;

        if (!justEnteredPhase2 && Health != null && Health.CurrentHealth > 0)
        {
            int step = (int)(Health.MaxHealth * (_queenPhase2 ? 0.015f : 0.02f));
            if (Health.CurrentHealth + step < _queenMinionHealthMarker)
            {
                _queenMinionHealthMarker = Health.CurrentHealth;
                SpawnQueenSlimeMinions(GD.RandRange(1, 2));
            }
        }

        UpdateQueenSlimePresentation(dt);
    }

    private void UpdateQueenSlimePresentation(float dt)
    {
        _queenAnimationClock += dt;
        if (_queenWingsNode != null)
        {
            _queenWingsNode.Visible = _queenPhase2;
            if (_queenPhase2)
            {
                _queenWingsClock += dt * 6f;
                int wingFrame = ((int)_queenWingsClock) % 4;
                if (wingFrame != _queenLastWingFrame && _queenWingFrames[wingFrame] != null)
                {
                    _queenLastWingFrame = wingFrame;
                    foreach (var wingMaterial in _queenWingMaterials)
                        wingMaterial.AlbedoTexture = _queenWingFrames[wingFrame];
                }
            }
        }
        if (_queenGemMesh != null)
            _queenGemMesh.Scale = Vector3.One * (1f + Mathf.Sin(_queenAnimationClock * 2.5f) * 0.06f);
        if (MainSprite == null) return;

        float vy = _queenVelocity.Y;
        int frame;
        if (_queenPhase2 && (_queenVelocity.LengthSquared() > 0.2f || _queenState is 0 or 4 or 5))
            frame = 20 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 4 && _queenSubState == 0)
            frame = 4 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 4 && _queenSubState == 1)
            frame = vy > 0f ? 5 : 8 + ((int)(_queenAnimationClock * 12f) % 3);
        else if (_queenState == 3 && vy > 0.5f)
            frame = 4 + ((int)(_queenAnimationClock * 10f) % 4);
        else if (_queenState == 3 && vy < -0.5f)
            frame = 8 + ((int)(_queenAnimationClock * 12f) % 3);
        else if (_queenState == 5)
            frame = 13 + ((int)(_queenAnimationClock * 5f) % 3);
        else if (_queenState == 2)
            frame = 7;
        else if (_queenState == 1)
            frame = (int)(_queenAnimationClock * 8f) % 4;
        else if (_queenPhase2)
            frame = 20 + ((int)(_queenAnimationClock * 10f) % 4);
        else
            frame = (int)(_queenAnimationClock * 6f) % 4;
        if (frame != _queenLastFrame)
        {
            _queenLastFrame = frame;
            MainSprite.ShowFrame(frame);
        }
    }

    /// <summary>
    /// Vanilla 1.4.5.8 RegisterBoss_QueenSlime + RegisterBossTrophies normal drops:
    /// 1/10 trophy in all modes; Classic/Journey: Sparkle Slime Balloon 25-75, 1/7 mask,
    /// one Crystal Assassin armor piece, 1/4 Blade Staff, 1/4 Gelatinous Pillion, 1/3 Hook
    /// of Dissonance. Expert/Master move those into Treasure Bag 4957.
    /// </summary>
    /// <summary>
    /// Vanilla ItemDropDatabase.RegisterBoss_KingSlime NotExpert drops:
    /// OneFromOptions(1, 256 NinjaHood, 257 NinjaShirt, 258 NinjaPants). Expert+ uses
    /// the treasure bag instead (two distinct pieces in OpenBossBag).
    /// </summary>
    private void SpawnKingSlimeDrops(Main main)
    {
        string difficulty = main.WorldDifficulty ?? "Classic";
        if (difficulty is "Expert" or "Master" or "Legendary") return;
        SpawnItemDrop(BossCatalog.KingSlimeNinjaPiece((int)(GD.Randi() % 3u)), 1, "KingSlime");
    }

    private void SpawnQueenSlimeDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("QueenSlimeTrophy", 1, "QueenSlime");
        string difficulty = main.WorldDifficulty;
        if (difficulty is "Expert" or "Master" or "Legendary") return;
        SpawnItemDrop("GelBalloon", GD.RandRange(25, 75), "QueenSlime");
        if (GD.Randi() % 7 == 0) SpawnItemDrop("QueenSlimeMask", 1, "QueenSlime");
        string[] pieces = ["CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings"];
        SpawnItemDrop(pieces[GD.RandRange(0, 2)], 1, "QueenSlime");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("Smolstar", 1, "QueenSlime");
        if (GD.Randi() % 4 == 0) SpawnItemDrop("QueenSlimeMountSaddle", 1, "QueenSlime");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("QueenSlimeHook", 1, "QueenSlime");
    }

    // ===== Empress of Light (NPC 636), vanilla 1.4.5.8 AI_120 =====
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
    /// Vanilla 1.4.5.8 RegisterBoss_HallowBoss + RegisterBossTrophies normal drops:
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
    /// Vanilla 1.4.5.8 RegisterBoss_DukeFishron normal drops: 1/10 trophy in all modes;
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
        if (difficulty != "Expert" && difficulty != "Master") return;
        if (!BossCatalog.TryGetBagInfo(TypeId, out var info)) return;
        SpawnBonusItem(info.BagItem, 1);
        if (difficulty == "Master")
        {
            SpawnBonusItem(info.RelicItem, 1);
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
    /// Vanilla 1.4.5.8 Moon Lord normal drop table (RegisterBoss_MoonLord):
    /// Luminite 70-90, Portal Gun, two distinct weapons from the 10-item pool,
    /// 1/7 Moon Lord Mask, 1/10 Meowmere Minecart, 1/10 Moon Lord Trophy.
    /// </summary>
    private void SpawnMoonLordDrops(Main main)
    {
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
        if (GD.Randi() % 10 == 0) SpawnItemDrop("MoonLordTrophy", 1, "MoonLord");
        if (GD.Randi() % 2 == 0) SpawnItemDrop("PlatinumCoin", GD.RandRange(1, 2), "MoonLord");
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
