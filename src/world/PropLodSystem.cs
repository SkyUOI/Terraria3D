using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Chunked 3-tier distance-LOD renderer for high-poly 3D voxel tile props (tall grass, flowers,
/// mushrooms, vines, cobwebs, ash plants, Queen Bee larva) detached from VoxelMesherBlocky chunks:
/// - LOD0 (0..22 m / 0..44 voxels): full 3D volumetric voxel mesh (block_voxel_prop.gdshader)
/// - LOD1 (22..46 m / 44..92 voxels): 8-triangle vanilla crossed-quad cutout (block_atlas_cutout.gdshader)
/// - LOD2 (>46 m): culled by Godot's native GPU VisibilityRange right where horizon fog starts (42 m).
/// Hero props (larva) remain full 3D out to 64 m. Mounted as a child of VoxelTerrain so vertex
/// positions in local voxel space match VoxelTerrain's MODEL_MATRIX and shaders bit-for-bit.
/// </summary>
public partial class PropLodSystem : Node3D
{
    public const int ChunkSize = 16;
    private const int ChunkTotal = ChunkSize * ChunkSize * ChunkSize;

    // World-unit distances (1 voxel = 0.5 world units).
    public const float Lod0EndDistance = 22.0f;
    public const float Lod0TransitionMargin = 1.5f;
    public const float Lod1EndDistance = 46.0f;
    public const float Lod1EndMargin = 2.0f;
    public const float HeroLod0EndDistance = 64.0f;

    private const int RenderRadiusChunks = 7; // 112 voxels = 56 m (> Lod1EndDistance + margin)
    private const int UnloadRadiusChunks = 8; // 1-chunk hysteresis
    private const int ScansPerFrame = 20;
    private const double CameraCullIntervalSeconds = 0.25;

    private sealed class MeshTemplate
    {
        public readonly Vector3[] Positions;
        public readonly Vector3[] Normals;
        public readonly Vector2[] Uvs;
        public readonly int[] Indices;

        public MeshTemplate(Mesh mesh)
        {
            var arrays = mesh.SurfaceGetArrays(0);
            Positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            int[] idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (idx.Length > 0)
            {
                Indices = idx;
            }
            else
            {
                Indices = new int[Positions.Length];
                for (int i = 0; i < Positions.Length; i++) Indices[i] = i;
            }
        }
    }

    private sealed class PropTemplate
    {
        public required MeshTemplate Lod0;
        public required MeshTemplate Lod1;
        public required bool IsEchoCoated;
        public required bool IsHeroProp;
        public bool IsWildLifeCrystal { get; init; }
    }

    private sealed class PropChunk
    {
        public readonly Vector3I Coord;
        public ulong PropHash;
        public MeshInstance3D? Lod0Mesh;
        public MeshInstance3D? Lod1Mesh;
        public MeshInstance3D? HeroLod0Mesh;
        public MeshInstance3D? CoatedLod0Mesh;
        public MeshInstance3D? CoatedLod1Mesh;
        public MeshInstance3D? WildLifeCrystalLod0Mesh;
        public MeshInstance3D? CoatedWildLifeCrystalLod0Mesh;

        public PropChunk(Vector3I coord)
        {
            Coord = coord;
        }
    }

    private sealed class MeshBuilder
    {
        public readonly List<Vector3> Positions = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<int> Indices = new();

        public bool HasGeometry => Positions.Count > 0;

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Uvs.Clear();
            Indices.Clear();
        }

        public void Append(MeshTemplate template, float ox, float oy, float oz)
        {
            int baseVert = Positions.Count;
            Vector3[] srcPos = template.Positions;
            Vector3[] srcNrm = template.Normals;
            Vector2[] srcUv = template.Uvs;
            int[] srcIdx = template.Indices;

            for (int i = 0; i < srcPos.Length; i++)
            {
                var p = srcPos[i];
                Positions.Add(new Vector3(p.X + ox, p.Y + oy, p.Z + oz));
            }
            if (srcNrm.Length == srcPos.Length)
            {
                for (int i = 0; i < srcNrm.Length; i++) Normals.Add(srcNrm[i]);
            }
            else
            {
                for (int i = 0; i < srcPos.Length; i++) Normals.Add(Vector3.Up);
            }
            if (srcUv.Length == srcPos.Length)
            {
                for (int i = 0; i < srcUv.Length; i++) Uvs.Add(srcUv[i]);
            }
            else
            {
                for (int i = 0; i < srcPos.Length; i++) Uvs.Add(Vector2.Zero);
            }
            for (int i = 0; i < srcIdx.Length; i++)
                Indices.Add(baseVert + srcIdx[i]);
        }

        public ArrayMesh Build()
        {
            var mesh = new ArrayMesh();
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = Positions.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = Normals.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = Uvs.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = Indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    private readonly Dictionary<Vector3I, PropChunk> _chunks = new();
    private readonly HashSet<Vector3I> _loadedBlocks = new();
    private readonly Queue<Vector3I> _pendingScan = new();
    private readonly HashSet<Vector3I> _pendingSet = new();
    private readonly List<Vector3I> _unloadScratch = new();
    private readonly ushort[] _voxelScratch = new ushort[ChunkTotal];

    private readonly MeshBuilder _lod0Builder = new();
    private readonly MeshBuilder _lod1Builder = new();
    private readonly MeshBuilder _heroBuilder = new();
    private readonly MeshBuilder _coatedLod0Builder = new();
    private readonly MeshBuilder _coatedLod1Builder = new();
    private readonly MeshBuilder _wildLifeCrystalBuilder = new();
    private readonly MeshBuilder _coatedWildLifeCrystalBuilder = new();

    private PropTemplate?[] _templatesByModel = Array.Empty<PropTemplate?>();
    private VoxelBuffer? _scanBuffer;
    private VoxelTerrain? _connectedTerrain;
    private Callable _onBlockLoadedCallable;
    private Callable _onBlockUnloadedCallable;
    private Vector3I _lastCamChunk = new(int.MinValue, int.MinValue, int.MinValue);
    private double _cameraCullTimer;
    private int _watchIndex;
    private bool _initialScanDone;

    private static readonly Vector3I[] WatchOffsets = BuildWatchOffsets();

    public Main? MainScene { get; set; }
    public int TrackedChunkCount => _chunks.Count;
    public int LoadedBlockCount => _loadedBlocks.Count;
    public bool HasWildLifeCrystalTemplate { get; private set; }

    private static Vector3I[] BuildWatchOffsets()
    {
        var list = new List<Vector3I>(27);
        for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0 || dz != 0)
                        list.Add(new Vector3I(dx, dy, dz));
        return list.ToArray();
    }

    private static int ChebyshevDistance(Vector3I a, Vector3I b) =>
        Math.Max(Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)), Math.Abs(a.Z - b.Z));

    private static Vector3I ChunkOf(Vector3I cell) => new(
        NaturalJungleWallStreamer.FloorDiv(cell.X, ChunkSize),
        NaturalJungleWallStreamer.FloorDiv(cell.Y, ChunkSize),
        NaturalJungleWallStreamer.FloorDiv(cell.Z, ChunkSize));

    public override void _Ready()
    {
        BuildTemplateTable();
        _scanBuffer = new VoxelBuffer();
        _scanBuffer.Create(ChunkSize, ChunkSize, ChunkSize);
        ConnectTerrainSignals();
    }

    public override void _ExitTree()
    {
        DisconnectTerrainSignals();
        foreach (var chunk in _chunks.Values)
            FreeChunkMeshes(chunk);
        _chunks.Clear();
        _loadedBlocks.Clear();
        _pendingScan.Clear();
        _pendingSet.Clear();
        _scanBuffer?.Dispose();
        _scanBuffer = null;
    }

    private void BuildTemplateTable()
    {
        var specs = BlockPalette.PropLodByModelIndex;
        int crystalBase = WildLifeCrystalVisual.BaseModelIndex;
        int crystalCoated = WildLifeCrystalVisual.CoatedModelIndex;
        Mesh? crystalMesh = crystalBase > 0 ? WildLifeCrystalVisual.LoadLod0Mesh() : null;
        bool hasCrystal = crystalMesh != null && crystalMesh.GetSurfaceCount() > 0;
        if (specs.Count == 0 && !hasCrystal)
        {
            _templatesByModel = Array.Empty<PropTemplate?>();
            return;
        }
        int maxId = 0;
        foreach (int id in specs.Keys)
            if (id > maxId) maxId = id;
        if (hasCrystal)
        {
            maxId = Math.Max(maxId, crystalBase);
            if (crystalCoated > 0) maxId = Math.Max(maxId, crystalCoated);
        }
        var table = new PropTemplate?[maxId + 1];
        var meshCache = new Dictionary<Mesh, MeshTemplate>();
        MeshTemplate GetMeshTemplate(Mesh m)
        {
            if (!meshCache.TryGetValue(m, out var t))
            {
                t = new MeshTemplate(m);
                meshCache[m] = t;
            }
            return t;
        }
        foreach (var (id, spec) in specs)
        {
            table[id] = new PropTemplate
            {
                Lod0 = GetMeshTemplate(spec.Lod0Mesh),
                Lod1 = GetMeshTemplate(spec.Lod1Mesh),
                IsEchoCoated = spec.IsEchoCoated,
                IsHeroProp = spec.IsHeroProp,
            };
        }
        HasWildLifeCrystalTemplate = false;
        if (hasCrystal && crystalBase > 0 && crystalBase < table.Length)
        {
            WildLifeCrystalVisual.EnsureMaterials();
            var crystalTemplate = new MeshTemplate(crystalMesh!);
            table[crystalBase] = new PropTemplate
            {
                Lod0 = crystalTemplate,
                Lod1 = crystalTemplate,
                IsEchoCoated = false,
                IsHeroProp = true,
                IsWildLifeCrystal = true,
            };
            if (crystalCoated > 0 && crystalCoated < table.Length)
            {
                table[crystalCoated] = new PropTemplate
                {
                    Lod0 = crystalTemplate,
                    Lod1 = crystalTemplate,
                    IsEchoCoated = true,
                    IsHeroProp = true,
                    IsWildLifeCrystal = true,
                };
            }
            HasWildLifeCrystalTemplate = true;
        }
        _templatesByModel = table;
    }

    private void ConnectTerrainSignals()
    {
        var terrain = MainScene?.Terrain ?? GetParent() as VoxelTerrain;
        if (terrain == null || !GodotObject.IsInstanceValid(terrain)) return;
        _connectedTerrain = terrain;
        _onBlockLoadedCallable = Callable.From<Vector3I>(OnBlockLoaded);
        _onBlockUnloadedCallable = Callable.From<Vector3I>(OnBlockUnloaded);
        if (!terrain.IsConnected("block_loaded", _onBlockLoadedCallable))
            terrain.Connect("block_loaded", _onBlockLoadedCallable);
        if (!terrain.IsConnected("block_unloaded", _onBlockUnloadedCallable))
            terrain.Connect("block_unloaded", _onBlockUnloadedCallable);
    }

    private void DisconnectTerrainSignals()
    {
        if (_connectedTerrain == null || !GodotObject.IsInstanceValid(_connectedTerrain)) return;
        if (_onBlockLoadedCallable.Target != null &&
            _connectedTerrain.IsConnected("block_loaded", _onBlockLoadedCallable))
            _connectedTerrain.Disconnect("block_loaded", _onBlockLoadedCallable);
        if (_onBlockUnloadedCallable.Target != null &&
            _connectedTerrain.IsConnected("block_unloaded", _onBlockUnloadedCallable))
            _connectedTerrain.Disconnect("block_unloaded", _onBlockUnloadedCallable);
        _connectedTerrain = null;
    }

    private void OnBlockLoaded(Vector3I blockCoord)
    {
        _loadedBlocks.Add(blockCoord);
        if (_lastCamChunk.X == int.MinValue || ChebyshevDistance(blockCoord, _lastCamChunk) <= RenderRadiusChunks)
            EnqueueScan(blockCoord);
    }

    private void OnBlockUnloaded(Vector3I blockCoord)
    {
        _loadedBlocks.Remove(blockCoord);
        _pendingSet.Remove(blockCoord);
        if (_chunks.Remove(blockCoord, out var chunk))
            FreeChunkMeshes(chunk);
    }

    private void EnqueueScan(Vector3I blockCoord)
    {
        if (_pendingSet.Add(blockCoord))
            _pendingScan.Enqueue(blockCoord);
    }

    private Vector3I? ResolveReferenceChunk(VoxelTerrain terrain)
    {
        Vector3? refPos = GetViewport()?.GetCamera3D()?.GlobalPosition ?? MainScene?.Player?.GlobalPosition;
        if (refPos == null) return null;
        var voxel = (Vector3I)terrain.ToLocal(refPos.Value).Floor();
        return ChunkOf(voxel);
    }

    private void SeedAlreadyLoadedChunks(VoxelTerrain terrain, Vector3I center)
    {
        for (int dy = -3; dy <= 3; dy++)
            for (int dz = -RenderRadiusChunks; dz <= RenderRadiusChunks; dz++)
                for (int dx = -RenderRadiusChunks; dx <= RenderRadiusChunks; dx++)
                {
                    var coord = center + new Vector3I(dx, dy, dz);
                    if (_loadedBlocks.Contains(coord)) continue;
                    if (terrain.HasDataBlock(coord))
                    {
                        _loadedBlocks.Add(coord);
                        EnqueueScan(coord);
                    }
                }
    }

    public override void _Process(double delta)
    {
        if (_templatesByModel.Length == 0 || _scanBuffer == null) return;
        if (HasWildLifeCrystalTemplate)
            WildLifeCrystalVisual.SyncMaterials();
        var terrain = _connectedTerrain ?? MainScene?.Terrain ?? GetParent() as VoxelTerrain;
        if (terrain == null || !GodotObject.IsInstanceValid(terrain)) return;

        var camChunkOpt = ResolveReferenceChunk(terrain);
        if (camChunkOpt is { } camChunk)
        {
            if (!_initialScanDone)
            {
                _initialScanDone = true;
                _lastCamChunk = camChunk;
                SeedAlreadyLoadedChunks(terrain, camChunk);
            }
            else
            {
                _cameraCullTimer += delta;
                if (camChunk != _lastCamChunk && _cameraCullTimer >= CameraCullIntervalSeconds)
                {
                    _cameraCullTimer = 0.0;
                    _lastCamChunk = camChunk;
                    UpdateDistanceCulling(camChunk);
                }
            }
        }

        _watchTimer += delta;
        bool shouldWatch = camChunkOpt.HasValue && _watchTimer >= WatchIntervalSeconds;
        if (_pendingScan.Count == 0 && !shouldWatch) return;

        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        tool.Channel = VoxelBuffer.ChannelId.ChannelType;

        // 1. Drain newly loaded chunks within render distance.
        int budget = ScansPerFrame;
        while (budget > 0 && _pendingScan.Count > 0)
        {
            var coord = _pendingScan.Dequeue();
            if (!_pendingSet.Remove(coord)) continue;
            if (!_loadedBlocks.Contains(coord) && !terrain.HasDataBlock(coord)) continue;
            if (_lastCamChunk.X != int.MinValue && ChebyshevDistance(coord, _lastCamChunk) > RenderRadiusChunks)
                continue;
            budget--;
            SyncChunk(tool, coord);
        }

        // 2. Lightweight nearby edit watcher: throttled (~16 Hz) checks of the active camera's
        // chunk plus 3 rotating neighbors so mining/placing/herb growth updates stay snappy
        // without allocating VoxelTool on idle frames.
        if (shouldWatch && camChunkOpt is { } watchCenter)
        {
            _watchTimer = 0.0;
            if (terrain.HasDataBlock(watchCenter))
            {
                _loadedBlocks.Add(watchCenter);
                SyncChunk(tool, watchCenter);
            }
            for (int k = 0; k < 3; k++)
            {
                var offset = WatchOffsets[_watchIndex];
                _watchIndex = (_watchIndex + 1) % WatchOffsets.Length;
                var target = watchCenter + offset;
                if (terrain.HasDataBlock(target))
                {
                    _loadedBlocks.Add(target);
                    SyncChunk(tool, target);
                }
            }
        }
    }

    private double _watchTimer;
    private const double WatchIntervalSeconds = 0.06;

    private void UpdateDistanceCulling(Vector3I camChunk)
    {
        _unloadScratch.Clear();
        foreach (var (coord, chunk) in _chunks)
        {
            if (ChebyshevDistance(coord, camChunk) > UnloadRadiusChunks)
                _unloadScratch.Add(coord);
        }
        for (int i = 0; i < _unloadScratch.Count; i++)
        {
            var coord = _unloadScratch[i];
            if (_chunks.Remove(coord, out var chunk))
                FreeChunkMeshes(chunk);
        }

        foreach (var coord in _loadedBlocks)
        {
            if (!_chunks.ContainsKey(coord) && ChebyshevDistance(coord, camChunk) <= RenderRadiusChunks)
                EnqueueScan(coord);
        }
    }

    /// <summary>Immediately refresh all prop chunks overlapping a voxel AABB.</summary>
    public void RefreshAreaNow(Vector3I minVoxel, Vector3I maxVoxel)
    {
        var terrain = _connectedTerrain ?? MainScene?.Terrain ?? GetParent() as VoxelTerrain;
        if (terrain == null || !GodotObject.IsInstanceValid(terrain) || _scanBuffer == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        tool.Channel = VoxelBuffer.ChannelId.ChannelType;

        var minChunk = ChunkOf(minVoxel);
        var maxChunk = ChunkOf(maxVoxel);
        for (int cz = minChunk.Z; cz <= maxChunk.Z; cz++)
            for (int cy = minChunk.Y; cy <= maxChunk.Y; cy++)
                for (int cx = minChunk.X; cx <= maxChunk.X; cx++)
                {
                    var coord = new Vector3I(cx, cy, cz);
                    if (terrain.HasDataBlock(coord))
                    {
                        _loadedBlocks.Add(coord);
                        SyncChunk(tool, coord);
                    }
                }
    }

    /// <summary>Test helper: inspect the registered LOD0 3D volumetric mesh for a prop name.</summary>
    public Mesh? GetLod0MeshForTest(string resourceName) =>
        BlockPalette.PropLodByName.TryGetValue(resourceName, out var spec) ? spec.Lod0Mesh : null;

    /// <summary>Test helper: inspect the registered LOD1 cutout mesh for a prop name.</summary>
    public Mesh? GetLod1MeshForTest(string resourceName) =>
        BlockPalette.PropLodByName.TryGetValue(resourceName, out var spec) ? spec.Lod1Mesh : null;

    /// <summary>Test helper: inspect the registered LOD0 material for a prop name.</summary>
    public ShaderMaterial? GetLod0MaterialForTest(string resourceName) =>
        BlockPalette.PropLodByName.TryGetValue(resourceName, out var spec) ? spec.Lod0Material : null;

    /// <summary>Test helper: baked 3D mesh for the natural LifeCrystalBlock prop.</summary>
    public Mesh? WildLifeCrystalLod0MeshForTest => WildLifeCrystalVisual.Lod0Mesh;

    /// <summary>Test helper: non-swaying base crystal prop material.</summary>
    public ShaderMaterial? WildLifeCrystalMaterialForTest => WildLifeCrystalVisual.Material;

    /// <summary>Test helper: non-swaying echo-coated crystal prop material.</summary>
    public ShaderMaterial? CoatedWildLifeCrystalMaterialForTest => WildLifeCrystalVisual.CoatedMaterial;

    /// <summary>Test helper: find a live chunk mesh slot by node name prefix (null when absent).</summary>
    public MeshInstance3D? FindChunkMeshForTest(string prefix)
    {
        foreach (Node child in GetChildren())
        {
            if (child is MeshInstance3D mesh && mesh.Name.ToString().StartsWith(prefix, StringComparison.Ordinal))
                return mesh;
        }
        return null;
    }

    private bool ReadChunkVoxels(VoxelTool tool, Vector3I coord)
    {
        var origin = coord * ChunkSize;
        tool.Copy(origin, _scanBuffer!, 1, withMetadata: false);

        const VoxelBuffer.ChannelId channelId = VoxelBuffer.ChannelId.ChannelType;
        if (_scanBuffer!.IsUniform((int)channelId))
        {
            ulong single = _scanBuffer.GetVoxel(0, 0, 0, (uint)channelId);
            if (single == 0 || single >= (ulong)_templatesByModel.Length || _templatesByModel[single] == null)
                return false;
        }

        var depth = _scanBuffer.GetChannelDepth((uint)channelId);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            byte[] raw = _scanBuffer.GetChannelAsByteArray(channelId);
            if (raw.Length >= ChunkTotal * 2)
            {
                MemoryMarshal.Cast<byte, ushort>(raw.AsSpan(0, ChunkTotal * 2)).CopyTo(_voxelScratch);
                return true;
            }
        }
        else if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            byte[] raw = _scanBuffer.GetChannelAsByteArray(channelId);
            if (raw.Length >= ChunkTotal)
            {
                for (int i = 0; i < ChunkTotal; i++) _voxelScratch[i] = raw[i];
                return true;
            }
        }

        uint channel = (uint)channelId;
        for (int z = 0; z < ChunkSize; z++)
            for (int x = 0; x < ChunkSize; x++)
            {
                int colBase = ChunkSize * (x + ChunkSize * z);
                for (int y = 0; y < ChunkSize; y++)
                    _voxelScratch[colBase + y] = (ushort)_scanBuffer.GetVoxel(x, y, z, channel);
            }
        return true;
    }

    private void SyncChunk(VoxelTool tool, Vector3I coord)
    {
        if (!ReadChunkVoxels(tool, coord))
        {
            if (_chunks.TryGetValue(coord, out var existingEmpty))
            {
                if (existingEmpty.PropHash != 0)
                {
                    FreeChunkMeshes(existingEmpty);
                    existingEmpty.PropHash = 0;
                }
            }
            return;
        }

        // Fast O(4096) scan & FNV-1a hash of all LOD-managed prop voxels in this chunk.
        ulong hash = 0;
        int propCount = 0;
        var table = _templatesByModel;
        int tableLen = table.Length;
        for (int i = 0; i < ChunkTotal; i++)
        {
            ushort model = _voxelScratch[i];
            if (model == 0 || model >= tableLen || table[model] == null) continue;
            if (propCount == 0) hash = 14695981039346656037UL;
            propCount++;
            hash ^= (uint)i | ((ulong)model << 16);
            hash *= 1099511628211UL;
        }

        if (propCount == 0)
        {
            if (_chunks.TryGetValue(coord, out var existing) && existing.PropHash != 0)
            {
                FreeChunkMeshes(existing);
                existing.PropHash = 0;
            }
            return;
        }

        if (!_chunks.TryGetValue(coord, out var chunk))
        {
            chunk = new PropChunk(coord);
            _chunks[coord] = chunk;
        }
        else if (chunk.PropHash == hash)
        {
            return; // Unchanged; zero mesh rebuild work.
        }

        chunk.PropHash = hash;
        RebuildChunkMeshes(chunk);
    }

    private void RebuildChunkMeshes(PropChunk chunk)
    {
        _lod0Builder.Clear();
        _lod1Builder.Clear();
        _heroBuilder.Clear();
        _coatedLod0Builder.Clear();
        _coatedLod1Builder.Clear();
        _wildLifeCrystalBuilder.Clear();
        _coatedWildLifeCrystalBuilder.Clear();

        var table = _templatesByModel;
        int tableLen = table.Length;
        // VoxelBuffer memory order is ZXY: index = y + ChunkSize * (x + ChunkSize * z).
        for (int z = 0; z < ChunkSize; z++)
        {
            for (int x = 0; x < ChunkSize; x++)
            {
                int colBase = ChunkSize * (x + ChunkSize * z);
                for (int y = 0; y < ChunkSize; y++)
                {
                    ushort model = _voxelScratch[colBase + y];
                    if (model == 0 || model >= tableLen) continue;
                    var tpl = table[model];
                    if (tpl == null) continue;

                    if (tpl.IsWildLifeCrystal)
                    {
                        if (tpl.IsEchoCoated)
                            _coatedWildLifeCrystalBuilder.Append(tpl.Lod0, x, y, z);
                        else
                            _wildLifeCrystalBuilder.Append(tpl.Lod0, x, y, z);
                    }
                    else if (tpl.IsEchoCoated)
                    {
                        _coatedLod0Builder.Append(tpl.Lod0, x, y, z);
                        _coatedLod1Builder.Append(tpl.Lod1, x, y, z);
                    }
                    else if (tpl.IsHeroProp)
                    {
                        _heroBuilder.Append(tpl.Lod0, x, y, z);
                    }
                    else
                    {
                        _lod0Builder.Append(tpl.Lod0, x, y, z);
                        _lod1Builder.Append(tpl.Lod1, x, y, z);
                    }
                }
            }
        }

        Vector3 localOrigin = (Vector3)(chunk.Coord * ChunkSize);
        ApplyMeshSlot(ref chunk.Lod0Mesh, _lod0Builder, BlockPalette.PropLod0Material, localOrigin,
            $"PropLod0_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: 0f, beginMargin: 0f, end: Lod0EndDistance, endMargin: Lod0TransitionMargin);
        ApplyMeshSlot(ref chunk.Lod1Mesh, _lod1Builder, BlockPalette.PropLod1Material, localOrigin,
            $"PropLod1_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: Lod0EndDistance, beginMargin: Lod0TransitionMargin, end: Lod1EndDistance, endMargin: Lod1EndMargin);
        ApplyMeshSlot(ref chunk.HeroLod0Mesh, _heroBuilder, BlockPalette.PropLod0Material, localOrigin,
            $"PropHero_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: 0f, beginMargin: 0f, end: HeroLod0EndDistance, endMargin: Lod1EndMargin);
        ApplyMeshSlot(ref chunk.CoatedLod0Mesh, _coatedLod0Builder, BlockPalette.CoatedPropLod0Material, localOrigin,
            $"PropCoatedLod0_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: 0f, beginMargin: 0f, end: Lod0EndDistance, endMargin: Lod0TransitionMargin);
        ApplyMeshSlot(ref chunk.CoatedLod1Mesh, _coatedLod1Builder, BlockPalette.CoatedPropLod1Material, localOrigin,
            $"PropCoatedLod1_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: Lod0EndDistance, beginMargin: Lod0TransitionMargin, end: Lod1EndDistance, endMargin: Lod1EndMargin);
        ApplyMeshSlot(ref chunk.WildLifeCrystalLod0Mesh, _wildLifeCrystalBuilder, WildLifeCrystalVisual.Material, localOrigin,
            $"PropWildLifeCrystal_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: 0f, beginMargin: 0f, end: Lod1EndDistance, endMargin: Lod1EndMargin);
        ApplyMeshSlot(ref chunk.CoatedWildLifeCrystalLod0Mesh, _coatedWildLifeCrystalBuilder, WildLifeCrystalVisual.CoatedMaterial, localOrigin,
            $"PropCoatedWildLifeCrystal_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
            begin: 0f, beginMargin: 0f, end: Lod1EndDistance, endMargin: Lod1EndMargin);
    }

    private void ApplyMeshSlot(ref MeshInstance3D? slot, MeshBuilder builder, Material? material,
        Vector3 localOrigin, string nodeName, float begin, float beginMargin, float end, float endMargin)
    {
        if (!builder.HasGeometry || material == null)
        {
            if (slot != null)
            {
                if (GodotObject.IsInstanceValid(slot)) slot.QueueFree();
                slot = null;
            }
            return;
        }
        if (slot == null || !GodotObject.IsInstanceValid(slot))
        {
            slot = new MeshInstance3D
            {
                Name = nodeName,
                Position = localOrigin,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeBegin = begin,
                VisibilityRangeBeginMargin = beginMargin,
                VisibilityRangeEnd = end,
                VisibilityRangeEndMargin = endMargin,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
            };
            AddChild(slot);
        }
        slot.Mesh = builder.Build();
    }

    private static void FreeChunkMeshes(PropChunk chunk)
    {
        FreeSlot(ref chunk.Lod0Mesh);
        FreeSlot(ref chunk.Lod1Mesh);
        FreeSlot(ref chunk.HeroLod0Mesh);
        FreeSlot(ref chunk.CoatedLod0Mesh);
        FreeSlot(ref chunk.CoatedLod1Mesh);
        FreeSlot(ref chunk.WildLifeCrystalLod0Mesh);
        FreeSlot(ref chunk.CoatedWildLifeCrystalLod0Mesh);
    }

    private static void FreeSlot(ref MeshInstance3D? slot)
    {
        if (slot != null)
        {
            if (GodotObject.IsInstanceValid(slot)) slot.QueueFree();
            slot = null;
        }
    }
}
