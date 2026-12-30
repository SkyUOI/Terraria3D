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
    /// <summary>When set by StartGame during vanilla world entry loading, Main defers
    /// showing HUD and capturing mouse until spawn chunks &amp; collision are ready.</summary>
    public static bool DeferEntryActivation { get; set; }
    private bool _entryDeferred;
    public string WorldName { get; set; }
    public uint WorldSeed { get; private set; }
    public void SetWorldSeed(uint seed) => WorldSeed = seed;
    public string WorldSize { get; set; } = "Medium";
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
    public ThornHazardSystem Thorns { get; private set; } = null!;
    public WallSystem Walls { get; private set; } = null!;
    public PropLodSystem PropLod { get; private set; } = null!;
    private NaturalJungleWallStreamer _naturalWalls = null!;
    public LightingSystem Lighting { get; private set; } = null!;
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
        Generator.PinSharedInstance(Terrain.Generator);
        if (WorldPlan.IsBounded)
            Terrain.Bounds = WorldPlan.GetVoxelTerrainBounds();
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
        SpawnVanillaStarterNpcs();
        InitializeBartenderEncounter();
        EnsureFloatingIslandChest();
        EnsureStructureDecorations();
        EnsureNaturalSunflowers();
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

        if (net.MultiplayerManager.TryConsumePending(out bool pendingHost, out int pendingPort, out string pendingAddress))
        {
            Player.Team = net.MultiplayerManager.SessionTeam;
            if (pendingHost)
                Network.HostServer(pendingPort);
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

    private static readonly string[] DungeonPrimaryPool = ["Muramasa", "CobaltShield", "AquaScepter"];
    private static readonly string[] DungeonPinkPrimaryPool = ["BlueMoon", "Handgun", "Valor"];
    // WorldGen.GetDungeonLootAndChestStyle: style 4 rolls MagicMissile (ItemID 113).
    private static readonly string[] DungeonGreenPrimaryPool = ["CobaltShield", "AquaScepter", "Muramasa", "MagicMissile"];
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

    internal static string DungeonChestPrimaryForSeed(int seed, int wing) => wing switch
    {
        0 => PickVanillaLoot(seed, 0xD001u, DungeonPrimaryPool),
        1 => PickVanillaLoot(seed, 0xD002u, DungeonPinkPrimaryPool),
        2 => PickVanillaLoot(seed, 0xD003u, DungeonGreenPrimaryPool),
        _ => string.Empty,
    };

    public string DungeonChestPrimaryForTest(int seed, int wing) => DungeonChestPrimaryForSeed(seed, wing);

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
            AddStructureTorch(new Vector3I(isl.X - 2, isl.Top + 2, isl.Z - 2));
            AddStructureTorch(new Vector3I(isl.X + 2, isl.Top + 2, isl.Z - 2));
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

    private void EnsureStructureDecorations()
    {
        if (Terrain == null) return;
        var existingChests = new HashSet<string>();
        foreach (var node in GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest c) existingChests.Add(c.ChestKey);

        // Vanilla shallow wooden surface chests: one primary from WorldGen.AddBuriedChest's
        // 11-item surface pool, oriented with seed DungeonSide/NorthFlip and HorizontalScale.
        var surfaceSites = WorldFeatures.GetSurfaceChestSites();
        for (int i = 0; i < surfaceSites.Length; i++)
        {
            var site = surfaceSites[i];
            if (existingChests.Contains(site.Key)) continue;
            int sy = WorldFeatures.GetPlayableSurfaceY(site.X, site.Z) + 1;
            var surfaceLoot = new List<(string ItemId, int Amount)>
            {
                (SurfaceChestPrimaryForSeed(WorldPlan.Seed, i), 1),
            };
            // Vanilla WorldGen.FinishDrunkGen inserts MoonLordLegs (5001) into 1/15
            // existing chests during Drunk seed world generation. Deterministic 3D mapping:
            // Drunk worlds add it to the first surface chest.
            if (site.Key == "Surface1" && WorldPlan.DrunkWorld)
                surfaceLoot.Add(("MoonLordLegs", 1));
            AddStructureChest(site.Key, new Vector3I(site.X, sy, site.Z), surfaceLoot.ToArray());
        }

        // Vanilla Dungeon Gold Chests across all 3 catacomb wings (1 primary weapon/accessory + ShadowKey/Bones/Potions).
        // Vanilla WaterBolt is dropped by Dungeon bookshelf tile 50 frameX=90 / tile 707; since
        // those breakable bookshelf tiles are not placed yet, keep WaterBolt fixed in the first chest.
        int dTop = WorldFeatures.DungeonTopY;
        int dcx = WorldFeatures.DungeonCenterX, dcz = WorldFeatures.DungeonCenterZ;
        if (!existingChests.Contains("Dungeon"))
        {
            var dungeonLoot = new List<(string ItemId, int Amount)>
            {
                (DungeonChestPrimaryForSeed(WorldPlan.Seed, 0), 1), ("WaterBolt", 1),
                ("ShadowKey", 1), ("Bone", 25), ("HealingPotion", 4), ("GoldCoin", 6),
            };
            if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 0)) dungeonLoot.Add(("SilverBracer", 1));
            AddStructureChest("Dungeon", new Vector3I(dcx + 3, dTop - 17, dcz + 2), dungeonLoot.ToArray());
            AddStructureTorch(new Vector3I(dcx - 4, dTop - 16, dcz - 3));
            AddStructureTorch(new Vector3I(dcx + 4, dTop - 16, dcz + 3));
        }
        if (!existingChests.Contains("DungeonPink"))
        {
            var dungeonLoot = new List<(string ItemId, int Amount)>
            {
                (DungeonChestPrimaryForSeed(WorldPlan.Seed, 1), 1),
                ("Bone", 20), ("HealingPotion", 3), ("GoldCoin", 5),
            };
            if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 1)) dungeonLoot.Add(("SilverBracer", 1));
            AddStructureChest("DungeonPink", new Vector3I(dcx - 8, dTop - 37, dcz + 6), dungeonLoot.ToArray());
            AddStructureTorch(new Vector3I(dcx - 11, dTop - 35, dcz + 4));
        }
        if (!existingChests.Contains("DungeonGreen"))
        {
            var dungeonLoot = new List<(string ItemId, int Amount)>
            {
                (DungeonChestPrimaryForSeed(WorldPlan.Seed, 2), 1),
                ("Bone", 20), ("RecallPotion", 3), ("GoldCoin", 6),
            };
            if (DungeonChestSilverBracerForSeed(WorldPlan.Seed, 2)) dungeonLoot.Add(("SilverBracer", 1));
            AddStructureChest("DungeonGreen", new Vector3I(dcx + 8, dTop - 59, dcz - 6), dungeonLoot.ToArray());
            AddStructureTorch(new Vector3I(dcx + 11, dTop - 57, dcz - 4));
        }

        // Vanilla DungeonGlobalBiomeChests: five Dungeon biome chests hold the biome
        // weapons. Placed on the three catacomb vault floors as openable storage chests
        // (key-lock requirement not modeled yet).
        (int X, int Y, int Z)[] biomeChestSites =
        [
            (dcx - 5, dTop - 17, dcz + 3),
            (dcx - 2, dTop - 17, dcz - 4),
            (dcx - 12, dTop - 37, dcz + 9),
            (dcx + 4, dTop - 59, dcz - 9),
            (dcx + 11, dTop - 59, dcz - 9),
        ];
        var biomeChests = DungeonBiomeChestRules.WorldChests(BiomeDetector.WorldEvil);
        for (int i = 0; i < biomeChests.Count && i < biomeChestSites.Length; i++)
        {
            var spec = biomeChests[i];
            if (existingChests.Contains(spec.ChestKey)) continue;
            var site = biomeChestSites[i];
            AddStructureChest(spec.ChestKey, new Vector3I(site.X, site.Y, site.Z), (spec.WeaponItemId, 1));
            existingChests.Add(spec.ChestKey);
        }

        // Dungeon wing furniture sets and Underworld ruined-house Obsidian furniture:
        // placed as world furniture/storage dressers so mining recovers the matching item.
        int pvx = dcx - 8, pvz = dcz + 6, gvx = dcx + 8, gvz = dcz - 6;
        int hellX = WorldFeatures.HellFortCenterX, hellZ = WorldFeatures.HellFortCenterZ;
        int hellY = WorldFeatures.HellFortFloorY + 1;
        if (WorldFeatures.TryGetUnderworldRuinedHouse(out Vector3I obsidianClockSite))
        {
            ObsidianClockSiteForTest = obsidianClockSite;
            AddStructureFurnitureAt("ObsidianClock", obsidianClockSite);
        }
        (string Id, int X, int Y, int Z)[] furnitureSites =
        [
            ("BlueDungeonBookcase", dcx - 4, dTop - 17, dcz - 5),
            ("BlueDungeonBed", dcx + 2, dTop - 17, dcz - 5),
            ("BlueDungeonPiano", dcx - 4, dTop - 17, dcz - 2),
            ("BlueDungeonDresser", dcx + 4, dTop - 17, dcz - 2),
            ("BlueDungeonSofa", dcx - 4, dTop - 17, dcz + 2),
            ("BlueDungeonTable", dcx + 4, dTop - 17, dcz + 4),
            ("BlueDungeonWorkBench", dcx + 1, dTop - 17, dcz + 1),
            ("BlueDungeonChair", dcx - 5, dTop - 17, dcz + 1),
            ("PinkDungeonBookcase", pvx - 4, dTop - 37, pvz - 5),
            ("PinkDungeonBed", pvx + 2, dTop - 37, pvz - 5),
            ("PinkDungeonPiano", pvx - 4, dTop - 37, pvz - 2),
            ("PinkDungeonDresser", pvx + 3, dTop - 37, pvz - 2),
            ("PinkDungeonSofa", pvx - 4, dTop - 37, pvz + 2),
            ("PinkDungeonTable", pvx + 3, dTop - 37, pvz + 4),
            ("PinkDungeonWorkBench", pvx - 5, dTop - 37, pvz + 1),
            ("PinkDungeonChair", pvx + 4, dTop - 37, pvz + 2),
            ("GreenDungeonBookcase", gvx - 4, dTop - 59, gvz - 5),
            ("GreenDungeonBed", gvx + 2, dTop - 59, gvz - 5),
            ("GreenDungeonPiano", gvx - 4, dTop - 59, gvz + 2),
            ("GreenDungeonDresser", gvx + 3, dTop - 59, gvz + 2),
            ("GreenDungeonSofa", gvx - 3, dTop - 59, gvz - 1),
            ("GreenDungeonTable", gvx + 2, dTop - 59, gvz + 4),
            ("GreenDungeonWorkBench", gvx - 5, dTop - 59, gvz + 1),
            ("GreenDungeonChair", gvx + 5, dTop - 59, gvz - 4),
            ("ObsidianBookcase", hellX - 4, hellY, hellZ - 5),
            ("ObsidianBed", hellX + 2, hellY, hellZ - 5),
            ("ObsidianPiano", hellX - 4, hellY, hellZ - 2),
            ("ObsidianDresser", hellX + 3, hellY, hellZ + 4),
            ("ObsidianSofa", hellX - 3, hellY, hellZ + 2),
            ("ObsidianTable", hellX + 3, hellY, hellZ + 2),
            ("ObsidianWorkBench", hellX - 5, hellY, hellZ + 1),
            ("ObsidianChair", hellX + 5, hellY, hellZ - 1),
        ];
        foreach (var site in furnitureSites)
            AddStructureFurnitureAt(site.Id, new Vector3I(site.X, site.Y, site.Z));
        // These deterministic decoration arrays use absolute normal-surface coordinates;
        // skip them in Remix worlds rather than leaving floating props at old heights.
        if (!WorldPlan.RemixTerrainActive)
        {
            foreach (var site in StatueWorldRules.Sites)
                AddStructureSingleCellAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z));
            foreach (var site in BannerWorldRules.Sites)
                AddStructureBannerAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z), site.SupportBlock);
            foreach (var site in DungeonDecorRules.Sites)
                AddStructureSingleCellAt(site.ItemId, new Vector3I(site.X, site.Y, site.Z));
            foreach (var site in WallArtWorldRules.Sites)
                AddStructureWallArtAt(site);
        }
        EnsureDetonatorSource();

        // Subterranean Jungle Temple (buried deep inside Underground Jungle, top = TempleTopY).
        int tTop = WorldFeatures.TempleTopY;
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        if (!existingChests.Contains("JungleTemple"))
        {
            AddStructureChest("JungleTemple", new Vector3I(tcx + 3, tTop - 10, tcz + 2),
                ("LihzahrdPowerCell", 1), ("SolarTablet", 1), ("LihzahrdBrick", 20), ("HealingPotion", 4), ("GoldCoin", 8));
            AddStructureTorch(new Vector3I(tcx - 3, tTop - 8, tcz - 3));
            AddStructureTorch(new Vector3I(tcx + 3, tTop - 8, tcz + 3));
        }
        if (!existingChests.Contains("LihzahrdAltar"))
        {
            AddStructureChest("LihzahrdAltar", new Vector3I(tcx + 4, tTop - 30, tcz + 3),
                ("LihzahrdPowerCell", 2), ("SolarTablet", 1), ("LihzahrdBrick", 25), ("GoldCoin", 10), ("Torch", 12));
            AddStructureTorch(new Vector3I(tcx - 6, tTop - 27, tcz - 6));
            AddStructureTorch(new Vector3I(tcx + 6, tTop - 27, tcz + 6));
        }
        AddStructureStationIfMissing("LihzahrdAltar", new Vector3I(tcx, tTop - 29, tcz));

        // Corruption & Crimson chasm treasure chests (vanilla orb/heart weapons + Demon Altars).
        if (WorldPlan.HasCorruption)
        {
            int cTop = WorldFeatures.CorruptionSurfaceY;
            int ccx = WorldFeatures.CorruptionCenterX, ccz = WorldFeatures.CorruptionCenterZ;
            if (!existingChests.Contains("Shadow"))
            {
                AddStructureChest("Shadow", new Vector3I(ccx, cTop - 36, ccz),
                    (PickVanillaLoot(0xC001u, "Musket", "Vilethorn", "BallOHurt", "BandofStarpower"), 1),
                    ("ShadowOrb", 1), ("GoldCoin", 5), ("LesserHealingPotion", 4), ("Torch", 8));
                AddStructureTorch(new Vector3I(ccx - 1, cTop - 35, ccz));
                AddStructureTorch(new Vector3I(ccx + 1, cTop - 35, ccz));
            }
            AddStructureStationIfMissing("DemonAltar", new Vector3I(ccx + 2, cTop - 36, ccz));
        }

        if (WorldPlan.HasCrimson)
        {
            int crTop = WorldFeatures.CrimsonSurfaceY;
            int crcx = WorldFeatures.CrimsonCenterX, crcz = WorldFeatures.CrimsonCenterZ;
            if (!existingChests.Contains("Crimson"))
            {
                AddStructureChest("Crimson", new Vector3I(crcx, crTop - 30, crcz),
                    (PickVanillaLoot(0xC002u, "TheUndertaker", "CrimsonRod", "TheRottedFork", "PanicNecklace"), 1),
                    ("LifeCrystal", 1), ("GoldCoin", 5), ("LesserHealingPotion", 4), ("Torch", 8));
                AddStructureTorch(new Vector3I(crcx - 1, crTop - 29, crcz));
                AddStructureTorch(new Vector3I(crcx + 1, crTop - 29, crcz));
            }
            AddStructureStationIfMissing("DemonAltar", new Vector3I(crcx + 2, crTop - 30, crcz));
        }

        // Living Tree underground treasure room chest (LivingWoodWand + LeafWand).
        int ltx = WorldFeatures.LivingTreeCenterX, ltz = WorldFeatures.LivingTreeCenterZ;
        int ltTop = WorldFeatures.LivingTreeSurfaceY;
        if (!existingChests.Contains("LivingTree"))
        {
            var livingTreeLoot = new List<(string ItemId, int Amount)>
            {
                ("LivingWoodWand", 1), ("LeafWand", 1), ("Wood", 40), ("RecallPotion", 2), ("GoldCoin", 5),
            };
            if (LivingTreeAcornSlingshotForSeed(WorldPlan.Seed)) livingTreeLoot.Add(("AcornSlingshot", 1));
            string minecart = LivingTreeMinecartForSeed(WorldPlan.Seed);
            if (!string.IsNullOrEmpty(minecart)) livingTreeLoot.Add((minecart, 1));
            if (LivingTreeRunicPixieForSeed(WorldPlan.Seed)) livingTreeLoot.Add(("TheRunicPixie", 1));
            AddStructureChest("LivingTree", new Vector3I(ltx + 2, ltTop - 24, ltz + 2), livingTreeLoot.ToArray());
            AddStructureTorch(new Vector3I(ltx - 2, ltTop - 23, ltz - 2));
            AddStructureTorch(new Vector3I(ltx + 2, ltTop - 23, ltz - 2));
        }

        // Desert Pyramid Pharaoh Chest + Underground Desert Antlion Chest.
        int pyx = WorldFeatures.PyramidCenterX, pyz = WorldFeatures.PyramidCenterZ;
        int pyTop = WorldFeatures.PyramidSurfaceY;
        if (!existingChests.Contains("Pyramid"))
        {
            AddStructureChest("Pyramid", new Vector3I(pyx - 2, pyTop - 11, pyz),
                (PickVanillaLoot(0xB001u, "SandstorminaBottle", "FlyingCarpet", "PharaohsMask"), 1),
                ("GoldCoin", 12), ("Torch", 10));
            AddStructureTorch(new Vector3I(pyx - 4, pyTop - 9, pyz - 2));
            AddStructureTorch(new Vector3I(pyx + 1, pyTop - 9, pyz + 2));
        }
        if (!existingChests.Contains("DeadMansChest"))
        {
            // Vanilla DeadMansChestBiome places Dead Man's Sweater in the Dead Man's Chest.
            AddStructureChest("DeadMansChest", WorldSpecialRules.DeadMansChestSite, ("DeadMansSweater", 1));
            existingChests.Add("DeadMansChest");
        }
        if (!existingChests.Contains("UndergroundDesert"))
        {
            AddStructureChest("UndergroundDesert", new Vector3I(pyx, pyTop - 87, pyz),
                (PickVanillaLoot(0xB002u, "Extractinator", "MagicMirror", "SandstorminaBottle"), 1),
                ("Sandstone", 30), ("RecallPotion", 3), ("GoldCoin", 6));
            AddStructureTorch(new Vector3I(pyx - 2, pyTop - 86, pyz));
        }

        // Enchanted Sword Shrine Chest (90% EnchantedSword / 10% Terragrim per vanilla 1.4.5.8).
        int swx = WorldFeatures.SwordShrineCenterX, swz = WorldFeatures.SwordShrineCenterZ;
        int swTop = WorldFeatures.SwordShrineSurfaceY;
        if (!existingChests.Contains("SwordShrine"))
        {
            string sword = (WorldPlan.HashSeed(WorldPlan.Seed, 0x570Du) % 10u) == 0 ? "Terragrim" : "EnchantedSword";
            AddStructureChest("SwordShrine", new Vector3I(swx, swTop - 35, swz),
                (sword, 1), ("GoldCoin", 5));
            AddStructureTorch(new Vector3I(swx - 2, swTop - 34, swz));
        }

        // Underground Glowing Mushroom Biome Chest.
        int mux = WorldFeatures.MushroomCenterX, muz = WorldFeatures.MushroomCenterZ;
        int mucy = WorldFeatures.MushroomCenterY;
        if (!existingChests.Contains("MushroomCave"))
        {
            var mushroomLoot = new List<(string ItemId, int Amount)>
            {
                (PickVanillaLoot(0xA001u, "CloudInABottle", "BandOfRegeneration", "ShoeSpikes"), 1),
                ("GlowingMushroom", 25), ("HealingPotion", 3), ("GoldCoin", 6),
            };
            if (MushroomChestVanityForSeed(WorldPlan.Seed, 0))
            {
                mushroomLoot.Add(("MushroomHat", 1));
                mushroomLoot.Add(("MushroomVest", 1));
                mushroomLoot.Add(("MushroomPants", 1));
            }
            AddStructureChest("MushroomCave", new Vector3I(mux, mucy - 4, muz), mushroomLoot.ToArray());
            AddStructureTorch(new Vector3I(mux - 3, mucy - 3, muz - 2));
            AddStructureTorch(new Vector3I(mux + 3, mucy - 3, muz + 2));
        }

        // Underground Jungle Beehive / Shrine Chest.
        int hx = WorldFeatures.HiveCenterX, hz = WorldFeatures.HiveCenterZ, hcy = WorldFeatures.HiveCenterY;
        if (!existingChests.Contains("Beehive"))
        {
            AddStructureChest("Beehive", new Vector3I(hx + 4, hcy - 3, hz),
                (PickVanillaLoot(0x9001u, "AnkletoftheWind", "FeralClaws", "Boomstick", "StaffofRegrowth", "FiberglassFishingPole"), 1),
                ("BottledHoney", 5), ("Hive", 25), ("GoldCoin", 6));
            AddStructureTorch(new Vector3I(hx - 2, hcy - 2, hz));
            AddStructureTorch(new Vector3I(hx + 2, hcy - 2, hz));
        }

        // Marble Cave Gold Chest (1 vanilla cavern primary + Marble).
        int mx = WorldFeatures.MarbleCenterX, mz = WorldFeatures.MarbleCenterZ, mcy = WorldFeatures.MarbleCenterY;
        if (!existingChests.Contains("MarbleCave"))
        {
            AddStructureChest("MarbleCave", new Vector3I(mx, mcy - 3, mz),
                (PickVanillaLoot(0x8001u, "MagicMirror", "BandOfRegeneration", "FlareGun"), 1),
                ("Marble", 40), ("RecallPotion", 3), ("GoldCoin", 6));
            AddStructureTorch(new Vector3I(mx - 4, mcy - 2, mz - 2));
            AddStructureTorch(new Vector3I(mx + 4, mcy - 2, mz + 2));
        }

        // Granite Cave Gold Chest (1 vanilla cavern primary + Granite).
        int gx = WorldFeatures.GraniteCenterX, gz = WorldFeatures.GraniteCenterZ, gcy = WorldFeatures.GraniteCenterY;
        if (!existingChests.Contains("GraniteCave"))
        {
            AddStructureChest("GraniteCave", new Vector3I(gx, gcy - 4, gz),
                (PickVanillaLoot(0x8002u, "HermesBoots", "CloudInABottle", "ShoeSpikes"), 1),
                ("Granite", 40), ("RecallPotion", 3), ("GoldCoin", 6));
            AddStructureTorch(new Vector3I(gx - 3, gcy - 3, gz - 2));
            AddStructureTorch(new Vector3I(gx + 3, gcy - 3, gz + 2));
        }

        // Spider Cave Web Covered Chest (vanilla WebSlinger + potions).
        int sx = WorldFeatures.SpiderCenterX, sz = WorldFeatures.SpiderCenterZ, scy = WorldFeatures.SpiderCenterY;
        if (!existingChests.Contains("SpiderCave"))
        {
            AddStructureChest("SpiderCave", new Vector3I(sx, scy - 3, sz),
                ("WebSlinger", 1), ("LesserHealingPotion", 5), ("GoldCoin", 6), ("Torch", 10));
            AddStructureTorch(new Vector3I(sx - 2, scy - 2, sz - 2));
            AddStructureTorch(new Vector3I(sx + 2, scy - 2, sz + 2));
        }

        // Underwater Ocean Water Chests resting on West & East seabeds (WorldGen.UnderwaterChests).
        int oceanChestX = WorldFeatures.OceanChestAbsX;
        if (!existingChests.Contains("OceanWest"))
        {
            int wy = WorldFeatures.GetPlayableSurfaceY(-oceanChestX, 0);
            AddStructureChest("OceanWest", new Vector3I(-oceanChestX, wy + 1, 0),
                (PickVanillaLoot(0x7001u, "WaterWalkingBoots", "Flipper", "BreathingReed", "Trident"), 1),
                ("FlipperPotion", 2), ("GoldCoin", 5));
        }
        if (!existingChests.Contains("OceanEast"))
        {
            int ey = WorldFeatures.GetPlayableSurfaceY(oceanChestX, 0);
            AddStructureChest("OceanEast", new Vector3I(oceanChestX, ey + 1, 0),
                (PickVanillaLoot(0x7002u, "Trident", "Flipper", "WaterWalkingBoots", "BreathingReed"), 1),
                ("FlipperPotion", 2), ("GoldCoin", 5));
        }

        // Underworld Ruined Obsidian House Shadow Chest (1 vanilla Shadow Chest primary) + Hellforge station.
        int hfx = WorldFeatures.HellFortCenterX, hfz = WorldFeatures.HellFortCenterZ;
        int hfFloor = WorldFeatures.HellFortFloorY;
        if (!existingChests.Contains("ShadowHell"))
        {
            var shadowLoot = new List<(string ItemId, int Amount)>
            {
                (PickVanillaLoot(0x6660u, "Sunfury", "FlowerofFire", "Flamelash", "DarkLance", "HellwingBow"), 1),
                ("Hellstone", 20), ("HealingPotion", 4), ("GoldCoin", 10),
            };
            if (ShadowChestTreasureMagnetForSeed(WorldPlan.Seed, 0))
                shadowLoot.Add(("TreasureMagnet", 1));
            AddStructureChest("ShadowHell", new Vector3I(hfx, hfFloor + 1, hfz), shadowLoot.ToArray());
            AddStructureTorch(new Vector3I(hfx - 4, hfFloor + 2, hfz - 4));
            AddStructureTorch(new Vector3I(hfx + 4, hfFloor + 2, hfz + 4));
        }
        AddStructureStationIfMissing("Hellforge", new Vector3I(hfx + 3, hfFloor + 1, hfz - 2));
        if (WorldPlan.RemixTerrainActive)
        {
            // Light the Underworld starting mound so the remix spawn is readable at night.
            int sy = WorldFeatures.RemixSpawnFloorY;
            AddStructureTorch(new Vector3I(-3, sy + 2, -2));
            AddStructureTorch(new Vector3I(3, sy + 2, 2));
            AddStructureTorch(new Vector3I(-3, sy + 2, 2));
            AddStructureTorch(new Vector3I(3, sy + 2, -2));
        }
        EnsureSpecialSeedSources();
    }

    /// <summary>
    /// Ensures deterministic special-seed chest sources exist. Called after structure
    /// chest generation and from SetSpecialSeedFlagsForTest so seed flags set after
    /// world boot can be reflected in existing structure chests.
    /// </summary>
    private void EnsureSpecialSeedSources()
    {
        if (Terrain == null || GetTree() == null) return;
        bool drunk = WorldPlan.DrunkWorld, getGood = WorldPlan.GetGoodWorld;
        if (!drunk && !getGood) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_chest"))
        {
            if (node is not PlacedChest chest) continue;
            // Vanilla FinishDrunkGen chest pass (1/15 MoonLordLegs 5001, 1/30 RedPotion 678)
            // and FinishGetGoodWorld (1/10 RedPotion). Deterministic 3D mapping guarantees
            // one source per special seed on dedicated surface chests.
            if (drunk && chest.ChestKey == "Surface1" && chest.CountItem("MoonLordLegs") == 0)
                chest.AddItem("MoonLordLegs", 1);
            if (drunk && chest.ChestKey == "Surface2" && chest.CountItem("RedPotion") == 0)
                chest.AddItem("RedPotion", 1);
            if (getGood && chest.ChestKey == "Surface3" && chest.CountItem("RedPotion") == 0)
                chest.AddItem("RedPotion", 1);
        }
    }

    /// <summary>
    /// Vanilla WorldGen.IslandHouse generates DiscWall (WallID 82) behind the interior of
    /// floating-island Sunplate houses. Compressed 3D mapping: wall panels attach to the
    /// air-facing side of solid voxels bordering the clear 5x5x3 room interior; placed once
    /// before FinishRemixWorld wall conversion and persisted with NaturalSkyWallsSeeded.
    /// </summary>
    private void EnsureNaturalSkyIslandWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (Persistence.NaturalSkyWallsSeeded) return;
        var islands = new List<(int X, int Z, int Top)>
        {
            (WorldFeatures.SkyIslandCenterX, WorldFeatures.SkyIslandCenterZ, WorldFeatures.SkyIslandTopY),
            (WorldPlan.SkyIsland2X, WorldPlan.SkyIsland2Z, WorldFeatures.SkyIsland2TopY),
            (WorldPlan.SkyIsland3X, WorldPlan.SkyIsland3Z, WorldFeatures.SkyIsland3TopY),
        };
        var extraIslands = WorldPlan.ExtraSkyIslands;
        var extraTops = WorldFeatures.ExtraSkyIslandTopYs;
        for (int i = 0; i < extraIslands.Count && i < extraTops.Count; i++)
            islands.Add((extraIslands[i].X, extraIslands[i].Z, extraTops[i]));
        foreach (var (cx, cz, top) in islands)
            PlaceSkyIslandHouseWalls(cx, cz, top);
        Persistence.NaturalSkyWallsSeeded = true;
    }

    private void PlaceSkyIslandHouseWalls(int cx, int cz, int top)
    {
        var origin = new Vector3I(cx - 3, top, cz - 3);
        var size = new Vector3I(7, 8, 7);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = top + 1; y <= top + 4; y++)
            for (int z = cz - 2; z <= cz + 2; z++)
                for (int x = cx - 2; x <= cx + 2; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        if (ModelAt(solid) == 0) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, "DiscWall", 0);
                    }
                }
    }

    /// <summary>
    /// Vanilla 1.4.5.8 Dungeon entrance architectural details (stained glass windows, Skeletron /
    /// Moon Lord mosaics, Wrought Iron Fence balcony/brazier railings, interactive Dungeon Doors,
    /// Campfire braziers, hanging Dungeon lanterns, Water Candles, and entrance torches). Seeded
    /// once per world so player removals/edits survive save/reload.
    /// </summary>
    private void EnsureNaturalDungeonEntranceDetails()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (Persistence.NaturalDungeonEntranceSeeded) return;
        var primary = WorldSiteRegistry.FindByKey(WorldSiteRegistry.PrimaryDungeonSiteKey);
        if (primary != null)
            ApplyDungeonEntranceDetailsInternal(primary);
        Persistence.NaturalDungeonEntranceSeeded = true;
    }

    internal void ApplyDungeonEntranceDetailsInternal(WorldSite site)
    {
        if (Terrain == null || Walls == null || site.Kind != WorldSiteKind.Dungeon) return;
        var spec = DungeonEntranceBuilder.Resolve(site.X, site.Z, site.AnchorY, site.SurfaceY, site.Seed);
        var walls = new List<DungeonEntranceWall>(96);
        var props = new List<DungeonEntranceProp>(24);
        var torches = new List<Vector3I>(12);
        DungeonEntranceBuilder.CollectEntranceDetails(spec, walls, props, torches);

        for (int i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            if (!Walls.HasWall(w.SolidCell, w.Normal))
                Walls.PlaceWallWithVariant(w.SolidCell, w.Normal, w.WallId, 0);
        }

        for (int i = 0; i < props.Count; i++)
        {
            var p = props[i];
            if (p.IsDoor)
            {
                bool doorExists = false;
                foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
                    if (node is PlacedHouseItem d && GodotObject.IsInstanceValid(d) &&
                        !d.IsQueuedForDeletion() && d.VoxelPos == p.VoxelPos)
                    {
                        doorExists = true;
                        break;
                    }
                if (!doorExists)
                    PlacedHouseItem.SpawnDoor(this, p.ItemId, p.VoxelPos, false);
            }
            else
            {
                AddDungeonEntrancePropAt(p.ItemId, p.VoxelPos);
            }
        }

        for (int i = 0; i < torches.Count; i++)
            AddStructureTorch(torches[i]);
    }

    private void AddDungeonEntrancePropAt(string itemId, Vector3I voxelPos)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(itemId)) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem existing && GodotObject.IsInstanceValid(existing) &&
                !existing.IsQueuedForDeletion() && existing.VoxelPos == voxelPos)
                return;
        Vector3 worldPos = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
        var cells = PlacedHouseItem.FloorSize(itemId);
        if (cells.X > 0 && cells.X % 2 == 0)
            worldPos.X += Constants.BlockSize / 2f;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = itemId,
            VoxelPos = voxelPos,
            Position = worldPos,
        });
    }

    /// <summary>
    /// Vanilla WorldGen.NotTheBees turns eligible natural underground walls into
    /// HiveUnsafe (86); in this project the Underground Beehive chamber had no natural
    /// background walls yet. Seed HiveWall panels on the air-facing shell of the
    /// generated HiveBiome dome once (only for Not the Bees), persisted with
    /// NotTheBeesHiveWallsSeeded so player removals are preserved. HiveWall (108) uses
    /// the byte-identical Wall_86/Wall_108 sheet and blend group.
    /// </summary>
    private void EnsureNotTheBeesHiveWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesHiveWallsSeeded) return;
        PlaceHiveInteriorWalls(WorldFeatures.HiveCenterX, WorldFeatures.HiveCenterY, WorldFeatures.HiveCenterZ);
        Persistence.NotTheBeesHiveWallsSeeded = true;
    }

    /// <summary>
    /// Not the Bees natural wall coverage for the Glowing Mushroom biome cavity:
    /// vanilla converts MushroomUnsafe(80) to HiveUnsafe(86) while preserving
    /// MudUnsafe(15). Seed air-facing background panels once on the cave shell:
    /// Mud faces get MudWallUnsafe(15); MushroomGrass/GlowingMushroomBlock faces
    /// resolve through NotTheBeesWallIdFor(MushroomWallUnsafe) to project HiveWall
    /// (108, identical Wall_86 sheet). Persisted via NotTheBeesMushroomWallsSeeded.
    /// </summary>
    private void EnsureNotTheBeesMushroomWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesMushroomWallsSeeded) return;
        PlaceMushroomInteriorWalls(WorldFeatures.MushroomCenterX, WorldFeatures.MushroomCenterY, WorldFeatures.MushroomCenterZ);
        Persistence.NotTheBeesMushroomWallsSeeded = true;
    }

    private void PlaceMushroomInteriorWalls(int cx, int cy, int cz)
    {
        const int radiusX = 15, radiusY = 8, radiusZ = 13;
        var origin = new Vector3I(cx - radiusX, cy - radiusY, cz - radiusZ);
        var size = new Vector3I(radiusX * 2 + 1, radiusY * 2 + 1, radiusZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = cy - radiusY; y <= cy + radiusY; y++)
            for (int z = cz - radiusZ; z <= cz + radiusZ; z++)
                for (int x = cx - radiusX; x <= cx + radiusX; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        int model = ModelAt(solid);
                        if (model == 0) continue;
                        string solidId = Blocks.Id(model);
                        string wallId = solidId switch
                        {
                            "Mud" => WorldFeatures.NotTheBeesWallIdFor("MudWallUnsafe"),
                            "MushroomGrass" or "GlowingMushroomBlock" =>
                                WorldFeatures.NotTheBeesWallIdFor("MushroomWallUnsafe"),
                            _ => string.Empty,
                        };
                        if (string.IsNullOrEmpty(wallId)) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                    }
                }
    }

    public bool NotTheBeesMushroomWallsSeededForTest => Persistence.NotTheBeesMushroomWallsSeeded;

    private void PlaceHiveInteriorWalls(int cx, int cy, int cz)
    {
        const int halfX = 11, halfY = 9, halfZ = 11;
        var origin = new Vector3I(cx - halfX, cy - halfY, cz - halfZ);
        var size = new Vector3I(halfX * 2 + 1, halfY * 2 + 1, halfZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(Vector3I cell)
        {
            var local = cell - origin;
            if (local.X < 0 || local.X >= size.X || local.Y < 0 || local.Y >= size.Y ||
                local.Z < 0 || local.Z >= size.Z) return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        bool IsHiveShell(int model) =>
            model != 0 && Blocks.Id(model) is "HiveBlock" or "HoneyBlock" or "CrispyHoneyBlock" or "HoneyPlatform";
        string wallId = WorldFeatures.NotTheBeesWallIdFor("HiveWall");
        Vector3I[] directions =
        [
            Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward,
        ];
        for (int y = cy - halfY; y <= cy + halfY; y++)
            for (int z = cz - halfZ; z <= cz + halfZ; z++)
                for (int x = cx - halfX; x <= cx + halfX; x++)
                {
                    var air = new Vector3I(x, y, z);
                    if (ModelAt(air) != 0) continue;
                    foreach (var dir in directions)
                    {
                        var solid = air + dir;
                        if (!IsHiveShell(ModelAt(solid))) continue;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                    }
                }
    }

    public bool NotTheBeesHiveWallsSeededForTest => Persistence.NotTheBeesHiveWallsSeeded;
    public int NotTheBeesConvertWallTypeForTest(int wallId) => WorldFeatures.NotTheBeesConvertWallType(wallId);
    public string NotTheBeesWallIdForTest(string wallId) => WorldFeatures.NotTheBeesWallIdFor(wallId);

    /// <summary>
    /// Not the Bees natural background walls for generated Dungeon and Jungle Temple
    /// cavities: Dungeon Blue/Green/Pink/Cracked bricks get matching Dungeon wall sheets
    /// (BlueBrickWallUnsafe 7 / GreenBrickWallUnsafe 8 / PinkBrickWallUnsafe 9) painted
    /// DeepOrange(14) like vanilla NotTheBees wallColor(14); LihzahrdBrick faces get
    /// protected LihzahrdWallUnsafe(87) (excluded from Hive conversion). Seeded once.
    /// </summary>
    private void EnsureNotTheBeesStructureWalls()
    {
        if (Terrain == null || Walls == null || Persistence == null) return;
        if (!WorldPlan.NotTheBeesWorld) return;
        if (Persistence.NotTheBeesStructureWallsSeeded) return;
        PlaceNotTheBeesDungeonWalls();
        PlaceNotTheBeesTempleWalls();
        Persistence.NotTheBeesStructureWallsSeeded = true;
    }

    private void PlaceNotTheBeesDungeonWalls()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(int x, int y, int z) =>
            x < 0 || x >= size.X || y < 0 || y >= size.Y || z < 0 || z >= size.Z
                ? 0 : (int)buffer.GetVoxel(x, y, z, channel);
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Back, Vector3I.Forward];
        var paint = new PaintCellData(WorldPlan.NotTheBeesDungeonPaintColor, 0);
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    if (ModelAt(x, y, z) != 0) continue;
                    var air = origin + new Vector3I(x, y, z);
                    foreach (var dir in dirs)
                    {
                        var local = new Vector3I(x, y, z) + dir;
                        int model = ModelAt(local.X, local.Y, local.Z);
                        if (model == 0) continue;
                        string wallId = Blocks.Id(model) switch
                        {
                            "BlueDungeonBrick" or "CrackedBlueBrick" => "BlueBrickWallUnsafe",
                            "GreenDungeonBrick" or "CrackedGreenBrick" => "GreenBrickWallUnsafe",
                            "PinkDungeonBrick" or "CrackedPinkBrick" => "PinkBrickWallUnsafe",
                            _ => string.Empty,
                        };
                        if (string.IsNullOrEmpty(wallId)) continue;
                        var solid = air + dir;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, wallId, 0);
                        WorldPaint.SetWall(this, solid, normal, paint);
                    }
                }
    }

    private void PlaceNotTheBeesTempleWalls()
    {
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ, top = WorldFeatures.TempleTopY;
        var origin = new Vector3I(cx - 14, top - 33, cz - 14);
        var size = new Vector3I(29, 35, 29);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int ModelAt(int x, int y, int z) =>
            x < 0 || x >= size.X || y < 0 || y >= size.Y || z < 0 || z >= size.Z
                ? 0 : (int)buffer.GetVoxel(x, y, z, channel);
        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Back, Vector3I.Forward];
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    if (ModelAt(x, y, z) != 0) continue;
                    var air = origin + new Vector3I(x, y, z);
                    foreach (var dir in dirs)
                    {
                        var local = new Vector3I(x, y, z) + dir;
                        int model = ModelAt(local.X, local.Y, local.Z);
                        if (model == 0 || Blocks.Id(model) != "LihzahrdBrick") continue;
                        var solid = air + dir;
                        var normal = -dir;
                        if (Walls.HasWall(solid, normal)) continue;
                        Walls.PlaceWallWithVariant(solid, normal, "LihzahrdWallUnsafe", 0);
                    }
                }
    }

    public bool NotTheBeesStructureWallsSeededForTest => Persistence.NotTheBeesStructureWallsSeeded;

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld converts CloudWall (73) and DiscWall (82) to
    /// FleshBlockWall (77) on Crimson worlds or LesionBlockWall (233) on Corruption worlds
    /// (Drunk+Remix splits by world X half). Runs once after natural sky-island walls and is
    /// persisted via RemixWallConversionSeeded.
    /// </summary>
    private void EnsureRemixWallConversion()
    {
        if (Walls == null || Persistence == null) return;
        if (!WorldPlan.RemixTerrainActive) return;
        if (Persistence.RemixWallConversionSeeded) return;
        ConvertRemixWalls();
        Persistence.RemixWallConversionSeeded = true;
    }

    private int ConvertRemixWalls()
    {
        if (Walls == null) return 0;
        var targets = new List<(Vector3I Solid, Vector3I Normal, int Variant)>();
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId is not ("CloudWall" or "DiscWall")) continue;
            targets.Add((solid, normal, Walls.GetWallStoredVariant(solid, normal)));
        }
        int converted = 0;
        foreach (var (solid, normal, variant) in targets)
        {
            // Wall panels sit on the air cell's boundary; use the wall cell world X for the
            // Drunk+Remix left/right split.
            var air = solid + normal;
            string target = WorldPlan.RemixFinishWallIdForX(air.X, WorldPlan.Evil,
                WorldPlan.DrunkWorld, WorldPlan.Seed);
            if (Walls.SetWallType(solid, normal, target, variant)) converted++;
        }
        return converted;
    }

    public int ConvertRemixWallsForTest() => ConvertRemixWalls();

    private int _drunkDungeonPaintColor;
    private int _getGoodDungeonPaintColor;
    private string _drunkDungeonPaintFinalStyle = string.Empty;
    private string _getGoodDungeonPaintFinalStyle = string.Empty;
    private int _drunkDungeonPaintScannedBricks;
    private int _getGoodDungeonPaintScannedBricks;

    /// <summary>
    /// Vanilla FinishDrunkGen / FinishGetGoodWorld / FinishRemixWorld paint Dungeon bricks
    /// and Lihzahrd temple bricks. FinishDrunkGen and FinishGetGoodWorld scan dungeon
    /// bricks for one color 13..24 (temple colors 16 and 17); FinishRemixWorld runs last
    /// and repaints every dungeon/cracked and exposed temple brick DeepPurple 22 on
    /// Corruption or DeepRed 13 on Crimson (Drunk+Remix splits by world X half).
    /// Background walls are player-placed panels in this project, so these helpers seed
    /// WorldPaint block colors once; persisted flags preserve later player
    /// re-paints/scrapes instead of regenerating worldgen paint on reload.
    /// </summary>
    private void EnsureSpecialSeedDungeonPaint()
    {
        if (Terrain == null || Persistence == null) return;
        // Vanilla WorldGen order: NotTheBees color(14) first, then FinishDrunkGen /
        // FinishGetGoodWorld random selected color, then FinishRemixWorld 22/13 overwrite.
        if (WorldPlan.NotTheBeesWorld && !Persistence.NotTheBeesDungeonPaintSeeded)
        {
            PaintGeneratedNotTheBeesDungeonBricks();
            Persistence.NotTheBeesDungeonPaintSeeded = true;
        }
        if (WorldPlan.DrunkWorld)
        {
            if (!Persistence.DrunkDungeonPaintSeeded)
            {
                var (color, _, _) = PaintGeneratedDungeonBricks(getGood: false, apply: true);
                _drunkDungeonPaintColor = color;
                // FinishDrunkGen paints dungeon walls BlackPaint(25).
                PaintNaturalDungeonWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.DrunkDungeonPaintSeeded = true;
            }
            if (!Persistence.DrunkTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(WorldPlan.DrunkTemplePaintColor);
                // FinishDrunkGen paints temple wall 87 with its DeepLime(16) b color.
                PaintNaturalTempleWalls(WorldPlan.DrunkTemplePaintColor);
                Persistence.DrunkTemplePaintSeeded = true;
            }
        }
        if (WorldPlan.GetGoodWorld)
        {
            if (!Persistence.GetGoodDungeonPaintSeeded)
            {
                var (color, _, _) = PaintGeneratedDungeonBricks(getGood: true, apply: true);
                _getGoodDungeonPaintColor = color;
                // FinishGetGoodWorld wallColor(b) skipped for Drunk and Not the Bees worlds.
                if (!WorldPlan.DrunkWorld && !WorldPlan.NotTheBeesWorld)
                    PaintNaturalDungeonWalls(color);
                Persistence.GetGoodDungeonPaintSeeded = true;
            }
            if (!Persistence.GetGoodTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(WorldPlan.GetGoodTemplePaintColor);
                // FinishGetGoodWorld always paints temple wall 87 BlackPaint(25).
                PaintNaturalTempleWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.GetGoodTemplePaintSeeded = true;
            }
        }
        if (WorldPlan.RemixTerrainActive)
        {
            if (!Persistence.RemixDungeonPaintSeeded)
            {
                PaintGeneratedRemixDungeonBricks();
                // FinishRemixWorld paints dungeon walls BlackPaint(25).
                PaintNaturalDungeonWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.RemixDungeonPaintSeeded = true;
            }
            if (!Persistence.RemixTemplePaintSeeded)
            {
                PaintLihzahrdTemplePaint(0, remixSplit: true);
                // FinishRemixWorld paints temple wall 87 BlackPaint(25).
                PaintNaturalTempleWalls(WorldPlan.StructureBlackWallPaintColor);
                Persistence.RemixTemplePaintSeeded = true;
            }
        }
    }

    private void PaintNaturalDungeonWalls(int color)
    {
        if (Walls == null) return;
        var paint = new PaintCellData(color, 0);
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId is "BlueBrickWallUnsafe" or "GreenBrickWallUnsafe" or "PinkBrickWallUnsafe")
                WorldPaint.SetWall(this, solid, normal, paint);
        }
    }

    private void PaintNaturalTempleWalls(int color)
    {
        if (Walls == null) return;
        var paint = new PaintCellData(color, 0);
        foreach (var (solid, normal, wallId) in Walls.ExportWalls())
        {
            if (wallId == "LihzahrdWallUnsafe")
                WorldPaint.SetWall(this, solid, normal, paint);
        }
    }

    private readonly List<Vector3I> _getGoodLavaPocketCells = new();

    private static (Vector3I Origin, Vector3I Size) GetGoodAshLavaRegion()
    {
        const int halfX = WorldFeatures.GoodAshLavaRegionHalfX;
        const int halfZ = WorldFeatures.GoodAshLavaRegionHalfZ;
        const int halfY = 24;
        int cx = WorldFeatures.HellFortCenterX, cz = WorldFeatures.HellFortCenterZ;
        int cy = WorldFeatures.HellFortFloorY;
        return (new Vector3I(cx - halfX, cy - halfY, cz - halfZ),
            new Vector3I(halfX * 2 + 1, halfY * 2 + 1, halfZ * 2 + 1));
    }

    /// <summary>
    /// Vanilla WorldGen.FinishGetGoodWorld turns 1/15 Ash tiles into lava pockets
    /// (non-Remix worlds only). Compressed 3D mapping: the deterministic terrain pass in
    /// WorldFeatures removes selected exposed Underworld floor Ash cells in the bounded
    /// Hell Fortress region; this helper seeds one full lava simulation cell per final
    /// air pocket once and persists GetGoodLavaPocketsSeeded so player changes survive
    /// reloads.
    /// </summary>
    private void EnsureSpecialSeedAshLavaPockets()
    {
        _getGoodLavaPocketCells.Clear();
        if (Terrain == null || FluidSystem == null || Persistence == null) return;
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return;
        if (Persistence.GetGoodLavaPocketsSeeded) return;
        ScanGoodAshLavaRegion(seedPockets: true);
        Persistence.GetGoodLavaPocketsSeeded = true;
    }

    private int ScanGoodAshLavaRegion(bool seedPockets)
    {
        if (!WorldPlan.GetGoodWorld || WorldPlan.RemixTerrainActive) return 0;
        var (origin, size) = GetGoodAshLavaRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int candidates = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 1; y < size.Y - 1; y++)
                {
                    if ((int)buffer.GetVoxel(x, y, z, channel) != 0) continue;
                    if ((int)buffer.GetVoxel(x, y + 1, z, channel) != 0) continue;
                    int belowModel = (int)buffer.GetVoxel(x, y - 1, z, channel);
                    if (belowModel == 0 || Blocks.Id(belowModel) != "AshBlock") continue;
                    var cell = origin + new Vector3I(x, y, z);
                    if (!WorldFeatures.IsGoodAshLavaPocketCandidate(cell.X, cell.Y, cell.Z)) continue;
                    candidates++;
                    if (!seedPockets || !WorldFeatures.IsGoodAshLavaPocketCell(cell.X, cell.Y, cell.Z)) continue;
                    _getGoodLavaPocketCells.Add(cell);
                    FluidSystem.SetSimulationCell(cell, FluidType.Lava, FluidSystem.MaxCellLevel);
                }
        return candidates;
    }

    private static DungeonEntranceSpec PrimaryDungeonSpec() =>
        DungeonEntranceBuilder.Resolve(
            WorldFeatures.DungeonCenterX, WorldFeatures.DungeonCenterZ,
            WorldFeatures.DungeonTopY, WorldFeatures.DungeonSurfaceY, WorldPlan.Seed);

    private static (Vector3I Origin, Vector3I Size) GetDungeonPaintRegion() =>
        DungeonEntranceBuilder.GetPaintRegion(PrimaryDungeonSpec());

    public Vector3I DungeonPaintRegionOriginForTest => GetDungeonPaintRegion().Origin;
    public Vector3I DungeonPaintRegionSizeForTest => GetDungeonPaintRegion().Size;
    public string PrimaryDungeonEntranceStyleForTest => PrimaryDungeonSpec().Style.ToString();
    public string PrimaryDungeonColorForTest => PrimaryDungeonSpec().Color.ToString();
    public string PrimaryDungeonWindowStyleForTest => PrimaryDungeonSpec().WindowStyle.ToString();

    public void SetDungeonEntranceOverridesForTest(int style, int color, int windowStyle, int domeTrees = -1)
    {
        DungeonEntranceBuilder.EntranceStyleOverrideForTest = style;
        DungeonEntranceBuilder.ColorOverrideForTest = color;
        DungeonEntranceBuilder.WindowStyleOverrideForTest = windowStyle;
        DungeonEntranceBuilder.DomePillarTreesOverrideForTest = domeTrees;
    }

    public void ResetDungeonEntranceOverridesForTest() =>
        DungeonEntranceBuilder.ResetTestOverrides();

    private (int Color, string FinalStyle, int ScannedBricks) PaintGeneratedDungeonBricks(
        bool getGood, bool apply)
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var samples = new List<WorldPlan.DungeonPaintSample>();
        var brickCells = new List<Vector3I>();
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    brickCells.Add(origin + new Vector3I(x, y, z));
                    if (id is "BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick")
                        samples.Add(new WorldPlan.DungeonPaintSample(
                            origin.X + x, origin.Y + y, origin.Z + z, id));
                }
        var mode = getGood
            ? WorldPlan.FinishDungeonPaintMode.GetGood
            : WorldPlan.FinishDungeonPaintMode.Drunk;
        var (color, finalStyle, scanned) = WorldPlan.ComputeFinishDungeonPaintColor(
            samples, mode, WorldPlan.Seed, getGood ? 0x600Du : 0xD0F1u);
        if (getGood)
        {
            _getGoodDungeonPaintFinalStyle = finalStyle;
            _getGoodDungeonPaintScannedBricks = scanned;
        }
        else
        {
            _drunkDungeonPaintFinalStyle = finalStyle;
            _drunkDungeonPaintScannedBricks = scanned;
        }
        if (apply)
        {
            var paint = new PaintCellData(color, 0);
            foreach (var cell in brickCells)
                WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
        }
        return (color, finalStyle, scanned);
    }

    /// <summary>Vanilla WorldGen.NotTheBees paints every active dungeon/cracked brick
    /// tile DeepOrangePaint(14) (and dungeon walls color 14; this project's dungeon has
    /// no generated background walls yet). Runs before GetGood/Drunk/Remix paint.</summary>
    private void PaintGeneratedNotTheBeesDungeonBricks()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var paint = new PaintCellData(WorldPlan.NotTheBeesDungeonPaintColor, 0);
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    WorldPaint.SetBlock(this, origin + new Vector3I(x, y, z), paint,
                        syncCoating: false, replicate: false);
                }
    }

    /// <summary>Vanilla FinishRemixWorld repaints all dungeon/cracked bricks after
    /// FinishDrunkGen/FinishGetGoodWorld: DeepPurple 22 on Corruption worlds or DeepRed 13
    /// on Crimson worlds, split by world X half in Drunk+Remix worlds.</summary>
    private void PaintGeneratedRemixDungeonBricks()
    {
        var (origin, size) = GetDungeonPaintRegion();
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                var paint = new PaintCellData(
                    WorldPlan.RemixFinishPaintColorForX(origin.X + x, WorldPlan.Evil,
                        WorldPlan.DrunkWorld, WorldPlan.Seed), 0);
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (id is not ("BlueDungeonBrick" or "GreenDungeonBrick" or "PinkDungeonBrick" or
                        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick"))
                        continue;
                    WorldPaint.SetBlock(this, origin + new Vector3I(x, y, z), paint,
                        syncCoating: false, replicate: false);
                }
            }
    }

    /// <summary>
    /// Vanilla FinishDrunkGen / FinishGetGoodWorld / FinishRemixWorld paint every active
    /// LihzahrdBrick (TileID 226), including interior bricks that only become visible
    /// after mining the outer shell. Drunk/GetGood also color adjacent JungleGrass
    /// (TileID 60) sitting directly on a brick; Remix colors adjacent JunglePlants
    /// (TileID 61 / JungleRose model) instead. TileID 137 temple traps are wiring devices
    /// in this project, not voxel cells, so they are not overlay-painted here.
    /// </summary>
    private void PaintLihzahrdTemplePaint(int color, bool remixSplit = false)
    {
        // Temple bounds: stepped hull/body/cavity x/z +-12..15, y TempleTopY-32..TempleTopY.
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ;
        var origin = new Vector3I(cx - 15, WorldFeatures.TempleTopY - 34, cz - 15);
        var size = new Vector3I(31, 36, 31);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        using (var generator = new Generator())
            generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int brickModel = Blocks.Model("LihzahrdBrick");
        if (brickModel <= 0) return;
        int adjacentGrassModel = Blocks.Model(remixSplit ? "JungleRose" : "JungleGrass");
        var painted = new HashSet<Vector3I>();
        int PaintedColorForX(int localX) => remixSplit
            ? WorldPlan.RemixFinishPaintColorForX(origin.X + localX, WorldPlan.Evil,
                WorldPlan.DrunkWorld, WorldPlan.Seed)
            : color;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                var paint = new PaintCellData(PaintedColorForX(x), 0);
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model == brickModel)
                    {
                        var cell = origin + new Vector3I(x, y, z);
                        WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
                        painted.Add(cell);
                    }
                    else if (adjacentGrassModel > 0 && model == adjacentGrassModel && y > 0 &&
                        (int)buffer.GetVoxel(x, y - 1, z, channel) == brickModel)
                    {
                        var cell = origin + new Vector3I(x, y, z);
                        if (painted.Add(cell))
                            WorldPaint.SetBlock(this, cell, paint, syncCoating: false, replicate: false);
                    }
                }
            }
    }

    /// <summary>Deterministic seed flags setup for special-seed regression tests.</summary>
    public void SetSpecialSeedFlagsForTest(bool drunk, bool getGood, bool remix)
    {
        WorldPlan.SetSpecialSeedFlags(drunk, getGood, remix, false);
        EnsureSpecialSeedSources();
    }

    /// <summary>Deterministic special-seed setup including vanilla Not the Bees.</summary>
    public void SetSpecialSeedFlagsWithNotTheBeesForTest(bool drunk, bool getGood, bool remix, bool notTheBees)
    {
        WorldPlan.SetSpecialSeedFlags(drunk, getGood, remix, notTheBees);
        EnsureSpecialSeedSources();
    }

    public bool DrunkWorldActiveForTest => WorldPlan.DrunkWorld;
    public bool GetGoodWorldActiveForTest => WorldPlan.GetGoodWorld;
    public bool NotTheBeesWorldActiveForTest => WorldPlan.NotTheBeesWorld;
    public bool GetGoodLavaPocketsSeededForTest => Persistence.GetGoodLavaPocketsSeeded;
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
    private const float BartenderSpawnRollIntervalSeconds = 0.75f;
    private const float BartenderForcedSpawnSeconds = 30f;
    private bool _bartenderEncounterUnlocked;
    private float _bartenderSpawnRollTimer;
    private float _bartenderSpawnElapsed;

    /// <summary>Runtime + disk-backed state for the vanilla savedBartender flag.</summary>
    public bool BartenderRescued { get; private set; }
    public bool BartenderEncounterUnlocked => _bartenderEncounterUnlocked;
    public bool BartenderSpawnPending => _bartenderEncounterUnlocked && !BartenderRescued;
    public int BartenderSpawnRollRandomCalls { get; private set; }
    public bool CanFindBartender => IsBossDefeated("EaterOfWorlds") || IsBossDefeated("BrainOfCthulhu");

    /// <summary>True if a Tavernkeep or unconscious Tavernkeep (NPC 579) currently exists.</summary>
    public bool HasBartenderNpc()
    {
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
            if (node is entities.npcs.Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                npc.TypeId is "Tavernkeep" or "BartenderUnconscious")
                return true;
        return false;
    }

    public bool HasUnconsciousBartender()
    {
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
            if (node is entities.npcs.Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                npc.TypeId == "BartenderUnconscious")
                return true;
        return false;
    }

    /// <summary>Vanilla savedBartender flag, persisted next to world_state.json.</summary>
    public void LoadBartenderProgress()
    {
        if (string.IsNullOrEmpty(WorldName)) return;
        try
        {
            string path = System.IO.Path.Combine(WorldFile.GetWorldDataPath(WorldName), "bartender_progress.json");
            if (System.IO.File.Exists(path) && CanFindBartender &&
                System.IO.File.ReadAllText(path).Trim() == "true")
                BartenderRescued = true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[NPC] Could not read bartender progress: {ex.Message}");
        }
    }

    private void SaveBartenderProgress()
    {
        if (string.IsNullOrEmpty(WorldName)) return;
        try
        {
            string dir = WorldFile.GetWorldDataPath(WorldName);
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "bartender_progress.json"),
                BartenderRescued ? "true" : "false");
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[NPC] Could not save bartender progress: {ex.Message}");
        }
    }

    private void InitializeBartenderEncounter()
    {
        LoadBartenderProgress();
        if (BartenderRescued)
        {
            TrySpawnTavernkeep();
            return;
        }
        if (CanFindBartender)
        {
            _bartenderEncounterUnlocked = true;
            _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
            _bartenderSpawnElapsed = 0f;
        }
    }

    /// <summary>Called when Eater of Worlds / Brain of Cthulhu is defeated (vanilla ReadyToFindBartender).</summary>
    public void OnBartenderUnlocked()
    {
        if (BartenderRescued)
        {
            TrySpawnTavernkeep();
            return;
        }
        if (!CanFindBartender || HasBartenderNpc()) return;
        _bartenderEncounterUnlocked = true;
        _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
        // First roll soon, with a guaranteed fallback spawn after the encounter timer.
        _bartenderSpawnElapsed = 0f;
    }

    private void UpdateBartenderEncounter(float dt)
    {
        if (!_bartenderEncounterUnlocked || BartenderRescued) return;
        if (Network?.IsClient == true) return;
        if (!CanFindBartender)
        {
            _bartenderEncounterUnlocked = false;
            return;
        }
        if (HasBartenderNpc())
        {
            // An unconscious NPC 579 is already waiting to be rescued.
            _bartenderEncounterUnlocked = false;
            return;
        }
        _bartenderSpawnRollTimer -= dt;
        _bartenderSpawnElapsed += dt;
        if (_bartenderSpawnRollTimer > 0f) return;
        _bartenderSpawnRollTimer = BartenderSpawnRollIntervalSeconds;
        if (TryRollUnconsciousBartenderSpawn())
            return;
        if (_bartenderSpawnElapsed >= BartenderForcedSpawnSeconds)
            SpawnUnconsciousBartenderInternal(null);
    }

    /// <summary>
    /// Vanilla town spawn roll: after Eater of Worlds / Brain of Cthulhu, while no
    /// Tavernkeep is saved and no NPC 579 exists, a 1/80 roll spawns the unconscious
    /// Tavernkeep. Pass forcedRoll = 0/1 for deterministic tests.
    /// </summary>
    public bool TryRollUnconsciousBartenderSpawn(int forcedRoll = -1)
    {
        if (!CanFindBartender || BartenderRescued || SpawnManager == null) return false;
        if (HasBartenderNpc()) return false;
        int roll;
        if (forcedRoll >= 0)
        {
            roll = forcedRoll;
        }
        else
        {
            roll = GD.RandRange(0, 79);
            BartenderSpawnRollRandomCalls++;
        }
        if (roll != 0) return false;
        return SpawnUnconsciousBartenderInternal(null) != null;
    }

    /// <summary>Spawn the unconscious Tavernkeep (NPC 579) at an explicit position (tests/showcase).</summary>
    public entities.npcs.Npc? SpawnUnconsciousBartenderAt(Vector3 worldPosition) =>
        SpawnUnconsciousBartenderInternal(worldPosition);

    private entities.npcs.Npc? SpawnUnconsciousBartenderInternal(Vector3? explicitWorldPosition)
    {
        if (!CanFindBartender || BartenderRescued || SpawnManager == null) return null;
        if (HasBartenderNpc()) return null;
        Vector3 position = explicitWorldPosition ?? PickRandomBartenderSpawnPosition();
        var npc = SpawnManager.SpawnNpcAtPosition("BartenderUnconscious", position);
        if (npc == null) return null;
        _bartenderEncounterUnlocked = false;
        _bartenderSpawnElapsed = 0f;
        GD.Print($"[NPC] Unconscious Tavernkeep (NPC 579) is lying near {position}");
        return npc;
    }

    private Vector3 PickRandomBartenderSpawnPosition()
    {
        if (Terrain == null || Player == null || !GodotObject.IsInstanceValid(Player))
            return GlobalPosition;
        Vector3 playerWorld = Player.GlobalPosition;
        Vector3I local = (Vector3I)Terrain.ToLocal(playerWorld).Floor();
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        int distanceBlocks = Mathf.RoundToInt((float)GD.RandRange(12.0, 24.0)); // 6-12 meters
        int dx = Mathf.RoundToInt(Mathf.Cos(angle) * distanceBlocks);
        int dz = Mathf.RoundToInt(Mathf.Sin(angle) * distanceBlocks);
        int surface = WorldFeatures.GetSpawnGroundHeight(local.X + dx, local.Z + dz);
        return Terrain.ToGlobal(new Vector3(local.X + dx + 0.5f, surface + 1, local.Z + dz + 0.5f)) + Vector3.Up * 1.1f;
    }

    /// <summary>Talk-to rescue: NPC 579 wakes up into Tavernkeep NPC 550 in place.</summary>
    public void RescueBartender(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.TypeId != "BartenderUnconscious")
            return;
        npc.WakeIntoBartender();
        if (Player != null && GodotObject.IsInstanceValid(Player))
            npc.HasMovedIn = CheckHousingNear(Player.GlobalPosition);
        npc.HomePosition = npc.GlobalPosition;
        BartenderRescued = true;
        _bartenderEncounterUnlocked = false;
        _bartenderSpawnElapsed = 0f;
        SaveBartenderProgress();
        audio.SoundManager.Play("Item_28", -4f, 0.05f);
        GD.Print("[NPC] Unconscious Man woke up: the Tavernkeep has joined the town.");
    }

    /// <summary>Tavernkeep moves in after the Eater of Worlds or Brain of Cthulhu is defeated.</summary>
    public void TrySpawnTavernkeep()
    {
        if (!CanFindBartender) return;
        if (SpawnManager == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead) continue;
            if (npc.TypeId == "Tavernkeep")
            {
                BartenderRescued = true;
                _bartenderEncounterUnlocked = false;
                SaveBartenderProgress();
                return;
            }
            if (npc.TypeId == "BartenderUnconscious")
            {
                RescueBartender(npc);
                return;
            }
        }
        BartenderRescued = true;
        _bartenderEncounterUnlocked = false;
        SpawnManager.SpawnNpcNearSpawn("Tavernkeep", -18, -6);
        SaveBartenderProgress();
    }

    // ===== Bound town NPC rescue chain (vanilla NPC 105/106/123/354/376/589) =====
    private const float BoundNpcSpawnRollIntervalSeconds = 0.75f;
    private const float BoundNpcForcedSpawnSeconds = 30f;
    private readonly Dictionary<string, float> _boundNpcSpawnElapsed = new();
    private float _boundNpcSpawnRollTimer;
    public int BoundNpcSpawnRollRandomCalls { get; private set; }
    public int BoundNpcSpawnRollOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla NPC.downedGoblins world flag (Goblin Army defeated).</summary>
    public bool DownedGoblins => Persistence.DownedGoblins;
    public bool SavedGoblin => Persistence.SavedGoblin;
    public bool SavedWizard => Persistence.SavedWizard;
    public bool SavedMech => Persistence.SavedMech;
    public bool SavedMechanic => Persistence.SavedMech;
    public bool SavedStylist => Persistence.SavedStylist;
    public bool SavedAngler => Persistence.SavedAngler;
    public bool SavedGolfer => Persistence.SavedGolfer;

    /// <summary>Mark the vanilla NPC.downedGoblins world progress flag (called on Goblin Army defeat).</summary>
    public void MarkGoblinArmyDefeated() => Persistence.DownedGoblins = true;

    // ===== Halloween seasonal town shop stock (vanilla Main.halloween) =====
    /// <summary>Test override: -1 uses system date, 0/1 forces the Halloween season off/on.</summary>
    public int HalloweenSeasonOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla Main.isHalloweenDateNow / checkHalloween: October 10 through November 1.</summary>
    public bool IsHalloweenSeason => HalloweenSeasonOverrideForTest >= 0
        ? HalloweenSeasonOverrideForTest != 0
        : IsHalloweenDateNow();

    private static bool IsHalloweenDateNow()
    {
        DateTime now = DateTime.Now;
        int day = now.Day;
        int month = now.Month;
        if (day < 10 || month != 10)
        {
            if (day <= 1)
                return month == 11;
            return false;
        }
        return true;
    }

    // ===== Frost Legion / Santa Claus seasonal arrival (vanilla Main.xMas + NPC.downedFrost) =====
    /// <summary>Test override: -1 uses system date, 0/1 forces the Christmas season off/on.</summary>
    public int XMasSeasonOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla Main.xMas: December 15-31 (Main.checkXMas).</summary>
    public bool IsXMasSeason => XMasSeasonOverrideForTest >= 0
        ? XMasSeasonOverrideForTest != 0
        : DateTime.Now.Month == 12 && DateTime.Now.Day >= 15;

    /// <summary>Vanilla NPC.downedFrost world flag (Frost Legion defeated).</summary>
    public bool DownedFrost => Persistence.DownedFrost;

    public bool IsFrostLegionDefeated() => Persistence.DownedFrost;

    /// <summary>Mark the vanilla NPC.downedFrost world progress flag (Frost Legion defeat).</summary>
    public void MarkFrostLegionDefeated() => Persistence.DownedFrost = true;

    /// <summary>
    /// Vanilla town NPC 142 arrival: requires the Frost Legion defeated and the Christmas
    /// season (NPC.downedFrost && Main.xMas &amp;&amp; no Santa present). Outside December 15-31
    /// an existing Santa is removed, matching NPC.cs type 142 !Main.xMas self-kill.
    /// </summary>
    public entities.npcs.Npc? TrySpawnSantaClausIfEligible()
    {
        if (SpawnManager == null || Terrain == null) return null;
        var existing = FindTownNpcByType("SantaClaus");
        if (existing != null && existing.IsQueuedForDeletion())
            existing = null;
        if (!IsXMasSeason)
        {
            if (existing != null)
                existing.QueueFree();
            return null;
        }
        if (!Persistence.DownedFrost)
            return null;
        if (existing != null)
            return existing;
        SpawnManager.SpawnNpcNearSpawn("SantaClaus", -30, -10);
        var npc = FindTownNpcByType("SantaClaus");
        if (npc == null) return null;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            npc.HasMovedIn = CheckHousingNear(Player.GlobalPosition);
        GD.Print("[NPC] Santa Claus has arrived for the holidays!");
        return npc;
    }

    private float _santaArrivalCheckTimer;

    private void UpdateSeasonalTownNpcs(float dt)
    {
        if (Network?.IsClient == true) return;
        _santaArrivalCheckTimer -= dt;
        if (_santaArrivalCheckTimer > 0f) return;
        _santaArrivalCheckTimer = 1.0f;
        if (!IsXMasSeason)
        {
            var existing = FindTownNpcByType("SantaClaus");
            if (existing != null && GodotObject.IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
                existing.QueueFree();
            return;
        }
        if (Persistence.DownedFrost)
            TrySpawnSantaClausIfEligible();
    }

    public bool IsBoundNpcSaved(string typeId) => BoundTownNpcSystem.IsSaved(Persistence, typeId);
    public bool IsBoundTownNpcRescued(string typeId) => IsBoundNpcSaved(typeId);
    public bool HasBoundTownNpc(string boundTypeId) => BoundTownNpcSystem.HasActiveBoundNpc(this, boundTypeId);
    public bool HasBoundNpc(string boundTypeId) => HasBoundTownNpc(boundTypeId);
    public Vector3 GetBoundTownNpcSpawnSite(string typeId) =>
        BoundTownNpcSystem.GetSpawnSite(this, typeId);
    public Vector3 GetBoundNpcSpawnSite(string typeId) => GetBoundTownNpcSpawnSite(typeId);
    public string GetBoundTownNpcDialogueKey(string typeId, int lineRoll = -1) =>
        BoundTownNpcSystem.DialogueKey(typeId, lineRoll);
    public string GetBoundTownNpcDialogueText(string typeId, int lineRoll = -1) =>
        BoundTownNpcSystem.DialogueText(typeId, lineRoll);
    public string GetBoundNpcDialogueText(string typeId, int lineRoll = -1) =>
        GetBoundTownNpcDialogueText(typeId, lineRoll);

    public bool CanSpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition) =>
        BoundTownNpcSystem.CanSpawn(this, boundTypeId, worldPosition, bypassConditions: false);
    public bool CanSpawnBoundNpcAt(string boundTypeId, Vector3 worldPosition) =>
        CanSpawnBoundTownNpcAt(boundTypeId, worldPosition);

    /// <summary>Spawn one of the six bound town NPCs. bypassConditions skips progression/location for tests/showcases.</summary>
    public entities.npcs.Npc? SpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition,
        bool bypassConditions = false)
    {
        if (SpawnManager == null || !BoundTownNpcSystem.CanSpawn(this, boundTypeId, worldPosition, bypassConditions))
            return null;
        var npc = SpawnManager.SpawnNpcAtPosition(boundTypeId, worldPosition);
        if (npc == null) return null;
        _boundNpcSpawnElapsed.Remove(boundTypeId);
        GD.Print($"[NPC] Bound town NPC {boundTypeId} is waiting for rescue near {worldPosition}");
        return npc;
    }

    public bool TrySpawnBoundTownNpcAt(string boundTypeId, Vector3 worldPosition, bool bypassConditions = false) =>
        SpawnBoundTownNpcAt(boundTypeId, worldPosition, bypassConditions) != null;
    public bool TrySpawnBoundNpcAt(string boundTypeId, Vector3 worldPosition, bool bypassConditions = false) =>
        TrySpawnBoundTownNpcAt(boundTypeId, worldPosition, bypassConditions);

    /// <summary>Deterministic spawn roll used by the encounter timer and regression tests (forcedRoll 0 = success).</summary>
    public bool TryRollBoundTownNpcSpawn(string boundTypeId, int forcedRoll = -1)
    {
        if (SpawnManager == null || !BoundTownNpcSystem.IsBoundType(boundTypeId)) return false;
        if (IsBoundNpcSaved(boundTypeId) || HasBoundTownNpc(boundTypeId)) return false;
        if (!BoundTownNpcSystem.IsProgressMet(this, boundTypeId)) return false;
        int roll;
        if (forcedRoll >= 0)
        {
            roll = forcedRoll;
        }
        else
        {
            roll = GD.RandRange(0, BoundTownNpcSystem.RollDenominator(boundTypeId) - 1);
            BoundNpcSpawnRollRandomCalls++;
        }
        if (roll != 0) return false;
        Vector3 position;
        if (BoundTownNpcSystem.IsSiteBoundType(boundTypeId))
        {
            position = BoundTownNpcSystem.GetSpawnSite(this, boundTypeId);
        }
        else if (Player != null && GodotObject.IsInstanceValid(Player) &&
            BoundTownNpcSystem.IsLocationValid(this, boundTypeId, Player.GlobalPosition))
        {
            position = BoundTownNpcSystem.PickNearbyCaveSpawnSite(this, boundTypeId);
        }
        else
        {
            position = BoundTownNpcSystem.GetSpawnSite(this, boundTypeId);
        }
        return SpawnBoundTownNpcAt(boundTypeId, position) != null;
    }

    public bool TryRollBoundNpcSpawn(string boundTypeId, int forcedRoll = -1) =>
        TryRollBoundTownNpcSpawn(boundTypeId, forcedRoll);

    private void UpdateBoundTownNpcEncounters(float dt)
    {
        if (Network?.IsClient == true || SpawnManager?.SpawnTimer == null || SpawnManager.SpawnTimer.IsStopped())
            return;
        _boundNpcSpawnRollTimer -= dt;
        if (_boundNpcSpawnRollTimer > 0f) return;
        _boundNpcSpawnRollTimer = BoundNpcSpawnRollIntervalSeconds;
        foreach (string typeId in BoundTownNpcSystem.AllBoundTypes)
        {
            if (IsBoundNpcSaved(typeId) || HasBoundTownNpc(typeId))
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            if (!BoundTownNpcSystem.IsProgressMet(this, typeId))
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            Vector3 spawnPos;
            bool eligible;
            if (BoundTownNpcSystem.IsSiteBoundType(typeId))
            {
                spawnPos = BoundTownNpcSystem.GetSpawnSite(this, typeId);
                eligible = Player != null && GodotObject.IsInstanceValid(Player) &&
                    Player.GlobalPosition.DistanceTo(spawnPos) <= 56f &&
                    BoundTownNpcSystem.IsLocationValid(this, typeId, spawnPos);
            }
            else
            {
                eligible = Player != null && GodotObject.IsInstanceValid(Player) &&
                    BoundTownNpcSystem.IsLocationValid(this, typeId, Player.GlobalPosition);
                spawnPos = eligible ? BoundTownNpcSystem.PickNearbyCaveSpawnSite(this, typeId) : Vector3.Zero;
                if (eligible && !BoundTownNpcSystem.IsLocationValid(this, typeId, spawnPos))
                    spawnPos = Player!.GlobalPosition;
            }
            if (!eligible)
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                continue;
            }
            float elapsed = _boundNpcSpawnElapsed.TryGetValue(typeId, out float tracked) ? tracked : 0f;
            elapsed += BoundNpcSpawnRollIntervalSeconds;
            _boundNpcSpawnElapsed[typeId] = elapsed;
            int roll;
            if (elapsed >= BoundNpcForcedSpawnSeconds)
                roll = 0;
            else if (BoundNpcSpawnRollOverrideForTest >= 0)
                roll = BoundNpcSpawnRollOverrideForTest;
            else
            {
                roll = GD.RandRange(0, BoundTownNpcSystem.RollDenominator(typeId) - 1);
                BoundNpcSpawnRollRandomCalls++;
            }
            if (roll != 0) continue;
            var npc = SpawnBoundTownNpcAt(typeId, spawnPos);
            if (npc != null)
            {
                _boundNpcSpawnElapsed.Remove(typeId);
                break;
            }
        }
    }

    /// <summary>Right-click/talk rescue: transform the bound NPC in place and persist the matching saved* flag.</summary>
    public entities.npcs.Npc? RescueBoundTownNpc(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsDead) return null;
        if (!BoundTownNpcSystem.TryGetTownType(npc.TypeId, out string targetType)) return null;
        string boundType = npc.TypeId;
        if (!npc.RescueBoundTownNpc()) return null;
        // The project pre-spawns regular town NPCs near world spawn as a shortcut; replace the
        // existing counterpart so the rescued NPC is the single resident of that town role.
        foreach (Node node in GetTree()?.GetNodesInGroup("npc") ?? [])
        {
            if (node is entities.npcs.Npc other && other != npc && GodotObject.IsInstanceValid(other) &&
                !other.IsQueuedForDeletion() && !other.IsDead && other.TypeId == targetType)
                other.QueueFree();
        }
        npc.HasMovedIn = Player != null && GodotObject.IsInstanceValid(Player) &&
            CheckHousingNear(Player.GlobalPosition);
        npc.HomePosition = npc.GlobalPosition;
        BoundTownNpcSystem.MarkSaved(Persistence, boundType);
        _boundNpcSpawnElapsed.Remove(boundType);
        if (!string.IsNullOrEmpty(WorldName))
            Persistence.Save(WorldName, this);
        audio.SoundManager.Play("Item_28", -4f, 0.05f);
        GD.Print($"[NPC] Freed {boundType}: {targetType} has joined the town.");
        return npc;
    }

    public entities.npcs.Npc? RescueBoundNpc(entities.npcs.Npc? npc) => RescueBoundTownNpc(npc);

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
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
            AddChild(new entities.bosses.PlanteraBulb
            {
                Name = nodeName,
                BulbId = bulbId,
                Position = Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 1, z + 0.5f)),
            });
        }
    }

    private readonly List<Vector3I> _lastAltarOreCells = new();
    public IReadOnlyList<Vector3I> LastAltarOreCells => _lastAltarOreCells;
    public int GetLastAltarOreCellCount() => _lastAltarOreCells.Count;
    public Vector3I GetLastAltarOreCell(int index) => _lastAltarOreCells[index];
    public int LastAltarOreVeins { get; private set; }
    public int LastAltarOreBlocks { get; private set; }
    public int AltarSmashCount => Persistence.AltarSmashCount;
    public string LastAltarOreTier { get; private set; } = string.Empty;
    public string LastAltarOreBlockId { get; private set; } = string.Empty;
    public string AltarOreTier => LastAltarOreTier;
    public string AltarOreBlockId => LastAltarOreBlockId;
    public string HardmodeCobaltOreTier => Persistence.AltarCobaltTier;
    public string HardmodeMythrilOreTier => Persistence.HardmodeOreTier;
    public string HardmodeAdamantiteOreTier => Persistence.AltarAdamantiteTier;

    public bool IsDemonAltarBroken(Vector3I voxelPos) => Persistence.IsDemonAltarBroken(voxelPos);

    public PlacedStation? AddDemonAltarStation(Vector3I voxelPos)
    {
        if (Terrain == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                st.StationId == "DemonAltar" && st.VoxelPos == voxelPos)
                return st;
        }
        var station = new PlacedStation
        {
            StationId = "DemonAltar",
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        AddChild(station);
        return station;
    }

    /// <summary>
    /// Vanilla WorldGen.SmashAltar + Player.ItemCheck_UseMiningTools: smashing a Demon/Crimson
    /// Altar requires Hardmode and a hammer with at least 80 hammer power (Pwnhammer). Otherwise
    /// the player is hurt for half their life and the altar remains. A successful smash removes
    /// the altar and spawns the world's hardmode Mythril/Orichalcum ore veins (one ore tier per
    /// world, persisted in world_state.json).
    /// </summary>
    public bool HammerDemonAltar(PlacedStation? altar, Player? player, string? toolId)
    {
        if (altar == null || !GodotObject.IsInstanceValid(altar) || altar.StationId != "DemonAltar")
            return false;
        int hammer = world.MiningSystem.GetHammerPower(toolId);
        if (hammer <= 0) return false;
        if (!IsHardmode || hammer < 80)
        {
            if (player != null && GodotObject.IsInstanceValid(player))
                player.TakeDamage(Math.Max(1, player.Health / 2), Vector3.Zero, 0f, entities.DamageType.Contact);
            audio.SoundManager.Play("Tink_0", -4f, 0.06f);
            GD.Print("[Altar] A Pwnhammer and Hardmode are required to smash a Demon Altar.");
            return false;
        }

        Vector3I voxelPos = altar.VoxelPos;
        Persistence.MarkDemonAltarBroken(voxelPos);
        altar.RemoveFromGroup("placed_station");
        altar.QueueFree();
        Network?.NotifyHostStationRemoved(voxelPos, "DemonAltar");
        Persistence.AltarSmashCount++;
        int smashIndex = Persistence.AltarSmashCount - 1; // vanilla altarCount before increment
        int tierIndex = smashIndex % 3;
        string tierName;
        bool alternate;
        if (tierIndex == 0)
        {
            if (string.IsNullOrEmpty(Persistence.AltarCobaltTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xC0BA1u);
                Persistence.AltarCobaltTier = (h & 1u) == 0 ? "Cobalt" : "Palladium";
            }
            tierName = Persistence.AltarCobaltTier;
            alternate = tierName == "Palladium";
        }
        else if (tierIndex == 1)
        {
            if (string.IsNullOrEmpty(Persistence.HardmodeOreTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xA17Au);
                Persistence.HardmodeOreTier = (h & 1u) == 0 ? "Mythril" : "Orichalcum";
            }
            tierName = Persistence.HardmodeOreTier;
            alternate = tierName == "Orichalcum";
        }
        else
        {
            if (string.IsNullOrEmpty(Persistence.AltarAdamantiteTier))
            {
                uint h = WorldPlan.HashSeed(WorldPlan.Seed, 0xADA3u);
                Persistence.AltarAdamantiteTier = (h & 1u) == 0 ? "Adamantite" : "Titanium";
            }
            tierName = Persistence.AltarAdamantiteTier;
            alternate = tierName == "Titanium";
        }
        string oreBlock = tierName + "Ore";
        LastAltarOreTier = tierName;
        LastAltarOreBlockId = oreBlock;

        // Vanilla WorldGen.SmashAltar vein count formula: (310 - 85*num) * 0.85,
        // alternate paired ore * 0.9, divided by (altarCount / 3 + 1), scaled by world width.
        float worldScale = Mathf.Clamp(WorldPlan.MacroHalfX * 2f / 4200f, 0.08f, 1f);
        double baseVeins = (310.0 - 85.0 * tierIndex) * 0.85 * worldScale;
        if (alternate) baseVeins *= 0.9;
        int wave = smashIndex / 3 + 1;
        int veins = Math.Max(4, (int)Math.Round(baseVeins / wave));
        Vector3 anchor = player != null && GodotObject.IsInstanceValid(player)
            ? player.GlobalPosition : altar.GlobalPosition;
        int generated = GenerateHardmodeOreVeins(oreBlock, anchor, veins, smashIndex);
        audio.SoundManager.PlayDig("Stone");
        GD.Print($"[Altar] Demon Altar smashed; generated {generated} {tierName} veins ({LastAltarOreBlocks} ore blocks).");

        // Vanilla SmashAltar spawns 1-2 Wraiths on the nearest player after a smash.
        if (player != null && GodotObject.IsInstanceValid(player) && SpawnManager != null)
        {
            int wraithCount = GD.RandRange(1, 2);
            for (int i = 0; i < wraithCount; i++)
            {
                float angle = (float)GD.RandRange(0, Mathf.Tau);
                float dist = (float)GD.RandRange(4.0, 8.0);
                Vector3 pos = player.GlobalPosition + new Vector3(
                    Mathf.Cos(angle) * dist, (float)GD.RandRange(1.5, 3.0), Mathf.Sin(angle) * dist);
                SpawnManager.SpawnWraith(pos);
            }
        }
        return true;
    }

    public int GenerateHardmodeOreVeins(string oreBlock, Vector3 anchorWorld, int veins, int seedIndex = 0)
    {
        LastAltarOreVeins = 0;
        LastAltarOreBlocks = 0;
        _lastAltarOreCells.Clear();
        if (Terrain == null) return 0;
        int oreModel = Blocks.Model(oreBlock);
        if (oreModel <= 0) return 0;
        veins = Math.Max(0, veins);

        Vector3 localAnchor = Terrain.ToLocal(anchorWorld);
        var anchorCell = new Vector3I(
            Mathf.FloorToInt(localAnchor.X),
            Mathf.FloorToInt(localAnchor.Y),
            Mathf.FloorToInt(localAnchor.Z));
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return 0;
        int placedVeins = 0;
        for (int v = 0; v < veins; v++)
        {
            for (int attempt = 0; attempt < 48; attempt++)
            {
                uint h = WorldPlan.HashSeed(
                    WorldPlan.Seed ^ ((seedIndex + 1) * 7919) ^ (v * 104729) ^ attempt, 0x0AE5u);
                int dx = (int)(h % 61u) - 30;
                int dz = (int)((h >> 8) % 61u) - 30;
                int dy = (int)((h >> 16) % 27u) - 14;
                int x = anchorCell.X + dx, z = anchorCell.Z + dz;
                int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
                int y = Mathf.Clamp(anchorCell.Y + dy, surface - 96, surface - 8);
                if (TryPlaceHardmodeOreVein(tool, new Vector3I(x, y, z), oreModel, h))
                {
                    placedVeins++;
                    break;
                }
            }
        }
        LastAltarOreVeins = placedVeins;
        return placedVeins;
    }

    private static bool IsOreHostBlock(string blockId) => blockId is
        "Stone" or "Dirt" or "Mud" or "Snow" or "Ice" or "Ebonstone" or
        "Crimstone" or "Pearlstone" or "Sandstone";

    private bool TryPlaceHardmodeOreVein(VoxelTool tool, Vector3I center, int oreModel, uint seed)
    {
        var cells = new List<Vector3I>();
        for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    uint h = WorldPlan.HashSeed((int)(seed ^ (uint)(dx * 31 + dy * 97 + dz * 131)), 0x0E1Du);
                    if (dx * dx + dz * dz + dy * dy * 2 > 4 + (int)(h & 1u)) continue;
                    var cell = center + new Vector3I(dx, dy, dz);
                    var area = new Aabb((Vector3)cell, Vector3.One);
                    if (!tool.IsAreaEditable(area)) continue;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    if (!IsOreHostBlock(Blocks.Id(model))) continue;
                    cells.Add(cell);
                }
        if (cells.Count < 4) return false;
        foreach (var cell in cells)
        {
            tool.SetVoxel(cell, (ulong)oreModel);
            Persistence.RecordVoxelEdit(cell, oreModel);
            Network?.NotifyLocalVoxelEdit(cell, oreModel);
            _lastAltarOreCells.Add(cell);
        }
        LastAltarOreBlocks += cells.Count;
        return true;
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
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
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

    internal void AddStructureChestInternal(string chestKey, Vector3I voxelPos, params (string ItemId, int Amount)[] items) =>
        AddStructureChest(chestKey, voxelPos, items);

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

    private void AddStructureFurnitureAt(string furnitureId, Vector3I voxelPos)
    {
        if (Terrain == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("floor_models"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == furnitureId) return;
        if (PlacedChest.IsDresserItem(furnitureId))
        {
            foreach (Node node in GetTree().GetNodesInGroup("placed_chest"))
                if (node is PlacedChest chest && !chest.IsQueuedForDeletion() &&
                    chest.ChestKey == furnitureId) return;
            AddStructureChest(furnitureId, voxelPos);
            return;
        }
        var cells = PlacedHouseItem.FloorSize(furnitureId);
        if (cells == Vector2I.Zero) return;
        Vector3 worldPos = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
        if (cells.X % 2 == 0) worldPos.X += Constants.BlockSize / 2f;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = voxelPos,
            Position = worldPos,
        });
    }

    private void AddStructureSingleCellAt(string itemId, Vector3I voxelPos)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(itemId)) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == itemId) return;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = itemId,
            VoxelPos = voxelPos,
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        });
    }

    private void AddStructureBannerAt(string bannerId, Vector3I top, string supportBlock)
    {
        if (Terrain == null || !PlacedHouseItem.HasModel(bannerId)) return;
        foreach (Node node in GetTree().GetNodesInGroup("hanging_banners"))
            if (node is PlacedHouseItem existing && !existing.IsQueuedForDeletion() &&
                existing.FurnitureId == bannerId) return;
        int model = Blocks.Model(supportBlock);
        if (model <= 0) return;
        AddChild(new PlacedHouseItem
        {
            FurnitureId = bannerId,
            VoxelPos = top,
            Position = PlacedHouseItem.Attachment(this, top, model),
        });
    }

    private void EnsureDetonatorSource()
    {
        if (Wiring == null || Persistence == null) return;
        Vector3I pos = WorldSpecialRules.DetonatorSite;
        if (Persistence.IsWiringDeviceHarvested(pos)) return;
        if (string.IsNullOrEmpty(Wiring.GetDeviceTypeAt(pos)))
            Wiring.PlaceDeviceColor(pos, "Detonator", WiringSystem.WireRed);
    }

    private void AddStructureWallArtAt(WallArtWorldSite site)
    {
        if (Terrain == null || Walls == null ||
            !MoonBossTrophyCatalog.TryGet(site.ItemId, out var info) || info.IsRelic) return;
        foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy existing && !existing.IsQueuedForDeletion() &&
                existing.ItemId == site.ItemId) return;
        var normal = new Vector3I(site.Nx, site.Ny, site.Nz);
        var anchorAir = new Vector3I(site.X, site.Y, site.Z);
        var solid = anchorAir - normal;
        var bounds = info.Footprint;
        var across = new Vector3I(normal.Z, 0, -normal.X);
        for (int x = bounds.Position.X; x < bounds.End.X; x++)
            for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            {
                var backing = solid + across * x + Vector3I.Up * y;
                if (!Walls.HasWall(backing, normal))
                    Walls.PlaceWallWithVariant(backing, normal, site.WallId, 0);
            }
        PlacedMoonBossTrophy.SpawnWall(this, site.ItemId, solid, normal, 0, false);
    }

    internal void AddStructureStationIfMissingInternal(string stationId, Vector3I voxelPos) =>
        AddStructureStationIfMissing(stationId, voxelPos);

    private void AddStructureStationIfMissing(string stationId, Vector3I voxelPos)
    {
        if (Terrain == null) return;
        if (stationId == "DemonAltar" && Persistence.IsDemonAltarBroken(voxelPos)) return;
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

    internal void AddStructureTorchInternal(Vector3I voxelPos) => AddStructureTorch(voxelPos);

    private void AddStructureTorch(Vector3I voxelPos)
    {
        var torch = new PlacedTorch
        {
            Position = Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        torch.AddToGroup("placed_torch");
        AddChild(torch);
    }

    /// <summary>
    /// Authentic Terraria 1.4.5.8 <c>WorldGen.SpawnStarterNPCs</c> opening lineup
    /// (plus Dungeon Old Man while Skeletron is undefeated):
    /// - Normal world: Guide (22) only.
    /// - Drunk (05162020): Party Girl (208).
    /// - For the Worthy: Demolitionist (38).
    /// - Not the Bees: Merchant (17).
    /// - Don't Dig Up / Remix: Tax Collector (441) at the Underworld starting mound.
    /// - Celebrationmk10: Guide/WitchDoctor/TaxCollector + Steampunker + Princess/Merchant
    ///   + PartyGirl/Painter + TownBunny/TownSlimePurple/TownSlimeRainbow.
    /// </summary>
    private void SpawnVanillaStarterNpcs()
    {
        if (SpawnManager == null) return;

        void SpawnStarter(string typeId, int ox, int oz)
        {
            if (WorldPlan.RemixTerrainActive)
                SpawnManager.SpawnNpcAtVoxel(typeId, ox, WorldFeatures.RemixSpawnFloorY + 1, oz);
            else
                SpawnManager.SpawnNpcNearSpawn(typeId, ox, oz);
        }

        if (WorldPlan.TenthAnniversaryWorld)
        {
            string primary = WorldPlan.RemixTerrainActive
                ? "TaxCollector"
                : (WorldPlan.NotTheBeesWorld ? "WitchDoctor" : "Guide");
            SpawnStarter(primary, 4, -4);

            SpawnStarter("Steampunker", 8, -2);
            SpawnStarter(WorldPlan.NotTheBeesWorld && !WorldPlan.RemixTerrainActive ? "Merchant" : "Princess", -6, -4);
            SpawnStarter(WorldPlan.DrunkWorld ? "Painter" : "PartyGirl", 6, 6);
            string pet = WorldPlan.RemixTerrainActive
                ? "TownSlimeRainbow"
                : (WorldPlan.DrunkWorld ? "TownSlimePurple" : "TownBunny");
            SpawnStarter(pet, -6, 6);
        }
        else if (WorldPlan.RemixTerrainActive)
        {
            SpawnStarter("TaxCollector", 3, -3);
        }
        else if (WorldPlan.NotTheBeesWorld)
        {
            SpawnStarter("Merchant", 6, -6);
        }
        else if (WorldPlan.GetGoodWorld)
        {
            SpawnStarter("Demolitionist", 6, -6);
        }
        else if (WorldPlan.DrunkWorld)
        {
            SpawnStarter("PartyGirl", 6, -6);
        }
        else
        {
            SpawnStarter("Guide", 6, -6);
        }

        // Primary Dungeon Old Man guards the core Dungeon entrance until its curse is lifted.
        var primaryDungeon = WorldSiteRegistry.FindByKey(WorldSiteRegistry.PrimaryDungeonSiteKey);
        if (primaryDungeon != null)
            EnsureDungeonOldMan(primaryDungeon);
    }

    /// <summary>
    /// Ensure a specific Dungeon site has its guarding Old Man spawned if that Dungeon's curse
    /// is still active. Used identically for Region (0,0) and outer Infinite-world Dungeons.
    /// </summary>
    internal entities.npcs.Npc? EnsureDungeonOldMan(WorldSite site)
    {
        if (SpawnManager == null || site.Kind != WorldSiteKind.Dungeon) return null;
        if (IsDungeonCleared(site.SiteKey)) return null;
        if (entities.npcs.TownRosterPolicy.HasSiteNpc(GetTree(), "OldMan", site.SiteKey)) return null;
        var spec = DungeonEntranceBuilder.Resolve(site.X, site.Z, site.AnchorY, site.SurfaceY, site.Seed);
        Vector3I spawn = DungeonEntranceBuilder.GetOldManSpawnVoxel(spec);
        return SpawnManager.SpawnSiteNpcAtVoxel("OldMan", spawn.X, spawn.Y, spawn.Z, site.SiteKey);
    }

    private double _townArrivalTimer;
    private const double TownArrivalCheckSeconds = 20.0;

    /// <summary>
    /// Vanilla daytime Town NPC arrival check (<c>Main.UpdateTime_SpawnTownNPCs</c>):
    /// respawns the starter Guide if absent and welcomes unlocked town NPCs when progression
    /// conditions are satisfied during daytime.
    /// </summary>
    private void UpdateTownNpcArrivals(double delta)
    {
        if (IsNight || Network is { IsClient: true } || SpawnManager?.SpawnTimer == null ||
            SpawnManager.SpawnTimer.IsStopped())
            return;
        _townArrivalTimer += delta;
        if (_townArrivalTimer < TownArrivalCheckSeconds) return;
        _townArrivalTimer = 0.0;

        bool HasNpc(string typeId) => FindTownNpcByType(typeId) != null;

        if (!WorldPlan.RemixTerrainActive && !HasNpc("Guide"))
        {
            SpawnManager.SpawnNpcNearSpawn("Guide", 6, -6);
            return;
        }

        bool hasPlayer = Player != null && GodotObject.IsInstanceValid(Player);
        bool hasMerchant = HasNpc("Merchant");
        if (!hasMerchant && hasPlayer && Player!.Inventory.GetTotalCopperValue() >= 5000)
        {
            SpawnManager.SpawnNpcNearSpawn("Merchant", -7, -6);
            return;
        }
        if (!HasNpc("Nurse") && hasMerchant && hasPlayer && Player!.EffectiveMaxHealth > 100)
        {
            SpawnManager.SpawnNpcNearSpawn("Nurse", 7, 6);
            return;
        }
        if (!HasNpc("Demolitionist") && hasMerchant && hasPlayer &&
            (Player!.Inventory.CountItem("Bomb") > 0 || Player.Inventory.CountItem("Grenade") > 0 ||
             Player.Inventory.CountItem("Dynamite") > 0))
        {
            SpawnManager.SpawnNpcNearSpawn("Demolitionist", 11, 7);
            return;
        }
        if (!HasNpc("ArmsDealer") && hasPlayer &&
            (Player!.Inventory.CountItem("MusketBall") > 0 || Player.Inventory.CountItem("SilverBullet") > 0 ||
             Player.Inventory.CountItem("Musket") > 0 || Player.Inventory.CountItem("TheUndertaker") > 0 ||
             Player.Inventory.CountItem("FlintlockPistol") > 0 || Player.Inventory.CountItem("Minishark") > 0))
        {
            SpawnManager.SpawnNpcNearSpawn("ArmsDealer", 10, -8);
            return;
        }
        if (!HasNpc("Dryad") &&
            (IsBossDefeated("EyeOfCthulhu") || IsBossDefeated("EaterOfWorlds") ||
             IsBossDefeated("BrainOfCthulhu") || IsBossDefeated("Skeletron")))
        {
            SpawnManager.SpawnNpcNearSpawn("Dryad", -11, -7);
            return;
        }
        if (!HasNpc("Clothier") && IsBossDefeated("Skeletron"))
        {
            SpawnManager.SpawnNpcNearSpawn("Clothier", -13, -4);
            return;
        }
        if (!HasNpc("WitchDoctor") && IsBossDefeated("QueenBee"))
        {
            SpawnManager.SpawnNpcNearSpawn("WitchDoctor", -12, 8);
            return;
        }
        if (!HasNpc("Steampunker") &&
            (IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") || IsBossDefeated("SkeletronPrime")))
        {
            SpawnManager.SpawnNpcNearSpawn("Steampunker", 12, 2);
            return;
        }
        if (!HasNpc("Pirate") && Persistence.DownedPirates)
        {
            SpawnManager.SpawnNpcNearSpawn("Pirate", 14, -4);
            return;
        }
        if (!HasNpc("Cyborg") && IsBossDefeated("Plantera"))
        {
            SpawnManager.SpawnNpcNearSpawn("Cyborg", -14, 2);
            return;
        }
        if (!HasNpc("GoblinTinkerer") && Persistence.SavedGoblin)
        {
            SpawnManager.SpawnNpcNearSpawn("GoblinTinkerer", 9, -9);
            return;
        }
        if (!HasNpc("Mechanic") && Persistence.SavedMech)
        {
            SpawnManager.SpawnNpcNearSpawn("Mechanic", -9, 9);
            return;
        }
        if (!HasNpc("Wizard") && Persistence.SavedWizard)
        {
            SpawnManager.SpawnNpcNearSpawn("Wizard", 11, -11);
            return;
        }
        if (!HasNpc("Stylist") && Persistence.SavedStylist)
        {
            SpawnManager.SpawnNpcNearSpawn("Stylist", 12, 10);
            return;
        }
        if (!HasNpc("Angler") && Persistence.SavedAngler)
        {
            SpawnManager.SpawnNpcNearSpawn("Angler", 13, -11);
            return;
        }
        if (!HasNpc("Golfer") && Persistence.SavedGolfer)
        {
            SpawnManager.SpawnNpcNearSpawn("Golfer", 15, -6);
            return;
        }
        if (!HasNpc("Tavernkeep") && BartenderRescued)
        {
            SpawnManager.SpawnNpcNearSpawn("Tavernkeep", -10, -10);
            return;
        }

        // In Infinite worlds, players building distant settlements (> 72m from existing instances)
        // with valid vacant housing can attract additional instances of unlocked town NPCs.
        if (!WorldPlan.IsBounded && hasPlayer && CheckHousingNear(Player!.GlobalPosition, 10f))
        {
            string[] infiniteCandidates =
            [
                "Guide", "Merchant", "Nurse", "Demolitionist", "ArmsDealer", "Dryad",
                "Clothier", "WitchDoctor", "Steampunker", "Pirate", "Cyborg",
                "GoblinTinkerer", "Mechanic", "Wizard", "Stylist", "Angler", "Golfer", "Tavernkeep",
            ];
            foreach (string candidate in infiniteCandidates)
            {
                if (!IsTownNpcUnlocked(candidate)) continue;
                if (!entities.npcs.TownRosterPolicy.CanSpawnInstance(GetTree(), candidate)) continue;
                if (!entities.npcs.TownRosterPolicy.IsFarFromExistingInstances(GetTree(), candidate, Player.GlobalPosition))
                    continue;
                var spawned = SpawnManager.SpawnTownNpcInstance(candidate, Player.GlobalPosition + new Vector3(2f, 0.5f, -2f));
                if (spawned != null)
                {
                    HousingSystem.TryMoveIn(this, spawned, Player.GlobalPosition, 10f);
                    return;
                }
            }
        }
    }

    private bool IsTownNpcUnlocked(string typeId)
    {
        bool hasPlayer = Player != null && GodotObject.IsInstanceValid(Player);
        bool hasMerchant = FindTownNpcByType("Merchant") != null;
        return typeId switch
        {
            "Guide" => !WorldPlan.RemixTerrainActive,
            "Merchant" => hasPlayer && Player!.Inventory.GetTotalCopperValue() >= 5000,
            "Nurse" => hasMerchant && hasPlayer && Player!.EffectiveMaxHealth > 100,
            "Demolitionist" => hasMerchant && hasPlayer &&
                (Player!.Inventory.CountItem("Bomb") > 0 || Player.Inventory.CountItem("Grenade") > 0 ||
                 Player.Inventory.CountItem("Dynamite") > 0),
            "ArmsDealer" => hasPlayer &&
                (Player!.Inventory.CountItem("MusketBall") > 0 || Player.Inventory.CountItem("SilverBullet") > 0 ||
                 Player.Inventory.CountItem("Musket") > 0 || Player.Inventory.CountItem("TheUndertaker") > 0 ||
                 Player.Inventory.CountItem("FlintlockPistol") > 0),
            "Dryad" => IsBossDefeated("EyeOfCthulhu") || IsBossDefeated("EaterOfWorlds") ||
                IsBossDefeated("BrainOfCthulhu") || IsBossDefeated("Skeletron"),
            "Clothier" => IsBossDefeated("Skeletron"),
            "WitchDoctor" => IsBossDefeated("QueenBee"),
            "Steampunker" => IsBossDefeated("TheDestroyer") || IsBossDefeated("TheTwins") || IsBossDefeated("SkeletronPrime"),
            "Pirate" => Persistence.DownedPirates,
            "Cyborg" => IsBossDefeated("Plantera"),
            "GoblinTinkerer" => Persistence.SavedGoblin,
            "Mechanic" => Persistence.SavedMech,
            "Wizard" => Persistence.SavedWizard,
            "Stylist" => Persistence.SavedStylist,
            "Angler" => Persistence.SavedAngler,
            "Golfer" => Persistence.SavedGolfer,
            "Tavernkeep" => BartenderRescued,
            _ => false,
        };
    }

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
        if (_pendingJoinAfterTerrain && Player != null && Player.Enable)
        {
            _pendingJoinAfterTerrain = false;
            Network.JoinServer(string.IsNullOrEmpty(_pendingJoinAddress) ? "127.0.0.1" : _pendingJoinAddress,
                _pendingJoinPort);
        }
        Persistence.PumpPendingVoxelEdits(Terrain, FluidSystem, 64, MossSystem);
        TryRunFinalSeedCleanupMigration();
        _naturalWalls?.Tick(this, delta);
        WorldPaint.PumpEchoCoatingSync(this);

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
            _cycle.CurrentDepth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
        }

        UpdateBartenderEncounter((float)delta);
        UpdateBoundTownNpcEncounters((float)delta);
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
        return saver.TestRoundTrip(string.IsNullOrEmpty(WorldName) ? "Test" : WorldName, chunkPos);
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
        if (!string.IsNullOrEmpty(WorldName))
        {
            Persistence.Save(WorldName, this);
            AnglerQuestSystem.Save(this);
            TaxCollectorSystem.Save(this);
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
