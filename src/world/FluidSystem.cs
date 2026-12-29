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
    Shimmer,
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
    private float _lavaContactCooldown;
    private float _honeyTickTimer;
    private double _breathTickAccumulator;
    private FluidType _lastPlayerFluid = FluidType.None;
    private bool _aetherShimmerAdded;
    private float _playerShimmerBuff;
    private float _playerShimmerTime;
    private uint _playerBaseCollisionMask;
    private bool _playerMaskOverridden;

    /// <summary>True while the player has vanilla Shimmering (buff 353) phase-sink state.</summary>
    public bool PlayerShimmering => _playerShimmerBuff > 0f;
    public float PlayerShimmerBuffSeconds => _playerShimmerBuff;
    public int ShimmerPhaseEvents { get; private set; }
    public int ShimmerUnstuckEvents { get; private set; }
    public string AetherFluidVolumeName => "AetherShimmer";
    public bool HasFluidVolume(string name)
    {
        foreach (var volume in _volumes)
            if (volume.Name == name) return true;
        return false;
    }
    public int FluidVolumeType(string name)
    {
        foreach (var volume in _volumes)
            if (volume.Name == name) return (int)volume.Type;
        return 0;
    }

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
    public int LavaDamageEvents { get; private set; }
    public int DrownDamageEvents { get; private set; }
    public int SimulationTotalLevel
    {
        get
        {
            int total = 0;
            foreach (var (_, cell) in _cells) total += cell.Level;
            return total;
        }
    }

    public void AddFluidBox(string name, int fluidType, Vector3 center, Vector3 size) =>
        AddVolume(name, (FluidType)fluidType, center, size);

    public int GetFluidTypeAt(Vector3 worldPos) => (int)GetFluidAt(worldPos);

    public string MixFluids(int a, int b) => CombineFluids((FluidType)a, (FluidType)b) ?? string.Empty;

    public FluidVolume AddVolume(string name, FluidType type, Vector3 center, Vector3 size)
    {
        var bounds = new Aabb(center - size * 0.5f, size);
        string biome = ResolveFluidBiomeAt(center);
        var material = CreateFluidMaterial(type, simulation: false, biome: biome);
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
        else if (type == FluidType.Shimmer)
        {
            // Vanilla Shimmer emits a bright pinkish-purple glow; light the Aether cavern.
            mesh.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.88f, 0.52f, 1f),
                LightEnergy = 4.5f,
                OmniRange = Math.Max(size.X, size.Z) * 1.35f + 7f,
                ShadowEnabled = false,
            });
        }

        var vol = new FluidVolume(name, type, bounds, mesh);
        _volumes.Add(vol);
        return vol;
    }

    private static Shader? _waterShader;
    private readonly List<ShaderMaterial> _waterMaterials = new();
    private double _waterAtmosphereTimer;

    private string ResolveFluidBiomeAt(Vector3 worldPos)
    {
        int vx = Mathf.FloorToInt(worldPos.X / CellSize);
        int vz = Mathf.FloorToInt(worldPos.Z / CellSize);
        if (WorldPlan.IsInOceanBandVoxelX(vx)) return "Ocean";
        return BiomeDetector.GetGenerationBiome(vx, vz);
    }

    /// <summary>Vanilla Liquid_0..13 biome water palette calibrated to Sea.png and Snow.png.</summary>
    public static (Color Deep, Color Shallow, Color Crest) GetBiomeWaterPalette(string biome, bool bloodMoon = false)
    {
        if (bloodMoon)
            return (new Color("7c0f14"), new Color("d41c1d"), new Color("ff8086"));
        return biome switch
        {
            // Snow.png: bright glacial teal-cyan water
            "Snow" => (new Color("0b4c7a"), new Color("279dce"), new Color("a8ecff")),
            // Jungle: tropical turquoise water (Liquid_3)
            "Jungle" => (new Color("0c625b"), new Color("18a89a"), new Color("8ff0df")),
            // Desert: warm oasis emerald-amber water (Liquid_6/12)
            "Desert" => (new Color("1e6e58"), new Color("35b88e"), new Color("b0f2d4")),
            // Corruption: deep violet water (Liquid_2)
            "Corruption" => (new Color("2c1a5c"), new Color("4b2e90"), new Color("a68ce8")),
            // Crimson: blood-rose water (Liquid_10)
            "Crimson" => (new Color("681f31"), new Color("bf4961"), new Color("f09aa8")),
            // Hallow: magenta water (Liquid_4)
            "Hallow" => (new Color("6b127c"), new Color("bf23d5"), new Color("f4a6ff")),
            // Sea.png & Forest: deep cobalt ocean blue (Liquid_0/13) with crisp cyan crest
            _ => (new Color("0d3194"), new Color("1f5fce"), new Color("8fd6ff")),
        };
    }

    private Material CreateFluidMaterial(FluidType type, bool simulation = false, string biome = "Forest")
    {
        _waterShader ??= GD.Load<Shader>("res://src/world/terraria_water.gdshader");
        if (_waterShader != null)
        {
            var (deep, shallow, crest) = GetBiomeWaterPalette(biome);
            var mat = new ShaderMaterial { Shader = _waterShader };
            mat.SetShaderParameter("fluid_kind", type switch
            {
                FluidType.Lava => 1,
                FluidType.Honey => 2,
                FluidType.Shimmer => 3,
                _ => 0,
            });
            mat.SetShaderParameter("deep_color", new Vector3(deep.R, deep.G, deep.B));
            mat.SetShaderParameter("shallow_color", new Vector3(shallow.R, shallow.G, shallow.B));
            mat.SetShaderParameter("crest_color", new Vector3(crest.R, crest.G, crest.B));
            mat.SetShaderParameter("base_alpha", type switch
            {
                FluidType.Lava => 0.94f,
                FluidType.Honey => 0.84f,
                FluidType.Shimmer => 0.82f,
                _ => simulation ? 0.82f : 0.78f,
            });
            _waterMaterials.Add(mat);
            return mat;
        }

        Color col = type switch
        {
            FluidType.Lava => new Color(0.98f, 0.34f, 0.08f, simulation ? 0.90f : 0.88f),
            FluidType.Honey => new Color(0.95f, 0.72f, 0.14f, simulation ? 0.86f : 0.82f),
            FluidType.Shimmer => new Color(0.88f, 0.52f, 1.0f, simulation ? 0.82f : 0.76f),
            _ => new Color(0.14f, 0.52f, 0.92f, simulation ? 0.72f : 0.62f),
        };
        return new StandardMaterial3D
        {
            AlbedoColor = col,
            Roughness = 0.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private void SyncFluidAtmosphere(double delta)
    {
        _waterAtmosphereTimer += delta;
        if (_waterAtmosphereTimer < 0.25) return;
        _waterAtmosphereTimer = 0;
        var cycle = MainScene?.DayCycleNode;
        if (cycle == null || _waterMaterials.Count == 0) return;

        float dayFactor = cycle.IsNight ? 0.32f : 1.0f;
        Color tint = cycle.BloodMoonActive && cycle.IsNight
            ? new Color(0.75f, 0.26f, 0.28f)
            : new Color(dayFactor, dayFactor * 0.98f, dayFactor * 0.95f);
        Color fog = cycle.SkyHorizonColorForTest;
        bool isSurface = cycle.CurrentDepth == DepthLayer.Surface;
        float fogStrength = isSurface ? 0.45f : 0.55f;
        if (!isSurface) fog = new Color(0.03f, 0.03f, 0.04f);

        for (int i = _waterMaterials.Count - 1; i >= 0; i--)
        {
            var mat = _waterMaterials[i];
            if (mat == null || !GodotObject.IsInstanceValid(mat))
            {
                _waterMaterials.RemoveAt(i);
                continue;
            }
            mat.SetShaderParameter("light_tint", new Vector3(tint.R, tint.G, tint.B));
            mat.SetShaderParameter("horizon_fog_color", new Vector3(fog.R, fog.G, fog.B));
            mat.SetShaderParameter("horizon_fog_strength", fogStrength);
        }
    }

    public override void _Ready()
    {
        base._Ready();
        EnsureSimVisuals();
        EnsureAetherShimmerVolume();
    }

    /// <summary>
    /// Register the deterministic Aether/Shimmer pool static volume matching the cells carved
    /// by WorldFeatures.GenerateAether (21x21 cells, 4 cells deep, top cell = AetherFloorY).
    /// </summary>
    private void EnsureAetherShimmerVolume()
    {
        if (_aetherShimmerAdded || MainScene?.Terrain == null) return;
        _aetherShimmerAdded = true;
        int cx = WorldFeatures.AetherCenterX, cz = WorldFeatures.AetherCenterZ;
        int floorY = WorldFeatures.AetherFloorY;
        int half = WorldFeatures.AetherPoolHalfXZ;
        int depth = WorldFeatures.AetherPoolDepth;
        Vector3 center = MainScene.Terrain.ToGlobal(new Vector3(
            cx + 0.5f, floorY + 1f - depth * 0.5f, cz + 0.5f));
        float width = (half * 2 + 1) * Constants.BlockSize - 0.12f;
        float height = depth * Constants.BlockSize - 0.06f;
        AddVolume("AetherShimmer", FluidType.Shimmer, center, new Vector3(width, height, width));
    }

    private void EnsureSimVisuals()
    {
        if (_simVisualsBuilt) return;
        _simVisualsBuilt = true;
        var box = new BoxMesh { Size = Vector3.One };
        foreach (FluidType type in new[] { FluidType.Water, FluidType.Lava, FluidType.Honey, FluidType.Shimmer })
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
        var cell = WorldToCell(worldPos);
        bool remixCentralDry = WorldFeatures.IsInRemixCentralClearedCell(cell.X, cell.Y, cell.Z);
        // Underworld global lava sea deep below the caverns. Remix relocates the surface
        // and ocean band down near the Underworld; the explicit UnderworldLava volume
        // covers the fortress sea, while this fallback only triggers deep below the
        // starting mound floor (local Y <= -413 => world Y <= -206.5) so the Underworld
        // spawn terrace is not treated as immersed in lava. FinishRemixWorld's central
        // Underworld clearing drains generated static liquids inside the central band,
        // while simulation cells placed later still win inside that band.
        if (WorldPlan.RemixTerrainActive)
        {
            if (!remixCentralDry && worldPos.Y < -206.5f)
                return FluidType.Lava;
        }
        else if (worldPos.Y < -85f)
        {
            return FluidType.Lava;
        }

        if (_cells.TryGetValue(cell, out var sim) && sim.Level > 0)
            return sim.Type;
        if (remixCentralDry)
            return FluidType.None;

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

    public static bool IsBucketableFluid(FluidType type) =>
        type is FluidType.Water or FluidType.Lava or FluidType.Honey;

    /// <summary>
    /// Empty Bucket scoop (vanilla Player.ItemCheck_UseBuckets): a bucket can hold Water, Lava or
    /// Honey but never Shimmer, and tiny puddles fail the 3x3 sum check (vanilla liquid > 100/255).
    /// Scooping drains the target cell and enough neighboring cells to fill one 255-unit bucket.
    /// </summary>
    public bool TryScoopLiquid(Vector3 worldPos, out FluidType scoopedType)
    {
        scoopedType = FluidType.None;
        var cell = WorldToCell(worldPos);
        if (_cells.TryGetValue(cell, out var target) && target.Level > 0)
        {
            if (!IsBucketableFluid(target.Type)) return false;
            int total = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (_cells.TryGetValue(cell + new Vector3I(dx, dy, dz), out var around) &&
                            around.Type == target.Type)
                            total += around.Level;
            // MaxCellLevel=8 represents 255 vanilla units; >100 units is >=4 eighth-cells.
            if (total * 255 < 101 * MaxCellLevel) return false;

            scoopedType = target.Type;
            int capacity = MaxCellLevel;
            int drained = Math.Min(target.Level, capacity);
            target.Level -= drained;
            if (target.Level <= 0) _cells.Remove(cell);
            else _cells[cell] = target;
            for (int dx = -1; dx <= 1 && drained < capacity; dx++)
                for (int dy = -1; dy <= 1 && drained < capacity; dy++)
                    for (int dz = -1; dz <= 1 && drained < capacity; dz++)
                    {
                        if (dx == 0 && dy == 0 && dz == 0) continue;
                        var neighbor = cell + new Vector3I(dx, dy, dz);
                        if (!_cells.TryGetValue(neighbor, out var state) ||
                            state.Type != scoopedType || state.Level <= 0) continue;
                        int take = Math.Min(state.Level, capacity - drained);
                        state.Level -= take;
                        drained += take;
                        if (state.Level <= 0) _cells.Remove(neighbor);
                        else _cells[neighbor] = state;
                    }
            RebuildSimulationVisuals();
            return true;
        }

        FluidType staticType = GetFluidAt(worldPos);
        if (!IsBucketableFluid(staticType)) return false;
        scoopedType = staticType;
        return true;
    }

    /// <summary>Script-friendly wrapper returning the bucketable FluidType id (0 when scoop fails).</summary>
    public int TryScoopLiquidAt(Vector3 worldPos)
    {
        return TryScoopLiquid(worldPos, out FluidType fluid) ? (int)fluid : 0;
    }

    public void RunSimulationSteps(int steps)
    {
        for (int i = 0; i < Math.Max(0, steps); i++)
            SimulationTick();
    }

    public override void _ExitTree()
    {
        _waterMaterials.Clear();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        EnsureAetherShimmerVolume();
        SyncFluidAtmosphere(delta);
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

    private bool TryDestroyLavaThornAt(VoxelTool? tool, Vector3I cell) =>
        tool != null && MainScene?.Thorns?.TryDestroyThornByLava(tool, cell) == true;

    private bool SimulationTickCore(VoxelTool? tool)
    {
        bool changed = false;

        // Prune cells that became solid (a player placed a block inside water). Vanilla
        // Liquid.AddWater/CheckLavaDeath removes lava-death tiles in a lava cell first.
        List<Vector3I>? solidCells = null;
        foreach (var (pos, cell) in _cells)
        {
            if (tool != null && tool.GetVoxel(pos) != 0)
            {
                if (cell.Type == FluidType.Lava && TryDestroyLavaThornAt(tool, pos))
                    continue;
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
                if (cell.Type == FluidType.Lava && TryDestroyLavaThornAt(tool, pos))
                    continue;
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
                // First resolve contacts with a different liquid: vanilla LiquidCheck turns
                // touching Water/Lava/Honey/Shimmer into Obsidian/HoneyBlock/CrispyHoneyBlock/
                // ShimmerBlock rather than merging the two liquids.
                foreach (var dir in horizontalDirs)
                {
                    if (cell.Level <= 1) break;
                    var nb = pos + dir;
                    if (tool != null && tool.GetVoxel(nb) != 0) continue;
                    if (!_cells.TryGetValue(nb, out var ncell) || ncell.Type == cell.Type) continue;
                    if (TryMixAt(nb, cell.Type, tool))
                    {
                        cell.Level -= 1;
                        changed = true;
                    }
                }

                // Vanilla Liquid.Update equilibrates adjacent columns. Collect lower same-type
                // neighbors and empty cells above supports, then pour the mobile volume (levels
                // above 1) into the lowest candidates one unit at a time. This keeps X/Z spread
                // symmetric, settles surfaces to a <=1 level difference, and conserves volume.
                var equalize = new List<(Vector3I Cell, int Level)>();
                foreach (var dir in horizontalDirs)
                {
                    var nb = pos + dir;
                    if (tool != null && tool.GetVoxel(nb) != 0) continue;
                    if (_cells.TryGetValue(nb, out var ncell))
                    {
                        if (ncell.Type == cell.Type && ncell.Level < cell.Level - 1)
                            equalize.Add((nb, ncell.Level));
                    }
                    else if (_cells.Count + equalize.Count < MaxSimCells)
                    {
                        equalize.Add((nb, 0));
                    }
                }
                if (equalize.Count > 0 && cell.Level > 1)
                {
                    int total = cell.Level;
                    foreach (var (_, level) in equalize) total += level;
                    int desired = Math.Max(1, total / (equalize.Count + 1));
                    int mobile = Math.Max(0, cell.Level - desired);
                    for (int unit = 0; unit < mobile && cell.Level > 1; unit++)
                    {
                        int bestIndex = -1;
                        int bestLevel = int.MaxValue;
                        for (int i = 0; i < equalize.Count; i++)
                        {
                            int liveLevel = _cells.TryGetValue(equalize[i].Cell, out var live)
                                ? live.Level
                                : equalize[i].Level;
                            if (liveLevel >= MaxCellLevel) continue;
                            if (liveLevel < bestLevel)
                            {
                                bestLevel = liveLevel;
                                bestIndex = i;
                            }
                        }
                        if (bestIndex < 0) break;
                        var target = equalize[bestIndex];
                        if (_cells.TryGetValue(target.Cell, out var existing))
                        {
                            existing.Level = Math.Min(MaxCellLevel, existing.Level + 1);
                            _cells[target.Cell] = existing;
                            equalize[bestIndex] = (target.Cell, existing.Level);
                        }
                        else
                        {
                            _cells[target.Cell] = new SimCell(cell.Type, 1);
                            equalize[bestIndex] = (target.Cell, 1);
                        }
                        cell.Level--;
                        touched.Add(target.Cell);
                        changed = true;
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

    /// <summary>
    /// Classic Terraria liquid mixing (Liquid.GetLiquidMergeTypes / CreateLiquidMergeTile):
    /// Water + Lava -> Obsidian (56), Water + Honey -> HoneyBlock (229),
    /// Lava + Honey -> CrispyHoneyBlock (230), and any liquid touching Shimmer -> ShimmerBlock (659).
    /// </summary>
    public static string? CombineFluids(FluidType a, FluidType b)
    {
        if (a == b || a == FluidType.None || b == FluidType.None) return null;
        if ((a == FluidType.Shimmer) != (b == FluidType.Shimmer)) return "ShimmerBlock";
        if ((a == FluidType.Water && b == FluidType.Lava) || (a == FluidType.Lava && b == FluidType.Water))
            return "Obsidian";
        if ((a == FluidType.Water && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Water))
            return "HoneyBlock";
        if ((a == FluidType.Lava && b == FluidType.Honey) || (a == FluidType.Honey && b == FluidType.Lava))
            return "CrispyHoneyBlock";
        return null;
    }

    private bool PlayerHasDivingHelmet(Player player) =>
        player.Equipment.HasAccessory("DivingHelmet") ||
        player.Equipment.HasAccessory("DivingGear") ||
        player.Equipment.HasAccessory("JellyfishDivingGear") ||
        player.Equipment.HasAccessory("ArcticDivingGear");

    /// <summary>Apply fluid physics &amp; status effects to the player every physics tick.</summary>
    public FluidType ProcessPlayerFluid(Player player, float dt)
    {
        float delta = Math.Max(0f, dt);
        var bodyFluid = GetFluidAt(player.GlobalPosition);
        var headFluid = GetFluidAt(player.GlobalPosition + Vector3.Up * 0.55f);
        if (bodyFluid != FluidType.None && player.HasBuff("Stinky"))
            player.RemoveBuff("Stinky");

        if (bodyFluid != FluidType.None && _lastPlayerFluid == FluidType.None)
            SoundManager.PlaySplash();
        _lastPlayerFluid = bodyFluid;

        // Breath / Oxygen meter (0..200). Vanilla CheckDrowning: submerged water/honey
        // (never lava or shimmer) drains 1 breath every breathCDMax=7 ticks (42 with a
        // Diving Helmet), dealing 2 direct damage at zero breath; air restores 3 per tick
        // (180/s). Gills counts as breathing normally.
        bool submerged = (headFluid == FluidType.Water || headFluid == FluidType.Honey) &&
            !player.HasBuff("Gills");
        if (submerged)
        {
            double interval = (PlayerHasDivingHelmet(player) ? 42.0 : 7.0) / 60.0;
            _breathTickAccumulator += delta;
            while (_breathTickAccumulator >= interval)
            {
                _breathTickAccumulator -= interval;
                player.Breath = Math.Max(0f, player.Breath - 1f);
                if (player.Breath <= 0f)
                {
                    player.ApplyDrowningDamage(2);
                    DrownDamageEvents++;
                }
            }
        }
        else
        {
            _breathTickAccumulator = 0;
            player.Breath = Math.Min(Player.MaxBreath, player.Breath + delta * 180f);
        }

        // Lava contact (vanilla Player.Update / lavaTime): first contact deals 80 damage
        // (Obsidian Skin grants lavaImmune), applies On Fire! for 7 seconds, then cannot
        // damage again for 420 ticks while continuously submerged. Entering water/honey/
        // shimmer extinguishes On Fire!.
        bool onLavaSurface = player.OnLiquidSurface && player.SurfaceLiquidType == FluidType.Lava;
        bool inLava = bodyFluid == FluidType.Lava || onLavaSurface;
        if (inLava && !player.IsLavaImmune)
        {
            if (_lavaContactCooldown > 0f)
                _lavaContactCooldown = Math.Max(0f, _lavaContactCooldown - delta);
            if (_lavaContactCooldown <= 0f)
            {
                _lavaContactCooldown = 7f;
                player.TakeDamage(80, Vector3.Up, 3f, DamageType.Lava);
                player.ApplyBuff("OnFire", 7f);
                LavaDamageEvents++;
            }
        }
        else
        {
            _lavaContactCooldown = Math.Max(0f, _lavaContactCooldown - delta);
            if (player.IsLavaImmune) _lavaContactCooldown = 0f;
        }

        if (bodyFluid is FluidType.Water or FluidType.Honey or FluidType.Shimmer &&
            !player.IsLavaImmune && player.HasBuff("OnFire"))
            player.RemoveBuff("OnFire");

        // Honey healing regeneration
        if (bodyFluid == FluidType.Honey && player.Health < player.EffectiveMaxHealth)
        {
            _honeyTickTimer += delta;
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

        UpdateShimmerPhase(player, bodyFluid, headFluid, delta);
        return bodyFluid;
    }

    // ── Shimmer contact: vanilla buff 353 phase-sink ────────────────────
    private bool IsWorldSolid(Vector3 worldPos)
    {
        if (MainScene?.Terrain == null) return false;
        return IsSolidCell(WorldToCell(worldPos));
    }

    /// <summary>
    /// Vanilla Player buff 353 (Shimmering): while submerged in Shimmer the player gains a
    /// 60-tick Shimmering buff and ignores tile collisions (position += velocity * 0.375,
    /// Player.cs lines 14664/22900); embedded in blocks the buff refreshes to 6 ticks until
    /// TryToShimmerUnstuck finds a Shimmer-free spot after 20s with input (or 60s idle).
    /// In this 3D adaptation we disable the CharacterBody3D collision mask while shimmering
    /// and cap phase velocity; leaving Shimmer decays the buff before restoring collisions.
    /// </summary>
    private void UpdateShimmerPhase(Player player, FluidType bodyFluid, FluidType headFluid, float delta)
    {
        if (player.IsDead) return;
        bool inShimmer = bodyFluid == FluidType.Shimmer || headFluid == FluidType.Shimmer;
        if (inShimmer)
        {
            if (_playerShimmerBuff <= 0f)
                ShimmerPhaseEvents++;
            _playerShimmerBuff = 1f;
        }
        else if (_playerShimmerBuff > 0f)
        {
            bool embedded = IsWorldSolid(player.GlobalPosition) ||
                IsWorldSolid(player.GlobalPosition - Vector3.Up * 0.5f);
            if (embedded)
                _playerShimmerBuff = Math.Max(_playerShimmerBuff, 0.1f);
            _playerShimmerBuff = Math.Max(0f, _playerShimmerBuff - delta);
        }

        if (_playerShimmerBuff > 0f)
        {
            if (!_playerMaskOverridden)
            {
                _playerBaseCollisionMask = player.CollisionMask;
                _playerMaskOverridden = true;
            }
            _playerShimmerTime += delta;
            player.CollisionMask = 0;
            // Phase movement ignores blocks but is slow (vanilla 0.375 movement multiplier).
            var velocity = player.Velocity;
            velocity.Y = Mathf.Clamp(velocity.Y, -4.5f, 1.4f);
            player.Velocity = velocity;
            bool pressing = Input.IsActionPressed("move_left") || Input.IsActionPressed("move_right") ||
                Input.IsActionPressed("move_forward") || Input.IsActionPressed("move_back") ||
                Input.IsActionPressed("jump");
            if (_playerShimmerTime >= 60f || (pressing && _playerShimmerTime >= 20f))
                UnstuckShimmerPlayer(player);
        }
        else
        {
            if (_playerMaskOverridden)
            {
                player.CollisionMask = _playerBaseCollisionMask;
                _playerMaskOverridden = false;
            }
            if (_playerShimmerTime > 0f)
            {
                _playerShimmerTime = 0f;
                if (IsWorldSolid(player.GlobalPosition) ||
                    IsWorldSolid(player.GlobalPosition - Vector3.Up * 0.5f))
                    UnstuckShimmerPlayer(player);
            }
        }
    }

    /// <summary>Vanilla Player.ShimmerUnstuck: teleport to the closest non-Shimmer free spot.</summary>
    public void UnstuckShimmerPlayer()
    {
        if (MainScene?.Player is Player player)
            UnstuckShimmerPlayer(player);
    }

    private void UnstuckShimmerPlayer(Player player)
    {
        _playerShimmerBuff = 0f;
        _playerShimmerTime = 0f;
        if (_playerMaskOverridden)
        {
            player.CollisionMask = _playerBaseCollisionMask;
            _playerMaskOverridden = false;
        }
        if (MainScene?.Terrain == null) return;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            Vector3 local = MainScene.Terrain.ToLocal(player.GlobalPosition);
            Vector3I origin = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            for (int radius = 0; radius <= 24; radius++)
                for (int dy = 0; dy <= 16; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                        for (int dz = -radius; dz <= radius; dz++)
                        {
                            if (radius > 0 && Math.Abs(dx) != radius && Math.Abs(dz) != radius) continue;
                            var cell = origin + new Vector3I(dx, dy, dz);
                            if (tool.GetVoxel(cell) != 0 || tool.GetVoxel(cell + Vector3I.Up) != 0) continue;
                            if (tool.GetVoxel(cell + Vector3I.Down) == 0) continue;
                            Vector3 world = MainScene.Terrain.ToGlobal(new Vector3(
                                cell.X + 0.5f, cell.Y + 1.02f, cell.Z + 0.5f));
                            if (GetFluidAt(world) == FluidType.Shimmer) continue;
                            player.GlobalPosition = world;
                            player.Velocity = Vector3.Zero;
                            ShimmerUnstuckEvents++;
                            return;
                        }
            // Fallback: lift out of the current column.
            player.GlobalPosition += Vector3.Up * 3f;
            player.Velocity = Vector3.Zero;
            ShimmerUnstuckEvents++;
        }
        finally
        {
            tool.Dispose();
        }
    }
}
