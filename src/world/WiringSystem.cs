using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>Vanilla wire colors: Red (1), Blue (2), Green (3), Yellow (4) mapped to 0..3.</summary>
public enum WireColor
{
    Red = 0,
    Blue = 1,
    Green = 2,
    Yellow = 3,
}

/// <summary>
/// Terraria Wiring &amp; Mechanisms engine: four independent colored wire grids,
/// actuators, logic gates and lamps (including faulty lamps), bidirectional teleporters,
/// inlet/outlet liquid pumps, timers, pressure plates and wired traps.
/// Pulses propagate as instant 3D voxel BFS per wire color (vanilla Wiring.TripWire/HitWire order).
/// </summary>
public partial class WiringSystem : Node3D
{
    public const int WireRed = 0;
    public const int WireBlue = 1;
    public const int WireGreen = 2;
    public const int WireYellow = 3;

    public sealed class WiredDevice
    {
        internal WiringSystem? Owner;
        public Vector3I VoxelPos;
        public string DeviceType = "";
        public MeshInstance3D? Visual;
        internal MeshInstance3D? GlowMesh;
        internal StandardMaterial3D? GlowMaterial;
        internal MeshInstance3D? MarkerMesh;
        internal StandardMaterial3D? MarkerMaterial;
        /// <summary>Vanilla tile frameX/frameY state (tile 137 traps, 424 wire pipe, 442 pad).</summary>
        public int FrameX { get; internal set; }
        public int FrameY { get; internal set; }

        private bool _state;
        public bool State
        {
            get => _state;
            set
            {
                if (_state == value) return;
                _state = value;
                Owner?.RefreshDeviceVisual(this);
            }
        }

        public bool Disabled { get; internal set; }
        public int PulseCount { get; internal set; }
        public int FireCount { get; internal set; }
        public int LastProjectileDamage { get; internal set; }
        public float LastProjectileSpeed { get; internal set; }
        public Vector3 LastTrapDirection { get; internal set; }
        public int LogicLastOn { get; internal set; }
        public int LogicLastTotal { get; internal set; }
        public int BulbMask { get; internal set; }
        public double CooldownUntilTick { get; internal set; }
        public float TimerRemainingTicks { get; internal set; }
        public bool Pressed { get; internal set; }
        /// <summary>Vanilla Sign text for Announcement Box (tile 425) broadcasts.</summary>
        public string MessageText { get; set; } = string.Empty;
    }

    private sealed record TrapSpec(
        int Damage,
        float SpeedPxPerTick,
        int CooldownTicks,
        Color BoltColor,
        float GravityScale,
        float LifeSeconds,
        float CollisionRadius,
        bool Vertical = false,
        bool SingleUse = false);

    private readonly StatueMechanisms _statues = new();
    private readonly HashSet<Vector3I>[] _wiresByColor = [new(), new(), new(), new()];
    private readonly Dictionary<Vector3I, WiredDevice> _devices = new();
    private readonly Dictionary<(Vector3I Pos, WireColor Color), MeshInstance3D> _wireVisualMap = new();
    private readonly List<(MeshInstance3D Mesh, WireColor Color)> _wireVisuals = new();
    private readonly Dictionary<Vector3I, int> _inactiveBlocks = new();
    private readonly Dictionary<Vector3I, MeshInstance3D> _inactiveVisuals = new();
    private readonly Dictionary<int, Material> _inactiveMaterials = new();
    private readonly Dictionary<int, Mesh> _inactiveCubeMeshes = new();
    private readonly Queue<Vector3I> _lampsToCheck = new();
    private readonly HashSet<Vector3I> _lampsQueued = new();
    private bool _wireVisionInitialized;
    private double _gameTicks;
    private Random _logicRng = new(1234567);
    private readonly Dictionary<ulong, Vector3> _pressurePadProjectilePrev = new();
    private readonly HashSet<ulong> _pressurePadProjectileSeen = new();

    public Main? MainScene { get; set; }
    public bool WireVisionEnhanced { get; private set; }
    public float WireVisualScale => WireVisionEnhanced ? 1.45f : 1f;

    public int TriggeredCount { get; private set; }
    public int WireCount => _wiresByColor[0].Count + _wiresByColor[1].Count + _wiresByColor[2].Count + _wiresByColor[3].Count;
    public int DeviceCount => _devices.Count;
    public IEnumerable<WiredDevice> Devices => _devices.Values;
    public IEnumerable<Vector3I> WirePositions
    {
        get
        {
            var seen = new HashSet<Vector3I>();
            foreach (var set in _wiresByColor)
                foreach (var pos in set)
                    if (seen.Add(pos)) yield return pos;
        }
    }
    public IEnumerable<(Vector3I Pos, int Color)> ColoredWirePositions
    {
        get
        {
            for (int color = 0; color < 4; color++)
                foreach (var pos in _wiresByColor[color])
                    yield return (pos, color);
        }
    }
    public IEnumerable<(Vector3I Pos, int Model)> InactiveBlocks
    {
        get
        {
            foreach (var (pos, model) in _inactiveBlocks)
                yield return (pos, model);
        }
    }

    // ── Test / telemetry counters ─────────────────────────────────────
    public int ActuatorToggleCount { get; private set; }
    public int TeleportCount { get; private set; }
    public int PumpTransferEvents { get; private set; }
    public int PumpTransferredLevels { get; private set; }
    public int LastPumpTransferAmount { get; private set; }
    public int TrapShotsFired { get; private set; }
    public int LastTrapDamage { get; private set; }
    public float LastTrapSpeed { get; private set; }
    public string LastTrapType { get; private set; } = string.Empty;
    public int TimerFires { get; private set; }
    public int PressurePlatePulses { get; private set; }
    public int ProjectilePressurePadPulses { get; private set; }
    public int LogicPulses { get; private set; }
    public int LogicEvaluations { get; private set; }
    public int FaultyGateEvaluations { get; private set; }
    public int InactiveBlockCount => _inactiveBlocks.Count;
    public bool IsCellInactive(Vector3I pos)
    {
        if (!_inactiveBlocks.ContainsKey(pos)) return false;
        // Inactive cells always store voxel 0. Any non-zero voxel written externally
        // (world edits, tests, network apply) supersedes the stale inactive record.
        if (MainScene?.Terrain != null && MainScene.GetVoxelModel(pos) != 0)
        {
            ClearInactiveBlock(pos);
            return false;
        }
        return true;
    }
    public int GetInactiveStoredModel(Vector3I pos) => _inactiveBlocks.TryGetValue(pos, out int model) ? model : 0;
    public int InactiveVisualCount => _inactiveVisuals.Count;
    public bool HasInactiveVisual(Vector3I pos) =>
        _inactiveVisuals.TryGetValue(pos, out var visual) && GodotObject.IsInstanceValid(visual);
    public MeshInstance3D? GetInactiveVisualForTest(Vector3I pos) =>
        _inactiveVisuals.TryGetValue(pos, out var visual) && GodotObject.IsInstanceValid(visual)
            ? visual
            : null;

