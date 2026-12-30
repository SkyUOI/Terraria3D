using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// 3D world highlights for sight potion buffs:
/// - Spelunker (buff 9): nearby ore blocks and placed chests
/// - Hunter (buff 17): nearby enemies/bosses (glowing orb + green light)
/// - Dangersense (buff 111): wiring trap devices and hazard-named blocks
/// - Biome Sight (buff 343): Corrupt/Crimson/Hallow infected blocks
/// Mirrors vanilla glow-through-walls highlighting within a bounded 3D scan radius.
/// </summary>
public partial class SightHighlighter : Node3D
{
    public Player? PlayerOwner { get; set; }
    public int OreMarkerCount { get; private set; }
    public int HazardMarkerCount { get; private set; }
    public int InfectedMarkerCount { get; private set; }
    public int EnemyMarkerCount => _enemyMarkers.Count;
    public int TotalMarkerCount => OreMarkerCount + HazardMarkerCount + InfectedMarkerCount + EnemyMarkerCount;
    public int RefreshCount { get; private set; }

    public const int MaxBlockMarkersPerKind = 48;
    private const int ScanRadiusBlocks = 10;
    private const float RefreshInterval = 0.4f;

    private readonly List<Node3D> _blockMarkers = new();
    private readonly Dictionary<ulong, Node3D> _enemyMarkers = new();
    private readonly Dictionary<uint, StandardMaterial3D> _materials = new();
    private readonly HashSet<ulong> _seenEnemies = new();
    private BoxMesh? _blockMarkerMesh;
    private SphereMesh? _enemyOrbMesh;
    private bool _hadActiveBuff;
    private float _refreshTimer;
    private int _markerSerial;

    private static readonly Color OreColor = new(1f, 0.84f, 0.24f, 0.60f);
    private static readonly Color HazardColor = new(1f, 0.20f, 0.12f, 0.66f);
    private static readonly Color CorruptColor = new(0.72f, 0.32f, 1f, 0.60f);
    private static readonly Color CrimsonColor = new(1f, 0.22f, 0.30f, 0.60f);
    private static readonly Color HallowColor = new(1f, 0.48f, 0.90f, 0.60f);
    private static readonly Color EnemyColor = new(0.32f, 1f, 0.46f, 0.85f);

    public void UpdateHighlights(Player player, float delta, bool force = false)
    {
        bool any = player.SpelunkerActive || player.HunterActive ||
            player.DangersenseActive || player.BiomeSightActive;
        if (!any)
        {
            if (_hadActiveBuff || _blockMarkers.Count > 0 || _enemyMarkers.Count > 0)
            {
                ClearAll();
                _hadActiveBuff = false;
            }
            return;
        }
        _hadActiveBuff = true;
        if (!force)
        {
            _refreshTimer -= delta;
            if (_refreshTimer > 0f) return;
        }
        _refreshTimer = RefreshInterval;
        RefreshCount++;
        ClearBlockMarkers();
        Main? main = player.MainScene ?? GetTree()?.CurrentScene as Main;
        UpdateBlockHighlights(player, main);
        UpdateEnemyMarkers(player, main);
    }

