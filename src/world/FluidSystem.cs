using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D;

namespace Terraria3D.world;

public enum FluidType
{
    None,
    Water,
    Lava,
    Honey,
}

/// <summary>
/// Manages both static 3D fluid bodies (ponds, underground lakes, Underworld lava sea) and
/// a cellular falling/spreading liquid simulation (water, lava, honey).
/// Supports vanilla liquid mixing (Water + Lava -> Obsidian, Water + Honey -> Honey Block,
/// Lava + Honey -> Crispy Honey Block), buoyancy, drowning oxygen drain, lava burn and honey regen.
/// </summary>
public partial class FluidSystem : Node3D
{
    public sealed record FluidVolume(string Name, FluidType Type, Aabb Bounds, MeshInstance3D? Mesh);

    private struct SimCell
    {
        public FluidType Type;
        public int Level;

        public SimCell(FluidType type, int level)
        {
            Type = type;
            Level = level;
        }
    }

    public const float CellSize = Constants.BlockSize;
    public const int MaxCellLevel = 8;
    private const int MaxSimCells = 2048;
    private const double SimTickSeconds = 0.12;

    private readonly List<FluidVolume> _volumes = new();
    private float _lavaTickTimer;
    private float _honeyTickTimer;
    private float _drownTickTimer;
    private FluidType _lastPlayerFluid = FluidType.None;

    // ── Cellular liquid simulation ────────────────────────────────────
    private readonly Dictionary<Vector3I, SimCell> _cells = new();
    private readonly Dictionary<FluidType, MultiMeshInstance3D> _simVisuals = new();
    private readonly List<(Vector3I Pos, int ModelId)> _pendingSolidEdits = new();
    private double _simAccumulator;
    private bool _simVisualsBuilt;

    public Main? MainScene { get; set; }
    public IReadOnlyList<FluidVolume> Volumes => _volumes;
    public int SimulationCellCount => _cells.Count;
    public int SimulationTickCount { get; private set; }
    public int MixEvents { get; private set; }
    public string LastMixResult { get; private set; } = string.Empty;

    public void AddFluidBox(string name, int fluidType, Vector3 center, Vector3 size) =>
        AddVolume(name, (FluidType)fluidType, center, size);

    public int GetFluidTypeAt(Vector3 worldPos) => (int)GetFluidAt(worldPos);

    public string MixFluids(int a, int b) => CombineFluids((FluidType)a, (FluidType)b) ?? string.Empty;

    public FluidVolume AddVolume(string name, FluidType type, Vector3 center, Vector3 size)
    {
        var bounds = new Aabb(center - size * 0.5f, size);
        var material = CreateFluidMaterial(type);
        var mesh = new MeshInstance3D
        {
            Name = name,
            Position = center,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mesh);

        if (type == FluidType.Lava)
        {
            mesh.AddChild(new OmniLight3D
            {
                LightColor = new Color(1f, 0.42f, 0.12f),
                LightEnergy = 2.2f,
                OmniRange = Math.Max(size.X, size.Z) + 4f,
                ShadowEnabled = false,
            });
        }

        var vol = new FluidVolume(name, type, bounds, mesh);
        _volumes.Add(vol);
        return vol;
    }

    private static readonly Dictionary<FluidType, Texture2D?> LiquidTextures = new();

    private static Texture2D? GetLiquidTexture(FluidType type)
    {
        if (LiquidTextures.TryGetValue(type, out var cached)) return cached;
        string name = type switch
        {
            FluidType.Lava => "Liquid_1",
            FluidType.Honey => "Liquid_11",
            _ => "Liquid_0",
        };
        var raw = LocalAssets.RawImage(name);
        Texture2D? tex = null;
        if (raw != null)
        {
            int w = Math.Min(16, raw.GetWidth());
            int h = Math.Min(16, raw.GetHeight());
            var tile = raw.GetRegion(new Rect2I(0, 0, w, h));
            tex = ImageTexture.CreateFromImage(tile);
        }
        LiquidTextures[type] = tex;
        return tex;
    }

