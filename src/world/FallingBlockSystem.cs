using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 TileID.Sets.Falling behaviour (WorldGen.SpawnFallingBlockProjectile +
/// Projectile AI_010) mapped to the 3D voxel grid. Registered falling blocks:
/// Sand (53), Ebonsand (112), Crimsand (234), Pearlsand (116), Silt (123), Slush (224).
/// A block falls when its supporting block below disappears or is non-solid; it is
/// removed from the voxel grid, falls as a 3D cube with vanilla gravity
/// (0.41 px/tick^2, max 10 px/tick where 16 px = one block), and settles on the first
/// solid/platform support. If its landing cell is occupied or it falls too long, it
/// drops its KillTile item instead. Host/offline authoritative; clients receive edits.
/// </summary>
public partial class FallingBlockSystem : Node3D
{
    private const float TickSeconds = 1f / 60f;
    // Vanilla Projectile AI_010: gravity 0.41 px/tick^2, max fall speed 10 px/tick,
    // one tile = 16 px, so in voxel units 0.41 / 16 and 10 / 16.
    private const float GravityVoxelsPerTick = 0.41f / 16f;
    private const float MaxFallVoxelsPerTick = 10f / 16f;
    private const int MaxFallTicks = 3600;
    private const int MinWorldY = -8000;
    // Vanilla Projectile.SetDefaults 736..738: width=height=10, knockBack=6,
    // aiStyle=10, penetrate=-1, damage=20; WorldGen.KillTile spawns them with
    // velocity (0, 0.41 px/tick) and AI_010 adds gravity 0.41 px/tick^2.
    private const float DebrisSizeVoxels = 10f / 16f;
    private const float DebrisHalfSizeVoxels = DebrisSizeVoxels * 0.5f;
    private const float CrackedBrickDebrisInitialVelocityVoxelsPerTick = 0.41f / 16f;
    private const int MaxDebrisTicks = 3600;
    // 3D mapping of 45-degree top-slope sliding: acceleration along slope = g * sin*cos.
    private const float SlopeSlideAcceleration = 0.5f * GravityVoxelsPerTick;
    private const float MaxSlopeSlideVoxelsPerTick = 0.25f;
    /// <summary>Vanilla GetSandfallProjData damage for Sand/Ebonsand/Crimsand/Pearlsand/Silt/Slush.</summary>
    public const int FallingBlockDamage = 10;
    /// <summary>Vanilla WorldGen.KillTile damage for cracked dungeon brick debris projectiles.</summary>
    public const int CrackedBrickDebrisDamage = 20;
    public const float CrackedBrickDebrisInitialVelocityPxPerTick = 0.41f;
    private static readonly string[] HostileGroups =
        ["boss", "enemy", "lunar_enemy", "boss_minion"];

    public static readonly IReadOnlyCollection<string> FallingBlockIds = new[]
    {
        "Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand", "SiltBlock", "SlushBlock",
    };

    private static readonly HashSet<string> FallingBlockSet = new(FallingBlockIds, StringComparer.Ordinal);
    private static readonly HashSet<int> SandfallBlockedAboveTileIds =
        [21, 467, 88, 323, 80, 77, 26, 475, 470, 597];
    // Vanilla Projectile.AI_010 destroys these tiles while the falling block overlaps:
    // 185-187 small/large piles, 165 stalactite, 12 LifeCrystal, 665 LifeCrystalBoulder,
    // 639 ManaCrystal, 105 statues, 178 exposed gems. Only TileID 12 has a registered
    // plain voxel block in the current palette (LifeCrystalBlock).
    private static readonly HashSet<int> SandfallDestroyedTileIds =
        [12, 105, 165, 178, 185, 186, 187, 639, 665];
    private static readonly Dictionary<Main, FallingBlockSystem> Instances = new();

    private abstract class FallingBody
    {
        public Vector3I Cell;
        public float Velocity;
        // Vanilla Projectile.Update wet state for aiStyle 10 falling projectiles.
        public bool Wet;
        public int WetCount;
        public FluidType WetFluid = FluidType.None;
    }

    private sealed class FallingBlock : FallingBody
    {
        public string BlockId = string.Empty;
        public int ProjectileId;
        public int Model;
        public int TileId;
        public float Offset;
        public int Ticks;
        public MeshInstance3D? Visual;
        public bool HitPlayer;
        public readonly HashSet<ulong> HitEntities = new();
    }

    private sealed class DungeonDebris : FallingBody
    {
        public string BlockId = string.Empty;
        public int TileId;
        public int ProjectileId;
        public Vector3I SpawnCell;
        public float X;
        public float Y;
        public float VelocityX;
        public bool OnSlope;
        public Vector3I SlopeCell;
        public int SlopeShape;
        public int LocalAITicks;
        public int Frame;
        public float Scale = 1f;
        public float Rotation;
        public int Ticks;
        public MeshInstance3D? Visual;
    }

    public Main? MainScene { get; set; }
    public int ActiveFallCount => _falls.Count;
    public int TotalStartedFalls { get; private set; }
    public int TotalLandedFalls { get; private set; }
    public int TotalDroppedFalls { get; private set; }
    public int TotalDamageEvents { get; private set; }
    public int TotalWetEntries { get; private set; }
    public int TotalWetExits { get; private set; }
    public int TotalWetTicks { get; private set; }
    public int TotalSplashEvents { get; private set; }
    public int TotalSplashDustBursts { get; private set; }
    public int LastSplashDustId { get; private set; } = -1;
    public int TotalSandfallDestroyedBlocks { get; private set; }
    public int TotalSmoothedSlopes { get; private set; }
    public float LastFallVelocityVoxelsPerTick => _lastVelocity;
    public float LastMovementVelocityVoxelsPerTick => _lastMoveVelocity;
    public int ActiveDebrisCount => _debris.Count;
    public int TotalSpawnedDebris { get; private set; }
    public int TotalDebrisTileImpacts { get; private set; }
    public int TotalDebrisBrickBreaks { get; private set; }
    public int LastDebrisProjectileId { get; private set; } = -1;
    public int LastDebrisDustId { get; private set; } = -1;
    public Vector3I LastDebrisImpactCell { get; private set; }
    public float LastDebrisImpactX { get; private set; }
    public float LastDebrisImpactY { get; private set; }
    public float LastDebrisVelocityVoxelsPerTick => _lastDebrisVelocity;
    public float LastDebrisMoveVelocityVoxelsPerTick => _lastDebrisMoveVelocity;
    /// <summary>Test override for debris Kill Next(2) below cracked brick: -1 random, 0 break, 1 save.</summary>
    public int DebrisBelowBreakRollOverrideForTest { get; set; } = -1;

    private readonly List<FallingBlock> _falls = new();
    private readonly List<DungeonDebris> _debris = new();
    private readonly Dictionary<string, StandardMaterial3D> _materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Mesh> _meshes = new(StringComparer.Ordinal);
    private float _tickAccumulator;
    private float _lastVelocity;
    private float _lastMoveVelocity;
    private float _lastDebrisVelocity;
    private float _lastDebrisMoveVelocity;
    private bool _clearingCells;

    public const string SplashDustGroupName = "fluid_splash_dust";

    public static bool IsFallingBlockId(string? blockId) =>
        !string.IsNullOrEmpty(blockId) && FallingBlockSet.Contains(blockId);

    /// <summary>WorldGen.KillTile tile 481..483 -> projectile 736..738 mapping (-1 otherwise).</summary>
    public static int CrackedBrickDebrisProjectileId(int tileId) =>
        tileId is >= 481 and <= 483 ? tileId - 481 + 736 : -1;

    /// <summary>Projectile.Kill dust type-736+275 for debris 736..738 (-1 otherwise).</summary>
    public static int CrackedBrickDebrisDustId(int projectileId) =>
        projectileId is >= 736 and <= 738 ? projectileId - 736 + 275 : -1;

    /// <summary>Dungeon cracked brick item id for debris projectile 736..738.</summary>
    public static string CrackedBrickBlockIdForDebris(int projectileId) => projectileId switch
    {
        736 => "CrackedBlueBrick",
        737 => "CrackedGreenBrick",
        738 => "CrackedPinkBrick",
        _ => string.Empty,
    };

    /// <summary>Vanilla AI_010 disables tileCollide only on the first tick for 736..738.</summary>
    public static bool IsCrackedBrickDebrisProjectile(int projectileId) =>
        projectileId is >= 736 and <= 738;

    /// <summary>
    /// Vanilla Projectile.Update splash Dust IDs: water Dust.dustWater() default 33,
    /// lava 35, honey 152, shimmer 308 (each 10 puffs, scale 1.3, noGravity).
    /// </summary>
    public static int FluidSplashDustId(FluidType fluid) => fluid switch
    {
        FluidType.Water => 33,
        FluidType.Lava => 35,
        FluidType.Honey => 152,
        FluidType.Shimmer => 308,
        _ => -1,
    };

    /// <summary>Whether a falling block projectile destroys this model on overlap (AI_010).</summary>
    public static bool IsSandfallDestroyedModel(int model)
    {
        if (model <= 0) return false;
        string id = Blocks.Id(model);
        int tileId = Blocks.TileId(id);
        return tileId >= 0 && SandfallDestroyedTileIds.Contains(tileId);
    }

    /// <summary>
    /// Vanilla AI_010 also destroys placed tiles 105 (Statues) and 665 (LifeCrystalBoulder);
    /// in 3D these are floor-furniture nodes rather than voxel models.
    /// </summary>
    public static bool IsSandfallDestroyedPlacedFurniture(string? furnitureId) =>
        !string.IsNullOrEmpty(furnitureId) &&
        (furnitureId.EndsWith("Statue", StringComparison.Ordinal) ||
         furnitureId == "LifeCrystalBoulder");

    /// <summary>
    /// Vanilla AI_010 topSlope() branch: slopes 1/2 (BlockShape.Slope1=2 / Slope2=3)
    /// of non-platform blocks are smoothed to full cubes when a falling block hits them.
    /// </summary>
    public static bool IsSandfallSmoothedTopSlopeModel(int model)
    {
        if (model <= 0 || Blocks.IsPlatformModel(model)) return false;
        return Blocks.ShapeOf(model) is 2 or 3;
    }

    /// <summary>Get or lazily create the per-world falling block simulation node.</summary>
    public static FallingBlockSystem Ensure(Main main)
    {
        if (Instances.TryGetValue(main, out var existing) && GodotObject.IsInstanceValid(existing))
            return existing;
        var system = new FallingBlockSystem { Name = "FallingBlockSystem", MainScene = main };
        main.AddChild(system);
        Instances[main] = system;
        return system;
    }

    public static FallingBlockSystem? Find(Main main) =>
        Instances.TryGetValue(main, out var existing) && GodotObject.IsInstanceValid(existing)
            ? existing
            : null;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("falling_blocks");
    }

    public override void _ExitTree()
    {
        if (MainScene != null && Instances.TryGetValue(MainScene, out var current) && current == this)
            Instances.Remove(MainScene);
        base._ExitTree();
    }

    private bool IsAuthority =>
        MainScene?.Network is not { IsClient: true };

    public override void _PhysicsProcess(double delta)
    {
        if (MainScene?.Terrain == null) return;
        _tickAccumulator += (float)delta;
        int steps = 0;
        while (_tickAccumulator >= TickSeconds && steps++ < 8)
        {
            _tickAccumulator -= TickSeconds;
            StepTick();
        }
        if (_tickAccumulator > TickSeconds * 2f) _tickAccumulator = TickSeconds * 2f;
    }

    /// <summary>
    /// Deterministic fixed 60Hz tick advance for tests (matches _PhysicsProcess 1/60 tick).
    /// </summary>
    public void AdvanceTicksForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++) StepTick();
    }

    /// <summary>Open a tool and check for unsupported falling blocks at/above a changed cell.</summary>
    public void NotifyTerrainChanged(Vector3I changedCell)
    {
        if (MainScene?.Terrain == null) return;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        NotifyTerrainChanged(tool, changedCell);
    }

    /// <summary>
    /// Call after a voxel change at <paramref name="changedCell"/>. Checks the changed cell
    /// itself (placed falling block in air) and the contiguous falling-block column above.
    /// </summary>
    public void NotifyTerrainChanged(VoxelTool tool, Vector3I changedCell)
    {
        if (_clearingCells || !IsAuthority) return;
        if (MainScene?.Terrain == null || tool == null) return;
        Vector3I above = changedCell + Vector3I.Up;
        if (IsUnsupportedFallingAt(tool, above))
        {
            StartColumnFrom(tool, above);
            return;
        }
        // Removing a blocking tile above (e.g. CactusBlock) can unblock a falling tile below.
        Vector3I below = changedCell + Vector3I.Down;
        if (IsUnsupportedFallingAt(tool, below))
            StartColumnFrom(tool, below);
    }

    /// <summary>
    /// Call after a falling block is placed/replaced into the voxel grid. Checks the placed
    /// cell itself (sand placed in air immediately starts falling) and its upward column.
    /// </summary>
    public void NotifyPlacedBlock(VoxelTool tool, Vector3I cell)
    {
        if (_clearingCells || !IsAuthority) return;
        if (MainScene?.Terrain == null || tool == null) return;
        if (IsUnsupportedFallingAt(tool, cell))
            StartColumnFrom(tool, cell);
    }

    /// <summary>Logical voxel cell of an active falling entity (for deterministic tests).</summary>
    public Vector3I ActiveFallCellForTest(int index) =>
        index >= 0 && index < _falls.Count ? _falls[index].Cell : Vector3I.Zero;

    /// <summary>Visual/logical sub-cell fall offset in voxels (for deterministic tests).</summary>
    public float ActiveFallOffsetForTest(int index) =>
        index >= 0 && index < _falls.Count ? _falls[index].Offset : 0f;

    public bool ActiveFallWetForTest(int index) =>
        index >= 0 && index < _falls.Count && _falls[index].Wet;

    public Vector3I ActiveDebrisCellForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].Cell : Vector3I.Zero;

    public Vector3I ActiveDebrisSpawnCellForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].SpawnCell : Vector3I.Zero;

    public int ActiveDebrisProjectileIdForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].ProjectileId : -1;

    public int ActiveDebrisTileIdForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].TileId : -1;

    public string ActiveDebrisBlockIdForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].BlockId : string.Empty;

    public float ActiveDebrisVelocityVoxelsPerTickForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].Velocity : 0f;

    public float ActiveDebrisYForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].Y : 0f;

    public float ActiveDebrisXForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].X : 0f;

    public float ActiveDebrisVelocityXForTest(int index) =>
        index >= 0 && index < _debris.Count ? _debris[index].VelocityX : 0f;

    public bool ActiveDebrisOnSlopeForTest(int index) =>
        index >= 0 && index < _debris.Count && _debris[index].OnSlope;

    public bool ActiveDebrisWetForTest(int index) =>
        index >= 0 && index < _debris.Count && _debris[index].Wet;

    public static bool HasSupportBelow(VoxelTool tool, Vector3I cell)
    {
        int belowModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (belowModel <= 0) return false;
        // Vanilla falling projectiles do not fall through platforms and rest on any
        // solid tile (including half/sloped shapes in this 3D mapping).
        return Blocks.IsSolidModel(belowModel) || Blocks.IsPlatformModel(belowModel);
    }

    public static bool AllowsSandfallAbove(VoxelTool tool, Vector3I cell)
    {
        int aboveModel = (int)tool.GetVoxel(cell + Vector3I.Up);
        if (aboveModel <= 0) return true;
        string aboveId = Blocks.Id(aboveModel);
        int tileId = Blocks.TileId(aboveId);
        return !SandfallBlockedAboveTileIds.Contains(tileId);
    }

    private bool CanStartFallingAt(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (!IsFallingBlockId(blockId)) return false;
        return !HasSupportBelow(tool, cell) && AllowsSandfallAbove(tool, cell);
    }

    private bool IsUnsupportedFallingAt(VoxelTool tool, Vector3I cell) =>
        CanStartFallingAt(tool, cell);

    private void StartColumnFrom(VoxelTool tool, Vector3I firstCell)
    {
        var column = new List<(Vector3I Cell, int Model, string BlockId)>();
        Vector3I cursor = firstCell;
        while (true)
        {
            int model = (int)tool.GetVoxel(cursor);
            if (model <= 0) break;
            string blockId = Blocks.Id(model);
            if (!IsFallingBlockId(blockId)) break;
            if (!AllowsSandfallAbove(tool, cursor)) break;
            column.Add((cursor, model, blockId));
            cursor += Vector3I.Up;
            if (column.Count > 512) break;
        }
        if (column.Count == 0) return;

        _clearingCells = true;
        try
        {
            foreach (var (cell, model, blockId) in column)
            {
                ClearFallSourceCell(tool, cell);
                SpawnFallingEntity(cell, model, blockId);
            }
        }
        finally
        {
            _clearingCells = false;
        }
    }

    private void NotifyBlockChanged(Vector3I cell, int model)
    {
        MainScene?.MossSystem?.NotifyBlockChanged(cell, model);
        MainScene?.Trees?.NotifyBlockChanged(cell, model);
    }

    private void ClearFallSourceCell(VoxelTool tool, Vector3I cell)
    {
        if (MainScene == null) return;
        if (MainScene.Player != null && GodotObject.IsInstanceValid(MainScene.Player))
        {
            MainScene.Player.RemoveTerrainCellForFalling(tool, cell);
            return;
        }
        tool.SetVoxel(cell, 0);
        NotifyBlockChanged(cell, 0);
        MainScene.Persistence?.RecordVoxelEdit(cell, 0);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, 0);
    }

    private void SpawnFallingEntity(Vector3I cell, int model, string blockId)
    {
        if (MainScene?.Terrain == null) return;
        int tileId = Blocks.TileId(blockId);
        var fall = new FallingBlock
        {
            BlockId = blockId,
            ProjectileId = FallingBlockProjectileId(blockId),
            Model = model,
            TileId = tileId,
            Cell = cell,
            Offset = 0f,
            Velocity = 0f,
            Ticks = 0,
            Visual = CreateFallingVisual(blockId),
        };
        if (fall.Visual != null)
        {
            AddChild(fall.Visual);
            fall.Visual.GlobalPosition = MainScene.Terrain.ToGlobal(
                new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f));
        }
        _falls.Add(fall);
        TotalStartedFalls++;
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        MiningDust.Spawn(this, center, tileId, false, blockId);
    }

    /// <summary>Vanilla WorldGen.GetSandfallProjData tile-to-projectile ids for the six sandfall blocks.</summary>
    private static int FallingBlockProjectileId(string blockId) => blockId switch
    {
        "Sand" => 31,
        "EbonsandBlock" => 56,
        "CrimsandBlock" => 241,
        "Pearlsand" => 67,
        "SiltBlock" => 71,
        "SlushBlock" => 179,
        _ => 31,
    };

    private MeshInstance3D? CreateFallingVisual(string blockId)
    {
        var mesh = MeshFor(blockId);
        if (mesh == null) return null;
        return new MeshInstance3D
        {
            Name = $"FallingBlock_{blockId}",
            Mesh = mesh,
            MaterialOverride = MaterialFor(blockId),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private Mesh MeshFor(string blockId)
    {
        if (_meshes.TryGetValue(blockId, out var cached)) return cached;
        var mesh = new BoxMesh { Size = Vector3.One * Constants.BlockSize };
        _meshes[blockId] = mesh;
        return mesh;
    }

    private StandardMaterial3D MaterialFor(string blockId)
    {
        if (_materials.TryGetValue(blockId, out var cached)) return cached;
        Texture2D? texture = null;
        int tileId = Blocks.TileId(blockId);
        var source = LocalAssets.Image($"Tiles_{tileId}")?.GetImage();
        if (source != null && !source.IsEmpty())
        {
            if (source.IsCompressed()) source.Decompress();
            source.Convert(Image.Format.Rgba8);
            // Vanilla tile sheets are 18px cells; BlockPalette samples the 16x16 interior
            // of variant 0 at (18, 18). Match the voxel atlas texture for moving cubes.
            if (source.GetWidth() >= 34 && source.GetHeight() >= 34)
                source = source.GetRegion(new Rect2I(18, 18, 16, 16));
            texture = ImageTexture.CreateFromImage(source);
        }
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Back,
            AlbedoColor = texture != null ? Colors.White : new Color("eacc83"),
        };
        _materials[blockId] = material;
        return material;
    }

    private void UpdateVisual(FallingBlock fall)
    {
        if (fall.Visual == null || !GodotObject.IsInstanceValid(fall.Visual) ||
            MainScene?.Terrain == null)
            return;
        fall.Visual.GlobalPosition = MainScene.Terrain.ToGlobal(FallLocalCenter(fall));
    }

    private static Vector3 FallLocalCenter(FallingBlock fall) => new(
        fall.Cell.X + 0.5f,
        fall.Cell.Y + 0.5f - fall.Offset,
        fall.Cell.Z + 0.5f);

    /// <summary>
    /// Vanilla Projectile.Update liquid transition for falling blocks (WetCollision +
    /// wetCount=10): splash on dry->wet and wet->dry while not in a cooldown; lava, honey,
    /// water and shimmer all count as wet. Shimmer's Projectile.Shimmer returns early for
    /// hostile aiStyle 10, so falling blocks simply sink through it.
    /// </summary>
    private void UpdateFallFluidState(FallingBody fall, Vector3 localCenter)
    {
        Vector3 worldCenter = MainScene.Terrain!.ToGlobal(localCenter);
        FluidType fluid = MainScene.FluidSystem?.GetFluidAt(worldCenter) ?? FluidType.None;
        bool wetNow = fluid != FluidType.None;
        if (wetNow)
        {
            if (!fall.Wet && fall.WetCount == 0)
            {
                TotalWetEntries++;
                fall.WetFluid = fluid;
                PlayFallSplash(worldCenter, fluid);
            }
            else
            {
                fall.WetFluid = fluid;
            }
            fall.Wet = true;
        }
        else
        {
            if (fall.Wet)
            {
                FluidType exitedFluid = fall.WetFluid;
                fall.Wet = false;
                fall.WetFluid = FluidType.None;
                if (fall.WetCount == 0)
                {
                    fall.WetCount = 10;
                    TotalWetExits++;
                    PlayFallSplash(worldCenter, exitedFluid);
                }
            }
        }
        if (fall.WetCount > 0) fall.WetCount--;
    }

    private void PlayFallSplash(Vector3 worldCenter, FluidType fluid)
    {
        TotalSplashEvents++;
        SoundManager.PlaySplash(worldCenter);
        int dustId = FluidSplashDustId(fluid);
        if (dustId < 0 || MainScene == null) return;
        TotalSplashDustBursts++;
        LastSplashDustId = dustId;
        // Vanilla Projectile.Update spawns 10 puffs over a 16x24px box with scale 1.3,
        // noGravity, upward velocity bias, and water splash dustWater() default ID 33.
        VanillaDustBurst.Spawn(this, worldCenter, dustId, 10,
            speed: fluid == FluidType.Lava ? 1.15f : 1.8f,
            spread: Constants.BlockSize * 0.5f,
            duration: 0.55f,
            scale: 1.3f,
            group: SplashDustGroupName,
            noGravity: true);
    }

    private void StepTick()
    {
        if (MainScene?.Terrain == null || (_falls.Count == 0 && _debris.Count == 0)) return;
        List<Vector3I>? debrisBreaks = null;
        using (var tool = MainScene.Terrain.GetVoxelTool())
        {
            if (tool == null) return;
            // Lowest falling blocks settle first so a column stacks without upper entities
            // slipping into the cell just occupied by a lower landed block.
            _falls.Sort((a, b) => b.Cell.Y.CompareTo(a.Cell.Y));
            for (int i = _falls.Count - 1; i >= 0; i--)
            {
                var fall = _falls[i];
                float previousVelocity = fall.Velocity;
                UpdateFallFluidState(fall, FallLocalCenter(fall));
                fall.Velocity = Math.Min(MaxFallVoxelsPerTick, fall.Velocity + GravityVoxelsPerTick);
                _lastVelocity = fall.Velocity;
                // Vanilla Projectile.Update captures wetVelocity before AI_010 gravity and
                // HandleMovement's aiStyle==10 branch does not apply the generic wet drag
                // multiplier: while wet the 3D block moves with the previous tick's velocity
                // (one-tick gravity lag) instead of halving speed.
                float moveVelocity = fall.Wet ? previousVelocity : fall.Velocity;
                _lastMoveVelocity = moveVelocity;
                if (fall.Wet) TotalWetTicks++;
                fall.Offset += moveVelocity;
                bool blocked = false;
                bool dropForBounds = false;
                while (fall.Offset >= 1f)
                {
                    Vector3I nextCell = fall.Cell + Vector3I.Down;
                    int nextModel = (int)tool.GetVoxel(nextCell);
                    if (nextModel == 0)
                    {
                        TryDestroySandfallPlacedFurniture(nextCell);
                        fall.Cell = nextCell;
                        fall.Offset -= 1f;
                        if (fall.Cell.Y < MinWorldY)
                        {
                            dropForBounds = true;
                            break;
                        }
                    }
                    else if (Blocks.IsCuttableModel(nextModel))
                    {
                        // Falling blocks cut through vanilla cutout plants (tileCut) without
                        // mutating the active list while StepTick is iterating.
                        tool.SetVoxel(nextCell, 0);
                        NotifyBlockChanged(nextCell, 0);
                        MainScene.MiningSystem?.ClearBlockDamage(nextCell);
                        MainScene.Persistence?.RecordVoxelEdit(nextCell, 0);
                        MainScene.Network?.NotifyLocalVoxelEdit(nextCell, 0);
                        fall.Cell = nextCell;
                        fall.Offset -= 1f;
                    }
                    else if (IsSandfallDestroyedModel(nextModel))
                    {
                        // Vanilla AI_010 calls WorldGen.KillTile on LifeCrystal and other
                        // breakable tiles instead of stopping above them; the block breaks
                        // and drops its item while the falling block continues through.
                        BreakSandfallDestroyedBlock(tool, nextCell, nextModel);
                        fall.Cell = nextCell;
                        fall.Offset -= 1f;
                    }
                    else if (IsSandfallSmoothedTopSlopeModel(nextModel))
                    {
                        // Vanilla AI_010 topSlope: Smooth the support to a full block and let
                        // the falling block settle above it (position.Y -= 16 in 2D).
                        SmoothTopSlopeBlock(tool, nextCell, nextModel);
                        blocked = true;
                        break;
                    }
                    else
                    {
                        blocked = true;
                        break;
                    }
                }
                if (dropForBounds)
                {
                    DropFallingEntity(fall, tool);
                    RemoveFallAt(i);
                    continue;
                }
                fall.Ticks++;
                if (blocked)
                {
                    ApplyFallingCollisionDamage(fall,
                        new Vector3(fall.Cell.X + 0.5f, fall.Cell.Y + 0.5f, fall.Cell.Z + 0.5f));
                    LandFallingEntity(fall, tool);
                    RemoveFallAt(i);
                    continue;
                }
                var center = FallLocalCenter(fall);
                ApplyFallingCollisionDamage(fall, center);
                if (fall.Ticks >= MaxFallTicks)
                {
                    DropFallingEntity(fall, tool);
                    RemoveFallAt(i);
                    continue;
                }
                UpdateVisual(fall);
            }
            StepDebrisTick(tool, ref debrisBreaks);
        }
        if (debrisBreaks != null && MainScene?.Player is { } player &&
            GodotObject.IsInstanceValid(player))
        {
            foreach (Vector3I cell in debrisBreaks)
            {
                if (player.BreakCrackedBrickFromDebris(cell))
                    TotalDebrisBrickBreaks++;
            }
        }
    }

    private void SmoothTopSlopeBlock(VoxelTool tool, Vector3I cell, int model)
    {
        if (MainScene?.Terrain == null) return;
        string blockId = Blocks.Id(model);
        int fullModel = Blocks.Model(blockId);
        if (fullModel <= 0) return;
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        tool.SetVoxel(cell, (ulong)fullModel);
        NotifyBlockChanged(cell, fullModel);
        MainScene.MiningSystem?.ClearBlockDamage(cell);
        PlacedHouseItem.SupportChanged(MainScene, cell, fullModel);
        PlacedHouseItem.CrateSupportChanged(MainScene, cell);
        PlacedHouseItem.FloorSupportChanged(MainScene, cell);
        MainScene.Persistence?.RecordVoxelEdit(cell, fullModel);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, fullModel);
        // WorldGen.SlopeTile plays the tile hit sound and KillTile(fail, effectOnly) dust.
        int tileId = Blocks.TileId(blockId);
        SoundManager.PlayTileImpact(tileId, false, center);
        MiningDust.Spawn(this, center, tileId, false, blockId);
        TotalSmoothedSlopes++;
    }

    private bool TryDestroySandfallPlacedFurniture(Vector3I cell)
    {
        if (MainScene?.GetTree() == null) return false;
        PlacedHouseItem? item = PlacedHouseItem.FloorAt(MainScene, cell);
        if (item == null || item.IsQueuedForDeletion() ||
            !IsSandfallDestroyedPlacedFurniture(item.FurnitureId)) return false;
        string furnitureId = item.FurnitureId;
        int tileId = furnitureId == "LifeCrystalBoulder" ? 665 : 105;
        Vector3 center = MainScene.Terrain!.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        MainScene.MiningSystem?.ClearFurnitureDamage(item.VoxelPos, furnitureId);
        if (!item.TakeFloorModel(MainScene)) return false;
        SoundManager.PlayTileImpact(tileId, true, center);
        MiningDust.Spawn(this, center, tileId, true, furnitureId);
        TotalSandfallDestroyedBlocks++;
        return true;
    }

    private void BreakSandfallDestroyedBlock(VoxelTool tool, Vector3I cell, int model)
    {
        if (MainScene?.Terrain == null) return;
        string blockId = Blocks.Id(model);
        int tileId = Blocks.TileId(blockId);
        if (blockId == WildLifeCrystalBlockRules.BlockId)
        {
            BreakSandfallLifeCrystal(tool, cell, model, blockId, tileId);
            return;
        }
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        tool.SetVoxel(cell, 0);
        NotifyBlockChanged(cell, 0);
        MainScene.MiningSystem?.ClearBlockDamage(cell);
        MainScene.Persistence?.RecordVoxelEdit(cell, 0);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, 0);
        SoundManager.PlayTileImpact(tileId, true, center);
        MiningDust.Spawn(this, center, tileId, true, blockId);
        string? dropId = Blocks.DropItemId(blockId);
        if (!string.IsNullOrEmpty(dropId))
            MainScene.SpawnManager?.SpawnDroppedItem(dropId, 1, center);
        TotalSandfallDestroyedBlocks++;
    }

    private void BreakSandfallLifeCrystal(VoxelTool tool, Vector3I cell, int model,
        string blockId, int tileId)
    {
        if (MainScene?.Terrain == null) return;
        var cells = new List<Vector3I>();
        WildLifeCrystalBlockRules.CollectNearbyCrystalCells(tool, cell, cells);
        Vector3I anchor = WildLifeCrystalBlockRules.FindAnchor(tool, cell, cells);
        if (cells.Count == 0) cells.Add(cell);
        foreach (Vector3I target in cells)
        {
            tool.SetVoxel(target, 0);
            NotifyBlockChanged(target, 0);
            MainScene.MiningSystem?.ClearBlockDamage(target);
            MainScene.Persistence?.RecordVoxelEdit(target, 0);
            MainScene.Network?.NotifyLocalVoxelEdit(target, 0);
        }
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)anchor + new Vector3(1f, 1f, 0.5f));
        SoundManager.PlayTileImpact(tileId, true, center);
        MiningDust.Spawn(this, center, tileId, true, blockId);
        string? dropId = Blocks.DropItemId(blockId);
        if (!string.IsNullOrEmpty(dropId))
            MainScene.SpawnManager?.SpawnDroppedItem(dropId, 1, center);
        TotalSandfallDestroyedBlocks++;
    }

    private void LandFallingEntity(FallingBlock fall, VoxelTool tool)
    {
        if (MainScene?.Terrain == null) return;
        int current = (int)tool.GetVoxel(fall.Cell);
        if (current != 0)
        {
            DropFallingEntity(fall, tool);
            return;
        }
        tool.SetVoxel(fall.Cell, (ulong)fall.Model);
        NotifyBlockChanged(fall.Cell, fall.Model);
        MainScene.MiningSystem?.ClearBlockDamage(fall.Cell);
        MainScene.Persistence?.RecordVoxelEdit(fall.Cell, fall.Model);
        MainScene.Network?.NotifyLocalVoxelEdit(fall.Cell, fall.Model);
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)fall.Cell + Vector3.One * 0.5f);
        // A landed solid block displaces simulated liquid in its cell (vanilla PlaceTile
        // into liquid); FluidSystem also prunes it on the next simulation tick.
        if (MainScene.FluidSystem != null &&
            MainScene.FluidSystem.GetSimulationLevelAt(center) > 0)
            MainScene.FluidSystem.ConsumeSimulationAt(center);
        SoundManager.PlayTileImpact(fall.TileId, true, center);
        MiningDust.Spawn(this, center, fall.TileId, true, fall.BlockId);
        TotalLandedFalls++;
    }

    private void DropFallingEntity(FallingBlock fall, VoxelTool tool)
    {
        if (MainScene?.Terrain == null) return;
        string dropId = Blocks.DropItemId(fall.BlockId) ?? fall.BlockId;
        Vector3 local = new(fall.Cell.X + 0.5f, fall.Cell.Y + 0.5f - Math.Min(fall.Offset, 0.95f), fall.Cell.Z + 0.5f);
        Vector3 world = MainScene.Terrain.ToGlobal(local);
        if (!string.IsNullOrEmpty(dropId))
            MainScene.SpawnManager?.SpawnDroppedItem(dropId, 1, world);
        TotalDroppedFalls++;
    }

    private void RemoveFallAt(int index)
    {
        var fall = _falls[index];
        _falls.RemoveAt(index);
        if (fall.Visual != null && GodotObject.IsInstanceValid(fall.Visual))
        {
            if (fall.Visual.GetParent() == this) RemoveChild(fall.Visual);
            fall.Visual.QueueFree();
        }
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile cracked brick projectile spawn: tile 481..483 becomes
    /// projectile 736..738 at cell center with velocity (0, 0.41 px/tick), damage 20 and
    /// AI_010 gravity. It is a non-friendly/non-hostile debris projectile: it does not
    /// damage players/NPCs and dies on colliding with a solid tile, playing Item_127 and
    /// 3 dust puffs (275/276/277), then 50% breaks a cracked brick directly below it.
    /// </summary>
    public void SpawnCrackedBrickDebris(Vector3I cell, int tileId) =>
        SpawnCrackedBrickDebrisInternal(cell, tileId, networkVisualOnly: false);

    /// <summary>Client-side visual-only spawn from host debris projectile RPC.</summary>
    public void SpawnNetworkCrackedBrickDebris(Vector3I cell, int tileId) =>
        SpawnCrackedBrickDebrisInternal(cell, tileId, networkVisualOnly: true);

    private void SpawnCrackedBrickDebrisInternal(Vector3I cell, int tileId, bool networkVisualOnly)
    {
        int projectileId = CrackedBrickDebrisProjectileId(tileId);
        if (projectileId < 0 || MainScene?.Terrain == null) return;
        if (!networkVisualOnly && !IsAuthority) return;
        string blockId = CrackedBrickBlockIdForDebris(projectileId);
        if (string.IsNullOrEmpty(blockId)) return;
        var debris = new DungeonDebris
        {
            BlockId = blockId,
            TileId = tileId,
            ProjectileId = projectileId,
            Cell = cell,
            SpawnCell = cell,
            X = cell.X + 0.5f,
            Y = cell.Y + 0.5f,
            Velocity = CrackedBrickDebrisInitialVelocityVoxelsPerTick,
            Visual = CreateDebrisVisual(blockId),
        };
        if (debris.Visual != null)
        {
            AddChild(debris.Visual);
            UpdateDebrisVisual(debris);
        }
        _debris.Add(debris);
        TotalSpawnedDebris++;
        LastDebrisProjectileId = projectileId;
        if (!networkVisualOnly)
            MainScene.Network?.NotifyHostCrackedBrickDebrisSpawned(cell, tileId);
    }

    private MeshInstance3D? CreateDebrisVisual(string blockId)
    {
        var mesh = MeshFor(blockId);
        if (mesh == null) return null;
        return new MeshInstance3D
        {
            Name = $"CrackedBrickDebris_{blockId}",
            Mesh = mesh,
            MaterialOverride = MaterialFor(blockId),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private void UpdateDebrisVisual(DungeonDebris debris)
    {
        if (debris.Visual == null || !GodotObject.IsInstanceValid(debris.Visual) ||
            MainScene?.Terrain == null)
            return;
        debris.Visual.GlobalPosition = MainScene.Terrain.ToGlobal(DebrisLocalCenter(debris));
        debris.Visual.Scale = Vector3.One * (DebrisSizeVoxels * debris.Scale);
        debris.Visual.Rotation = new Vector3(0f, 0f, debris.Rotation);
    }

    private static Vector3 DebrisLocalCenter(DungeonDebris debris) =>
        new(debris.X, debris.Y, debris.Cell.Z + 0.5f);

    private static bool IsDebrisBlockingModel(int model)
    {
        if (model <= 0) return false;
        // Projectile 736..738 is not in FallingBlockDoesNotFallThroughPlatforms, so
        // HandleMovement passes fallThrough/fall2=true and platforms never block it.
        if (Blocks.IsPlatformModel(model)) return false;
        return Blocks.IsSolidModel(model);
    }

    private static float SlopeContactHeight(DungeonDebris debris, Vector3I slopeCell, int shape)
    {
        float edge = shape == 2
            ? debris.X - DebrisHalfSizeVoxels
            : debris.X + DebrisHalfSizeVoxels;
        float local = Math.Clamp(edge - slopeCell.X, 0f, 1f);
        return slopeCell.Y + (shape == 2 ? 1f - local : local);
    }

    private static void SnapDebrisToSlope(DungeonDebris debris)
    {
        float top = SlopeContactHeight(debris, debris.SlopeCell, debris.SlopeShape);
        debris.Y = top + DebrisHalfSizeVoxels;
        debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
    }

    private static bool DebrisFootprintBlocked(VoxelTool tool, DungeonDebris debris,
        float testX, float testY, Vector3I? ignoreCell = null)
    {
        int minCellX = Mathf.FloorToInt(testX - DebrisHalfSizeVoxels + 0.0001f);
        int maxCellX = Mathf.FloorToInt(testX + DebrisHalfSizeVoxels - 0.0001f);
        int minCellY = Mathf.FloorToInt(testY - DebrisHalfSizeVoxels + 0.0001f);
        int maxCellY = Mathf.FloorToInt(testY + DebrisHalfSizeVoxels - 0.0001f);
        for (int cx = minCellX; cx <= maxCellX; cx++)
            for (int cy = minCellY; cy <= maxCellY; cy++)
            {
                var cell = new Vector3I(cx, cy, debris.Cell.Z);
                if (ignoreCell.HasValue && cell == ignoreCell.Value) continue;
                int model = (int)tool.GetVoxel(cell);
                if (IsDebrisBlockingModel(model)) return true;
            }
        return false;
    }

    private static bool StepDebrisOnSlope(VoxelTool tool, DungeonDebris debris)
    {
        float direction = debris.SlopeShape == 2 ? 1f : -1f;
        debris.VelocityX = Math.Clamp(
            debris.VelocityX + direction * SlopeSlideAcceleration,
            -MaxSlopeSlideVoxelsPerTick, MaxSlopeSlideVoxelsPerTick);
        float candidateX = debris.X + debris.VelocityX;
        float edge = debris.SlopeShape == 2
            ? candidateX - DebrisHalfSizeVoxels
            : candidateX + DebrisHalfSizeVoxels;
        bool stillOnSlope = debris.SlopeShape == 2
            ? edge < debris.SlopeCell.X + 1f
            : edge > debris.SlopeCell.X;
        if (stillOnSlope)
        {
            float local = Math.Clamp(edge - debris.SlopeCell.X, 0f, 1f);
            float top = debris.SlopeCell.Y + (debris.SlopeShape == 2 ? 1f - local : local);
            debris.X = candidateX;
            debris.Y = top + DebrisHalfSizeVoxels;
            debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
            debris.Velocity = 0f;
            if (DebrisFootprintBlocked(tool, debris, debris.X, debris.Y, debris.SlopeCell))
                return true;
            debris.Ticks++;
            return false;
        }
        // Leave the wedge at its low edge (height 0), preserving horizontal velocity,
        // then continue in free fall while still colliding with side walls.
        debris.X = debris.SlopeShape == 2
            ? debris.SlopeCell.X + 1f + DebrisHalfSizeVoxels
            : debris.SlopeCell.X - DebrisHalfSizeVoxels;
        debris.Y = debris.SlopeCell.Y + DebrisHalfSizeVoxels;
        debris.Velocity = 0f;
        debris.OnSlope = false;
        debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
        if (DebrisFootprintBlocked(tool, debris, debris.X, debris.Y, debris.SlopeCell))
            return true;
        debris.Ticks++;
        return false;
    }

    private void StepDebrisTick(VoxelTool tool, ref List<Vector3I>? pendingBreaks)
    {
        for (int i = _debris.Count - 1; i >= 0; i--)
        {
            var debris = _debris[i];
            if (debris.LocalAITicks == 0)
            {
                debris.Frame = GD.RandRange(0, 2);
                debris.Scale = 1f - GD.RandRange(0, 29) * 0.01f;
            }
            debris.LocalAITicks++;
            if (debris.OnSlope)
            {
                bool slopeSideHit = StepDebrisOnSlope(tool, debris);
                if (slopeSideHit || debris.Ticks >= MaxDebrisTicks || debris.Y < MinWorldY)
                {
                    UpdateDebrisVisual(debris);
                    KillDebrisOnTile(tool, debris, ref pendingBreaks);
                    RemoveDebrisAt(i);
                    continue;
                }
                UpdateDebrisVisual(debris);
                continue;
            }

            float previousVelocity = debris.Velocity;
            UpdateFallFluidState(debris, DebrisLocalCenter(debris));
            debris.Velocity = Math.Min(MaxFallVoxelsPerTick, debris.Velocity + GravityVoxelsPerTick);
            _lastDebrisVelocity = debris.Velocity;
            float moveVelocity = debris.Wet ? previousVelocity : debris.Velocity;
            _lastDebrisMoveVelocity = moveVelocity;
            if (debris.Wet) TotalWetTicks++;
            if (debris.Frame == 0) debris.Rotation -= 0.1f;
            else if (debris.Frame == 1) debris.Rotation += 0.1f;
            else debris.Rotation += 0.15f;

            float candidateX = debris.X + debris.VelocityX;
            float newY = debris.Y - moveVelocity;
            float oldBottom = debris.Y - DebrisHalfSizeVoxels;
            float newBottom = newY - DebrisHalfSizeVoxels;
            float newTop = newY + DebrisHalfSizeVoxels;
            int minCellX = Mathf.FloorToInt(candidateX - DebrisHalfSizeVoxels + 0.0001f);
            int maxCellX = Mathf.FloorToInt(candidateX + DebrisHalfSizeVoxels - 0.0001f);
            int minCellY = Mathf.FloorToInt(newBottom);
            int maxCellY = Mathf.FloorToInt(newTop);
            float? blockingTop = null;
            int blockingShape = 0;
            Vector3I blockingCell = default;
            bool sideBlocked = false;
            for (int cellX = minCellX; cellX <= maxCellX && !sideBlocked; cellX++)
            {
                for (int cellY = minCellY; cellY <= maxCellY; cellY++)
                {
                    var probe = new Vector3I(cellX, cellY, debris.Cell.Z);
                    int model = (int)tool.GetVoxel(probe);
                    if (!IsDebrisBlockingModel(model)) continue;
                    float top = DebrisBlockingTop(cellY, model);
                    if (top > oldBottom + 0.0001f)
                    {
                        // Horizontal footprint entered the side/ceiling of a solid cell.
                        sideBlocked = true;
                        break;
                    }
                    if (blockingTop == null || top > blockingTop.Value)
                    {
                        blockingTop = top;
                        blockingShape = Blocks.ShapeOf(model);
                        blockingCell = probe;
                    }
                }
            }

            if (sideBlocked)
            {
                debris.X = candidateX;
                debris.Y = newY;
                debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
                UpdateDebrisVisual(debris);
                KillDebrisOnTile(tool, debris, ref pendingBreaks);
                RemoveDebrisAt(i);
                continue;
            }

            if (blockingTop.HasValue && blockingShape is 2 or 3 && debris.Velocity > 0f)
            {
                // Top-slope contact: slide along the 45-degree wedge instead of dying.
                debris.X = candidateX;
                debris.OnSlope = true;
                debris.SlopeCell = blockingCell;
                debris.SlopeShape = blockingShape;
                debris.Velocity = 0f;
                debris.VelocityX = 0f;
                SnapDebrisToSlope(debris);
                debris.Ticks++;
                if (debris.Ticks >= MaxDebrisTicks)
                {
                    KillDebrisOnTile(tool, debris, ref pendingBreaks);
                    RemoveDebrisAt(i);
                    continue;
                }
                UpdateDebrisVisual(debris);
                continue;
            }

            if (blockingTop.HasValue)
            {
                float clampedY = blockingTop.Value + DebrisHalfSizeVoxels;
                if (clampedY > debris.Y) clampedY = debris.Y;
                debris.X = candidateX;
                debris.Y = clampedY;
                debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
                UpdateDebrisVisual(debris);
                KillDebrisOnTile(tool, debris, ref pendingBreaks);
                RemoveDebrisAt(i);
                continue;
            }

            debris.X = candidateX;
            debris.Y = newY;
            debris.Cell = new Vector3I(Mathf.FloorToInt(debris.X), Mathf.FloorToInt(debris.Y), debris.Cell.Z);
            debris.Ticks++;
            if (debris.Ticks >= MaxDebrisTicks || debris.Cell.Y < MinWorldY)
            {
                KillDebrisOnTile(tool, debris, ref pendingBreaks);
                RemoveDebrisAt(i);
                continue;
            }
            UpdateDebrisVisual(debris);
        }
    }

    /// <summary>
    /// Highest solid surface under the centered 10px debris footprint for a 3D block shape:
    /// half brick +0.5; top slope wedges (shape 2/3) peak at footprint edge
    /// 0.5 + 5/16 = 13/16 (not the full cube top); bottom slope wedges (4/5) keep full top.
    /// </summary>
    private static float DebrisBlockingTop(int cellY, int model)
    {
        int shape = Blocks.ShapeOf(model);
        if (shape == 1) return cellY + 0.5f;
        if (shape is 2 or 3) return cellY + 0.5f + DebrisHalfSizeVoxels;
        return cellY + 1f;
    }

    private void KillDebrisOnTile(VoxelTool tool, DungeonDebris debris,
        ref List<Vector3I>? pendingBreaks)
    {
        if (MainScene?.Terrain == null) return;
        LastDebrisImpactCell = new Vector3I(debris.Cell.X, Mathf.FloorToInt(debris.Y), debris.Cell.Z);
        LastDebrisImpactX = debris.X;
        LastDebrisImpactY = debris.Y;
        Vector3 worldCenter = MainScene.Terrain.ToGlobal(DebrisLocalCenter(debris));
        SoundManager.PlayLegacyNamedCue("Item_127", worldCenter);
        int dustId = CrackedBrickDebrisDustId(debris.ProjectileId);
        if (dustId >= 0)
        {
            LastDebrisDustId = dustId;
            VanillaDustBurst.Spawn(this, worldCenter, dustId, 3,
                speed: 1.35f, spread: Constants.BlockSize * 0.5f, duration: 0.55f,
                scale: 1f, group: MiningDust.GroupName, noGravity: false);
        }
        TotalDebrisTileImpacts++;
        var below = new Vector3I(debris.Cell.X, Mathf.FloorToInt(debris.Y) - 1, debris.Cell.Z);
        int belowModel = (int)tool.GetVoxel(below);
        if (belowModel <= 0) return;
        string belowId = Blocks.Id(belowModel);
        if (!Blocks.IsCrackedDungeonBrick(belowId)) return;
        bool breaks = DebrisBelowBreakRollOverrideForTest >= 0
            ? DebrisBelowBreakRollOverrideForTest == 0
            : GD.RandRange(0, 1) == 0;
        // Clients mirror the visual projectile only; host-authoritative tile edits
        // and recursive debris spawns arrive separately.
        if (breaks && IsAuthority) (pendingBreaks ??= new()).Add(below);
    }

    public readonly record struct DebrisSnapshot(
        int CellX, int CellY, int CellZ,
        int SpawnX, int SpawnY, int SpawnZ,
        int TileId, float X, float Y, float Velocity, float VelocityX,
        int Ticks, int LocalAITicks, int Frame, float Scale, float Rotation,
        bool Wet, int WetCount, int WetFluid,
        bool OnSlope, int SlopeX, int SlopeY, int SlopeZ, int SlopeShape);

    public List<DebrisSnapshot> ExportDebrisSnapshots()
    {
        var result = new List<DebrisSnapshot>(_debris.Count);
        foreach (var d in _debris)
        {
            result.Add(new DebrisSnapshot(
                d.Cell.X, d.Cell.Y, d.Cell.Z,
                d.SpawnCell.X, d.SpawnCell.Y, d.SpawnCell.Z,
                d.TileId, d.X, d.Y, d.Velocity, d.VelocityX,
                d.Ticks, d.LocalAITicks, d.Frame, d.Scale, d.Rotation,
                d.Wet, d.WetCount, (int)d.WetFluid,
                d.OnSlope, d.SlopeCell.X, d.SlopeCell.Y, d.SlopeCell.Z, d.SlopeShape));
        }
        return result;
    }

    /// <summary>Clear transient client visual debris before applying a full late-join snapshot.</summary>
    public void ClearNetworkDebris()
    {
        for (int i = _debris.Count - 1; i >= 0; i--) RemoveDebrisAt(i);
    }

    public void RestoreNetworkDebris(DebrisSnapshot snapshot)
    {
        if (MainScene?.Terrain == null) return;
        int projectileId = CrackedBrickDebrisProjectileId(snapshot.TileId);
        if (projectileId < 0 || !float.IsFinite(snapshot.X) || !float.IsFinite(snapshot.Y) ||
            !float.IsFinite(snapshot.Velocity) || !float.IsFinite(snapshot.VelocityX) ||
            !float.IsFinite(snapshot.Scale) || !float.IsFinite(snapshot.Rotation))
            return;
        string blockId = CrackedBrickBlockIdForDebris(projectileId);
        if (string.IsNullOrEmpty(blockId)) return;
        var cell = new Vector3I(snapshot.CellX, snapshot.CellY, snapshot.CellZ);
        var spawnCell = new Vector3I(snapshot.SpawnX, snapshot.SpawnY, snapshot.SpawnZ);
        var debris = new DungeonDebris
        {
            BlockId = blockId,
            TileId = snapshot.TileId,
            ProjectileId = projectileId,
            Cell = cell,
            SpawnCell = spawnCell,
            X = snapshot.X,
            Y = snapshot.Y,
            Velocity = Math.Clamp(snapshot.Velocity, 0f, MaxFallVoxelsPerTick),
            VelocityX = Math.Clamp(snapshot.VelocityX,
                -MaxSlopeSlideVoxelsPerTick, MaxSlopeSlideVoxelsPerTick),
            OnSlope = snapshot.OnSlope && snapshot.SlopeShape is 2 or 3,
            SlopeCell = new Vector3I(snapshot.SlopeX, snapshot.SlopeY, snapshot.SlopeZ),
            SlopeShape = snapshot.OnSlope && snapshot.SlopeShape is 2 or 3 ? snapshot.SlopeShape : 0,
            Ticks = Math.Max(0, snapshot.Ticks),
            LocalAITicks = Math.Max(0, snapshot.LocalAITicks),
            Frame = Math.Clamp(snapshot.Frame, 0, 2),
            Scale = Math.Clamp(snapshot.Scale, 0.7f, 1f),
            Rotation = snapshot.Rotation,
            Wet = snapshot.Wet,
            WetCount = Math.Max(0, snapshot.WetCount),
            WetFluid = (FluidType)Math.Clamp(snapshot.WetFluid, 0, 4),
            Visual = CreateDebrisVisual(blockId),
        };
        if (debris.Visual != null)
        {
            AddChild(debris.Visual);
            UpdateDebrisVisual(debris);
        }
        _debris.Add(debris);
        TotalSpawnedDebris++;
        LastDebrisProjectileId = projectileId;
    }

    private void RemoveDebrisAt(int index)
    {
        var debris = _debris[index];
        _debris.RemoveAt(index);
        if (debris.Visual != null && GodotObject.IsInstanceValid(debris.Visual))
        {
            if (debris.Visual.GetParent() == this) RemoveChild(debris.Visual);
            debris.Visual.QueueFree();
        }
    }

    private void ApplyFallingCollisionDamage(FallingBlock fall, Vector3 localCenter)
    {
        if (MainScene?.Terrain == null) return;
        Vector3 worldCenter = MainScene.Terrain.ToGlobal(localCenter);
        float cubeHalf = Constants.BlockSize * 0.5f;

        var player = MainScene.Player;
        if (!fall.HitPlayer && player != null && GodotObject.IsInstanceValid(player) && !player.IsDead)
        {
            if (OverlapsPlayer(player, worldCenter, cubeHalf))
            {
                fall.HitPlayer = true;
                TotalDamageEvents++;
                player.TakeDamage(FallingBlockDamage, Vector3.Down, 1.5f, DamageType.Contact,
                    VanillaDeathMessages.ForProjectileId(fall.ProjectileId));
            }
        }

        if (GetTree() == null) return;
        foreach (string group in HostileGroups)
        {
            foreach (Node node in GetTree().GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                ulong id = entity.GetInstanceId();
                if (fall.HitEntities.Contains(id)) continue;
                if (!OverlapsEntity(entity, worldCenter, cubeHalf)) continue;
                fall.HitEntities.Add(id);
                TotalDamageEvents++;
                entity.TakeDamage(FallingBlockDamage, Vector3.Down, 2f, DamageType.Contact);
            }
        }
    }

    private static bool OverlapsPlayer(Player player, Vector3 cubeCenter, float cubeHalf)
    {
        var shapeNode = player.BodyShape;
        float radius = 0.45f;
        float halfHeight = player.FeetOffsetY;
        Vector3 center = player.GlobalPosition;
        if (shapeNode != null && GodotObject.IsInstanceValid(shapeNode))
        {
            center = shapeNode.GlobalPosition;
            if (shapeNode.Shape is CapsuleShape3D capsule)
            {
                radius = capsule.Radius;
                halfHeight = capsule.Height * 0.5f;
            }
        }
        return OverlapsAabb(cubeCenter, cubeHalf, center, new Vector3(radius, halfHeight, radius));
    }

    private static bool OverlapsEntity(Entity entity, Vector3 cubeCenter, float cubeHalf)
    {
        Vector3 center = entity.GlobalPosition;
        Vector3 half = new(0.45f, 0.75f, 0.45f);
        var collider = entity.HitCollider;
        if (collider != null && GodotObject.IsInstanceValid(collider))
        {
            center = collider.GlobalPosition;
            switch (collider.Shape)
            {
                case BoxShape3D box:
                    half = box.Size * 0.5f;
                    break;
                case SphereShape3D sphere:
                    half = Vector3.One * sphere.Radius;
                    break;
                case CapsuleShape3D capsule:
                    half = new Vector3(capsule.Radius, capsule.Height * 0.5f, capsule.Radius);
                    break;
            }
        }
        return OverlapsAabb(cubeCenter, cubeHalf, center, half);
    }

    private static bool OverlapsAabb(Vector3 cubeCenter, float cubeHalf, Vector3 center, Vector3 half)
    {
        return Mathf.Abs(cubeCenter.X - center.X) <= cubeHalf + half.X &&
               Mathf.Abs(cubeCenter.Y - center.Y) <= cubeHalf + half.Y &&
               Mathf.Abs(cubeCenter.Z - center.Z) <= cubeHalf + half.Z;
    }

    /// <summary>Clear all active falling entities (world reset/save reload/test cleanup).</summary>
    public void ClearActiveFalls()
    {
        for (int i = _falls.Count - 1; i >= 0; i--) RemoveFallAt(i);
        for (int i = _debris.Count - 1; i >= 0; i--) RemoveDebrisAt(i);
        _tickAccumulator = 0f;
        _lastDebrisVelocity = 0f;
        _lastDebrisMoveVelocity = 0f;
    }
}