    private void UpdateBlockHighlights(Player player, Main? main)
    {
        if (main?.Terrain == null ||
            !(player.SpelunkerActive || player.BiomeSightActive || player.DangersenseActive))
            return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;

        Vector3I center = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
        int r = ScanRadiusBlocks;
        float scanRange = r * Constants.BlockSize;
        float scanRangeSq = scanRange * scanRange;
        var candidates = new List<(float DistSq, Vector3 WorldPos, string Kind, Color Color)>();

        if (player.SpelunkerActive)
        {
            foreach (Node node in GetTree().GetNodesInGroup("placed_chest"))
            {
                if (node is not PlacedChest chest || !IsInstanceValid(chest) || chest.IsQueuedForDeletion())
                    continue;
                float distSq = chest.GlobalPosition.DistanceSquaredTo(player.GlobalPosition);
                if (distSq <= (scanRange + 1f) * (scanRange + 1f))
                    candidates.Add((distSq, chest.GlobalPosition + Vector3.Up * 0.35f, "ore", OreColor));
            }
        }

        int span = r * 2 + 1;
        var boxOrigin = center - new Vector3I(r, r, r);
        using var scanBuf = new VoxelBuffer();
        scanBuf.Create(span, span, span);
        tool.Copy(boxOrigin, scanBuf, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        byte[] raw = scanBuf.GetChannelAsByteArray(VoxelBuffer.ChannelId.ChannelType);
        bool is16Bit = scanBuf.GetChannelDepth((uint)VoxelBuffer.ChannelId.ChannelType) == VoxelBuffer.Depth.Depth16Bit;
        int totalCells = span * span * span;
        ReadOnlySpan<ushort> models16 = is16Bit && raw.Length >= totalCells * 2
            ? System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(raw.AsSpan(0, totalCells * 2))
            : ReadOnlySpan<ushort>.Empty;

        // VoxelBuffer channel layout is Z-X-Y contiguous.
        for (int lz = 0; lz < span; lz++)
            for (int lx = 0; lx < span; lx++)
            {
                int colBase = (lz * span + lx) * span;
                for (int ly = 0; ly < span; ly++)
                {
                    int model = !models16.IsEmpty
                        ? models16[colBase + ly]
                        : (raw.Length > colBase + ly ? raw[colBase + ly] : 0);
                    if (model == 0) continue;
                    string id = Blocks.Id(model);
                    if (id == "Air") continue;

                    bool ore = player.SpelunkerActive && IsSpelunkerBlock(id);
                    bool infected = player.BiomeSightActive && TryGetInfectedColor(id, out _);
                    bool hazard = player.DangersenseActive && IsHazardBlock(id);
                    if (!ore && !infected && !hazard) continue;

                    var cell = boxOrigin + new Vector3I(lx, ly, lz);
                    Vector3 worldPos = main.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f));
                    float distSq = worldPos.DistanceSquaredTo(player.GlobalPosition);
                    if (distSq > scanRangeSq + 0.25f) continue;
                    if (ore)
                        candidates.Add((distSq, worldPos, "ore", OreColor));
                    if (infected)
                    {
                        TryGetInfectedColor(id, out Color infectedColor);
                        candidates.Add((distSq, worldPos, "infected", infectedColor));
                    }
                    if (hazard)
                        candidates.Add((distSq, worldPos, "hazard", HazardColor));
                }
            }

        if (player.DangersenseActive && main.Wiring != null)
        {
            foreach (var dev in main.Wiring.Devices)
            {
                if (!IsHazardDevice(dev.DeviceType)) continue;
                Vector3 pos = dev.Visual != null && IsInstanceValid(dev.Visual)
                    ? dev.Visual.GlobalPosition
                    : main.Terrain.ToGlobal((Vector3)dev.VoxelPos + new Vector3(0.5f, 0.25f, 0.5f));
                float distSq = pos.DistanceSquaredTo(player.GlobalPosition);
                if (distSq <= (scanRange + 1f) * (scanRange + 1f))
                    candidates.Add((distSq, pos, "hazard", HazardColor));
            }
        }

        candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
        int oreCount = 0, infectedCount = 0, hazardCount = 0;
        foreach (var c in candidates)
        {
            if (c.Kind == "ore")
            {
                if (oreCount >= MaxBlockMarkersPerKind) continue;
                CreateBlockMarker(c.WorldPos, c.Color, "ore");
                oreCount++;
            }
            else if (c.Kind == "infected")
            {
                if (infectedCount >= MaxBlockMarkersPerKind) continue;
                CreateBlockMarker(c.WorldPos, c.Color, "infected");
                infectedCount++;
            }
            else
            {
                if (hazardCount >= MaxBlockMarkersPerKind) continue;
                CreateBlockMarker(c.WorldPos, c.Color, "hazard");
                hazardCount++;
            }
        }
        OreMarkerCount = oreCount;
        InfectedMarkerCount = infectedCount;
        HazardMarkerCount = hazardCount;
    }

    private void UpdateEnemyMarkers(Player player, Main? main)
    {
        _seenEnemies.Clear();
        if (player.HunterActive && main != null)
        {
            CollectHunterEnemies(player, main, "enemy");
            CollectHunterEnemies(player, main, "boss");
        }
        var remove = new List<ulong>();
        foreach (var kv in _enemyMarkers)
        {
            if (!_seenEnemies.Contains(kv.Key) || !IsInstanceValid(kv.Value))
            {
                if (IsInstanceValid(kv.Value)) kv.Value.QueueFree();
                remove.Add(kv.Key);
            }
        }
        foreach (ulong id in remove) _enemyMarkers.Remove(id);
    }

    private void CollectHunterEnemies(Player player, Main main, string group)
    {
        foreach (Node node in GetTree().GetNodesInGroup(group))
        {
            if (node is not Entity entity || !IsInstanceValid(entity) || entity.IsDead) continue;
            if (entity.GlobalPosition.DistanceTo(player.GlobalPosition) > 48f) continue;
            ulong id = entity.GetInstanceId();
            if (!_seenEnemies.Add(id)) continue;
            if (!_enemyMarkers.TryGetValue(id, out Node3D? marker) || !IsInstanceValid(marker))
            {
                marker = CreateEnemyMarker(entity);
                _enemyMarkers[id] = marker;
            }
        }
    }

    private Node3D CreateEnemyMarker(Entity entity)
    {
        _enemyOrbMesh ??= new SphereMesh { Radius = 0.16f, Height = 0.32f };
        var marker = new Node3D { Name = "SightHunterHighlight", Position = new Vector3(0f, 0.7f, 0f) };
        marker.AddToGroup("sight_highlight_enemy");
        marker.AddChild(new MeshInstance3D
        {
            Name = "HunterGlowOrb",
            Mesh = _enemyOrbMesh,
            MaterialOverride = GetOrCreateMaterial(EnemyColor),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        marker.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.32f, 1f, 0.46f),
            LightEnergy = 1.4f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        });
        entity.AddChild(marker);
        return marker;
    }

    private void CreateBlockMarker(Vector3 worldPos, Color color, string kind)
    {
        _blockMarkerMesh ??= new BoxMesh { Size = Vector3.One * 0.36f };
        var marker = new MeshInstance3D
        {
            Name = $"Sight{kind}Marker_{_markerSerial++}",
            Mesh = _blockMarkerMesh,
            MaterialOverride = GetOrCreateMaterial(color),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        marker.AddToGroup($"sight_highlight_{kind}");
        AddChild(marker);
        marker.GlobalPosition = worldPos;
        _blockMarkers.Add(marker);
    }

    private StandardMaterial3D GetOrCreateMaterial(Color color)
    {
        uint key = color.ToRgba32();
        if (_materials.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.4f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        _materials[key] = mat;
        return mat;
    }

    private static bool IsSpelunkerBlock(string id) =>
        id.EndsWith("Ore") || id is "Meteorite" or "Hellstone" or "DemoniteOre" or "CrimtaneOre";

    private static bool TryGetInfectedColor(string id, out Color color)
    {
        color = default;
        if (!Blocks.Exists(id)) return false;
        switch (Blocks.Info(id).BiomeAffiliation)
        {
            case "Corruption": color = CorruptColor; return true;
            case "Crimson": color = CrimsonColor; return true;
            case "Hallow": color = HallowColor; return true;
            default: return false;
        }
    }

    private static bool IsHazardBlock(string id) =>
        id.Contains("Spike") || id.Contains("Trap") || id.Contains("Geyser") || id.Contains("Explosive");

    private static bool IsHazardDevice(string deviceType) =>
        deviceType.Contains("Trap") || deviceType == "Geyser";

    private void ClearBlockMarkers()
    {
        foreach (Node3D marker in _blockMarkers)
            if (IsInstanceValid(marker)) marker.QueueFree();
        _blockMarkers.Clear();
        OreMarkerCount = 0;
        InfectedMarkerCount = 0;
        HazardMarkerCount = 0;
    }

    private void ClearAll()
    {
        ClearBlockMarkers();
        foreach (var kv in _enemyMarkers)
            if (IsInstanceValid(kv.Value)) kv.Value.QueueFree();
        _enemyMarkers.Clear();
    }
}
