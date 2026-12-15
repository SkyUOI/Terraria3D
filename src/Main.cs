using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using System;
using Terraria3D.achievements;
using Terraria3D.entities.bosses;
using System.Text.Json.Serialization;
using System.Linq;
using System.Threading.Tasks;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.ui.main_game_ui;
using Terraria3D.world;

namespace Terraria3D;



[Serializable]
public class Region
{
    [JsonPropertyName("x")]
    public float X { get; set; }
    [JsonPropertyName("y")]
    public float Y { get; set; }
    [JsonPropertyName("w")]
    public float W { get; set; }
    [JsonPropertyName("h")]
    public float H { get; set; }
    [JsonPropertyName("source")]
    public string Source { get; set; }

    public static explicit operator Color(Region region)
    {
        return new Color(region.X, region.Y, region.H, region.W);
    }
}

public class Source
{
    public class SizeProperty
    {
        [JsonPropertyName("w")]
        public int W { get; set; }
        [JsonPropertyName("h")]
        public int H { get; set; }
    }
    [JsonPropertyName("size")]
    public SizeProperty Size { get; set; }
}

[Serializable]
public class AtlasData
{
    [JsonPropertyName("sources")]
    public Dictionary<string, Source> Sources { get; set; }
    [JsonExtensionData]
    public Dictionary<string, JsonElement> AtlasReceive { get; set; }
    private Dictionary<int, List<Region>> _atlas;
    [JsonIgnore]
    public Dictionary<int, List<Region>> Atlas =>
          _atlas ??= AtlasReceive
                .ToDictionary(
                    kv => kv.Key.ToInt(),
                    kv => JsonSerializer.Deserialize<List<Region>>(kv.Value.ToString())
                );
}

public class SharedData
{
    public static AtlasData AtlasData = JsonSerializer.Deserialize<AtlasData>(File.ReadAllText(ProjectSettings.GlobalizePath("res://resources/tiles/atlas_tiles.json")));
}

public partial class Main : Node3D
{
    static string _worldPath = "Test";
    public static string SelectedWorldName { get; set; } = string.Empty;
    public string WorldName { get; set; }
    public uint WorldSeed { get; private set; }
    public void SetWorldSeed(uint seed) => WorldSeed = seed;
    public string WorldDifficulty { get; set; } = "Classic";
    public void SetWorldDifficulty(string difficulty) => WorldDifficulty = string.IsNullOrEmpty(difficulty) ? "Classic" : difficulty;
    public bool IsExpertOrMaster => WorldDifficulty is "Expert" or "Master";
    [Export]
    public MainGameUi MainGameUi { get; set; }
    public RandomNumberGenerator WorldRandom;
    [Export] public DirectionalLight3D Sun { get; set; }
    [Export] public WorldEnvironment SkyEnvironment { get; set; }
    [Export]
    public Player Player { get; set; }
    [Export]
    bool RecreateWorld { get; set; }

    // --- Entity system ---
    [Export]
    public Node3D Entities { get; set; }
    [Export]
    public entities.spawning.SpawnManager SpawnManager { get; set; }

    private double _saveElapsed;
    private readonly DayCycle _cycle = new() { Name = "DayCycle" };
    public DayCycle DayCycleNode => _cycle;
    public SoundManager SoundManagerNode { get; private set; } = null!;
    public MiningSystem MiningSystem { get; private set; } = null!;
    public FluidSystem FluidSystem { get; private set; } = null!;
    public WallSystem Walls { get; private set; } = null!;
    public LightingSystem Lighting { get; private set; } = null!;
    public WorldEventManager WorldEvents { get; private set; } = null!;
    public WiringSystem Wiring { get; private set; } = null!;
    public FishingSystem Fishing { get; private set; } = null!;
    public net.MultiplayerManager Network { get; private set; } = null!;
    public VoxelTerrainMultiplayerSynchronizer? VoxelSync { get; private set; }
    public WorldPersistence Persistence { get; } = new();
    public float WorldTime => (float)_cycle.Minutes;
    public bool IsNight => _cycle.IsNight;
    public string FormattedTime => _cycle.FormattedClock;