    private static StandardMaterial3D CreateFluidMaterial(FluidType type, bool simulation = false)
    {
        Color col = type switch
        {
            FluidType.Lava => new Color(0.98f, 0.34f, 0.08f, simulation ? 0.90f : 0.88f),
            FluidType.Honey => new Color(0.95f, 0.72f, 0.14f, simulation ? 0.86f : 0.82f),
            _ => new Color(0.14f, 0.52f, 0.92f, simulation ? 0.72f : 0.62f),
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = col,
            Roughness = type == FluidType.Honey ? 0.32f : 0.12f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var tex = GetLiquidTexture(type);
        if (tex != null)
        {
            mat.AlbedoTexture = tex;
            mat.TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest;
            mat.AlbedoColor = new Color(1f, 1f, 1f, col.A);
        }
        if (type == FluidType.Lava)
        {
            mat.EmissionEnabled = true;
            mat.Emission = new Color(1f, 0.32f, 0.05f);
            mat.EmissionEnergyMultiplier = 1.6f;
        }
        return mat;
    }

    public override void _Ready()
    {
        base._Ready();
        EnsureSimVisuals();
    }

    private void EnsureSimVisuals()
    {
        if (_simVisualsBuilt) return;
        _simVisualsBuilt = true;
        var box = new BoxMesh { Size = Vector3.One };
        foreach (FluidType type in new[] { FluidType.Water, FluidType.Lava, FluidType.Honey })
        {
            var mm = new MultiMesh
            {
                Mesh = box,
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                InstanceCount = 0,
            };
            var instance = new MultiMeshInstance3D
            {
                Name = $"Simulated{type}",
                Multimesh = mm,
                MaterialOverride = CreateFluidMaterial(type, simulation: true),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(instance);
            _simVisuals[type] = instance;
        }
    }

    public FluidType GetFluidAt(Vector3 worldPos)
    {
        // Underworld global lava sea deep below the caverns
        if (worldPos.Y < -85f)
            return FluidType.Lava;

        var cell = WorldToCell(worldPos);
        if (_cells.TryGetValue(cell, out var sim) && sim.Level > 0)
            return sim.Type;

        foreach (var v in _volumes)
        {
            if (v.Bounds.HasPoint(worldPos))
                return v.Type;
        }
        return FluidType.None;
    }

    public static Vector3I WorldToCell(Vector3 worldPos) => new(
        Mathf.FloorToInt(worldPos.X / CellSize),
        Mathf.FloorToInt(worldPos.Y / CellSize),
        Mathf.FloorToInt(worldPos.Z / CellSize));

    private Vector3 CellBottomCenter(Vector3I cell)
    {
        if (MainScene?.Terrain != null)
            return MainScene.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f));
        return new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f) * CellSize;
    }

    // ── Cellular simulation API ───────────────────────────────────────

    public bool AddSimulationSource(Vector3 worldPos, int fluidType, int level = MaxCellLevel) =>
        AddSimulationSource(worldPos, (FluidType)fluidType, level);

    public bool AddSimulationSource(Vector3 worldPos, FluidType type, int level = MaxCellLevel)
    {
        if (type == FluidType.None || level <= 0) return false;
        EnsureSimVisuals();
        var cell = WorldToCell(worldPos);
        level = Math.Clamp(level, 1, MaxCellLevel);

        if (IsSolidCell(cell))
            return false;

        if (_cells.TryGetValue(cell, out var existing))
        {
            if (existing.Type == type)
            {
                existing.Level = Math.Min(MaxCellLevel, existing.Level + level);
                _cells[cell] = existing;
                RebuildSimulationVisuals();
                return true;
            }
            string? mixed = CombineFluids(existing.Type, type);
            if (mixed == null) return false;
            _cells.Remove(cell);
            LastMixResult = mixed;
            MixEvents++;
            TryPlaceSolidAt(cell, mixed);
            RebuildSimulationVisuals();
            return true;
        }

        if (_cells.Count >= MaxSimCells) return false;
        _cells[cell] = new SimCell(type, level);
        RebuildSimulationVisuals();
        return true;
    }

    public int GetSimulationFluidTypeAt(Vector3 worldPos) =>
        _cells.TryGetValue(WorldToCell(worldPos), out var cell) ? (int)cell.Type : 0;

    public int GetSimulationLevelAt(Vector3 worldPos) =>
        _cells.TryGetValue(WorldToCell(worldPos), out var cell) ? cell.Level : 0;

    public IEnumerable<(Vector3I Cell, int Type, int Level)> ExportSimulationCells()
    {
        foreach (var (cell, state) in _cells)
            if (state.Level > 0)
                yield return (cell, (int)state.Type, state.Level);
    }

    public void SetSimulationCell(Vector3I cell, int fluidType, int level) =>
        SetSimulationCell(cell, (FluidType)fluidType, level);

    public void SetSimulationCell(Vector3I cell, FluidType type, int level)
    {
        EnsureSimVisuals();
        if (type == FluidType.None || level <= 0) _cells.Remove(cell);
        else _cells[cell] = new SimCell(type, Math.Clamp(level, 1, MaxCellLevel));
        RebuildSimulationVisuals();
    }

    public void ClearSimulation()
    {
        _cells.Clear();
        _pendingSolidEdits.Clear();
        LastMixResult = string.Empty;
        RebuildSimulationVisuals();
    }

    /// <summary>Remove the topmost simulated liquid cell at a world position (used by buckets).</summary>
    public bool ConsumeSimulationAt(Vector3 worldPos)
    {
        if (!_cells.Remove(WorldToCell(worldPos))) return false;
        RebuildSimulationVisuals();
        return true;
    }

    public void RunSimulationSteps(int steps)
    {
        for (int i = 0; i < Math.Max(0, steps); i++)
            SimulationTick();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        PumpPendingSolidEdits();
        PlacedHouseItem.CheckLavaDamage(MainScene!);
        if (_cells.Count == 0) return;
        _simAccumulator += delta;
        bool changed = false;
        while (_simAccumulator >= SimTickSeconds)
        {
            _simAccumulator -= SimTickSeconds;
            changed |= SimulationTick();
        }
        if (changed) RebuildSimulationVisuals();
    }

    private bool IsSolidCell(Vector3I cell)
    {
        if (MainScene?.Terrain == null) return false;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        try
        {
            return tool.GetVoxel(cell) != 0;
        }
        finally
        {
            tool.Dispose();
        }
    }

    private bool SimulationTick()
    {
        PlacedHouseItem.CheckLavaDamage(MainScene!);
        if (_cells.Count == 0) return false;
        SimulationTickCount++;
        if (MainScene?.Terrain == null)
        {
            // Still simulate free-falling liquid when no terrain is bound.
            return SimulationTickCore(null);
        }
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return SimulationTickCore(null);
        try
        {
            return SimulationTickCore(tool);
        }
        finally
        {
            tool.Dispose();
        }
    }

    private bool SimulationTickCore(VoxelTool? tool)
    {
        bool changed = false;

        // Prune cells that became solid (a player placed a block inside water).
        List<Vector3I>? solidCells = null;
        foreach (var (pos, cell) in _cells)
        {
            if (tool != null && tool.GetVoxel(pos) != 0)
            {
                solidCells ??= new();
                solidCells.Add(pos);
            }
        }
        if (solidCells != null)
        {
            foreach (var pos in solidCells) _cells.Remove(pos);
            changed = true;
        }

        var keys = new List<Vector3I>(_cells.Keys);
        keys.Sort((a, b) =>
        {
            int y = a.Y.CompareTo(b.Y);
            if (y != 0) return y;
            int x = a.X.CompareTo(b.X);
            return x != 0 ? x : a.Z.CompareTo(b.Z);
        });
        var touched = new HashSet<Vector3I>();
        Vector3I[] horizontalDirs = [Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];

        foreach (var pos in keys)
        {
            if (touched.Contains(pos)) continue;
            if (!_cells.TryGetValue(pos, out var cell) || cell.Level <= 0) continue;
            if (tool != null && tool.GetVoxel(pos) != 0)
            {
                _cells.Remove(pos);
                changed = true;
                continue;
            }

            bool movedDown = false;
            var below = pos + Vector3I.Down;
            bool belowSolid = tool != null && tool.GetVoxel(below) != 0;
            if (!belowSolid)
            {
                if (_cells.TryGetValue(below, out var bcell))
                {
                    if (bcell.Type == cell.Type)
                    {
                        int space = MaxCellLevel - bcell.Level;
                        if (space > 0)
                        {
                            int move = Math.Min(cell.Level, space);
                            bcell.Level += move;
                            cell.Level -= move;
                            _cells[below] = bcell;
                            touched.Add(below);
                            changed = true;
                            movedDown = true;
                            if (cell.Level <= 0)
                            {
                                _cells.Remove(pos);
                                touched.Add(pos);
                                continue;
                            }
                            _cells[pos] = cell;
                        }
                    }
                    else
                    {
                        if (TryMixAt(below, cell.Type, tool))
                        {
                            _cells.Remove(pos);
                            touched.Add(pos);
                            changed = true;
                            continue;
                        }
                    }
                }
                else
                {
                    // Free-fall into the empty cell below.
                    _cells[below] = new SimCell(cell.Type, cell.Level);
                    _cells.Remove(pos);
                    touched.Add(below);
                    touched.Add(pos);
                    changed = true;
                    continue;
                }
            }

            // Only spread sideways when the cell is supported (or its fall is blocked).
            if (cell.Level > 1)
            {
                foreach (var dir in horizontalDirs)
                {
                    if (cell.Level <= 1) break;
                    var nb = pos + dir;
                    if (tool != null && tool.GetVoxel(nb) != 0) continue;
                    if (_cells.TryGetValue(nb, out var ncell))
                    {
                        if (ncell.Type != cell.Type)
                        {
                            if (TryMixAt(nb, cell.Type, tool))
                            {
                                cell.Level -= 1;
                                changed = true;
                                if (cell.Level <= 0) break;
                            }
                            continue;
                        }
                        int diff = cell.Level - ncell.Level;
                        int space = MaxCellLevel - ncell.Level;
                        if (diff > 1 && space > 0)
                        {
                            int move = Math.Min(space, Math.Max(1, diff / 2));
                            move = Math.Min(move, cell.Level - 1);
                            if (move > 0)
                            {
                                ncell.Level += move;
                                cell.Level -= move;
                                _cells[nb] = ncell;
                                touched.Add(nb);
                                changed = true;
                            }
                        }
                    }
                    else if (cell.Level > 1 && _cells.Count < MaxSimCells)
                    {
                        int move = Math.Min(cell.Level - 1, Math.Max(1, cell.Level / 2));
                        if (move > 0)
                        {
                            _cells[nb] = new SimCell(cell.Type, move);
                            cell.Level -= move;
                            touched.Add(nb);
                            changed = true;
                        }
                    }
                }
            }

            if (cell.Level <= 0) _cells.Remove(pos);
            else _cells[pos] = cell;
            touched.Add(pos);
            _ = movedDown;
        }
        return changed;
    }

    private bool TryMixAt(Vector3I targetCell, FluidType incomingType, VoxelTool? tool)
    {
        if (!_cells.TryGetValue(targetCell, out var existing)) return false;
        string? result = CombineFluids(existing.Type, incomingType);
        if (result == null) return false;

        _cells.Remove(targetCell);
        LastMixResult = result;
        MixEvents++;
        TryPlaceSolidAt(targetCell, result, tool);
        SoundManager.PlaySplash();
        return true;
    }

    private bool TryPlaceSolidAt(Vector3I cell, string blockId, VoxelTool? tool = null)
    {
        int model = Blocks.Model(blockId);
        if (model <= 0 || MainScene?.Terrain == null) return false;
        tool ??= MainScene.Terrain.GetVoxelTool();
        if (tool == null)
        {
            _pendingSolidEdits.Add((cell, model));
            return false;
        }
        if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One)))
        {
            _pendingSolidEdits.Add((cell, model));
            return false;
        }
        tool.SetVoxel(cell, (ulong)model);
        MainScene.Persistence?.RecordVoxelEdit(cell, model);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, model);
        return true;
    }

    private void PumpPendingSolidEdits()
    {
        if (_pendingSolidEdits.Count == 0 || MainScene?.Terrain == null) return;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            for (int i = _pendingSolidEdits.Count - 1; i >= 0; i--)
            {
                var (pos, model) = _pendingSolidEdits[i];
                if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) continue;
                tool.SetVoxel(pos, (ulong)model);
                MainScene.Persistence?.RecordVoxelEdit(pos, model);
                MainScene.Network?.NotifyLocalVoxelEdit(pos, model);
                _pendingSolidEdits.RemoveAt(i);
            }
        }
        finally
        {
            tool.Dispose();
        }
    }

    private static float SimulatedCellSurfaceHeight(int level)
    {
        float frac = level / (float)MaxCellLevel;
        return CellSize * Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
    }

    /// <summary>
    /// Highest liquid top surface overlapping the player's footprint that the feet cross this tick.
    /// Mirrors vanilla Collision.WaterCollision with waterWalk=true (top-of-liquid snap, no fallThrough).
    /// </summary>
    public bool TryGetWaterWalkingSurface(Vector3 worldCenter, float feetY, float nextFeetY, float footprintRadius,
        out float surfaceY, out FluidType type)
    {
        float maxTop = feetY + 0.08f;
        float minTop = nextFeetY - 0.04f;
        float bestY = float.NegativeInfinity;
        FluidType bestType = FluidType.None;

        void Consider(float top, FluidType fluid)
        {
            if (fluid == FluidType.None || top > maxTop || top < minTop || top <= bestY) return;
            bestY = top;
            bestType = fluid;
        }

        // Underworld global lava sea (same y threshold as GetFluidAt).
        Consider(-85f, FluidType.Lava);

        float r = Mathf.Max(0f, footprintRadius);
        foreach (var v in _volumes)
        {
            if (v.Type == FluidType.None) continue;
            if (worldCenter.X + r < v.Bounds.Position.X || worldCenter.X - r > v.Bounds.End.X ||
                worldCenter.Z + r < v.Bounds.Position.Z || worldCenter.Z - r > v.Bounds.End.Z)
                continue;
            Consider(v.Bounds.End.Y, v.Type);
        }

        if (_cells.Count > 0)
        {
            int cxMin = Mathf.FloorToInt((worldCenter.X - r) / CellSize);
            int cxMax = Mathf.FloorToInt((worldCenter.X + r) / CellSize);
            int czMin = Mathf.FloorToInt((worldCenter.Z - r) / CellSize);
            int czMax = Mathf.FloorToInt((worldCenter.Z + r) / CellSize);
            int cyMid = Mathf.FloorToInt(feetY / CellSize);
            for (int cy = cyMid - 1; cy <= cyMid + 1; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            for (int cz = czMin; cz <= czMax; cz++)
            {
                var cellPos = new Vector3I(cx, cy, cz);
                if (!_cells.TryGetValue(cellPos, out var cell) || cell.Level <= 0) continue;
                var center = CellBottomCenter(cellPos);
                float half = CellSize * 0.5f;
                if (worldCenter.X + r < center.X - half || worldCenter.X - r > center.X + half ||
                    worldCenter.Z + r < center.Z - half || worldCenter.Z - r > center.Z + half)
                    continue;
                Consider(center.Y + SimulatedCellSurfaceHeight(cell.Level), cell.Type);
            }
        }

        surfaceY = bestY;
        type = bestType;
        return bestType != FluidType.None;
    }

    private void RebuildSimulationVisuals()
    {
        if (!_simVisualsBuilt) EnsureSimVisuals();
        foreach (var (type, instance) in _simVisuals)
        {
            var list = new List<(Vector3I Pos, int Level)>();
            foreach (var (pos, cell) in _cells)
                if (cell.Type == type && cell.Level > 0)
                    list.Add((pos, cell.Level));
            var mm = instance.Multimesh;
            mm.InstanceCount = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var (pos, level) = list[i];
                float frac = level / (float)MaxCellLevel;
                float height = CellSize * Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
                Vector3 origin = CellBottomCenter(pos) + Vector3.Up * (height * 0.5f);
                var basis = Basis.FromScale(new Vector3(CellSize * 0.94f, height, CellSize * 0.94f));
                mm.SetInstanceTransform(i, new Transform3D(basis, origin));
            }
            instance.Visible = list.Count > 0;
        }
    }

    /// <summary>Classic Terraria liquid mixing: Water + Lava -> Obsidian, Water + Honey -> HoneyBlock, Lava + Honey -> CrispyHoneyBlock.</summary>
    public static string? CombineFluids(FluidType a, FluidType b)
    {
        if (a == b || a == FluidType.None || b == FluidType.None) return null;
        if ((a == FluidType.Water && b == FluidType.Lava) || (a == FluidType.Lava && b == FluidType.Water))
            return "Obsidian";
        if ((a == FluidType.Water && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Water))
            return "HoneyBlock";
        if ((a == FluidType.Lava && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Lava))
            return "CrispyHoneyBlock";
        return null;
    }

    /// <summary>Apply fluid physics &amp; status effects to the player every physics tick.</summary>
    public FluidType ProcessPlayerFluid(Player player, float dt)
    {
        var bodyFluid = GetFluidAt(player.GlobalPosition);
        var headFluid = GetFluidAt(player.GlobalPosition + Vector3.Up * 0.55f);
        if (bodyFluid != FluidType.None && player.HasBuff("Stinky"))
            player.RemoveBuff("Stinky");

        if (bodyFluid != FluidType.None && _lastPlayerFluid == FluidType.None)
            SoundManager.PlaySplash();
        _lastPlayerFluid = bodyFluid;

        // Breath / Oxygen meter (0..200); vanilla Gills (buff 4) counts as breathing normally.
        bool submerged = headFluid == FluidType.Water || headFluid == FluidType.Honey;
        if (submerged && !player.HasBuff("Gills"))
        {
            player.Breath = Math.Max(0f, player.Breath - dt * 28f);
            if (player.Breath <= 0f)
            {
                _drownTickTimer += dt;
                if (_drownTickTimer >= 0.8f)
                {
                    _drownTickTimer = 0f;
                    player.TakeDamage(10, Vector3.Zero, 0f, DamageType.Fall);
                }
            }
        }
        else
        {
            player.Breath = Math.Min(Player.MaxBreath, player.Breath + dt * 95f);
            _drownTickTimer = 0f;
        }

        // Lava burn damage; vanilla Obsidian Skin (buff 1) grants lava immunity. Water Walking
        // across the lava surface/sea still exposes the player to lava unless immune.
        bool onLavaSurface = player.OnLiquidSurface && player.SurfaceLiquidType == FluidType.Lava;
        if ((bodyFluid == FluidType.Lava || onLavaSurface) && !player.IsLavaImmune)
        {
            _lavaTickTimer += dt;
            if (_lavaTickTimer >= 0.75f)
            {
                _lavaTickTimer = 0f;
                player.TakeDamage(35, Vector3.Up, 3f, DamageType.Lava);
            }
        }
        else
        {
            _lavaTickTimer = 0f;
        }

        // Honey healing regeneration
        if (bodyFluid == FluidType.Honey && player.Health < player.EffectiveMaxHealth)
        {
            _honeyTickTimer += dt;
            if (_honeyTickTimer >= 0.5f)
            {
                _honeyTickTimer = 0f;
                player.Health = Math.Min(player.EffectiveMaxHealth, player.Health + 1);
            }
        }
        else
        {
            _honeyTickTimer = 0f;
        }

        return bodyFluid;
    }
}
