using System;
using System.Buffers;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D;
using Terraria3D.modding.hooks;

partial class Generator : VoxelGeneratorScript
{
    private const VoxelBuffer.ChannelId Type = VoxelBuffer.ChannelId.ChannelType;

    public static readonly FastNoiseLite Noise = new()
    {
        Frequency = 0.0055f,
        FractalOctaves = 4,
    };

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
        var size = buffer.GetSize();
        int count = checked(size.X * size.Y * size.Z);
        var rental = ArrayPool<ushort>.Shared.Rent(count);
        try
        {
            // The native buffer stores contiguous vertical columns, in Z-X-Y order.
            var data = rental.AsSpan(0, count);
            data.Clear();
            FillTerrain(data, origin, size, 1 << lod);
            if (lod == 0)
            {
                WorldFeatures.CarveStarterPond(data, origin, size);
                WorldFeatures.GenerateSkyIsland(data, origin, size);
                WorldFeatures.PlantTrees(data, origin, size);
                WorldFeatures.PlantDecorations(data, origin, size);
                WorldFeatures.GenerateStructures(data, origin, size);
                if (WorldPlan.HardmodeActive)
                    WorldFeatures.ApplyHardmodeVStrip(data, origin, size);
            }

            if (buffer.GetChannelDepth((uint)Type) == VoxelBuffer.Depth.Depth16Bit)
                buffer.SetChannelFromByteArray(Type, MemoryMarshal.AsBytes(data));
            else
                for (int i = 0; i < count; i++)
                    buffer.SetVoxel(data[i], i / size.Y % size.X, i % size.Y, i / (size.Y * size.X), (uint)Type);
            buffer.CompressUniformChannels();
        }
        finally
        {
            ArrayPool<ushort>.Shared.Return(rental);
        }
    }

    private static void FillTerrain(Span<ushort> data, Vector3I origin, Vector3I size, int step)
    {
        for (int z = 0; z < size.Z; z++)
        for (int x = 0; x < size.X; x++)
        {
            int worldX = origin.X + x * step;
            int worldZ = origin.Z + z * step;
            var biome = BiomeRegistry.Data[BiomeDetector.GetGenerationBiome(worldX, worldZ)];
            int height = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
            if (height < origin.Y) continue;

            // Measure depth from the real surface, never from the top of this buffer.
            int end = Math.Min(size.Y, (height - origin.Y) / step + 1);
            var column = data.Slice((z * size.X + x) * size.Y, end);
            ushort rock = (ushort)Blocks.Model(biome.UndergroundBlock);
            ushort soil = (ushort)Blocks.Model(biome.SubsurfaceBlock);
            ushort surface = (ushort)Blocks.Model(biome.SurfaceBlock);
            for (int y = 0; y < end; y++)
            {
                int worldY = origin.Y + y * step;
                int depth = height - worldY;
                column[y] = depth switch
                {
                    0 => surface,
                    < 5 => soil,
                    _ => WorldFeatures.Underground(worldX, worldY, worldZ, depth, rock),
                };
            }
        }
    }

    public static int ConvertNoiseToHeight(float noise) => 50 + Mathf.RoundToInt(noise * 26);
}
