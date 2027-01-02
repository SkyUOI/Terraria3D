using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using System;
using Terraria3D.achievements;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using System.Text.Json.Serialization;
using System.Linq;
using System.Threading.Tasks;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.ui.main_game_ui;
using Terraria3D.world;

namespace Terraria3D;

public partial class Main : Node3D
{
    static string _worldPath = "Test";
    public static string SelectedWorldName { get; set; } = string.Empty;
    /// <summary>When set by StartGame during vanilla world entry loading, Main defers
    /// showing HUD and capturing mouse until spawn chunks &amp; collision are ready.</summary>
    public static bool DeferEntryActivation { get; set; }
    private bool _entryDeferred;
    public string WorldName { get; set; }
    /// <summary>Human-readable world name (host world name for isolated client cache worlds).</summary>
    public string WorldDisplayName { get; set; } = string.Empty;
    public uint WorldSeed { get; private set; }
    public void SetWorldSeed(uint seed) => WorldSeed = seed;
    public string WorldSize { get; set; } = "Medium";
    public string WorldDifficulty { get; set; } = "Classic";
    public void SetWorldDifficulty(string difficulty)
    {
        WorldDifficulty = string.IsNullOrEmpty(difficulty) ? "Classic" : difficulty;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.SyncAccessorySlotUsability();
    }
    public bool IsExpertOrMaster => WorldDifficulty is "Expert" or "Master";
    public float CustomRespawnSeconds { get; set; } = -1f;
    public float CustomBossRespawnSeconds { get; set; } = -1f;

    public void ApplyRespawnTimeConfig(float normalSeconds, float bossSeconds)
    {
        CustomRespawnSeconds = normalSeconds < 0f ? -1f : normalSeconds;
        CustomBossRespawnSeconds = bossSeconds < 0f ? -1f : bossSeconds;
        if (Player is { IsDead: true })
        {
            float applicable = Player.LastDeathWasBossFight ? CustomBossRespawnSeconds : CustomRespawnSeconds;
            if (applicable >= 0f)
                Player.ClampActiveRespawnTimer(applicable);
        }
    }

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
    private WorldSaver? _terrainSaver;
    private bool _pendingJoinAfterTerrain;
    private string _pendingJoinAddress = string.Empty;
    private int _pendingJoinPort = net.MultiplayerManager.DefaultPort;
    private readonly DayCycle _cycle = new() { Name = "DayCycle" };
    public DayCycle DayCycleNode => _cycle;
    public SoundManager SoundManagerNode { get; private set; } = null!;
    public MiningSystem MiningSystem { get; private set; } = null!;
    public FluidSystem FluidSystem { get; private set; } = null!;
    public MossConversionSystem MossSystem { get; private set; } = null!;
    public HerbGrowthSystem Herbs { get; private set; } = null!;
    public TreeGrowthSystem Trees { get; private set; } = null!;
    public ThornHazardSystem Thorns { get; private set; } = null!;
    public WallSystem Walls { get; private set; } = null!;
    public PropLodSystem PropLod { get; private set; } = null!;
    private NaturalJungleWallStreamer _naturalWalls = null!;
    public LightingSystem Lighting { get; private set; } = null!;
    public DontStarveDarknessSystem DontStarveDarkness { get; private set; } = null!;
    public WorldSpatialIndex SpatialIndex { get; } = new();
    public GraveyardSystem Graveyard { get; private set; } = null!;
    public WorldPaintOverlay PaintOverlay { get; private set; } = null!;
    public WorldEventManager WorldEvents { get; private set; } = null!;
    public TorchGodEventManager TorchGod { get; private set; } = null!;
    public WiringSystem Wiring { get; private set; } = null!;
    public FishingSystem Fishing { get; private set; } = null!;
    public net.MultiplayerManager Network { get; private set; } = null!;
    public VoxelTerrainMultiplayerSynchronizer? VoxelSync { get; private set; }
    public WorldPersistence Persistence { get; } = new();
    public WorldSiteStreamer SiteStreamer { get; } = new();
    public float WorldTime => (float)_cycle.Minutes;
    public bool IsNight => _cycle.IsNight;
    public string FormattedTime => _cycle.FormattedClock;

    public VoxelTerrain Terrain => SpawnManager.Terrain;

    public override void _EnterTree()
    {
        // Register block models and seed the noise before the terrain requests chunks.
        ModLoader.Initialize();
        EnsureRegistriesWired();
        string targetWorld = !string.IsNullOrEmpty(SelectedWorldName)
            ? SelectedWorldName
            : (!string.IsNullOrEmpty(WorldName) ? WorldName : _worldPath);
        SelectedWorldName = string.Empty;
        WorldFile.LoadOrCreate(targetWorld, this);
        if (string.IsNullOrEmpty(WorldDisplayName)) WorldDisplayName = WorldName;
        Generator.PinSharedInstance(Terrain.Generator);
        if (WorldPlan.IsBounded)
            Terrain.Bounds = WorldPlan.GetVoxelTerrainBounds();
        Terrain.Scale = Vector3.One * Constants.BlockSize;
        SpawnManager.EntitiesContainer = Entities;
        AttachTerrainStream();
    }

    /// <summary>
    /// Attach the persistent voxel chunk stream before the terrain starts streaming.
    /// Without a stream, VoxelTerrain re-runs the generator every time a chunk is
    /// unloaded and loaded again, erasing player edits (mined/built blocks).
    /// Isolated multiplayer client caches stay host-authoritative and are not persisted locally.
    /// </summary>
    private void AttachTerrainStream()
    {
        if (Terrain == null || string.IsNullOrEmpty(WorldName)) return;
        if (WorldFile.IsClientCacheName(WorldName)) return;
        _terrainSaver = new WorldSaver { WorldName = WorldName };
        _terrainSaver.Prepare();
        Terrain.Stream = _terrainSaver;
    }

    /// <summary>Player name passed from the start screen. Set before changing scene.</summary>
    public static string SelectedPlayerName { get; set; } = string.Empty;

    public int TerrainChunkLoadCount { get; private set; }
    private Callable _onTerrainBlockLoadedCallable;

    private void OnTerrainBlockLoaded(Vector3I _) => TerrainChunkLoadCount++;

    public override void _Ready()
    {
        base._Ready();
        EnsureVoxelMultiplayerSynchronizer();
        if (Terrain != null)
        {
            _onTerrainBlockLoadedCallable = Callable.From<Vector3I>(OnTerrainBlockLoaded);
            if (!Terrain.IsConnected("block_loaded", _onTerrainBlockLoadedCallable))
                Terrain.Connect("block_loaded", _onTerrainBlockLoadedCallable);
        }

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

        PaintOverlay = new WorldPaintOverlay { Name = "WorldPaintOverlay" };
        AddChild(PaintOverlay);

        SoundManagerNode = new SoundManager { Name = "SoundManager" };
        AddChild(SoundManagerNode);
        MiningSystem = new MiningSystem { Name = "MiningSystem" };
        AddChild(MiningSystem);
        FluidSystem = new FluidSystem { Name = "FluidSystem", MainScene = this };
        AddChild(FluidSystem);
        MossSystem = new MossConversionSystem { Name = "MossConversionSystem", MainScene = this };
        AddChild(MossSystem);
        Herbs = new HerbGrowthSystem { Name = "HerbGrowthSystem", MainScene = this };
        AddChild(Herbs);
        Trees = new TreeGrowthSystem { Name = "TreeGrowthSystem", MainScene = this };
        AddChild(Trees);
        Thorns = new ThornHazardSystem { Name = "ThornHazardSystem", MainScene = this };
        AddChild(Thorns);
        Walls = new WallSystem { Name = "WallSystem", MainScene = this };
        AddChild(Walls);
        PropLod = new PropLodSystem { Name = "PropLodSystem", MainScene = this };
        Terrain.AddChild(PropLod);
        _naturalWalls = new NaturalJungleWallStreamer();
        Lighting = new LightingSystem { Name = "LightingSystem", MainScene = this };
        AddChild(Lighting);
        Graveyard = new GraveyardSystem { Name = "GraveyardSystem", MainScene = this };
        AddChild(Graveyard);
        WorldEvents = new WorldEventManager { Name = "WorldEventManager", MainScene = this, Cycle = _cycle };
        AddChild(WorldEvents);
        DontStarveDarkness = new DontStarveDarknessSystem { Name = "DontStarveDarknessSystem", MainScene = this };
        AddChild(DontStarveDarkness);
        TorchGod = new TorchGodEventManager { Name = "TorchGodEventManager", MainScene = this };
        AddChild(TorchGod);
        Wiring = new WiringSystem { Name = "WiringSystem", MainScene = this };
        AddChild(Wiring);
        Fishing = new FishingSystem { Name = "FishingSystem" };
        AddChild(Fishing);
        Network = new net.MultiplayerManager { Name = "MultiplayerManager", MainScene = this, Player = Player };
        AddChild(Network);
        Network.LocalDisplayName = string.IsNullOrWhiteSpace(Player.PlayerName) || Player.PlayerName == "guest"
            ? TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString() : Player.PlayerName;

        EnsureStarterWaterPond();
        _entryDeferred = DeferEntryActivation;
        DeferEntryActivation = false;
        if (_entryDeferred)
        {
            if (MainGameUi != null)
                MainGameUi.Visible = false;
        }
        else
        {
            MouseInGame();
        }
        AchievementManager.Load();
        Persistence.Load(WorldName, this);
        EnsureTempleTraps();
        EnsureTempleLockedDoor();
        EnsureOceanCoral();
        AnglerQuestSystem.Load(this);
        TaxCollectorSystem.Load(this);
        Player.PrepareSpawn();
        Player.TryApplyBedSpawnPoint();
        SpawnVanillaStarterNpcs();
        InitializeBartenderEncounter();
        EnsureFloatingIslandChest();
        EnsureStructureDecorations();
        EnsureNaturalSunflowers();
        EnsurePots();
        EnsureNaturalSkyIslandWalls();
        EnsureNaturalDungeonEntranceDetails();
        EnsureNotTheBeesHiveWalls();
        EnsureNotTheBeesMushroomWalls();
        EnsureNotTheBeesStructureWalls();
        EnsureRemixWallConversion();
        EnsureSpecialSeedDungeonPaint();
        EnsureSpecialSeedAshLavaPockets();
        RefreshPlanteraBulbs();
        RefreshCelestialPillars();
        // Vanilla Main.cs townNPC spawn condition: NPC.downedFrost && Main.xMas.
        TrySpawnSantaClausIfEligible();
        Persistence.ApplyNpcStates(this);
        SiteStreamer.Reset();
        SiteStreamer.MarkCoreRegionMaterialized();
        if (!string.IsNullOrEmpty(WorldName) &&
            Network is not { IsClient: true } &&
            !File.Exists(WorldPersistence.GetStatePath(WorldName)))
        {
            Persistence.Save(WorldName, this);
        }
        MainGameUi.InventoryUI.Player = Player;
        MainGameUi.BindWorldSystems(_cycle, WorldEvents);
        if (MainGameUi?.CommandService?.Store?.World is { } worldCfg)
            ApplyRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);

