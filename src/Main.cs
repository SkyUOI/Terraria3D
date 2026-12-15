using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using System;
using Terraria3D.achievements;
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
    public WorldEventManager WorldEvents { get; private set; } = null!;
    public WiringSystem Wiring { get; private set; } = null!;
    public FishingSystem Fishing { get; private set; } = null!;
    public net.MultiplayerManager Network { get; private set; } = null!;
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
        FluidSystem = new FluidSystem { Name = "FluidSystem" };
        AddChild(FluidSystem);
        WorldEvents = new WorldEventManager { Name = "WorldEventManager", MainScene = this, Cycle = _cycle };
        AddChild(WorldEvents);
        Wiring = new WiringSystem { Name = "WiringSystem", MainScene = this };
        AddChild(Wiring);
        Fishing = new FishingSystem { Name = "FishingSystem" };
        AddChild(Fishing);
        Network = new net.MultiplayerManager { Name = "MultiplayerManager" };
        AddChild(Network);

        EnsureStarterWaterPond();
        MouseInGame();
        AchievementManager.Load();
        Persistence.Load(WorldName, this);
        Player.PrepareSpawn();
        SpawnManager.SpawnNpcNearSpawn("Guide", 6, -6);
        SpawnManager.SpawnNpcNearSpawn("Merchant", -7, -6);
        SpawnManager.SpawnNpcNearSpawn("Nurse", 7, 6);
        EnsureStarterTreasureChest();
        EnsureFloatingIslandChest();
        MainGameUi.InventoryUI.Player = Player;
        MainGameUi.BindWorldSystems(_cycle, WorldEvents);
    }

    private void EnsureStarterWaterPond()
    {
        if (Terrain == null || FluidSystem == null) return;
        int vx = 14, vz = 12;
        int surf = BiomeDetector.GetSurfaceHeight(vx, vz);
        Vector3 center = Terrain.ToGlobal(new Vector3(vx + 0.5f, surf - 0.35f, vz + 0.5f));
        FluidSystem.AddVolume("ForestPond", FluidType.Water, center, new Vector3(7.0f, 2.2f, 7.0f));
    }

    private void EnsureFloatingIslandChest()
    {
        if (Terrain == null) return;
        foreach (var n in GetTree().GetNodesInGroup("placed_chest"))
            if (n is PlacedChest c && c.ChestName == "空岛天域宝箱") return;
        int vx = 18, vz = -18;
        int surf = BiomeDetector.GetSurfaceHeight(vx, vz) + 44;
        var skyChest = new PlacedChest
        {
            ChestName = "空岛天域宝箱",
            VoxelPos = new Vector3I(vx, surf + 1, vz),
            Position = Terrain.ToGlobal(new Vector3(vx + 0.5f, surf + 1, vz + 0.5f)),
        };
        skyChest.AddItem("Starfury", 1);
        skyChest.AddItem("GrapplingHook", 1);
        skyChest.AddItem("SlimySaddle", 1);
        skyChest.AddItem("ShadowOrb", 1);
        skyChest.AddItem("GoldCoin", 5);
        AddChild(skyChest);
    }

    private void EnsureStarterTreasureChest()
    {
        if (GetTree().GetNodesInGroup("placed_chest").Count > 0 || Terrain == null) return;
        int vx = -10, vz = 8;
        int surf = BiomeDetector.GetSurfaceHeight(vx, vz);
        var chest = new PlacedChest
        {
            ChestName = "冒险宝箱",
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
        Persistence.PumpPendingVoxelEdits(Terrain);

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

    public bool IsHardmode => Persistence.IsHardmode;

    /// <summary>Evaluate classic Terraria housing requirements near a 3D point (light + flat surface + chair).</summary>
    public bool CheckHousingNear(Vector3 center, float radius = 8.0f)
    {
        bool hasLight = false, hasSurface = false, hasChair = false;
        foreach (var node in GetTree().GetNodesInGroup("placed_torch"))
            if (node is Node3D n && GodotObject.IsInstanceValid(n) && n.GlobalPosition.DistanceTo(center) <= radius)
                hasLight = true;
        foreach (var node in GetTree().GetNodesInGroup("placed_station"))
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) && st.StationId == "WorkBench" && st.GlobalPosition.DistanceTo(center) <= radius)
                hasSurface = true;
        foreach (var node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is PlacedHouseItem f && GodotObject.IsInstanceValid(f) && f.GlobalPosition.DistanceTo(center) <= radius)
            {
                if (f.FurnitureId == "WoodenTable") hasSurface = true;
                if (f.FurnitureId == "WoodenChair") hasChair = true;
            }
        }
        return hasLight && hasSurface && hasChair;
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

    public override void _ExitTree()
    {
        base._ExitTree();
        SaveAllState();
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