    public VoxelTerrain Terrain => SpawnManager.Terrain;

    public override void _EnterTree()
    {
        // Register block models and seed the noise before the terrain requests chunks.
        ModLoader.Initialize();
        WireRegistries();
        string targetWorld = string.IsNullOrEmpty(SelectedWorldName) ? _worldPath : SelectedWorldName;
        SelectedWorldName = string.Empty;
        WorldFile.LoadOrCreate(targetWorld, this);
        Terrain.Scale = Vector3.One * Constants.BlockSize;
        SpawnManager.EntitiesContainer = Entities;
    }

    /// <summary>Player name passed from the start screen. Set before changing scene.</summary>
    public static string SelectedPlayerName { get; set; } = string.Empty;

    public override void _Ready()
    {
        base._Ready();
        EnsureVoxelMultiplayerSynchronizer();

        // Load player data if a player was selected from start screen
        if (!string.IsNullOrEmpty(SelectedPlayerName))
        {
            var plrFile = new PlrFile();
            plrFile.Load(SelectedPlayerName, Player);
            SelectedPlayerName = string.Empty;
        }
        else
        {
            PlrFile.NewGuest(Player);
        }

        GameSettings.EnsureMusicBus();
        GameSettings.ApplyCursor();
        Player.ApplyZoom();
        AddChild(_cycle);

        SoundManagerNode = new SoundManager { Name = "SoundManager" };
        AddChild(SoundManagerNode);
        MiningSystem = new MiningSystem { Name = "MiningSystem" };
        AddChild(MiningSystem);
        FluidSystem = new FluidSystem { Name = "FluidSystem", MainScene = this };
        AddChild(FluidSystem);
        Walls = new WallSystem { Name = "WallSystem", MainScene = this };
        AddChild(Walls);
        Lighting = new LightingSystem { Name = "LightingSystem", MainScene = this };
        AddChild(Lighting);
        WorldEvents = new WorldEventManager { Name = "WorldEventManager", MainScene = this, Cycle = _cycle };
        AddChild(WorldEvents);
        Wiring = new WiringSystem { Name = "WiringSystem", MainScene = this };
        AddChild(Wiring);
        Fishing = new FishingSystem { Name = "FishingSystem" };
        AddChild(Fishing);
        Network = new net.MultiplayerManager { Name = "MultiplayerManager", MainScene = this, Player = Player };
        AddChild(Network);
        Network.LocalDisplayName = string.IsNullOrWhiteSpace(Player.PlayerName) || Player.PlayerName == "guest"
            ? TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString() : Player.PlayerName;

        EnsureStarterWaterPond();
        MouseInGame();
        AchievementManager.Load();
        Persistence.Load(WorldName, this);
        Player.PrepareSpawn();
        SpawnManager.SpawnNpcNearSpawn("Guide", 6, -6);
        SpawnManager.SpawnNpcNearSpawn("Merchant", -7, -6);
        SpawnManager.SpawnNpcNearSpawn("Nurse", 7, 6);
        SpawnManager.SpawnNpcNearSpawn("GoblinTinkerer", 10, -10);
        SpawnManager.SpawnNpcNearSpawn("ArmsDealer", 14, -8);
        SpawnManager.SpawnNpcNearSpawn("Dryad", -15, -9);
        SpawnManager.SpawnNpcNearSpawn("Demolitionist", 15, 9);
        SpawnManager.SpawnNpcNearSpawn("DyeTrader", -14, 10);
        EnsureStarterTreasureChest();
        EnsureFloatingIslandChest();
        EnsureStructureDecorations();
        RefreshPlanteraBulbs();
        RefreshCelestialPillars();
        Persistence.ApplyNpcStates(this);
        MainGameUi.InventoryUI.Player = Player;
        MainGameUi.BindWorldSystems(_cycle, WorldEvents);

        if (net.MultiplayerManager.TryConsumePending(out bool pendingHost, out int pendingPort, out string pendingAddress))
        {
            if (pendingHost)
                Network.HostServer(pendingPort);
            else
                Network.JoinServer(pendingAddress, pendingPort);
        }
    }