        if (net.ServerRuntime.IsServerMode)
        {
            StartDedicatedServerRuntime();
            return;
        }

        if (net.MultiplayerManager.TryConsumePending(out bool pendingHost, out int pendingPort, out string pendingAddress))
        {
            Player.Team = net.MultiplayerManager.SessionTeam;
            if (pendingHost)
            {
                Network.ConfigureServer(net.MultiplayerManager.SessionHostPassword,
                    net.MultiplayerManager.SessionHostMaxPlayers, net.MultiplayerManager.SessionHostMotd,
                    net.MultiplayerManager.SessionHostBanList, net.MultiplayerManager.SessionHostSecure);
                if (net.MultiplayerManager.SessionHostNoUpnp)
                    GD.Print("[Multiplayer] UPnP disabled by -noupnp");
                Network.ServerAutoShutdown = net.MultiplayerManager.SessionHostAutoShutdown;
                if (net.MultiplayerManager.SessionHostAutoShutdown)
                    Network.AutoShutdownRequested += () => Callable.From(() => DisconnectAndReturnToMenu()).CallDeferred();
                Network.HostServer(pendingPort, net.MultiplayerManager.SessionHostMaxPlayers);
                Network.HostChatHandler = MainGameUi.CommandService.TryHandleHostPeerChat;
                if (net.MultiplayerManager.SessionHostRollbacksToKeep >= 0 &&
                    !string.IsNullOrEmpty(WorldName))
                    net.WorldRollbackManager.Rotate(WorldName, net.MultiplayerManager.SessionHostRollbacksToKeep);
            }
            else
            {
                // Join after the local world has generated its spawn collision so the
                // client player settles before the authoritative host stream takes over.
                _pendingJoinAfterTerrain = true;
                _pendingJoinAddress = pendingAddress;
                _pendingJoinPort = pendingPort;
            }
        }
    }

    private void StartDedicatedServerRuntime()
    {
        var options = net.ServerRuntime.Options;
        string banList = string.IsNullOrWhiteSpace(net.ServerRuntime.ResolvedBanListPath)
            ? options.BanList : net.ServerRuntime.ResolvedBanListPath;
        Network.ConfigureServer(options.Password, options.MaxPlayers, options.Motd, banList, options.Secure);
        Network.ServerAutoShutdown = options.AutoShutdown;
        var err = Network.HostServer(options.Port, options.MaxPlayers);
        if (err != Error.Ok)
            GD.PushError($"[Server] Failed to listen on port {options.Port}: {err}");
        // Vanilla Netplay.ServerLoopStart -> OpenPort (dedicated server only, disabled by -noupnp).
        net.UpnpPortForwarding.OpenPort(this, options.Port, !options.NoUpnp);
        Network.HostChatHandler = MainGameUi.CommandService.TryHandleHostPeerChat;
        if (options.WorldRollbacksToKeep >= 0 && !string.IsNullOrEmpty(WorldName))
            net.WorldRollbackManager.Rotate(WorldName, options.WorldRollbacksToKeep);
        var session = new net.ServerSession { Name = "ServerSession", MainScene = this };
        AddChild(session);
        if (MainGameUi != null) MainGameUi.Visible = false;
    }

    /// <summary>Disconnect from any multiplayer session and return to the title screen.</summary>
    public void DisconnectAndReturnToMenu(bool save = true)
    {
        Network?.Disconnect();
        if (save) SaveAllState();
        MouseOutGame();
        GetTree()?.ChangeSceneToFile("res://src/ui/start_game/start_game.tscn");
    }

    /// <summary>Read a voxel model id (0 = Air) for multiplayer and integration diagnostics.</summary>
    public int GetVoxelModel(Vector3I voxelPos)
    {
        if (Terrain == null) return 0;
        using var tool = Terrain.GetVoxelTool();
        return tool == null ? 0 : (int)tool.GetVoxel(voxelPos);
    }

    /// <summary>Base block ID of the voxel at a cell, including hammered shape variants.</summary>
    public string GetVoxelBlockId(Vector3I voxelPos) => Blocks.Id(GetVoxelModel(voxelPos));

    /// <summary>Hammer shape of the voxel at a cell (0=flat/full, 1=half, 2..5=slopes 1..4).</summary>
    public int GetVoxelShape(Vector3I voxelPos) => Blocks.ShapeOf(GetVoxelModel(voxelPos));

    /// <summary>Resolve a block ID to its base voxel model ID for tests and world systems.</summary>
    public int GetBlockModel(string blockId) => Blocks.Model(blockId);
    public int GetBlockFrameVariantModel(string blockId, int frameKind) =>
        Blocks.FrameVariantModel(blockId, (TileFrameKind)frameKind);
    public int GetBlockFrameKind(int model) => (int)Blocks.FrameKindOf(model);

    public bool IsCuttableModelForTest(int model) => Blocks.IsCuttableModel(model);

    public bool HasRecordedVoxelEditForTest(Vector3I voxelPos) =>
        Persistence?.HasRecordedVoxelEdit(voxelPos) ?? false;

    /// <summary>Test helper: write a generated-palette block directly into the loaded terrain.</summary>
    public void SetVoxelForTest(Vector3I voxelPos, string blockId)
    {
        if (Terrain == null) return;
        int model = Blocks.Model(blockId);
        if (model <= 0) return;
        using var tool = Terrain.GetVoxelTool();
        tool?.SetVoxel(voxelPos, (ulong)model);
        MossSystem?.NotifyBlockChanged(voxelPos, model);
        Trees?.NotifyBlockChanged(voxelPos, model);
    }

    public int GetBlockModel(string blockId, int shape) => Blocks.Model(blockId, shape);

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
        FluidSystem.AddVolume("ForestPond", NotTheBeesWaterType(WorldFeatures.PondCenterX), center, size);
        EnsureWorldFluidBodies();
    }

    /// <summary>
    /// Vanilla ocean coral cheap tiles (tile 81 -> Coral item 275): deterministic harvestable
    /// coral models along both seabeds, restored on load unless that site was harvested.
    /// </summary>
    public void EnsureOceanCoral()
    {
        if (Terrain == null || GetTree() == null) return;
        var existing = new HashSet<Vector3I>();
        foreach (Node node in GetTree().GetNodesInGroup(OceanCoralNode.GroupName))
        {
            if (node is OceanCoralNode coral && coral.GetParent() == this && !coral.IsQueuedForDeletion())
                existing.Add(coral.VoxelPos);
        }
        foreach (var site in OceanCoralSites.Build())
        {
            if (existing.Contains(site.VoxelPos) || Persistence.IsCoralHarvested(site.VoxelPos)) continue;
            AddChild(new OceanCoralNode
            {
                Name = $"OceanCoral_{site.VoxelPos.X}_{site.VoxelPos.Y}_{site.VoxelPos.Z}",
                VoxelPos = site.VoxelPos,
                Variant = site.Variant,
                Position = Terrain.ToGlobal((Vector3)site.VoxelPos + new Vector3(0.5f, 0f, 0.5f)),
            });
        }
    }

    public OceanCoralNode? OceanCoralAt(Vector3I voxelPos)
    {
        if (GetTree() == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup(OceanCoralNode.GroupName))
        {
            if (node is OceanCoralNode coral && coral.GetParent() == this &&
                !coral.IsQueuedForDeletion() && coral.VoxelPos == voxelPos)
                return coral;
        }
        return null;
    }

    public int ExpectedOceanCoralCount => OceanCoralSites.TotalSites;
    public int NaturalOceanCoralCount => GetTree()?.GetNodesInGroup(OceanCoralNode.GroupName).Count ?? 0;
    public bool IsCoralHarvested(Vector3I voxelPos) => Persistence.IsCoralHarvested(voxelPos);

    /// <summary>Toggle Party Girl's Otherworld music swap for regression tests.</summary>
    public bool TogglePartyGirlMusicSwapForTest() => PartyGirlMusicSwap.Toggle(this);

    internal static FluidType NotTheBeesWaterTypeInternal(int centerX) => NotTheBeesWaterType(centerX);

    private static FluidType NotTheBeesWaterType(int centerX)
    {
        if (!WorldPlan.NotTheBeesWorld) return FluidType.Water;
        int absX = Math.Abs(centerX);
        if (absX <= WorldFeatures.NotTheBeesCentralWaterHalfWidth) return FluidType.Water;
        // Remix+NotBees: vanilla NotTheBees skips the outer 1/7 strips (oceans both sides
        // stay Water); non-central lobes inside the central strip (SkyLake1) become Honey.
        if (WorldPlan.RemixTerrainActive)
        {
            if (absX >= WorldPlan.RemixOuterEvilStripMinAbsX) return FluidType.Water;
            return FluidType.Honey;
        }
        // Vanilla NotTheBees preserves water in the Dungeon-side ocean/coast; the opposite
        // ocean outside the central 20% converts to honey.
        if (WorldPlan.IsInNotTheBeesDungeonSideOceanCoast(centerX)) return FluidType.Water;
        return FluidType.Honey;
    }

    private void EnsureWorldFluidBodies()
    {
        if (Terrain == null || FluidSystem == null) return;

        // Floating Sky Lake water basins (CloudLake 1 & 2). Not the Bees converts
        // non-central/non-ocean water tiles to Honey (WorldGen.NotTheBees).
        int slx = WorldFeatures.SkyLakeCenterX, slz = WorldFeatures.SkyLakeCenterZ;
        int slTop = WorldFeatures.SkyLakeTopY;
        FluidType skyLake1Type = NotTheBeesWaterType(slx);
        FluidSystem.AddVolume("SkyLake", skyLake1Type,
            Terrain.ToGlobal(new Vector3(slx + 0.5f, slTop - 1.5f, slz + 0.5f)),
            new Vector3(13f * Constants.BlockSize - 0.12f, 3f * Constants.BlockSize - 0.06f, 9f * Constants.BlockSize - 0.12f));
        int sl2x = WorldPlan.SkyLake2X, sl2z = WorldPlan.SkyLake2Z;
        int sl2Top = WorldFeatures.SkyLake2TopY;
        FluidType skyLake2Type = NotTheBeesWaterType(sl2x);
        FluidSystem.AddVolume("SkyLake2", skyLake2Type,
            Terrain.ToGlobal(new Vector3(sl2x + 0.5f, sl2Top - 1.5f, sl2z + 0.5f)),
            new Vector3(13f * Constants.BlockSize - 0.12f, 3f * Constants.BlockSize - 0.06f, 9f * Constants.BlockSize - 0.12f));

        var extraLakes = WorldPlan.ExtraSkyLakes;
        var extraLakeTops = WorldFeatures.ExtraSkyLakeTopYs;
        for (int i = 0; i < extraLakes.Count && i < extraLakeTops.Count; i++)
        {
            var site = extraLakes[i];
            FluidSystem.AddVolume(site.Key, NotTheBeesWaterType(site.X),
                Terrain.ToGlobal(new Vector3(site.X + 0.5f, extraLakeTops[i] - 1.5f, site.Z + 0.5f)),
                new Vector3(13f * Constants.BlockSize - 0.12f, 3f * Constants.BlockSize - 0.06f, 9f * Constants.BlockSize - 0.12f));
        }

        // Underground Jungle Beehive honey pool (HiveBiome).
        int hx = WorldFeatures.HiveCenterX, hz = WorldFeatures.HiveCenterZ, hcy = WorldFeatures.HiveCenterY;
        FluidSystem.AddVolume("JungleHiveHoney", FluidType.Honey,
            Terrain.ToGlobal(new Vector3(hx + 0.5f, hcy - 5.2f, hz + 0.5f)),
            new Vector3(11f * Constants.BlockSize - 0.12f, 2.6f * Constants.BlockSize - 0.06f, 11f * Constants.BlockSize - 0.12f));

        // Deep West & East Ocean basins (24-block-deep water down to the seabed) scaled to world size.
        // Remix relocates the whole surface/ocean band to the compressed surface layer depth.
        float oceanWaterLevel = WorldPlan.RemixTerrainActive
            ? WorldPlan.RemixOceanWaterLevelY : WorldPlan.OceanWaterLevelY;
        float oceanSeabed = WorldPlan.RemixTerrainActive
            ? WorldPlan.RemixOceanSeabedFloorY : WorldPlan.OceanSeabedFloorY;
        float oceanHalfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : WorldPlan.MacroHalfZ + 12;
        float oceanInnerX = WorldPlan.OceanWaterStartX;
        float oceanOuterX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX + 84f;
        float oceanSpanX = Math.Max(24f, oceanOuterX - oceanInnerX);
        float oceanCenterX = oceanInnerX + oceanSpanX * 0.5f;
        float oceanWidth = oceanSpanX * Constants.BlockSize;
        float oceanHeight = (oceanWaterLevel - oceanSeabed + 1) * Constants.BlockSize;
        float oceanCenterY = (oceanWaterLevel + oceanSeabed) * 0.5f;
        float oceanDepthZ = oceanHalfZ * 2f * Constants.BlockSize;
        FluidType westOceanType = NotTheBeesWaterType(-(int)oceanCenterX);
        FluidType eastOceanType = NotTheBeesWaterType((int)oceanCenterX);
        FluidSystem.AddVolume("WestOcean", westOceanType,
            Terrain.ToGlobal(new Vector3(-oceanCenterX, oceanCenterY, 0f)),
            new Vector3(oceanWidth, oceanHeight, oceanDepthZ));
        FluidSystem.AddVolume("EastOcean", eastOceanType,
            Terrain.ToGlobal(new Vector3(oceanCenterX, oceanCenterY, 0f)),
            new Vector3(oceanWidth, oceanHeight, oceanDepthZ));
        if (WorldPlan.IsBounded && !WorldPlan.RemixTerrainActive)
        {
            float innerWorldX = oceanInnerX * Constants.BlockSize;
            float outerWorldX = oceanOuterX * Constants.BlockSize;
            float waterTopWorldY = Terrain.ToGlobal(new Vector3(0f, oceanCenterY, 0f)).Y + oceanHeight * 0.5f;
            float seabedTopWorldY = Terrain.ToGlobal(new Vector3(0f, oceanSeabed + 1f, 0f)).Y;
            float halfWorldZ = oceanHalfZ * Constants.BlockSize;
            FluidSystem.AddOceanHorizonExtension(
                "WestOcean", westOceanType, -1, innerWorldX, outerWorldX, waterTopWorldY, seabedTopWorldY, halfWorldZ);
            FluidSystem.AddOceanHorizonExtension(
                "EastOcean", eastOceanType, 1, innerWorldX, outerWorldX, waterTopWorldY, seabedTopWorldY, halfWorldZ);
        }

        // Underworld Lava Sea beneath the primary Ruined Obsidian Fortress.
        // Vanilla FinishRemixWorld drains liquids in the central Underworld band
        // (voxel X -43..44 on the macro map), so Remix worlds only keep the part of
        // the fortress sea outside that cleared band.
        int hfx = WorldFeatures.HellFortCenterX, hfz = WorldFeatures.HellFortCenterZ;
        int hfFloor = WorldFeatures.HellFortFloorY;
        void AddUnderworldLava(string name, float minLocalX, float maxLocalX)
        {
            float widthBlocks = maxLocalX - minLocalX;
            if (widthBlocks <= 0.01f) return;
            FluidSystem.AddVolume(name, FluidType.Lava,
                Terrain.ToGlobal(new Vector3((minLocalX + maxLocalX) * 0.5f, hfFloor - 5.5f, hfz + 0.5f)),
                new Vector3(widthBlocks * Constants.BlockSize, 5f * Constants.BlockSize, 64f * Constants.BlockSize));
        }
        float lavaHalfSpan = WorldPlan.IsBounded
            ? Math.Max(56f, WorldPlan.BoundHalfX - 12f)
            : 96f;
        float lavaMinX = Math.Min(hfx + 0.5f - 36f, -lavaHalfSpan);
        float lavaMaxX = Math.Max(hfx + 0.5f + 36f, lavaHalfSpan);
        if (!WorldPlan.RemixTerrainActive)
        {
            AddUnderworldLava("UnderworldLava", lavaMinX, lavaMaxX);
        }
        else
        {
            float clearStart = WorldFeatures.RemixCentralClearMinX;
            float clearEnd = WorldFeatures.RemixCentralClearMaxX + 1f;
            if (lavaMinX < clearStart)
                AddUnderworldLava("UnderworldLavaWest", lavaMinX, Math.Min(lavaMaxX, clearStart));
            if (lavaMaxX > clearEnd)
                AddUnderworldLava("UnderworldLava", Math.Max(lavaMinX, clearEnd), lavaMaxX);
        }
    }

    // WorldGen.GetDungeonLootAndChestStyle 0..7 cycle lives in DungeonRegularChestRules.
    // WorldGen.AddBuriedChest surface chest primary pool: num15 = genRand.Next(11).
    private static readonly string[] SurfaceChestPrimaryPool =
    [
        "Spear", "Blowpipe", "WoodenBoomerang", "Aglet", "ClimbingClaws", "Umbrella",
        "CordageGuide", "WandOfSparking", "Radar", "PortableStool", "PoisonBarb",
    ];

    private static string PickVanillaLoot(int seed, uint salt, params string[] pool) =>
        pool[(int)(WorldPlan.HashSeed(seed, salt) % (uint)pool.Length)];

    private static string PickVanillaLoot(uint salt, params string[] pool) =>
        PickVanillaLoot(WorldPlan.Seed, salt, pool);

    internal static string DungeonChestPrimaryForStyle(int style) =>
        DungeonRegularChestRules.PrimaryItemForStyle(style, WorldPlan.RemixTerrainActive);

    public string DungeonChestPrimaryForStyleForTest(int style) => DungeonChestPrimaryForStyle(style);

    internal static string SurfaceChestPrimaryForSeed(int seed, int chest) => chest switch
    {
        0 => PickVanillaLoot(seed, 0x5101u, SurfaceChestPrimaryPool),
        1 => PickVanillaLoot(seed, 0x5102u, SurfaceChestPrimaryPool),
        2 => PickVanillaLoot(seed, 0x5103u, SurfaceChestPrimaryPool),
        _ => string.Empty,
    };

    public string SurfaceChestPrimaryForTest(int seed, int chest) => SurfaceChestPrimaryForSeed(seed, chest);

    // WorldGen.AddBuriedChest secondary gates:
    // - chestStyle 32 (Glowing Mushroom): flag7 && genRand.Next(3) == 0 spawns 4779/4780/4781.
    // - Underworld Shadow Chests (flag8): genRand.Next(5) == 0 spawns 5010 Treasure Magnet.
    // - Dungeon chests (flag9 && !flag10): genRand.Next(4) == 0 spawns 6156 Silver Bracer.
    // - Living Tree chests (flag6, chestStyle 12): Next(3) == 0 -> 5629 AcornSlingshot;
    //   Next(6) == 0 then Next(2) -> 4429 SunflowerMinecart / 4427 LadybugMinecart;
    //   Next(3) != 0 -> 5528 TheRunicPixie.
    internal static bool MushroomChestVanityForSeed(int seed, int chest) =>
        chest == 0 && WorldPlan.HashSeed(seed, 0x32A1u) % 3u == 0u;

    internal static bool ShadowChestTreasureMagnetForSeed(int seed, int chest) =>
        chest == 0 && WorldPlan.HashSeed(seed, 0x4A01u) % 5u == 0u;

    internal static bool DungeonChestSilverBracerForSeed(int seed, int wing) =>
        wing is >= 0 and <= 2 && WorldPlan.HashSeed(seed, 0x6156u + (uint)wing * 131u) % 4u == 0u;

    internal static bool LivingTreeAcornSlingshotForSeed(int seed) =>
        WorldPlan.HashSeed(seed, 0x5629u) % 3u == 0u;

    internal static bool LivingTreeRunicPixieForSeed(int seed) =>
        WorldPlan.HashSeed(seed, 0x5528u) % 3u != 0u;

    internal static string LivingTreeMinecartForSeed(int seed)
    {
        if (WorldPlan.HashSeed(seed, 0x4427u) % 6u != 0u) return string.Empty;
        return WorldPlan.HashSeed(seed, 0x4429u) % 2u == 0u ? "SunflowerMinecart" : "LadybugMinecart";
    }

    public bool MushroomChestVanityForTest(int seed, int chest) => MushroomChestVanityForSeed(seed, chest);
    public bool ShadowChestTreasureMagnetForTest(int seed, int chest) => ShadowChestTreasureMagnetForSeed(seed, chest);
    public bool DungeonChestSilverBracerForTest(int seed, int wing) => DungeonChestSilverBracerForSeed(seed, wing);
    public bool LivingTreeAcornSlingshotForTest(int seed) => LivingTreeAcornSlingshotForSeed(seed);
    public bool LivingTreeRunicPixieForTest(int seed) => LivingTreeRunicPixieForSeed(seed);
    public string LivingTreeMinecartForTest(int seed) => LivingTreeMinecartForSeed(seed);

    private void EnsureFloatingIslandChest()
    {
        if (Terrain == null) return;
        var existing = new HashSet<string>();
        foreach (var n in GetTree().GetNodesInGroup("placed_chest"))
            if (n is PlacedChest c) existing.Add(c.ChestKey);
        if (Persistence != null) existing.UnionWith(Persistence.HarvestedStructureChests);

        // Vanilla Skyware Chests: 1 primary item per island (Starfury / ShinyRedBalloon / LuckyHorseshoe)
        // + SkyMill crafting station + vanilla consumables/coins (never boss drops).
        var islands = new List<(string Key, int X, int Z, int Top, string Primary)>
        {
            ("Skyware", WorldFeatures.SkyIslandCenterX, WorldFeatures.SkyIslandCenterZ, WorldFeatures.SkyIslandTopY, "Starfury"),
            ("Skyware2", WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z, WorldFeatures.SkyIsland2TopY, "ShinyRedBalloon"),
            ("Skyware3", WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z, WorldFeatures.SkyIsland3TopY, "LuckyHorseshoe"),
        };
        var extraIslands = WorldPlan.ExtraSkyIslands;
        var extraTops = WorldFeatures.ExtraSkyIslandTopYs;
        for (int i = 0; i < extraIslands.Count && i < extraTops.Count; i++)
        {
            var site = extraIslands[i];
            islands.Add((site.Key, site.X, site.Z, extraTops[i], site.PrimaryLoot));
        }
        foreach (var isl in islands)
        {
            if (existing.Contains(isl.Key)) continue;
            AddStructureChest(isl.Key, new Vector3I(isl.X, isl.Top + 1, isl.Z),
                (isl.Primary, 1), ("SkyMill", 1), ("RecallPotion", 3), ("GoldCoin", 5));
            AddStructureTorch(new Vector3I(isl.X - 1, isl.Top + 2, isl.Z - 2), Vector3I.Back);
            AddStructureTorch(new Vector3I(isl.X + 1, isl.Top + 2, isl.Z - 2), Vector3I.Back);
        }
    }

    /// <summary>
    /// Natural Lihzahrd Temple trap mechanisms (WorldGen tile 135 style 6 plate + tile 137
    /// styles 1..4 Super Dart / Flame / Spiky Ball / Spear traps) wired together in the
    /// Golem chamber. Seeded once per world; mined devices are recorded so they never respawn.
    /// </summary>
    /// <summary>Bottom-left voxel anchor of the natural locked Lihzahrd Door at the temple entrance.</summary>
    public static Vector3I TempleLockedDoorSite =>
        new(WorldFeatures.TempleCenterX - 12, WorldFeatures.TempleTopY - 9, WorldFeatures.TempleCenterZ);

    /// <summary>
    /// Vanilla Jungle Temple entrance locked door (Lihzahrd style locked tile 10, unlocked with
    /// TempleKey). Seeded once per world; removed/unlocked doors never respawn.
    /// </summary>
    public void EnsureTempleLockedDoor()
    {
        if (Terrain == null || Persistence == null || Persistence.NaturalTempleDoorSeeded) return;
        Vector3I site = TempleLockedDoorSite;
        foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || !GodotObject.IsInstanceValid(door) ||
                door.IsQueuedForDeletion() || door.VoxelPos != site) continue;
            if (door.FurnitureId == "LihzahrdDoor") door.ApplyDoorLocked(true);
            Persistence.NaturalTempleDoorSeeded = true;
            return;
        }
        var spawned = PlacedHouseItem.SpawnDoor(this, "LihzahrdDoor", site, false);
        if (spawned == null) return;
        spawned.ApplyDoorLocked(true);
        Persistence.NaturalTempleDoorSeeded = true;
    }

    public static (Vector3I Pos, string Type)[] GetTempleTrapSites()
    {
        int cx = WorldFeatures.TempleCenterX;
        int cz = WorldFeatures.TempleCenterZ;
        int floor = WorldFeatures.TempleTopY - 30;
        // Clear of the central Lihzahrd Altar dais and the structure chest at (+4, floor, +3),
        // whose 2x2 footprint occupies x+4..+6 / z+3..+5.
        return
        [
            (new Vector3I(cx, floor, cz + 2), "LihzahrdPressurePlate"),
            (new Vector3I(cx - 4, floor, cz), "SuperDartTrap"),
            (new Vector3I(cx + 4, floor, cz), "FlameTrap"),
            (new Vector3I(cx - 4, floor, cz - 4), "SpikyBallTrap"),
            (new Vector3I(cx + 4, floor, cz - 4), "SpearTrap"),
        ];
    }

    public string[] GetTempleTrapPositionsForTest() =>
        GetTempleTrapSites().Select(s => $"{s.Pos.X},{s.Pos.Y},{s.Pos.Z}").ToArray();

    public string[] GetTempleTrapTypesForTest() =>
        GetTempleTrapSites().Select(s => s.Type).ToArray();

    public bool IsTempleTrapHarvestedForTest(Vector3I pos) =>
        Persistence.IsWiringDeviceHarvested(pos);

    public static bool IsTempleTrapSite(Vector3I pos)
    {
        foreach (var (sitePos, _) in GetTempleTrapSites())
            if (sitePos == pos) return true;
        return false;
    }

    public static bool IsDetonatorSite(Vector3I pos) => pos == WorldSpecialRules.DetonatorSite;
    public bool IsDetonatorHarvestedForTest(Vector3I pos) =>
        Persistence != null && Persistence.IsWiringDeviceHarvested(pos);

    public void EnsureTempleTraps()
    {
        if (Terrain == null || Wiring == null || Persistence.NaturalTempleWiringSeeded) return;
        var sites = GetTempleTrapSites();
        foreach (var (pos, type) in sites)
        {
            if (Persistence.IsWiringDeviceHarvested(pos)) continue;
            if (string.IsNullOrEmpty(Wiring.GetDeviceTypeAt(pos)))
                Wiring.PlaceDeviceColor(pos, type, WiringSystem.WireRed);
        }
        // Red wire bus one cell above the floor connects the Lihzahrd Pressure Plate to all
        // four traps (same-cell wire is placed by PlaceDeviceColor; vertical step connects it).
        var plate = sites[0].Pos;
        var busY = plate.Y + 1;
        Wiring.PlaceWireColor(new Vector3I(plate.X, busY, plate.Z), WiringSystem.WireRed);
        for (int i = 1; i < sites.Length; i++)
        {
            if (Persistence.IsWiringDeviceHarvested(sites[i].Pos)) continue;
            var target = sites[i].Pos;
            int stepX = Math.Sign(target.X - plate.X);
            for (int x = plate.X; ; x += stepX)
            {
                Wiring.PlaceWireColor(new Vector3I(x, busY, plate.Z), WiringSystem.WireRed);
                if (x == target.X) break;
            }
            int stepZ = Math.Sign(target.Z - plate.Z);
            for (int z = plate.Z; ; z += stepZ)
            {
                Wiring.PlaceWireColor(new Vector3I(target.X, busY, z), WiringSystem.WireRed);
                if (z == target.Z) break;
            }
        }
        Persistence.NaturalTempleWiringSeeded = true;
    }

    /// <summary>
    /// Vanilla natural surface Sunflowers (TileID 27):
    /// - Normal worlds: WorldGen.SunflowersPart2 places M=ceil(maxTilesX*0.002)=9 patches of
    ///   contiguous grass columns with width 15..27 tiles. Compressed 3D mapping scales the
    ///   patch width with the 360/4200 macro width (1..2 columns) and spreads patch centers
    ///   over the macro XZ surface.
    /// - Remix worlds: SpreadingGrass's remix block converts exposed dirt to Grass in the
    ///   relocated surface band and rolls Next(20)==0 per grass column. Compressed 3D mapping
    ///   deterministically samples 1 in 20*16 surface columns across the XZ plane.
    /// Each candidate is validated against a tiny LOD0 generated terrain slice (so unloaded
    /// far chunks still match natural terrain, trees, plants and structures), then persisted
    /// as a normal placed_furniture node. NaturalSunflowersSeeded ensures broken flowers
    /// never respawn on reload.
    /// </summary>
    private void EnsureNaturalSunflowers()
    {
        if (Terrain == null || Persistence == null || Persistence.NaturalSunflowersSeeded) return;
        Persistence.NaturalSunflowersSeeded = true;
        using var generator = new Generator();
        using var buffer = new VoxelBuffer();
        buffer.Create(2, 6, 1);
        if (WorldPlan.RemixTerrainActive)
        {
            for (int z = -WorldPlan.MacroHalfZ; z <= WorldPlan.MacroHalfZ; z++)
                for (int x = -WorldPlan.MacroHalfX; x <= WorldPlan.MacroHalfX; x++)
                {
                    uint hash = WorldPlan.HashSeed(WorldPlan.Seed,
                        unchecked(0x5A17u ^ (uint)x * 0x9E3779B1u ^ (uint)z * 0x85EBCA77u));
                    if (hash % 320u != 0u) continue;
                    TryPlaceNaturalSunflower(generator, buffer, x, z);
                }
            return;
        }

        int worldWidth = WorldPlan.MacroHalfX * 2 + 1;
        const int maxTilesX = 4200;
        int patchIterations = (int)Math.Ceiling(maxTilesX * 0.002);
        int minWidth = Math.Max(1, (int)Math.Round(15.0 * worldWidth / maxTilesX));
        int maxWidth = Math.Max(minWidth, (int)Math.Round(27.0 * worldWidth / maxTilesX));
        for (int i = 0; i < patchIterations; i++)
        {
            uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0x5A17u + (uint)i * 0x9E37u);
            int width = minWidth + (int)((h >> 8) % (uint)(maxWidth - minWidth + 1));
            int startX = -WorldPlan.MacroHalfX + (int)((h >> 12) % (uint)worldWidth);
            int z = -WorldPlan.MacroHalfZ + (int)((h >> 24) % (uint)(WorldPlan.MacroHalfZ * 2 + 1));
            for (int dx = 0; dx < width; dx++)
            {
                int x = startX + dx;
                if (x > WorldPlan.MacroHalfX) x -= worldWidth;
                TryPlaceNaturalSunflower(generator, buffer, x, z);
            }
        }
    }

    private bool TryPlaceNaturalSunflower(Generator generator, VoxelBuffer buffer, int x, int z)
    {
        int groundY = WorldFeatures.GetPlayableSurfaceY(x, z);
        buffer.Create(2, 6, 1);
        generator.InitTerrain(buffer, new Vector3I(x, groundY - 1, z), 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int supportL = (int)buffer.GetVoxel(0, 1, 0, channel);
        int supportR = (int)buffer.GetVoxel(1, 1, 0, channel);
        if (Blocks.Id(supportL) != "Grass" || Blocks.Id(supportR) != "Grass") return false;
        if (!PlacedHouseItem.SupportsBanner(supportL) || !PlacedHouseItem.SupportsBanner(supportR))
            return false;
        for (int lx = 0; lx < 2; lx++)
            for (int ly = 2; ly < 6; ly++)
                if ((int)buffer.GetVoxel(lx, ly, 0, channel) != 0) return false;
        var anchor = new Vector3I(x, groundY + 1, z);
        for (int lx = 0; lx < 2; lx++)
            for (int ly = 0; ly < 4; ly++)
            {
                var cell = anchor + new Vector3I(lx, ly, 0);
                if (PlacedHouseItem.FloorAt(this, cell) != null || PlacedChest.At(this, cell) != null)
                    return false;
            }
        foreach (string group in new[] { "placed_furniture", "placed_station", "placed_chest" })
            foreach (Node node in GetTree().GetNodesInGroup(group))
            {
                if (node.GetParent() != this || node.IsQueuedForDeletion()) continue;
                Vector3I? pos = node switch
                {
                    PlacedHouseItem item => item.VoxelPos,
                    PlacedStation station => station.VoxelPos,
                    PlacedChest chest => chest.VoxelPos,
                    _ => null,
                };
                if (pos is { } p && p.Z == anchor.Z && p.X >= anchor.X && p.X <= anchor.X + 1 &&
                    p.Y >= anchor.Y && p.Y <= anchor.Y + 3)
                    return false;
            }
        Vector3 worldPos = Terrain.ToGlobal((Vector3)anchor + new Vector3(0.5f, 0f, 0.5f));
        worldPos.X += Constants.BlockSize / 2f;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = "Sunflower",
            VoxelPos = anchor,
            Position = worldPos,
        });
        return true;
    }

    // Godot's C# source generator exposes each method by exact argument count (optional
    // parameters are not forwarded to GDScript), so provide explicit overloads.
    public void SetSpecialSeedFlagsForTest(bool drunk, bool getGood, bool remix) =>
        SetSpecialSeedFlagsForTest(drunk, getGood, remix, false, false);

    public void SetSpecialSeedFlagsForTest(bool drunk, bool getGood, bool remix, bool dontStarve) =>
        SetSpecialSeedFlagsForTest(drunk, getGood, remix, dontStarve, false);

    public void SetSpecialSeedFlagsForTest(bool drunk, bool getGood, bool remix, bool dontStarve,
        bool vampire)
    {
        WorldPlan.SetSpecialSeedFlags(drunk, getGood, remix, false, false, false, false, dontStarve,
            vampire: vampire);
        DontStarveDarkness?.Reset();
        EnsureSpecialSeedSources();
    }

    /// <summary>Deterministic special-seed setup including vanilla Not the Bees.</summary>
    public void SetSpecialSeedFlagsWithNotTheBeesForTest(bool drunk, bool getGood, bool remix, bool notTheBees) =>
        SetSpecialSeedFlagsWithNotTheBeesForTest(drunk, getGood, remix, notTheBees, false, false);

    public void SetSpecialSeedFlagsWithNotTheBeesForTest(bool drunk, bool getGood, bool remix, bool notTheBees,
        bool dontStarve) =>
        SetSpecialSeedFlagsWithNotTheBeesForTest(drunk, getGood, remix, notTheBees, dontStarve, false);

    public void SetSpecialSeedFlagsWithNotTheBeesForTest(bool drunk, bool getGood, bool remix, bool notTheBees,
        bool dontStarve, bool vampire)
    {
        WorldPlan.SetSpecialSeedFlags(drunk, getGood, remix, notTheBees, false, false, false, dontStarve,
            vampire: vampire);
        DontStarveDarkness?.Reset();
        EnsureSpecialSeedSources();
    }

    public bool DrunkWorldActiveForTest => WorldPlan.DrunkWorld;
    public bool GetGoodWorldActiveForTest => WorldPlan.GetGoodWorld;
    public bool NotTheBeesWorldActiveForTest => WorldPlan.NotTheBeesWorld;
    public bool GetGoodLavaPocketsSeededForTest => Persistence.GetGoodLavaPocketsSeeded;

    /// <summary>Pot persistence check for GDScript showcases (Persistence binds opaque).</summary>
    public bool PotSiteBrokenForTest(Vector3I cell) => Persistence.IsPotBroken($"{cell.X},{cell.Y},{cell.Z}");
    public int GetGoodLavaPocketCountForTest => _getGoodLavaPocketCells.Count;
    public Vector3I GetGoodLavaPocketCellAtForTest(int index) =>
        index >= 0 && index < _getGoodLavaPocketCells.Count ? _getGoodLavaPocketCells[index] : default;

    /// <summary>Counts raw exposed Ash candidates in the bounded FinishGetGoodWorld
    /// lava-pocket region (before the 1/15 roll) for regression ratio checks.</summary>
    public int CountGetGoodAshLavaPocketCandidatesForTest()
    {
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return 0;
        var (origin, size) = GetGoodAshLavaRegion();
        int count = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int wx = origin.X + x, wy = origin.Y + y, wz = origin.Z + z;
                    if (WorldFeatures.IsGoodAshLavaPocketCandidate(wx, wy, wz))
                        count++;
                }
        return count;
    }
    public bool MechdusaActiveForTest => WorldPlan.Mechdusa;
    public bool RemixTerrainActiveForTest => WorldPlan.RemixTerrainActive;
    public bool NaturalSunflowersSeededForTest => Persistence.NaturalSunflowersSeeded;
    public int RemixSpawnFloorY => WorldFeatures.RemixSpawnFloorY;
    public int RemixCeilingDepthForTest => WorldPlan.RemixCeilingDepth;
    public int RemixSurfaceGroundDepthForTest => WorldPlan.RemixSurfaceGroundDepth;
    public int RemixMushroomLowDepthForTest => WorldPlan.RemixMushroomLowDepth;
    public int RemixMushroomHighDepthForTest => WorldPlan.RemixMushroomHighDepth;
    public bool RemixMushroomPatchClusterExistsForTest(int gx, int gz) =>
        WorldFeatures.HasRemixMushroomPatchCluster(gx, gz);
    public Vector3I RemixMushroomPatchClusterCenterForTest(int gx, int gz) =>
        WorldFeatures.RemixMushroomPatchClusterCenter(gx, gz);

    public string DetectSpecialSeedTextForTest(string text)
    {
        uint? numeric = uint.TryParse(text.Trim(), out uint parsed) ? parsed : null;
        var (drunk, getGood, remix, _) = WorldPlan.DetectSpecialSeedText(text, numeric);
        return $"{(drunk ? 1 : 0)}{(getGood ? 1 : 0)}{(remix ? 1 : 0)}";
    }

    public string DetectSecretSeedFlagsForTest(string text)
    {
        uint? numeric = uint.TryParse(text.Trim(), out uint parsed) ? parsed : null;
        var (drunk, getGood, remix, notTheBees) = WorldPlan.DetectSpecialSeedText(text, numeric);
        return $"{(drunk ? 1 : 0)}{(getGood ? 1 : 0)}{(remix ? 1 : 0)}{(notTheBees ? 1 : 0)}";
    }

    public string CreateAndReadSpecialSeedWorldForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.DrunkWorld ? 1 : 0)}{(data.GetGoodWorld ? 1 : 0)}{(data.RemixWorld ? 1 : 0)}:{data.Seed}";
    }

    public string CreateAndReadSecretSeedFlagsForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.DrunkWorld ? 1 : 0)}{(data.GetGoodWorld ? 1 : 0)}{(data.RemixWorld ? 1 : 0)}{(data.NotTheBeesWorld ? 1 : 0)}:{data.Seed}";
    }

    /// <summary>
    /// Spawn Plantera's Bulbs in the Underground Jungle once all three mechanical bosses
    /// have been defeated. Broken bulb ids persist in world_state.json so they do not respawn.
    /// </summary>
    public void MarkBossDefeated(string bossId)
    {
        Persistence.MarkBossDefeated(bossId);
        if (bossId == "Skeletron")
            Persistence.ClearedDungeonSites.Add(WorldSiteRegistry.PrimaryDungeonSiteKey);
    }

    public bool IsBossDefeated(string bossId) => Persistence.DefeatedBosses.Contains(bossId);

    /// <summary>
    /// Unified per-dungeon curse check:
    /// - Bounded worlds: single Dungeon clears whenever its key or global Skeletron is defeated.
    /// - Infinite worlds: each Dungeon site tracks its own curse independently in <c>ClearedDungeonSites</c>.
    /// </summary>
    public bool IsDungeonCleared(string? siteKey)
    {
        string key = string.IsNullOrEmpty(siteKey) ? WorldSiteRegistry.PrimaryDungeonSiteKey : siteKey;
        if (Persistence.ClearedDungeonSites.Contains(key))
            return true;
        return WorldPlan.IsBounded && IsBossDefeated("Skeletron");
    }

    /// <summary>Check whether the Dungeon governing voxel column <c>(voxelX, voxelZ)</c> has lifted its curse.</summary>
    public bool IsDungeonAtVoxelCleared(int voxelX, int voxelZ)
    {
        var site = WorldSiteRegistry.FindContainingDungeon(voxelX, voxelZ);
        return IsDungeonCleared(site?.SiteKey ?? WorldSiteRegistry.PrimaryDungeonSiteKey);
    }

    /// <summary>
    /// Lift a specific Dungeon's Skeletron curse, vanish ONLY that Dungeon's Old Man,
    /// and record global Skeletron progression (unlocking Clothier / Mechanic / recipes).
    /// </summary>
    public void MarkDungeonCleared(string? siteKey)
    {
        string key = siteKey ?? string.Empty;
        if (string.IsNullOrEmpty(key) && Terrain != null && Player != null && GodotObject.IsInstanceValid(Player))
        {
            var local = (Vector3I)Terrain.ToLocal(Player.GlobalPosition).Floor();
            key = WorldSiteRegistry.FindContainingDungeon(local.X, local.Z)?.SiteKey ?? string.Empty;
        }
        if (string.IsNullOrEmpty(key))
            key = WorldSiteRegistry.PrimaryDungeonSiteKey;

        Persistence.ClearedDungeonSites.Add(key);
        Persistence.MarkBossDefeated("Skeletron");

        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("npc"))
            {
                if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.TypeId != "OldMan")
                    continue;
                string npcSite = string.IsNullOrEmpty(npc.BoundSiteKey)
                    ? WorldSiteRegistry.PrimaryDungeonSiteKey
                    : npc.BoundSiteKey;
                if (npcSite == key)
                    npc.QueueFree();
            }
        }
        if (!string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
    }
    public bool IsPlanteraBulbBroken(string bulbId) => Persistence.IsPlanteraBulbBroken(bulbId);
    public void MarkDD2InvasionDefeated(int tier) => Persistence.MarkDD2InvasionDefeated(tier);
    public bool IsDD2InvasionDefeated(int tier) => Persistence.IsDD2InvasionDefeated(tier);
    public void MarkMartianMadnessDefeated() => Persistence.DownedMartians = true;
    public bool IsMartianMadnessDefeated() => Persistence.DownedMartians;
    public void MarkPirateInvasionDefeated() => Persistence.DownedPirates = true;
    public bool IsPirateInvasionDefeated() => Persistence.DownedPirates;

    /// <summary>Deterministic seeded Old One's Army boss drop roll for regression tests.</summary>
    public string RollDd2BossDropsForTest(string typeId, string difficulty, int seed)
    {
        var rng = new Random(seed);
        var drops = Dd2BossDropCatalog.RollDd2BossDrops(typeId, difficulty, max => rng.Next(max));
        drops.Sort(StringComparer.Ordinal);
        return string.Join(",", drops);
    }

    /// <summary>Deterministic seeded Pumpkin/Frost Moon boss drop roll for regression tests.</summary>
    public string RollMoonBossDropsForTest(string typeId, string difficulty, int wave, bool eventActive, int seed) =>
        RollMoonBossDropsWithLuckForTest(typeId, difficulty, wave, eventActive, seed, 0f);

    public string RollMoonBossDropsWithLuckForTest(string typeId, string difficulty, int wave,
        bool eventActive, int seed, float playerLuck)
    {
        var rng = new Random(seed);
        var drops = MoonBossDropCatalog.Roll(typeId, difficulty, wave, eventActive, max => rng.Next(max), playerLuck);
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Deterministic seeded moon-event auxiliary enemy drop roll for regression tests.</summary>
    public string RollMoonEventEnemyDropsForTest(int npcId, string difficulty, int wave,
        bool pumpkinMoonActive, bool frostMoonActive, int seed) =>
        RollMoonEventEnemyDropsWithLuckForTest(npcId, difficulty, wave,
            pumpkinMoonActive, frostMoonActive, seed, 0f);

    public string RollMoonEventEnemyDropsWithLuckForTest(int npcId, string difficulty, int wave,
        bool pumpkinMoonActive, bool frostMoonActive, int seed, float playerLuck)
    {
        var rng = new Random(seed);
        var drops = MoonBossDropCatalog.RollEnemyDrops(npcId, difficulty, wave,
            pumpkinMoonActive, frostMoonActive, max => rng.Next(max), playerLuck);
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Deterministic seeded Martian Madness enemy drop roll for regression tests.</summary>
    public string RollMartianEnemyDropsForTest(int npcId, int seed)
    {
        var rng = new Random(seed);
        var drops = MartianDropCatalog.RollEnemyDrops(npcId, max => rng.Next(max));
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Deterministic seeded Martian Saucer drop roll for regression tests.</summary>
    public string RollMartianSaucerDropsForTest(string difficulty, int seed)
    {
        var rng = new Random(seed);
        var drops = MartianDropCatalog.RollSaucerDrops(difficulty, max => rng.Next(max));
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Deterministic seeded Pirate Invasion enemy drop roll for regression tests.</summary>
    public string RollPirateEnemyDropsForTest(int npcId, int seed)
    {
        // xorshift32 over mixed seeds: legacy System.Random sequential seeds are
        // correlated at fixed call positions (would starve specific drop rolls).
        uint state = unchecked((uint)seed * 747796405u + 2891336453u);
        if (state == 0) state = 0x6D2B79F5u;
        int NextRoll(int max)
        {
            if (max <= 1) return 0;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (int)(state % (uint)max);
        }
        var drops = PirateDropCatalog.RollEnemyDrops(npcId, NextRoll);
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Deterministic seeded Flying Dutchman drop roll for regression tests.</summary>
    public string RollPirateShipDropsForTest(string difficulty, int seed)
    {
        uint state = unchecked((uint)seed * 747796405u + 2891336453u);
        if (state == 0) state = 0x6D2B79F5u;
        int NextRoll(int max)
        {
            if (max <= 1) return 0;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (int)(state % (uint)max);
        }
        var drops = PirateDropCatalog.RollShipDrops(difficulty, NextRoll);
        var names = new List<string>();
        foreach (var drop in drops)
            for (int i = 0; i < Math.Max(1, drop.Amount); i++) names.Add(drop.ItemId);
        names.Sort(StringComparer.Ordinal);
        return string.Join(",", names);
    }

    /// <summary>Test hook: override the Traveling Merchant stock seed (default: WorldSeed).</summary>
    public int TravelShopSeedOverrideForTest { get; set; } = -1;

    public void ResetTravelShopForTest() => TownNpcSystem.ResetTravellingMerchantStockCache(this);

    /// <summary>Deterministic seeded vanilla Chest.SetupTravelShop stock for regression tests.</summary>
    public string GenerateTravelShopForTest(int seed, bool hardmode = false, bool expert = false, bool peddlersSatchel = false)
    {
        var stock = TravelingMerchantShop.GenerateStock(seed, new TravelShopContext
        {
            Hardmode = hardmode,
            ExpertMode = expert,
            PeddlersSatchelUsed = peddlersSatchel,
        });
        return string.Join(",", stock);
    }

    public int AnglerQuestsFinished => AnglerQuestSystem.QuestsFinished(this);
    public string AnglerActiveQuestFish => AnglerQuestSystem.ActiveQuestFishName(this);
    public bool AnglerQuestFinishedToday => AnglerQuestSystem.IsFinishedToday(this);
    public int AnglerQuestFishIdForTest => AnglerQuestSystem.QuestFishId(this);
    public string AnglerQuestDescriptionForTest() => AnglerQuestSystem.GetQuestDescription(this);
    public bool SetAnglerQuestForTest(string fishName) => AnglerQuestSystem.SetActiveQuestForTest(this, fishName);
    public void AdvanceAnglerDayForTest() => AnglerQuestSystem.ForceNextDayForTest(this);

    public int TaxMoney => TaxCollectorSystem.Money(this);
    public double TaxTimerMinutes => TaxCollectorSystem.TimerMinutes(this);
    public int TaxCollectorTaxableResidents => TaxCollectorSystem.CountTaxableResidents(this);
    public void AddTaxMinutesForTest(double minutes) => TaxCollectorSystem.Tick(this, minutes);
    public void SetTaxMoneyForTest(int copper) => TaxCollectorSystem.SetMoneyForTest(this, copper);
    public void ResetTaxForTest() => TaxCollectorSystem.ResetForTest(this);
    public void SetHardmodeForTest(bool hardmode) => Persistence.IsHardmode = hardmode;

    public int PirateMapDropDenominator => PirateMapDropRules.DropDenominator;

    /// <summary>Regression helper: vanilla Conditions.PirateMap location/value/Hardmode check.</summary>
    public bool CanDropPirateMapForTest(Godot.Node victimNode, Vector3 worldPosition,
        bool isSimulation = false) =>
        PirateMapDropRules.CanDropPirateMap(this, victimNode as entities.Entity, worldPosition, isSimulation);

    /// <summary>Regression helper: run the real global drop spawner with a forced roll.</summary>
    public bool TryDropPirateMapForTest(Godot.Node victimNode, int forcedRoll) =>
        PirateMapDropRules.TryDropPirateMap(victimNode as entities.Entity, forcedRoll);

    // ===== Tavernkeep rescue encounter (vanilla NPC 579 -> NPC 550) =====
    /// <summary>
    /// Connect static registry proxies to the frozen ContentRegistry
    /// after mod loading completes. Safe to invoke from StartGame before
    /// background world generation runs.
    /// </summary>
    public static void EnsureRegistriesWired()
    {
        ModLoader.Initialize();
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

    /// <summary>
    /// Measure how many spawn-area voxel chunks (3x2x3 grid around spawn) and spawn
    /// floor collision are loaded for the vanilla world-entry loading screen.
    /// </summary>
    public float GetSpawnEntryProgress()
    {
        if (Terrain == null || Player == null) return 0f;
        int surface = WorldFeatures.GetSpawnGroundHeight(0, 0);
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return 0f;
        int ready = 0;
        const int total = 9;
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                var cell = new Vector3I(dx * 16, surface, dz * 16);
                if (tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One)))
                    ready++;
            }
        }
        bool floorReady = Player.Enable || Player.TestMove(Player.GlobalTransform, Vector3.Down * 4f);
        float chunkFrac = ready / (float)total;
        return Math.Clamp(chunkFrac * 0.85f + (floorReady ? 0.15f : 0f), 0f, 1f);
    }

    public bool IsSpawnReadyForEntry() => GetSpawnEntryProgress() >= 0.999f;

    /// <summary>Reveal HUD, capture mouse, and activate player after deferred world entry.</summary>
    public void CompleteWorldEntry()
    {
        if (!_entryDeferred) return;
        _entryDeferred = false;
        if (MainGameUi != null)
            MainGameUi.Visible = true;
        Player?.StartRunning();
        MouseInGame();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Advance NPCDamageTracker ticks even when the scene currently has no live entities.
        entities.bosses.BossDamageTracker.Tick();
        if (_pendingJoinAfterTerrain && Player != null && Player.Enable)
        {
            _pendingJoinAfterTerrain = false;
            Network.JoinServerWithPassword(string.IsNullOrEmpty(_pendingJoinAddress) ? "127.0.0.1" : _pendingJoinAddress,
                _pendingJoinPort, net.MultiplayerManager.SessionJoinPassword);
        }
        Persistence.PumpPendingVoxelEdits(Terrain, FluidSystem, 64, MossSystem, Trees);
        TryRunFinalSeedCleanupMigration();
        _naturalWalls?.Tick(this, delta);
        WorldPaint.PumpEchoCoatingSync(this);

        // Sync dynamic music & atmosphere state (boss fights + underground depth)
        _cycle.BossActive = SpatialIndex.HasAnyLiveBoss();
        if (Player != null && Terrain != null)
        {
            var voxel = (Vector3I)Terrain.ToLocal(Player.GlobalPosition).Floor();
            _cycle.CurrentDepth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
        }

        UpdateBartenderEncounter((float)delta);
        UpdateBoundTownNpcEncounters((float)delta);
        UpdateTemporarySeasonVictoryDays();
        UpdateNaturalNightBosses();
        UpdateVanillaTownVisitors();
        UpdateSeasonalTownNpcs((float)delta);
        UpdateTownNpcArrivals(delta);
        SiteStreamer.Tick(this, delta);
        AnglerQuestSystem.Tick(this);
        if (!DayCycleNode.TimeFrozen)
            TaxCollectorSystem.Tick(this, delta * DayCycleNode.TimeSpeedMultiplier);

        if (GameSettings.AutoSave && (_saveElapsed += delta) >= 60)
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
        using var saver = new WorldSaver();
        // Use an isolated test world so the round-trip cannot contend with this world's
        // live terrain stream region files.
        return saver.TestRoundTrip("WorldSaverRoundTripTest", chunkPos);
    }

    /// <summary>Round-trip several chunks inside one region file and verify packed storage.</summary>
    public bool TestRegionBatchRoundTrip(string worldName, Vector3I originBlock, int chunkCount)
    {
        using var saver = new WorldSaver();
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
    public int SkyIsland2TopY => WorldFeatures.SkyIsland2TopY;
    public int SkyIsland3TopY => WorldFeatures.SkyIsland3TopY;
    public int SkyLakeTopY => WorldFeatures.SkyLakeTopY;
    public int SkyLake2TopY => WorldFeatures.SkyLake2TopY;
    public int LivingTreeSurfaceY => WorldFeatures.LivingTreeSurfaceY;
    public int PyramidSurfaceY => WorldFeatures.PyramidSurfaceY;
    public string[] StylistStockForTest() => TownNpcSystem.BuildStylistStock(this).ToArray();
    public Vector3I DeadMansChestSiteForTest => WorldSpecialRules.DeadMansChestSite;
    public Vector3I DetonatorSiteForTest => WorldSpecialRules.DetonatorSite;
    public Vector3I ObsidianClockSiteForTest { get; private set; }
    public int SwordShrineSurfaceY => WorldFeatures.SwordShrineSurfaceY;
    public int MushroomCenterY => WorldFeatures.MushroomCenterY;
    public int DungeonSurfaceY => WorldFeatures.DungeonSurfaceY;
    public int DungeonTopY => WorldFeatures.DungeonTopY;
    public int DrunkDungeonPaintColorForTest => _drunkDungeonPaintColor;
    public int GetGoodDungeonPaintColorForTest => _getGoodDungeonPaintColor;
    public string DrunkDungeonPaintFinalStyleForTest => _drunkDungeonPaintFinalStyle;
    public string GetGoodDungeonPaintFinalStyleForTest => _getGoodDungeonPaintFinalStyle;
    public int DrunkDungeonPaintScannedBricksForTest => _drunkDungeonPaintScannedBricks;
    public int GetGoodDungeonPaintScannedBricksForTest => _getGoodDungeonPaintScannedBricks;
    public int DrunkTemplePaintColorForTest => WorldPlan.DrunkTemplePaintColor;
    public bool DrunkTemplePaintSeededForTest => Persistence.DrunkTemplePaintSeeded;
    public int GetGoodTemplePaintColorForTest => WorldPlan.GetGoodTemplePaintColor;
    public bool RemixDungeonPaintSeededForTest => Persistence.RemixDungeonPaintSeeded;
    public bool RemixTemplePaintSeededForTest => Persistence.RemixTemplePaintSeeded;
    public bool NaturalSkyWallsSeededForTest => Persistence.NaturalSkyWallsSeeded;
    public int NaturalJungleWallChunkCountForTest => Persistence.NaturalJungleWallChunks.Count;
    public bool IsNaturalJungleWallChunkSeededForTest(int cx, int cy, int cz) =>
        Persistence.NaturalJungleWallChunks.Contains(
            NaturalJungleWallStreamer.ChunkKey(new Vector3I(cx, cy, cz)));
    public bool NaturalJungleWallStreamingActiveForTest => NaturalJungleWallStreamer.IsActiveWorld;
    public int NaturalJungleWallPendingChunksForTest => _naturalWalls?.PendingChunks ?? 0;
    public int NaturalJungleWallChunksSeededForTest => _naturalWalls?.ChunksSeeded ?? 0;
    public int NaturalJungleWallWallsPlacedForTest => _naturalWalls?.WallsPlaced ?? 0;
    public int SeedNaturalJungleWallChunkForTest(int cx, int cy, int cz) =>
        _naturalWalls?.SeedChunkNowForTest(this, new Vector3I(cx, cy, cz)) ?? 0;
    public int FlushNaturalJungleWallQueueForTest(int maxChunks = 64) =>
        _naturalWalls?.FlushPendingForTest(this, maxChunks) ?? 0;
    public string NaturalJungleWallIdForBlockForTest(string blockId, int depth) =>
        NaturalJungleWallStreamer.WallIdForBlock(blockId, depth) ?? string.Empty;
    public string NaturalJungleWallIdForCellForTest(string blockId, int depth, int x, int y, int z) =>
        NaturalJungleWallStreamer.WallIdForCell(blockId, depth, new Vector3I(x, y, z)) ?? string.Empty;
    public bool RemixWallConversionSeededForTest => Persistence.RemixWallConversionSeeded;
    public bool NotTheBeesDungeonPaintSeededForTest => Persistence.NotTheBeesDungeonPaintSeeded;
    public int NotTheBeesDungeonPaintColorForTest => WorldPlan.NotTheBeesDungeonPaintColor;
    public int RemixFinishPaintColorForXForTest(int x) =>
        WorldPlan.RemixFinishPaintColorForX(x, WorldPlan.Evil, WorldPlan.DrunkWorld, WorldPlan.Seed);
    public string RemixEvilCloudBlockIdForXForTest(int x) =>
        WorldPlan.RemixEvilCloudBlockIdForX(x, WorldPlan.Evil, WorldPlan.DrunkWorld, WorldPlan.Seed);
    public string RemixFinishWallIdForXForTest(int x) =>
        WorldPlan.RemixFinishWallIdForX(x, WorldPlan.Evil, WorldPlan.DrunkWorld, WorldPlan.Seed);
    public int TempleTopY => WorldFeatures.TempleTopY;
    public int TempleSurfaceY => WorldFeatures.TempleSurfaceY;
    public int CorruptionSurfaceY => WorldFeatures.CorruptionSurfaceY;
    public int CrimsonSurfaceY => WorldFeatures.CrimsonSurfaceY;
    public int HiveCenterY => WorldFeatures.HiveCenterY;
    public int MarbleCenterY => WorldFeatures.MarbleCenterY;
    public int GraniteCenterY => WorldFeatures.GraniteCenterY;
    public int SpiderCenterY => WorldFeatures.SpiderCenterY;
    public int HellFortFloorY => WorldFeatures.HellFortFloorY;
    public string Tier1Ore => WorldPlan.Tier1Ore;
    public string Tier2Ore => WorldPlan.Tier2Ore;
    public string Tier3Ore => WorldPlan.Tier3Ore;
    public string Tier4Ore => WorldPlan.Tier4Ore;

    /// <summary>
    /// Evaluate 3D NPC housing validity (see <see cref="HousingSystem"/>): enclosed 60..750
    /// voxel interior with walls, door, light, table/chair, standing space, no evil corruption
    /// and not occupied by another housed town NPC.
    /// </summary>
    public bool CheckHousingNear(Vector3 center, float radius = 8.0f) =>
        HousingSystem.Check(this, center, radius).IsValid;

    internal HousingCheckResult CheckHousingDetailed(Vector3 center, float radius = 8.0f,
        entities.npcs.Npc? ignoreNpc = null) => HousingSystem.Check(this, center, radius, ignoreNpc);

    private entities.npcs.Npc? FindTownNpcByType(string? idOrType)
    {
        if (string.IsNullOrEmpty(idOrType)) return null;
        var tree = GetTree();
        if (tree == null) return null;
        entities.npcs.Npc? typeMatch = null;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) ||
                npc.IsDead || npc.IsBoundTownNpc)
                continue;
            string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
            if (key == idOrType) return npc;
            if (typeMatch == null && npc.TypeId == idOrType) typeMatch = npc;
        }
        return typeMatch;
    }

    /// <summary>Spawn an additional town NPC or site NPC instance honoring <see cref="entities.npcs.TownRosterPolicy"/>.</summary>
    public entities.npcs.Npc? SpawnTownNpcInstanceForTest(string typeId, Vector3 worldPos) =>
        SpawnTownNpcInstanceForTest(typeId, worldPos, string.Empty);

    public entities.npcs.Npc? SpawnTownNpcInstanceForTest(string typeId, Vector3 worldPos, string boundSiteKey) =>
        SpawnManager?.SpawnTownNpcInstance(typeId, worldPos, explicitNpcId: null,
            boundSiteKey: string.IsNullOrEmpty(boundSiteKey) ? null : boundSiteKey);

    /// <summary>Stream all world sites within <paramref name="radiusVoxels"/> of the player immediately.</summary>
    public int StreamWorldSitesAroundPlayerNow() =>
        StreamWorldSitesAroundPlayerNow(WorldSiteStreamer.DefaultStreamRadiusVoxels);

    public int StreamWorldSitesAroundPlayerNow(int radiusVoxels)
    {
        if (Terrain == null || Player == null) return 0;
        Vector3 local = Terrain.ToLocal(Player.GlobalPosition);
        return SiteStreamer.StreamAround(this, Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Z), radiusVoxels);
    }

    /// <summary>Materialize every site in macro region <c>(rx, rz)</c> (returns count materialized; 0 for outer regions in Bounded worlds).</summary>
    public int MaterializeRegionSitesForTest(int rx, int rz)
    {
        var sites = WorldSiteRegistry.GetRegionSites(rx, rz);
        int count = 0;
        for (int i = 0; i < sites.Length; i++)
            if (SiteStreamer.MaterializeSite(this, sites[i]))
                count++;
        return count;
    }

    /// <summary>Query the deterministic Dungeon site in macro region <c>(rx, rz)</c> (empty dictionary if none / bounded outer region).</summary>
    public Godot.Collections.Dictionary GetRegionDungeonSiteForTest(int rx, int rz)
    {
        foreach (var s in WorldSiteRegistry.GetRegionSites(rx, rz))
        {
            if (s.Kind != WorldSiteKind.Dungeon) continue;
            return new Godot.Collections.Dictionary
            {
                ["site_key"] = s.SiteKey,
                ["x"] = s.X,
                ["z"] = s.Z,
                ["surface_y"] = s.SurfaceY,
                ["anchor_y"] = s.AnchorY,
                ["cleared"] = IsDungeonCleared(s.SiteKey),
            };
        }
        return new Godot.Collections.Dictionary();
    }

    /// <summary>Total deterministic structure sites registered in macro region <c>(rx, rz)</c>.</summary>
    public int GetRegionSiteCountForTest(int rx, int rz) => WorldSiteRegistry.GetRegionSites(rx, rz).Length;

    /// <summary>List all site kinds and keys in macro region <c>(rx, rz)</c> for integration verification.</summary>
    public Godot.Collections.Array GetRegionSitesSummaryForTest(int rx, int rz)
    {
        var arr = new Godot.Collections.Array();
        foreach (var s in WorldSiteRegistry.GetRegionSites(rx, rz))
            arr.Add(new Godot.Collections.Dictionary
            {
                ["site_key"] = s.SiteKey,
                ["kind"] = s.Kind.ToString(),
                ["x"] = s.X,
                ["z"] = s.Z,
                ["surface_y"] = s.SurfaceY,
                ["anchor_y"] = s.AnchorY,
            });
        return arr;
    }

    public int MaterializedOuterSiteCountForTest => SiteStreamer.MaterializedOuterSiteCount;

    private static Godot.Collections.Dictionary HousingInfoToDictionary(HousingCheckResult result) => new()
    {
        ["valid"] = result.IsValid,
        ["failure"] = result.FailureId,
        ["failure_key"] = result.FailureKey,
        ["message"] = HousingSystem.Describe(result),
        ["cells"] = result.InteriorCells,
        ["occupant"] = result.OccupantTypeId,
    };

    /// <summary>GDScript-friendly housing query result dictionary.</summary>
    public Godot.Collections.Dictionary GetHousingInfo(Vector3 center, float radius = 8.0f, string ignoreNpcTypeId = "") =>
        HousingInfoToDictionary(HousingSystem.Check(this, center, radius, FindTownNpcByType(ignoreNpcTypeId)));

    /// <summary>GDScript-friendly housing assignment using the shared 3D housing rules.</summary>
    public Godot.Collections.Dictionary TryMoveNpcInByName(string typeId, Vector3 center, float radius = 8.0f)
    {
        var npc = FindTownNpcByType(typeId);
        if (npc == null)
            return new Godot.Collections.Dictionary { ["valid"] = false, ["failure"] = "NoNpc", ["message"] = string.Empty };
        var result = HousingSystem.TryMoveIn(this, npc, center, radius);
        var info = HousingInfoToDictionary(result);
        info["has_moved_in"] = npc.HasMovedIn;
        info["home"] = npc.HomePosition;
        return info;
    }

    public bool EvictNpcByName(string typeId)
    {
        var npc = FindTownNpcByType(typeId);
        if (npc == null) return false;
        HousingSystem.Evict(this, npc);
        return !npc.HasMovedIn;
    }

    /// <summary>GDScript-friendly vanilla ShopHelper.ProcessMood result dictionary.</summary>
    public Godot.Collections.Dictionary GetNpcHappinessInfo(string typeId)
    {
        var npc = FindTownNpcByType(typeId);
        var result = NpcHappiness.Compute(Player, npc);
        var moods = new Godot.Collections.Array();
        foreach (string key in result.MoodKeys) moods.Add(key);
        return new Godot.Collections.Dictionary
        {
            ["price"] = result.PriceAdjustment,
            ["report"] = result.Report,
            ["moods"] = moods,
        };
    }

    public string CurrentPlayerBiomeKey() => NpcHappiness.GetBiomeKey(Player, this);

    /// <summary>Test/showcase helper: vanilla Extra_182 map style accepted biome check.</summary>
    public bool PylonAcceptsBiome(PlacedPylon pylon) => PylonNetwork.AcceptsBiome(this, pylon);

    /// <summary>Test/showcase helper: runtime biome name at a voxel cell.</summary>
    public string PylonBiomeAt(Vector3I cell) => PylonNetwork.DetectRuntimeBiome(this, cell);

    public string[] PylonFamilyTypes() => [.. PylonTypes.All];

    public int PylonMapStyle(string type) => PylonTypes.MapStyleIndex(type);

    public bool PylonRequiresNpcs(string type) => PylonTypes.RequiresNpcs(type);

    public int TempleCenterX => WorldFeatures.TempleCenterX;

    public int TempleCenterZ => WorldFeatures.TempleCenterZ;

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
        if (!string.IsNullOrEmpty(WorldName) && !(Network is { IsClient: true } && WorldFile.IsClientCacheName(WorldName)))
        {
            SaveTerrainChunks();
            Persistence.Save(WorldName, this);
            AnglerQuestSystem.Save(this);
            TaxCollectorSystem.Save(this);
        }
    }

    /// <summary>Flush modified voxel chunks to the region stream and wait for the async save tasks.</summary>
    private void SaveTerrainChunks()
    {
        if (_terrainSaver == null || Terrain == null || !GodotObject.IsInstanceValid(Terrain) || !Terrain.IsInsideTree())
            return;
        try
        {
            VoxelSaveCompletionTracker? tracker = Terrain.SaveModifiedBlocks();
            if (tracker != null)
            {
                ulong deadline = Time.GetTicksMsec() + 10000;
                while (!tracker.IsComplete() && !tracker.IsAborted() && Time.GetTicksMsec() < deadline)
                    OS.DelayMsec(1);
                if (!tracker.IsComplete())
                    GD.PushWarning("[Main] Timed out waiting for voxel chunk save tasks.");
            }
            _terrainSaver.FlushRegions();
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Main] Failed to save voxel chunks: {ex.Message}");
        }
    }

    public void SaveAndExitToMenu()
    {
        SaveAllState();
        MouseOutGame();
        GetTree().ChangeSceneToFile("res://src/ui/start_game/start_game.tscn");
    }

    /// <summary>
    /// Old-save one-time migration: loaded natural voxel cells that still contain floating
    /// falling blocks from a pre-cleanup world get vanilla FinalSeedCleanup repair once.
    /// Player-recorded voxel edits are preserved; new chunks are already cleaned by Generator.
    /// </summary>
    private void TryRunFinalSeedCleanupMigration()
    {
        if (Persistence.FinalSeedCleanupMigrated || Persistence.IsRestoringWorldState ||
            Terrain == null || Player == null || !Player.Enable ||
            Network is { IsClient: true })
            return;
        Vector3 local = Terrain.ToLocal(Player.GlobalPosition);
        var center = new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        var min = center + new Vector3I(-32, -48, -32);
        var max = center + new Vector3I(32, 48, 32);
        int converted = RunFinalSeedCleanupMigrationBox(min, max);
        Persistence.FinalSeedCleanupMigrated = true;
        if (converted > 0 && !string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
    }

    private int RunFinalSeedCleanupMigrationBox(Vector3I min, Vector3I max)
    {
        if (Terrain == null) return 0;
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return 0;
        return world.SeedFinalCleanup.MigrateLiveGrid(tool, min, max,
            pos => Persistence.HasRecordedVoxelEdit(pos),
            (pos, model) =>
            {
                MiningSystem?.ClearBlockDamage(pos);
                Persistence.RecordVoxelEdit(pos, model);
                Network?.NotifyLocalVoxelEdit(pos, model);
            });
    }

    /// <summary>Deterministic old-save migration test hook over an explicit voxel box.</summary>
    public int RunFinalSeedCleanupMigrationForTest(Vector3I min, Vector3I max, bool markMigrated = true)
    {
        int converted = RunFinalSeedCleanupMigrationBox(min, max);
        if (markMigrated)
            Persistence.FinalSeedCleanupMigrated = true;
        return converted;
    }

    // Test/integration marshalling for the plain-C# WorldPersistence state.
    public bool WorldHardmodeFlag { get => Persistence.IsHardmode; set => Persistence.IsHardmode = value; }
    public bool DownedGoblinsFlag { get => Persistence.DownedGoblins; set => Persistence.DownedGoblins = value; }
    public bool DownedPiratesFlag { get => Persistence.DownedPirates; set => Persistence.DownedPirates = value; }
    public bool SavedGoblinFlag { get => Persistence.SavedGoblin; set => Persistence.SavedGoblin = value; }
    public void MarkBossDefeatedForTest(string bossId) => Persistence.MarkBossDefeated(bossId);
    public bool HasDefeatedBossForTest(string bossId) => Persistence.DefeatedBosses.Contains(bossId);
    public bool HasTownNpcWithMovedInForTest(string typeId)
    {
        foreach (var node in GetTree().GetNodesInGroup("npc"))
            if (node is Npc npc && npc.TypeId == typeId && npc.HasMovedIn) return true;
        return false;
    }

    public bool FinalSeedCleanupMigratedForTest => Persistence.FinalSeedCleanupMigrated;
    public void RecordVoxelEditForTest(Vector3I pos, int modelId) => Persistence.RecordVoxelEdit(pos, modelId);
    public void SaveWorldStateForTest()
    {
        if (!string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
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
        if (Terrain != null && _onTerrainBlockLoadedCallable.Target != null &&
            Terrain.IsConnected("block_loaded", _onTerrainBlockLoadedCallable))
            Terrain.Disconnect("block_loaded", _onTerrainBlockLoadedCallable);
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
