using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Voxel RGB lighting based on Terraria 1.4.6.2 <c>LightingEngine</c>/<c>TileLightScanner</c>:
/// sunlight exposure and colored torch/lava light propagate through a local 3D grid using the
/// vanilla air/solid decay (0.91 / 0.56) with per-channel maximum combining, then upload as a
/// 3D texture (RGB local light, A sunlight) sampled by block_atlas.gdshader.
/// </summary>
public partial class LightingSystem : Node
{
    public const int GridX = 64;
    public const int GridY = 48;
    public const int GridZ = 64;
    private const int CellCount = GridX * GridY * GridZ;

    // Terraria/Graphics/Light/LightingEngine.cs: LightDecayThroughAir/Solid.
    public const float AirDecay = 0.91f;
    public const float SolidDecay = 0.56f;
    private const float MinLight = 0.004f;
    private const float LightEpsilon = 0.002f;

    // Terraria/ID/TorchID.cs: TorchColor(TorchID.Torch) and TileLightScanner lava color.
    public static readonly Color TorchLightColor = new(1f, 0.95f, 0.8f);
    public static readonly Color LavaLightColor = new(0.55f, 0.33f, 0.11f);
    public static readonly Color ShimmerLightColor = new(0.72f, 0.40f, 0.95f);
    // Calibrated to vanilla Underground.png: deep dark crevices outside torchlight falloff.
    public static readonly Color AmbientLightColor = new(0.018f, 0.020f, 0.028f);
    private const float SunGain = 0.98f;
    private const int BiomeTintGrid = 64;
    private const int BiomeTintCellScale = 2;

    public Main MainScene { get; set; } = null!;

    public int RebuildCount { get; private set; }
    public double LastRebuildMs { get; private set; }
    public bool HasLightVolume => _texture != null;
    public Vector3I LightOrigin => _origin;
    /// <summary>Vanilla LightingEngine blackout decay scale (0.85 while player.blackout).</summary>
    public bool BlackoutApplied => _blackoutActive;
    public float LightDecayScale => _blackoutActive ? 0.85f : 1f;
    private bool _blackoutActive;

    private DirectionalLight3D? _sun;
    private VoxelBuffer _buffer = new();
    private bool _bufferSized;
    private ushort[] _models = new ushort[CellCount];
    private byte[] _opaque = new byte[CellCount];
    private readonly byte[] _opaqueLookup = new byte[512];
    private readonly float[] _lr = new float[CellCount];
    private readonly float[] _lg = new float[CellCount];
    private readonly float[] _lb = new float[CellCount];
    private readonly float[] _sunExposure = new float[CellCount];
    private readonly byte[] _sliceBytes = new byte[GridX * GridY * 4];
    private readonly Godot.Collections.Array<Image> _images = new();
    private ImageTexture3D? _texture;
    private readonly byte[] _biomeTintBytes = new byte[BiomeTintGrid * BiomeTintGrid * 4];
    private Image? _biomeTintImage;
    private ImageTexture? _biomeTintTexture;

    private Vector3I _origin;
    private Vector3I _centerCell;
    private bool _hasBuilt;
    private bool _dirty = true;
    private double _timer;
    private int _lastEditCount = -1;
    private int _lastFluidTick = -1;
    private int _lastFluidCells = -1;
    private int _lastFluidMixes = -1;
    private int _lastHeldTorchStyle = -1;
    private bool _lastHeldTorchLit;
    private int _lastDynamicTorchBucket = -1;
    private long _lastTorchRevision = -1;
    private long _lastGlowstickLightSignature;
    private readonly Dictionary<long, int> _surfaceCache = new();
    private readonly LightBucketQueue _sunQueue = new();
    private readonly LightBucketQueue _localQueue = new();

    /// <summary>Performance telemetry for the last lighting check/rebuild (benchmark diagnostics).</summary>
    public double LastNeedsRebuildMs { get; private set; }
    public int NeedsRebuildChecks { get; private set; }
    public double LastSeedSunlightMs { get; private set; }
    public double LastPropagateSunlightMs { get; private set; }
    public double LastSeedLocalLightsMs { get; private set; }
    public double LastPropagateLocalLightsMs { get; private set; }
    public double LastUploadMs { get; private set; }

    private static int Index(int x, int y, int z) => (z * GridX + x) * GridY + y;

