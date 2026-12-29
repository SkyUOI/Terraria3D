using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Streams natural background walls for generated underground Jungle/Mud caves around the
/// player. Vanilla WorldGen converts dirt walls in the Jungle to MudUnsafe (15), and
/// CaveRunner's mudWall branch places JungleUnsafe (64) above the deep lava band and
/// MudUnsafe (15) near/below it; Glowing Mushroom caves use MushroomUnsafe (80).
/// The compressed 3D mapping seeds air-facing Mud/JungleGrass/Mushroom faces in loaded
/// 16^3 chunks queued around the player, persisted per chunk so player hammer removals
/// are not reseeded on reload. Remix and Not the Bees keep their dedicated wall passes.
/// </summary>
public sealed class NaturalJungleWallStreamer
{
    public const int ChunkSize = 16;
    public const int DeepMudWallDepth = WorldFeatures.NotTheBeesLavaLineDepth - 50; // vanilla lavaLine - 50
    public const int UnderworldWallStreamMaxDepth = WorldPlan.UnderworldBaseDepth + 150;
    private const int RadiusChunks = 1;
    private const int ChunksPerTick = 2;

    private static readonly Vector3I[] Directions =
        [Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Back, Vector3I.Forward];

    // Vanilla WallID cave/moss variants (54..59, 61, 170/171, 185). In Cavern
    // enclosed pockets WorldGen spreads CaveWall variants and moss caves use 54..58.
    private static readonly string[] CaveWallVariants =
    [
        "CaveWallUnsafe", "Cave2WallUnsafe", "Cave3WallUnsafe", "Cave4WallUnsafe",
        "Cave5WallUnsafe", "Cave6WallUnsafe", "Cave7WallUnsafe", "CaveOldWallUnsafe",
        "CaveOld2WallUnsafe", "Cave8WallUnsafe",
    ];

    private readonly Queue<Vector3I> _pending = new();
    private readonly HashSet<Vector3I> _queued = new();
    private Vector3I _lastPlayerChunk = new(int.MinValue, int.MinValue, int.MinValue);

    public int ChunksSeeded { get; private set; }
    public int WallsPlaced { get; private set; }
    public int PendingChunks => _pending.Count;
    public Vector3I LastPlayerChunk => _lastPlayerChunk;
    public static bool IsActiveWorld => true;

    public static string ChunkKey(Vector3I chunk) => $"{chunk.X}_{chunk.Y}_{chunk.Z}";

    public static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

    public static Vector3I ChunkOf(Vector3I cell) => new(
        FloorDiv(cell.X, ChunkSize), FloorDiv(cell.Y, ChunkSize), FloorDiv(cell.Z, ChunkSize));

    /// <summary>
    /// Compressed vanilla wall selection for underground natural blocks. Mud keeps
    /// MudUnsafe(15); shallow JungleGrass uses JungleUnsafe(64) and deep JungleGrass
    /// below the lava-adjacent threshold switches to MudUnsafe(15); glowing mushroom
    /// blocks use MushroomUnsafe(80); other biomes use their vanilla unsafe WallID
    /// terrain wall sheets (Stone/Dirt/Snow/Ice/Ebonstone/Crimstone/Pearlstone/grass/
    /// sandstone/hardened sand/marble/granite/spider).
    /// </summary>
    public static string? WallIdForBlock(string? blockId, int depth) => blockId switch
    {
        "Mud" => "MudWallUnsafe",
        "JungleGrass" => depth >= DeepMudWallDepth ? "MudWallUnsafe" : "JungleWallUnsafe",
        "MushroomGrass" or "GlowingMushroomBlock" => "MushroomWallUnsafe",
        "HiveBlock" or "CrispyHoneyBlock" => "HiveWall",
        "Stone" => "StoneWall",
        "Dirt" => "DirtWallUnsafe",
        "Grass" => "GrassWallUnsafe",
        "Snow" => "SnowWallUnsafe",
        "Ice" or "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock" => "IceWallUnsafe",
        "Ebonstone" => "EbonstoneWallUnsafe",
        "Crimstone" => "CrimstoneWallUnsafe",
        "Pearlstone" => "PearlstoneWallUnsafe",
        // Vanilla WorldGen.setMoss: GenVars.mossWall = 54 + mossType (CaveUnsafe..Cave5Unsafe).
        "GreenMoss" or "GreenMossBrick" => "CaveWallUnsafe",
        "BrownMoss" or "BrownMossBrick" => "Cave2WallUnsafe",
        "RedMoss" or "RedMossBrick" => "Cave3WallUnsafe",
        "BlueMoss" or "BlueMossBrick" => "Cave4WallUnsafe",
        "PurpleMoss" or "PurpleMossBrick" => "Cave5WallUnsafe",
        "LavaMoss" or "LavaMossBrick" or "KryptonMoss" or "KryptonMossBrick" or
            "XenonMoss" or "XenonMossBrick" or "ArgonMoss" or "ArgonMossBrick" or
            "VioletMoss" or "VioletMossBrick" or "RainbowMoss" or "RainbowMossBrick" =>
            "CaveWallUnsafe",
        "CorruptGrass" => "CorruptGrassWallUnsafe",
        "HallowedGrass" => "HallowedGrassWallUnsafe",
        "CrimsonGrass" => "CrimsonGrassWallUnsafe",
        "Sandstone" or "CorruptSandstone" or "CrimsonSandstone" or "HallowSandstone" =>
            "SandstoneWallUnsafe",
        "HardenedSand" or "CorruptHardenedSand" or "CrimsonHardenedSand" or "HallowHardenedSand" =>
            "HardenedSandWallUnsafe",
        "Marble" => "MarbleWallUnsafe",
        "Granite" => "GraniteWallUnsafe",
        "SpiderBlock" => "SpiderWallUnsafe",
        "AshBlock" or "AshGrass" or "HellstoneOre" or "Obsidian" => "ObsidianBackWallUnsafe",
        _ => null,
    };

