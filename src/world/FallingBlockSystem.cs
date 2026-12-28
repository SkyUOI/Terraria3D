using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.8.5 TileID.Sets.Falling behaviour (WorldGen.SpawnFallingBlockProjectile +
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
    /// <summary>Vanilla GetSandfallProjData damage for Sand/Ebonsand/Crimsand/Pearlsand/Silt/Slush.</summary>
    public const int FallingBlockDamage = 10;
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

    private sealed class FallingBlock
    {
        public string BlockId = string.Empty;
        public int Model;
        public int TileId;
        public Vector3I Cell;
        public float Offset;
        public float Velocity;
        public int Ticks;
        public MeshInstance3D? Visual;
        public bool HitPlayer;
        public readonly HashSet<ulong> HitEntities = new();
        // Vanilla Projectile.Update wet state for aiStyle 10 falling blocks.
        public bool Wet;
        public int WetCount;
        public FluidType WetFluid = FluidType.None;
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

    private readonly List<FallingBlock> _falls = new();
    private readonly Dictionary<string, StandardMaterial3D> _materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Mesh> _meshes = new(StringComparer.Ordinal);
    private float _tickAccumulator;
    private float _lastVelocity;
    private float _lastMoveVelocity;
    private bool _clearingCells;

    public const string SplashDustGroupName = "fluid_splash_dust";

    public static bool IsFallingBlockId(string? blockId) =>
        !string.IsNullOrEmpty(blockId) && FallingBlockSet.Contains(blockId);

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

    private void ClearFallSourceCell(VoxelTool tool, Vector3I cell)
    {
        if (MainScene == null) return;
        if (MainScene.Player != null && GodotObject.IsInstanceValid(MainScene.Player))
        {
            MainScene.Player.RemoveTerrainCellForFalling(tool, cell);
            return;
        }
        tool.SetVoxel(cell, 0);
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
    private void UpdateFallFluidState(FallingBlock fall, Vector3 localCenter)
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
        if (MainScene?.Terrain == null || _falls.Count == 0) return;
        using var tool = MainScene.Terrain.GetVoxelTool();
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
    }

    private void SmoothTopSlopeBlock(VoxelTool tool, Vector3I cell, int model)
    {
        if (MainScene?.Terrain == null) return;
        string blockId = Blocks.Id(model);
        int fullModel = Blocks.Model(blockId);
        if (fullModel <= 0) return;
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        tool.SetVoxel(cell, (ulong)fullModel);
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

    private void BreakSandfallDestroyedBlock(VoxelTool tool, Vector3I cell, int model)
    {
        if (MainScene?.Terrain == null) return;
        string blockId = Blocks.Id(model);
        int tileId = Blocks.TileId(blockId);
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        tool.SetVoxel(cell, 0);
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
                player.TakeDamage(FallingBlockDamage, Vector3.Down, 1.5f, DamageType.Contact);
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
        _tickAccumulator = 0f;
    }
}
