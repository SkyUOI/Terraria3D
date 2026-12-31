using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding.hooks;

namespace Terraria3D.entities.spawning;

/// <summary>
/// Manages enemy spawning around the player. Uses a Timer child node to
/// drive periodic spawn attempts. Timer properties and signal connections
/// are configured in the editor.
/// </summary>
public partial class SpawnManager : Node3D
{
    /// <summary>Timer child that triggers spawn attempts.</summary>
    [Export]
    public Timer SpawnTimer { get; set; }

    /// <summary>Seconds between spawn attempts. Reads from / writes to the Timer node.</summary>
    [Export]
    public double SpawnInterval
    {
        get => SpawnTimer.WaitTime;
        set { SpawnTimer.WaitTime = value; }
    }

    /// <summary>Maximum number of active spawned entities at once.</summary>
    [Export]
    public int MaxSpawns { get; set; } = 10;

    /// <summary>Current world progression flags used for stage-gated spawn pools.</summary>
    public SpawnProgression CurrentSpawnProgression
    {
        get
        {
            var main = Main;
            bool hardmode = main?.IsHardmode == true;
            bool anyMech = main != null && (main.IsBossDefeated("TheDestroyer") ||
                main.IsBossDefeated("TheTwins") || main.IsBossDefeated("SkeletronPrime"));
            return new SpawnProgression(
                Hardmode: hardmode,
                PostPlantera: hardmode && main?.IsBossDefeated("Plantera") == true,
                AnyMech: hardmode && anyMech,
                PostGolem: main?.IsBossDefeated("Golem") == true,
                Skeletron: main?.IsBossDefeated("Skeletron") == true);
        }
    }

    private bool BattleBuffActive => Player != null && Player.HasBuff("Battle");
    private bool CalmBuffActive => Player != null && Player.HasBuff("Calm");
    private bool InvisibilityBuffActive => Player != null && Player.HasBuff("Invisibility");

    /// <summary>Vanilla NPC.SpawnNPC: Blood Moon 1.8x, Calm 0.6x, Battle 2x (truncated like vanilla int math).</summary>
    public int EffectiveMaxSpawns
    {
        get
        {
            int max = Main?.WorldEvents?.IsBloodMoon == true
                ? Mathf.Max(MaxSpawns, Mathf.RoundToInt(MaxSpawns * 1.8f))
                : MaxSpawns;
            if (InvisibilityBuffActive) max = (int)(max * 0.8f);
            if (CalmBuffActive) max = (int)(max * 0.6f);
            if (BattleBuffActive) max = (int)(max * 2f);
            return Mathf.Max(1, max);
        }
    }

    /// <summary>Vanilla NPC.SpawnNPC spawnRate multiplier expressed as spawn interval: Invisibility 1.2x, Calm 1.65x, Battle 0.5x.</summary>
    public double EffectiveSpawnIntervalMultiplier =>
        (InvisibilityBuffActive ? 1.2 : 1.0) * (CalmBuffActive ? 1.65 : 1.0) * (BattleBuffActive ? 0.5 : 1.0);

    /// <summary>Horizontal spawn range in world units.</summary>
    [Export]
    public float SpawnHorizontalRange { get; set; } = 42f;

    /// <summary>Vertical spawn range in world units.</summary>
    [Export]
    public float SpawnVerticalRange { get; set; } = 23.5f;

    /// <summary>No-spawn radius around the player in world units.</summary>
    [Export]
    public float SafeZoneRadius { get; set; } = 31f;

    /// <summary>Entities farther than this despawn in world units.</summary>
    [Export]
    public float DespawnRange { get; set; } = 60f;

    /// <summary>Max spawn attempts per interval before giving up.</summary>
    [Export]
    public int MaxSpawnAttempts { get; set; } = 30;

    /// <summary>Reference to the player for distance checks.</summary>
    [Export]
    public Node3D Target { get; set; }

    /// <summary>Reference to Main for world state (time, day/night).</summary>
    [Export]
    public Main Main { get; set; }

    /// <summary>Reference to the VoxelTerrain for biome block counting.</summary>
    [Export]
    public VoxelTerrain Terrain { get; set; }

    /// <summary>Scene template for dropped items assigned to spawned entities.</summary>
    [Export]
    public PackedScene DroppedItemScene { get; set; }

    /// <summary>Reference to the Player (not just Node3D) for item pickup wiring.</summary>
    [Export]
    public Player Player { get; set; }

    /// <summary>Parent node under which entities are spawned.</summary>
    [Export]
    public Node EntitiesContainer { get; set; }

    private readonly List<Entity> _activeEntities = [];
    private readonly List<AmbientCritter> _ambientCritters = [];
    private readonly Queue<int> _graveyardFriendlyRollQueueForTest = new();
    private float _critterSpawnCarry;

    /// <summary>Deterministic windy-day LadyBug gate roll (0..999; vanilla effective ~15%). -1 = random.</summary>
    public int WindyDayCritterGateRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic RollLuck(400) gold result: 0 = GoldLadyBug, &gt;0 = LadyBug. -1 = random.</summary>
    public int WindyDayCritterGoldRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic extra LadyBug count (0..4) after the base spawn. -1 = vanilla 4 rolls.</summary>
    public int WindyDayCritterExtraRollsForTest { get; set; } = -1;
    /// <summary>Calm-day branch roll 0..999: &lt;62 Stinkbug, 62..157 Butterfly, &gt;=158 none. -1 = random.</summary>
    public int CalmDayCritterGateRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic RollLuck(400) gold butterfly: 0 = GoldButterfly, &gt;0 = Butterfly. -1 = random.</summary>
    public int CalmDayCritterGoldRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic calm-day extra count (0..2) after the base spawn. -1 = vanilla 2x Next(4).</summary>
    public int CalmDayCritterExtraRollsForTest { get; set; } = -1;
    /// <summary>Force Butterfly style 1..8 (ai[2]); -1 = vanilla AI_065 distribution.</summary>
    public int ButterflyStyleOverrideForTest { get; set; } = -1;
    /// <summary>Night firefly branch gate override: 0 = pass, 1 = fail, -1 = Next(fireFlyFriendly).</summary>
    public int FireFlyGateRollOverrideForTest { get; set; } = -1;
    /// <summary>Night firefly friendly/multiple overrides; -1 = setFireFlyChance values.</summary>
    public int FireFlyFriendlyOverrideForTest { get; set; } = -1;
    public int FireFlyMultipleOverrideForTest { get; set; } = -1;
    private int _fireFlyChance;
    private int _fireFlyFriendly;
    private int _fireFlyMultiple;
    private int _butterflyChance;
    private int _stinkBugChance;
    private bool _fireFlyChancesInitialized;
    private bool _fireFlyTransitionObserved;
    private bool _lastFireFlyNight;
    private RandomNumberGenerator? _fireFlyGenRand;
    private RandomNumberGenerator? _fireFlyMainRand;
    public int ButterflyChanceForTest => _butterflyChance;
    public int StinkBugChanceForTest => _stinkBugChance;
    public int FireFlyChanceForTest => _fireFlyChance;
    public int FireFlyFriendlyForTest => _fireFlyFriendly;
    public int FireFlyMultipleForTest => _fireFlyMultiple;
    public int FireFlyChanceRollCount { get; private set; }
    public int AmbientCritterCount
    {
        get
        {
            int count = 0;
            foreach (var critter in _ambientCritters)
                if (IsInstanceValid(critter) && !critter.IsDead && !critter.IsQueuedForDeletion()) count++;
            return count;
        }
    }
    public string LastAmbientCritterTypeId { get; private set; } = string.Empty;
    private string _pendingBossType = string.Empty;
    private float _pendingBossDelay;
    private bool _moonLordDoomMessagePending;
    private float _spawnAttemptCarry;
    public bool LastSpawnWasFriendlyCritter { get; private set; }
    public string LastAttemptSpawnTypeId { get; private set; } = string.Empty;

    public bool HasPendingBossSpawn => !string.IsNullOrEmpty(_pendingBossType);
    public string PendingBossType => _pendingBossType;
    /// <summary>Remaining seconds before the scheduled pending boss spawns.</summary>
    public float PendingBossDelay => _pendingBossDelay;