    /// <summary>
    /// Vanilla Wiring.DeActive tile eligibility: excluded tiles (tracks/bubble/doors/
    /// trapdoors/gates/golf hole), and LihzahrdBrick (226) below surface until Plantera.
    /// </summary>
    public static bool CanDeactivateTileType(int tileId, bool belowSurface, bool planteraDefeated,
        bool unbreakableWall = false)
    {
        if (unbreakableWall) return false;
        if (DeactivationExcludedTiles.Contains(tileId)) return false;
        if (tileId == 226 && belowSurface && !planteraDefeated) return false;
        return true;
    }

    private bool HasUnbreakableWallAt(Vector3I cell) =>
        MainScene?.Walls?.HasUnbreakableWallAt(cell) == true;

    /// <summary>Clear a stale inactive-block record when its cell is replaced/removed.</summary>
    public bool ClearInactiveBlock(Vector3I pos)
    {
        if (!_inactiveBlocks.Remove(pos)) return false;
        HideInactiveVisual(pos);
        if (_devices.TryGetValue(pos, out var dev) && dev.DeviceType == "Actuator")
        {
            dev.State = false;
            RefreshDeviceVisual(dev);
        }
        return true;
    }

    // ── Inactive block ghost visuals (vanilla Tile.actColor 0.4 dim tint) ──
    private static Texture2D? InactiveModelAtlas(VoxelBlockyModel model)
    {
        if (model.GetMaterialOverride(0) is not ShaderMaterial shader) return null;
        Variant atlas = shader.GetShaderParameter("atlas");
        if (atlas.VariantType != Variant.Type.Object) return null;
        return atlas.AsGodotObject() as Texture2D;
    }