    /// <summary>
    /// Cell-aware natural wall selection: Cavern Stone faces use deterministic coarse
    /// patches of vanilla CaveWall/moss variants (WallID 54..59,61,170/171,185) mixed
    /// with base StoneWall; Underworld Stone and Ash/Hellstone/Obsidian use
    /// ObsidianBackUnsafe (79).
    /// </summary>
    public static string? WallIdForCell(string? blockId, int depth, Vector3I cell)
    {
        if (blockId == "Stone")
        {
            if (depth >= 400) return "ObsidianBackWallUnsafe";
            if (depth >= 100)
            {
                int cx = cell.X >> 4, cy = cell.Y >> 3, cz = cell.Z >> 4;
                uint hash = CellHash(cx, cy, cz);
                uint roll = hash % 48u;
                if (roll >= 38u)
                    return CaveWallVariants[(int)(roll - 38u) % CaveWallVariants.Length];
            }
            return "StoneWall";
        }
        if (blockId is "LavaMoss" or "LavaMossBrick" or "KryptonMoss" or "KryptonMossBrick" or
            "XenonMoss" or "XenonMossBrick" or "ArgonMoss" or "ArgonMossBrick" or
            "VioletMoss" or "VioletMossBrick" or "RainbowMoss" or "RainbowMossBrick")
        {
            // Neon/Lava moss does not pin GenVars.mossWall in vanilla; keep a deterministic
            // cave wall variant so the block face still has a natural backdrop.
            uint hash = CellHash(cell.X >> 4, cell.Y >> 3, cell.Z >> 4);
            return CaveWallVariants[(int)(hash % (uint)CaveWallVariants.Length)];
        }
        return WallIdForBlock(blockId, depth);
    }