    public void ScheduleBossSpawn(string typeId, float delay)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        _pendingBossType = typeId;
        _pendingBossDelay = Mathf.Max(0.01f, delay);
        if (typeId != "MoonLord") _moonLordDoomMessagePending = false;
    }

    /// <summary>LegacyMisc.52 was already emitted by Main.StartMoonLordCountdown for the scheduled spawn.</summary>
    public void MarkMoonLordDoomMessageEmitted() => _moonLordDoomMessagePending = true;

    public void ClearPendingBossSpawn()
    {
        _pendingBossType = string.Empty;
        _pendingBossDelay = 0f;
        _moonLordDoomMessagePending = false;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        bool night = Main?.IsNight == true;
        if (!_fireFlyTransitionObserved)
        {
            _fireFlyTransitionObserved = true;
            _lastFireFlyNight = night;
        }
        else if (night != _lastFireFlyNight)
        {
            _lastFireFlyNight = night;
            RollFireFlyChances();
        }
        if (string.IsNullOrEmpty(_pendingBossType)) return;
        _pendingBossDelay -= (float)delta;
        if (_pendingBossDelay > 0f) return;
        string next = _pendingBossType;
        _pendingBossType = string.Empty;
        SpawnBossNearPlayer(next);
    }

    private static Hd2dSprite CreateBossSprite(string spriteName, int frames, float pixelSize,
        bool animate = false, int sheetColumns = 1, int sheetRows = 0)
    {
        int columns = Mathf.Max(1, sheetColumns);
        int rows = sheetRows > 0 ? Mathf.Max(1, sheetRows) : Mathf.Max(1, frames);
        int frameHeight = 1;
        var raw = LocalAssets.RawImage(spriteName);
        if (raw != null)
            frameHeight = Mathf.Max(1, raw.GetHeight() / rows);
        float worldHeight = frameHeight * pixelSize;
        return new Hd2dSprite
        {
            Name = "BossSprite",
            SpriteName = spriteName,
            TotalFrames = Mathf.Max(1, frames),
            SheetColumns = columns,
            SheetRows = rows,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = animate && frames > 1 ? frames : 0,
            AnimationFps = 10f,
            PixelWorldSize = pixelSize,
            BottomOffsetY = -worldHeight * 0.5f,
            AlwaysAnimate = animate,
        };
    }

    /// <summary>Vanilla Main.item array cap (400 active world items).</summary>
    public const int MaxWorldDrops = 400;

    /// <summary>Spawn a dropped item stack at a world position (used by event rewards).</summary>
    public DroppedItem? SpawnDroppedItem(string itemId, int amount, Vector3 worldPos) =>
        SpawnDroppedItem(itemId, amount, worldPos, 0, null, null);

    /// <summary>Spawn a dropped item stack preserving its vanilla item prefix.</summary>
    public DroppedItem? SpawnDroppedItem(string itemId, int amount, Vector3 worldPos, int prefixId) =>
        SpawnDroppedItem(itemId, amount, worldPos, prefixId, null, null);

    /// <summary>
    /// Spawn a dropped item stack with optional custom pickup delay (e.g. vanilla 100-tick
    /// player throw delay) and launch velocity. Enforces vanilla's 400 active drop cap.
    /// </summary>
    public DroppedItem? SpawnDroppedItem(
        string itemId, int amount, Vector3 worldPos, int prefixId,
        float? pickupDelay, Vector3? initialVelocity)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null || DroppedItemScene == null ||
            amount <= 0 || string.IsNullOrEmpty(itemId))
            return null;
        // Vanilla Item.NewItem transforms Heart/Star pickups during Halloween / Christmas.
        string resolvedId = SeasonalPickupRules.Resolve(itemId,
            Main?.IsHalloweenSeason == true, Main?.IsXMasSeason == true);
        if (!ItemRegistry.Exists(resolvedId))
            return null;
        EnforceWorldDropCap();
        var item = DroppedItemScene.Instantiate<DroppedItem>();
        item.ItemId = resolvedId;
        item.Amount = amount;
        item.PrefixId = prefixId;
        item.Target = Player;
        if (pickupDelay.HasValue)
            item.PickupDelay = pickupDelay.Value;
        if (initialVelocity.HasValue)
            item.InitialVelocity = initialVelocity.Value;
        EntitiesContainer.AddChild(item);
        item.GlobalPosition = worldPos;
        Main?.Network?.TrackHostDrop(item);
        return item;
    }

    private void EnforceWorldDropCap()
    {
        var tree = GetTree();
        if (tree == null) return;
        var nodes = tree.GetNodesInGroup("dropped_item");
        int active = 0;
        DroppedItem? oldest = null;
        float oldestAge = -1f;
        foreach (Node node in nodes)
        {
            if (node is not DroppedItem drop || !GodotObject.IsInstanceValid(drop) ||
                drop.IsQueuedForDeletion())
                continue;
            active++;
            if (drop.AgeSeconds > oldestAge)
            {
                oldestAge = drop.AgeSeconds;
                oldest = drop;
            }
        }
        if (active >= MaxWorldDrops && oldest != null)
        {
            Main?.Network?.NotifyDropRemoved(oldest);
            oldest.QueueFree();
        }
    }

    private Boss CreateProgrammaticBoss(string typeId, BossDefinition def)
    {
        var boss = new Boss { Name = typeId, TypeId = typeId };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = def.ColliderRadius },
        };
        boss.AddChild(collider);
        boss.HitCollider = collider;

        var model = new Node3D { Name = "Model" };
        boss.AddChild(model);
        var sprite = CreateBossSprite(def.SpriteName, def.SpriteFrames, def.PixelWorldSize);
        if (typeId == "Betsy")
        {
            // NPC_551 is an 11-frame vertical sheet (302x170 per frame).
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
        }
        if (typeId == "Deerclops")
        {
            // NPC_668 is a 5x5 sheet read column-major (25 frames of 218x240).
            sprite.TotalFrames = 25;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 5;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            float deerFrameHeight = 240f;
            var rawDeer = LocalAssets.RawImage(def.SpriteName);
            if (rawDeer != null) deerFrameHeight = rawDeer.GetHeight() / 5f;
            sprite.BottomOffsetY = -deerFrameHeight * def.PixelWorldSize * 0.5f;
        }
        if (typeId == "QueenSlime")
        {
            // NPC_657 is a 2-column x 16-row sheet read column-major (frames 0..23).
            sprite.TotalFrames = 24;
            sprite.SheetColumns = 2;
            sprite.SheetRows = 16;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            float queenFrameHeight = 122f;
            var rawQueen = LocalAssets.RawImage(def.SpriteName);
            if (rawQueen != null) queenFrameHeight = rawQueen.GetHeight() / 16f;
            sprite.BottomOffsetY = -queenFrameHeight * def.PixelWorldSize * 0.5f;
        }
        model.AddChild(sprite);
        boss.MainSprite = sprite;
        BossModel3D.TryAttach(boss, model, sprite, typeId);

        if (typeId is "DarkMage" or "DarkMageT3")
        {
            // NPC_564/565: 5 columns x 9 rows, column-major 45-frame sheet.
            sprite.TotalFrames = 45;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 9;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
            float frameHeight = 108f;
            var raw = LocalAssets.RawImage(def.SpriteName);
            if (raw != null) frameHeight = raw.GetHeight() / 9f;
            sprite.BottomOffsetY = -frameHeight * def.PixelWorldSize * 0.5f;
        }
        if (typeId is "Ogre" or "OgreT3")
        {
            // NPC_576/577: 5 columns x 10 rows, column-major 50-frame sheet.
            sprite.TotalFrames = 50;
            sprite.SheetColumns = 5;
            sprite.SheetRows = 10;
            sprite.ColumnMajorFrames = true;
            sprite.AlwaysAnimate = false;
            sprite.WalkFrameCount = 0;
            sprite.WalkStartFrame = 0;
            sprite.IdleFrame = 0;
            float frameHeight = 174f;
            var raw = LocalAssets.RawImage(def.SpriteName);
            if (raw != null) frameHeight = raw.GetHeight() / 10f;
            sprite.BottomOffsetY = -frameHeight * def.PixelWorldSize * 0.5f;
        }

        if (typeId == "TheDestroyer")
        {
            // Vanilla GetDestroyerSegmentsCount(): 100 in getGoodWorld, else 80, + tail.
            int destroyerSegmentsCount = WorldPlan.GetGoodWorld ? 100 : 80;
            float segmentPixel = 0.020f;
            for (int i = 0; i <= destroyerSegmentsCount; i++)
            {
                bool tail = i == destroyerSegmentsCount;
                var segment = new Node3D { Name = $"DestroyerSegment_{i}" };
                var segmentSprite = CreateBossSprite(tail ? "NPC_136" : "NPC_135", tail ? 1 : 2, segmentPixel, animate: !tail);
                segmentSprite.Name = "Hd2dSprite";
                segment.AddChild(segmentSprite);
                if (BossModel3D.AttachPartModel(segment, tail ? "TheDestroyerTail" : "TheDestroyerBody", 0.68f) != null)
                    segmentSprite.Visible = false;
                var hitbox = new DestroyerSegmentHitbox
                {
                    Name = $"DestroyerHit_{i}",
                    OwnerBoss = boss,
                    IsTail = tail,
                    PartKind = tail ? "Tail" : "Body",
                    Defense = tail ? 35 : 30,
                    BaseContactDamage = tail ? 40 : 55,
                    ContactDamage = tail ? 40 : 55,
                };
                segment.AddChild(hitbox);
                boss.AddChild(segment);
                boss.RegisterDestroyerVisual(segment);
                boss.RegisterDestroyerHitbox(hitbox);
            }
        }

        var health = new HealthComponent { Name = "Health" };
        boss.AddChild(health);
        boss.Health = health;
        var loot = new LootComponent { Name = "Loot" };
        boss.AddChild(loot);
        boss.Loot = loot;
        return boss;
    }

    /// <summary>Spawn a Brain of Cthulhu Creeper minion linked to its owner boss.</summary>
    public ComBossMinion? SpawnComCreeper(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        var creeper = new ComBossMinion { Name = "Creeper", TypeId = "Creeper", OwnerBoss = owner };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.55f },
        };
        creeper.AddChild(collider);
        creeper.HitCollider = collider;
        var sprite = CreateBossSprite("NPC_267", 1, 0.026f);
        sprite.Name = "Hd2dSprite";
        creeper.AddChild(sprite);
        creeper.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (BossModel3D.AttachPartModel(creeper, "Creeper", 0.68f) != null)
            sprite.SuppressMesh = true;
        var health = new HealthComponent { Name = "Health" };
        creeper.AddChild(health);
        creeper.Health = health;
        creeper.Player = Player;
        creeper.DroppedItemScene = DroppedItemScene;
        creeper.DropParent = (Node3D)EntitiesContainer;
        EntitiesContainer.AddChild(creeper);
        creeper.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(creeper);
        return creeper;
    }

    /// <summary>Spawn an Etherian Wyvern (NPC 560) summoned by Betsy.</summary>
    public entities.bosses.BetsyWyvern? SpawnBetsyWyvern(entities.bosses.Boss? owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        var wyvern = new entities.bosses.BetsyWyvern
        {
            Name = "EtherianWyvern",
            TypeId = "EtherianWyvern",
            OwnerBoss = owner,
            Player = Player,
            DroppedItemScene = DroppedItemScene,
            DropParent = (Node3D)EntitiesContainer,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.65f },
        };
        wyvern.AddChild(collider);
        wyvern.HitCollider = collider;
        var sprite = CreateBossSprite("NPC_560", 4, 0.028f, animate: true);
        sprite.Name = "Hd2dSprite";
        wyvern.AddChild(sprite);
        wyvern.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        wyvern.AddChild(health);
        wyvern.Health = health;
        EntitiesContainer.AddChild(wyvern);
        wyvern.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(wyvern);
        return wyvern;
    }

    /// <summary>Spawn a Queen Slime royal slime minion (NPC 658/659/660).</summary>
    public entities.bosses.QueenSlimeMinion? SpawnQueenSlimeMinion(entities.bosses.Boss? owner, string kind, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string typeId = kind switch
        {
            "Bouncy" => "QueenSlimeMinionPink",
            "Heavenly" => "QueenSlimeMinionPurple",
            _ => "QueenSlimeMinionBlue",
        };
        string normalizedKind = kind is "Bouncy" or "Heavenly" ? kind : "Crystal";
        var minion = new entities.bosses.QueenSlimeMinion
        {
            Name = typeId,
            TypeId = typeId,
            MinionKind = normalizedKind,
            OwnerBoss = owner,
            ContactDamage = normalizedKind == "Heavenly" ? 50 : 40,
            MoveSpeed = normalizedKind switch { "Heavenly" => 6f, "Bouncy" => 5.5f, _ => 4.5f },
            IsFlying = true,
            Player = Player,
            DroppedItemScene = DroppedItemScene,
            DropParent = (Node3D)EntitiesContainer,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = normalizedKind == "Heavenly" ? 0.55f : 0.45f },
        };
        minion.AddChild(collider);
        minion.HitCollider = collider;
        string spriteName = normalizedKind switch
        {
            "Bouncy" => "NPC_659",
            "Heavenly" => "NPC_660",
            _ => "NPC_658",
        };
        int frames = normalizedKind == "Heavenly" ? 4 : 2;
        float pixel = normalizedKind == "Heavenly" ? 0.030f : 0.040f;
        var sprite = CreateBossSprite(spriteName, frames, pixel, animate: true);
        sprite.Name = "Hd2dSprite";
        minion.AddChild(sprite);
        minion.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        minion.AddChild(health);
        minion.Health = health;
        EntitiesContainer.AddChild(minion);
        minion.GlobalPosition = position;
        Main?.Network?.TrackHostEntity(minion);
        return minion;
    }

    private int ScalePartDamage(int baseDamage, float expertDamageTweak = 1f)
    {
        string difficulty = Main?.WorldDifficulty ?? "Classic";
        float multiplier = difficulty switch
        {
            "Expert" => 2f * expertDamageTweak,
            "Master" or "Legendary" => 3f * expertDamageTweak,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(baseDamage * multiplier));
    }

    private T CreateBossPart<T>(Boss owner, string typeId, string name, string partKind,
        string spriteName, int frames, float pixelSize, Vector3 position,
        int maxHealth, int defense, int contactDamage, float moveSpeed, float colliderRadius,
        bool disableContact = false, bool addHitCollider = true,
        int sheetColumns = 1, int sheetRows = 0) where T : BossPart, new()
    {
        var part = new T
        {
            Name = name,
            TypeId = typeId,
            OwnerBoss = owner,
            PartKind = partKind,
            Player = Player,
            ContactDamage = contactDamage,
            MoveSpeed = moveSpeed,
            IsFlying = true,
            DisableContactDamage = disableContact,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = Mathf.Max(1, maxHealth),
            Defense = defense,
            KnockbackResistance = 0.5f,
        };
        part.AddChild(health);
        part.Health = health;
        if (addHitCollider)
        {
            var collider = new CollisionShape3D
            {
                Name = "HitCollider",
                Shape = new SphereShape3D { Radius = colliderRadius },
            };
            part.AddChild(collider);
            part.HitCollider = collider;
        }
        var sprite = CreateBossSprite(spriteName, frames, pixelSize, animate: frames > 1,
            sheetColumns, sheetRows);
        sprite.Name = "Hd2dSprite";
        part.AddChild(sprite);
        part.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        EntitiesContainer!.AddChild(part);
        part.GlobalPosition = position;
        owner.RegisterBossPart(part);
        Main?.Network?.TrackHostEntity(part);
        return part;
    }

    public DestroyerProbe? SpawnDestroyerProbe(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(200, diff, 0.75f, 0.85f);
        int dmg = ScalePartDamage(50, 0.8f);
        return CreateBossPart<DestroyerProbe>(owner, "Probe", "DestroyerProbe", "Probe",
            "NPC_139", 1, 0.030f, position, hp, 20, dmg, 5.5f, 0.5f);
    }

    public PrimeArm? SpawnPrimeArm(Boss owner, string kind, int index, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        (string sprite, int frames, int hp, int def, int dmg, float speed, float radius) = kind switch
        {
            "Saw" => ("NPC_129", 2, 9000, 38, 56, 7.4f, 0.95f),
            "Vice" => ("NPC_130", 2, 9000, 34, 52, 7.0f, 0.95f),
            "Laser" => ("NPC_131", 1, 6000, 20, 29, 6.2f, 0.85f),
            _ => ("NPC_128", 1, 7000, 23, 30, 6.2f, 0.95f),
        };
        int scaledHp = BossPart.ScaleMaxHealth(hp, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(dmg, 0.85f);
        string partKind = "Prime" + kind;
        var arm = CreateBossPart<PrimeArm>(owner, partKind, partKind, partKind,
            sprite, frames, 0.022f, position, scaledHp, def, contact, speed, radius);
        arm.ArmKind = kind;
        arm.ArmIndex = index;
        if (BossModel3D.AttachPartModel(arm, partKind, 0.82f) != null &&
            arm.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } armSprite)
            armSprite.SuppressMesh = true;
        return arm;
    }

    public PlanteraAppendage? SpawnPlanteraHook(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(4000, diff, 1f, 0.85f);
        int contact = ScalePartDamage(60, 1f);
        var hook = CreateBossPart<PlanteraAppendage>(owner, "PlanteraHook", "PlanteraHook", "PlanteraHook",
            "NPC_263", 4, 0.030f, position, hp, 24, contact, 7.5f, 0.8f, addHitCollider: false);
        hook.IsHook = true;
        hook.SlotIndex = slot;
        hook.SlotCount = 3;
        hook.DamageImmune = true;
        return hook;
    }

    public PlanteraAppendage? SpawnPlanteraTentacle(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(1000, diff, 1f, 0.85f);
        int contact = ScalePartDamage(60, 1.15f);
        var tentacle = CreateBossPart<PlanteraAppendage>(owner, "PlanteraTentacle", "PlanteraTentacle", "PlanteraTentacle",
            "NPC_264", 4, 0.030f, position, hp, 20, contact, 8.0f, 0.75f);
        tentacle.IsHook = false;
        tentacle.SlotIndex = slot;
        tentacle.SlotCount = 8;
        return tentacle;
    }

    public GolemPart? SpawnGolemHead(Boss owner, bool freeHead, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int baseHp = freeHead ? 16000 : 25000;
        int baseDmg = freeHead ? 80 : 64;
        int def = freeHead ? 32 : 20;
        int hp = BossPart.ScaleMaxHealth(baseHp, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(baseDmg, 0.8f);
        string kind = freeHead ? "FreeHead" : "Head";
        string id = freeHead ? "GolemHeadFree" : "GolemHead";
        var head = CreateBossPart<GolemPart>(owner, id, id, id,
            freeHead ? "NPC_249" : "NPC_246", freeHead ? 2 : 6, 0.026f, position,
            hp, def, contact, 10f, freeHead ? 1.15f : 1.2f);
        head.GolemPartKind = kind;
        if (BossModel3D.AttachPartModel(head, "GolemHead", freeHead ? 0.72f : 0.8f) != null)
            head.GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?.Visible = false;
        if (freeHead) head.DamageImmune = true;
        return head;
    }

    public GolemPart? SpawnGolemFist(Boss owner, bool left, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(59, 0.8f);
        string kind = left ? "FistLeft" : "FistRight";
        string id = left ? "GolemFistLeft" : "GolemFistRight";
        var fist = CreateBossPart<GolemPart>(owner, id, id, id,
            left ? "NPC_247" : "NPC_248", 1, 0.026f, position, hp, 28, contact, 9f, 0.8f);
        fist.GolemPartKind = kind;
        if (BossModel3D.AttachPartModel(fist, id, 0.78f) != null &&
            fist.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fistSprite)
            fistSprite.SuppressMesh = true;
        return fist;
    }

    public MoonLordPart? SpawnMoonLordHead(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(45000, diff, 0.75f, 0.85f);
        var head = CreateBossPart<MoonLordPart>(owner, "MoonLordHead", "MoonLordHead", "MoonLordHead",
            "NPC_396", 8, 0.033f, position, hp, 50, 0, 13f, 2.1f,
            disableContact: true, sheetColumns: 3, sheetRows: 3);
        if (BossModel3D.AttachPartModel(head, "MoonLordHead", 1.0f) is { } headModel)
        {
            headModel.Position = new Vector3(0f, -3.7f, 0f);
            if (head.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } headSprite)
                headSprite.SuppressMesh = true;
        }
        return head;
    }

    public MoonLordPart? SpawnMoonLordHand(Boss owner, bool right, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(25000, diff, 0.75f, 0.85f);
        string id = right ? "MoonLordHandRight" : "MoonLordHandLeft";
        var hand = CreateBossPart<MoonLordPart>(owner, id, id, id,
            "NPC_397", 4, 0.0165f, position, hp, 40, 0, 10f, 1.45f,
            disableContact: true);
        hand.HandSide = right ? 1 : -1;
        if (BossModel3D.AttachPartModel(hand, right ? "MoonLordHand" : "MoonLordHandLeft", 1.0f) is { } handModel)
        {
            handModel.Position = new Vector3(0f, -2.1f, 0f);
            if (hand.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } handSprite)
                handSprite.SuppressMesh = true;
        }
        return hand;
    }

    public MoonLordPart? SpawnMoonLordTrueEye(Boss owner, Vector3 position, int startCycleTicks = 0)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(100, diff, 1f, 1f);
        int contact = ScalePartDamage(60, 1f);
        var eye = CreateBossPart<MoonLordPart>(owner, "MoonLordTrueEye", "MoonLordTrueEye", "MoonLordTrueEye",
            "NPC_400", 4, 0.03f, position, hp, 0, contact, 5.5f, 0.8f);
        eye.DamageImmune = true;
        eye.EyeSlot = Mathf.Max(0, owner.CountBossParts("MoonLordTrueEye") - 1);
        eye.StartTrueEyeCycle(startCycleTicks);
        return eye;
    }

    /// <summary>
    /// Martian Saucer turret (NPC 393: 5000 HP) or cannon (NPC 394: 3500 HP). Both have
    /// 20 defense / 60 contact damage, life tweak 0.85 (Master tweak 1.0), no knockback.
    /// </summary>
    public MartianSaucerPart? SpawnMartianSaucerPart(Boss owner, bool turret, bool right, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(turret ? 5000 : 3500, diff, 0.85f, 1.0f);
        int contact = ScalePartDamage(60, 1f);
        string typeId = turret ? "MartianSaucerTurret" : "MartianSaucerCannon";
        string name = $"{typeId}{(right ? "Right" : "Left")}";
        var part = CreateBossPart<MartianSaucerPart>(owner, typeId, name, typeId,
            turret ? "NPC_393" : "NPC_394", turret ? 18 : 8, 0.03125f, position,
            hp, 20, contact, 12f, turret ? 0.55f : 0.7f);
        part.IsTurret = turret;
        part.IsRightSide = right;
        if (BossModel3D.AttachPartModel(part, typeId, turret ? 0.85f : 0.78f) != null &&
            part.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } saucerSprite)
            saucerSprite.SuppressMesh = true;
        return part;
    }

    /// <summary>
    /// Flying Dutchman cannon port (NPC 492): 2000 HP / 20 defense / 30 contact damage,
    /// Expert life tweak 0.85, Master tweak 1.0, 9-frame NPC_492 sprite.
    /// </summary>
    public PirateShipCannon? SpawnPirateShipCannon(Boss owner, int index, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(2000, diff, 0.85f, 1.0f);
        int contact = ScalePartDamage(30, 1f);
        var cannon = CreateBossPart<PirateShipCannon>(owner, "PirateShipCannon",
            $"PirateShipCannon_{index}", "PirateShipCannon",
            "NPC_492", 9, 0.03125f, position, hp, 20, contact, 12f, 0.55f);
        cannon.CannonIndex = index;
        if (BossModel3D.AttachPartModel(cannon, "PirateShipCannon", 0.82f) != null &&
            cannon.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } cannonSprite)
            cannonSprite.SuppressMesh = true;
        return cannon;
    }

    public CultistClone? SpawnCultistClone(Boss owner, int slot, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        var clone = CreateBossPart<CultistClone>(owner, "CultistClone", "CultistClone", "CultistClone",
            "NPC_440", 16, 0.034f, position, hp, 35, 0, 4f, 0.85f,
            disableContact: true);
        clone.SlotIndex = slot;
        if (BossModel3D.AttachPartModel(clone, "LunaticCultist", 0.85f) != null &&
            clone.GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } cloneSprite)
            cloneSprite.SuppressMesh = true;
        return clone;
    }

    public CultistDragon? SpawnCultistDragon(Boss owner, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        string diff = Main?.WorldDifficulty ?? "Classic";
        int hp = BossPart.ScaleMaxHealth(10000, diff, 0.75f, 0.85f);
        int contact = ScalePartDamage(100, 0.75f);
        return CreateBossPart<CultistDragon>(owner, "CultistDragon", "CultistDragon", "CultistDragon",
            "NPC_454", 3, 0.030f, position, hp, 15, contact, 8.5f, 1.1f);
    }

    public int CountActiveLunarEnemies(string pillarTypeId)
    {
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && !entity.IsDead &&
                entity is enemies.LunarEnemy lunar && lunar.PillarTypeId == pillarTypeId)
                count++;
        }
        return count;
    }

    public int CountActiveLunarEnemies(string pillarTypeId, string typeId)
    {
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && !entity.IsDead &&
                entity is enemies.LunarEnemy lunar &&
                lunar.PillarTypeId == pillarTypeId && lunar.TypeId == typeId)
                count++;
        }
        return count;
    }

    /// <summary>Deterministic vanilla weighted selection helper for the pillar roster.</summary>
    public string SelectLunarEnemyTypeForPillar(string pillarType, int roll, int conversionRoll) =>
        enemies.LunarEnemyCatalog.PickForPillar(pillarType, roll, conversionRoll);

    public enemies.LunarEnemy? SpawnLunarEnemyForPillar(Boss pillar)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null ||
            pillar == null || !GodotObject.IsInstanceValid(pillar))
            return null;
        if (CountActiveLunarEnemies(pillar.TypeId) >= 6)
            return null;

        string typeId = string.Empty;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            string candidate = enemies.LunarEnemyCatalog.PickForPillar(
                pillar.TypeId, GD.RandRange(0, int.MaxValue - 1), GD.RandRange(0, int.MaxValue - 1));
            if (string.IsNullOrEmpty(candidate) || !enemies.LunarEnemyCatalog.TryGet(candidate, out var candidateDef))
                continue;
            if (CountActiveLunarEnemies(pillar.TypeId, candidate) >= candidateDef.MaxCount)
                continue;
            typeId = candidate;
            break;
        }
        if (string.IsNullOrEmpty(typeId)) return null;

        float angle = (float)GD.RandRange(0, Mathf.Tau);
        float dist = (float)GD.RandRange(3.5, 7.0);
        Vector3 pos = pillar.GlobalPosition +
            new Vector3(Mathf.Cos(angle) * dist, (float)GD.RandRange(-1.5, 2.0), Mathf.Sin(angle) * dist);
        return SpawnLunarEnemy(typeId, pos, pillar.TypeId);
    }

    public enemies.LunarEnemy? SpawnLunarEnemy(string typeId, Vector3 position, string pillarTypeId = "")
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!EntityRegistry.Exists(typeId)) return null;
        if (!enemies.LunarEnemyCatalog.TryGet(typeId, out var definition)) return null;
        string pillar = string.IsNullOrEmpty(pillarTypeId) ? definition.PillarTypeId : pillarTypeId;

        var enemy = new enemies.LunarEnemy
        {
            Name = typeId,
            TypeId = typeId,
            PillarTypeId = pillar,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = definition.ColliderRadius },
        };
        enemy.AddChild(collider);
        enemy.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = definition.SpriteName,
            TotalFrames = definition.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = definition.Frames,
            AnimationFps = 10f,
            PixelWorldSize = definition.PixelWorldSize,
            BottomOffsetY = -LunarSpriteHeightWorld(definition) * 0.5f,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        enemy.AddChild(health);
        enemy.Health = health;
        var loot = new LootComponent { Name = "Loot", LootTable = [] };
        enemy.AddChild(loot);
        enemy.Loot = loot;
        enemy.DroppedItemScene = DroppedItemScene;
        enemy.DropParent = (Node3D)EntitiesContainer;
        enemy.Player = Player;
        enemy.Position = Main.Entities.ToLocal(position);
        EntitiesContainer!.AddChild(enemy);
        _activeEntities.Add(enemy);
        Main?.Network?.TrackHostEntity(enemy);
        HookManager.Fire("OnSpawn", enemy);
        return enemy;
    }

    private static float LunarSpriteHeightWorld(enemies.LunarEnemyDefinition definition)
    {
        var raw = LocalAssets.RawImage(definition.SpriteName);
        int rows = definition.Frames > 0 ? definition.Frames : 1;
        int frameHeight = raw != null ? Mathf.Max(1, raw.GetHeight() / rows) : 1;
        return frameHeight * definition.PixelWorldSize;
    }

    public enemies.WraithEnemy? SpawnWraith(Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!EntityRegistry.Exists("Wraith")) return null;
        var wraith = new enemies.WraithEnemy
        {
            Name = "Wraith",
            TypeId = "Wraith",
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.6f },
        };
        wraith.AddChild(collider);
        wraith.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_82",
            TotalFrames = 4,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 4,
            AnimationFps = 10f,
            PixelWorldSize = 0.030f,
            BottomOffsetY = -0.80f,
            AlwaysAnimate = true,
        };
        wraith.AddChild(sprite);
        wraith.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        wraith.AddChild(health);
        wraith.Health = health;
        var loot = new LootComponent { Name = "Loot", LootTable = [] };
        wraith.AddChild(loot);
        wraith.Loot = loot;
        wraith.DroppedItemScene = DroppedItemScene;
        wraith.DropParent = (Node3D)EntitiesContainer;
        wraith.Player = Player;
        wraith.Position = Main.Entities.ToLocal(position);
        EntitiesContainer!.AddChild(wraith);
        _activeEntities.Add(wraith);
        Main?.Network?.TrackHostEntity(wraith);
        HookManager.Fire("OnSpawn", wraith);
        GD.Print($"[SpawnManager] Spawned Wraith at {position}");
        return wraith;
    }

    private void OnSpawnTimerTimeout()
    {
        if (Main?.Network?.IsClient == true) return;
        CleanupFarEntities();
        CleanupDeadEntities();
        CleanupAmbientCritters();

        // Compute player voxel/depth/biome once per timer tick and share across critter + enemy spawn attempts.
        (Vector3I Voxel, DepthLayer Depth, string Biome)? tickContext = null;
        if (Target != null && Terrain != null && Player != null && Player.Enable && !Player.IsDead)
        {
            var voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
            using var tool = Terrain.GetVoxelTool();
            if (tool != null)
            {
                tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
                var depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
                string biome = ResolveSpawnBiome(voxel, tool, depth);
                tickContext = (voxel, depth, biome);
            }
        }

        _critterSpawnCarry += 0.35f;
        if (_critterSpawnCarry >= 1f && AmbientCritterCount < 6)
        {
            _critterSpawnCarry -= 1f;
            AttemptAmbientCritterSpawn(tickContext);
        }

        bool bloodMoon = Main?.WorldEvents?.IsBloodMoon == true;
        int limit = EffectiveMaxSpawns;
        // NPC.cs Blood Moon: spawnRate *= 0.3 (~3.3x more frequent). Approximate
        // with up to 3 spawn attempts per timer tick. Battle halves spawnRate
        // (2 attempts/tick) and Calm multiplies it by 1.65 (carried accumulator).
        double attempts = (bloodMoon ? 3.0 : 1.0) / EffectiveSpawnIntervalMultiplier;
        _spawnAttemptCarry += (float)attempts;
        if (_spawnAttemptCarry > 10f) _spawnAttemptCarry = 10f;
        while (_spawnAttemptCarry >= 1f && ActiveAmbientEnemyCount() < limit)
        {
            _spawnAttemptCarry -= 1f;
            AttemptSpawn(tickContext);
        }
    }

    private void CleanupFarEntities()
    {
        if (Target == null) return;

        for (int i = _activeEntities.Count - 1; i >= 0; i--)
        {
            var entity = _activeEntities[i];
            if (!IsInstanceValid(entity)) continue;
            // Town NPCs (Guide, Old Man, housed merchants, etc.) are permanent world
            // residents and must never be distance-despawned when the player explores.
            if (entity is npcs.Npc) continue;

            float dist = entity.GlobalPosition.DistanceTo(Target.GlobalPosition);
            if (dist > DespawnRange)
            {
                GD.Print($"[SpawnManager] Despawning {entity.TypeId} (distance: {dist:F1})");
                _activeEntities.RemoveAt(i);
                entity.QueueFree();
            }
        }
    }

    private void CleanupDeadEntities()
    {
        _activeEntities.RemoveAll(e => !IsInstanceValid(e) || e.IsDead);
    }

    private void CleanupAmbientCritters()
    {
        for (int i = _ambientCritters.Count - 1; i >= 0; i--)
        {
            var critter = _ambientCritters[i];
            if (!IsInstanceValid(critter) || critter.IsQueuedForDeletion() || critter.IsDead)
            {
                _ambientCritters.RemoveAt(i);
                continue;
            }
            if (Target != null && critter.GlobalPosition.DistanceTo(Target.GlobalPosition) > DespawnRange * 1.5f)
            {
                _ambientCritters.RemoveAt(i);
                critter.QueueFree();
            }
        }
    }

    /// <summary>Test/showcase hook: list all registered vanilla critter types.</summary>
    public string[] CritterCatalogTypesForTest()
    {
        var types = new string[CritterCatalog.All.Length];
        for (int i = 0; i < types.Length; i++) types[i] = CritterCatalog.All[i].TypeId;
        return types;
    }

    /// <summary>Test/showcase hook: caught item id for a critter type.</summary>
    public string CritterCatchItemForTest(string typeId) =>
        CritterCatalog.TryGetByType(typeId, out var info) ? info.ItemId : string.Empty;

    public bool CritterCatchableForTest(string typeId) =>
        CritterCatalog.TryGetByType(typeId, out var info) && info.Catchable;

    /// <summary>Test/showcase hook: spawn one ambient critter of a specific vanilla type.</summary>
    public AmbientCritter? SpawnAmbientCritterForTest(string typeId, Vector3 worldPosition) =>
        SpawnAmbientCritter(typeId, worldPosition);

    /// <summary>Test/showcase hook: spawn a Butterfly with an explicit style ai[2] 1..8.</summary>
    public AmbientCritter? SpawnButterflyWithStyleForTest(Vector3 worldPosition, int style) =>
        SpawnAmbientCritter("Butterfly", worldPosition, style);

    /// <summary>Test/showcase hook: run one natural critter pool roll immediately.</summary>
    public bool AttemptAmbientCritterSpawnForTest() => AttemptAmbientCritterSpawn();

    /// <summary>Test/showcase hook: force vanilla setFireFlyChance state for calm/windy gates.</summary>
    public void SetFireFlyChancesForTest(int stinkBugChance, int butterflyChance)
    {
        _stinkBugChance = Mathf.Max(1, stinkBugChance);
        _butterflyChance = Mathf.Max(1, butterflyChance);
        _fireFlyChancesInitialized = true;
        _lastFireFlyNight = Main?.IsNight == true;
    }

    /// <summary>Test show-and-tell: roll vanilla setFireFlyChance values immediately.</summary>
    public void RollFireFlyChancesForTest() => RollFireFlyChances();

    private void EnsureFireFlyChances()
    {
        bool night = Main?.IsNight == true;
        if (_fireFlyChancesInitialized && _lastFireFlyNight == night) return;
        RollFireFlyChances();
        _lastFireFlyNight = night;
        _fireFlyChancesInitialized = true;
        _fireFlyTransitionObserved = true;
    }

    private void EnsureFireFlyRng()
    {
        if (_fireFlyGenRand != null && _fireFlyMainRand != null) return;
        _fireFlyGenRand = new RandomNumberGenerator
        {
            Seed = (ulong)WorldPlan.HashSeed(WorldPlan.Seed, 0xF17E),
        };
        _fireFlyMainRand = new RandomNumberGenerator
        {
            Seed = (ulong)WorldPlan.HashSeed(WorldPlan.Seed, 0x5A17),
        };
    }

    private static int RangeInclusive(RandomNumberGenerator rng, int from, int to) =>
        (int)rng.RandiRange(from, to);

    /// <summary>
    /// Vanilla NPC.setFireFlyChance (Main.UpdateTime_StartNight): WorldGen.genRand drives
    /// the firefly branch gates while Main.rand drives fireFlyChance/friendly/multiple
    /// and the mutually exclusive stinkbug/butterfly chance branches.
    /// </summary>
    private void RollFireFlyChances()
    {
        EnsureFireFlyRng();
        var genRand = _fireFlyGenRand!;
        var mainRand = _fireFlyMainRand!;
        if (RangeInclusive(genRand, 0, 8) == 0)
        {
            _fireFlyChance = RangeInclusive(mainRand, 5, 9);
            _fireFlyFriendly = RangeInclusive(mainRand, 1, 3);
            _fireFlyMultiple = RangeInclusive(mainRand, 3, 7);
        }
        else if (RangeInclusive(genRand, 0, 2) == 0)
        {
            _fireFlyChance = 999999;
            _fireFlyFriendly = 999999;
            _fireFlyMultiple = 999999;
        }
        else
        {
            _fireFlyChance = RangeInclusive(mainRand, 10, 59);
            _fireFlyFriendly = RangeInclusive(mainRand, 2, 14);
            _fireFlyMultiple = RangeInclusive(mainRand, 6, 29);
        }
        if (RangeInclusive(mainRand, 0, 2) == 0)
        {
            _butterflyChance = 999999;
            _stinkBugChance = RangeInclusive(mainRand, 1, 13);
            if (RangeInclusive(genRand, 0, 4) == 0)
                _stinkBugChance = 999999;
        }
        else
        {
            _stinkBugChance = 999999;
            _butterflyChance = RangeInclusive(mainRand, 1, 20);
            if (RangeInclusive(genRand, 0, 4) == 0)
                _butterflyChance = 999999;
        }
        if (WorldPlan.TenthAnniversaryWorld)
        {
            _fireFlyChance = System.Math.Max(1, (int)(_fireFlyChance * 0.5f));
            _butterflyChance = System.Math.Max(1, (int)(_butterflyChance * 0.5f));
        }
        FireFlyChanceRollCount++;
    }

    private static bool RollOneIn(int chance)
    {
        if (chance <= 1) return true;
        return GD.RandRange(0, chance - 1) == 0;
    }

    private int PickButterflyStyle()
    {
        if (ButterflyStyleOverrideForTest >= 1)
            return Mathf.Clamp(ButterflyStyleOverrideForTest, 1, 8);
        return CritterCatalog.ButterflyStyleForRoll(GD.RandRange(0, 99));
    }

    private AmbientCritter? SpawnAmbientCritter(string typeId, Vector3 worldPosition, int style = 0)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!CritterCatalog.TryGetByType(typeId, out var info)) return null;
        int butterflyStyle = 0;
        if (info.TypeId == "Butterfly")
            butterflyStyle = style > 0 ? Mathf.Clamp(style, 1, 8) : PickButterflyStyle();
        var size = new Vector3(info.WorldWidth, info.WorldHeight, Mathf.Min(info.WorldWidth, info.WorldHeight));
        var critter = new AmbientCritter
        {
            Name = info.TypeId,
            TypeId = info.TypeId,
            CatchItemId = info.TypeId == "Butterfly"
                ? CritterCatalog.ButterflyCatchItemForStyle(butterflyStyle)
                : info.ItemId,
            Catchable = info.Catchable,
            SkipRegistryDefaults = true,
            MoveSpeed = info.Flies ? 1.5f : 0.8f,
            IsFlying = info.Flies,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new BoxShape3D { Size = size },
        };
        critter.AddChild(collider);
        critter.HitCollider = collider;
        int sheetFrames = info.SheetFrames > 0 ? info.SheetFrames : info.Frames;
        int frameStart = info.TypeId == "Butterfly" ? (butterflyStyle - 1) * info.Frames : 0;
        critter.AddChild(new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = string.IsNullOrEmpty(info.SpriteSheet) ? $"NPC_{info.Sheet}" : info.SpriteSheet,
            TotalFrames = sheetFrames,
            IdleFrame = frameStart,
            WalkStartFrame = frameStart,
            WalkFrameCount = info.Frames,
            AnimationFps = info.Flies ? 8f : 6f,
            PixelWorldSize = CritterCatalog.Pixel,
            BottomOffsetY = -size.Y * 0.5f,
            AlwaysAnimate = info.Flies,
        });
        var health = new HealthComponent { Name = "Health", MaxHealth = 5 };
        critter.AddChild(health);
        critter.Health = health;
        critter.DroppedItemScene = DroppedItemScene;
        critter.DropParent = (Node3D)EntitiesContainer;
        critter.Player = Player;
        float lift = size.Y * 0.5f + (info.Flies ? 0.8f : 0.15f);
        critter.Position = Main.Entities.ToLocal(worldPosition + Vector3.Up * lift);
        critter.Rotation = new Vector3(0f, (float)GD.RandRange(0.0, Mathf.Tau), 0f);
        EntitiesContainer.AddChild(critter);
        _ambientCritters.Add(critter);
        LastAmbientCritterTypeId = info.TypeId;
        Main?.Network?.TrackHostEntity(critter);
        Main?.WorldEvents?.RecordBestiarySight(info.TypeId);
        HookManager.Fire("OnSpawn", critter);
        return critter;
    }

    private bool AttemptAmbientCritterSpawn((Vector3I Voxel, DepthLayer Depth, string Biome)? cachedContext = null)
    {
        if (Target == null || Terrain == null || Player == null || !Player.Enable || Player.IsDead ||
            EntitiesContainer == null) return false;
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return false;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        DepthLayer depth;
        string biome;
        if (cachedContext.HasValue)
        {
            depth = cachedContext.Value.Depth;
            biome = cachedContext.Value.Biome;
        }
        else
        {
            var voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
            depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            biome = ResolveSpawnBiome(voxel, tool, depth);
        }
        bool night = Main?.IsNight == true;
        bool raining = Main?.WorldEvents?.IsRaining == true || Main?.DayCycleNode?.RainActive == true;
        float windAbs = Mathf.Abs(Main?.WorldEvents?.WindSpeedTarget ?? 0f);
        // Vanilla NPC.SpawnAnNPC dry daytime grass branches: calm wind spawns Stinkbug or
        // Butterfly/GoldButterfly; too windy swaps the slot to LadyBug/GoldLadyBug.
        if (TrySpawnCalmDayCritters(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnWindyDayLadyBugs(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnNightFireFlies(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnProgressionCritters(tool, biome, night, depth))
            return true;
        var picked = CritterCatalog.PickNext(biome, night, depth,
            max => GD.RandRange(0, System.Math.Max(1, max) - 1), raining: raining,
            windAbs: windAbs, excludeFireFlies: true);
        if (picked == null) return false;
        var info = picked.Value;
        return TrySpawnCritterOnGround(tool, info.TypeId);
    }

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC night grass branch: !tooWindy &amp;&amp; !raining &amp;&amp; night,
    /// Next(fireFlyFriendly)==0 spawns one Firefly (LightningBug on Hallow), then
    /// 4 independent Next(fireFlyMultiple)==0 rolls spawn extra individuals.
    /// </summary>
    private bool TryFindCritterGround(VoxelTool tool, out Vector3 ground)
    {
        ground = Vector3.Zero;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            float distance = (float)GD.RandRange(6.0, 16.0);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
            if (hit == null) continue;
            ground = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1f, 0.5f));
            return true;
        }
        return false;
    }

    private bool TrySpawnNightFireFlies(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (!night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Jungle" or "Hallow")) return false;
        if (windAbs >= CritterCatalog.TooWindyForButterfliesThreshold) return false;
        EnsureFireFlyChances();
        bool gateOpen = FireFlyGateRollOverrideForTest >= 0
            ? FireFlyGateRollOverrideForTest == 0
            : RollOneIn(FireFlyFriendlyOverrideForTest >= 0
                ? FireFlyFriendlyOverrideForTest
                : _fireFlyFriendly);
        if (!gateOpen) return false;
        int multiple = FireFlyMultipleOverrideForTest >= 0
            ? FireFlyMultipleOverrideForTest
            : _fireFlyMultiple;
        if (!TryFindCritterGround(tool, out var baseGround)) return false;
        string typeId = biome == "Hallow" ? "LightningBug" : "Firefly";
        if (SpawnAmbientCritter(typeId, baseGround) == null) return false;
        // Vanilla extra spawns at +-16 px (one tile = Constants.BlockSize world units)
        // in x and y (mapped to x/z ground plane in 3D).
        Vector3[] offsets =
        [
            new Vector3(-Constants.BlockSize, 0f, 0f),
            new Vector3(Constants.BlockSize, 0f, 0f),
            new Vector3(0f, 0f, -Constants.BlockSize),
            new Vector3(0f, 0f, Constants.BlockSize),
        ];
        int extraIndex = 0;
        for (int i = 0; i < 4; i++)
        {
            if (!RollOneIn(multiple)) continue;
            if (AmbientCritterCount >= 6) break;
            var extraPos = baseGround + offsets[extraIndex++ % offsets.Length];
            SpawnAmbientCritter(typeId, extraPos);
        }
        return true;
    }

    private bool TrySpawnCritterOnGround(VoxelTool tool, string typeId, int style = 0) =>
        TryFindCritterGround(tool, out var ground) && SpawnAmbientCritter(typeId, ground, style) != null;

    /// <summary>Deterministic override for Truffle Worm critter roll (0 passes, 1 fails; -1 random 1/20).</summary>
    public int TruffleWormCritterRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic override for Prismatic Lacewing critter roll (0 passes, 1 fails; -1 random 1/10).</summary>
    public int PrismaticLacewingCritterRollOverrideForTest { get; set; } = -1;

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC special critter spawns:
    /// - Truffle Worm (NPC 374) in Hardmode Glowing Mushroom underground/cavern (tile 70),
    ///   RollLuck(5) == 0;
    /// - Prismatic Lacewing / EmpressButterfly (NPC 661) on Hallow surface at night after
    ///   Plantera, RollLuck(10) == 0.
    /// </summary>
    /// <summary>GDScript/test bridge for critter stage+biome+layer gates.</summary>
    public bool CanSpawnProgressionCritterForTest(string typeId, string biome, bool night, int depth) =>
        CanSpawnProgressionCritter(typeId, biome, night, (DepthLayer)depth);

    public bool CanSpawnProgressionCritter(string typeId, string biome, bool night, DepthLayer depth)
    {
        var main = Main;
        if (main == null || !main.IsHardmode) return false;
        return typeId switch
        {
            "TruffleWorm" => biome == "Mushroom" &&
                depth is DepthLayer.Underground or DepthLayer.Cavern,
            "EmpressButterfly" => main.IsBossDefeated("Plantera") && biome == "Hallow" &&
                night && depth == DepthLayer.Surface,
            _ => false,
        };
    }

    private bool TrySpawnProgressionCritters(VoxelTool tool, string biome, bool night, DepthLayer depth)
    {
        if (CanSpawnProgressionCritter("TruffleWorm", biome, night, depth) &&
            RollProgressionCritter(TruffleWormCritterRollOverrideForTest, 20))
            return TrySpawnCritterOnGround(tool, "TruffleWorm");
        if (CanSpawnProgressionCritter("EmpressButterfly", biome, night, depth) &&
            RollProgressionCritter(PrismaticLacewingCritterRollOverrideForTest, 10))
            return TrySpawnCritterOnGround(tool, "EmpressButterfly");
        return false;
    }

    private static bool RollProgressionCritter(int overrideRoll, int denominator)
    {
        if (overrideRoll >= 0) return overrideRoll % denominator == 0;
        return GD.RandRange(0, denominator - 1) == 0;
    }

    private bool TrySpawnWindyDayLadyBugs(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Hallow")) return false;
        if (windAbs < CritterCatalog.TooWindyForButterfliesThreshold) return false;
        // Vanilla NPC.SpawnAnNPC: Main.rand.Next(butterflyChance / 2) == 0 (setFireFlyChance).
        int gateRoll = WindyDayCritterGateRollOverrideForTest;
        if (gateRoll >= 0)
        {
            if (gateRoll >= 150) return false;
        }
        else
        {
            EnsureFireFlyChances();
            if (!RollOneIn(Mathf.Max(0, _butterflyChance / 2))) return false;
        }
        bool gold = WindyDayCritterGoldRollOverrideForTest >= 0
            ? WindyDayCritterGoldRollOverrideForTest == 0
            : (Player?.RollLuck(400) ?? GD.RandRange(0, 399)) == 0;
        int extras;
        if (WindyDayCritterExtraRollsForTest >= 0)
        {
            extras = Mathf.Clamp(WindyDayCritterExtraRollsForTest, 0, 4);
        }
        else
        {
            extras = 0;
            if (GD.Randf() < 2f / 3f) extras++;
            if (GD.Randf() < 0.5f) extras++;
            if (GD.Randf() < 1f / 3f) extras++;
            if (GD.Randf() < 0.25f) extras++;
        }
        int maxSpawn = Mathf.Max(1, 6 - AmbientCritterCount);
        int count = Mathf.Min(1 + extras, maxSpawn);
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            string typeId = i == 0 && gold ? "GoldLadyBug" : "LadyBug";
            if (TrySpawnCritterOnGround(tool, typeId)) spawned++;
        }
        return spawned > 0;
    }

    private bool TrySpawnCalmDayCritters(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Hallow")) return false;
        if (windAbs >= CritterCatalog.TooWindyForButterfliesThreshold) return false;
        // Vanilla NPC.SpawnAnNPC: sequential Next(stinkBugChance)==0 then
        // Next(butterflyChance)==0 gates from setFireFlyChance (one is usually 999999).
        int gateRoll = CalmDayCritterGateRollOverrideForTest;
        bool stinkbug;
        if (gateRoll >= 0)
        {
            if (gateRoll >= 158) return false;
            stinkbug = gateRoll < 62;
        }
        else
        {
            EnsureFireFlyChances();
            stinkbug = RollOneIn(_stinkBugChance);
            if (!stinkbug && !RollOneIn(_butterflyChance)) return false;
        }
        int extras;
        if (CalmDayCritterExtraRollsForTest >= 0)
        {
            extras = Mathf.Clamp(CalmDayCritterExtraRollsForTest, 0, 2);
        }
        else
        {
            extras = 0;
            if (GD.Randf() < 0.25f) extras++;
            if (GD.Randf() < 0.25f) extras++;
        }
        bool gold = false;
        if (!stinkbug)
        {
            gold = CalmDayCritterGoldRollOverrideForTest >= 0
                ? CalmDayCritterGoldRollOverrideForTest == 0
                : (Player?.RollLuck(400) ?? GD.RandRange(0, 399)) == 0;
        }
        int maxSpawn = Mathf.Max(1, 6 - AmbientCritterCount);
        int count = Mathf.Min(1 + extras, maxSpawn);
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            string typeId = stinkbug ? "Stinkbug"
                : i == 0 && gold ? "GoldButterfly" : "Butterfly";
            if (TrySpawnCritterOnGround(tool, typeId)) spawned++;
        }
        return spawned > 0;
    }

    private void AttemptSpawn((Vector3I Voxel, DepthLayer Depth, string Biome)? cachedContext = null)
    {
        if (!Player.Enable || Player.IsDead) return;
        using var tool = Terrain.GetVoxelTool();
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        Vector3I voxel;
        DepthLayer depth;
        string biome;
        if (cachedContext.HasValue)
        {
            voxel = cachedContext.Value.Voxel;
            depth = cachedContext.Value.Depth;
            biome = cachedContext.Value.Biome;
        }
        else
        {
            voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
            depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            biome = ResolveSpawnBiome(voxel, tool, depth);
        }
        var pool = SpawnTables.GetPool(biome, Main?.IsNight == true, (int)depth, CurrentSpawnProgression);
        bool eclipseSpawn = Main?.WorldEvents?.IsSolarEclipse == true && !Main.IsNight &&
            depth == DepthLayer.Surface;
        bool bloodMoonSpawn = Main?.WorldEvents?.IsBloodMoon == true && Main.IsNight;
        LastSpawnWasFriendlyCritter = false;
        LastAttemptSpawnTypeId = string.Empty;

        // Vanilla NPC.SpawnAnNPC dungeon branch: while THIS Dungeon's Skeletron curse is active,
        // every Dungeon spawn attempt is replaced by NPC 68 Dungeon Guardian (spawnRate = 10).
        // In Bounded worlds there is 1 Dungeon; in Infinite worlds each Dungeon tracks its own curse.
        if (biome == "Dungeon" && Main?.IsDungeonAtVoxelCleared(voxel.X, voxel.Z) != true && !eclipseSpawn && !bloodMoonSpawn &&
            Main?.Network?.IsClient != true)
        {
            if (TrySpawnDungeonGuardianForDungeon(tool))
            {
                LastAttemptSpawnTypeId = "DungeonGuardian";
                return;
            }
        }

        // Vanilla NPC.SpawnAnNPC surface branch: in a graveyard, friendly Maggot/Rat
        // critters replace hostile spawns via the 1/10 surface roll and the town-NPC
        // spawnFriendly branch (1/9, 1/6, 1/3 for 1, 2, 3+ nearby town NPCs).
        if (biome == "Graveyard" && depth == DepthLayer.Surface && !eclipseSpawn && !bloodMoonSpawn &&
            Main?.Graveyard?.ZoneActive == true)
        {
            string? friendlyId = PickGraveyardFriendlyCritter();
            if (friendlyId != null && TrySpawnGraveyardCritterAtRandom(friendlyId, tool))
            {
                LastSpawnWasFriendlyCritter = true;
                LastAttemptSpawnTypeId = friendlyId;
                return;
            }
        }

        // Vanilla NPC.SpawnAnNPC surface daytime branch: 1/160 chance in Forest/
        // Corruption/Jungle/Hallow away from world spawn while no distressed Palworld
        // pal is active. Carrying Cattiva/Foxparks biases which pal is offered.
        if (IsPalworldDistressedSpawnContext(biome, depth, Main.IsNight, voxel.X,
                Main?.Graveyard?.ZoneActive == true || biome == "Graveyard") &&
            GD.RandRange(0, 159) == 0)
        {
            string? palType = PickPalworldDistressedType(
                Player?.RollLuck(100) ?? 40,
                (Player?.CountInventoryItem("PalworldMinionCattiva") ?? 0) > 0,
                (Player?.CountInventoryItem("PalworldMinionFoxsparks") ?? 0) > 0);
            if (palType != null)
            {
                for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
                {
                    float palAngle = (float)GD.RandRange(0, Mathf.Tau);
                    float palDistance = (float)GD.RandRange(SafeZoneRadius, SpawnHorizontalRange);
                    var palCenter = Target.GlobalPosition + new Vector3(Mathf.Cos(palAngle), 0, Mathf.Sin(palAngle)) * palDistance;
                    var palHit = tool.Raycast(palCenter + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
                    if (palHit == null) continue;
                    var palPos = Terrain.ToGlobal((Vector3)palHit.Position + new Vector3(0.5f, 1, 0.5f));
                    SpawnEntity(palType, palPos + Vector3.Up * 0.6f);
                    LastAttemptSpawnTypeId = palType;
                    return;
                }
            }
        }

        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            string typeId;
            if (eclipseSpawn && Main?.WorldEvents != null)
            {
                typeId = Main.WorldEvents.PickEclipseSpawnType();
            }
            else if (bloodMoonSpawn && Main?.WorldEvents != null)
            {
                string rare = Main.WorldEvents.PickBloodMoonSpawnType();
                typeId = string.IsNullOrEmpty(rare) ? SpawnTables.PickRandom(pool) : rare;
            }
            else
            {
                typeId = SpawnTables.PickRandom(pool);
            }
            if (!CanSpawnType(typeId)) continue;
            typeId = ResolveNaturalSpawnType(typeId);
            if (!CanSpawnType(typeId)) continue;
            if (!IsWeatherAllowedForSpawn(typeId)) continue;
            float angle = (float)GD.RandRange(0, Mathf.Tau);
            float distance = (float)GD.RandRange(SafeZoneRadius, SpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
            if (hit == null) continue;
            var pos = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1, 0.5f));
            SpawnEntity(typeId, pos + Vector3.Up * (EntityRegistry.Get(typeId).IsFlying ? 3 : 0.6f));
            LastAttemptSpawnTypeId = typeId;
            break;
        }
    }

    private bool TrySpawnDungeonGuardianForDungeon(VoxelTool tool)
    {
        if (Target == null || !CanSpawnType("DungeonGuardian")) return false;
        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            float angle = (float)GD.RandRange(0, Mathf.Tau);
            float distance = (float)GD.RandRange(SafeZoneRadius, SpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
            if (hit == null) continue;
            var pos = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1, 0.5f));
            return SpawnBossAt("DungeonGuardian", pos + Vector3.Up * 1.5f) != null;
        }
        return false;
    }

    private string? PickGraveyardFriendlyCritter()
    {
        if (Target == null || Main?.Graveyard?.ZoneActive != true) return null;
        int townNpcs = CountNearbyTownNpcs();
        int townFriendlyDenom = townNpcs >= 3 ? 3 : townNpcs == 2 ? 6 : townNpcs == 1 ? 9 : 0;
        bool friendly = false;
        if (townFriendlyDenom > 0 && NextGraveyardFriendlyRoll(townFriendlyDenom) == 0)
            friendly = true;
        else if (NextGraveyardFriendlyRoll(10) == 0)
            friendly = true;
        if (!friendly) return null;
        return NextGraveyardFriendlyRoll(2) == 0 ? "Maggot" : "Rat";
    }

    private int CountNearbyTownNpcs()
    {
        if (Target == null || !IsInsideTree()) return 0;
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Terraria3D.entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) ||
                npc.IsQueuedForDeletion() || npc.IsDead) continue;
            if (npc.TypeId.StartsWith("Town", System.StringComparison.Ordinal) ||
                npc.TypeId is "OldMan" or "SkeletonMerchant" or "BartenderUnconscious" ||
                npc.IsBoundTownNpc) continue;
            if (npc.GlobalPosition.DistanceTo(Target.GlobalPosition) > 80f) continue;
            count++;
        }
        return count;
    }

    private bool TrySpawnGraveyardCritterAtRandom(string typeId, VoxelTool tool)
    {
        if (Target == null) return false;
        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            float angle = (float)GD.RandRange(0, Mathf.Tau);
            float distance = (float)GD.RandRange(SafeZoneRadius, SpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
            if (hit == null) continue;
            var ground = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1, 0.5f));
            if (SpawnGraveyardCritter(typeId, ground) != null) return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla SceneMetrics.ZoneGraveyard / NPC.SpawnAnNPC surface branch: the
    /// graveyard mini-biome overrides the base surface spawn pool (Ghost, Maggot
    /// Zombie, Raven, Moss Zombie, and hardmode Hoppin' Jack).
    /// </summary>
    private string ResolveSpawnBiome(Vector3I voxel, VoxelTool tool, DepthLayer depth) =>
        Main?.Graveyard?.ZoneActive == true && depth == DepthLayer.Surface
            ? "Graveyard"
            : BiomeDetector.GetBiome(voxel, tool);

    /// <summary>Biome key used for the player's current spawn pool (test/showcase diagnostic).</summary>
    public string ResolveCurrentSpawnBiome()
    {
        var target = Target ?? (Node3D?)Player;
        if (Terrain == null || target == null) return "Forest";
        try
        {
            var voxel = (Vector3I)Terrain.ToLocal(target.GlobalPosition).Floor();
            using var tool = Terrain.GetVoxelTool();
            if (tool == null) return "Forest";
            tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
            var depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            return ResolveSpawnBiome(voxel, tool, depth);
        }
        catch
        {
            return "Forest";
        }
    }

    /// <summary>Entity IDs available in the resolved spawn pool for a biome/time/depth combination.</summary>
    public string[] GetSpawnPoolEntityIds(string biome, bool isNight, int depth) =>
        GetSpawnPoolEntityIdsForMode(biome, isNight, depth, false);

    /// <summary>Entity IDs resolved with the Hardmode pool fallback enabled when hardmode is true.</summary>
    public string[] GetSpawnPoolEntityIdsForMode(string biome, bool isNight, int depth, bool hardmode) =>
        GetSpawnPoolEntityIdsForMode(biome, isNight, depth, new SpawnProgression(Hardmode: hardmode));

    /// <summary>GDScript/test bridge for stage-aware pools (Hardmode/Plantera/any mech).</summary>
    public string[] GetSpawnPoolEntityIdsForStage(string biome, bool isNight, int depth, bool hardmode)
        => GetSpawnPoolEntityIdsForStage(biome, isNight, depth, hardmode, false, false);

    public string[] GetSpawnPoolEntityIdsForStage(string biome, bool isNight, int depth,
        bool hardmode, bool postPlantera)
        => GetSpawnPoolEntityIdsForStage(biome, isNight, depth, hardmode, postPlantera, false);

    public string[] GetSpawnPoolEntityIdsForStage(string biome, bool isNight, int depth,
        bool hardmode, bool postPlantera, bool anyMech) =>
        GetSpawnPoolEntityIdsForMode(biome, isNight, depth, new SpawnProgression(
            Hardmode: hardmode, PostPlantera: postPlantera, AnyMech: anyMech));

    /// <summary>Entity IDs with full progression flags (test/showcase diagnostic).</summary>
    public string[] GetSpawnPoolEntityIdsForMode(string biome, bool isNight, int depth, SpawnProgression progression)
    {
        var pool = SpawnTables.GetPool(biome, isNight, depth, progression);
        var ids = new string[pool.Entries.Count];
        for (int i = 0; i < pool.Entries.Count; i++)
            ids[i] = pool.Entries[i].EntityId;
        return ids;
    }

    /// <summary>Weighted spawn entries for a biome/time/depth combination (test/showcase diagnostic).</summary>
    public Godot.Collections.Dictionary GetSpawnPoolWeightsForMode(string biome, bool isNight, int depth, bool hardmode) =>
        GetSpawnPoolWeightsForMode(biome, isNight, depth, new SpawnProgression(Hardmode: hardmode));

    /// <summary>Weighted spawn entries with full progression flags (test/showcase diagnostic).</summary>
    public Godot.Collections.Dictionary GetSpawnPoolWeightsForMode(string biome, bool isNight, int depth, SpawnProgression progression)
    {
        var result = new Godot.Collections.Dictionary();
        var pool = SpawnTables.GetPool(biome, isNight, depth, progression);
        foreach (var entry in pool.Entries)
        {
            float current = result.ContainsKey(entry.EntityId) ? result[entry.EntityId].AsSingle() : 0f;
            result[entry.EntityId] = current + entry.Weight;
        }
        return result;
    }

    /// <summary>
    /// Vanilla NPC.SpawnNPC weather conditions: Windy Day (Angry Dandelion 628 / Windy
    /// Balloon 594), rain (Flying Fish 224 / Umbrella Slime 225 / Raincoat Zombie), Hardmode
    /// rain (Angry Nimbus 250) and Hardmode active Sandstorm (Sand Elemental 541).
    /// </summary>
    private bool IsWeatherAllowedForSpawn(string typeId)
    {
        var events = Main?.WorldEvents;
        bool raining = events?.IsRaining == true || Main?.DayCycleNode?.RainActive == true;
        switch (typeId)
        {
            case "Dandelion":
            case "WindyBalloon":
                return events?.IsWindyDay == true;
            case "UmbrellaSlime":
            case "FlyingFish":
            case "ZombieRaincoat":
            case "RainbowSlime":
                return raining;
            case "AngryNimbus":
            case "IceGolem":
                return raining && Main?.IsHardmode == true;
            case "Tumbleweed":
                return events?.SandstormHappening == true;
            case "SandElemental":
            case "SandShark":
            case "SandsharkCorrupt":
            case "SandsharkCrimson":
            case "SandsharkHallow":
                return events?.SandstormHappening == true && Main?.IsHardmode == true;
            default:
                return true;
        }
    }

    /// <summary>Regression helper exposing the weather gate used by AttemptSpawn.</summary>
    public bool IsWeatherAllowedForSpawnForTest(string typeId) => IsWeatherAllowedForSpawn(typeId);

    /// <summary>Vanilla CountNPCS(250) &lt; 2 for Angry Nimbus, !AnyNPCs(243) for Ice Golem; other types use EntityType max.</summary>
    public static int EffectiveMaxSpawnCountForTest(string typeId) =>
        typeId == "AngryNimbus" ? 2 :
        typeId == "IceGolem" ? 1 :
        EntityRegistry.Exists(typeId) ? EntityRegistry.Get(typeId).MaxSpawnCount : 0;

    private bool IsProgressionConditionMet(string typeId)
    {
        var main = Main;
        return typeId switch
        {
            // Vanilla NPC.SpawnAnNPC: Bound Town Slime (Old) requires Skeletron defeated.
            "BoundTownSlimeOld" => main?.IsBossDefeated("Skeletron") == true,
            // Vanilla: Statue Mimic spawns in a Graveyard only after Skeletron.
            "StatueMimic" => main?.IsBossDefeated("Skeletron") == true &&
                main.Graveyard?.ZoneActive == true,
            // Vanilla: Werewolf spawns only under a full moon (moonPhase 0).
            "Werewolf" => main?.DayCycleNode?.MoonPhase == 0,
            _ => true,
        };
    }

    private bool CanSpawnType(string typeId)
    {
        if (!EntityRegistry.Exists(typeId)) return false;
        if (!IsProgressionConditionMet(typeId)) return false;

        var data = EntityRegistry.Get(typeId);
        if (data.Category == EntityCategory.Npc && !npcs.BoundTownNpcSystem.IsBoundType(typeId))
            return npcs.TownRosterPolicy.CanSpawnInstance(GetTree(), typeId);

        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && entity.TypeId == typeId)
                count++;
        }
        int maxCount = typeId == "AngryNimbus" ? 2 : data.MaxSpawnCount;
        return count < maxCount;
    }

    /// <summary>
    /// Count active ambient enemies for the spawn cap. Town NPCs and bosses live in the
    /// same tracking list but must not consume vanilla enemy spawn slots.
    /// </summary>
    private int ActiveAmbientEnemyCount()
    {
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (!IsInstanceValid(entity) || entity.IsDead) continue;
            if (entity is Terraria3D.entities.npcs.Npc) continue;
            if (entity is Terraria3D.entities.bosses.Boss) continue;
            // Vanilla AI_006 worm body/tail segments carry dontCountMe = true and do
            // not consume enemy spawn slots; only the head counts.
            if (entity is Terraria3D.entities.enemies.Enemy { IsWormSegment: true }) continue;
            count++;
        }
        return count;
    }

    public void SpawnMinion(string typeId, Vector3 position)
    {
        if (Main?.Network?.IsClient == true) return;
        if (ActiveAmbientEnemyCount() < MaxSpawns + 6)
            SpawnEntity(typeId, position);
    }

    /// <summary>Spawn a scripted enemy (e.g. Cultist Ritual actors) and return the spawned entity.</summary>
    public Entity? SpawnMinionEntity(string typeId, Vector3 position)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        int before = _activeEntities.Count;
        SpawnEntity(typeId, position);
        return _activeEntities.Count > before ? _activeEntities[^1] : null;
    }

    private bool AnyPalworldDistressedActive()
    {
        foreach (var entity in _activeEntities)
        {
            if (!IsInstanceValid(entity) || entity.IsDead) continue;
            if (entity.TypeId is "PalworldCattivaDistressed" or "PalworldFoxsparksDistressed")
                return true;
        }
        return false;
    }

    private bool IsPalworldDistressedSpawnContext(string biome, DepthLayer depth, bool isNight,
        int voxelX, bool graveyard) =>
        !graveyard && depth == DepthLayer.Surface && !isNight &&
        (biome is "Forest" or "Corruption" or "Jungle" or "Hallow") &&
        System.Math.Abs(voxelX) > WorldPlan.MacroHalfX / 8 &&
        !AnyPalworldDistressedActive();

    private static string PickPalworldDistressedType(int luckRoll, bool hasCattiva, bool hasFoxsparks)
    {
        bool rollFoxparks = luckRoll < 40;
        if (!hasFoxsparks && hasCattiva) rollFoxparks = true;
        if (!hasCattiva && hasFoxsparks) rollFoxparks = false;
        return rollFoxparks ? "PalworldFoxsparksDistressed" : "PalworldCattivaDistressed";
    }

    /// <summary>
    /// Deterministic regression hook mirroring NPC.cs 1.4.6.2 surface spawn branch
    /// (1/160 chance, surface day Forest/Corruption/Jungle/Hallow away from spawn,
    /// single active pal, inventory bias for Cattiva 5663 / Foxparks 5664).
    /// </summary>
    public string? PickPalworldDistressedSpawnForTest(string biome, int depth, bool isNight,
        bool graveyard, int voxelX, int chanceRoll, int luckRoll, bool hasCattiva, bool hasFoxsparks)
    {
        if (!IsPalworldDistressedSpawnContext(biome, (DepthLayer)depth, isNight, voxelX, graveyard))
            return null;
        if (chanceRoll != 0)
            return null;
        return PickPalworldDistressedType(luckRoll, hasCattiva, hasFoxsparks);
    }

    /// <summary>Spawn one GoblinArcher guard (NPC 111) bound to a distressed Palworld pal.</summary>
    public entities.enemies.Enemy? SpawnPalworldGuardFor(entities.enemies.Enemy pal, float side)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null ||
            !GodotObject.IsInstanceValid(pal))
            return null;
        Vector3 origin = pal.GlobalPosition + new Vector3(side * 2.4f, 0f, 0f);
        if (Terrain != null)
        {
            using var tool = Terrain.GetVoxelTool();
            tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
            var hit = tool.Raycast(origin + Vector3.Up * 4f, Vector3.Down, 10f);
            if (hit != null)
            {
                var ground = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1f, 0.5f));
                origin = ground + Vector3.Up * 0.6f;
            }
            else
            {
                origin += Vector3.Up * 1.2f;
            }
        }
        else
        {
            origin += Vector3.Up * 1.2f;
        }
        const string path = "res://src/entities/enemies/goblin.tscn";
        if (!ResourceLoader.Exists(path)) return null;
        var guard = LocalAssets.Scene(path)!.Instantiate<entities.enemies.Enemy>();
        if (guard == null) return null;
        guard.Name = $"GoblinArcherGuard_{_activeEntities.Count}";
        guard.TypeId = "GoblinArcher";
        guard.PendingGuardTarget = pal;
        guard.Position = Main.Entities.ToLocal(origin);
        guard.Rotation = new Vector3(0f, (float)GD.RandRange(0.0, Mathf.Tau), 0f);
        guard.DroppedItemScene = DroppedItemScene;
        guard.DropParent = (Node3D)EntitiesContainer;
        guard.Player = Player;
        if (guard.Loot != null)
            guard.Loot.LootTable = LootComponent.GetDefaultTable("GoblinArcher");
        EntitiesContainer.AddChild(guard);
        _activeEntities.Add(guard);
        Main?.Network?.TrackHostEntity(guard);
        HookManager.Fire("OnSpawn", guard);
        return guard;
    }

    /// <summary>
    /// Spawn one trailing worm body/tail segment for a live <see cref="entities.enemies.WormChain"/>.
    /// The segment is a full Enemy using the shared goblin template so it keeps vanilla
    /// registry HP/defense/contact damage and native sprite frames, but has AI/physics disabled
    /// and is repositioned by the chain head every physics tick.
    /// </summary>
    internal entities.enemies.Enemy? SpawnWormSegment(
        string typeId, Vector3 position, entities.enemies.WormChain chain,
        entities.enemies.Enemy parent)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        const string path = "res://src/entities/enemies/goblin.tscn";
        if (!ResourceLoader.Exists(path)) return null;
        var segment = LocalAssets.Scene(path)!.Instantiate<entities.enemies.Enemy>();
        if (segment == null) return null;
        segment.Name = $"{typeId}_{EntitiesContainer.GetChildCount()}";
        segment.TypeId = typeId;
        segment.PendingWormChain = chain;
        segment.PendingWormParent = parent;
        segment.Position = Main.Entities.ToLocal(position);
        segment.DroppedItemScene = DroppedItemScene;
        segment.DropParent = (Node3D)EntitiesContainer;
        segment.Player = Player;
        if (segment.Loot != null)
            segment.Loot.LootTable = LootComponent.GetDefaultTable(typeId);
        EntitiesContainer.AddChild(segment);
        _activeEntities.Add(segment);
        Main?.Network?.TrackHostEntity(segment);
        HookManager.Fire("OnSpawn", segment);
        return segment;
    }

    /// <summary>Deterministic roll queue for graveyard friendly-critter spawn checks.</summary>
    public void SetGraveyardFriendlyRollQueueForTest(int[]? rolls)
    {
        _graveyardFriendlyRollQueueForTest.Clear();
        if (rolls == null) return;
        foreach (int roll in rolls) _graveyardFriendlyRollQueueForTest.Enqueue(roll);
    }

    private int NextGraveyardFriendlyRoll(int maxValue)
    {
        if (maxValue <= 1) return 0;
        if (_graveyardFriendlyRollQueueForTest.Count > 0)
            return Mathf.Clamp(_graveyardFriendlyRollQueueForTest.Dequeue(), 0, maxValue - 1);
        return GD.RandRange(0, maxValue - 1);
    }

    /// <summary>Run one ambient spawn attempt immediately (regression test hook).</summary>
    public void AttemptSpawnForTest() => AttemptSpawn();

    /// <summary>
    /// Spawn a friendly vanilla graveyard critter (Maggot NPC 606 / Rat NPC 610).
    /// worldPosition is the voxel-raycast ground point shared with enemy spawning.
    /// </summary>
    public GraveyardCritter? SpawnGraveyardCritter(string typeId, Vector3 worldPosition)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (typeId is not ("Maggot" or "Rat") || !EntityRegistry.Exists(typeId) || !CanSpawnType(typeId))
            return null;
        bool rat = typeId == "Rat";
        float width = rat ? 0.44f : 0.32f;
        float height = rat ? 0.36f : 0.20f;
        var critter = new GraveyardCritter
        {
            Name = typeId,
            TypeId = typeId,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new BoxShape3D { Size = new Vector3(width, height, width) },
        };
        critter.AddChild(collider);
        critter.HitCollider = collider;
        // Vanilla Main.npcFrameCount: Maggot 2 frames, Rat 6 frames (NPC ID 606/610).
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = rat ? "NPC_610" : "NPC_606",
            TotalFrames = rat ? 6 : 2,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = rat ? 6 : 2,
            AnimationFps = rat ? 8f : 5f,
            PixelWorldSize = rat ? 0.030f : 0.028f,
            BottomOffsetY = -height * 0.5f,
            AlwaysAnimate = false,
        };
        critter.AddChild(sprite);
        var health = new HealthComponent { Name = "Health" };
        critter.AddChild(health);
        critter.Health = health;
        var ai = new AiController { Name = "Ai", AggroRange = 0f };
        critter.AddChild(ai);
        critter.Ai = ai;
        critter.DroppedItemScene = DroppedItemScene;
        critter.DropParent = (Node3D)EntitiesContainer;
        critter.Player = Player;
        critter.Position = Main.Entities.ToLocal(worldPosition + Vector3.Up * (height * 0.5f + 0.15f));
        critter.Rotation = new Vector3(0, (float)GD.RandRange(0, Mathf.Tau), 0);
        EntitiesContainer!.AddChild(critter);
        _activeEntities.Add(critter);
        Main?.Network?.TrackHostEntity(critter);
        Main?.WorldEvents?.RecordBestiarySight(typeId);
        HookManager.Fire("OnSpawn", critter);
        GD.Print($"[SpawnManager] Spawned friendly graveyard critter {typeId} at {worldPosition}");
        return critter;
    }

    /// <summary>Test hook for the second vanilla RollLuck(180) on Tenth Anniversary worlds.</summary>
    public int GoldenSlimeSpawnRollOverrideForTest { get; set; } = -1;
    private bool? _tenthAnniversaryWorldOverrideForTest;

    public void SetTenthAnniversaryWorldForTest(bool value) => _tenthAnniversaryWorldOverrideForTest = value;

    private static bool TenthAnniversaryWorldActive => WorldPlan.TenthAnniversaryWorld;

    /// <summary>
    /// Vanilla NPC.SpawnNPC lines 3848-3860: Blue Slime (NPC 1) rolls RollLuck(180) -> Pinky
    /// (netID -4); then on Main.tenthAnniversaryWorld a second RollLuck(180) -> Golden Slime
    /// (NPC 667), which overrides Pinky when both rolls succeed.
    /// </summary>
    public static string ResolveBlueSlimeVariant(int pinkyRoll, bool tenthAnniversaryWorld,
        int goldenRoll, bool hasGoldenSlime) =>
        tenthAnniversaryWorld && hasGoldenSlime && goldenRoll == 0
            ? "GoldenSlime"
            : pinkyRoll == 0 ? "Pinky" : "BlueSlime";

    private string ResolveNaturalSpawnType(string typeId)
    {
        if (typeId != "BlueSlime" || !EntityRegistry.Exists("Pinky") || !CanSpawnType("Pinky"))
            return typeId;
        int pinkyRoll = Player != null && Player.PinkySpawnRollOverrideForTest >= 0
            ? Player.PinkySpawnRollOverrideForTest
            : Player?.RollLuck(180) ?? -1;
        bool tenth = _tenthAnniversaryWorldOverrideForTest ?? TenthAnniversaryWorldActive;
        bool hasGolden = EntityRegistry.Exists("GoldenSlime");
        int goldenRoll = -1;
        if (tenth && hasGolden)
        {
            goldenRoll = GoldenSlimeSpawnRollOverrideForTest >= 0
                ? GoldenSlimeSpawnRollOverrideForTest
                : Player?.RollLuck(180) ?? -1;
        }
        return ResolveBlueSlimeVariant(pinkyRoll, tenth, goldenRoll, hasGolden);
    }

    public string ResolveNaturalSpawnTypeForTest(string typeId) => ResolveNaturalSpawnType(typeId);

    private void SpawnEntity(string typeId, Vector3 position)
    {
        if (typeId is "Mothron" or "MothronEgg" or "MothronSpawn")
        {
            int mothronNpcId = typeId switch
            {
                "Mothron" => 477,
                "MothronEgg" => 478,
                _ => 479,
            };
            var mothron = MothronEnemy.Spawn(Main, mothronNpcId, position);
            if (mothron != null)
            {
                _activeEntities.Add(mothron);
                HookManager.Fire("OnSpawn", mothron);
                GD.Print($"[SpawnManager] Spawned {typeId} at {position}");
            }
            return;
        }
        if (typeId is "SnowmanGangsta" or "MisterStabby" or "SnowBalla")
        {
            int frostNpcId = FrostLegionEnemy.NpcIdForTypeId(typeId);
            var frost = FrostLegionEnemy.Spawn(Main, frostNpcId, position);
            if (frost != null)
            {
                _activeEntities.Add(frost);
                HookManager.Fire("OnSpawn", frost);
                GD.Print($"[SpawnManager] Spawned {typeId} at {position}");
            }
            return;
        }
        if (typeId is "EaterOfSouls" or "Crimera")
        {
            SpawnEvilFlyer(typeId, position);
            return;
        }
        string snake = typeId.ToSnakeCase();
        string path = $"res://src/entities/enemies/{snake}.tscn";
        if (typeId is "PalworldCattivaDistressed" or "PalworldFoxsparksDistressed" or
            "GoblinPeon" or "GoblinThief" or "GoblinWarrior" or "GoblinArcher" or
            "GoblinSorcerer" or "GoblinSummoner" or "GoblinScout" or
            "Vampire" or "Medusa" or "Frankenstein" or "SwampThing" or "Eyezor" or "Reaper" or "Butcher" or
            "CreatureFromTheDeep" or "Fritz" or "Nailhead" or "Psycho" or "DeadlySphere" or
            "DrManFly" or "ThePossessed" or "TheGroom" or "TheBride" or "Clown" or
            "Antlion" or "Vulture" or "ManEater" or "Snatcher" or "JungleBat" or
            "SpikedJungleSlime" or "ToxicSludge" or "IceSlime" or "SpikedIceSlime" or "IceBat" or
            "SnowFlinx" or "Wolf" or "ArmoredViking" or "IcyMerman" or "Corruptor" or "Clinger" or
            "Herpling" or "FaceMonster" or "FloatyGross" or "Crimslime" or "BloodCrawler" or
            "RainbowSlime" or "MotherSlime" or "AngryBones" or "DarkCaster" or "CursedSkull" or
            "SkeletonArcher" or "LavaSlime" or "Hellbat" or "Demon" or "VoodooDemon" or
            "GiantTortoise" or "IceTortoise" or "IceGolem" or "IceElemental" or "Pixie" or
            "ChaosElemental" or "EnchantedSword" or "IlluminantBat" or "IlluminantSlime" or
            "Gastropod" or "Moth" or "MossHornet" or "Bee" or "Derpling" or "JungleCreeper" or
            "MushiLadybug" or "AnomuraFungus" or "FungiBulb" or "FungoFish" or "SporeBat" or
            "SporeSkeleton" or "IchorSticker" or "CrimsonAxe" or "CursedHammer" or
            "ShadowFlameApparition" or "ArmoredSkeleton" or "RuneWizard" or "Paladin" or
            "SkeletonCommando" or "TacticalSkeleton" or "SkeletonSniper" or "Necromancer" or
            "RaggedCaster" or "GiantCursedSkull" or "IceMimic" or "Lihzahrd" or "FlyingSnake" or
            "GiantFlyingFox" or "Werewolf" or "WanderingEye" or
            "PigronCorruption" or "PigronHallow" or "PigronCrimson" or
            "PinkJellyfish" or "AnglerFish" or "GreenJellyfish" or "SeaSnail" or "Squid" or
            "FlyingFish" or "DungeonSlime" or "RustyArmoredBonesAxe" or "RustyArmoredBonesFlail" or
            "RustyArmoredBonesSword" or "RustyArmoredBonesSwordNoArmor" or "BlueArmoredBones" or
            "BlueArmoredBonesMace" or "HellArmoredBones" or "HellArmoredBonesSpikeShield" or
            "DiabolistRed" or "DiabolistWhite" or "BoneLee" or "DungeonSpirit" or "AngryBonesBig" or
            "AngryBonesBigMuscle" or "AngryBonesBigHelmet" or "Mummy" or "DarkMummy" or "LightMummy" or
            "UndeadMiner" or "DoctorBones" or "GiantBat" or "Lavabat" or "RedDevil" or "VampireBat" or
            "AngryTrapper" or "BlackRecluse" or "PossessedArmor" or "ZombieRaincoat" or
            "CorruptBunny" or "CorruptGoldfish" or "CorruptPenguin" or "CrimsonBunny" or
            "CrimsonGoldfish" or "CrimsonPenguin" or
            "ZombieMushroom" or
            "ZombieMushroomHat" or
            "GiantFungiBulb" or
            "FungiSpore" or
            "Spore" or
            "WalkingAntlion" or
            "FlyingAntlion" or
            "LarvaeAntlion" or
            "GiantWalkingAntlion" or
            "GiantFlyingAntlion" or
            "DesertGhoul" or
            "DesertGhoulCorruption" or
            "DesertGhoulCrimson" or
            "DesertGhoulHallow" or
            "DesertLamiaLight" or
            "DesertLamiaDark" or
            "DesertScorpionWalk" or
            "DesertScorpionWall" or
            "BigMimicCorruption" or
            "BigMimicCrimson" or
            "BigMimicHallow" or
            "BigMimicJungle" or
            "Crawdad" or
            "Crawdad2" or
            "GiantShelly" or
            "GiantShelly2" or
            "Salamander" or
            "Salamander2" or
            "Salamander3" or
            "Salamander4" or
            "Salamander5" or
            "Salamander6" or
            "Salamander7" or
            "Salamander8" or
            "Salamander9" or
            "ServantofCthulhu" or
            "MeteorHead" or
            "BurningSphere" or
            "ChaosBall" or
            "WaterSphere" or
            "SpikeBall" or
            "BlazingWheel" or
            "VileSpit" or
            "TruffleWormDigger" or
            "CultistTablet" or
            "SolarFlare" or
            "SolarGoop" or
            "DD2AttackerTest" or
            "DD2SkeletonT3" or
            "WindyBalloon" or
            "ExplosiveBunny" or
            "ChaosBallTim" or
            "VileSpitEaterOfWorlds" or
            "Raven" or
            "Unicorn" or
            "DevourerHead" or
            "DevourerBody" or
            "DevourerTail" or
            "GiantWormHead" or
            "GiantWormBody" or
            "GiantWormTail" or
            "BoneSerpentHead" or
            "BoneSerpentBody" or
            "BoneSerpentTail" or
            "WyvernHead" or
            "WyvernLegs" or
            "WyvernBody" or
            "WyvernBody2" or
            "WyvernBody3" or
            "WyvernTail" or
            "DiggerHead" or
            "DiggerBody" or
            "DiggerTail" or
            "SeekerHead" or
            "SeekerBody" or
            "SeekerTail" or
            "TheHungry" or
            "TheHungryII" or
            "LeechHead" or
            "LeechBody" or
            "LeechTail" or
            "CultistDragonBody1" or
            "CultistDragonBody2" or
            "CultistDragonBody3" or
            "CultistDragonBody4" or
            "TargetDummy" or
            "DuneSplicerHead" or
            "DuneSplicerBody" or
            "DuneSplicerTail" or
            "TombCrawlerHead" or
            "TombCrawlerBody" or
            "TombCrawlerTail" or
            "Slimer" or
            "HoppinJack" or
            "Ghost" or
            "Sharkron" or
            "Sharkron2" or
            "ChatteringTeethBomb" or
            "CultistArcherBlue" or
            "CultistArcherWhite" or
            "CultistDevote" or
            "AncientCultistSquidhead" or
            "BoundTownSlimeOld" or
            "BoundTownSlimePurple" or
            "StatueMimic" or
            "WaterBoltMimic" or
            "UmbrellaSlime" or
            "BloodCrawlerWall" or
            "SlimeMasked" or
            "SlimeRibbonWhite" or
            "SlimeRibbonYellow" or
            "SlimeRibbonGreen" or
            "SlimeRibbonRed" or
            "ArmedZombiePincussion" or
            "ArmedZombieSlimed" or
            "ArmedZombieSwamp" or
            "ArmedZombieTwiggy" or
            "ArmedZombieCenx" or
            "DesertBeast" or
            "DesertDjinn" or
            "DemonTaxCollector" or
            "SlimeSpiked" or
            "SandSlime" or
            "SandElemental" or
            "SandShark" or
            "SandsharkCorrupt" or
            "SandsharkCrimson" or
            "SandsharkHallow" or
            "Tumbleweed" or
            "TorchZombie" or
            "ArmedTorchZombie" or
            "Gnome" or
            "Dandelion" or
            "BloodMummy" or
            "RockGolem" or
            "MaggotZombie" or
            "GoldenSlime" or
            "ShimmerSlime" or
            "MossZombie" or
            "Orca" or
            "LibrarianSkeleton" or
            "GraniteFlyer" or
            "BlueArmoredBonesNoPants" or
            "BlueArmoredBonesSword" or
            "HellArmoredBonesMace" or
            "HellArmoredBonesSword" or
            "RaggedCasterOpenCoat" or
            "NecromancerArmored" or
            "CorruptSlime" or
            "Arapaima" or
            "Tim" or
            "LostGirl" or
            "Nymph" or
            "AngryNimbus" or
            "CochinealBeetle" or
            "CyanBeetle" or
            "LacBeetle" or
            "HornetFatty" or
            "HornetHoney" or
            "HornetLeafy" or
            "HornetSpikey" or
            "HornetStingy" or
            "JungleCreeperWall" or
            "BlackRecluseWall" or
            "BloodFeeder" or
            "BloodJelly" or
            "LihzahrdCrawler" or
            "BeeSmall" or
            "BaldZombie" or
            "FemaleZombie" or
            "PincushionZombie" or
            "SlimedZombie" or
            "SwampZombie" or
            "TwiggyZombie" or
            "ZombieDoctor" or
            "ZombieSuperman" or
            "ZombiePixie" or
            "ZombieXmas" or
            "ZombieSweater" or
            "ZombieEskimo" or
            "ArmedZombieEskimo" or
            "HeadacheSkeleton" or
            "MisassembledSkeleton" or
            "PantlessSkeleton" or
            "SkeletonTopHat" or
            "SkeletonAstonaut" or
            "SkeletonAlien" or
            "BoneThrowingSkeleton2" or
            "BoneThrowingSkeleton3" or
            "BoneThrowingSkeleton4" or
            "CataractEye" or
            "SleepyEye" or
            "DialatedEye" or
            "GreenEye" or
            "PurpleEye" or
            "DemonEyeOwl" or
            "DemonEyeSpaceship")
            path = "res://src/entities/enemies/goblin.tscn";
        if (!ResourceLoader.Exists(path))
        {
            string npcPath = $"res://src/entities/npcs/{snake}.tscn";
            if (ResourceLoader.Exists(npcPath))
                path = npcPath;
            else if (EntityRegistry.Exists(typeId) && EntityRegistry.Get(typeId).Category == EntityCategory.Npc)
                path = "res://src/entities/npcs/guide.tscn";
            else
                path = "res://src/entities/enemies/green_slime.tscn";
        }
        var instance = LocalAssets.Scene(path)!.Instantiate<Entity>();
        instance.TypeId = typeId;
        if (instance is entities.npcs.Npc npcInst)
        {
            if (!string.IsNullOrEmpty(_pendingBoundSiteKey))
                npcInst.BoundSiteKey = _pendingBoundSiteKey;
            npcInst.NpcId = !string.IsNullOrEmpty(_pendingExplicitNpcId)
                ? _pendingExplicitNpcId
                : npcs.TownRosterPolicy.AllocateNpcId(GetTree(), typeId, npcInst.BoundSiteKey);
        }
        instance.Position = Main.Entities.ToLocal(position);
        instance.Rotation = new Vector3(0, (float)GD.RandRange(0, Mathf.Tau), 0);

        // Wire drop system
        instance.DroppedItemScene = DroppedItemScene;
        instance.DropParent = (Node3D)EntitiesContainer;
        instance.Player = Player;

        // Configure default loot table
        if (instance.Loot != null)
            instance.Loot.LootTable = LootComponent.GetDefaultTable(typeId);

        EntitiesContainer.AddChild(instance);
        _activeEntities.Add(instance);
        Main?.Network?.TrackHostEntity(instance);

        // Hook: notify mods of entity spawn
        HookManager.Fire("OnSpawn", instance);

        GD.Print($"[SpawnManager] Spawned {typeId} at {position}");
    }

    private void SpawnEvilFlyer(string typeId, Vector3 position)
    {
        var enemy = new enemies.Enemy { Name = typeId, TypeId = typeId };
        string spriteName = typeId == "Crimera" ? "NPC_173" : "NPC_6";
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.55f },
        };
        enemy.AddChild(collider);
        enemy.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = spriteName,
            TotalFrames = 2,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 2,
            AnimationFps = 8f,
            PixelWorldSize = 0.041f,
            BottomOffsetY = -0.60f,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        enemy.AddChild(health);
        enemy.Health = health;
        var ai = new AiController { Name = "Ai" };
        enemy.AddChild(ai);
        enemy.Ai = ai;
        var loot = new LootComponent { Name = "Loot", LootTable = LootComponent.GetDefaultTable(typeId) };
        enemy.AddChild(loot);
        enemy.Loot = loot;
        enemy.DroppedItemScene = DroppedItemScene;
        enemy.DropParent = (Node3D)EntitiesContainer;
        enemy.Player = Player;
        enemy.Position = Main.Entities.ToLocal(position);
        enemy.Rotation = new Vector3(0, (float)GD.RandRange(0, Mathf.Tau), 0);
        EntitiesContainer!.AddChild(enemy);
        _activeEntities.Add(enemy);
        Main?.Network?.TrackHostEntity(enemy);
        HookManager.Fire("OnSpawn", enemy);
        GD.Print($"[SpawnManager] Spawned {typeId} at {position}");
    }

    /// <summary>
    /// Spawn a registered NPC (e.g. the unconscious Tavernkeep, NPC 579) at a world position
    /// using the Guide scene template (no hand-authored .tscn scene needed).
    /// </summary>
    public entities.npcs.Npc? SpawnNpcAtPosition(string typeId, Vector3 worldPosition)
    {
        if (EntitiesContainer == null || !EntityRegistry.Exists(typeId) || !CanSpawnType(typeId))
            return null;
        var scene = LocalAssets.Scene("res://src/entities/npcs/guide.tscn")!;
        if (scene == null) return null;
        var npc = scene.Instantiate<entities.npcs.Npc>();
        if (npc == null) return null;
        npc.Name = typeId;
        npc.TypeId = typeId;
        npc.Position = EntitiesContainer is Node3D container3d ? container3d.ToLocal(worldPosition) : worldPosition;
        npc.Rotation = new Vector3(0, (float)GD.RandRange(0, Mathf.Tau), 0);
        npc.DroppedItemScene = DroppedItemScene;
        npc.DropParent = EntitiesContainer as Node3D;
        npc.Player = Player;
        EntitiesContainer.AddChild(npc);
        _activeEntities.Add(npc);
        HookManager.Fire("OnSpawn", npc);
        GD.Print($"[SpawnManager] Spawned NPC {typeId} at {worldPosition}");
        return npc;
    }

    private string _pendingExplicitNpcId = string.Empty;
    private string _pendingBoundSiteKey = string.Empty;

    /// <summary>
    /// Spawn a friendly town NPC or site-bound guardian (e.g. OldMan for a specific Dungeon site)
    /// honoring <see cref="npcs.TownRosterPolicy"/> across both bounded and infinite worlds.
    /// </summary>
    public entities.npcs.Npc? SpawnTownNpcInstance(string typeId, Vector3 worldPos,
        string? explicitNpcId = null, string? boundSiteKey = null)
    {
        if (EntitiesContainer == null || Terrain == null || !EntityRegistry.Exists(typeId))
            return null;
        if (!npcs.TownRosterPolicy.CanSpawnInstance(GetTree(), typeId, boundSiteKey))
            return null;
        int before = _activeEntities.Count;
        _pendingExplicitNpcId = explicitNpcId ?? string.Empty;
        _pendingBoundSiteKey = boundSiteKey ?? string.Empty;
        try
        {
            SpawnEntity(typeId, worldPos);
        }
        finally
        {
            _pendingExplicitNpcId = string.Empty;
            _pendingBoundSiteKey = string.Empty;
        }
        if (_activeEntities.Count > before)
            return _activeEntities[^1] as entities.npcs.Npc;
        return null;
    }

    /// <summary>Spawn a friendly town NPC (e.g. Guide, Merchant, Nurse) near the world spawn surface.</summary>
    public void SpawnNpcNearSpawn(string typeId, int voxelOffsetX = 6, int voxelOffsetZ = -6)
    {
        if (EntitiesContainer == null || Terrain == null || !CanSpawnType(typeId))
            return;
        int surface = WorldFeatures.GetPlayableSurfaceY(voxelOffsetX, voxelOffsetZ);
        Vector3 worldPos = Terrain.ToGlobal(new Vector3(voxelOffsetX + 0.5f, surface + 1, voxelOffsetZ + 0.5f)) + Vector3.Up * 1.1f;
        SpawnTownNpcInstance(typeId, worldPos);
    }

    /// <summary>Spawn a friendly town NPC at an explicit voxel air cell (e.g. Old Man
    /// inside the buried Drunk-world dungeon entrance hall at DungeonTopY).</summary>
    public void SpawnNpcAtVoxel(string typeId, int x, int y, int z)
    {
        if (EntitiesContainer == null || Terrain == null || !CanSpawnType(typeId))
            return;
        Vector3 worldPos = Terrain.ToGlobal(new Vector3(x + 0.5f, y, z + 0.5f)) + Vector3.Up * 1.1f;
        SpawnTownNpcInstance(typeId, worldPos);
    }

    /// <summary>Spawn a site-bound town NPC (e.g. OldMan for a Dungeon site) at an explicit voxel air cell.</summary>
    public entities.npcs.Npc? SpawnSiteNpcAtVoxel(string typeId, int x, int y, int z, string boundSiteKey)
    {
        if (EntitiesContainer == null || Terrain == null)
            return null;
        Vector3 worldPos = Terrain.ToGlobal(new Vector3(x + 0.5f, y, z + 0.5f)) + Vector3.Up * 1.1f;
        return SpawnTownNpcInstance(typeId, worldPos, explicitNpcId: null, boundSiteKey: boundSiteKey);
    }

    /// <summary>Respawn a persisted town NPC at its saved world position.</summary>
    public entities.npcs.Npc? SpawnTownNpcAtPosition(string typeId, Vector3 worldPos,
        string? explicitNpcId = null, string? boundSiteKey = null) =>
        SpawnTownNpcInstance(typeId, worldPos, explicitNpcId, boundSiteKey);

    /// <summary>Create and network-track a hostile boss projectile.</summary>
    public BossHazardProjectile SpawnHostileProjectile(Vector3 origin, Vector3 velocity, Color color,
        int damage, float radius = 0.35f, float lifeSeconds = 5f, Player? target = null,
        string spriteName = "", int spriteFrames = 1, float spritePixel = 0.03f,
        float spriteFps = 8f, bool disableTerrainCollision = false,
        string bannerSource = "", Node? source = null)
    {
        var projectile = new BossHazardProjectile
        {
            Name = "BossHazard",
            Velocity = velocity,
            BoltColor = color,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = target ?? Player,
            BannerSource = BossHazardProjectile.InheritBannerSource(source, bannerSource),
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = spritePixel,
            SpriteFps = spriteFps,
            DisableTerrainCollision = disableTerrainCollision,
        };
        Main?.AddChild(projectile);
        projectile.GlobalPosition = origin;
        Main?.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    /// <summary>Spawn a Moon Lord Moon Leech Clot (projectile 456 / NPC 401 behavior).</summary>
    public MoonLeechClot? SpawnMoonLeechClot(Vector3 origin, Vector3 velocity, Boss owner,
        MoonLordPart head, Player? target = null)
    {
        if (Main?.Network?.IsClient == true) return null;
        var leech = new MoonLeechClot
        {
            Name = "MoonLeechClot",
            Velocity = velocity,
            BoltColor = new Color(0.45f, 1f, 0.75f),
            Damage = 0,
            Radius = 0.4f,
            LifeSeconds = 6.5f,
            TargetPlayer = target ?? Player,
            OwnerBoss = owner,
            HeadPart = head,
            DisableTerrainCollision = true,
        };
        Main?.AddChild(leech);
        leech.GlobalPosition = origin;
        Main?.Network?.TrackHostBossProjectile(leech);
        return leech;
    }

    private static bool IsLegacySceneBoss(string typeId) =>
        typeId is "EyeOfCthulhu" or "KingSlime" or "Skeletron" or "WallOfFlesh" or "MoonLord";

    private static string? SelectedSummonItemForBoss(string typeId) => typeId switch
    {
        "EyeOfCthulhu" => "SuspiciousLookingEye",
        "KingSlime" => "SlimeCrown",
        "EaterOfWorlds" => "WormFood",
        "BrainOfCthulhu" => "BloodySpine",
        "QueenBee" => "Abeemination",
        "TheTwins" => "MechanicalEye",
        "TheDestroyer" => "MechanicalWorm",
        "SkeletronPrime" => "MechanicalSkull",
        "Skeletron" => "ClothierVoodooDoll",
        "WallOfFlesh" => "GuideVoodooDoll",
        "Golem" => "LihzahrdPowerCell",
        "MoonLord" => "CelestialSigil",
        "DukeFishron" => "TruffleWorm",
        "EmpressOfLight" => "EmpressButterfly",
        _ => null,
    };

    private bool AnyLiveBossOfType(params string[] typeIds)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is not entities.bosses.Boss boss || !GodotObject.IsInstanceValid(boss) ||
                boss.IsDead || boss.IsQueuedForDeletion())
                continue;
            foreach (string id in typeIds)
                if (boss.TypeId == id) return true;
        }
        return false;
    }

    private bool IsPlayerInUnderworld()
    {
        if (Player == null || Terrain == null) return false;
        var voxel = (Vector3I)Terrain.ToLocal(Player.GlobalPosition).Floor();
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld;
    }

    private bool IsNearLihzahrdAltar(float maxDistance = 6f)
    {
        var tree = GetTree();
        if (tree == null || Player == null) return false;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.StationId != "LihzahrdAltar")
                continue;
            if (station.GlobalPosition.DistanceTo(Player.GlobalPosition) <= maxDistance)
                return true;
        }
        return false;
    }

    private bool HasLiveCultistTabletNearPlayer(float maxDistance = 78f)
    {
        var tree = GetTree();
        if (tree == null || Player == null) return false;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not entities.Entity enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.IsDead || enemy.IsQueuedForDeletion() || enemy.TypeId != "CultistTablet")
                continue;
            if (enemy.GlobalPosition.DistanceTo(Player.GlobalPosition) <= maxDistance) return true;
        }
        return false;
    }

    private bool AnyDangerPreventsCelestialSigil()
    {
        var main = Main;
        if (main == null) return true;
        if (HasPendingBossSpawn && PendingBossType == "MoonLord") return true;
        if (!string.IsNullOrEmpty(main.WorldEvents?.ActiveInvasion)) return true;
        if (main.WorldEvents?.MoonEventActive == true) return true;
        return AnyLiveBossOfType("EyeOfCthulhu", "KingSlime", "EaterOfWorlds", "BrainOfCthulhu",
            "QueenBee", "Skeletron", "WallOfFlesh", "Retinazer", "Spazmatism", "TheDestroyer",
            "SkeletronPrime", "Plantera", "Golem", "LunaticCultist", "DukeFishron",
            "EmpressOfLight", "QueenSlime", "Deerclops", "Betsy", "MartianSaucer",
            "PirateShip", "DarkMage", "DarkMageT3", "Ogre", "OgreT3");
    }

    /// <summary>
    /// Enforce vanilla boss-summon use conditions when the call originates from the
    /// selected summon item (Player.ItemCheck_UseBossSpawners / ItemCheck_CheckCanUse).
    /// The item is reimbursed because Player.cs removes it after this call returns.
    /// </summary>
    private bool AllowBossSummonContext(string typeId)
    {
        if (Player == null) return true;
        string? itemId = Player.Inventory?.SelectedItem?.ItemId;
        if (string.IsNullOrEmpty(itemId)) return true;
        if (SelectedSummonItemForBoss(typeId) != itemId) return true;
        bool allowed = typeId switch
        {
            "EyeOfCthulhu" => Main?.IsNight == true && !AnyLiveBossOfType("EyeOfCthulhu"),
            "TheTwins" => Main?.IsNight == true &&
                !AnyLiveBossOfType("Retinazer", "Spazmatism", "TheTwins"),
            "TheDestroyer" => Main?.IsNight == true && !AnyLiveBossOfType("TheDestroyer"),
            "SkeletronPrime" => Main?.IsNight == true && !AnyLiveBossOfType("SkeletronPrime"),
            "WallOfFlesh" => IsPlayerInUnderworld(),
            "Golem" => Main?.IsHardmode == true && Main?.IsBossDefeated("Plantera") == true &&
                IsNearLihzahrdAltar() && !AnyLiveBossOfType("Golem"),
            "MoonLord" => Main?.IsHardmode == true && Main?.IsBossDefeated("Golem") == true &&
                !AnyDangerPreventsCelestialSigil() && !HasLiveCultistTabletNearPlayer(),
            _ => true,
        };
        if (allowed) return true;
        // Player.cs consumes one matching item unconditionally after this call; restore it.
        Player.Inventory?.AddItem(itemId, 1);
        return false;
    }

    /// <summary>Summon a boss (e.g. EyeOfCthulhu, KingSlime, EaterOfWorlds, Skeletron) above and in front of the player.</summary>
    public entities.bosses.Boss? SpawnBossNearPlayer(string typeId)
    {
        if (EntitiesContainer == null || Player == null)
            return null;
        if (!AllowBossSummonContext(typeId))
            return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn(typeId);
            return null;
        }
        if (typeId == "Mechdusa")
            return SpawnMechdusaNearPlayer();
        if (typeId == "TheTwins")
        {
            var lead = SpawnBossNearPlayer("Retinazer");
            SpawnBossNearPlayer("Spazmatism");
            return lead;
        }
        Vector3 spawnPos = Player.GlobalPosition + typeId switch
        {
            "KingSlime" => new Vector3(0f, 3f, -8f),
            "EaterOfWorlds" => new Vector3(-1.2f, 2.0f, -6.5f),
            "MoonLord" => new Vector3(0f, 3.6f, -13f),
            "WallOfFlesh" => new Vector3(0f, 4.2f, -12f),
            "BrainOfCthulhu" => new Vector3(0f, 5f, -12f),
            "DungeonGuardian" => new Vector3(0f, 5f, -12f),
            "QueenBee" => new Vector3(0f, 5f, -12f),
            "Retinazer" => new Vector3(4.5f, 5f, -11f),
            "Spazmatism" => new Vector3(-4.5f, 4.2f, -11f),
            "TheDestroyer" => new Vector3(0f, 6f, -16f),
            "SkeletronPrime" => new Vector3(0f, 6f, -12f),
            "Plantera" => new Vector3(0f, 4f, -11f),
            "Golem" => new Vector3(0f, 4f, -10f),
            "LunaticCultist" => new Vector3(0f, 4f, -11f),
            "DukeFishron" => new Vector3(0f, 5.5f, -14f),
            "EmpressOfLight" => new Vector3(0f, 5.5f, -14f),
            "QueenSlime" => new Vector3(0f, 4.5f, -12f),
            "Deerclops" => new Vector3(0f, 4.5f, -12f),
            "Betsy" => new Vector3(0f, 6.0f, -14f),
            _ => new Vector3(0f, 6f, -12f),
        };
        var boss = SpawnBossInternal(typeId, spawnPos);
        // Vanilla Player.UpdateEquips: holding ClothierVoodooDoll sets killClothier, and
        // NPC.SpawnSkeletron(redHatMode: true) marks Skeletron ai[3] = 1 for taunts.
        if (boss != null && typeId == "Skeletron" &&
            Player?.Inventory.SelectedItem?.ItemId == "ClothierVoodooDoll")
            boss.EnableRedHatSkeletronMode();
        return boss;
    }

    public bool AnySkeletronAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && GodotObject.IsInstanceValid(boss) &&
                !boss.IsDead && !boss.IsQueuedForDeletion() && boss.TypeId == "Skeletron")
                return true;
        }
        return false;
    }

    /// <summary>Vanilla NPC.SpawnSkeletron(..., redHatMode: true).</summary>
    public entities.bosses.Boss? SpawnRedHatSkeletron(Vector3 worldPos)
    {
        if (EntitiesContainer == null || Main?.Network?.IsClient == true || AnySkeletronAlive())
            return null;
        var boss = SpawnBossInternal("Skeletron", worldPos);
        boss?.EnableRedHatSkeletronMode();
        return boss;
    }

    public bool AnyMechdusaTargetAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && !boss.IsDead && IsMechdusaTarget(boss.TypeId)) return true;
        }
        return false;
    }

    private static bool IsMechdusaTarget(string? typeId) =>
        typeId is "SkeletronPrime" or "TheDestroyer" or "Retinazer" or "Spazmatism";

    /// <summary>
    /// Vanilla NPC.SpawnMechQueen in SpecialSeedFeatures.Mechdusa (Get Fixed Boi):
    /// spawns Skeletron Prime, Retinazer, Spazmatism, The Destroyer and two Probes at
    /// the same point, linked into the shared mechQueen formation. Vanilla has no
    /// four-boss combined health bar: BigProgressBarSystem tracks the nearest boss
    /// (Twins still share their two-NPC bar).
    /// </summary>
    public entities.bosses.Boss? SpawnMechdusaNearPlayer()
    {
        if (EntitiesContainer == null || Player == null || !WorldPlan.Mechdusa) return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn("Mechdusa");
            return null;
        }
        if (AnyMechdusaTargetAlive()) return null;
        Vector3 spawnPos = Player.GlobalPosition + new Vector3(0f, 6f, -12f);
        var prime = SpawnBossInternal("SkeletronPrime", spawnPos, announce: false);
        if (prime == null) return null;
        prime.MarkMechdusaQueen();
        var retinazer = SpawnBossInternal("Retinazer", spawnPos, announce: false);
        if (retinazer != null) retinazer.JoinMechdusaFormation(prime);
        var spazmatism = SpawnBossInternal("Spazmatism", spawnPos, announce: false);
        if (spazmatism != null) spazmatism.JoinMechdusaFormation(prime);
        var destroyer = SpawnBossInternal("TheDestroyer", spawnPos, announce: false);
        if (destroyer != null)
        {
            destroyer.JoinMechdusaFormation(prime);
            // Vanilla NewNPC(139, ai3 = -1 / +1, ai2 = Destroyer index): linked Probes.
            var probeLeft = SpawnDestroyerProbe(destroyer, spawnPos);
            if (probeLeft != null) probeLeft.LinkMechdusaFormation(destroyer, -1);
            var probeRight = SpawnDestroyerProbe(destroyer, spawnPos);
            if (probeRight != null) probeRight.LinkMechdusaFormation(destroyer, 1);
        }
        // Vanilla NPC.SpawnMechQueen / SpawnBoss: one Mechdusa line instead of four boss lines.
        VanillaChat.SayBossOrEvent(Main, "Legacy.LegacyMisc.107");
        return prime;
    }

    public int MechdusaTargetCountForTest()
    {
        if (GetTree() == null) return 0;
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            if (node is Boss boss && !boss.IsDead && IsMechdusaTarget(boss.TypeId)) count++;
        }
        return count;
    }

    public entities.bosses.Boss? SpawnBossAt(string typeId, Vector3 worldPos)
    {
        if (EntitiesContainer == null) return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn(typeId);
            return null;
        }
        return SpawnBossInternal(typeId, worldPos);
    }

    private entities.bosses.Boss? SpawnBossInternal(string typeId, Vector3 spawnPos, bool announce = true)
    {
        entities.bosses.Boss boss;
        if (typeId == "EaterOfWorlds")
        {
            boss = new entities.bosses.WormBoss { Name = "EaterOfWorlds", TypeId = typeId };
        }
        else if (IsLegacySceneBoss(typeId))
        {
            string snake = typeId.ToSnakeCase();
            string path = $"res://src/entities/bosses/{snake}.tscn";
            var scene = LocalAssets.Scene(path);
            if (scene == null)
                return null;

            boss = scene.Instantiate<entities.bosses.Boss>();
            boss.TypeId = typeId;
        }
        else if (BossCatalog.TryGet(typeId, out var definition))
        {
            boss = CreateProgrammaticBoss(typeId, definition);
            boss.Phases = definition.Phases;
        }
        else
        {
            string snake = typeId.ToSnakeCase();
            string path = $"res://src/entities/bosses/{snake}.tscn";
            var scene = LocalAssets.Scene(path);
            if (scene == null)
                return null;

            boss = scene.Instantiate<entities.bosses.Boss>();
            boss.TypeId = typeId;
        }
        if ((boss.Phases == null || boss.Phases.Length == 0) && BossCatalog.TryGet(typeId, out var catalogDef))
            boss.Phases = catalogDef.Phases;

        boss.Position = Main.Entities.ToLocal(spawnPos);
        boss.DroppedItemScene = DroppedItemScene;
        boss.DropParent = (Node3D)EntitiesContainer;
        boss.Player = Player;
        if (boss.Loot != null)
            boss.Loot.LootTable = LootComponent.GetDefaultTable(typeId);

        EntitiesContainer.AddChild(boss);
        _activeEntities.Add(boss);
        Main?.Network?.TrackHostEntity(boss);
        HookManager.Fire("OnSpawn", boss);
        if (typeId == "MoonLord")
        {
            // WorldGen.StartImpendingDoom (pillars or Celestial Sigil) prints LegacyMisc.52
            // in ChatColors.World before NPC.SpawnOnPlayer(398) prints the awoken line.
            bool alreadyAnnounced = _moonLordDoomMessagePending;
            _moonLordDoomMessagePending = false;
            if (!alreadyAnnounced)
                VanillaChat.SayWorld(Main, "Legacy.LegacyMisc.52");
        }
        if (announce)
            VanillaChat.AnnounceBossAwoken(Main, typeId);
        GD.Print($"[SpawnManager] Summoned Boss {typeId} at {spawnPos}");
        return boss;
    }
}
