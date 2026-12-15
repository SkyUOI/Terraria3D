using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Persists player-made voxel edits, placed torches, crafting stations, chests (with items),
/// and world progression flags (defeated bosses) per world in <c>world_state.json</c>.
/// </summary>
public sealed class WorldPersistence
{
    private readonly Dictionary<Vector3I, int> _voxelEdits = new();
    private readonly Queue<(Vector3I Pos, int ModelId)> _pendingReapply = new();
    public HashSet<string> DefeatedBosses { get; } = new();
    public bool IsHardmode { get; set; }

    public string WorldName { get; private set; } = string.Empty;
    public int RecordedEditCount => _voxelEdits.Count;

    public void RecordVoxelEdit(Vector3I pos, int modelId)
    {
        _voxelEdits[pos] = modelId;
    }

    public void MarkBossDefeated(string bossId)
    {
        if (!string.IsNullOrEmpty(bossId))
            DefeatedBosses.Add(bossId);
    }

    public static string GetStatePath(string worldName) =>
        WorldFile.GetWorldDataPath(worldName).PathJoin("world_state.json");

    public void Load(string worldName, Main main)
    {
        WorldName = worldName;
        _voxelEdits.Clear();
        _pendingReapply.Clear();
        DefeatedBosses.Clear();
        IsHardmode = false;

        string path = GetStatePath(worldName);
        if (!File.Exists(path)) return;

        try
        {
            var state = JsonSerializer.Deserialize<WorldStateDto>(File.ReadAllText(path));
            if (state == null) return;
            IsHardmode = state.IsHardmode;

            if (state.DefeatedBosses != null)
            {
                foreach (var b in state.DefeatedBosses)
                    if (!string.IsNullOrEmpty(b)) DefeatedBosses.Add(b);
            }

            if (state.VoxelEdits != null)
            {
                foreach (var e in state.VoxelEdits)
                {
                    var pos = new Vector3I(e.X, e.Y, e.Z);
                    _voxelEdits[pos] = e.ModelId;
                    _pendingReapply.Enqueue((pos, e.ModelId));
                }
            }

            if (state.Torches != null)
            {
                foreach (var t in state.Torches)
                {
                    var torch = new PlacedTorch { Position = new Vector3(t.X, t.Y, t.Z) };
                    torch.AddToGroup("placed_torch");
                    main.AddChild(torch);
                }
            }

            if (state.Stations != null)
            {
                foreach (var st in state.Stations)
                {
                    var station = new PlacedStation
                    {
                        StationId = st.StationId,
                        Position = new Vector3(st.X, st.Y, st.Z),
                        VoxelPos = new Vector3I(st.Vx, st.Vy, st.Vz),
                    };
                    main.AddChild(station);
                }
            }

            if (state.Chests != null)
            {
                foreach (var ch in state.Chests)
                {
                    var chest = new PlacedChest
                    {
                        ChestName = string.IsNullOrEmpty(ch.Name) ? "宝箱" : ch.Name,
                        Position = new Vector3(ch.X, ch.Y, ch.Z),
                        VoxelPos = new Vector3I(ch.Vx, ch.Vy, ch.Vz),
                    };
                    if (ch.Items != null)
                    {
                        foreach (var item in ch.Items)
                        {
                            if (item.Slot >= 0 && item.Slot < PlacedChest.SlotCount && !string.IsNullOrEmpty(item.ItemId) && item.Amount > 0)
                                chest.Slots[item.Slot] = new ItemStack(item.ItemId, item.Amount);
                        }
                    }
                    main.AddChild(chest);
                }
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldPersistence] Failed to load '{path}': {ex.Message}");
        }
    }