    /// <summary>Reusable quantized max-priority bucket queue for the 0..1 light range.
    /// Avoids O(log n) generic PriorityQueue operations for ~100k-cell light propagation while
    /// preserving exact relaxation values (bucket resolution only affects processing order).</summary>
    private sealed class LightBucketQueue
    {
        private const int BucketCount = 2048;
        private readonly struct Entry
        {
            public readonly int Index;
            public readonly float Priority;
            public Entry(int index, float priority) { Index = index; Priority = priority; }
        }

        private readonly List<Entry>[] _buckets = CreateBuckets();
        private int _top;

        private static List<Entry>[] CreateBuckets()
        {
            var buckets = new List<Entry>[BucketCount];
            for (int i = 0; i < BucketCount; i++) buckets[i] = new List<Entry>();
            return buckets;
        }

        public void Clear()
        {
            for (int i = 0; i < BucketCount; i++)
                if (_buckets[i].Count > 0) _buckets[i].Clear();
            _top = 0;
        }

        public void Enqueue(int index, float priority)
        {
            int bucket = (int)MathF.Ceiling(priority * (BucketCount - 1));
            if (bucket < 1) bucket = 1;
            else if (bucket >= BucketCount) bucket = BucketCount - 1;
            _buckets[bucket].Add(new Entry(index, priority));
            if (bucket > _top) _top = bucket;
        }

        public bool TryDequeue(out int index, out float priority)
        {
            while (_top > 0)
            {
                var bucket = _buckets[_top];
                if (bucket.Count > 0)
                {
                    int last = bucket.Count - 1;
                    var entry = bucket[last];
                    bucket.RemoveAt(last);
                    index = entry.Index;
                    priority = entry.Priority;
                    return true;
                }
                _top--;
            }
            index = 0;
            priority = 0f;
            return false;
        }
    }

    public override void _Ready()
    {
        base._Ready();
        _sun = MainScene?.GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");
        for (int i = 0; i < GridZ; i++)
            _images.Add(Image.CreateEmpty(GridX, GridY, false, Image.Format.Rgba8));
        _opaqueLookup[0] = 0;
        for (int i = 1; i < _opaqueLookup.Length; i++) _opaqueLookup[i] = 2;
        UpdateSkyUniforms();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        UpdateSkyUniforms();
        if (MainScene?.Terrain == null || MainScene.Player == null) return;
        _timer += delta;
        if (!_hasBuilt)
        {
            if (_timer >= 0.3) RebuildNow();
            return;
        }
        if (_timer < 0.12) return;
        var checkWatch = System.Diagnostics.Stopwatch.StartNew();
        bool needsRebuild = NeedsRebuild();
        checkWatch.Stop();
        LastNeedsRebuildMs = checkWatch.Elapsed.TotalMilliseconds;
        NeedsRebuildChecks++;
        if (!needsRebuild) return;
        RebuildNow();
    }

    /// <summary>Force a reusable surface-height lookup from the cached terrain column table.</summary>
    public int GetCachedSurfaceHeight(int worldX, int worldZ)
    {
        long key = ((long)(uint)worldX << 32) | (uint)worldZ;
        if (_surfaceCache.TryGetValue(key, out int cached)) return cached;
        if (_surfaceCache.Count >= 16384) _surfaceCache.Clear();
        int height = BiomeDetector.GetPlayableSurfaceHeight(worldX, worldZ);
        _surfaceCache[key] = height;
        return height;
    }