    /// <summary>Read a voxel model id (0 = Air) for multiplayer and integration diagnostics.</summary>
    public int GetVoxelModel(Vector3I voxelPos)
    {
        if (Terrain == null) return 0;
        var tool = Terrain.GetVoxelTool();
        return tool == null ? 0 : (int)tool.GetVoxel(voxelPos);
    }

    /// <summary>Base block ID of the voxel at a cell, including hammered shape variants.</summary>
    public string GetVoxelBlockId(Vector3I voxelPos) => Blocks.Id(GetVoxelModel(voxelPos));

    /// <summary>Hammer shape of the voxel at a cell (0=flat/full, 1=half, 2..5=slopes 1..4).</summary>
    public int GetVoxelShape(Vector3I voxelPos) => Blocks.ShapeOf(GetVoxelModel(voxelPos));

    /// <summary>Resolve a block ID to its base voxel model ID for tests and world systems.</summary>
    public int GetBlockModel(string blockId) => Blocks.Model(blockId);

    /// <summary>Item dropped when a block ID is broken (empty for decorative plants).</summary>
    public string GetBlockDropItemId(string blockId) => Blocks.DropItemId(blockId) ?? string.Empty;

    public Vector3 StarterPondWorldCenter { get; private set; }

    /// <summary>
    /// Attach the godot_voxel terrain replication primitive. The host streams voxel
    /// blocks to remote viewers and broadcasts edited areas through its compressed
    /// block serializer; clients receive and paste blocks into their own VoxelTerrain.
    /// </summary>
    private void EnsureVoxelMultiplayerSynchronizer()
    {
        if (VoxelSync != null || Terrain == null) return;
        VoxelSync = new VoxelTerrainMultiplayerSynchronizer { Name = "VoxelSync" };
        Terrain.AddChild(VoxelSync);
    }

    private void EnsureStarterWaterPond()
    {
        if (Terrain == null || FluidSystem == null) return;
        int cx = WorldFeatures.PondCenterX, cz = WorldFeatures.PondCenterZ;
        int top = WorldFeatures.PondTopY;
        // Interior spans voxels [cx-PondHalfX .. cx+PondHalfX] (7 cells) and
        // [cz-PondHalfZ .. cz+PondHalfZ] (5 cells), water depth 2 cells (1m).
        float localCenterX = cx + 0.5f;
        float localCenterZ = cz + 0.5f;
        float localCenterY = top - 1f;
        Vector3 center = Terrain.ToGlobal(new Vector3(localCenterX, localCenterY, localCenterZ));
        StarterPondWorldCenter = center;
        var size = new Vector3(
            (WorldFeatures.PondHalfX * 2 + 1) * Constants.BlockSize - 0.12f,
            2f * Constants.BlockSize - 0.06f,
            (WorldFeatures.PondHalfZ * 2 + 1) * Constants.BlockSize - 0.12f);
        FluidSystem.AddVolume("ForestPond", FluidType.Water, center, size);
    }