    private Material GetInactiveMaterial(int model, VoxelBlockyModel modelRes)
    {
        if (_inactiveMaterials.TryGetValue(model, out var cached)) return cached;
        Material material;
        if (InactiveModelAtlas(modelRes) != null)
        {
            // Same block_atlas lighting/light-volume/biome-tint/fog shader path as terrain.
            material = BlockPalette.CreateInactiveGhostMaterial(modelRes);
        }
        else
        {
            var atlas = InactiveModelAtlas(modelRes);
            material = new StandardMaterial3D
            {
                AlbedoTexture = atlas,
                AlbedoColor = new Color(0.4f, 0.4f, 0.4f, 0.62f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                NoDepthTest = false,
            };
        }
        _inactiveMaterials[model] = material;
        return material;
    }

    private Mesh GetInactiveCubeMesh(int model, VoxelBlockyModelCube cube)
    {
        if (_inactiveCubeMeshes.TryGetValue(model, out var cached)) return cached;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector2I grid = cube.AtlasSizeInTiles;
        if (grid.X <= 0 || grid.Y <= 0) grid = new Vector2I(3, 1);
        // block_atlas.gdshader multiplies UV by AtlasSizeInTiles and applies the
        // 3-variant physical column itself, so cube UVs stay in logical grid units.
        float totalCols = grid.X;
        float totalRows = grid.Y;

        void Vertex(Vector3 pos, Vector3 normal, Vector2 uv)
        {
            st.SetNormal(normal);
            st.SetUV(uv);
            st.AddVertex(pos);
        }

        void Face(VoxelBlockyModel.Side side, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector2I tile = cube.GetTile(side);
            float u0 = tile.X / totalCols;
            float u1 = (tile.X + 1) / totalCols;
            float v0 = tile.Y / totalRows;
            float v1 = (tile.Y + 1) / totalRows;
            // Triangles on both faces are safe because the ghost material is double-sided.
            Vertex(a, normal, new Vector2(u0, v1));
            Vertex(b, normal, new Vector2(u1, v1));
            Vertex(c, normal, new Vector2(u1, v0));
            Vertex(a, normal, new Vector2(u0, v1));
            Vertex(c, normal, new Vector2(u1, v0));
            Vertex(d, normal, new Vector2(u0, v0));
        }

        const float h = 0.5f;
        Face(VoxelBlockyModel.Side.PositiveX, Vector3.Right,
            new(h, -h, h), new(h, -h, -h), new(h, h, -h), new(h, h, h));
        Face(VoxelBlockyModel.Side.NegativeX, Vector3.Left,
            new(-h, -h, -h), new(-h, -h, h), new(-h, h, h), new(-h, h, -h));
        Face(VoxelBlockyModel.Side.PositiveY, Vector3.Up,
            new(-h, h, h), new(h, h, h), new(h, h, -h), new(-h, h, -h));
        Face(VoxelBlockyModel.Side.NegativeY, Vector3.Down,
            new(-h, -h, -h), new(h, -h, -h), new(h, -h, h), new(-h, -h, h));
        Face(VoxelBlockyModel.Side.PositiveZ, Vector3.Back,
            new(-h, -h, h), new(h, -h, h), new(h, h, h), new(-h, h, h));
        Face(VoxelBlockyModel.Side.NegativeZ, Vector3.Forward,
            new(h, -h, -h), new(-h, -h, -h), new(-h, h, -h), new(h, h, -h));
        st.Index();
        var mesh = st.Commit();
        _inactiveCubeMeshes[model] = mesh;
        return mesh;
    }

    private MeshInstance3D? CreateInactiveVisual(int model)
    {
        if (model <= 0 || Blocks.Library == null) return null;
        var modelRes = Blocks.Library.GetModel((uint)model);
        if (modelRes == null || modelRes is VoxelBlockyModelEmpty) return null;
        Mesh? mesh = null;
        Material material;
        if (modelRes is VoxelBlockyModelCube cube)
        {
            mesh = GetInactiveCubeMesh(model, cube);
            material = GetInactiveMaterial(model, modelRes);
        }
        else if (modelRes is VoxelBlockyModelMesh meshModel && meshModel.Mesh != null)
        {
            mesh = meshModel.Mesh;
            material = GetInactiveMaterial(model, modelRes);
        }
        else
        {
            return null;
        }
        var visual = new MeshInstance3D
        {
            Name = "InactiveTileGhost",
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        // Cube ghost meshes are centered on the cell; shape meshes span 0..1 like
        // the voxel model and must be placed at the cell origin.
        visual.SetMeta("inactive_centered", modelRes is VoxelBlockyModelCube);
        return visual;
    }

    private void ShowInactiveVisual(Vector3I cell, int model)
    {
        if (MainScene?.Terrain == null) return;
        HideInactiveVisual(cell);
        var visual = CreateInactiveVisual(model);
        if (visual == null) return;
        visual.Name = $"InactiveTileGhost_{cell.X}_{cell.Y}_{cell.Z}";
        AddChild(visual);
        bool centered = visual.GetMeta("inactive_centered", false).AsBool();
        visual.Position = centered
            ? CellWorld(cell)
            : MainScene.Terrain.ToGlobal((Vector3)cell);
        visual.Scale = Vector3.One * Constants.BlockSize;
        visual.AddToGroup("inactive_tile_ghosts");
        _inactiveVisuals[cell] = visual;
    }

    private void HideInactiveVisual(Vector3I cell)
    {
        if (!_inactiveVisuals.Remove(cell, out var visual)) return;
        if (GodotObject.IsInstanceValid(visual))
        {
            if (visual.GetParent() == this) RemoveChild(visual);
            visual.QueueFree();
        }
    }

    private void ClearInactiveVisuals()
    {
        if (_inactiveVisuals.Count == 0) return;
        foreach (var cell in new List<Vector3I>(_inactiveVisuals.Keys)) HideInactiveVisual(cell);
    }

    // ── Vanilla device metadata ────────────────────────────────────────
    private static readonly Dictionary<string, TrapSpec> TrapSpecs = new()
    {
        // Vanilla Wiring.HitWireSingle tile 137 frame variants and special traps.
        ["DartTrap"] = new(20, 12f, 200, new Color(0.45f, 0.92f, 0.25f), 0f, 3.5f, 0.28f),
        ["SuperDartTrap"] = new(40, 12f, 200, new Color(1f, 0.72f, 0.18f), 0f, 3.5f, 0.32f),
        ["FlameTrap"] = new(40, 5f, 200, new Color(1f, 0.36f, 0.08f), 0.02f, 0.9f, 0.42f),
        ["SpikyBallTrap"] = new(40, 4f, 300, new Color(0.82f, 0.84f, 0.88f), 0.25f, 3.5f, 0.36f),
        ["SpearTrap"] = new(60, 8f, 90, new Color(0.95f, 0.92f, 0.78f), 0f, 0.55f, 0.30f),
        ["VenomDartTrap"] = new(30, 12f, 200, new Color(0.55f, 0.95f, 0.28f), 0f, 3.5f, 0.28f),
        ["SnowballLauncher"] = new(35, 10f, 60, new Color(0.86f, 0.94f, 1f), 0.22f, 2.4f, 0.30f),
        ["GeyserTrap"] = new(20, 8f, 200, new Color(0.55f, 0.88f, 1f), 0f, 0.8f, 0.42f, Vertical: true),
        ["LandMine"] = new(250, 0f, 0, new Color(1f, 0.42f, 0.12f), 0f, 0.35f, 1.4f, SingleUse: true),
        ["Explosives"] = new(500, 0f, 0, new Color(1f, 0.28f, 0.08f), 0f, 0.45f, 1.8f, SingleUse: true),
    };

    private static readonly Dictionary<string, int> TimerIntervals = new()
    {
        ["TimerOneFourthSecond"] = 15,
        ["TimerOneHalfSecond"] = 30,
        ["Timer1Second"] = 60,
        ["Timer3Second"] = 180,
        ["Timer5Second"] = 300,
    };

    private static readonly HashSet<string> LogicGateTypes =
    [
        "LogicGate_AND", "LogicGate_OR", "LogicGate_NAND",
        "LogicGate_NOR", "LogicGate_XOR", "LogicGate_NXOR",
    ];

    private static readonly HashSet<string> LogicLampTypes =
    [
        "LogicGateLamp_Off", "LogicGateLamp_On", "LogicGateLamp_Faulty",
    ];

    private static readonly HashSet<string> LegacyAutoWireTypes =
    [
        "Switch", "DartTrap", "Teleporter", "Lamp",
    ];

    // Vanilla Wiring.DeActive tile exclusions and TileID.Sets.NotReallySolid/
    // Main.tileSolid checks mapped to 3D voxel blocks.
    // Vanilla Main.tileSolid[5] (Trees) and tileSolid[80] (Cactus) are false, so DeActive
    // rejects them despite 3D collision using solid voxel blocks for trees/cacti.
    private static readonly HashSet<int> DeactivationExcludedTiles = [5, 80, 314, 379, 386, 387, 388, 389, 476];
    private static readonly HashSet<int> PreventsActuationUnderTiles = [21, 467, 26, 77, 88, 470, 475, 237, 597, 441, 468];

    private static readonly HashSet<string> DeviceItems =
    [
        "Switch", "DartTrap", "Teleporter", "Lever", "Detonator", "Actuator",
        "InletPump", "OutletPump",
        "Timer1Second", "Timer3Second", "Timer5Second", "TimerOneHalfSecond", "TimerOneFourthSecond",
        "LogicGate_AND", "LogicGate_OR", "LogicGate_NAND", "LogicGate_NOR",
        "LogicGate_XOR", "LogicGate_NXOR",
        "LogicGateLamp_Off", "LogicGateLamp_On", "LogicGateLamp_Faulty",
        "SuperDartTrap", "FlameTrap", "SpikyBallTrap", "SpearTrap", "VenomDartTrap",
        "SnowballLauncher", "GeyserTrap", "LandMine", "Explosives",
        "WirePipe", "JunctionBox", "WireBulb",
        "RedPressurePlate", "GreenPressurePlate", "GrayPressurePlate", "BrownPressurePlate",
        "BluePressurePlate", "YellowPressurePlate", "LihzahrdPressurePlate", "OrangePressurePlate",
        "WeightedPressurePlatePink", "WeightedPressurePlateOrange",
        "WeightedPressurePlatePurple", "WeightedPressurePlateCyan",
        "ProjectilePressurePad", "ConveyorBeltLeft", "ConveyorBeltRight",
        "AnnouncementBox", "LogicSensor_Sun", "LogicSensor_Moon", "LogicSensor_Above",
        "LogicSensor_Water", "LogicSensor_Lava", "LogicSensor_Honey", "LogicSensor_Liquid",
    ];

    private static readonly HashSet<string> WrenchItems =
    [
        "Wrench", "BlueWrench", "GreenWrench", "YellowWrench",
    ];

    // ── Wire vision (Mechanical Lens / Wire Kite) ─────────────────────
    public void RefreshWireVision(Player? player)
    {
        bool enhanced = player != null && player.InfoAccMechShowWires;
        if (_wireVisionInitialized && enhanced == WireVisionEnhanced) return;
        _wireVisionInitialized = true;
        WireVisionEnhanced = enhanced;
        foreach (var (visual, color) in _wireVisuals)
        {
            if (!GodotObject.IsInstanceValid(visual)) continue;
            if (visual.MaterialOverride is StandardMaterial3D material)
                ApplyWireLook(material, color);
            visual.Scale = Vector3.One * WireVisualScale;
        }
    }

    private static Color WireColorValue(WireColor color) => color switch
    {
        WireColor.Blue => new Color(0.18f, 0.42f, 1.0f),
        WireColor.Green => new Color(0.18f, 0.86f, 0.34f),
        WireColor.Yellow => new Color(1.0f, 0.84f, 0.16f),
        _ => new Color(1.0f, 0.14f, 0.14f),
    };

    private void ApplyWireLook(StandardMaterial3D material, WireColor color)
    {
        material.EmissionEnabled = true;
        Color baseColor = WireColorValue(color);
        if (WireVisionEnhanced)
        {
            material.AlbedoColor = new Color(
                Mathf.Min(1f, baseColor.R * 1.0f + 0.14f),
                Mathf.Min(1f, baseColor.G * 1.0f + 0.18f),
                Mathf.Min(1f, baseColor.B * 1.0f + 0.18f), 0.95f);
            material.Emission = baseColor.Lightened(0.28f);
            material.EmissionEnergyMultiplier = 2.4f;
        }
        else
        {
            material.AlbedoColor = new Color(baseColor.R, baseColor.G, baseColor.B, 0.6f);
            material.Emission = baseColor;
            material.EmissionEnergyMultiplier = 1.0f;
        }
    }

    // ── Physics / timers / plates ─────────────────────────────────────
    public override void _PhysicsProcess(double delta)
    {
        _statues.Advance(delta);
        UpdateProjectilePressurePads(delta);
        AdvanceMechanisms(delta * 60.0, delta);
    }

    /// <summary>
    /// Centrally watch local player/trap projectiles and trigger tile 442
    /// ProjectilePressurePads when their AABB enters the oriented strip. This mirrors
    /// vanilla Collision.SwitchTiles(objType 4) without requiring per-projectile hooks.
    /// NetworkVisualOnly trap mirrors are skipped; client triggers use the existing
    /// host-authoritative pulse request path in <see cref="TriggerAt"/>.
    /// </summary>
    private void UpdateProjectilePressurePads(double delta)
    {
        bool hasPad = false;
        foreach (var dev in _devices.Values)
            if (dev.DeviceType == "ProjectilePressurePad" && !dev.Disabled)
            {
                hasPad = true;
                break;
            }
        if (!hasPad || MainScene?.Terrain == null)
        {
            _pressurePadProjectilePrev.Clear();
            return;
        }
        var tree = GetTree();
        if (tree == null) return;
        _pressurePadProjectileSeen.Clear();
        float dt = Math.Max(0f, (float)delta);

        void Track(ulong id, Vector3 position, Vector3 velocity, float halfExtent)
        {
            _pressurePadProjectileSeen.Add(id);
            if (_pressurePadProjectilePrev.TryGetValue(id, out Vector3 previous))
            {
                if ((position - previous).LengthSquared() > 1e-12f)
                    CheckProjectilePressurePads(previous, position, halfExtent);
            }
            else
            {
                // First observed frame: approximate the start-of-tick position from velocity
                // so a projectile crossing the pad on its spawn tick is not missed.
                CheckProjectilePressurePads(position - velocity * dt, position, halfExtent);
            }
            _pressurePadProjectilePrev[id] = position;
        }

        foreach (Node node in tree.GetNodesInGroup("magic_projectile"))
        {
            if (node is not MagicProjectile projectile || projectile.NetworkVisualOnly ||
                projectile.IsQueuedForDeletion())
                continue;
            Track(projectile.GetInstanceId(), projectile.GlobalPosition, projectile.Velocity,
                ProjectilePressurePadRules.HalfExtentForWorldRadius(
                    projectile.CollisionRadius, Constants.BlockSize));
        }
        foreach (Node node in tree.GetNodesInGroup("ranged_projectile"))
        {
            if (node is not GunProjectile projectile || projectile.IsQueuedForDeletion()) continue;
            Track(projectile.GetInstanceId(), projectile.GlobalPosition, projectile.Velocity,
                ProjectilePressurePadRules.DefaultProjectileHalfExtentCells);
        }
        foreach (Node node in tree.GetNodesInGroup("arrow_projectile"))
        {
            if (node is not ArrowProjectile projectile || projectile.IsQueuedForDeletion()) continue;
            Track(projectile.GetInstanceId(), projectile.GlobalPosition, projectile.Velocity,
                ProjectilePressurePadRules.ArrowProjectileHalfExtentCells);
        }
        if (_pressurePadProjectilePrev.Count > _pressurePadProjectileSeen.Count)
        {
            var stale = new List<ulong>();
            foreach (ulong id in _pressurePadProjectilePrev.Keys)
                if (!_pressurePadProjectileSeen.Contains(id)) stale.Add(id);
            foreach (ulong id in stale) _pressurePadProjectilePrev.Remove(id);
        }
    }

    /// <summary>
    /// Vanilla Collision.SwitchTiles tile 442 branch: scan cells touched by the swept
    /// projectile segment; the first pad whose oriented strip is entered (new box
    /// intersects and old box does not) triggers its wire pulse once and stops the scan.
    /// </summary>
    public bool CheckProjectilePressurePads(Vector3 oldWorldPos, Vector3 newWorldPos,
        float halfExtentCells)
    {
        if (MainScene?.Terrain == null || _devices.Count == 0) return false;
        Vector3 oldLocal = MainScene.Terrain.ToLocal(oldWorldPos);
        Vector3 newLocal = MainScene.Terrain.ToLocal(newWorldPos);
        float h = Math.Max(0f, halfExtentCells);
        int minX = Mathf.FloorToInt(Mathf.Min(oldLocal.X, newLocal.X) - h) - 1;
        int maxX = Mathf.FloorToInt(Mathf.Max(oldLocal.X, newLocal.X) + h) + 1;
        int minY = Mathf.FloorToInt(Mathf.Min(oldLocal.Y, newLocal.Y) - h) - 1;
        int maxY = Mathf.FloorToInt(Mathf.Max(oldLocal.Y, newLocal.Y) + h) + 1;
        int minZ = Mathf.FloorToInt(Mathf.Min(oldLocal.Z, newLocal.Z) - h) - 1;
        int maxZ = Mathf.FloorToInt(Mathf.Max(oldLocal.Z, newLocal.Z) + h) + 1;
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!_devices.TryGetValue(cell, out var dev) ||
                        dev.DeviceType != "ProjectilePressurePad" || dev.Disabled)
                        continue;
                    Vector3 oldCellLocal = oldLocal - (Vector3)cell;
                    Vector3 newCellLocal = newLocal - (Vector3)cell;
                    if (!ProjectilePressurePadRules.ShouldTrigger(
                        dev.FrameX, oldCellLocal, newCellLocal, h))
                        continue;
                    ProjectilePressurePadPulses++;
                    TriggerAt(cell);
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Deterministic mechanism clock advance used by tests (seconds).</summary>
    public void AdvanceMechanismsForTest(double seconds)
    {
        if (seconds <= 0) return;
        _statues.Advance(seconds);
        AdvanceMechanisms(seconds * 60.0, seconds);
    }

    private void AdvanceMechanisms(double ticks, double seconds)
    {
        _gameTicks += ticks;
        // Multiplayer clients mirror authoritative mechanism state from host snapshots;
        // only the host advances timers and evaluates pressure plates.
        if (MainScene?.Network is { SessionActive: true, IsClient: true })
            return;
        float tickFloat = (float)ticks;
        UpdateTimers(tickFloat);
        UpdatePressurePlates();
    }

    private void UpdateTimers(float ticks)
    {
        foreach (var dev in _devices.Values)
        {
            if (!TimerIntervals.ContainsKey(dev.DeviceType) || !dev.State || dev.Disabled) continue;
            dev.TimerRemainingTicks -= ticks;
            int guard = 0;
            while (dev.TimerRemainingTicks <= 0f && guard++ < 8)
            {
                dev.TimerRemainingTicks += TimerIntervals[dev.DeviceType];
                dev.FireCount++;
                TimerFires++;
                SoundManager.PlayLegacyNamedCue("Mech_0");
                TriggerSourceCell(dev.VoxelPos);
            }
        }
    }

    private void UpdatePressurePlates()
    {
        if (MainScene?.Terrain == null) return;
        var playerPositions = new List<Vector3>(4);
        Player? player = MainScene.Player;
        if (player != null && GodotObject.IsInstanceValid(player))
            playerPositions.Add(player.GlobalPosition);
        MainScene.Network?.AppendRemotePlayerPositions(playerPositions);
        bool stateChanged = false;
        foreach (var dev in _devices.Values)
        {
            if (!IsPressurePlate(dev.DeviceType) || dev.Disabled) continue;
            bool occupied = false;
            Vector3 center = CellWorld(dev.VoxelPos);
            foreach (var playerPos in playerPositions)
            {
                Vector3 delta = playerPos - center;
                if (Mathf.Abs(delta.X) <= 0.55f && Mathf.Abs(delta.Z) <= 0.55f &&
                    delta.Y >= -0.25f && delta.Y <= 1.75f)
                {
                    occupied = true;
                    break;
                }
            }
            if (occupied && !dev.Pressed)
            {
                dev.Pressed = true;
                dev.State = true;
                stateChanged = true;
                PressurePlatePulses++;
                TriggerSourceCell(dev.VoxelPos);
            }
            else if (!occupied && dev.Pressed)
            {
                dev.Pressed = false;
                dev.State = false;
                stateChanged = true;
            }
        }
        if (stateChanged && MainScene?.Network is { SessionActive: true, IsHosting: true } net)
            net.NotifyHostWiringStateChanged();
    }

    private static bool IsPressurePlate(string deviceType) =>
        deviceType.EndsWith("PressurePlate", StringComparison.Ordinal) ||
        deviceType.EndsWith("PressurePlatePink", StringComparison.Ordinal) ||
        deviceType.EndsWith("PressurePlateOrange", StringComparison.Ordinal) ||
        deviceType.EndsWith("PressurePlatePurple", StringComparison.Ordinal) ||
        deviceType.EndsWith("PressurePlateCyan", StringComparison.Ordinal);

    private static bool IsProjectilePressurePad(string deviceType) =>
        deviceType == "ProjectilePressurePad";

    private static bool IsTimer(string deviceType) => TimerIntervals.ContainsKey(deviceType);
    private static bool IsTrap(string deviceType) => TrapSpecs.ContainsKey(deviceType);
    private static bool IsLogicGate(string deviceType) => LogicGateTypes.Contains(deviceType);
    private static bool IsLogicLamp(string deviceType) => LogicLampTypes.Contains(deviceType);

    // ── Placement / removal APIs ──────────────────────────────────────
    public bool HasDeviceAt(Vector3I pos, string deviceType) =>
        _devices.TryGetValue(pos, out var dev) && dev.DeviceType == deviceType;

    public string GetDeviceTypeAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.DeviceType : string.Empty;

    public int GetDeviceFrameXAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.FrameX : -1;

    public int GetDeviceFrameYAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.FrameY : -1;

    public Vector3 GetDeviceLastTrapDirection(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.LastTrapDirection : Vector3.Zero;

    public bool HasDeviceMarkerForTest(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) &&
        dev.MarkerMesh != null && GodotObject.IsInstanceValid(dev.MarkerMesh);

    public Vector3 GetDeviceMarkerPositionForTest(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) &&
        dev.MarkerMesh != null && GodotObject.IsInstanceValid(dev.MarkerMesh)
            ? dev.MarkerMesh.Position
            : Vector3.Zero;

    public void SetDeviceFrameForTest(Vector3I pos, int frameX)
    {
        if (!_devices.TryGetValue(pos, out var dev)) return;
        dev.FrameY = HammerRotationRules.DefaultFrameY(dev.DeviceType);
        dev.FrameX = Math.Max(0, frameX);
        RefreshDeviceVisual(dev);
    }

    public void SetDeviceFrameXYForTest(Vector3I pos, int frameX, int frameY)
    {
        if (!_devices.TryGetValue(pos, out var dev)) return;
        dev.FrameY = Math.Max(0, frameY);
        dev.FrameX = Math.Max(0, frameX);
        RefreshDeviceVisual(dev);
    }

    public bool GetDeviceStateAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) && dev.State;

    public bool SetDeviceState(Vector3I pos, bool state)
    {
        if (!_devices.TryGetValue(pos, out var dev)) return false;
        dev.State = state;
        return true;
    }

    public int GetDevicePulseCount(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.PulseCount : 0;

    /// <summary>Announcement Box (tile 425) sign text editing/readback.</summary>
    public void SetAnnouncementBoxText(Vector3I pos, string text)
    {
        if (_devices.TryGetValue(pos, out var dev) && dev.DeviceType == "AnnouncementBox")
            dev.MessageText = text ?? string.Empty;
    }

    public string GetAnnouncementBoxText(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) && dev.DeviceType == "AnnouncementBox"
            ? dev.MessageText : string.Empty;

    public int GetDeviceFireCount(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.FireCount : 0;

    public int GetDeviceLastProjectileDamage(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.LastProjectileDamage : 0;

    public float GetDeviceLastProjectileSpeed(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.LastProjectileSpeed : 0f;

    public float GetTimerRemainingTicks(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.TimerRemainingTicks : 0f;

    public int GetDeviceBulbMask(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.BulbMask : 0;

    public int GetLogicLastOnCount(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.LogicLastOn : 0;

    public int GetLogicLastTotalCount(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) ? dev.LogicLastTotal : 0;

    public bool IsFaultyLampAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) && dev.DeviceType == "LogicGateLamp_Faulty";

    public bool IsCellDisabled(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) && dev.Disabled;

    public bool HasWire(Vector3I pos, int colorIndex) =>
        colorIndex >= 0 && colorIndex < 4 && _wiresByColor[colorIndex].Contains(pos);

    public bool HasAnyWire(Vector3I pos)
    {
        for (int c = 0; c < 4; c++)
            if (_wiresByColor[c].Contains(pos)) return true;
        return false;
    }

    public int GetWireColorMask(Vector3I pos)
    {
        int mask = 0;
        for (int c = 0; c < 4; c++)
            if (_wiresByColor[c].Contains(pos)) mask |= 1 << c;
        return mask;
    }

    public void RestoreWire(Vector3I pos) => PlaceWire(pos);

    public void RestoreWireColor(Vector3I pos, int colorIndex) =>
        PlaceWireColor(pos, colorIndex);

    public WiredDevice RestoreDevice(Vector3I pos, string deviceType, bool state,
        int? frameX = null, int? frameY = null, string? messageText = null)
    {
        string type = NormalizeDeviceType(deviceType);
        // New saves store the complete colored wire grid. Old saves omitted device cells,
        // so only legacy auto-wire devices with no restored wire keep their implicit Red wire.
        int? autoColor = !HasAnyWire(pos) && LegacyAutoWireTypes.Contains(type) ? WireRed : null;
        var dev = PlaceDeviceInternal(pos, type, autoColor);
        dev.FrameX = Math.Max(0, frameX ?? HammerRotationRules.DefaultFrameX(type));
        dev.FrameY = Math.Max(0, frameY ?? HammerRotationRules.DefaultFrameY(type));
        dev.MessageText = messageText ?? string.Empty;
        dev.State = state;
        RefreshDeviceVisual(dev);
        return dev;
    }

    public bool PlaceWire(Vector3I pos) => PlaceWireColor(pos, WireRed);

    public bool PlaceWireColor(Vector3I pos, int colorIndex)
    {
        colorIndex = Math.Clamp(colorIndex, 0, 3);
        var set = _wiresByColor[colorIndex];
        if (!set.Add(pos)) return false;
        var wireColor = (WireColor)colorIndex;
        if (MainScene?.Terrain != null)
        {
            RebuildWireVisual(pos, wireColor);
            foreach (var dir in NeighborDirs)
                if (set.Contains(pos + dir)) RebuildWireVisual(pos + dir, wireColor);
        }
        return true;
    }

    /// <summary>Remove a placed mechanism (mining or cleanup) and its wire on that cell.</summary>
    public string RemoveDeviceAt(Vector3I pos)
    {
        if (!_devices.TryGetValue(pos, out var dev)) return string.Empty;
        _devices.Remove(pos);
        _lampsQueued.Remove(pos);
        DestroyDeviceVisual(dev);
        RemoveWire(pos);
        return dev.DeviceType;
    }

    private static void DestroyDeviceVisual(WiredDevice dev)
    {
        if (dev.Visual != null && GodotObject.IsInstanceValid(dev.Visual))
            dev.Visual.QueueFree();
        if (dev.MarkerMesh != null && GodotObject.IsInstanceValid(dev.MarkerMesh))
            dev.MarkerMesh.QueueFree();
        dev.Visual = null;
        dev.MarkerMesh = null;
        dev.MarkerMaterial = null;
    }

    /// <summary>
    /// Apply one vanilla hammer pound rotation to a tile 137/424/442 wiring device.
    /// Returns true when the device is rotatable and the hammer action was accepted;
    /// tile 442 keeps its frame when no supported orientation exists (vanilla num10==-1).
    /// </summary>
    public bool RotateDeviceWithHammer(Vector3I pos)
    {
        if (!_devices.TryGetValue(pos, out var dev) ||
            !HammerRotationRules.IsRotatableDevice(dev.DeviceType))
            return false;
        int trapStyle = MiningSystem.TrapStyleForDeviceType(dev.DeviceType);
        int nextFrameX;
        if (trapStyle >= 0)
        {
            nextFrameX = HammerRotationRules.NextTrapFrameX(trapStyle, dev.FrameX);
        }
        else if (dev.DeviceType is "JunctionBox" or "WirePipe")
        {
            nextFrameX = HammerRotationRules.NextJunctionFrameX(dev.FrameX);
        }
        else if (dev.DeviceType == "ProjectilePressurePad")
        {
            if (MainScene?.Terrain == null) return false;
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return false;
            var cell = dev.VoxelPos;
            HammerRotationRules.PressurePadNeighbor N(Vector3I offset) =>
                HammerRotationRules.PressurePadNeighbor.FromModel((int)tool.GetVoxel(cell + offset));
            var neighborhood = new HammerRotationRules.PressurePadNeighborhood(
                Up: N(Vector3I.Up),
                Down: N(Vector3I.Down),
                Left: N(Vector3I.Left),
                Right: N(Vector3I.Right),
                LeftDown: N(Vector3I.Left + Vector3I.Down),
                RightDown: N(Vector3I.Right + Vector3I.Down),
                LeftUp: N(Vector3I.Left + Vector3I.Up),
                RightUp: N(Vector3I.Right + Vector3I.Up));
            nextFrameX = HammerRotationRules.NextProjectilePressurePadFrameX(dev.FrameX, neighborhood);
        }
        else
        {
            return false;
        }
        bool changed = nextFrameX != dev.FrameX;
        dev.FrameX = nextFrameX;
        if (changed)
        {
            RefreshDeviceVisual(dev);
            if (MainScene?.Network is { SessionActive: true, IsHosting: true } host)
                host.NotifyHostWiringStateChanged();
        }
        return true;
    }

    public bool RemoveWire(Vector3I pos)
    {
        bool removed = false;
        for (int c = 0; c < 4; c++)
            removed |= RemoveWireColor(pos, c);
        return removed;
    }

    public bool RemoveWireColor(Vector3I pos, int colorIndex)
    {
        if (colorIndex < 0 || colorIndex > 3) return false;
        var set = _wiresByColor[colorIndex];
        if (!set.Remove(pos)) return false;
        var color = (WireColor)colorIndex;
        var key = (pos, color);
        if (_wireVisualMap.Remove(key, out var visual))
        {
            _wireVisuals.RemoveAll(entry => entry.Mesh == visual);
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        }
        if (MainScene?.Terrain != null)
            foreach (var dir in NeighborDirs)
                if (set.Contains(pos + dir)) RebuildWireVisual(pos + dir, color);
        return true;
    }

    private void RebuildWireVisual(Vector3I pos, WireColor color)
    {
        if (MainScene?.Terrain == null) return;
        int idx = (int)color;
        if (!_wiresByColor[idx].Contains(pos)) return;
        if (!_wireVisualMap.TryGetValue((pos, color), out var visual) ||
            !GodotObject.IsInstanceValid(visual))
        {
            var wireMaterial = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            ApplyWireLook(wireMaterial, color);
            visual = new MeshInstance3D
            {
                Name = $"Wire_{color}_{pos.X}_{pos.Y}_{pos.Z}",
                Position = MainScene.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f) +
                    Vector3.Up * ((int)color - 1.5f) * 0.022f,
                MaterialOverride = wireMaterial,
                Scale = Vector3.One * WireVisualScale,
            };
            AddChild(visual);
            _wireVisuals.Add((visual, color));
            _wireVisualMap[(pos, color)] = visual;
        }
        visual.Mesh = BuildWireMesh(pos, color);
    }

    private static readonly Vector3I[] NeighborDirs =
        [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];

    private ArrayMesh BuildWireMesh(Vector3I pos, WireColor color)
    {
        var set = _wiresByColor[(int)color];
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float thickness = 0.07f;
        AppendWireBox(st, Vector3.Zero, new Vector3(0.11f, 0.11f, 0.11f));
        float cell = Constants.BlockSize;
        float armLen = cell * 0.5f;
        foreach (var dir in NeighborDirs)
        {
            if (!set.Contains(pos + dir)) continue;
            Vector3 d = new(dir.X, dir.Y, dir.Z);
            Vector3 center = d * (armLen * 0.5f);
            Vector3 axis = new(Mathf.Abs(d.X), Mathf.Abs(d.Y), Mathf.Abs(d.Z));
            Vector3 cross = Vector3.One - axis;
            Vector3 size = axis * armLen + cross * thickness;
            AppendWireBox(st, center, size);
        }
        return st.Commit();
    }

    private static void AppendWireBox(SurfaceTool st, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3 p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
        Vector3 p100 = center + new Vector3(h.X, -h.Y, -h.Z);
        Vector3 p010 = center + new Vector3(-h.X, h.Y, -h.Z);
        Vector3 p110 = center + new Vector3(h.X, h.Y, -h.Z);
        Vector3 p001 = center + new Vector3(-h.X, -h.Y, h.Z);
        Vector3 p101 = center + new Vector3(h.X, -h.Y, h.Z);
        Vector3 p011 = center + new Vector3(-h.X, h.Y, h.Z);
        Vector3 p111 = center + new Vector3(h.X, h.Y, h.Z);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            st.SetNormal(n); st.AddVertex(a);
            st.SetNormal(n); st.AddVertex(b);
            st.SetNormal(n); st.AddVertex(c);
            st.SetNormal(n); st.AddVertex(a);
            st.SetNormal(n); st.AddVertex(c);
            st.SetNormal(n); st.AddVertex(d);
        }
        Quad(p001, p101, p111, p011, Vector3.Back);
        Quad(p100, p000, p010, p110, Vector3.Forward);
        Quad(p000, p001, p011, p010, Vector3.Left);
        Quad(p101, p100, p110, p111, Vector3.Right);
        Quad(p010, p011, p111, p110, Vector3.Up);
        Quad(p000, p100, p101, p001, Vector3.Down);
    }

    public WiredDevice PlaceDevice(Vector3I pos, string deviceType)
    {
        string type = NormalizeDeviceType(deviceType);
        bool autoWire = LegacyAutoWireTypes.Contains(type);
        return PlaceDeviceInternal(pos, type, autoWire ? WireRed : null);
    }

    public WiredDevice PlaceDeviceColor(Vector3I pos, string deviceType, int colorIndex)
    {
        string type = NormalizeDeviceType(deviceType);
        return PlaceDeviceInternal(pos, type, Math.Clamp(colorIndex, 0, 3));
    }

    public bool AddDevice(Vector3I pos, string deviceType) => PlaceDevice(pos, deviceType) != null;

    /// <summary>GDScript-friendly colored device placement (returns bool instead of WiredDevice).</summary>
    public bool AddDeviceColored(Vector3I pos, string deviceType, int colorIndex)
    {
        PlaceDeviceColor(pos, deviceType, colorIndex);
        return true;
    }

    public bool PlaceDeviceItem(Vector3I pos, string itemId)
    {
        if (!DeviceItems.Contains(itemId)) return false;
        // Vanilla TileObjectData tile 442 HookCheckIfCanPlace = CanPlaceProjectilePressurePad:
        // default placement alternate 0 requires valid down support before the item is used.
        if (NormalizeDeviceType(itemId) == "ProjectilePressurePad" && MainScene?.Terrain != null)
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null || !PressurePadSupportSystem.CanPlacePressurePad(tool, pos))
                return false;
        }
        return PlaceDevice(pos, itemId) != null;
    }

    private WiredDevice PlaceDeviceInternal(Vector3I pos, string deviceType, int? wireColorIndex)
    {
        if (_devices.TryGetValue(pos, out var previous))
        {
            DestroyDeviceVisual(previous);
            _devices.Remove(pos);
        }
        var dev = new WiredDevice
        {
            VoxelPos = pos,
            DeviceType = deviceType,
            Owner = this,
            FrameX = HammerRotationRules.DefaultFrameX(deviceType),
            FrameY = HammerRotationRules.DefaultFrameY(deviceType),
        };
        if (wireColorIndex.HasValue)
            PlaceWireColor(pos, wireColorIndex.Value);
        _devices[pos] = dev;
        if (deviceType == "LogicGateLamp_On")
            dev.State = true;
        CreateDeviceVisual(dev);
        RefreshDeviceVisual(dev);
        return dev;
    }

    private static string NormalizeDeviceType(string deviceType) => deviceType switch
    {
        "WirePipe" => "JunctionBox",
        _ => deviceType,
    };

    public static bool IsWiringDeviceItem(string? itemId) =>
        itemId != null && DeviceItems.Contains(itemId);

    public static bool IsWiringToolItem(string? itemId) =>
        itemId is "WireCutter" or "ActuationRod" or "MulticolorWrench" or "WireKite" ||
        (itemId != null && WrenchItems.Contains(itemId));

    public static bool IsWiringPlacementItem(string? itemId) =>
        itemId != null && (itemId == "Wire" || IsWiringDeviceItem(itemId) || IsWiringToolItem(itemId));

    /// <summary>Right-click wrench / wire cutter colors. Returns -1 for multicolor tools.</summary>
    public static int WrenchColorIndex(string itemId) => itemId switch
    {
        "Wrench" => WireRed,
        "BlueWrench" => WireBlue,
        "GreenWrench" => WireGreen,
        "YellowWrench" => WireYellow,
        _ => -1,
    };

    // ── Device visuals (vanilla Item_*.png billboards + state glow) ──
    private static string DeviceIconId(string deviceType) => deviceType switch
    {
        "Lamp" => "GoldenLamp",
        "JunctionBox" => "WirePipe",
        "LogicGateLamp_Off" => "LogicGateLamp_Off",
        _ => deviceType,
    };

    private static Color DeviceBaseColor(string deviceType) => deviceType switch
    {
        "Teleporter" => new Color(0.88f, 0.72f, 0.18f),
        "DartTrap" or "SuperDartTrap" or "VenomDartTrap" => new Color(0.55f, 0.58f, 0.62f),
        "FlameTrap" => new Color(0.95f, 0.42f, 0.12f),
        "SpikyBallTrap" => new Color(0.72f, 0.74f, 0.78f),
        "SpearTrap" => new Color(0.86f, 0.82f, 0.68f),
        "GeyserTrap" => new Color(0.4f, 0.78f, 0.95f),
        "LandMine" or "Explosives" => new Color(0.95f, 0.28f, 0.12f),
        "InletPump" or "OutletPump" => new Color(0.25f, 0.55f, 0.95f),
        "Actuator" => new Color(0.95f, 0.62f, 0.18f),
        "Lamp" => new Color(1f, 0.88f, 0.45f),
        "LogicSensor_Sun" or "LogicSensor_Moon" or "LogicSensor_Above" or
            "LogicSensor_Water" or "LogicSensor_Lava" or "LogicSensor_Honey" or "LogicSensor_Liquid"
            => new Color(0.35f, 0.85f, 0.75f),
        _ => new Color(0.78f, 0.3f, 0.3f),
    };

    private void CreateDeviceVisual(WiredDevice dev)
    {
        if (MainScene?.Terrain == null)
        {
            RefreshDeviceVisual(dev);
            return;
        }
        Vector3 world = CellWorld(dev.VoxelPos);
        if (dev.DeviceType == "Actuator")
        {
            using var vtool = MainScene.Terrain.GetVoxelTool();
            if (vtool != null && vtool.GetVoxel(dev.VoxelPos) != 0)
                world += Vector3.Up * (Constants.BlockSize * 0.75f);
        }
        Texture2D? tex = ItemIcons.Icon(DeviceIconId(dev.DeviceType));
        MeshInstance3D visual;
        if (tex != null)
        {
            var material = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Colors.White,
            };
            visual = new MeshInstance3D
            {
                Name = $"Device_{dev.DeviceType}_{dev.VoxelPos.X}_{dev.VoxelPos.Y}_{dev.VoxelPos.Z}",
                Position = world,
                Mesh = new QuadMesh { Size = new Vector2(0.48f, 0.48f) },
                MaterialOverride = material,
            };
        }
        else
        {
            visual = new MeshInstance3D
            {
                Name = $"Device_{dev.DeviceType}_{dev.VoxelPos.X}_{dev.VoxelPos.Y}_{dev.VoxelPos.Z}",
                Position = world,
                Mesh = new BoxMesh
                {
                    Size = dev.DeviceType == "Teleporter"
                        ? new Vector3(0.92f, 0.12f, 0.92f)
                        : new Vector3(0.36f, 0.36f, 0.36f),
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = DeviceBaseColor(dev.DeviceType),
                    Roughness = 0.45f,
                },
            };
        }
        AddChild(visual);
        dev.Visual = visual;

        var glowMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.25f, 0.25f, 0.25f),
            EmissionEnabled = true,
            Emission = new Color(0.25f, 0.25f, 0.25f),
            EmissionEnergyMultiplier = 1.6f,
        };
        var glow = new MeshInstance3D
        {
            Name = "StateGlow",
            Position = new Vector3(0f, 0.34f, 0f),
            Mesh = new SphereMesh { Radius = 0.075f, Height = 0.15f },
            MaterialOverride = glowMaterial,
        };
        visual.AddChild(glow);
        dev.GlowMesh = glow;
        dev.GlowMaterial = glowMaterial;
        if (HammerRotationRules.IsRotatableDevice(dev.DeviceType))
        {
            var markerMaterial = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(0.22f, 0.92f, 1f),
                EmissionEnabled = true,
                Emission = new Color(0.18f, 0.84f, 1f),
                EmissionEnergyMultiplier = 2.0f,
            };
            var marker = new MeshInstance3D
            {
                Name = $"OrientationMarker_{dev.DeviceType}_{dev.VoxelPos.X}_{dev.VoxelPos.Y}_{dev.VoxelPos.Z}",
                Mesh = new SphereMesh { Radius = 0.075f, Height = 0.15f },
                MaterialOverride = markerMaterial,
            };
            AddChild(marker);
            dev.MarkerMesh = marker;
            dev.MarkerMaterial = markerMaterial;
            UpdateDeviceOrientationVisual(dev);
        }
    }

