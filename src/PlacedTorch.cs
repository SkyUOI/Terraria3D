using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// 3D mapping of vanilla Tile 4 (Torch) attachment modes (WorldGen.CheckTorch):
/// - Floor: stands upright on top of a solid full block or platform (vanilla frameX 0 / 66).
/// - SideWall: mounts onto an adjacent solid block or tree trunk on +/-X or +/-Z and tilts
///   outward away from the wall (3D generalization of vanilla frameX 22/44 and 88/110).
/// - BackWall: mounts upright near a placed WallSystem background wall when no floor or side
///   block anchors the cell (vanilla tile.wall &gt; 0 fallback).
/// </summary>
public enum TorchMountMode
{
    Floor = 0,
    SideWall = 1,
    BackWall = 2,
}

/// <summary>
/// A placed 3D Terraria Torch backed by the sculpted dual-state voxel ArrayMesh resources
/// under <c>src/items/models/*Torch.res</c> (2-surface lit mesh with shaft + emissive Flame,
/// plus watertight unlit <c>off_mesh</c> shaft).
/// Supports all 24 vanilla 1.4.6.2 TorchID styles, lit/unlit toggling (Wiring and Torch God),
/// animated Demon/Rainbow/Shimmer dynamic colors, flame flicker and rising ember dust,
/// 3D floor/side-wall/back-wall mounting with support-loss re-anchoring or drop, and
/// vanilla water/lava survival rules (only Cursed/Ichor/Coral survive underwater).
/// </summary>
public partial class PlacedTorch : Node3D
{
    private const float DefaultVoxelScale = Constants.BlockSize / 16f;
    private const float WallTiltRadians = 26f * Mathf.Pi / 180f;
    private const float BackWallTiltRadians = 8f * Mathf.Pi / 180f;
    private const int EmberPoolSize = 3;
    private const float EmberCullDistanceSq = 20f * 20f;
    private const string TorchShaderPath = "res://src/torch_voxel.gdshader";

    private static readonly Vector3I[] HorizontalNormals =
        [Vector3I.Right, Vector3I.Left, Vector3I.Back, Vector3I.Forward];

    private static BoxMesh? _sharedEmberMesh;
    private static Shader? _sharedTorchShader;

    /// <summary>Vanilla TorchID style index (0..23).</summary>
    [Export]
    public int TorchStyle { get; set; }

    /// <summary>
    /// Outward normal from the supporting surface: (0,1,0) for floor, (+/-1,0,0) or (0,0,+/-1)
    /// for side/back walls. Set to (0,0,0) to auto-detect from terrain on _Ready.
    /// </summary>
    [Export]
    public Vector3I MountNormal { get; set; } = Vector3I.Zero;

    public TorchMountMode MountMode { get; private set; } = TorchMountMode.Floor;
    public bool IsNetworkProxy { get; set; }
    public bool IsLit { get; private set; } = true;
    public bool IsWaterSafe => TorchGodCatalog.IsWaterTorch(TorchStyle);
    public bool IsSubmerged { get; private set; }
    public bool Has3DModel { get; private set; }
    public bool HasOffMesh { get; private set; }
    public bool HasValidSupport => _hadValidSupport;
    public int LitSurfaceCount => _litMesh?.GetSurfaceCount() ?? 0;
    public int DynamicLitCountForTest => _dynamicLitCount;
    public string ActiveMeshResourceName => _modelMesh?.Mesh?.ResourceName ?? string.Empty;

    public Color LightColor => TorchGodCatalog.StyleDynamicLightColor(TorchStyle, _animTime);
    public Color EffectiveLightColor => IsLit ? LightColor : Colors.Black;
    public string IconItemId => TorchGodCatalog.StyleItemId(TorchStyle);

    public Vector3I VoxelPos
    {
        get
        {
            var main = GetParent() as Main;
            if (main?.Terrain != null)
            {
                Vector3 local = main.Terrain.ToLocal(Position + Vector3.Up * 0.05f);
                return new Vector3I(
                    Mathf.FloorToInt(local.X),
                    Mathf.FloorToInt(local.Y),
                    Mathf.FloorToInt(local.Z));
            }
            return FluidSystem.WorldToCell(Position + Vector3.Up * 0.05f);
        }
    }

    private Node3D? _pivot;
    private MeshInstance3D? _modelMesh;
    private ArrayMesh? _litMesh;
    private ArrayMesh? _offMesh;
    private int _shaftSurfaceIndex;
    private int _flameSurfaceIndex = -1;
    private ShaderMaterial? _shaftLitMaterial;
    private ShaderMaterial? _shaftUnlitMaterial;
    private ShaderMaterial? _flameMaterial;
    private Vector3 _flameAnchorLocal = new(0f, 13.5f, 0f);
    private float _voxelScale = DefaultVoxelScale;
    private float _flameBaseY = 10f;

    private struct EmberParticle
    {
        public MeshInstance3D Mesh;
        public StandardMaterial3D Material;
        public Vector3 Velocity;
        public float Age;
        public float Life;
        public bool Active;
    }

    private EmberParticle[]? _embers;
    private float _emberSpawnTimer;
    private double _animTime;
    private float _phaseSeed;
    private bool _hadValidSupport;
    private bool _startedDry = true;
    private bool _countedDynamic;
    private Vector3I _preferredMountNormal = Vector3I.Zero;
    private bool _awaitingTerrainLoad;
    private int _lastChunkLoadCount = -1;
    private float _terrainLoadCheckTimer;
    private int _lastEditCount = -1;
    private int _lastWallCount = -1;
    private int _lastFluidTick = -1;
    private int _lastFluidVolumeCount = -1;
    private int _lastLightingRebuild = -1;
    private float _liquidCheckTimer;