    private void EnsureFloatingIslandChest()
    {
        if (Terrain == null) return;
        foreach (var n in GetTree().GetNodesInGroup("placed_chest"))
            if (n is PlacedChest c && (c.ChestKey == "Skyware" ||
                (Mathf.Abs(c.VoxelPos.X - WorldFeatures.SkyIslandCenterX) <= 2 &&
                 Mathf.Abs(c.VoxelPos.Z - WorldFeatures.SkyIslandCenterZ) <= 2))) return;
        int vx = WorldFeatures.SkyIslandCenterX, vz = WorldFeatures.SkyIslandCenterZ;
        int top = WorldFeatures.SkyIslandTopY;
        var skyChest = new PlacedChest
        {
            ChestKey = "Skyware",
            VoxelPos = new Vector3I(vx, top + 1, vz),
            Position = Terrain.ToGlobal(new Vector3(vx + 0.5f, top + 1, vz + 0.5f)),
        };
        skyChest.AddItem("Starfury", 1);
        skyChest.AddItem("GrapplingHook", 1);
        skyChest.AddItem("SlimySaddle", 1);
        skyChest.AddItem("ShadowOrb", 1);
        skyChest.AddItem("GoldCoin", 5);
        AddChild(skyChest);
    }

    private void EnsureStructureDecorations()
    {
        if (Terrain == null) return;
        var existingChests = new HashSet<string>();
        foreach (var node in GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest c) existingChests.Add(c.ChestKey);

        int dTop = WorldFeatures.DungeonSurfaceY;
        int dcx = WorldFeatures.DungeonCenterX, dcz = WorldFeatures.DungeonCenterZ;
        if (!existingChests.Contains("Dungeon"))
        {
            AddStructureChest("Dungeon", new Vector3I(dcx + 3, dTop - 15, dcz + 2),
                ("MagicMirror", 1), ("GoldCoin", 5), ("Torch", 10), ("LesserHealingPotion", 5),
                ("Bone", 30), ("Ruby", 2));
            AddStructureTorch(new Vector3I(dcx - 4, dTop - 14, dcz - 3));
            AddStructureTorch(new Vector3I(dcx + 4, dTop - 14, dcz + 3));
            AddStructureTorch(new Vector3I(dcx - 1, dTop - 39, dcz));
        }

        int tTop = WorldFeatures.TempleSurfaceY;
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        if (!existingChests.Contains("JungleTemple"))
        {
            AddStructureChest("JungleTemple", new Vector3I(tcx + 2, tTop - 12, tcz + 2),
                ("DiamondStaff", 1), ("GoldBar", 5), ("GoldCoin", 8), ("Torch", 12), ("LesserHealingPotion", 6),
                ("Stinger", 2), ("Hive", 5), ("BottledHoney", 1), ("LihzahrdPowerCell", 1));
            AddStructureTorch(new Vector3I(tcx - 3, tTop - 11, tcz - 3));
            AddStructureTorch(new Vector3I(tcx + 3, tTop - 11, tcz - 3));
            AddStructureTorch(new Vector3I(tcx - 3, tTop - 11, tcz + 3));
        }

        int cTop = WorldFeatures.CorruptionSurfaceY;
        int ccx = WorldFeatures.CorruptionCenterX, ccz = WorldFeatures.CorruptionCenterZ;
        if (!existingChests.Contains("Shadow"))
        {
            AddStructureChest("Shadow", new Vector3I(ccx, cTop - 36, ccz),
                ("NightsEdge", 1), ("ShadowOrb", 1), ("GoldCoin", 6), ("Obsidian", 10), ("Torch", 8), ("LesserHealingPotion", 4),
                ("Ruby", 1));
            AddStructureTorch(new Vector3I(ccx - 1, cTop - 35, ccz));
            AddStructureTorch(new Vector3I(ccx + 1, cTop - 35, ccz));
        }
        AddStructureStationIfMissing("DemonAltar", new Vector3I(ccx + 2, cTop - 36, ccz));

        int crTop = WorldFeatures.CrimsonSurfaceY;
        int crcx = WorldFeatures.CrimsonCenterX, crcz = WorldFeatures.CrimsonCenterZ;
        if (!existingChests.Contains("Crimson"))
        {
            AddStructureChest("Crimson", new Vector3I(crcx, crTop - 30, crcz),
                ("LifeCrystal", 1), ("GoldCoin", 6), ("Torch", 8), ("LesserHealingPotion", 4),
                ("Ruby", 1));
            AddStructureTorch(new Vector3I(crcx - 1, crTop - 29, crcz));
            AddStructureTorch(new Vector3I(crcx + 1, crTop - 29, crcz));
        }
        AddStructureStationIfMissing("DemonAltar", new Vector3I(crcx + 2, crTop - 30, crcz));
    }

