using System;
using System.Collections.Generic;
using Godot;
using Terraria3D;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 moss spread / moss-brick conversion (WorldGen.UpdateWorld_OvergroundTile,
/// UpdateWorld_UndergroundTile, WorldGen.SpreadGrass, WorldGen.MossConversion) and Chlorophyte
/// growth (WorldGen.hardUpdateWorld, CanChlorophyteGrow, Convert conversion types 8 and 9)
/// mapped from the 2D tile grid to the 3D voxel grid.
///
/// 2D -> 3D mapping notes:
/// - The vanilla 3x3 tile neighborhood around a target becomes a 3x3x3 voxel neighborhood.
///   SpreadGrass requires at least one non-solid voxel in that cube and no lava.
/// - Vanilla's 2D cardinal directions (4) become the 6 axis-aligned voxel neighbors for
///   Chlorophyte growth; its ±6 tile cleanup roll maps to a ±6 voxel cube.
/// - Vanilla depth checks (j > (worldSurface + rockLayer) / 2) map to
///   depth > GetRockLayerDepth(x, z) / 2 because the 3D Y axis points up.
/// - Vanilla world coordinates are compressed into this world's vertical scale, so growth
///   rates are sampled around the local player instead of over the full 2D tile grid.
/// </summary>
public partial class MossConversionSystem : Node
{
    private readonly record struct MossFamily(string ItemId, string MossBlockId, string BrickBlockId);

    private static readonly MossFamily[] MossFamilies =
    [
        new("GreenMoss", "GreenMoss", "GreenMossBrick"),
        new("BrownMoss", "BrownMoss", "BrownMossBrick"),
        new("RedMoss", "RedMoss", "RedMossBrick"),
        new("BlueMoss", "BlueMoss", "BlueMossBrick"),
        new("PurpleMoss", "PurpleMoss", "PurpleMossBrick"),
        new("LavaMoss", "LavaMoss", "LavaMossBrick"),
        new("KryptonMoss", "KryptonMoss", "KryptonMossBrick"),
        new("XenonMoss", "XenonMoss", "XenonMossBrick"),
        new("ArgonMoss", "ArgonMoss", "ArgonMossBrick"),
        new("VioletMoss", "VioletMoss", "VioletMossBrick"),
        new("RainbowMoss", "RainbowMoss", "RainbowMossBrick"),
    ];

    // Index-aligned with MossFamilies (Green 179<->512, ... Rainbow 627<->628).
    private static readonly int[] MossTiles =
        [179, 180, 181, 182, 183, 381, 534, 536, 539, 625, 627];
    private static readonly int[] MossBrickTiles =
        [512, 513, 514, 515, 516, 517, 535, 537, 540, 626, 628];

    // Vanilla Actions.TileScanner argument order in Player.PlaceThing_Tiles_PlaceIt_StaffOfRegrowthCheck.
    // Dictionary enumeration precedence is insertion order, so equal counts prefer earlier entries.
    public const int StaffMossScanExtent = 25;
    private static readonly int[] StaffMossScanTiles =
        [182, 515, 180, 513, 179, 512, 183, 516, 181, 514, 381, 517, 534, 535, 536, 537, 539, 540, 625, 626, 627, 628];
    private static readonly int[] StaffMossFallbackStoneTiles = [182, 180, 179, 183, 181];
    private static readonly int[] StaffMossFallbackBrickTiles = [515, 513, 512, 516, 514];

    private static readonly Vector3I[] CardinalOffsets =
    [
        Vector3I.Right, Vector3I.Left, Vector3I.Up,
        Vector3I.Down, Vector3I.Forward, Vector3I.Back,
    ];

    private static readonly Vector3I[] NeighborhoodOffsets = BuildNeighborhoodOffsets();

    private const double TickSeconds = 0.5;
    private const int ProbeCount = 256;
    private const int ProbeRadiusXZ = 30;
    private const int ProbeRadiusY = 20;
    private const int IdleProbeCount = 32;
    private const int MaxMossUpdatesPerTick = 6;
    private const int MaxChlorophyteUpdatesPerTick = 4;
    public const int LongMossGrowthDenominator = 6;
    private const int MaxLongMossUpdatesPerTick = 6;

    // Vanilla TileFrame case 184 priority: tile below (3D Down), above (Up), left (-X), right (+X).
    // The two additional 3D Z faces follow after preserving vanilla's four-way precedence.
    private static readonly Vector3I[] LongMossSupportPriority =
    [
        Vector3I.Down, Vector3I.Up, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back,
    ];

    public Main? MainScene { get; set; }
    /// <summary>Monotonic counter incremented for every block edit reported through NotifyBlockChanged.</summary>
    public ulong BlockChangeVersion { get; private set; }
    /// <summary>Bounded ring of recent block edits used for incremental projectile caches.</summary>
    public const int RecentBlockChangeCapacity = 2048;
    private readonly (ulong Version, Vector3I Cell, int Model)[] _recentBlockChanges =
        new (ulong, Vector3I, int)[RecentBlockChangeCapacity];
    private int _recentBlockChangeStart;
    private int _recentBlockChangeCount;
    /// <summary>Tests can freeze background random ticks while driving deterministic helpers.</summary>
    public bool SimulationEnabled { get; set; } = true;
    public int TotalMossSpreads { get; private set; }
    public int TotalLongMossGrows { get; private set; }
    public int TotalChlorophyteSpreads { get; private set; }
    public int TotalChlorophyteCleanups { get; private set; }
    public int SimulationSteps { get; private set; }
    public int TrackedMossCellCount => _mossCells.Count;
    public int TrackedLongMossCellCount => _longMossCells.Count;
    public int TrackedChlorophyteCellCount => _chlorophyteCells.Count;
    public int TrackedChlorophyteSourceCount => _chlorophyteSources.Count;

    private readonly HashSet<Vector3I> _mossCells = new();
    private readonly HashSet<Vector3I> _longMossCells = new();
    private bool _validatingLongMoss;
    // Tile 211 cells (used for CanChlorophyteGrow density caps).
    private readonly HashSet<Vector3I> _chlorophyteCells = new();
    // Tile 211 or 346 cells (tiles that run vanilla hardUpdateWorld growth updates).
    private readonly HashSet<Vector3I> _chlorophyteSources = new();
    private readonly List<Vector3I> _scratch = new();
    private double _tickAccumulator;
    private int _idleProbeCounter;
    private bool _stepping;
    private const double InitialLoadedScanDelaySeconds = 0.75;
    private const int InitialLoadedScanRadiusXZ = 32;
    private const int InitialLoadedScanRadiusY = 48;
    private double _initialScanAccumulator;
    private bool _initialLoadedScanDone;
    public bool InitialLoadedScanDone => _initialLoadedScanDone;
    public int InitialLoadedScanCellsDiscovered { get; private set; }

    public static bool IsMossTile(int tileId) => Array.IndexOf(MossTiles, tileId) >= 0;
    public static bool IsMossBrickTile(int tileId) => Array.IndexOf(MossBrickTiles, tileId) >= 0;
    public static bool IsMossItem(string? itemId) => FindFamilyByItem(itemId) is not null;
    public static bool IsMossOrBrickBlock(string? blockId) =>
        blockId is not null && (Array.Exists(MossFamilies, f => f.MossBlockId == blockId) ||
            Array.Exists(MossFamilies, f => f.BrickBlockId == blockId));

    private static MossFamily? FindFamilyByItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        foreach (var family in MossFamilies)
            if (family.ItemId == itemId) return family;
        return null;
    }

    private static MossFamily? FindFamilyByBlock(string? blockId)
    {
        if (string.IsNullOrEmpty(blockId)) return null;
        foreach (var family in MossFamilies)
            if (family.MossBlockId == blockId || family.BrickBlockId == blockId) return family;
        return null;
    }

    private static string? BlockIdForMossTile(int tileId)
    {
        int index = Array.IndexOf(MossTiles, tileId);
        if (index >= 0) return MossFamilies[index].MossBlockId;
        index = Array.IndexOf(MossBrickTiles, tileId);
        return index >= 0 ? MossFamilies[index].BrickBlockId : null;
    }

    /// <summary>Vanilla WorldGen.GetTileMossColor: 0..10 for moss/moss-brick tiles, else -1.</summary>
    public static int GetTileMossColor(int tileId)
    {
        int index = Array.IndexOf(MossTiles, tileId);
        if (index >= 0) return index;
        index = Array.IndexOf(MossBrickTiles, tileId);
        return index >= 0 ? index : -1;
    }

    /// <summary>Vanilla Paint Scraper style -> moss item table (4349+style with 6..10 overrides).</summary>
    public static string? MossItemIdForStyle(int style) =>
        style >= 0 && style < MossFamilies.Length ? MossFamilies[style].ItemId : null;

    /// <summary>3D support face for the offset from a LongMoss cell to its supporting moss cell.</summary>
    public static int LongMossSupportFace(Vector3I supportOffset)
    {
        if (supportOffset == Vector3I.Down) return 0;
        if (supportOffset == Vector3I.Up) return 1;
        if (supportOffset == Vector3I.Left) return 2;
        if (supportOffset == Vector3I.Right) return 3;
        if (supportOffset == Vector3I.Forward) return 4;
        if (supportOffset == Vector3I.Back) return 5;
        return -1;
    }

    private static int WrapDirection(int directionIndex, int count) =>
        ((directionIndex % count) + count) % count;

    /// <summary>
    /// Resolve vanilla LongMoss support (WorldGen.PlaceTile 184 + TileFrame case 184):
    /// requires a full solid orthogonally adjacent moss or moss-brick voxel; the first match in
    /// vanilla priority (below, above, left, right, then 3D -Z/+Z) supplies style and orientation.
    /// </summary>
    public static bool TryResolveLongMossSupport(VoxelTool tool, Vector3I cell,
        out Vector3I supportCell, out int style, out int supportFace)
    {
        supportCell = default;
        style = -1;
        supportFace = -1;
        if (tool == null) return false;
        foreach (var offset in LongMossSupportPriority)
        {
            Vector3I candidate = cell + offset;
            int supportModel = (int)tool.GetVoxel(candidate);
            if (!Blocks.IsFullSolidModel(supportModel)) continue;
            int supportTile = Blocks.TileId(Blocks.Id(supportModel));
            int candidateStyle = GetTileMossColor(supportTile);
            if (candidateStyle < 0) continue;
            supportCell = candidate;
            style = candidateStyle;
            supportFace = LongMossSupportFace(offset);
            return supportFace >= 0;
        }
        return false;
    }

    /// <summary>
    /// Vanilla WorldGen.MossConversion(thisType, otherType): a moss tile spreads onto Stone
    /// (tile 1) as the same moss and onto GrayBrick (tile 38) as its moss brick; moss bricks
    /// spread onto GrayBrick as the same moss brick and onto Stone as the matching moss.
    /// </summary>
    public static int MossConversion(int thisTile, int otherTile)
    {
        if (IsMossBrickTile(thisTile) && otherTile == 38) return thisTile;
        if (IsMossTile(thisTile) && otherTile == 1) return thisTile;
        int index = Array.IndexOf(MossTiles, thisTile);
        if (index >= 0) return MossBrickTiles[index];
        index = Array.IndexOf(MossBrickTiles, thisTile);
        return index >= 0 ? MossTiles[index] : 0;
    }

    /// <summary>
    /// Vanilla WorldGen.PlaceTile moss branch: moss items only convert an existing Stone
    /// (tile 1) to the matching moss or an existing GrayBrick (tile 38) to the matching
    /// moss brick. Returns false for any other target or item.
    /// </summary>
    public static bool TryGetMossPlacement(string? itemId, string? targetBlockId, out string blockId)
    {
        blockId = string.Empty;
        var family = FindFamilyByItem(itemId);
        if (family is null) return false;
        if (targetBlockId == "Stone")
        {
            blockId = family.Value.MossBlockId;
            return true;
        }
        if (targetBlockId == "GrayBrick")
        {
            blockId = family.Value.BrickBlockId;
            return true;
        }
        return false;
    }

    public int MossConversionForTest(int thisTile, int otherTile) => MossConversion(thisTile, otherTile);
    public string MossPlacementBlockForTest(string itemId, string targetBlockId) =>
        TryGetMossPlacement(itemId, targetBlockId, out string blockId) ? blockId : string.Empty;
    public int TileIdForBlockForTest(string blockId) => Blocks.TileId(blockId);
    public bool IsMossItemForTest(string itemId) => IsMossItem(itemId);
    public int LongMossModelForTest(int style, int supportFace, int frameVariant) =>
        Blocks.LongMossModel(style, supportFace, frameVariant);
    public bool IsLongMossModelForTest(int model) => Blocks.IsLongMossModel(model);
    public string BlockIdForModelForTest(int model) => Blocks.Id(model);
    public int LongMossStyleForModelForTest(int model) =>
        Blocks.TryGetLongMossVariant(model, out var variant) ? variant.Style : -1;
    public int LongMossFaceForModelForTest(int model) =>
        Blocks.TryGetLongMossVariant(model, out var variant) ? variant.SupportFace : -1;
    public int LongMossFrameVariantForModelForTest(int model) =>
        Blocks.TryGetLongMossVariant(model, out var variant) ? variant.FrameVariant : -1;
    public int LongMossStyleForTileForTest(int tileId) => GetTileMossColor(tileId);
    public string LongMossDropItemForStyleForTest(int style) => MossItemIdForStyle(style) ?? string.Empty;
    public int LongMossDustCountForTest(int style, bool broke) => MiningDust.GetDustCount(184, broke, style);
    public int LongMossDustIdForTest(int style) => MiningDust.GetDustId(184, "LongMoss", null, style);
    public bool SetLongMossVariantForTest(Vector3I cell, int style, int supportFace, int frameVariant)
    {
        if (MainScene?.Terrain == null) return false;
        int model = Blocks.LongMossModel(style, supportFace, frameVariant);
        if (model <= 0) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        tool.SetVoxel(cell, (ulong)model);
        MainScene.Persistence?.RecordVoxelEdit(cell, model);
        MainScene.Network?.NotifyLocalVoxelEdit(cell, model);
        NotifyBlockChanged(cell, model);
        return true;
    }

    /// <summary>
    /// Vanilla Player.PlaceThing_Tiles_PlaceIt_StaffOfRegrowthCheck (TileIDs 1/38): scan a
    /// 50x50 area of all 11 moss + 11 moss brick tiles around the player center, pick the
    /// most common type (ties follow TileScanner list order), map it to the target family
    /// (Stone -> moss, GrayBrick -> moss brick), or use Utils.SelectRandom fallback
    /// [BlueMoss, BrownMoss, GreenMoss, PurpleMoss, RedMoss] (+ brick counterparts).
    /// 2D -> 3D mapping: the 50x50 tile square becomes a 50x50x50 voxel cube around the
    /// player center voxel.
    /// </summary>
    public static string? ResolveStaffOfRegrowthMoss(string targetBlockId, VoxelTool tool, Vector3I playerCenter,
        int randomFallbackIndex = -1)
    {
        if (tool == null) return null;
        int targetTile = targetBlockId switch
        {
            "Stone" => 1,
            "GrayBrick" => 38,
            _ => 0,
        };
        if (targetTile == 0) return null;

        var counts = new int[StaffMossScanTiles.Length];
        int minX = playerCenter.X - StaffMossScanExtent;
        int maxX = playerCenter.X + StaffMossScanExtent;
        int minY = playerCenter.Y - StaffMossScanExtent;
        int maxY = playerCenter.Y + StaffMossScanExtent;
        int minZ = playerCenter.Z - StaffMossScanExtent;
        int maxZ = playerCenter.Z + StaffMossScanExtent;
        for (int x = minX; x < maxX; x++)
            for (int y = minY; y < maxY; y++)
                for (int z = minZ; z < maxZ; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (model <= 0) continue;
                    int tileId = Blocks.TileId(Blocks.Id(model));
                    int index = Array.IndexOf(StaffMossScanTiles, tileId);
                    if (index >= 0) counts[index]++;
                }

        int bestTile = 0;
        int bestCount = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] <= bestCount) continue;
            bestCount = counts[i];
            bestTile = StaffMossScanTiles[i];
        }

        int selectedTile;
        if (bestCount > 0)
        {
            selectedTile = MossConversion(bestTile, targetTile);
        }
        else
        {
            int[] fallback = targetTile == 1 ? StaffMossFallbackStoneTiles : StaffMossFallbackBrickTiles;
            int index = randomFallbackIndex >= 0
                ? randomFallbackIndex % fallback.Length
                : GD.RandRange(0, fallback.Length - 1);
            selectedTile = fallback[index];
        }
        return selectedTile == 0 ? null : BlockIdForMossTile(selectedTile);
    }

    /// <summary>Instance test wrapper around <see cref="ResolveStaffOfRegrowthMoss"/>.</summary>
    public string ResolveStaffOfRegrowthMossForTest(string targetBlockId, Vector3I playerCenter, int randomFallbackIndex = -1)
    {
        if (MainScene?.Terrain == null) return string.Empty;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return string.Empty;
        return ResolveStaffOfRegrowthMoss(targetBlockId, tool, playerCenter, randomFallbackIndex) ?? string.Empty;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("moss_conversion");
    }

    public override void _Process(double delta)
    {
        if (!SimulationEnabled || _stepping || MainScene?.Terrain == null) return;
        if (MainScene.Network is { IsClient: true }) return;
        if (!_initialLoadedScanDone && MainScene.Player != null && MainScene.Player.Enable)
        {
            _initialScanAccumulator += delta;
            if (_initialScanAccumulator >= InitialLoadedScanDelaySeconds)
            {
                _initialScanAccumulator = 0;
                _initialLoadedScanDone = true;
                var center = (Vector3I)MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition).Floor();
                InitialLoadedScanCellsDiscovered += RunInitialLoadedGridScan(center);
            }
        }
        _tickAccumulator += delta;
        int steps = 0;
        while (_tickAccumulator >= TickSeconds && steps++ < 4)
        {
            _tickAccumulator -= TickSeconds;
            StepWorldTick();
        }
        if (_tickAccumulator > TickSeconds * 2) _tickAccumulator = 0;
    }

    /// <summary>Update tracked moss/LongMoss/chlorophyte bookkeeping for a voxel edit from any system.</summary>
    public void NotifyBlockChanged(Vector3I cell, int newModel)
    {
        BlockChangeVersion++;
        int slot = (_recentBlockChangeStart + _recentBlockChangeCount) % RecentBlockChangeCapacity;
        if (_recentBlockChangeCount == RecentBlockChangeCapacity)
            _recentBlockChangeStart = (_recentBlockChangeStart + 1) % RecentBlockChangeCapacity;
        else
            _recentBlockChangeCount++;
        _recentBlockChanges[slot] = (BlockChangeVersion, cell, newModel);
        _mossCells.Remove(cell);
        _longMossCells.Remove(cell);
        _chlorophyteCells.Remove(cell);
        _chlorophyteSources.Remove(cell);
        if (newModel > 0)
        {
            string blockId = Blocks.Id(newModel);
            if (!string.IsNullOrEmpty(blockId) && blockId != "Air")
            {
                int tileId = Blocks.TileId(blockId);
                if (IsMossTile(tileId) || IsMossBrickTile(tileId))
                    _mossCells.Add(cell);
                if (Blocks.IsLongMossModel(newModel))
                    _longMossCells.Add(cell);
                if (tileId == 211)
                {
                    _chlorophyteCells.Add(cell);
                    _chlorophyteSources.Add(cell);
                }
                else if (tileId == 346)
                {
                    _chlorophyteSources.Add(cell);
                }
            }
        }
        // Vanilla SquareTileFrame: any neighboring edit can invalidate LongMoss support or
        // change its priority-selected style/orientation (TileFrame case 184).
        RevalidateLongMossNeighbors(cell);
        MainScene?.Herbs?.NotifyBlockChanged(cell, newModel);
        MainScene?.Thorns?.NotifyBlockChanged(cell, newModel);
        PressurePadSupportSystem.NotifyBlockChanged(MainScene, cell);
    }

    /// <summary>
    /// Copy block edits recorded since <paramref name="version"/> into <paramref name="output"/>.
    /// Returns false when the ring no longer covers that version, signaling a full rescan.
    /// </summary>
    public bool TryGetBlockChangesSince(ulong version, List<(Vector3I Cell, int Model)> output)
    {
        output.Clear();
        if (version == BlockChangeVersion) return true;
        if (version > BlockChangeVersion || _recentBlockChangeCount == 0) return false;
        ulong oldest = _recentBlockChanges[_recentBlockChangeStart].Version;
        if (version < oldest && oldest - version > 1UL) return false;
        int slot = _recentBlockChangeStart;
        for (int i = 0; i < _recentBlockChangeCount; i++)
        {
            var entry = _recentBlockChanges[slot];
            if (entry.Version > version)
                output.Add((entry.Cell, entry.Model));
            slot++;
            if (slot == RecentBlockChangeCapacity) slot = 0;
        }
        return true;
    }

    private void RevalidateLongMossNeighbors(Vector3I changedCell)
    {
        if (_validatingLongMoss || MainScene?.Terrain == null ||
            MainScene.Network is { IsClient: true })
            return;
        _validatingLongMoss = true;
        try
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return;
            foreach (var offset in CardinalOffsets)
            {
                Vector3I neighbor = changedCell + offset;
                int model = (int)tool.GetVoxel(neighbor);
                if (!Blocks.IsLongMossModel(model)) continue;
                ValidateLongMossCell(tool, neighbor, model, -1);
            }
        }
        finally
        {
            _validatingLongMoss = false;
        }
    }

    /// <summary>
    /// Vanilla TileFrame case 184: kill LongMoss when no full solid moss/moss-brick neighbor
    /// remains, otherwise refresh its style/orientation from the priority support neighbor.
    /// </summary>
    private bool ValidateLongMossCell(VoxelTool tool, Vector3I cell, int existingModel,
        int frameVariantOverride)
    {
        if (!Blocks.IsLongMossModel(existingModel)) return false;
        int existingStyle = Blocks.TryGetLongMossVariant(existingModel, out var existingVariant)
            ? existingVariant.Style : 0;
        if (!TryResolveLongMossSupport(tool, cell, out _, out int style, out int supportFace))
        {
            SetBlockInternal(tool, cell, 0);
            var main = MainScene!;
            Vector3 center = main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
            SoundManager.PlayTileImpact(BlockPalette.LongMossTileId, true, center);
            MiningDust.Spawn(main, center, BlockPalette.LongMossTileId, true, "LongMoss", existingStyle);
            return true;
        }
        int variant;
        if (frameVariantOverride >= 0)
        {
            variant = WrapDirection(frameVariantOverride, BlockPalette.LongMossFrameVariantCount);
        }
        else if (Blocks.TryGetLongMossVariant(existingModel, out var existing) &&
                 BlockPalette.LongMossAttachmentGroup(existing.SupportFace) ==
                 BlockPalette.LongMossAttachmentGroup(supportFace))
        {
            variant = existing.FrameVariant;
        }
        else
        {
            variant = GD.RandRange(0, BlockPalette.LongMossFrameVariantCount - 1);
        }
        int nextModel = Blocks.LongMossModel(style, supportFace, variant);
        if (nextModel <= 0 || nextModel == existingModel) return false;
        SetBlockInternal(tool, cell, nextModel);
        return true;
    }

    private static Vector3I[] BuildNeighborhoodOffsets()
    {
        var offsets = new List<Vector3I>(26);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dy == 0 && dz == 0) continue;
                    offsets.Add(new Vector3I(dx, dy, dz));
                }
        return offsets.ToArray();
    }

    public bool HardmodeWorldUpdatesActive =>
        MainScene != null && (MainScene.IsHardmode ||
            (WorldPlan.RemixWorld && WorldPlan.GetGoodWorld && !WorldPlan.TenthAnniversaryWorld));

    /// <summary>Vanilla hardUpdateWorld depth half-plane: j &gt; (worldSurface + rockLayer) / 2, or remix.</summary>
    public bool IsChlorophyteDepthAllowed(Vector3I cell)
    {
        if (WorldPlan.RemixWorld) return true;
        int surface = BiomeDetector.GetSurfaceHeight(cell.X, cell.Z);
        int depth = surface - cell.Y;
        int rockLayerDepth = WorldFeatures.GetRockLayerDepth(cell.X, cell.Z);
        return depth > rockLayerDepth / 2.0;
    }

    /// <summary>
    /// Vanilla WorldGen.CanChlorophyteGrow(i, j) mapped to a 3D cube. Counts are taken from
    /// the tracked Chlorophyte Ore voxel set so density checks are O(tracked ore) rather than
    /// sampling millions of unloaded voxels.
    /// </summary>
    public bool CanChlorophyteGrow(Vector3I target)
    {
        int maxSmall = 40;
        int maxLarge = 130;
        int radiusSmall = 35;
        int radiusLarge = 85;
        if (WorldPlan.RemixWorld)
        {
            maxSmall += 5;
            maxLarge *= 15;
            radiusSmall -= 4;
            radiusLarge -= 8;
        }
        else
        {
            int surface = BiomeDetector.GetSurfaceHeight(target.X, target.Z);
            int depth = surface - target.Y;
            if (depth < WorldFeatures.GetRockLayerDepth(target.X, target.Z))
            {
                maxSmall /= 2;
                maxLarge /= 2;
                radiusSmall = (int)(radiusSmall * 1.5);
                radiusLarge = (int)(radiusLarge * 1.5);
            }
        }

        int countSmall = 0;
        int countLarge = 0;
        foreach (var cell in _chlorophyteCells)
        {
            int dx = cell.X - target.X;
            int dy = cell.Y - target.Y;
            int dz = cell.Z - target.Z;
            if (Math.Abs(dx) < radiusLarge && Math.Abs(dy) < radiusLarge && Math.Abs(dz) < radiusLarge)
            {
                countLarge++;
                if (countLarge > maxLarge) return false;
            }
            if (Math.Abs(dx) < radiusSmall && Math.Abs(dy) < radiusSmall && Math.Abs(dz) < radiusSmall)
            {
                countSmall++;
                if (countSmall > maxSmall) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Deterministic vanilla per-tile moss update: overground sources only run on a 50%
    /// chance (chanceRoll &lt; 0.5 succeeds); underground sources always run.
    /// </summary>
    public int SpreadMossFromCellForTest(Vector3I sourcePos, bool overground, double chanceRoll)
    {
        if (MainScene?.Terrain == null) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        return TrySpreadMossAt(tool, sourcePos, overground, chanceRoll);
    }

    /// <summary>
    /// Deterministic moss update test hook including the vanilla 1/6 LongMoss roll.
    /// longMossRoll == 0 grows in directionIndex (CardinalOffsets order); 1..5 skip.
    /// </summary>
    public int SpreadMossFromCellWithLongMossForTest(Vector3I sourcePos, bool overground,
        double chanceRoll, int longMossRoll, int directionIndex, int frameVariant)
    {
        if (MainScene?.Terrain == null) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        return TrySpreadMossAt(tool, sourcePos, overground, chanceRoll, true, longMossRoll,
            directionIndex, frameVariant);
    }

    /// <summary>Deterministic WorldGen 1/6 LongMoss growth from a moss/moss-brick source cell.</summary>
    public bool TryGrowLongMossFromCellForTest(Vector3I sourcePos, int roll, int directionIndex,
        int frameVariant)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return TryGrowLongMossFromMoss(tool, sourcePos, roll, directionIndex, frameVariant);
    }

    /// <summary>
    /// Deterministic WorldGen TileFrame case 184 support validation hook. Returns true when
    /// the LongMoss cell was killed or reoriented/recolored (frameVariantOverride -1 preserves
    /// the current variant when the attachment group is unchanged).
    /// </summary>
    public bool ValidateLongMossCellForTest(Vector3I cell, int frameVariantOverride)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        return ValidateLongMossCell(tool, cell, model, frameVariantOverride);
    }

    /// <summary>Test hook for the hardUpdateWorld JungleGrass 1/300 Mud -> Chlorophyte roll.</summary>
    public bool SeedChlorophyteFromJungleGrassForTest(Vector3I sourcePos, Vector3I targetPos, bool rollSuccess)
    {
        if (!rollSuccess || MainScene?.Terrain == null || !HardmodeWorldUpdatesActive) return false;
        if (!IsChlorophyteDepthAllowed(sourcePos)) return false;
        Vector3I offset = targetPos - sourcePos;
        if (Math.Abs(offset.X) > 10 || Math.Abs(offset.Y) > 10 || Math.Abs(offset.Z) > 10) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int sourceModel = (int)tool.GetVoxel(sourcePos);
        if (sourceModel <= 0 || Blocks.TileId(Blocks.Id(sourceModel)) != 60) return false;
        int targetModel = (int)tool.GetVoxel(targetPos);
        if (targetModel <= 0 || Blocks.TileId(Blocks.Id(targetModel)) != 59) return false;
        if (!CanChlorophyteGrow(targetPos)) return false;
        return ConvertToChlorophyte(tool, targetPos, targetModel);
    }

    /// <summary>
    /// Deterministic vanilla hardUpdateWorld Chlorophyte update. growthRoll is the
    /// genRand.Next(3) result (0 converts, 1/2 skip growth); neighborIndex selects one of the
    /// 6 axis-aligned neighbors (clamped). Returns true when Mud/JungleGrass became ore.
    /// </summary>
    public bool RunChlorophyteUpdateForTest(Vector3I sourcePos, int growthRoll, int neighborIndex)
    {
        if (MainScene?.Terrain == null || !HardmodeWorldUpdatesActive) return false;
        if (!IsChlorophyteDepthAllowed(sourcePos)) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int sourceModel = (int)tool.GetVoxel(sourcePos);
        if (sourceModel <= 0) return false;
        int tileId = Blocks.TileId(Blocks.Id(sourceModel));
        if (tileId != 211 && tileId != 346) return false;
        if (growthRoll != 0) return false;
        int direction = ((neighborIndex % CardinalOffsets.Length) + CardinalOffsets.Length) %
            CardinalOffsets.Length;
        return TryChlorophyteGrowth(tool, sourcePos, direction);
    }

    /// <summary>Vanilla WorldGen.Convert type 9 single-tile jungle/purity conversion.</summary>
    public bool ApplyChlorophyteCleanupForTest(Vector3I cell)
    {
        if (MainScene?.Terrain == null) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        return tool != null && TryChlorophyteCleanup(tool, cell);
    }

    /// <summary>Drive one background world-evolution tick deterministically for tests.</summary>
    public void StepWorldTickForTest() => StepWorldTick();

    /// <summary>Deterministic hook for the startup loaded-grid Chlorophyte/moss discovery scan.</summary>
    public int RunInitialLoadedGridScanForTest(Vector3I center)
    {
        int discovered = RunInitialLoadedGridScan(center);
        InitialLoadedScanCellsDiscovered += discovered;
        _initialLoadedScanDone = true;
        return discovered;
    }

    /// <summary>
    /// One-time startup discovery of Chlorophyte/moss/LongMoss already present in loaded
    /// terrain (e.g. old saves or generator sources not represented by persisted edits).
    /// Copies a bounded loaded box around the player and seeds the runtime tracking sets
    /// directly without emitting edits or revalidation notifications.
    /// </summary>
    private int RunInitialLoadedGridScan(Vector3I center)
    {
        if (MainScene?.Terrain == null) return 0;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        var min = center - new Vector3I(InitialLoadedScanRadiusXZ, InitialLoadedScanRadiusY,
            InitialLoadedScanRadiusXZ);
        var size = new Vector3I(InitialLoadedScanRadiusXZ * 2 + 1,
            InitialLoadedScanRadiusY * 2 + 1, InitialLoadedScanRadiusXZ * 2 + 1);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        tool.Copy(min, buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        int discovered = 0;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, (uint)VoxelBuffer.ChannelId.ChannelType);
                    if (model <= 0) continue;
                    var cell = min + new Vector3I(x, y, z);
                    if (Blocks.IsLongMossModel(model))
                    {
                        if (_longMossCells.Add(cell)) discovered++;
                        continue;
                    }
                    string blockId = Blocks.Id(model);
                    int tileId = Blocks.TileId(blockId);
                    if (IsMossTile(tileId) || IsMossBrickTile(tileId))
                    {
                        if (_mossCells.Add(cell)) discovered++;
                    }
                    else if (tileId == 211)
                    {
                        bool a = _chlorophyteCells.Add(cell);
                        bool b = _chlorophyteSources.Add(cell);
                        if (a || b) discovered++;
                    }
                    else if (tileId == 346)
                    {
                        if (_chlorophyteSources.Add(cell)) discovered++;
                    }
                }
        return discovered;
    }

    private int TrySpreadMossAt(VoxelTool tool, Vector3I source, bool overground, double chanceRoll,
        bool allowLongMoss = false, int longMossRoll = 0, int longMossDirection = -1,
        int longMossVariant = -1)
    {
        if (overground && chanceRoll >= 0.5) return 0;
        int sourceModel = (int)tool.GetVoxel(source);
        if (sourceModel <= 0) return 0;
        int sourceTile = Blocks.TileId(Blocks.Id(sourceModel));
        if (!IsMossTile(sourceTile) && !IsMossBrickTile(sourceTile)) return 0;

        int converted = 0;
        foreach (var offset in NeighborhoodOffsets)
        {
            Vector3I target = source + offset;
            int targetModel = (int)tool.GetVoxel(target);
            if (targetModel <= 0) continue;
            string targetBlockId = Blocks.Id(targetModel);
            int targetTile = Blocks.TileId(targetBlockId);
            if (targetTile != 1 && targetTile != 38) continue;
            int convertedTile = MossConversion(sourceTile, targetTile);
            if (convertedTile == 0) continue;
            string? convertedBlockId = BlockIdForMossTile(convertedTile);
            if (string.IsNullOrEmpty(convertedBlockId)) continue;
            int shape = Blocks.ShapeOf(targetModel);
            int convertedModel = Blocks.Model(convertedBlockId, shape);
            if (convertedModel <= 0) convertedModel = Blocks.Model(convertedBlockId);
            if (convertedModel <= 0) continue;
            if (!CanSpreadGrassTo(tool, target)) continue;
            SetBlockInternal(tool, target, convertedModel);
            TotalMossSpreads++;
            converted++;
        }
        // Vanilla UpdateWorld_OvergroundTile/UndergroundTile moss branch:
        // genRand.Next(6) == 0 then pick one of the 4 cardinal directions (3D: 6 axes).
        if (allowLongMoss && longMossRoll >= 0 &&
            longMossRoll % LongMossGrowthDenominator == 0)
        {
            int direction = longMossDirection >= 0
                ? WrapDirection(longMossDirection, CardinalOffsets.Length)
                : GD.RandRange(0, CardinalOffsets.Length - 1);
            TryGrowLongMossFromMoss(tool, source, 0, direction, longMossVariant);
        }
        return converted;
    }

    /// <summary>
    /// Vanilla moss update LongMoss branch + WorldGen.PlaceTile 184: only roll 0 of Next(6)
    /// grows; the target air cell must have at least one full solid moss/moss-brick neighbor.
    /// </summary>
    private bool TryGrowLongMossFromMoss(VoxelTool tool, Vector3I source, int roll,
        int directionIndex, int frameVariant)
    {
        if (roll != 0) return false;
        int sourceModel = (int)tool.GetVoxel(source);
        if (sourceModel <= 0) return false;
        int sourceTile = Blocks.TileId(Blocks.Id(sourceModel));
        if (!IsMossTile(sourceTile) && !IsMossBrickTile(sourceTile)) return false;
        int direction = WrapDirection(directionIndex, CardinalOffsets.Length);
        Vector3I target = source + CardinalOffsets[direction];
        if ((int)tool.GetVoxel(target) != 0) return false;
        if (!TryResolveLongMossSupport(tool, target, out _, out int style, out int supportFace))
            return false;
        int variant = frameVariant >= 0
            ? WrapDirection(frameVariant, BlockPalette.LongMossFrameVariantCount)
            : GD.RandRange(0, BlockPalette.LongMossFrameVariantCount - 1);
        int model = Blocks.LongMossModel(style, supportFace, variant);
        if (model <= 0) return false;
        SetBlockInternal(tool, target, model);
        TotalLongMossGrows++;
        return true;
    }

    /// <summary>
    /// Vanilla SpreadGrass solid/lava test: the 3x3 (3D: 3x3x3) neighborhood around the target
    /// must contain at least one non-solid cell and no lava.
    /// </summary>
    private bool CanSpreadGrassTo(VoxelTool tool, Vector3I target)
    {
        bool exposed = false;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    Vector3I cell = target + new Vector3I(dx, dy, dz);
                    if (IsLavaAt(cell)) return false;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0 || !Blocks.IsSolidModel(model)) exposed = true;
                }
        return exposed;
    }

    private bool IsLavaAt(Vector3I cell)
    {
        if (MainScene?.FluidSystem == null || MainScene.Terrain == null) return false;
        Vector3 world = MainScene.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        return MainScene.FluidSystem.GetFluidAt(world) == FluidType.Lava;
    }

    private bool TryChlorophyteGrowth(VoxelTool tool, Vector3I source, int directionIndex)
    {
        if (MainScene?.Terrain == null) return false;
        Vector3I target = source + CardinalOffsets[directionIndex];
        int targetModel = (int)tool.GetVoxel(target);
        if (targetModel <= 0) return false;
        string targetBlockId = Blocks.Id(targetModel);
        if (targetBlockId is not ("Mud" or "JungleGrass")) return false;
        if (!CanChlorophyteGrow(target)) return false;
        return ConvertToChlorophyte(tool, target, targetModel);
    }

    private bool ConvertToChlorophyte(VoxelTool tool, Vector3I target, int targetModel)
    {
        int shape = Blocks.ShapeOf(targetModel);
        int oreModel = Blocks.Model("ChlorophyteOre", shape);
        if (oreModel <= 0) oreModel = Blocks.Model("ChlorophyteOre");
        if (oreModel <= 0) return false;
        SetBlockInternal(tool, target, oreModel);
        TotalChlorophyteSpreads++;
        return true;
    }

    /// <summary>Vanilla WorldGen.Convert case 9 target TileID, or -1 when not converted.</summary>
    public static int ChlorophyteCleanupTargetTile(int tileId) => tileId switch
    {
        2 or 23 or 109 or 199 or 477 or 492 or 661 or 662 => 60, // JungleGrass
        0 => 59, // Mud
        25 or 203 => 1, // Stone
        112 or 234 => 53, // Sand
        398 or 399 => 397, // HardenedSand
        400 or 401 => 396, // Sandstone
        _ => -1,
    };

    /// <summary>Vanilla WorldGen.Convert case 9 KillTile tile list (Corrupt/Crimson flora).</summary>
    public static bool IsChlorophyteCleanupKillTile(int tileId) =>
        tileId is 24 or 32 or 201 or 205 or 352 or 636;

    public int ChlorophyteCleanupTargetTileForTest(int tileId) => ChlorophyteCleanupTargetTile(tileId);
    public bool IsChlorophyteCleanupKillTileForTest(int tileId) => IsChlorophyteCleanupKillTile(tileId);

    private bool TryChlorophyteCleanup(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        int tileId = Blocks.TileId(blockId);
        if (IsChlorophyteCleanupKillTile(tileId))
        {
            SetBlockInternal(tool, cell, 0);
            TotalChlorophyteCleanups++;
            return true;
        }
        int targetTile = ChlorophyteCleanupTargetTile(tileId);
        string? convertedId = targetTile switch
        {
            60 => "JungleGrass",
            59 => "Mud",
            1 => "Stone",
            53 => "Sand",
            397 => "HardenedSand",
            396 => "Sandstone",
            _ => null,
        };
        if (convertedId == null || convertedId == blockId) return false;
        int shape = Blocks.ShapeOf(model);
        int convertedModel = Blocks.Model(convertedId, shape);
        if (convertedModel <= 0) convertedModel = Blocks.Model(convertedId);
        if (convertedModel <= 0) return false;
        SetBlockInternal(tool, cell, convertedModel);
        TotalChlorophyteCleanups++;
        return true;
    }

    private void SetBlockInternal(VoxelTool tool, Vector3I cell, int model)
    {
        tool.SetVoxel(cell, (ulong)model);
        MainScene?.MiningSystem?.ClearBlockDamage(cell);
        MainScene?.Persistence?.RecordVoxelEdit(cell, model);
        MainScene?.Network?.NotifyLocalVoxelEdit(cell, model);
        NotifyBlockChanged(cell, model);
    }

    private void StepWorldTick()
    {
        if (MainScene?.Terrain == null || _stepping) return;
        if (MainScene.Network is { IsClient: true }) return;
        _stepping = true;
        try
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool == null) return;
            SimulationSteps++;

            bool active = _mossCells.Count > 0 || _longMossCells.Count > 0 ||
                _chlorophyteSources.Count > 0 || HardmodeWorldUpdatesActive;
            bool probe = active || (_idleProbeCounter++ % 8 == 0);
            if (probe)
                ProbeNearbyCells(tool, active ? ProbeCount : IdleProbeCount);

            UpdateTrackedLongMoss(tool);
            UpdateTrackedMoss(tool);
            if (HardmodeWorldUpdatesActive)
                UpdateTrackedChlorophyte(tool);
        }
        finally
        {
            _stepping = false;
        }
    }

    private void ProbeNearbyCells(VoxelTool tool, int probes)
    {
        if (MainScene?.Terrain == null) return;
        Vector3I center = Vector3I.Zero;
        if (MainScene.Player != null)
            center = (Vector3I)MainScene.Terrain.ToLocal(MainScene.Player.GlobalPosition).Floor();
        for (int i = 0; i < probes; i++)
        {
            Vector3I cell = center + new Vector3I(
                GD.RandRange(-ProbeRadiusXZ, ProbeRadiusXZ),
                GD.RandRange(-ProbeRadiusY, ProbeRadiusY),
                GD.RandRange(-ProbeRadiusXZ, ProbeRadiusXZ));
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0) continue;
            string blockId = Blocks.Id(model);
            int tileId = Blocks.TileId(blockId);
            if (Blocks.IsLongMossModel(model))
            {
                _longMossCells.Add(cell);
            }
            else if (IsMossTile(tileId) || IsMossBrickTile(tileId))
            {
                _mossCells.Add(cell);
            }
            else if (tileId == 211)
            {
                _chlorophyteCells.Add(cell);
                _chlorophyteSources.Add(cell);
            }
            else if (tileId == 346)
            {
                _chlorophyteSources.Add(cell);
            }
            else if (tileId == 60 && HardmodeWorldUpdatesActive &&
                     IsChlorophyteDepthAllowed(cell) && GD.RandRange(0, 299) == 0)
            {
                Vector3I target = cell + new Vector3I(
                    GD.RandRange(-10, 10), GD.RandRange(-10, 10), GD.RandRange(-10, 10));
                int targetModel = (int)tool.GetVoxel(target);
                if (targetModel > 0 && Blocks.TileId(Blocks.Id(targetModel)) == 59 &&
                    CanChlorophyteGrow(target))
                    ConvertToChlorophyte(tool, target, targetModel);
            }
        }
    }

    private void UpdateTrackedLongMoss(VoxelTool tool)
    {
        if (_longMossCells.Count == 0) return;
        _scratch.Clear();
        foreach (var cell in _longMossCells) _scratch.Add(cell);
        int attempts = Math.Min(MaxLongMossUpdatesPerTick, _scratch.Count);
        for (int i = 0; i < attempts; i++)
        {
            Vector3I cell = _scratch[GD.RandRange(0, _scratch.Count - 1)];
            int model = (int)tool.GetVoxel(cell);
            if (!Blocks.IsLongMossModel(model))
            {
                _longMossCells.Remove(cell);
                continue;
            }
            ValidateLongMossCell(tool, cell, model, -1);
        }
    }

    private void UpdateTrackedMoss(VoxelTool tool)
    {
        if (_mossCells.Count == 0) return;
        _scratch.Clear();
        foreach (var cell in _mossCells) _scratch.Add(cell);
        int attempts = Math.Min(MaxMossUpdatesPerTick, _scratch.Count);
        for (int i = 0; i < attempts; i++)
        {
            Vector3I cell = _scratch[GD.RandRange(0, _scratch.Count - 1)];
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0)
            {
                _mossCells.Remove(cell);
                continue;
            }
            int tileId = Blocks.TileId(Blocks.Id(model));
            if (!IsMossTile(tileId) && !IsMossBrickTile(tileId))
            {
                _mossCells.Remove(cell);
                continue;
            }
            // Sparse sampling approximates vanilla's rare random-tile world update rate.
            if (GD.RandRange(0, 99) >= 15) continue;
            bool overground = cell.Y >= BiomeDetector.GetSurfaceHeight(cell.X, cell.Z);
            TrySpreadMossAt(tool, cell, overground, GD.Randf(),
                allowLongMoss: true, longMossRoll: GD.RandRange(0, LongMossGrowthDenominator - 1));
        }
    }

    private void UpdateTrackedChlorophyte(VoxelTool tool)
    {
        if (_chlorophyteSources.Count == 0) return;
        _scratch.Clear();
        foreach (var cell in _chlorophyteSources) _scratch.Add(cell);
        int attempts = Math.Min(MaxChlorophyteUpdatesPerTick, _scratch.Count);
        for (int i = 0; i < attempts; i++)
        {
            Vector3I cell = _scratch[GD.RandRange(0, _scratch.Count - 1)];
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0)
            {
                _chlorophyteSources.Remove(cell);
                _chlorophyteCells.Remove(cell);
                continue;
            }
            int tileId = Blocks.TileId(Blocks.Id(model));
            if (tileId != 211 && tileId != 346)
            {
                _chlorophyteSources.Remove(cell);
                _chlorophyteCells.Remove(cell);
                continue;
            }
            if (!IsChlorophyteDepthAllowed(cell)) continue;
            if (GD.RandRange(0, 99) >= 25) continue;
            int growthRoll = GD.RandRange(0, 2);
            if (growthRoll == 0)
                TryChlorophyteGrowth(tool, cell, GD.RandRange(0, CardinalOffsets.Length - 1));
            Vector3I cleanup = cell + new Vector3I(
                GD.RandRange(-6, 6), GD.RandRange(-6, 6), GD.RandRange(-6, 6));
            TryChlorophyteCleanup(tool, cleanup);
        }
    }
}
