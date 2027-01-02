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
        BossDamageTracker.RegisterMember(this);
        MainScene?.SpatialIndex.RegisterBoss(this);
        // Bosses fly through the player in vanilla Terraria; they must never act as a solid
        // body that shoves CharacterBody3D players into terrain. Keep physics hit queries
        // working while excluding direct player-boss body collision.
        EnsurePlayerCollisionException();
        if (HitCollider?.Shape != null)
            ConfigureContactDamageShape(HitCollider.Shape);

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
        if (TypeId is "DarkMage" or "DarkMageT3")
            InitializeAi109DarkMage();
        if (TypeId is "Ogre" or "OgreT3")
            InitializeAi107Ogre();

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
    private bool _despawnedNoTargets;

    /// <summary>
    /// True for standard bosses that despawn cleanly (no loot, no defeat flags) when all players die.
    /// False for vanilla-exempt bosses: Deerclops, Celestial Pillars, Old One's Army bosses, and
    /// invasion/moon event bosses.
    /// </summary>
    protected virtual bool DespawnsWhenAllPlayersDead =>
        !IsCelestialPillar &&
        !IsMoonEventBoss &&
        TypeId is not ("Deerclops" or "Betsy" or "DarkMage" or "DarkMageT3" or
            "Ogre" or "OgreT3" or "PirateShip" or "MartianSaucer");

    public bool DespawnedBecauseNoTargets => _despawnedNoTargets;

    public override void OnTargetPlayerDied(Player deadPlayer, bool anyAlivePlayerRemains)
    {
        base.OnTargetPlayerDied(deadPlayer, anyAlivePlayerRemains);
        if (!anyAlivePlayerRemains && DespawnsWhenAllPlayersDead)
        {
            DespawnBecauseNoTargets();
        }
        else if (Player == deadPlayer)
        {
            AggroTarget next = ResolveAggroTarget(isBoss: true, hasOldTarget: true);
            if (next.Found && next.LocalPlayer != null)
                Player = next.LocalPlayer;
        }
    }

    public override void OnRemotePlayerDied(long peerId, bool anyAlivePlayerRemains)
    {
        base.OnRemotePlayerDied(peerId, anyAlivePlayerRemains);
        if (!anyAlivePlayerRemains && DespawnsWhenAllPlayersDead)
            DespawnBecauseNoTargets();
    }

    /// <summary>
    /// Cleanly removes the boss and all owned child/satellite parts when no alive players remain,
    /// without invoking OnDeath() (zero loot drops, zero defeat flags marked).
    /// </summary>
    protected virtual void DespawnBecauseNoTargets()
    {
        if (_despawnedNoTargets || IsDead || IsQueuedForDeletion()) return;
        _despawnedNoTargets = true;
        ResetDeerclopsShakeCamera();
        CleanupPreHardmodeBoss();
        CleanupMidHardmodeBoss();
        CleanupEndgameBossNodes();
        _cultistRitualActive = false;
        foreach (var clone in _cultistClones)
            if (clone != null && GodotObject.IsInstanceValid(clone) && !clone.IsQueuedForDeletion())
                clone.QueueFree();
        _cultistClones.Clear();
        foreach (var creeper in _creepers)
            if (creeper != null && GodotObject.IsInstanceValid(creeper) && !creeper.IsQueuedForDeletion())
                creeper.QueueFree();
        _creepers.Clear();
        foreach (var wyvern in _betsyWyverns)
            if (wyvern != null && GodotObject.IsInstanceValid(wyvern) && !wyvern.IsQueuedForDeletion())
                wyvern.QueueFree();
        _betsyWyverns.Clear();
        foreach (var part in _parts)
            if (part != null && GodotObject.IsInstanceValid(part) && !part.IsQueuedForDeletion())
                part.QueueFree();
        _parts.Clear();
        foreach (var visual in _destroyerVisuals)
            if (visual != null && GodotObject.IsInstanceValid(visual) && !visual.IsQueuedForDeletion())
                visual.QueueFree();
        _destroyerVisuals.Clear();
        foreach (var hitbox in _destroyerHitboxes)
            if (hitbox != null && GodotObject.IsInstanceValid(hitbox) && !hitbox.IsQueuedForDeletion())
                hitbox.QueueFree();
        _destroyerHitboxes.Clear();
        MainScene?.SpatialIndex.UnregisterBoss(this);
        MainScene?.Network?.NotifyEntityDied(this);
        QueueFree();
    }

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
    private bool _betsyStatsCaptured;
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
    private Ai123State _deerAi;
    private float _deerAnimClock;
    private int _deerLastFrame = -1;
    private Vector3 _deerVelocity;
    private Vector3 _deerFacing = Vector3.Right;
    private Vector3 _deerHome;
    private bool _deerHomeSet;
    private float _deerHalfHeight = 2.76f;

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
    public int DeerclopsState => _deerAi.State;
    public float DeerclopsFadeCharge => _deerAi.FadeCharge;
    public int DeerclopsCloseSpikeCount => (int)_deerAi.CloseSpikeCount;
    public string LastDeerclopsAttack { get; private set; } = string.Empty;
    public int DeerclopsAttackCount { get; private set; }
    public int DeerclopsSpikesSpawned { get; private set; }
    public int DeerclopsChunksSpawned { get; private set; }
    public int DeerclopsShadowHandsSpawned { get; private set; }
    public int DeerclopsSlowApplications { get; private set; }
    public int DeerclopsTeleports { get; private set; }
    public float DeerclopsTimeLeftTicks => _deerAi.TimeLeftTicks;
    public float DeerclopsHalfHeight => _deerHalfHeight;
    public int BetsyState => _ai110Active ? (int)_ai110State.Ai0 : 0;
    public int BetsyAttackIndex => _ai110Active ? (int)_ai110State.Ai3 : 0;
    public string LastBetsyAttack { get; private set; } = string.Empty;
    public int BetsyAttackCount { get; private set; }
    public int BetsyFireballsSpawned { get; private set; }
    public int BetsyFlameBreathsSpawned { get; private set; }
    public int BetsyWyvernsSpawned { get; private set; }
    public int BetsyCircleAttacks { get; private set; }
    public int BetsyWingFrame => _betsyWingFrame;
    public Vector3 BetsyFacingDirection => Ai110BreathDirection3D();
    public Vector3 BetsyBreathOrigin => Ai110BreathOrigin3D();
    public int BetsyAttackCycleIndex
    {
        get => BetsyAttackIndex;
        set
        {
            if (_ai110Active) _ai110State.Ai3 = value;
        }
    }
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

    private bool _playerCollisionExceptionApplied;

    private void EnsurePlayerCollisionException()
    {
        if (_playerCollisionExceptionApplied || Player == null || !GodotObject.IsInstanceValid(Player))
            return;
        AddCollisionExceptionWith(Player);
        Player.AddCollisionExceptionWith(this);
        _playerCollisionExceptionApplied = true;
    }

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
        MainScene?.SpatialIndex.UnregisterBoss(this);
        ResetDeerclopsShakeCamera();
        CleanupPreHardmodeBoss();
        CleanupMidHardmodeBoss();
        base._ExitTree();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_despawnedNoTargets) return;
        float dt = (float)delta;
        EnsurePlayerCollisionException();
        EnsureComInitialized();
        if (_moonLordDeathStarted)
        {
            if (TickMoonLordDeath(dt)) return;
            base._PhysicsProcess(delta);
            return;
        }
        if (!IsDead && Player != null && GodotObject.IsInstanceValid(Player))
        {
            if (Player.IsDead && !AggroSystem.AnyAlivePlayerExists(MainScene))
            {
                if (DespawnsWhenAllPlayersDead)
                {
                    DespawnBecauseNoTargets();
                    return;
                }
            }
            else
            {
                ProcessBossSpecialBehavior(dt);
            }
        }

        base._PhysicsProcess(delta);
        if (IsDead || _despawnedNoTargets) return;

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
            InitializeAi110Betsy();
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
            _deerAi = new Ai123State
            {
                State = 0,
                Timer = 0f,
                CloseSpikeCount = 0f,
                ShadowClock = 0f,
                FadeCharge = 0f,
                TimeLeftTicks = 86400f,
            };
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

    private void SpawnHazard(Vector3 origin, Vector3 velocity, Color color, int damage,
        float radius = 0.35f, float life = 5f, string vanillaProjectileName = "", string vanillaNpcName = "")
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        float difficultyScale = BossCatalog.ClassicDamageMultiplier(main.WorldDifficulty);
        int scaledDamage = System.Math.Max(1, (int)System.Math.Round(damage * difficultyScale));
        if (main.SpawnManager == null) return;
        var projectile = main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, color, scaledDamage, radius, life, Player);
        projectile.VanillaProjectileName = vanillaProjectileName;
        projectile.VanillaNpcName = vanillaNpcName;
    }

    private void SpawnAimedHazard(Color color, float speed, int damage, float radius = 0.35f,
        float spreadRadians = 0f, string vanillaProjectileName = "", string vanillaNpcName = "")
    {
        if (Player == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.4f;
        Vector3 dir = (Player.GlobalPosition + Vector3.Up * 0.7f - origin);
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        if (spreadRadians != 0f)
            dir = dir.Rotated(Vector3.Up, spreadRadians);
        SpawnHazard(origin, dir * speed, color, damage, radius, 5f, vanillaProjectileName, vanillaNpcName);
    }

    private void SpawnSpreadHazard(Color color, int count, float speed, int damage, float radius, float spread,
        string vanillaProjectileName = "", string vanillaNpcName = "")
    {
        for (int i = 0; i < count; i++)
        {
            float angle = count <= 1 ? 0f : (i - (count - 1) * 0.5f) * spread;
            SpawnAimedHazard(color, speed, damage, radius, angle, vanillaProjectileName, vanillaNpcName);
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

        // Note: Pre-Hardmode bosses (EyeOfCthulhu, KingSlime, EaterOfWorlds, BrainOfCthulhu,
        // WallOfFlesh, Skeletron, QueenBee, DungeonGuardian) and Mid-Hardmode bosses (Retinazer,
        // Spazmatism, TheDestroyer, SkeletronPrime, Plantera, Golem) return early above.
        if (TypeId == "MoonLord")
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
                SpawnSpreadHazard(new Color(1f, 0.32f, 0.12f), 3, 9.5f, 30, 0.4f, 0.22f,
                    vanillaProjectileName: "CultistBossFireBall");
                break;
            case "IceMist":
                SpawnSpreadHazard(new Color(0.62f, 0.9f, 1f), 5, 7.6f, 25, 0.34f, 0.25f,
                    vanillaProjectileName: "CultistBossIceMist");
                break;
            case "Lightning":
                SpawnSpreadHazard(new Color(0.68f, 0.42f, 1f), 3, 13.5f, 32, 0.3f, 0.18f,
                    vanillaProjectileName: "CultistBossLightningOrb");
                SpawnHazard(target, Vector3.Zero, new Color(0.72f, 0.5f, 1f), 30, 1.25f, 0.55f,
                    vanillaProjectileName: "CultistBossLightningOrb");
                break;
            case "AncientLight":
                SpawnSpreadHazard(new Color(1f, 0.9f, 0.42f), 5, 8.8f, 28, 0.32f, 0.42f,
                    vanillaNpcName: "AncientLight");
                break;
            case "AncientDoom":
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.Tau / 4f + _specialTimer * 0.4f;
                    Vector3 pos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 4.2f, 1.6f + (i % 2) * 0.9f, Mathf.Sin(angle) * 4.2f);
                    Vector3 inward = (target - pos);
                    if (inward.LengthSquared() < 0.001f) inward = Vector3.Forward;
                    SpawnHazard(pos, inward.Normalized() * 6.2f, new Color(0.42f, 0.2f, 0.72f), 30, 0.42f, 4.5f,
                        vanillaNpcName: "AncientDoom");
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
        float difficultyScale = BossCatalog.ClassicDamageMultiplier(main.WorldDifficulty);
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
        {
            PlayDd2BossDamageSfx();
            if (TypeId is "DarkMage" or "DarkMageT3")
                _ai109JustHit = true;
            if (TypeId is "Ogre" or "OgreT3")
                _ai107OgreJustHit = true;
        }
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

    private bool HasSpecializedBossDeathCue => IsMoonEventBoss ||
        TypeId == "Deerclops" ||
        TypeId is "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3" or "Betsy" ||
        TypeId is "MartianSaucer" or "PirateShip";

    // Bosses with specialized vanilla HitSound cues above must not also play
    // Entity.TakeDamage's generic NPC_Hit_1 cue; same specialization set.
    protected override bool ShouldPlayDefaultNpcHitSound => !HasSpecializedBossDeathCue;

    // Bosses with specialized vanilla DeathSound cues above must not also play
    // Entity.OnDeath's generic NPC_Killed_1 cue.
    protected override bool ShouldPlayDefaultNpcKillSound => !HasSpecializedBossDeathCue;

    public override void OnDeath()
    {
        BossDamageTracker.MarkKilled(this);
        // Vanilla bosses use ItemDropDatabase rules implemented in Boss.Drops.cs; the legacy
        // loot_tables.json rows are metadata/bestiary data and must not be rolled on top of
        // those rules (that double-dropped Classic items alongside Expert Treasure Bags).
        if (Loot != null && BossCatalog.TryGet(TypeId, out _))
            Loot.LootTable = [];
        GD.Print($"[Boss] {TypeId} defeated!");
        // Vanilla NPC.checkDead: Red Hat Skeletron (ai[3] == 1) prints Taunt1 in red on death.
        if (TypeId == "Skeletron" && _redHatSkeletronMode)
            VanillaChat.SaySkeletronTaunt(GetTree()?.CurrentScene as Main, 1);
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
        if (main != null)
            SpawnLegacyBossDrops(main, suppressDrops);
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
        bool allMechsBefore = main != null && main.IsBossDefeated("TheDestroyer") &&
            main.IsBossDefeated("TheTwins") && main.IsBossDefeated("SkeletronPrime");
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
        if (TypeId == "Plantera" && firstLanternDefeat)
        {
            // NPC.DoDeathEvents case 262: first Plantera kill unlocks the Jungle Temple.
            VanillaChat.SayWorld(main, "Legacy.LegacyMisc.33");
        }
        achievements.VanillaAchievementTriggers.NotifyNpcDefeated(TypeId);
        string bestiaryKey = world.BestiaryTracker.ResolveKey(TypeId);
        if (!string.IsNullOrEmpty(bestiaryKey))
            main?.Persistence?.RecordBestiaryKill(bestiaryKey);
        if (TypeId is "EaterOfWorlds" or "BrainOfCthulhu")
            main?.OnBartenderUnlocked();
        if (TypeId == "WallOfFlesh")
        {
            bool wasHardmode = main?.Persistence?.IsHardmode == true;
            if (main?.Persistence != null) main.Persistence.IsHardmode = true;
            if (!wasHardmode)
            {
                // WorldGen.StartHardmode: ChatColors.World announcement, plus misc[32] when
                // the three mechanical bosses were already defeated before Hardmode began.
                VanillaChat.SayWorld(main, "Legacy.LegacyMisc.15");
                if (allMechsBefore)
                    VanillaChat.SayWorld(main, "Legacy.LegacyMisc.32");
            }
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
            // WorldGen.TriggerLunarApocalypse -> MessageLunarApocalypse (all four towers active).
            VanillaChat.SayBossOrEvent(main, "Legacy.LegacyMisc.43");
        }
        else if (IsCelestialPillar)
        {
            main?.NotifyCelestialPillarDefeated(TypeId);
            // NPC.checkDead pillars: WorldGen.MessageLunarApocalypse prints misc[43 + dead].
            // The 4th pillar switches LunarApocalypseIsUp off via StartImpendingDoom, which
            // already prints LegacyMisc.52 ("Impending doom approaches...") instead.
            int defeatedPillars = 0;
            if (main?.Persistence != null)
            {
                foreach (string pillarId in BossCatalog.CelestialPillarTypes)
                    if (main.Persistence.DefeatedBosses.Contains(pillarId)) defeatedPillars++;
            }
            if (defeatedPillars is >= 1 and <= 3)
                VanillaChat.SayBossOrEvent(main, $"Legacy.LegacyMisc.{43 + defeatedPillars}");
        }
        if (!suppressDrops)
            VanillaChat.AnnounceBossDefeated(main, TypeId);
        if (!suppressDrops && main != null && main.IsHardmode && !allMechsBefore &&
            TypeId is "TheDestroyer" or "SkeletronPrime" or "Retinazer" or "Spazmatism" &&
            main.IsBossDefeated("TheDestroyer") && main.IsBossDefeated("TheTwins") &&
            main.IsBossDefeated("SkeletronPrime"))
        {
            // NPC.NPCLoot mech close (after CelebrateBossDeath): first time all three
            // mechanical bosses are down in Hardmode, Plantera's bulbs begin to spawn.
            VanillaChat.SayWorld(main, "Legacy.LegacyMisc.32");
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
}