    private void UpdateDeviceOrientationVisual(WiredDevice dev)
    {
        if (dev.MarkerMesh == null || !GodotObject.IsInstanceValid(dev.MarkerMesh)) return;
        Vector3 dir = HammerRotationRules.MarkerDirectionForDevice(dev.DeviceType, dev.FrameX);
        if (dir == Vector3.Zero) dir = Vector3.Forward;
        Vector3 center = CellWorld(dev.VoxelPos);
        // Pressure pads sit against a solid support cell; keep their marker inside the
        // pad cell so the supported facing remains visible instead of buried in the support.
        bool pad = dev.DeviceType == "ProjectilePressurePad";
        float horizontalOffset = pad ? 0.20f : 0.38f;
        float verticalOffset = pad ? 0.20f : 0.46f;
        float height = dir.Y < -0.5f ? -verticalOffset : dir.Y > 0.5f ? verticalOffset : 0f;
        Vector3 horizontal = new(dir.X, 0f, dir.Z);
        dev.MarkerMesh.Scale = Vector3.One * (pad ? 0.85f : 1f);
        dev.MarkerMesh.Position = center + horizontal * horizontalOffset + Vector3.Up * height;
        dev.MarkerMesh.Visible = !dev.Disabled;
    }

    private void RefreshDeviceVisual(WiredDevice dev)
    {
        if (dev.Visual == null || !GodotObject.IsInstanceValid(dev.Visual)) return;
        dev.Visual.Visible = !dev.Disabled;
        if (dev.Visual.MaterialOverride is StandardMaterial3D iconMaterial)
        {
            Color baseColor = DeviceBaseColor(dev.DeviceType);
            bool stateful = IsStatefulVisualType(dev.DeviceType);
            iconMaterial.AlbedoColor = stateful
                ? (dev.State ? new Color(1f, 0.98f, 0.9f) : new Color(0.68f, 0.68f, 0.72f))
                : new Color(1f, 1f, 1f);
            if (dev.Visual.Mesh is BoxMesh && !stateful)
                iconMaterial.AlbedoColor = baseColor;
        }
        if (dev.GlowMaterial == null)
        {
            UpdateDeviceOrientationVisual(dev);
            return;
        }
        Color glow = new Color(0.22f, 0.22f, 0.25f);
        if (dev.Disabled)
        {
            glow = new Color(0.08f, 0.08f, 0.08f);
        }
        else if (dev.DeviceType == "LogicGateLamp_Faulty")
        {
            glow = new Color(0.65f, 0.25f, 0.75f);
        }
        else if (dev.DeviceType == "LogicGateLamp_Off" || dev.DeviceType == "LogicGateLamp_On")
        {
            glow = dev.State ? new Color(1f, 0.86f, 0.24f) : new Color(0.24f, 0.22f, 0.16f);
        }
        else if (IsLogicGate(dev.DeviceType))
        {
            glow = dev.State ? new Color(0.25f, 0.95f, 0.45f) : new Color(0.16f, 0.25f, 0.18f);
        }
        else if (dev.DeviceType == "WireBulb")
        {
            // Wire bulbs display all four colors toggled by their colored wire inputs.
            float r = (dev.BulbMask & 1) != 0 ? 1f : 0.15f;
            float b = (dev.BulbMask & 2) != 0 ? 1f : 0.15f;
            float g = (dev.BulbMask & 4) != 0 ? 1f : 0.15f;
            float y = (dev.BulbMask & 8) != 0 ? 1f : 0.15f;
            glow = new Color(Mathf.Max(r, y), Mathf.Max(g, y), Mathf.Max(b, y));
        }
        else if (dev.DeviceType is "Teleporter" or "InletPump" or "OutletPump" or "Actuator")
        {
            glow = DeviceBaseColor(dev.DeviceType);
        }
        else if (IsTrap(dev.DeviceType))
        {
            glow = new Color(0.9f, 0.25f, 0.2f);
        }
        else if (IsStatefulVisualType(dev.DeviceType))
        {
            glow = dev.State ? new Color(1f, 0.86f, 0.3f) : new Color(0.24f, 0.22f, 0.16f);
        }
        else if (IsPressurePlate(dev.DeviceType))
        {
            glow = dev.State ? new Color(1f, 0.8f, 0.2f) : new Color(0.3f, 0.3f, 0.3f);
        }
        dev.GlowMaterial.AlbedoColor = glow;
        dev.GlowMaterial.Emission = glow;
        UpdateDeviceOrientationVisual(dev);
    }