    /// <summary>
    /// Spawn Plantera's Bulbs in the Underground Jungle once all three mechanical bosses
    /// have been defeated. Broken bulb ids persist in world_state.json so they do not respawn.
    /// </summary>
    public void MarkBossDefeated(string bossId) => Persistence.MarkBossDefeated(bossId);
    public bool IsBossDefeated(string bossId) => Persistence.DefeatedBosses.Contains(bossId);
    public bool IsPlanteraBulbBroken(string bulbId) => Persistence.IsPlanteraBulbBroken(bulbId);

    public void RefreshPlanteraBulbs()
    {
        if (Terrain == null || Persistence.DefeatedBosses.Contains("Plantera")) return;
        bool mechsDefeated = Persistence.DefeatedBosses.Contains("TheDestroyer") &&
            Persistence.DefeatedBosses.Contains("TheTwins") &&
            Persistence.DefeatedBosses.Contains("SkeletronPrime");
        if (!mechsDefeated) return;
        var existing = new HashSet<string>();
        foreach (Node node in GetTree().GetNodesInGroup("plantera_bulb"))
            if (GodotObject.IsInstanceValid(node)) existing.Add(node.Name);
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        (int dx, int dz)[] offsets = [(-7, 7), (8, -5), (6, 9)];
        foreach (var (dx, dz) in offsets)
        {
            int x = tcx + dx, z = tcz + dz;
            string bulbId = $"{x}_{z}";
            string nodeName = $"PlanteraBulb_{bulbId}";
            if (existing.Contains(nodeName) || Persistence.IsPlanteraBulbBroken(bulbId)) continue;
            int surface = BiomeDetector.GetSurfaceHeight(x, z);
            AddChild(new entities.bosses.PlanteraBulb
            {
                Name = nodeName,
                BulbId = bulbId,
                Position = Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 1, z + 0.5f)),
            });
        }
    }

    /// <summary>
    /// Spawn the four vanilla Celestial Pillars at world sites after the Lunatic Cultist
    /// has been defeated. Pillars already defeated in this world stay gone across reloads.
    /// </summary>
    public void RefreshCelestialPillars()
    {
        if (Terrain == null || SpawnManager == null) return;
        if (!Persistence.DefeatedBosses.Contains("LunaticCultist")) return;
        if (Persistence.DefeatedBosses.Contains("MoonLord")) return;
        var existing = new HashSet<string>();
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && BossCatalog.IsCelestialPillar(boss.TypeId) &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                existing.Add(boss.TypeId);
        }
        (int X, int Z)[] sites = [(44, -28), (-44, -28), (-44, 28), (44, 28)];
        bool anyMissing = false;
        for (int i = 0; i < BossCatalog.CelestialPillarTypes.Length; i++)
        {
            string typeId = BossCatalog.CelestialPillarTypes[i];
            if (Persistence.DefeatedBosses.Contains(typeId)) continue;
            anyMissing = true;
            if (existing.Contains(typeId)) continue;
            int x = sites[i].X, z = sites[i].Z;
            int surface = BiomeDetector.GetSurfaceHeight(x, z);
            Vector3 worldPos = Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 12f, z + 0.5f));
            SpawnManager.SpawnBossAt(typeId, worldPos);
        }
        if (!anyMissing)
            StartMoonLordCountdown();
    }

    public void NotifyLunarEnemyKilled(string pillarOrEnemyTypeId)
    {
        if (string.IsNullOrEmpty(pillarOrEnemyTypeId)) return;
        string pillarType = BossCatalog.PillarForEnemyType(pillarOrEnemyTypeId) ?? pillarOrEnemyTypeId;
        if (!BossCatalog.IsCelestialPillar(pillarType)) return;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && boss.TypeId == pillarType && !boss.IsDead && !boss.IsQueuedForDeletion())
            {
                boss.DepletePillarShield(1);
                return;
            }
        }
    }

    public void NotifyCelestialPillarDefeated(string pillarType)
    {
        if (!BossCatalog.IsCelestialPillar(pillarType)) return;
        foreach (string typeId in BossCatalog.CelestialPillarTypes)
            if (!Persistence.DefeatedBosses.Contains(typeId)) return;
        StartMoonLordCountdown();
    }

    public void StartMoonLordCountdown()
    {
        if (Persistence.DefeatedBosses.Contains("MoonLord") || SpawnManager == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
            if (node is entities.bosses.Boss boss && boss.TypeId == "MoonLord" &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                return;
        if (SpawnManager.HasPendingBossSpawn && SpawnManager.PendingBossType == "MoonLord") return;
        SpawnManager.ScheduleBossSpawn("MoonLord", 60f);
        GD.Print("[World] The celestial pillars have fallen. Impending doom approaches...");
    }

    private void AddStructureChest(string chestKey, Vector3I voxelPos, params (string ItemId, int Amount)[] items)
    {
        var chest = new PlacedChest
        {
            ChestKey = chestKey,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        foreach (var (itemId, amount) in items)
            chest.AddItem(itemId, amount);
        AddChild(chest);
    }

    private void AddStructureStationIfMissing(string stationId, Vector3I voxelPos)
    {
        if (Terrain == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                st.StationId == stationId && st.VoxelPos == voxelPos)
                return;
        }
        AddChild(new PlacedStation
        {
            StationId = stationId,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        });
    }

    private void AddStructureTorch(Vector3I voxelPos)
    {
        var torch = new PlacedTorch
        {
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        torch.AddToGroup("placed_torch");
        AddChild(torch);
    }

    private void EnsureStarterTreasureChest()
    {
        if (GetTree().GetNodesInGroup("placed_chest").Count > 0 || Terrain == null) return;
        int vx = -10, vz = 8;
        int surf = BiomeDetector.GetSurfaceHeight(vx, vz);
        var chest = new PlacedChest
        {
            ChestKey = "Adventure",
            VoxelPos = new Vector3I(vx, surf + 1, vz),
            Position = Terrain.ToGlobal(new Vector3(vx + 0.5f, surf + 1, vz + 0.5f)),
        };
        chest.AddItem("HermesBoots", 1);
        chest.AddItem("CloudInABottle", 1);
        chest.AddItem("BandOfRegeneration", 1);
        chest.AddItem("MagicMirror", 1);
        chest.AddItem("LesserHealingPotion", 5);
        chest.AddItem("Torch", 15);
        chest.AddItem("SilverCoin", 25);
        chest.AddItem("EmptyBucket", 1);
        AddChild(chest);
    }

    /// <summary>
    /// Connect static registry proxies to the frozen ContentRegistry
    /// after mod loading completes.
    /// </summary>
    private static void WireRegistries()
    {
        var content = ModLoader.Content;

        Blocks.SetRegistry(content.Blocks);
        items.ItemRegistry.SetRegistry(content.Items);
        entities.EntityRegistry.SetRegistry(content.Entities);
        buffs.BuffRegistry.SetRegistry(content.Buffs);
        achievements.AchievementRegistry.SetRegistry(content.Achievements);
        BiomeRegistry.SetRegistry(content.Biomes);
        entities.spawning.SpawnTables.SetRegistry(content.SpawnPools);

        // Set biome priority order from the ContentRegistry (mods may have added biomes)
        var priorityBiomes = new List<string>();
        foreach (var (id, info) in content.Biomes)
        {
            if (id != "Forest")
                priorityBiomes.Add(id);
        }
        priorityBiomes.Add("Forest");
        BiomeRegistry.PriorityOrder = priorityBiomes.ToArray();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        Persistence.PumpPendingVoxelEdits(Terrain, FluidSystem);

        // Sync dynamic music & atmosphere state (boss fights + underground depth)
        bool hasBoss = false;
        foreach (var node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss b && GodotObject.IsInstanceValid(b) && !b.IsDead)
            {
                hasBoss = true;
                break;
            }
        }
        _cycle.BossActive = hasBoss;
        if (Player != null && Terrain != null)
        {
            var voxel = (Vector3I)Terrain.ToLocal(Player.GlobalPosition).Floor();
            int surf = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
            _cycle.CurrentDepth = BiomeDetector.GetDepthLayer(voxel.Y, surf);
        }

        if (GameSettings.AutoSave && (_saveElapsed += delta) >= 300)
        {
            _saveElapsed = 0;
            SaveAllState();
        }
        if (Input.IsActionJustPressed("escape"))
        {
            if (MainGameUi != null)
                MainGameUi.HandleEscape();
            else
                MouseOutGame();
        }
    }

    public bool TestChunkRoundTrip(Vector3I chunkPos)
    {
        var saver = new WorldSaver();
        return saver.TestRoundTrip(string.IsNullOrEmpty(WorldName) ? "Test" : WorldName, chunkPos);
    }

    /// <summary>Round-trip several chunks inside one region file and verify packed storage.</summary>
    public bool TestRegionBatchRoundTrip(string worldName, Vector3I originBlock, int chunkCount)
    {
        var saver = new WorldSaver();
        bool ok = saver.TestRegionBatchRoundTrip(worldName, originBlock, chunkCount);
        LastRegionBatchMilliseconds = saver.LastBatchRoundTripMilliseconds;
        LastRegionBatchChunkCount = saver.LastBatchRoundTripChunks;
        LastRegionFileCount = saver.LastRegionFileCount;
        LastLegacyChunkFileCount = saver.LastLegacyChunkFileCount;
        return ok;
    }

    public double LastRegionBatchMilliseconds { get; private set; }
    public int LastRegionBatchChunkCount { get; private set; }
    public int LastRegionFileCount { get; private set; }
    public int LastLegacyChunkFileCount { get; private set; }

    public bool IsHardmode => Persistence.IsHardmode;
    public int SkyIslandTopY => WorldFeatures.SkyIslandTopY;
    public int DungeonSurfaceY => WorldFeatures.DungeonSurfaceY;
    public int TempleSurfaceY => WorldFeatures.TempleSurfaceY;
    public int CorruptionSurfaceY => WorldFeatures.CorruptionSurfaceY;
    public int CrimsonSurfaceY => WorldFeatures.CrimsonSurfaceY;

    /// <summary>
    /// Evaluate Terraria-style housing near a 3D point using a voxel flood fill:
    /// the space must be fully enclosed by solid blocks/doors, contain a light source,
    /// a table/work bench, a chair, and have a door on its boundary.
    /// </summary>
    public bool CheckHousingNear(Vector3 center, float radius = 8.0f)
    {
        if (Terrain == null) return false;
        var tool = Terrain.GetVoxelTool();
        if (tool == null) return false;
        try
        {
            Vector3I ToCell(Vector3 world) => (Vector3I)Terrain.ToLocal(world).Floor();

            var doorCells = new HashSet<Vector3I>();
            foreach (var node in GetTree().GetNodesInGroup("placed_furniture"))
            {
                if (node is PlacedHouseItem f && GodotObject.IsInstanceValid(f) && f.FurnitureId == "WoodenDoor")
                    doorCells.Add(ToCell(f.GlobalPosition));
            }

            Vector3I centerCell = ToCell(center);
            Vector3I? seed = null;
            Vector3I[] seedOffsets = [Vector3I.Zero, Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];
            foreach (var off in seedOffsets)
            {
                Vector3I candidate = centerCell + off;
                if (tool.GetVoxel(candidate) == 0 && !doorCells.Contains(candidate))
                {
                    seed = candidate;
                    break;
                }
            }
            if (seed == null) return false;

            int maxHalfXZ = Math.Clamp(Mathf.RoundToInt(radius / Constants.BlockSize), 6, 16);
            const int maxHalfY = 8;
            const int maxInteriorCells = 700;
            var start = seed.Value;
            var visited = new HashSet<Vector3I> { start };
            var queue = new Queue<Vector3I>();
            queue.Enqueue(start);
            Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (visited.Count > maxInteriorCells) return false;
                foreach (var dir in dirs)
                {
                    var next = cur + dir;
                    bool solid = tool.GetVoxel(next) != 0;
                    if (solid || doorCells.Contains(next)) continue;
                    if (Math.Abs(next.X - start.X) > maxHalfXZ ||
                        Math.Abs(next.Z - start.Z) > maxHalfXZ ||
                        Math.Abs(next.Y - start.Y) > maxHalfY)
                        return false; // open to the outside / too large to be a valid room
                    if (!visited.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }
            if (visited.Count < 12) return false;

            bool hasLight = false, hasSurface = false, hasChair = false, hasDoor = false;
            foreach (var node in GetTree().GetNodesInGroup("placed_torch"))
            {
                if (node is Node3D n && GodotObject.IsInstanceValid(n) && visited.Contains(ToCell(n.GlobalPosition)))
                    hasLight = true;
            }
            foreach (var node in GetTree().GetNodesInGroup("placed_station"))
            {
                if (node is PlacedStation st && GodotObject.IsInstanceValid(st) && st.StationId == "WorkBench" &&
                    visited.Contains(ToCell(st.GlobalPosition)))
                    hasSurface = true;
            }
            foreach (var node in GetTree().GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem f || !GodotObject.IsInstanceValid(f)) continue;
                Vector3I cell = ToCell(f.GlobalPosition);
                if (f.FurnitureId == "WoodenTable" && visited.Contains(cell)) hasSurface = true;
                if (f.FurnitureId == "WoodenChair" && visited.Contains(cell)) hasChair = true;
                if (f.FurnitureId == "WoodenDoor")
                {
                    foreach (var dir in dirs)
                        if (visited.Contains(cell + dir)) { hasDoor = true; break; }
                }
            }
            bool hasWall = Walls != null && Walls.HasWallFacing(visited);
            return hasLight && hasSurface && hasChair && hasDoor && hasWall;
        }
        finally
        {
            tool.Dispose();
        }
    }

    public void SaveAllState()
    {
        if (Player != null && Player.Profile != null && !string.IsNullOrEmpty(Player.PlayerName) && Player.PlayerName != "guest")
        {
            try
            {
                new PlrFile().Save(Player.PlayerName, Player);
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[Main] Failed to auto-save player '{Player.PlayerName}': {ex.Message}");
            }
        }
        if (!string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
    }

    public void SaveAndExitToMenu()
    {
        SaveAllState();
        MouseOutGame();
        GetTree().ChangeSceneToFile("res://src/ui/start_game/start_game.tscn");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            // Save while the scene tree (and its node groups) is still intact.
            SaveAllState();
        }
    }

    public override void _ExitTree()
    {
        // Children leave the tree (and their groups) before the parent's _ExitTree runs,
        // so saving here would overwrite world_state.json with empty container lists.
        // Explicit SaveAndExitToMenu, autosave and close-request notifications persist state.
        base._ExitTree();
        MouseOutGame();
    }

    public void MouseInGame()
    {
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    private void MouseOutGame()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}
