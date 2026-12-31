using System;
using System.Buffers;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D;
using Terraria3D.modding.hooks;

partial class Generator : VoxelGeneratorScript
{
    private const VoxelBuffer.ChannelId Type = VoxelBuffer.ChannelId.ChannelType;

    /// <summary>Number of chunks uploaded through the bulk byte-array path.</summary>
    public int BatchUploadCount { get; private set; }

    /// <summary>Number of chunks that had to fall back to per-voxel writes (unsupported depth).</summary>
    public int PerVoxelFallbackCount { get; private set; }

    /// <summary>Duration of the most recent chunk generation in milliseconds.</summary>
    public double LastGenerateMilliseconds { get; private set; }

    public int LastGeneratedVoxelCount { get; private set; }
    public int LastUploadDepthBytes { get; private set; }

    public static readonly FastNoiseLite Noise = new()
    {
        Frequency = 0.0055f,
        FractalOctaves = 4,
    };

    // Keep an extra native Variant reference to the shared generator.tres Resource so its
    // native RefCounted refcount never drops to 1 across scene reloads. In Godot 4.x C#,
    // dropping a RefCounted CSharpInstance to refcount 1 swaps its GCHandle to weak without
    // a lock, which races with Voxel Tools worker threads and the GC finalizer thread
    // (mono_object_disposed_baseref -> CRASH_COND(gchandle.is_released())).
    private static readonly Godot.Collections.Array _nativePin = [];

    public static void PinSharedInstance(VoxelGenerator? generator)
    {
        if (generator == null || _nativePin.Contains(generator))
            return;
        _nativePin.Add(generator);
    }

    public override int _GetUsedChannelsMask() => 1 << (int)Type;

    public static void SeedTerrainNoise(int seed)
    {
        Noise.Seed = seed;
        WorldFeatures.Seed(seed);
    }

    public override void _GenerateBlock(VoxelBuffer outBuffer, Vector3I originInVoxels, int lod)
    {
        InitTerrain(outBuffer, originInVoxels, lod);
        HookManager.Fire("ModifyChunk", outBuffer, originInVoxels, lod);
    }