    private static bool IsStatefulVisualType(string deviceType) =>
        deviceType is "Switch" or "Lever" or "Detonator" or "Lamp" or "WireBulb" or
            "ConveyorBeltLeft" or "ConveyorBeltRight" or "AnnouncementBox" ||
        IsTimer(deviceType) || IsLogicLamp(deviceType) || IsLogicGate(deviceType) ||
        IsPressurePlate(deviceType) || IsProjectilePressurePad(deviceType) ||
        deviceType.StartsWith("LogicSensor", StringComparison.Ordinal);

    private Vector3 CellWorld(Vector3I pos)
    {
        if (MainScene?.Terrain == null) return (Vector3)pos + Vector3.One * 0.5f;
        return MainScene.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f);
    }

    // ── Pulse triggering ──────────────────────────────────────────────
    /// <summary>Fire a pulse from an origin cell across every wire color present there.</summary>
    public int TriggerAt(Vector3I origin)
    {
        int mask = GetWireColorMask(origin);
        if (mask == 0) return 0;
        var net = MainScene?.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
            {
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                net.RequestWiringPulse(origin, -1);
                return 1;
            }
            int total = TriggerAtLocal(origin);
            if (net.IsHosting)
                net.NotifyHostWiringStateChanged();
            return total;
        }
        return TriggerAtLocal(origin);
    }

    internal int TriggerAtLocal(Vector3I origin)
    {
        int mask = GetWireColorMask(origin);
        if (mask == 0) return 0;
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        ToggleSourceDevice(origin);
        int total = 0;
        for (int c = 0; c < 4; c++)
        {
            if ((mask & (1 << c)) == 0) continue;
            total += PulseColor([origin], (WireColor)c);
        }
        FlushLogicGates();
        return total;
    }
}