    private static uint CellHash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return h;
        }
    }

    public static int MaxWallDepth =>
        WorldPlan.NotTheBeesWorld ? WorldFeatures.NotTheBeesCrispyBottomDepth : UnderworldWallStreamMaxDepth;

    public static bool ChunkMayContainWalls(Vector3I chunk)
    {
        int minY = chunk.Y * ChunkSize;
        int maxY = minY + ChunkSize - 1;
        int centerX = chunk.X * ChunkSize + ChunkSize / 2;
        int centerZ = chunk.Z * ChunkSize + ChunkSize / 2;
        int surface = BiomeDetector.GetSurfaceHeight(centerX, centerZ);
        int depthBottom = surface - minY;
        int depthTop = surface - maxY;
        // Underground (5..100) and Cavern (100..400/408) depth bands.
        return depthBottom >= 5 && depthTop <= MaxWallDepth;
    }

    public void Tick(Main? main, double delta)
    {
        if (!IsActiveWorld || main?.Terrain == null || main.Walls == null || main.Persistence == null ||
            main.Player == null) return;
        var voxel = (Vector3I)main.Terrain.ToLocal(main.Player.GlobalPosition).Floor();
        var chunk = ChunkOf(voxel);
        if (chunk != _lastPlayerChunk)
        {
            _lastPlayerChunk = chunk;
            EnqueueAround(main, chunk);
        }
        ProcessBudget(main, ChunksPerTick);
    }

    private void EnqueueAround(Main main, Vector3I center)
    {
        for (int dy = -RadiusChunks; dy <= RadiusChunks; dy++)
            for (int dz = -RadiusChunks; dz <= RadiusChunks; dz++)
                for (int dx = -RadiusChunks; dx <= RadiusChunks; dx++)
                {
                    var chunk = center + new Vector3I(dx, dy, dz);
                    if (!ChunkMayContainWalls(chunk)) continue;
                    string key = ChunkKey(chunk);
                    if (main.Persistence.NaturalJungleWallChunks.Contains(key)) continue;
                    if (_queued.Add(chunk)) _pending.Enqueue(chunk);
                }
    }

    private int ProcessBudget(Main main, int budget)
    {
        int placed = 0;
        int processed = 0;
        while (processed < budget && _pending.Count > 0)
        {
            var chunk = _pending.Dequeue();
            _queued.Remove(chunk);
            if (main.Persistence.NaturalJungleWallChunks.Contains(ChunkKey(chunk))) continue;
            processed++;
            placed += SeedChunk(main, chunk, markSeeded: true);
        }
        return placed;
    }

    /// <summary>Regression helper: synchronously seed one 16^3 chunk.</summary>
    public int SeedChunkNowForTest(Main? main, Vector3I chunk) =>
        SeedChunk(main, chunk, markSeeded: true);

    /// <summary>Regression helper: drain queued chunks synchronously.</summary>
    public int FlushPendingForTest(Main? main, int maxChunks = 64) =>
        main == null ? 0 : ProcessBudget(main, Math.Max(1, maxChunks));

    private int SeedChunk(Main? main, Vector3I chunk, bool markSeeded)
    {
        if (!IsActiveWorld || main?.Terrain == null || main.Walls == null || main.Persistence == null) return 0;
        string key = ChunkKey(chunk);
        if (markSeeded && main.Persistence.NaturalJungleWallChunks.Contains(key)) return 0;
        if (!ChunkMayContainWalls(chunk))
        {
            if (markSeeded) MarkSeeded(main, key);
            return 0;
        }
        var origin = new Vector3I(chunk.X * ChunkSize, chunk.Y * ChunkSize, chunk.Z * ChunkSize);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        int placed = 0;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        tool.Channel = VoxelBuffer.ChannelId.ChannelType;
        using var buffer = new VoxelBuffer();
        buffer.Create(ChunkSize + 2, ChunkSize + 2, ChunkSize + 2);
        tool.Copy(origin - Vector3I.One, buffer, 1, withMetadata: false);
        for (int z = 0; z < ChunkSize; z++)
            for (int x = 0; x < ChunkSize; x++)
                for (int y = 0; y < ChunkSize; y++)
                {
                    int lx = x + 1, ly = y + 1, lz = z + 1;
                    int model = (int)buffer.GetVoxel(lx, ly, lz, channel);
                    if (model == 0) continue;
                    var cell = origin + new Vector3I(x, y, z);
                    int depth = BiomeDetector.GetSurfaceHeight(cell.X, cell.Z) - cell.Y;
                    if (depth < 5 || depth > MaxWallDepth) continue;
                    string? wallId = WallIdForCell(Blocks.Id(model), depth, cell);
                    if (string.IsNullOrEmpty(wallId)) continue;
                    // Not the Bees FinishNotTheBees wall conversion: Mud/Jungle walls are
                    // preserved, GrassUnsafe(63) maps to JungleUnsafe(64), Mushroom/Hive/
                    // generic walls become HiveWall (Wall_86/108).
                    if (WorldPlan.NotTheBeesWorld)
                    {
                        wallId = wallId == "GrassWallUnsafe"
                            ? "JungleWallUnsafe"
                            : WorldFeatures.NotTheBeesWallIdFor(wallId);
                    }
                    foreach (var dir in Directions)
                    {
                        if ((int)buffer.GetVoxel(lx + dir.X, ly + dir.Y, lz + dir.Z, channel) != 0) continue;
                        var normal = dir;
                        if (main.Walls.HasWall(cell, normal)) continue;
                        if (main.Walls.PlaceWallWithVariant(cell, normal, wallId, 0)) placed++;
                    }
                }
        if (placed > 0) WallsPlaced += placed;
        if (markSeeded) MarkSeeded(main, key);
        return placed;
    }

    private void MarkSeeded(Main main, string key)
    {
        if (main.Persistence.NaturalJungleWallChunks.Add(key)) ChunksSeeded++;
    }
}