    public void InitTerrain(VoxelBuffer buffer, Vector3I origin, int lod)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var size = buffer.GetSize();
        int count = checked(size.X * size.Y * size.Z);
        var rental = ArrayPool<ushort>.Shared.Rent(count);
        try
        {
            // The native buffer stores contiguous vertical columns, in Z-X-Y order.
            var data = rental.AsSpan(0, count);
            data.Clear();
            if (lod == 0)
            {
                // Generate one extra row above and one below the chunk so every
                // post-feature neighbor probe (FinalSeedCleanup, saved falling blocks,
                // natural herbs, ash plants) sees the actual generated neighbor instead
                // of a raw BaseBlock approximation; both padding rows are discarded
                // before upload, keeping overlap generation identical to larger buffers.
                int extSy = size.Y + 2;
                var extOrigin = origin - new Vector3I(0, 1, 0);
                var extSize = new Vector3I(size.X, extSy, size.Z);
                int extCount = checked(size.X * extSy * size.Z);
                var extRental = ArrayPool<ushort>.Shared.Rent(extCount);
                try
                {
                    var ext = extRental.AsSpan(0, extCount);
                    ext.Clear();
                    FillTerrain(ext, extOrigin, extSize, 1);
                    ApplyLod0WorldFeatures(ext, extOrigin, extSize);
                    RegisterGeneratedLeafFrames(ext, extOrigin, extSize);
                    // Vanilla WorldGen.FinalSeedCleanup runs after all worldgen passes and
                    // prevents generated floating Sand/Silt/Slush from immediately collapsing.
                    Terraria3D.world.SeedFinalCleanup.Apply(ext, extSize);
                    for (int z = 0; z < size.Z; z++)
                    {
                        for (int x = 0; x < size.X; x++)
                        {
                            int src = (z * size.X + x) * extSy + 1;
                            int dst = (z * size.X + x) * size.Y;
                            ext.Slice(src, size.Y).CopyTo(data.Slice(dst, size.Y));
                        }
                    }
                }
                finally
                {
                    ArrayPool<ushort>.Shared.Return(extRental);
                }
            }
            else
            {
                FillTerrain(data, origin, size, 1 << lod);
            }

            UploadChannel(buffer, data);
            buffer.CompressUniformChannels();
        }
        finally
        {
            ArrayPool<ushort>.Shared.Return(rental);
            watch.Stop();
            LastGenerateMilliseconds = watch.Elapsed.TotalMilliseconds;
            LastGeneratedVoxelCount = count;
        }
    }

    private static void RegisterGeneratedLeafFrames(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int baseIndex = (z * size.X + x) * size.Y;
                for (int y = 0; y < size.Y; y++)
                {
                    int model = data[baseIndex + y];
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (!Blocks.IsTreeFoliage(id)) continue;
                    int tileId = Blocks.TileId(id);
                    int fx = tileId == 323 ? 88 : 22;
                    int fy = fx == 22 ? 200 : 0;
                    WorldPersistence.RegisterGeneratedVoxelFrame(
                        new Vector3I(origin.X + x, origin.Y + y, origin.Z + z), fx, fy);
                }
            }
    }

    private static void ApplyLod0WorldFeatures(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (WorldPlan.RemixTerrainActive)
        {
            WorldFeatures.DecorateRemixMushroomPatches(data, origin, size);
            WorldFeatures.ApplyRemixExposedDirtGrass(data, origin, size);
        }
        WorldFeatures.CarveStarterPond(data, origin, size);
        WorldFeatures.GenerateSkyIslands(data, origin, size);
        WorldFeatures.GenerateSkyLakes(data, origin, size);
        WorldFeatures.PlantTrees(data, origin, size);
        WorldFeatures.PlantDecorations(data, origin, size);
        WorldFeatures.GenerateStructures(data, origin, size);
        // Remix Small/Large underworld bands fall outside the Medium-only y guard inside
        // GenerateUnderworldHousesAndAshForest, which would skip the spawn mound and drop
        // the player into raw terrain on entry. Stamp the same mound for those sizes.
        Terraria3D.world.RemixSpawnMound.Stamp(data, origin, size);
        if (WorldPlan.HardmodeActive)
            WorldFeatures.ApplyHardmodeVStrip(data, origin, size);
        if (WorldPlan.DrunkWorld && !WorldPlan.RemixTerrainActive)
            WorldFeatures.ApplyDrunkSnowNearJungleGrass(data, origin, size);
        if (WorldPlan.NotTheBeesWorld)
            WorldFeatures.ApplyNotTheBeesTerrain(data, origin, size);
        WorldFeatures.ApplyNaturalMoss(data, origin, size);
        WorldFeatures.PlaceNaturalHerbs(data, origin, size);
        WorldFeatures.ClearReservedStructureAir(data, origin, size);
        // Vanilla FinalizeSecretSeeds -> SecretSeed.worldIsInfected.DoWorldIsInfected:
        // a final world-wide Corruption/Crimson conversion after all other worldgen passes.
        if (WorldPlan.InfectedSeed)
        {
            Terraria3D.world.WorldConvertRules.ApplyInfectedWorld(data, origin, size,
                Terraria3D.world.WorldConvertRules.InfectedConversionType(
                    WorldPlan.Evil == "Crimson"));
        }
        if (WorldPlan.IsBounded)
            ClipToWorldBounds(data, origin, size);
    }

    private static void ClipToWorldBounds(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int minX = WorldPlan.MinWorldX, maxX = WorldPlan.MaxWorldX;
        int minY = WorldPlan.MinWorldY, maxY = WorldPlan.SkyCeilingY;
        int minZ = WorldPlan.MinWorldZ, maxZ = WorldPlan.MaxWorldZ;
        if (origin.X >= minX && origin.X + size.X - 1 <= maxX &&
            origin.Y >= minY && origin.Y + size.Y - 1 <= maxY &&
            origin.Z >= minZ && origin.Z + size.Z - 1 <= maxZ)
            return;

        for (int z = 0; z < size.Z; z++)
        {
            int worldZ = origin.Z + z;
            bool zOut = worldZ < minZ || worldZ > maxZ;
            for (int x = 0; x < size.X; x++)
            {
                int worldX = origin.X + x;
                int colBase = (z * size.X + x) * size.Y;
                if (zOut || worldX < minX || worldX > maxX)
                {
                    data.Slice(colBase, size.Y).Clear();
                    continue;
                }
                for (int y = 0; y < size.Y; y++)
                {
                    int worldY = origin.Y + y;
                    if (worldY < minY || worldY > maxY)
                        data[colBase + y] = 0;
                }
            }
        }
    }

    /// <summary>Test helper: generate only the base terrain (no LOD0 feature passes).</summary>
    public void InitBaseTerrainForTest(VoxelBuffer buffer, Vector3I origin, int lod)
    {
        var size = buffer.GetSize();
        int count = checked(size.X * size.Y * size.Z);
        var rental = ArrayPool<ushort>.Shared.Rent(count);
        try
        {
            var data = rental.AsSpan(0, count);
            data.Clear();
            FillTerrain(data, origin, size, 1 << lod);
            UploadChannel(buffer, data);
            buffer.CompressUniformChannels();
        }
        finally
        {
            ArrayPool<ushort>.Shared.Return(rental);
        }
    }

    /// <summary>Test helpers for deterministic natural moss worldgen diagnostics.</summary>
    public Godot.Collections.Dictionary NaturalMossBlobForTest(int gx, int gz, bool neon) =>
        WorldFeatures.NaturalMossBlobInfoForTest(gx, gz, neon);

    public int PrimaryMossStyleForXForTest(int x) => WorldFeatures.PrimaryMossStyleForX(x);

    public int NeonMossStyleForTest() => WorldFeatures.NeonMossStyle;

    public string GenerationBiomeForTest(int x, int z) => BiomeDetector.GetGenerationBiome(x, z);

    /// <summary>
    /// Copy the generated Z-X-Y voxel array into the buffer using one bulk interop call
    /// instead of per-voxel native transitions.
    /// </summary>
    private void UploadChannel(VoxelBuffer buffer, ReadOnlySpan<ushort> data)
    {
        var depth = buffer.GetChannelDepth((uint)Type);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            LastUploadDepthBytes = 2;
            BatchUploadCount++;
            buffer.SetChannelFromByteArray(Type, MemoryMarshal.AsBytes(data));
            return;
        }
        if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            int count = data.Length;
            byte[] converted = ArrayPool<byte>.Shared.Rent(count);
            try
            {
                for (int i = 0; i < count; i++)
                    converted[i] = data[i] > byte.MaxValue ? byte.MaxValue : (byte)data[i];
                LastUploadDepthBytes = 1;
                BatchUploadCount++;
                buffer.SetChannelFromByteArray(Type, converted.AsSpan(0, count));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(converted);
            }
            return;
        }
        PerVoxelFallbackCount++;
        int sx = buffer.GetSize().X, sy = buffer.GetSize().Y;
        LastUploadDepthBytes = depth switch
        {
            VoxelBuffer.Depth.Depth32Bit => 4,
            VoxelBuffer.Depth.Depth64Bit => 8,
            _ => 0,
        };
        for (int i = 0; i < data.Length; i++)
            buffer.SetVoxel(data[i], i / sy % sx, i % sy, i / (sy * sx), (uint)Type);
    }

    private static void FillTerrain(Span<ushort> data, Vector3I origin, Vector3I size, int step)
    {
        if (WorldPlan.RemixTerrainActive)
        {
            FillRemixTerrain(data, origin, size, step);
            return;
        }
        ushort sandModel = (ushort)Blocks.Model("Sand");
        ushort sandstoneModel = (ushort)Blocks.Model("Sandstone");
        bool bounded = WorldPlan.IsBounded;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int worldX = origin.X + x * step;
                int worldZ = origin.Z + z * step;
                if (bounded && !WorldPlan.IsWithinHorizontalBounds(worldX, worldZ)) continue;
                string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
                var biome = BiomeRegistry.Data[biomeName];
                int height = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
                if (height < origin.Y) continue;

                // Vanilla OceanSand: sandy beach topsoil & ocean floor inside the coastal strip.
                bool inOceanBeach = WorldPlan.IsInOceanBeachStrip(worldX, worldZ) && sandModel != 0;

                // Measure depth from the real surface, never from the top of this buffer.
                int end = Math.Min(size.Y, (height - origin.Y) / step + 1);
                var column = data.Slice((z * size.X + x) * size.Y, end);
                ushort rock = inOceanBeach && sandstoneModel != 0
                    ? sandstoneModel
                    : (ushort)Blocks.Model(biome.UndergroundBlock);
                ushort soil = inOceanBeach
                    ? sandModel
                    : (ushort)Blocks.Model(biome.SubsurfaceBlock);
                ushort surface = inOceanBeach
                    ? sandModel
                    : (ushort)Blocks.Model(biome.SurfaceBlock);
                int rockLayerDepth = WorldFeatures.GetRockLayerDepth(worldX, worldZ);

                for (int y = 0; y < end; y++)
                {
                    int worldY = origin.Y + y * step;
                    if (bounded && (worldY < WorldPlan.MinWorldY || worldY > WorldPlan.SkyCeilingY))
                    {
                        column[y] = 0;
                        continue;
                    }
                    int depth = height - worldY;
                    if (depth == 0)
                    {
                        column[y] = WorldFeatures.IsSurfaceCaveOpening(worldX, worldY, worldZ, depth)
                            ? (ushort)0
                            : surface;
                    }
                    else if (depth < 5)
                    {
                        column[y] = WorldFeatures.IsSurfaceCaveOpening(worldX, worldY, worldZ, depth)
                            ? (ushort)0
                            : soil;
                    }
                    else
                    {
                        column[y] = WorldFeatures.Underground(
                            worldX, worldY, worldZ, depth, rock, soil, biomeName, rockLayerDepth);
                    }
                }
            }
    }

    /// <summary>
    /// Don't Dig Up / Remix compressed 3D terrain. From the top down:
    /// upper inverted stone cavern (DirtInRocks swapped, depth 0..191), open cavern
    /// headroom (depth 192..219), relocated surface ground + soil + underground surface
    /// band (depth 220..329), Remix mushroom Mud band with exposed MushroomGrass
    /// (depth 330..394), then the unchanged absolute Underworld (depth >= 395).
    /// </summary>
    private static void FillRemixTerrain(Span<ushort> data, Vector3I origin, Vector3I size, int step)
    {
        ushort sandModel = (ushort)Blocks.Model("Sand");
        ushort sandstoneModel = (ushort)Blocks.Model("Sandstone");
        ushort mudModel = WorldFeatures.RemixMudModel();
        ushort mushroomGrassModel = WorldFeatures.RemixMushroomGrassModel();
        bool bounded = WorldPlan.IsBounded;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int worldX = origin.X + x * step;
                int worldZ = origin.Z + z * step;
                if (bounded && !WorldPlan.IsWithinHorizontalBounds(worldX, worldZ)) continue;
                string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
                var biome = BiomeRegistry.Data[biomeName];
                int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
                bool inOceanBeach = WorldPlan.IsInOceanBeachStrip(worldX, worldZ) && sandModel != 0;
                ushort rock = inOceanBeach && sandstoneModel != 0
                    ? sandstoneModel
                    : (ushort)Blocks.Model(biome.UndergroundBlock);
                ushort soil = inOceanBeach
                    ? sandModel
                    : (ushort)Blocks.Model(biome.SubsurfaceBlock);
                ushort surface = inOceanBeach
                    ? sandModel
                    : (ushort)Blocks.Model(biome.SurfaceBlock);
                int rockLayerDepth = WorldFeatures.GetRockLayerDepth(worldX, worldZ);

                // Fill only until the world bottom depth range; chunks above normalTop stay air.
                int end = Math.Min(size.Y, (normalTop - origin.Y) / step + 1);
                if (end <= 0) continue;
                var column = data.Slice((z * size.X + x) * size.Y, size.Y);
                bool aboveAir = true;
                int topWorldY = origin.Y + (end - 1) * step;
                if (topWorldY < normalTop)
                {
                    // Chunk starts below the sky: seed aboveAir from the actual base cell
                    // immediately above this buffer so deep-chunk top rows match overlap.
                    int aboveY = topWorldY + step;
                    aboveAir = aboveY > normalTop ||
                        WorldFeatures.RemixBaseBlock(worldX, aboveY, worldZ) == 0;
                }
                for (int y = end - 1; y >= 0; y--)
                {
                    int worldY = origin.Y + y * step;
                    if (bounded && (worldY < WorldPlan.MinWorldY || worldY > WorldPlan.SkyCeilingY))
                    {
                        column[y] = 0;
                        aboveAir = true;
                        continue;
                    }
                    int depthNormal = normalTop - worldY;
                    ushort block;
                    if (depthNormal < 0)
                    {
                        block = 0;
                    }
                    else if (depthNormal < WorldPlan.RemixCeilingDepth)
                    {
                        // Vanilla DirtInRocks swap: the upper inverted layer is Stone-dominant
                        // with sparse Dirt pockets instead of a grassy Dirt surface layer.
                        int pseudoDepth = depthNormal + 80;
                        block = WorldFeatures.Underground(
                            worldX, worldY, worldZ, pseudoDepth, rock, soil, biomeName, 1);
                        if (depthNormal == 0 && block == 0)
                            block = rock != 0 ? rock : (ushort)Blocks.Model("Stone");
                    }
                    else if (depthNormal < WorldPlan.RemixSurfaceGroundDepth)
                    {
                        // Open cavern headroom above the relocated surface band.
                        block = 0;
                    }
                    else if (depthNormal == WorldPlan.RemixSurfaceGroundDepth)
                    {
                        block = surface;
                    }
                    else if (depthNormal <= WorldPlan.RemixSurfaceGroundDepth + 4)
                    {
                        block = soil;
                    }
                    else if (depthNormal < WorldPlan.RemixMushroomLowDepth)
                    {
                        int remixDepth = depthNormal - WorldPlan.RemixSurfaceGroundDepth;
                        block = WorldFeatures.Underground(
                            worldX, worldY, worldZ, remixDepth, rock, soil, biomeName, rockLayerDepth);
                    }
                    else if (depthNormal < WorldPlan.RemixMushroomHighDepth)
                    {
                        int bandDepth = depthNormal - WorldPlan.RemixMushroomLowDepth;
                        block = WorldFeatures.RemixMushroomBandBlock(worldX, worldY, worldZ, bandDepth);
                        if (block != 0 && block == mudModel && aboveAir && mushroomGrassModel != 0)
                            block = mushroomGrassModel;
                    }
                    else
                    {
                        // Underworld bands keep the Medium-calibrated depth thresholds inside
                        // WorldFeatures.Underground/UnderworldBlock. Small/Large worlds scale
                        // Remix bands by VerticalScale, so normalize the depth passed in;
                        // Medium/Infinite (scale 1) stay byte-for-byte identical.
                        int underworldDepth = WorldPlan.VerticalScale == 1f
                            ? depthNormal
                            : Mathf.RoundToInt(depthNormal / WorldPlan.VerticalScale);
                        block = WorldFeatures.Underground(
                            worldX, worldY, worldZ, underworldDepth, rock, soil, biomeName, rockLayerDepth);
                    }
                    block = WorldFeatures.RemixFinishConvertBlock(block, worldX, worldY);
                    column[y] = block;
                    aboveAir = block == 0;
                }
            }
    }

    public static int ConvertNoiseToHeight(float noise) => 50 + Mathf.RoundToInt(noise * 26);
}