    private static long _revision;
    private static int _dynamicLitCount;

    /// <summary>Monotonic change counter used by LightingSystem to avoid scanning the whole
    /// placed_torch group every lighting check frame.</summary>
    public static long Revision => _revision;

    /// <summary>Number of currently lit torches whose TorchID color animates (Demon/Rainbow/Shimmer).</summary>
    public static int DynamicLitCount => _dynamicLitCount;

    private static void MarkChanged() => _revision++;

    public override void _Ready()
    {
        base._Ready();
        _phaseSeed = Mathf.PosMod(
            Position.X * 13.7f + Position.Y * 7.3f + Position.Z * 19.1f,
            Mathf.Tau);
        _animTime = Time.GetTicksMsec() / 1000.0;

        _pivot = new Node3D { Name = "TorchPivot" };
        AddChild(_pivot);

        _modelMesh = new MeshInstance3D
        {
            Name = "TorchModel",
            Scale = Vector3.One * _voxelScale,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _pivot.AddChild(_modelMesh);

        InitializeSupportAndLiquidFromWorld();
        LoadStyleModel();
        ApplyMountTransform();
        ApplyLitVisual();
        UpdateDynamicCounter();
        if (GetParent() is Main torchMain)
            torchMain.SpatialIndex.RegisterTorch(this);
        SnapshotWorldCounters();
        MarkChanged();
    }

    public override void _ExitTree()
    {
        if (GetParent() is Main torchMain)
            torchMain.SpatialIndex.UnregisterTorch(this);
        if (_countedDynamic)
        {
            _dynamicLitCount = Math.Max(0, _dynamicLitCount - 1);
            _countedDynamic = false;
        }
        base._ExitTree();
        MarkChanged();
    }

    private const float AnimationCullDistanceSq = 48f * 48f;

    public override void _Process(double delta)
    {
        if (IsQueuedForDeletion()) return;
        float dt = (float)delta;

        if (IsLit)
        {
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null && cam.GlobalPosition.DistanceSquaredTo(GlobalPosition) > AnimationCullDistanceSq)
            {
                if (_embers != null) HideEmbers();
                return;
            }
            _animTime = Time.GetTicksMsec() / 1000.0;
            UpdateLitAnimation(dt);
        }
        else
        {
            var lighting = (GetParent() as Main)?.Lighting;
            if (lighting != null && lighting.RebuildCount != _lastLightingRebuild)
            {
                _lastLightingRebuild = lighting.RebuildCount;
                UpdateUnlitShaftLighting();
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsQueuedForDeletion()) return;
        var main = GetParent() as Main;
        if (main == null) return;

        if (_awaitingTerrainLoad)
        {
            _terrainLoadCheckTimer += (float)delta;
            int chunkLoads = main.TerrainChunkLoadCount;
            if (chunkLoads != _lastChunkLoadCount || _terrainLoadCheckTimer >= 0.25f)
            {
                _lastChunkLoadCount = chunkLoads;
                _terrainLoadCheckTimer = 0f;
                Vector3I cell = VoxelPos;
                if (IsSupportNeighborhoodLoaded(main, cell))
                {
                    _awaitingTerrainLoad = false;
                    if (main.GetVoxelModel(cell) == 0 &&
                        TryResolveSupport(main, cell, _preferredMountNormal, out var resolvedNormal, out var resolvedMode))
                    {
                        _hadValidSupport = true;
                        if (MountNormal != resolvedNormal || MountMode != resolvedMode)
                        {
                            MountNormal = resolvedNormal;
                            MountMode = resolvedMode;
                            ApplyMountTransform();
                            MarkChanged();
                        }
                    }
                }
            }
        }

        int editCount = main.Persistence?.RecordedEditCount ?? 0;
        int wallCount = main.Walls?.WallCount ?? 0;
        if (editCount != _lastEditCount || wallCount != _lastWallCount)
        {
            _lastEditCount = editCount;
            _lastWallCount = wallCount;
            if (_hadValidSupport)
            {
                if (!CheckSupport(enforceBreak: true))
                    return;
            }
            else if (IsSupportNeighborhoodLoaded(main, VoxelPos) &&
                main.GetVoxelModel(VoxelPos) == 0 &&
                TryResolveSupport(main, VoxelPos, _preferredMountNormal, out var resolvedNormal, out var resolvedMode))
            {
                _hadValidSupport = true;
                MountNormal = resolvedNormal;
                MountMode = resolvedMode;
                ApplyMountTransform();
                MarkChanged();
            }
        }

        _liquidCheckTimer += (float)delta;
        var fluids = main.FluidSystem;
        if (fluids != null)
        {
            int simTick = fluids.SimulationTickCount;
            int volCount = fluids.Volumes.Count;
            float periodicInterval = fluids.SimulationCellCount == 0 ? 1.0f : 0.25f;
            if (simTick != _lastFluidTick || volCount != _lastFluidVolumeCount || _liquidCheckTimer >= periodicInterval)
            {
                _lastFluidTick = simTick;
                _lastFluidVolumeCount = volCount;
                _liquidCheckTimer = 0f;
                CheckLiquid(enforceBreak: _startedDry);
            }
        }
    }

    /// <summary>Extinguish or relight this torch (vanilla Wiring.ToggleTorch / Torch God frameX += 66).</summary>
    public void SetLit(bool lit)
    {
        if (IsLit != lit)
        {
            IsLit = lit;
            MarkChanged();
        }
        ApplyLitVisual();
        UpdateDynamicCounter();
    }

    /// <summary>Toggle lit/unlit state (vanilla Wiring.ToggleTorch) and return the new lit state.</summary>
    public bool ToggleLit()
    {
        SetLit(!IsLit);
        return IsLit;
    }

    public void SetTorchStyle(int style)
    {
        int clamped = Math.Clamp(style, 0, TorchGodCatalog.TorchStyleCount - 1);
        if (TorchStyle != clamped)
        {
            TorchStyle = clamped;
            MarkChanged();
        }
        LoadStyleModel();
        ApplyLitVisual();
        UpdateDynamicCounter();
    }

    /// <summary>Update attachment normal and mount mode explicitly (e.g. when placing onto a wall face).</summary>
    public void SetMount(Vector3I normal, TorchMountMode mode)
    {
        _preferredMountNormal = normal;
        MountNormal = normal;
        MountMode = mode;
        ApplyMountTransform();
    }

    /// <summary>
    /// Re-verify terrain/wall support (vanilla WorldGen.CheckTorch). Re-anchors to another
    /// adjacent solid/wall support if available; if none remain and <paramref name="enforceBreak"/>
    /// is true, breaks and drops the matching torch item.
    /// </summary>
    public bool CheckSupport(bool enforceBreak = false)
    {
        var main = GetParent() as Main;
        if (main?.Terrain == null) return true;
        Vector3I cell = VoxelPos;
        if (!IsSupportNeighborhoodLoaded(main, cell)) return true;

        // If a solid block replaced our own cell, pop immediately.
        if (Blocks.IsFullSolidModel(main.GetVoxelModel(cell)))
        {
            if (enforceBreak) BreakAndDrop(main);
            return false;
        }

        if (HasCurrentMountSupport(main, cell))
        {
            _hadValidSupport = true;
            return true;
        }

        if (TryResolveSupport(main, cell, Vector3I.Zero, out var nextNormal, out var nextMode))
        {
            _hadValidSupport = true;
            if (MountNormal != nextNormal || MountMode != nextMode)
            {
                MountNormal = nextNormal;
                MountMode = nextMode;
                ApplyMountTransform();
            }
            return true;
        }

        if (enforceBreak && _hadValidSupport)
            BreakAndDrop(main);
        return false;
    }

    /// <summary>
    /// Check liquid immersion at this torch's cell (vanilla TileObjectData.CheckWaterDeath / CheckLavaDeath):
    /// Cursed (8), Ichor (11), and Coral (17) torches stay lit underwater; all other 21 styles
    /// pop off and drop as items when touched by liquid.
    /// </summary>
    public bool CheckLiquid(bool enforceBreak = true)
    {
        var main = GetParent() as Main;
        var fluids = main?.FluidSystem;
        if (fluids == null)
        {
            IsSubmerged = false;
            return true;
        }
        FluidType fluid = fluids.GetFluidAt(GlobalPosition + Vector3.Up * 0.22f);
        if (fluid == FluidType.None)
        {
            IsSubmerged = false;
            _startedDry = true;
            return true;
        }
        if (IsWaterSafe)
        {
            IsSubmerged = true;
            return true;
        }
        IsSubmerged = true;
        if (enforceBreak && main?.Network?.IsClient != true)
            BreakAndDrop(main, playSplash: true);
        return false;
    }

    /// <summary>Break this torch, drop its matching item, notify MP peers if hosting, and free the node.</summary>
    public bool BreakAndDrop(Main? main = null, bool playSplash = false)
    {
        if (IsQueuedForDeletion()) return false;
        main ??= GetParent() as Main;
        if (main?.Network is { SessionActive: true, IsClient: true }) return false;
        Vector3I cell = VoxelPos;
        IsLit = false;
        UpdateDynamicCounter();
        if (playSplash)
            SoundManager.PlaySplash();
        else
            SoundManager.PlayLegacyNamedCue("Dig_0");
        if (!IsNetworkProxy)
            main?.SpawnManager?.SpawnDroppedItem(IconItemId, 1, GlobalPosition + Vector3.Up * 0.25f);
        main?.Network?.NotifyHostTorchRemoved(cell);
        MarkChanged();
        main?.Lighting?.MarkDirty();
        QueueFree();
        return true;
    }

    // ── Static placement / support queries ────────────────────────────

    public static Vector3 CellWorldPosition(Main main, Vector3I cell) =>
        main.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0f, 0.5f));

    public static PlacedTorch? FindAtCell(Main? main, Vector3I cell)
    {
        var tree = main?.GetTree();
        if (main == null || tree == null) return null;
        foreach (Node node in tree.GetNodesInGroup("placed_torch"))
        {
            if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch) &&
                !torch.IsQueuedForDeletion() && torch.GetParent() == main &&
                torch.VoxelPos == cell)
                return torch;
        }
        return null;
    }

    public static bool CanPlaceAt(
        Main? main,
        Vector3I cell,
        int style,
        Vector3I preferredNormal,
        out Vector3I resolvedNormal,
        out TorchMountMode resolvedMode)
    {
        resolvedNormal = Vector3I.Up;
        resolvedMode = TorchMountMode.Floor;
        if (main?.Terrain == null || style < 0 || style >= TorchGodCatalog.TorchStyleCount)
            return false;
        if (main.GetVoxelModel(cell) != 0)
            return false;
        if (FindAtCell(main, cell) != null)
            return false;

        Vector3 probeWorld = CellWorldPosition(main, cell) + Vector3.Up * 0.22f;
        FluidType fluid = main.FluidSystem?.GetFluidAt(probeWorld) ?? FluidType.None;
        if (fluid != FluidType.None && !TorchGodCatalog.IsWaterTorch(style))
            return false;

        return TryResolveSupport(main, cell, preferredNormal, out resolvedNormal, out resolvedMode);
    }

    public static bool IsSupportNeighborhoodLoaded(Main? main, Vector3I cell)
    {
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        return tool != null && tool.IsAreaEditable(new Aabb(
            new Vector3(cell.X - 1, cell.Y - 1, cell.Z - 1),
            new Vector3(3f, 2f, 3f)));
    }

    public static bool TryResolveSupport(
        Main main,
        Vector3I cell,
        Vector3I preferredNormal,
        out Vector3I resolvedNormal,
        out TorchMountMode resolvedMode)
    {
        resolvedNormal = Vector3I.Up;
        resolvedMode = TorchMountMode.Floor;
        if (main.Terrain == null) return false;
        return TryResolveSupportCore(main.GetVoxelModel, main, cell, preferredNormal, out resolvedNormal, out resolvedMode);
    }

    /// <summary>
    /// Resolve torch support using live terrain when the 3x2x3 neighborhood is loaded, or a
    /// local Generator buffer during world load / outer-region streaming so structure torches
    /// validate and mount accurately before chunks stream in (matching PlacedPot.PotSiteClear).
    /// </summary>
    public static bool TryResolveGeneratedSupport(
        Main main,
        Vector3I cell,
        Vector3I preferredNormal,
        out Vector3I resolvedNormal,
        out TorchMountMode resolvedMode)
    {
        resolvedNormal = Vector3I.Up;
        resolvedMode = TorchMountMode.Floor;
        if (main.Terrain == null) return false;
        if (IsSupportNeighborhoodLoaded(main, cell))
        {
            if (main.GetVoxelModel(cell) != 0) return false;
            return TryResolveSupport(main, cell, preferredNormal, out resolvedNormal, out resolvedMode);
        }

        Vector3I origin = new(cell.X - 1, cell.Y - 1, cell.Z - 1);
        using var generator = new Generator();
        using var buffer = new VoxelBuffer();
        buffer.Create(3, 2, 3);
        generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int SampleModel(Vector3I pos)
        {
            Vector3I local = pos - origin;
            if ((uint)local.X >= 3u || (uint)local.Y >= 2u || (uint)local.Z >= 3u)
                return 0;
            return (int)buffer.GetVoxel(local.X, local.Y, local.Z, channel);
        }
        if (SampleModel(cell) != 0) return false;
        return TryResolveSupportCore(SampleModel, main, cell, preferredNormal, out resolvedNormal, out resolvedMode);
    }

    /// <summary>Diagnostic helper for GDScript tests verifying that this torch's cell is air
    /// and its current MountMode + MountNormal are backed by generated terrain or a WallSystem wall.</summary>
    public bool IsCurrentMountValidInGeneratedTerrainForTest()
    {
        var main = GetParent() as Main;
        if (main?.Terrain == null) return false;
        Vector3I cell = VoxelPos;
        bool loaded = IsSupportNeighborhoodLoaded(main, cell);
        Vector3I origin = new(cell.X - 1, cell.Y - 1, cell.Z - 1);
        using var localGenerator = loaded ? null : new Generator();
        using var localBuffer = localGenerator != null ? new VoxelBuffer() : null;
        if (localBuffer != null && localGenerator != null)
        {
            localBuffer.Create(3, 2, 3);
            localGenerator.InitTerrain(localBuffer, origin, 0);
        }
        int SampleModel(Vector3I pos)
        {
            if (localBuffer == null) return main.GetVoxelModel(pos);
            Vector3I local = pos - origin;
            if ((uint)local.X >= 3u || (uint)local.Y >= 2u || (uint)local.Z >= 3u)
                return 0;
            return (int)localBuffer.GetVoxel(local.X, local.Y, local.Z, (uint)VoxelBuffer.ChannelId.ChannelType);
        }

        if (SampleModel(cell) != 0) return false;
        return MountMode switch
        {
            TorchMountMode.Floor => IsFloorSupportModel(SampleModel(cell + Vector3I.Down)),
            TorchMountMode.SideWall => IsHorizontalCardinal(MountNormal) && IsSideSupportModel(SampleModel(cell - MountNormal)),
            TorchMountMode.BackWall => IsHorizontalCardinal(MountNormal) &&
                main.Walls?.HasWall(cell - MountNormal, MountNormal) == true,
            _ => false,
        };
    }

    private static bool TryResolveSupportCore(
        Func<Vector3I, int> modelAt,
        Main main,
        Vector3I cell,
        Vector3I preferredNormal,
        out Vector3I resolvedNormal,
        out TorchMountMode resolvedMode)
    {
        resolvedNormal = Vector3I.Up;
        resolvedMode = TorchMountMode.Floor;

        // Honor explicit cardinal side-wall aim first when the player targets a wall face.
        if (IsHorizontalCardinal(preferredNormal) && IsSideSupportModel(modelAt(cell - preferredNormal)))
        {
            resolvedNormal = preferredNormal;
            resolvedMode = TorchMountMode.SideWall;
            return true;
        }
        if (preferredNormal == Vector3I.Up && IsFloorSupportModel(modelAt(cell + Vector3I.Down)))
        {
            resolvedNormal = Vector3I.Up;
            resolvedMode = TorchMountMode.Floor;
            return true;
        }

        // Vanilla WorldGen.CheckTorch priority: floor -> side wall -> background wall.
        if (IsFloorSupportModel(modelAt(cell + Vector3I.Down)))
        {
            resolvedNormal = Vector3I.Up;
            resolvedMode = TorchMountMode.Floor;
            return true;
        }
        foreach (var dir in HorizontalNormals)
        {
            if (IsSideSupportModel(modelAt(cell - dir)))
            {
                resolvedNormal = dir;
                resolvedMode = TorchMountMode.SideWall;
                return true;
            }
        }
        if (TryFindBackWallNormal(main, cell, preferredNormal, out var wallNormal))
        {
            resolvedNormal = wallNormal;
            resolvedMode = TorchMountMode.BackWall;
            return true;
        }
        return false;
    }

    // ── Private helpers ───────────────────────────────────────────────

    private static bool IsHorizontalCardinal(Vector3I n) =>
        n.Y == 0 && Math.Abs(n.X) + Math.Abs(n.Z) == 1;

    private static bool IsFloorSupportModel(int model) =>
        model > 0 && (Blocks.IsFullSolidModel(model) || Blocks.IsPlatformModel(model));

    private static bool IsSideSupportModel(int model)
    {
        if (model <= 0) return false;
        if (Blocks.IsFullSolidModel(model)) return true;
        return Blocks.IsTreeTrunk(Blocks.Id(model));
    }

    private static bool IsFloorSupport(Main main, Vector3I belowCell) =>
        IsFloorSupportModel(main.GetVoxelModel(belowCell));

    private static bool IsSideSupport(Main main, Vector3I sideCell) =>
        IsSideSupportModel(main.GetVoxelModel(sideCell));

    private static bool TryFindBackWallNormal(Main main, Vector3I cell, Vector3I preferredNormal, out Vector3I wallNormal)
    {
        wallNormal = Vector3I.Back;
        var walls = main.Walls;
        if (walls == null) return false;
        if (IsHorizontalCardinal(preferredNormal) && walls.HasWall(cell - preferredNormal, preferredNormal))
        {
            wallNormal = preferredNormal;
            return true;
        }
        foreach (var dir in HorizontalNormals)
        {
            if (walls.HasWall(cell - dir, dir))
            {
                wallNormal = dir;
                return true;
            }
        }
        return false;
    }

    private bool HasCurrentMountSupport(Main main, Vector3I cell) => MountMode switch
    {
        TorchMountMode.Floor => IsFloorSupport(main, cell + Vector3I.Down),
        TorchMountMode.SideWall => IsHorizontalCardinal(MountNormal) && IsSideSupport(main, cell - MountNormal),
        TorchMountMode.BackWall => IsHorizontalCardinal(MountNormal) &&
            main.Walls?.HasWall(cell - MountNormal, MountNormal) == true,
        _ => false,
    };

    private void InitializeSupportAndLiquidFromWorld()
    {
        _preferredMountNormal = MountNormal;
        var main = GetParent() as Main;
        if (main?.Terrain == null)
        {
            if (IsHorizontalCardinal(MountNormal))
                MountMode = TorchMountMode.SideWall;
            else
            {
                MountNormal = Vector3I.Up;
                MountMode = TorchMountMode.Floor;
            }
            return;
        }

        Vector3I cell = VoxelPos;
        if (IsSupportNeighborhoodLoaded(main, cell))
        {
            _awaitingTerrainLoad = false;
            bool cellEmpty = main.GetVoxelModel(cell) == 0;
            if (cellEmpty && TryResolveSupport(main, cell, MountNormal, out var resolvedNormal, out var resolvedMode))
            {
                _hadValidSupport = true;
                MountNormal = resolvedNormal;
                MountMode = resolvedMode;
            }
            else if (IsHorizontalCardinal(MountNormal))
            {
                MountMode = TorchMountMode.SideWall;
            }
            else
            {
                MountNormal = Vector3I.Up;
                MountMode = TorchMountMode.Floor;
            }
        }
        else
        {
            // Keep _preferredMountNormal untouched so we re-resolve once the chunk streams in.
            _awaitingTerrainLoad = true;
            if (IsHorizontalCardinal(MountNormal))
            {
                MountMode = main.Walls?.HasWall(cell - MountNormal, MountNormal) == true
                    ? TorchMountMode.BackWall
                    : TorchMountMode.SideWall;
            }
            else if (MountNormal == Vector3I.Up)
            {
                MountMode = TorchMountMode.Floor;
            }
            else if (TryFindBackWallNormal(main, cell, Vector3I.Zero, out var wallNormal))
            {
                MountNormal = wallNormal;
                MountMode = TorchMountMode.BackWall;
            }
            else
            {
                MountNormal = Vector3I.Up;
                MountMode = TorchMountMode.Floor;
            }
        }

        FluidType initialFluid = main.FluidSystem?.GetFluidAt(GlobalPosition + Vector3.Up * 0.22f) ?? FluidType.None;
        _startedDry = initialFluid == FluidType.None;
        IsSubmerged = initialFluid != FluidType.None;
    }

    private void SnapshotWorldCounters()
    {
        var main = GetParent() as Main;
        if (main == null) return;
        _lastChunkLoadCount = main.TerrainChunkLoadCount;
        _lastEditCount = main.Persistence?.RecordedEditCount ?? 0;
        _lastWallCount = main.Walls?.WallCount ?? 0;
        _lastFluidTick = main.FluidSystem?.SimulationTickCount ?? -1;
        _lastFluidVolumeCount = main.FluidSystem?.Volumes.Count ?? -1;
        _lastLightingRebuild = main.Lighting?.RebuildCount ?? -1;
    }

    internal static Shader? LoadTorchShader()
    {
        _sharedTorchShader ??= ResourceLoader.Exists(TorchShaderPath)
            ? GD.Load<Shader>(TorchShaderPath)
            : null;
        return _sharedTorchShader;
    }

    private static Shader? TorchShader() => LoadTorchShader();

    private static ShaderMaterial CreateVoxelMaterial(Vector3 tint, float shadeStrength, float emissiveBoost)
    {
        var mat = new ShaderMaterial { Shader = TorchShader() };
        mat.SetShaderParameter("light_tint", tint);
        mat.SetShaderParameter("shade_strength", shadeStrength);
        mat.SetShaderParameter("emissive_boost", emissiveBoost);
        return mat;
    }

    private static readonly Dictionary<int, ShaderMaterial> SharedShaftLitByStyle = new();

    private static ShaderMaterial SharedShaftLitMaterial(int style, Vector3 tint)
    {
        if (SharedShaftLitByStyle.TryGetValue(style, out var cached))
            return cached;
        var mat = CreateVoxelMaterial(tint, shadeStrength: 0.28f, emissiveBoost: 0.0f);
        SharedShaftLitByStyle[style] = mat;
        return mat;
    }

    private void LoadStyleModel()
    {
        if (_modelMesh == null) return;
        _litMesh = DropVisual.ModelFor(IconItemId) ?? DropVisual.ModelFor("Torch");
        Has3DModel = _litMesh != null;
        _offMesh = _litMesh != null && _litMesh.HasMeta("off_mesh")
            ? _litMesh.GetMeta("off_mesh").As<ArrayMesh>()
            : null;
        HasOffMesh = _offMesh != null;
        _flameAnchorLocal = _litMesh != null && _litMesh.HasMeta("light_anchor")
            ? _litMesh.GetMeta("light_anchor").AsVector3()
            : new Vector3(0f, 13.5f, 0f);
        _voxelScale = _litMesh != null && _litMesh.HasMeta("voxel_scale")
            ? (float)_litMesh.GetMeta("voxel_scale").AsDouble()
            : DefaultVoxelScale;
        _flameBaseY = _litMesh != null && _litMesh.HasMeta("flame_base_y")
            ? (float)_litMesh.GetMeta("flame_base_y").AsDouble()
            : 10f;
        _modelMesh.Scale = Vector3.One * _voxelScale;

        _shaftSurfaceIndex = 0;
        _flameSurfaceIndex = -1;
        _shaftLitMaterial = null;
        _shaftUnlitMaterial = null;
        _flameMaterial = null;

        if (_litMesh == null) return;

        int surfaceCount = _litMesh.GetSurfaceCount();
        for (int i = 0; i < surfaceCount; i++)
        {
            var mat = _litMesh.SurfaceGetMaterial(i) as StandardMaterial3D;
            bool isFlame = mat != null && (mat.ResourceName == "Flame" || mat.EmissionEnabled);
            if (isFlame && _flameSurfaceIndex < 0)
                _flameSurfaceIndex = i;
            else if (!isFlame)
                _shaftSurfaceIndex = i;
        }

        if (TorchShader() == null) return;

        Color baseLight = TorchGodCatalog.StyleLightColor(TorchStyle);
        Vector3 warmShaftTint = new(
            Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.R, 0.72f, 1.15f), 0.30f),
            Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.G, 0.72f, 1.15f), 0.30f),
            Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.B, 0.72f, 1.15f), 0.30f));
        _shaftLitMaterial = TorchGodCatalog.IsDynamicColorStyle(TorchStyle)
            ? CreateVoxelMaterial(warmShaftTint, shadeStrength: 0.28f, emissiveBoost: 0.0f)
            : SharedShaftLitMaterial(TorchStyle, warmShaftTint);
        _shaftUnlitMaterial = CreateVoxelMaterial(new Vector3(0.45f, 0.47f, 0.54f), shadeStrength: 0.32f, emissiveBoost: 0.0f);

        if (_flameSurfaceIndex >= 0)
        {
            _flameMaterial = CreateVoxelMaterial(Vector3.One * 1.10f, shadeStrength: 0.14f, emissiveBoost: 0.12f);
            _flameMaterial.SetShaderParameter("is_flame", 1.0f);
            _flameMaterial.SetShaderParameter("flame_base_y", _flameBaseY);
            _flameMaterial.SetShaderParameter("phase_seed", _phaseSeed);
        }
    }

    private void ApplyMountTransform()
    {
        if (_pivot == null) return;
        switch (MountMode)
        {
            case TorchMountMode.SideWall when IsHorizontalCardinal(MountNormal):
                {
                    _pivot.Position = new Vector3(
                        -MountNormal.X * (Constants.BlockSize * 0.45f),
                        Constants.BlockSize * 0.22f,
                        -MountNormal.Z * (Constants.BlockSize * 0.45f));
                    float yaw = Mathf.Atan2(MountNormal.X, MountNormal.Z);
                    _pivot.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, WallTiltRadians);
                    break;
                }
            case TorchMountMode.BackWall when IsHorizontalCardinal(MountNormal):
                {
                    _pivot.Position = new Vector3(
                        -MountNormal.X * (Constants.BlockSize * 0.38f),
                        Constants.BlockSize * 0.14f,
                        -MountNormal.Z * (Constants.BlockSize * 0.38f));
                    float yaw = Mathf.Atan2(MountNormal.X, MountNormal.Z);
                    _pivot.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, BackWallTiltRadians);
                    break;
                }
            default:
                _pivot.Position = Vector3.Zero;
                _pivot.Basis = Basis.Identity;
                break;
        }
    }

    private void ApplyLitVisual()
    {
        if (_modelMesh == null) return;
        ClearSurfaceOverrides();

        if (_litMesh == null)
        {
            _modelMesh.Visible = false;
            HideEmbers();
            return;
        }

        _modelMesh.Visible = true;
        if (IsLit)
        {
            _modelMesh.Mesh = _litMesh;
            if (_shaftLitMaterial != null && _shaftSurfaceIndex >= 0 && _shaftSurfaceIndex < _litMesh.GetSurfaceCount())
                _modelMesh.SetSurfaceOverrideMaterial(_shaftSurfaceIndex, _shaftLitMaterial);
            if (_flameMaterial != null && _flameSurfaceIndex >= 0 && _flameSurfaceIndex < _litMesh.GetSurfaceCount())
                _modelMesh.SetSurfaceOverrideMaterial(_flameSurfaceIndex, _flameMaterial);
            UpdateFlameTint(_animTime);
        }
        else if (_offMesh != null)
        {
            _modelMesh.Mesh = _offMesh;
            if (_shaftUnlitMaterial != null && _offMesh.GetSurfaceCount() > 0)
                _modelMesh.SetSurfaceOverrideMaterial(0, _shaftUnlitMaterial);
            UpdateUnlitShaftLighting();
            HideEmbers();
        }
        else
        {
            _modelMesh.Mesh = _litMesh;
            if (_shaftUnlitMaterial != null)
                _modelMesh.MaterialOverride = _shaftUnlitMaterial;
            UpdateUnlitShaftLighting();
            HideEmbers();
        }
    }

    private void ClearSurfaceOverrides()
    {
        if (_modelMesh == null) return;
        _modelMesh.MaterialOverride = null;
        int slots = _modelMesh.GetSurfaceOverrideMaterialCount();
        for (int i = 0; i < slots; i++)
            _modelMesh.SetSurfaceOverrideMaterial(i, null);
    }

    private void UpdateUnlitShaftLighting()
    {
        if (_shaftUnlitMaterial == null) return;
        // Sample surrounding voxel RGB light + sunlight so extinguished torches respond naturally
        // to nearby lit torches and daylight while keeping a crisp readable silhouette in darkness.
        Vector3 tint = new(0.38f, 0.40f, 0.46f);
        var main = GetParent() as Main;
        var lighting = main?.Lighting;
        if (lighting != null && lighting.HasLightVolume)
        {
            Vector3I cell = VoxelPos;
            Color local = lighting.GetLocalLightAtCell(cell);
            float sunExp = lighting.GetSunlightAtCell(cell);
            float sunStrength = main?.DayCycleNode != null && main.DayCycleNode.IsNight ? 0.24f : 0.78f;
            float r = Mathf.Max(0.32f, Mathf.Min(0.84f, Mathf.Max(local.R * 0.78f, sunExp * sunStrength)));
            float g = Mathf.Max(0.34f, Mathf.Min(0.84f, Mathf.Max(local.G * 0.78f, sunExp * sunStrength)));
            float b = Mathf.Max(0.40f, Mathf.Min(0.88f, Mathf.Max(local.B * 0.78f, sunExp * (sunStrength + 0.04f))));
            tint = new Vector3(r, g, b);
        }
        _shaftUnlitMaterial.SetShaderParameter("light_tint", tint);
    }

    private void UpdateDynamicCounter()
    {
        bool shouldCount = IsInsideTree() && !IsQueuedForDeletion() && IsLit &&
            TorchGodCatalog.IsDynamicColorStyle(TorchStyle);
        if (shouldCount == _countedDynamic) return;
        if (shouldCount)
        {
            _dynamicLitCount++;
            _countedDynamic = true;
        }
        else
        {
            _dynamicLitCount = Math.Max(0, _dynamicLitCount - 1);
            _countedDynamic = false;
        }
    }

    private void UpdateLitAnimation(float dt)
    {
        UpdateFlameTint(_animTime);
        UpdateEmbers(dt);
    }

    private void UpdateFlameTint(double timeSeconds)
    {
        if (_flameMaterial == null) return;
        float t = (float)timeSeconds + _phaseSeed;
        // Subtle Terraria candle/torch flicker (7-pass Flame_0 warmth pulse).
        float flicker = 1.04f + 0.07f * Mathf.Sin(t * 14.5f) + 0.04f * Mathf.Sin(t * 23.2f);
        Color dynamicLight = TorchGodCatalog.StyleDynamicLightColor(TorchStyle, timeSeconds);

        if (TorchStyle == TorchGodCatalog.StyleRainbow)
        {
            // RainbowTorch flame voxels are white so direct RGB modulation yields crisp disco cycling.
            Vector3 tint = new(
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dynamicLight.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dynamicLight.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dynamicLight.B, 0f, 1f)) * flicker);
            _flameMaterial.SetShaderParameter("light_tint", tint);
            _flameMaterial.SetShaderParameter("emissive_boost", 0.14f);
            _shaftLitMaterial?.SetShaderParameter("light_tint", new Vector3(
                Mathf.Lerp(0.84f, tint.X, 0.25f),
                Mathf.Lerp(0.84f, tint.Y, 0.25f),
                Mathf.Lerp(0.84f, tint.Z, 0.25f)));
        }
        else if (TorchStyle is TorchGodCatalog.StyleDemon or TorchGodCatalog.StyleShimmer)
        {
            Vector3 tint = new(
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dynamicLight.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dynamicLight.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dynamicLight.B, 0f, 1f)) * flicker);
            _flameMaterial.SetShaderParameter("light_tint", tint);
            _flameMaterial.SetShaderParameter("emissive_boost", 0.14f);
            _shaftLitMaterial?.SetShaderParameter("light_tint", new Vector3(
                Mathf.Lerp(0.86f, tint.X, 0.22f),
                Mathf.Lerp(0.86f, tint.Y, 0.22f),
                Mathf.Lerp(0.86f, tint.Z, 0.22f)));
        }
        else
        {
            _flameMaterial.SetShaderParameter("light_tint", Vector3.One * flicker);
            _flameMaterial.SetShaderParameter("emissive_boost", 0.12f * flicker);
        }
    }

    private void EnsureEmbers()
    {
        if (_embers != null || _pivot == null) return;
        _sharedEmberMesh ??= new BoxMesh { Size = Vector3.One * 0.032f };
        _embers = new EmberParticle[EmberPoolSize];
        for (int i = 0; i < EmberPoolSize; i++)
        {
            var mat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = TorchGodCatalog.StyleFlameColor(TorchStyle),
                EmissionEnabled = true,
                Emission = TorchGodCatalog.StyleFlameColor(TorchStyle),
                EmissionEnergyMultiplier = 1.2f,
            };
            var mesh = new MeshInstance3D
            {
                Name = $"TorchEmber_{i}",
                Mesh = _sharedEmberMesh,
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            _pivot.AddChild(mesh);
            _embers[i] = new EmberParticle { Mesh = mesh, Material = mat };
        }
    }

    private void HideEmbers()
    {
        if (_embers == null) return;
        for (int i = 0; i < _embers.Length; i++)
        {
            _embers[i].Active = false;
            if (GodotObject.IsInstanceValid(_embers[i].Mesh))
                _embers[i].Mesh.Visible = false;
        }
    }

    private void UpdateEmbers(float dt)
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam != null && cam.GlobalPosition.DistanceSquaredTo(GlobalPosition) > EmberCullDistanceSq)
        {
            if (_embers != null) HideEmbers();
            return;
        }

        EnsureEmbers();
        if (_embers == null) return;

        // Vanilla TileDrawing.cs:6319 spawns dust at ~1/40 per 60Hz tick (~1.5/s).
        _emberSpawnTimer -= dt;
        if (_emberSpawnTimer <= 0f)
        {
            _emberSpawnTimer = 0.38f + (float)GD.RandRange(0.0, 0.42);
            for (int i = 0; i < _embers.Length; i++)
            {
                if (_embers[i].Active) continue;
                ref var e = ref _embers[i];
                e.Active = true;
                e.Age = 0f;
                e.Life = (float)GD.RandRange(0.45, 0.85);
                Vector3 origin = _flameAnchorLocal * _voxelScale;
                e.Mesh.Position = origin + new Vector3(
                    (float)GD.RandRange(-0.045, 0.045),
                    (float)GD.RandRange(-0.02, 0.04),
                    (float)GD.RandRange(-0.045, 0.045));
                e.Velocity = new Vector3(
                    (float)GD.RandRange(-0.08, 0.08),
                    IsSubmerged ? (float)GD.RandRange(0.18, 0.34) : (float)GD.RandRange(0.28, 0.52),
                    (float)GD.RandRange(-0.08, 0.08));
                Color c = TorchGodCatalog.StyleDynamicFlameColor(TorchStyle, _animTime);
                e.Material.AlbedoColor = c;
                e.Material.Emission = c;
                e.Mesh.Scale = Vector3.One;
                e.Mesh.Visible = true;
                break;
            }
        }

        for (int i = 0; i < _embers.Length; i++)
        {
            if (!_embers[i].Active) continue;
            ref var e = ref _embers[i];
            e.Age += dt;
            if (e.Age >= e.Life)
            {
                e.Active = false;
                e.Mesh.Visible = false;
                continue;
            }
            float progress = e.Age / e.Life;
            e.Mesh.Position += e.Velocity * dt;
            float scale = Mathf.Max(0.05f, 1f - progress * 0.88f);
            e.Mesh.Scale = Vector3.One * scale;
            Color c = e.Material.AlbedoColor;
            c.A = Mathf.Clamp(1f - progress * progress, 0f, 1f);
            e.Material.AlbedoColor = c;
        }
    }
}