    /// <summary>Cheap O(1) lighting invalidation probe used by benchmark/regression tests.</summary>
    public bool CheckNeedsRebuildForTest()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool result = NeedsRebuild();
        sw.Stop();
        LastNeedsRebuildMs = sw.Elapsed.TotalMilliseconds;
        NeedsRebuildChecks++;
        return result;
    }

    public override void _ExitTree()
    {
        _sunQueue.Clear();
        _localQueue.Clear();
        _surfaceCache.Clear();
        _images.Clear();
        _texture = null;
        _biomeTintImage = null;
        _biomeTintTexture = null;
        base._ExitTree();
    }

    private void UpdateSkyUniforms()
    {
        Color sunColor = new(1f, 0.96f, 0.88f);
        Vector3 sunDirection = new(0f, -1f, 0f);
        if (_sun != null)
        {
            var c = _sun.LightColor;
            float energy = Mathf.Min(1.05f, Mathf.Max(0f, _sun.LightEnergy) * SunGain);
            sunColor = new Color(c.R * energy, c.G * energy, c.B * energy, 1f);
            sunDirection = -_sun.GlobalBasis.Z.Normalized();
        }
        BlockPalette.SetSkyLight(sunColor, AmbientLightColor, sunDirection);
    }

    public void MarkDirty() => _dirty = true;

    private bool IsBlackoutActive()
    {
        var main = MainScene;
        if (main == null) return false;
        return main.TorchGod?.IsEventActive == true || main.Player?.HasBuff("Blackout") == true;
    }

    private bool NeedsRebuild()
    {
        if (_dirty) return true;
        if (_blackoutActive != IsBlackoutActive()) return true;
        var terrain = MainScene.Terrain;
        var player = MainScene.Player;
        var local = terrain.ToLocal(player.GlobalPosition);
        var cell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        if (Math.Abs(cell.X - _centerCell.X) >= 6 || Math.Abs(cell.Y - _centerCell.Y) >= 6 || Math.Abs(cell.Z - _centerCell.Z) >= 6)
            return true;
        if ((MainScene.Persistence?.RecordedEditCount ?? 0) != _lastEditCount) return true;
        var fluids = MainScene.FluidSystem;
        if (fluids != null && (fluids.SimulationTickCount != _lastFluidTick ||
            fluids.SimulationCellCount != _lastFluidCells || fluids.MixEvents != _lastFluidMixes)) return true;
        bool holdingTorch = TorchGodCatalog.TryResolveHeldTorch(MainScene, player, out int heldStyle, out bool heldLit, out _);
        int heldStyleKey = holdingTorch ? heldStyle : -1;
        if (heldStyleKey != _lastHeldTorchStyle || (holdingTorch && heldLit != _lastHeldTorchLit))
            return true;
        if ((holdingTorch && heldLit && TorchGodCatalog.IsDynamicColorStyle(heldStyle)) ||
            PlacedTorch.DynamicLitCount > 0)
        {
            int bucket = (int)(Time.GetTicksMsec() / 350UL);
            if (bucket != _lastDynamicTorchBucket) return true;
        }
        if (PlacedTorch.Revision != _lastTorchRevision) return true;
        return ComputeGlowstickLightSignature() != _lastGlowstickLightSignature;
    }

    /// <summary>Force an immediate synchronous light grid rebuild (used by gameplay edits and tests).</summary>
    public void RebuildNow()
    {
        if (MainScene?.Terrain == null || MainScene.Player == null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _blackoutActive = IsBlackoutActive();

        var local = MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition);
        _centerCell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        _origin = new Vector3I(_centerCell.X - GridX / 2, _centerCell.Y - GridY / 2, _centerCell.Z - GridZ / 2);

        LoadVoxels();
        Array.Clear(_lr);
        Array.Clear(_lg);
        Array.Clear(_lb);
        Array.Clear(_sunExposure);

        var stageWatch = System.Diagnostics.Stopwatch.StartNew();
        SeedSunlight();
        LastSeedSunlightMs = stageWatch.Elapsed.TotalMilliseconds;
        stageWatch.Restart();
        PropagateSunlight();
        LastPropagateSunlightMs = stageWatch.Elapsed.TotalMilliseconds;
        stageWatch.Restart();
        SeedLocalLights();
        LastSeedLocalLightsMs = stageWatch.Elapsed.TotalMilliseconds;
        stageWatch.Restart();
        PropagateLocalLights();
        LastPropagateLocalLightsMs = stageWatch.Elapsed.TotalMilliseconds;
        stageWatch.Restart();
        UploadTexture();
        LastUploadMs = stageWatch.Elapsed.TotalMilliseconds;

        _hasBuilt = true;
        _dirty = false;
        _timer = 0;
        RebuildCount++;
        SnapshotSignatures();
        LastRebuildMs = sw.Elapsed.TotalMilliseconds;
    }

    private void SnapshotSignatures()
    {
        _lastEditCount = MainScene.Persistence?.RecordedEditCount ?? 0;
        var fluids = MainScene.FluidSystem;
        if (fluids != null)
        {
            _lastFluidTick = fluids.SimulationTickCount;
            _lastFluidCells = fluids.SimulationCellCount;
            _lastFluidMixes = fluids.MixEvents;
        }
        bool holdingTorch = TorchGodCatalog.TryResolveHeldTorch(MainScene, MainScene.Player, out int heldStyle, out bool heldLit, out _);
        _lastHeldTorchStyle = holdingTorch ? heldStyle : -1;
        _lastHeldTorchLit = holdingTorch && heldLit;
        _lastDynamicTorchBucket = (int)(Time.GetTicksMsec() / 350UL);
        _lastTorchRevision = PlacedTorch.Revision;
        _lastGlowstickLightSignature = ComputeGlowstickLightSignature();
    }

    private long ComputeGlowstickLightSignature()
    {
        unchecked
        {
            long hash = 17;
            var tree = GetTree();
            if (tree == null || MainScene?.Terrain == null) return hash;
            foreach (Node node in tree.GetNodesInGroup("glowstick_projectile"))
            {
                if (node is not GlowstickProjectile stick || !GodotObject.IsInstanceValid(stick) ||
                    stick.IsQueuedForDeletion() || !stick.LightVisible)
                    continue;
                Vector3 local = MainScene.Terrain.ToLocal(stick.GlobalPosition);
                Color color = stick.CurrentLightColor;
                hash = hash * 31 + (long)Math.Round(local.X * 8f);
                hash = hash * 31 + (long)Math.Round(local.Y * 8f);
                hash = hash * 31 + (long)Math.Round(local.Z * 8f);
                hash = hash * 31 + (long)Math.Round(color.R * 255f);
                hash = hash * 31 + (long)Math.Round(color.G * 255f);
                hash = hash * 31 + (long)Math.Round(color.B * 255f);
            }
            Player? player = MainScene.Player;
            if (player != null && player.GlowstickHeldLightVisible)
            {
                Color color = player.GlowstickHeldLightColor;
                hash = hash * 31 + 7;
                hash = hash * 31 + (long)Math.Round(color.R * 255f);
                hash = hash * 31 + (long)Math.Round(color.G * 255f);
                hash = hash * 31 + (long)Math.Round(color.B * 255f);
            }
            return hash;
        }
    }

    private void LoadVoxels()
    {
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        if (!_bufferSized)
        {
            _buffer.Create(GridX, GridY, GridZ);
            _bufferSized = true;
        }
        tool.Copy(_origin, _buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        byte[] raw = _buffer.GetChannelAsByteArray(VoxelBuffer.ChannelId.ChannelType);
        Array.Clear(_models);
        if (_buffer.GetChannelDepth((uint)VoxelBuffer.ChannelId.ChannelType) == VoxelBuffer.Depth.Depth16Bit)
        {
            if (raw.Length >= _models.Length * 2)
                Buffer.BlockCopy(raw, 0, _models, 0, _models.Length * 2);
        }
        else
        {
            int n = Math.Min(raw.Length, _models.Length);
            for (int i = 0; i < n; i++) _models[i] = raw[i];
        }

        for (int i = 0; i < CellCount; i++)
        {
            int model = _models[i];
            byte opaque;
            if (model >= 0 && model < _opaqueLookup.Length)
            {
                opaque = _opaqueLookup[model];
                if (opaque == 2)
                {
                    opaque = (byte)(Blocks.IsSolidModel(model) ? 1 : 0);
                    _opaqueLookup[model] = opaque;
                }
            }
            else
            {
                opaque = (byte)(Blocks.IsSolidModel(model) ? 1 : 0);
            }
            _opaque[i] = opaque;
        }
    }

    private void SeedSunlight()
    {
        int topY = _origin.Y + GridY - 1;
        for (int z = 0; z < GridZ; z++)
        {
            int worldZ = _origin.Z + z;
            for (int x = 0; x < GridX; x++)
            {
                int worldX = _origin.X + x;
                int surface = GetCachedSurfaceHeight(worldX, worldZ);
                if (topY < surface) continue;
                bool openSky = true;
                for (int y = GridY - 1; y >= 0; y--)
                {
                    if (!openSky) break;
                    int idx = Index(x, y, z);
                    if (_opaque[idx] != 0)
                    {
                        openSky = false;
                        break;
                    }
                    if (_sunExposure[idx] < 1f) _sunExposure[idx] = 1f;
                }
            }
        }
    }

    private void PropagateSunlight()
    {
        _sunQueue.Clear();
        const int ZStride = GridX * GridY;
        // Seed only open-sky boundary cells that can actually improve a darker neighbor.
        // The previous sweep enqueued every exposed air cell (~100k), dominating rebuild time.
        for (int z = 0; z < GridZ; z++)
        {
            for (int x = 0; x < GridX; x++)
            {
                for (int y = 0; y < GridY; y++)
                {
                    int idx = Index(x, y, z);
                    float current = _sunExposure[idx];
                    if (current <= MinLight) continue;
                    float decay = (_opaque[idx] != 0 ? SolidDecay : AirDecay) * LightDecayScale;
                    float candidate = current * decay;
                    if (candidate <= MinLight) continue;
                    bool canRelax = x > 0 && candidate > _sunExposure[idx - GridY] + LightEpsilon ||
                        x < GridX - 1 && candidate > _sunExposure[idx + GridY] + LightEpsilon ||
                        y > 0 && candidate > _sunExposure[idx - 1] + LightEpsilon ||
                        y < GridY - 1 && candidate > _sunExposure[idx + 1] + LightEpsilon ||
                        z > 0 && candidate > _sunExposure[idx - ZStride] + LightEpsilon ||
                        z < GridZ - 1 && candidate > _sunExposure[idx + ZStride] + LightEpsilon;
                    if (canRelax) _sunQueue.Enqueue(idx, current);
                }
            }
        }
        while (_sunQueue.TryDequeue(out int idx, out float priority))
        {
            float current = _sunExposure[idx];
            if (current <= MinLight) continue;
            if (priority < current) continue;
            float decay = (_opaque[idx] != 0 ? SolidDecay : AirDecay) * LightDecayScale;
            float candidate = current * decay;
            if (candidate <= MinLight) continue;

            int y = idx % GridY;
            int xz = idx / GridY;
            int x = xz % GridX;
            int z = xz / GridX;
            if (x > 0) RelaxSun(idx - GridY, candidate);
            if (x < GridX - 1) RelaxSun(idx + GridY, candidate);
            if (y > 0) RelaxSun(idx - 1, candidate);
            if (y < GridY - 1) RelaxSun(idx + 1, candidate);
            if (z > 0) RelaxSun(idx - ZStride, candidate);
            if (z < GridZ - 1) RelaxSun(idx + ZStride, candidate);
        }
    }

    private void RelaxSun(int idx, float candidate)
    {
        if (candidate <= _sunExposure[idx] + LightEpsilon) return;
        _sunExposure[idx] = candidate;
        _sunQueue.Enqueue(idx, candidate);
    }

    private void SeedLocalLights()
    {
        var terrain = MainScene.Terrain;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_torch"))
            {
                if (node is not Node3D torch || !GodotObject.IsInstanceValid(torch) || torch.IsQueuedForDeletion()) continue;
                PlacedTorch? placed = torch as PlacedTorch;
                if (placed != null && !placed.IsLit) continue;
                Vector3 local = terrain.ToLocal(torch.GlobalPosition);
                Color lightColor = placed != null ? placed.LightColor : TorchLightColor;
                AddLocalEmitter(new Vector3I(
                    Mathf.FloorToInt(local.X + 0.01f),
                    Mathf.FloorToInt(local.Y + 0.05f),
                    Mathf.FloorToInt(local.Z + 0.01f)), lightColor);
            }
        }

        var player = MainScene.Player;
        if (TorchGodCatalog.TryResolveHeldTorch(MainScene, player, out int heldTorchStyle, out bool heldTorchLit, out _) &&
            heldTorchLit)
        {
            Vector3 local = terrain.ToLocal(player!.GlobalPosition) + new Vector3(0f, 1.0f, 0f);
            Color heldColor = TorchGodCatalog.StyleDynamicLightColor(heldTorchStyle, Time.GetTicksMsec() / 1000.0);
            AddLocalEmitter(
                new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z)),
                heldColor);
        }

        if (tree != null && player != null)
        {
            // Glowstick projectiles and held glowsticks emit vanilla light 1f colored
            // light into the tile light volume (old glowsticks keep lighting until despawn).
            foreach (Node node in tree.GetNodesInGroup("glowstick_projectile"))
            {
                if (node is not GlowstickProjectile stick || !GodotObject.IsInstanceValid(stick) ||
                    stick.IsQueuedForDeletion() || !stick.LightVisible)
                    continue;
                Vector3 stickLocal = terrain.ToLocal(stick.GlobalPosition);
                AddLocalEmitter(
                    new Vector3I(Mathf.FloorToInt(stickLocal.X), Mathf.FloorToInt(stickLocal.Y), Mathf.FloorToInt(stickLocal.Z)),
                    stick.CurrentLightColor);
            }
            if (player.GlowstickHeldLightVisible)
            {
                Vector3 heldLocal = terrain.ToLocal(player.GlobalPosition) + new Vector3(0f, 1.0f, 0f);
                AddLocalEmitter(
                    new Vector3I(Mathf.FloorToInt(heldLocal.X), Mathf.FloorToInt(heldLocal.Y), Mathf.FloorToInt(heldLocal.Z)),
                    player.GlowstickHeldLightColor);
            }
        }

        var fluids = MainScene.FluidSystem;
        if (fluids != null)
        {
            foreach (var (cell, type, _) in fluids.ExportSimulationCells())
                if (type == (int)FluidType.Lava)
                    AddLocalEmitter(cell, LavaLightColor);

            foreach (FluidSystem.FluidVolume volume in fluids.Volumes)
            {
                // Vanilla lava and Shimmer liquids emit local light into the tile light map
                // (Liquid.cs / LightingEngine; Shimmer glows pink-violet in the Aether).
                Color fluidLight;
                if (volume.Type == FluidType.Lava)
                    fluidLight = LavaLightColor;
                else if (volume.Type == FluidType.Shimmer)
                    fluidLight = ShimmerLightColor;
                else
                    continue;
                Vector3 localMin = terrain.ToLocal(volume.Bounds.Position);
                Vector3 localMax = terrain.ToLocal(volume.Bounds.Position + volume.Bounds.Size);
                int minX = Mathf.Max(0, Mathf.FloorToInt(localMin.X) - _origin.X);
                int maxX = Mathf.Min(GridX - 1, Mathf.CeilToInt(localMax.X) - 1 - _origin.X);
                int minY = Mathf.Max(0, Mathf.FloorToInt(localMin.Y) - _origin.Y);
                int maxY = Mathf.Min(GridY - 1, Mathf.CeilToInt(localMax.Y) - 1 - _origin.Y);
                int minZ = Mathf.Max(0, Mathf.FloorToInt(localMin.Z) - _origin.Z);
                int maxZ = Mathf.Min(GridZ - 1, Mathf.CeilToInt(localMax.Z) - 1 - _origin.Z);
                if (minX > maxX || minY > maxY || minZ > maxZ) continue;
                for (int z = minZ; z <= maxZ; z++)
                    for (int y = minY; y <= maxY; y++)
                        for (int x = minX; x <= maxX; x++)
                        {
                            int idx = Index(x, y, z);
                            if (_opaque[idx] == 0)
                                AddLocalEmitter(new Vector3I(_origin.X + x, _origin.Y + y, _origin.Z + z), fluidLight);
                        }
            }
        }

        // Underworld global lava sea (FluidSystem.GetFluidAt: world Y < -85).
        for (int gy = 0; gy < GridY; gy++)
        {
            float worldY = (_origin.Y + gy + 0.5f) * Constants.BlockSize;
            if (worldY >= -85f) continue;
            for (int z = 0; z < GridZ; z++)
                for (int x = 0; x < GridX; x++)
                {
                    if (_opaque[Index(x, gy, z)] == 0)
                        AddLocalEmitter(new Vector3I(_origin.X + x, _origin.Y + gy, _origin.Z + z), LavaLightColor);
                }
        }
    }

    private void AddLocalEmitter(Vector3I localCell, Color color)
    {
        int x = localCell.X - _origin.X;
        int y = localCell.Y - _origin.Y;
        int z = localCell.Z - _origin.Z;
        if (x < 0 || x >= GridX || y < 0 || y >= GridY || z < 0 || z >= GridZ) return;
        int idx = Index(x, y, z);
        bool changed = false;
        if (color.R > _lr[idx]) { _lr[idx] = color.R; changed = true; }
        if (color.G > _lg[idx]) { _lg[idx] = color.G; changed = true; }
        if (color.B > _lb[idx]) { _lb[idx] = color.B; changed = true; }
        _ = changed;
    }

    private void PropagateLocalLights()
    {
        _localQueue.Clear();
        for (int i = 0; i < CellCount; i++)
        {
            float max = Math.Max(_lr[i], Math.Max(_lg[i], _lb[i]));
            if (max > MinLight) _localQueue.Enqueue(i, max);
        }
        const int ZStride = GridX * GridY;
        while (_localQueue.TryDequeue(out int idx, out float priority))
        {
            float cr = _lr[idx], cg = _lg[idx], cb = _lb[idx];
            float currentMax = Math.Max(cr, Math.Max(cg, cb));
            if (currentMax <= MinLight) continue;
            if (priority < currentMax) continue;
            float decay = (_opaque[idx] != 0 ? SolidDecay : AirDecay) * LightDecayScale;
            float nr = cr * decay, ng = cg * decay, nb = cb * decay;
            if (Math.Max(nr, Math.Max(ng, nb)) <= MinLight) continue;

            int y = idx % GridY;
            int xz = idx / GridY;
            int x = xz % GridX;
            int z = xz / GridX;
            if (x > 0) RelaxLocal(idx - GridY, nr, ng, nb);
            if (x < GridX - 1) RelaxLocal(idx + GridY, nr, ng, nb);
            if (y > 0) RelaxLocal(idx - 1, nr, ng, nb);
            if (y < GridY - 1) RelaxLocal(idx + 1, nr, ng, nb);
            if (z > 0) RelaxLocal(idx - ZStride, nr, ng, nb);
            if (z < GridZ - 1) RelaxLocal(idx + ZStride, nr, ng, nb);
        }
    }

    private void RelaxLocal(int idx, float nr, float ng, float nb)
    {
        bool changed = false;
        if (nr > _lr[idx] + (nr > LightEpsilon ? LightEpsilon : 0f))
        {
            _lr[idx] = nr;
            changed = true;
        }
        if (ng > _lg[idx] + (ng > LightEpsilon ? LightEpsilon : 0f))
        {
            _lg[idx] = ng;
            changed = true;
        }
        if (nb > _lb[idx] + (nb > LightEpsilon ? LightEpsilon : 0f))
        {
            _lb[idx] = nb;
            changed = true;
        }
        if (!changed) return;
        float max = Math.Max(_lr[idx], Math.Max(_lg[idx], _lb[idx]));
        _localQueue.Enqueue(idx, max);
    }

    private void UploadTexture()
    {
        for (int z = 0; z < GridZ; z++)
        {
            for (int y = 0; y < GridY; y++)
            {
                for (int x = 0; x < GridX; x++)
                {
                    int idx = Index(x, y, z);
                    int edge = Math.Min(Math.Min(x, GridX - 1 - x), Math.Min(y, GridY - 1 - y));
                    edge = Math.Min(edge, Math.Min(z, GridZ - 1 - z));
                    float fade = Mathf.Clamp(edge / 4f, 0f, 1f);
                    fade = fade * fade * (3f - 2f * fade);
                    int off = (y * GridX + x) * 4;
                    _sliceBytes[off] = (byte)Mathf.Clamp(Mathf.RoundToInt(_lr[idx] * fade * 255f), 0, 255);
                    _sliceBytes[off + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(_lg[idx] * fade * 255f), 0, 255);
                    _sliceBytes[off + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(_lb[idx] * fade * 255f), 0, 255);
                    _sliceBytes[off + 3] = (byte)Mathf.Clamp(Mathf.RoundToInt(_sunExposure[idx] * 255f), 0, 255);
                }
            }
            _images[z].SetData(GridX, GridY, false, Image.Format.Rgba8, _sliceBytes);
        }
        if (_texture == null)
        {
            _texture = new ImageTexture3D();
            _texture.Create(Image.Format.Rgba8, GridX, GridY, GridZ, false, _images);
        }
        else
        {
            _texture.Update(_images);
        }
        int surfaceY = GetCachedSurfaceHeight(_centerCell.X, _centerCell.Z);
        int oceanWaterY = WorldPlan.RemixTerrainActive
            ? WorldPlan.RemixOceanWaterLevelY : WorldPlan.OceanWaterLevelY;
        int oceanFloorY = WorldPlan.RemixTerrainActive
            ? WorldPlan.RemixOceanSeabedFloorY : WorldPlan.OceanSeabedFloorY;
        float farSunMinY = Math.Min(surfaceY, oceanWaterY) - 6f;
        // Keep distant ocean seabed outside the 64x48x64 light volume smoothly lit instead
        // of cutting to pitch black at Z=±32 when standing on the beach or swimming underwater.
        if (Math.Abs(_centerCell.X) >= WorldPlan.OceanStartX - 48)
            farSunMinY = Math.Min(farSunMinY, oceanFloorY - 4f);
        BlockPalette.SetLightVolume(_texture, new Vector3(_origin.X, _origin.Y, _origin.Z), new Vector3(GridX, GridY, GridZ), farSunMinY);
        UploadBiomeTintMap();
    }

    /// <summary>
    /// Upload a lightweight 64x64 world-space biome foliage tint map covering 128x128 voxels
    /// around the player so Leaves canopies reflect authentic vanilla Tree_Tops biome palettes
    /// (violet Corruption, crimson Crimson, bright tropical Palm/Jungle, emerald Forest).
    /// </summary>
    private void UploadBiomeTintMap()
    {
        int span = BiomeTintGrid * BiomeTintCellScale;
        int originX = _centerCell.X - span / 2;
        int originZ = _centerCell.Z - span / 2;
        for (int tz = 0; tz < BiomeTintGrid; tz++)
        {
            int wz = originZ + tz * BiomeTintCellScale + 1;
            for (int tx = 0; tx < BiomeTintGrid; tx++)
            {
                int wx = originX + tx * BiomeTintCellScale + 1;
                byte r = 0, g = 0, b = 0, a = 0;
                if (WorldPlan.IsInOceanBeachStrip(wx, wz))
                {
                    // Sea.png tropical palm frond green
                    r = 124; g = 204; b = 46; a = 220;
                }
                else
                {
                    string biome = BiomeDetector.GetGenerationBiome(wx, wz);
                    switch (biome)
                    {
                        case "Corruption":
                            // Corrupt.png deep violet-indigo Ebonwood foliage
                            r = 114; g = 92; b = 192; a = 255;
                            break;
                        case "Crimson":
                            // Crimson blood-red Shadewood foliage
                            r = 196; g = 58; b = 68; a = 255;
                            break;
                        case "Jungle":
                            // Vibrant warm tropical rainforest canopy
                            r = 98; g = 188; b = 40; a = 195;
                            break;
                        case "Hallow":
                            // Pastel Hallow canopy
                            r = 86; g = 198; b = 222; a = 235;
                            break;
                    }
                }
                int off = (tz * BiomeTintGrid + tx) * 4;
                _biomeTintBytes[off] = r;
                _biomeTintBytes[off + 1] = g;
                _biomeTintBytes[off + 2] = b;
                _biomeTintBytes[off + 3] = a;
            }
        }
        if (_biomeTintImage == null)
        {
            _biomeTintImage = Image.CreateFromData(BiomeTintGrid, BiomeTintGrid, false, Image.Format.Rgba8, _biomeTintBytes);
            _biomeTintTexture = ImageTexture.CreateFromImage(_biomeTintImage);
        }
        else
        {
            _biomeTintImage.SetData(BiomeTintGrid, BiomeTintGrid, false, Image.Format.Rgba8, _biomeTintBytes);
            _biomeTintTexture!.Update(_biomeTintImage);
        }
        BlockPalette.SetBiomeTintMap(_biomeTintTexture!, new Vector2(originX, originZ), new Vector2(span, span));
    }

    private bool TryIndex(Vector3I cell, out int idx)
    {
        idx = 0;
        if (!_hasBuilt) return false;
        int x = cell.X - _origin.X;
        int y = cell.Y - _origin.Y;
        int z = cell.Z - _origin.Z;
        if (x < 0 || x >= GridX || y < 0 || y >= GridY || z < 0 || z >= GridZ) return false;
        idx = Index(x, y, z);
        return true;
    }

    public bool IsCellInsideLightGrid(Vector3I cell) => TryIndex(cell, out _);

    public Color GetLocalLightAtCell(Vector3I cell)
    {
        if (!TryIndex(cell, out int idx)) return Colors.Black;
        return new Color(_lr[idx], _lg[idx], _lb[idx], 1f);
    }

    public float GetSunlightAtCell(Vector3I cell)
    {
        if (!TryIndex(cell, out int idx)) return 0f;
        return _sunExposure[idx];
    }
}