    /// <summary>
    /// Incrementally re-applies saved voxel edits once the corresponding chunks are streamed in.
    /// </summary>
    public void PumpPendingVoxelEdits(VoxelTerrain? terrain, int maxPerFrame = 64)
    {
        if (terrain == null || _pendingReapply.Count == 0) return;
        var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        int tries = Math.Min(_pendingReapply.Count, maxPerFrame);
        for (int i = 0; i < tries; i++)
        {
            var entry = _pendingReapply.Dequeue();
            var area = new Aabb((Vector3)entry.Pos, Vector3.One);
            if (tool.IsAreaEditable(area))
            {
                tool.SetVoxel(entry.Pos, (ulong)entry.ModelId);
            }
            else
            {
                _pendingReapply.Enqueue(entry);
            }
        }
    }

    public void Save(string worldName, Main main)
    {
        if (string.IsNullOrEmpty(worldName)) return;
        string dir = WorldFile.GetWorldDataPath(worldName);
        Directory.CreateDirectory(dir);

        var dto = new WorldStateDto
        {
            IsHardmode = IsHardmode,
            DefeatedBosses = [.. DefeatedBosses],
        };

        foreach (var (pos, modelId) in _voxelEdits)
            dto.VoxelEdits.Add(new VoxelEditDto { X = pos.X, Y = pos.Y, Z = pos.Z, ModelId = modelId });

        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (var node in tree.GetNodesInGroup("placed_torch"))
            {
                if (node is PlacedTorch t && GodotObject.IsInstanceValid(t))
                    dto.Torches.Add(new Vec3Dto { X = t.Position.X, Y = t.Position.Y, Z = t.Position.Z });
            }

            foreach (var node in tree.GetNodesInGroup("placed_station"))
            {
                if (node is PlacedStation st && GodotObject.IsInstanceValid(st))
                    dto.Stations.Add(new StationDto
                    {
                        StationId = st.StationId,
                        X = st.Position.X,
                        Y = st.Position.Y,
                        Z = st.Position.Z,
                        Vx = st.VoxelPos.X,
                        Vy = st.VoxelPos.Y,
                        Vz = st.VoxelPos.Z,
                    });
            }

            foreach (var node in tree.GetNodesInGroup("placed_chest"))
            {
                if (node is PlacedChest ch && GodotObject.IsInstanceValid(ch))
                {
                    var cdto = new ChestDto
                    {
                        Name = ch.ChestName,
                        X = ch.Position.X,
                        Y = ch.Position.Y,
                        Z = ch.Position.Z,
                        Vx = ch.VoxelPos.X,
                        Vy = ch.VoxelPos.Y,
                        Vz = ch.VoxelPos.Z,
                    };
                    for (int i = 0; i < PlacedChest.SlotCount; i++)
                    {
                        var s = ch.Slots[i];
                        if (!s.IsEmpty && !string.IsNullOrEmpty(s.ItemId))
                            cdto.Items.Add(new ChestItemDto { Slot = i, ItemId = s.ItemId, Amount = s.Amount });
                    }
                    dto.Chests.Add(cdto);
                }
            }
        }

        try
        {
            string path = GetStatePath(worldName);
            File.WriteAllText(path, JsonSerializer.Serialize(dto));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldPersistence] Failed to save '{worldName}': {ex.Message}");
        }
    }

    private sealed class WorldStateDto
    {
        public bool IsHardmode { get; set; }
        public List<string> DefeatedBosses { get; set; } = new();
        public List<VoxelEditDto> VoxelEdits { get; set; } = new();
        public List<Vec3Dto> Torches { get; set; } = new();
        public List<StationDto> Stations { get; set; } = new();
        public List<ChestDto> Chests { get; set; } = new();
    }

    private sealed class VoxelEditDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int ModelId { get; set; }
    }

    private sealed class Vec3Dto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
    }

    private sealed class StationDto
    {
        public string StationId { get; set; } = "WorkBench";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
    }

    private sealed class ChestDto
    {
        public string Name { get; set; } = "宝箱";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
        public List<ChestItemDto> Items { get; set; } = new();
    }

    private sealed class ChestItemDto
    {
        public int Slot { get; set; }
        public string ItemId { get; set; } = "";
        public int Amount { get; set; }
    }
}
