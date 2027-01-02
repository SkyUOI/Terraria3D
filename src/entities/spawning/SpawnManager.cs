using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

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
    private bool AnglerSetActive => Player != null && Player.Equipment.HasAnglerSet;

    /// <summary>Vanilla NPC.SpawnNPC: Blood Moon 1.8x, Calm 0.6x, Angler 0.7x, Battle 2x (truncated like vanilla int math).</summary>
    public int EffectiveMaxSpawns
    {
        get
        {
            int max = Main?.WorldEvents?.IsBloodMoon == true
                ? Mathf.Max(MaxSpawns, Mathf.RoundToInt(MaxSpawns * 1.8f))
                : MaxSpawns;
            if (InvisibilityBuffActive) max = (int)(max * 0.8f);
            if (CalmBuffActive) max = (int)(max * 0.6f);
            if (AnglerSetActive) max = (int)(max * 0.7f);
            if (BattleBuffActive) max = (int)(max * 2f);
            return Mathf.Max(1, max);
        }
    }

    /// <summary>Vanilla NPC.SpawnNPC spawnRate multiplier expressed as spawn interval: Invisibility 1.2x, Calm 1.65x, Angler 1.3x, Battle 0.5x.</summary>
    public double EffectiveSpawnIntervalMultiplier =>
        (InvisibilityBuffActive ? 1.2 : 1.0) * (CalmBuffActive ? 1.65 : 1.0) *
        (AnglerSetActive ? 1.3 : 1.0) * (BattleBuffActive ? 0.5 : 1.0);

    /// <summary>Horizontal spawn range in world units.</summary>
    [Export]
    public float SpawnHorizontalRange { get; set; } = 42f;

    /// <summary>Vertical spawn range in world units.</summary>
    [Export]
    public float SpawnVerticalRange { get; set; } = 23.5f;

    /// <summary>No-spawn radius around the player in world units.</summary>
    [Export]
    public float SafeZoneRadius { get; set; } = 31f;

    /// <summary>Vanilla NPC.GetSpawnArea horizontal expansion (scope / Binoculars / Sniper Rifle).</summary>
    public float EffectiveSpawnHorizontalRange =>
        SpawnHorizontalRange + (Player?.ScopeSpawnHorizontalIncrease ?? 0f);

    /// <summary>Vanilla NPC.GetSpawnArea vertical expansion (scope / Binoculars / Sniper Rifle).</summary>
    public float EffectiveSpawnVerticalRange =>
        SpawnVerticalRange + (Player?.ScopeSpawnVerticalIncrease ?? 0f);

    /// <summary>Vanilla NPC.GetSpawnArea safeRangeX expansion (same delta as horizontal spawn extent).</summary>
    public float EffectiveSafeZoneRadius =>
        SafeZoneRadius + (Player?.ScopeSpawnHorizontalIncrease ?? 0f);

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

    /// <summary>Deterministic test hook: advance a scheduled boss countdown and spawn when due.</summary>
    public void AdvancePendingBossSpawnForTest(float seconds)
    {
        if (string.IsNullOrEmpty(_pendingBossType)) return;
        _pendingBossDelay -= Mathf.Max(0f, seconds);
        if (_pendingBossDelay > 0f) return;
        string next = _pendingBossType;
        _pendingBossType = string.Empty;
        SpawnBossNearPlayer(next);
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
                    float palDistance = (float)GD.RandRange(EffectiveSafeZoneRadius, EffectiveSpawnHorizontalRange);
                    var palCenter = Target.GlobalPosition + new Vector3(Mathf.Cos(palAngle), 0, Mathf.Sin(palAngle)) * palDistance;
                    var palHit = tool.Raycast(palCenter + Vector3.Up * EffectiveSpawnVerticalRange, Vector3.Down, 2 * EffectiveSpawnVerticalRange);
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
            float distance = (float)GD.RandRange(EffectiveSafeZoneRadius, EffectiveSpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * EffectiveSpawnVerticalRange, Vector3.Down, 2 * EffectiveSpawnVerticalRange);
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
            float distance = (float)GD.RandRange(EffectiveSafeZoneRadius, EffectiveSpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * EffectiveSpawnVerticalRange, Vector3.Down, 2 * EffectiveSpawnVerticalRange);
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
            float distance = (float)GD.RandRange(EffectiveSafeZoneRadius, EffectiveSpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * EffectiveSpawnVerticalRange, Vector3.Down, 2 * EffectiveSpawnVerticalRange);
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
    /// <summary>
    /// Vanilla CultistRitual.CheckFloor2 (CultistRitual.cs 110-136) adapted to 3D
    /// voxels: scan two columns at center.X ± 6 tiles from center.Y - 5..+11 rows
    /// (vanilla Y-down => Godot Y-up c.Y - j) for a solid tile with the vanilla
    /// 3-tile clearance pattern. Returns two guard spawn world points or null.
    /// </summary>
    public List<Vector3>? FindPalworldGuardSpawnPoints(Vector3 palCenter)
    {
        if (Terrain == null) return null;
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return null;
        Vector3I center = FluidSystem.WorldToCell(palCenter);
        int z = center.Z;
        bool SolidAt(int x, int y) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z)));
        bool SolidRect(int x0, int x1, int y0, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    if (SolidAt(x, y)) return true;
            return false;
        }
        bool FloorClear(int fx, int fy)
        {
            // Vanilla rows num3-3..num3-1 are above the floor; Godot Y-up = fy+1..fy+3.
            bool allThree = SolidRect(fx - 1, fx + 1, fy + 1, fy + 3);
            if (!allThree) return true;
            return !SolidRect(fx, fx, fy + 1, fy + 3) &&
                !SolidRect(fx + 1, fx + 1, fy + 1, fy + 2) &&
                !SolidRect(fx - 1, fx - 1, fy + 1, fy + 2);
        }
        var points = new List<Vector3>(2);
        foreach (int offset in new[] { -6, 6 })
        {
            int x = center.X + offset;
            bool found = false;
            // Vanilla j = -5..11 downward; Godot Y-up row = center.Y - j.
            for (int j = -5; j < 12; j++)
            {
                int y = center.Y - j;
                if (SolidAt(x, y) && FloorClear(x, y))
                {
                    Vector3 top = Terrain.ToGlobal(new Vector3(x + 0.5f, y + 1f, z + 0.5f));
                    points.Add(top + Vector3.Up * 0.6f);
                    found = true;
                    break;
                }
            }
            if (!found) return null;
        }
        return points;
    }

    public entities.enemies.Enemy? SpawnPalworldGuardAt(entities.enemies.Enemy pal, Vector3 origin)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null ||
            !GodotObject.IsInstanceValid(pal))
            return null;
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

    public entities.enemies.Enemy? SpawnPalworldGuardFor(entities.enemies.Enemy pal, float side)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null ||
            !GodotObject.IsInstanceValid(pal))
            return null;
        var points = FindPalworldGuardSpawnPoints(pal.GlobalPosition);
        if (points == null || points.Count != 2) return null;
        return SpawnPalworldGuardAt(pal, points[side < 0f ? 0 : 1]);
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
        if (typeId == "SolarFlare")
        {
            var flare = SpawnLunarEnemy(typeId, position, "");
            if (flare != null)
                flare.AddToGroup("enemy");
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
}
