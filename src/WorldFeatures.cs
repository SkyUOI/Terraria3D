using System;
using Godot;

namespace Terraria3D;

/// <summary>Features are sampled in world space, independent of worker and chunk order.</summary>
internal static class WorldFeatures
{
    private static uint _seed;
    private static readonly FastNoiseLite Caverns = new() { Frequency = 0.038f, FractalOctaves = 2 };

    public static void Seed(int seed)
    {
        _seed = (uint)seed;
        Caverns.Seed = seed ^ 0x6c91;
    }

    // Stable across .NET versions, unlike string.GetHashCode or a shared RNG.
    private static uint Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = _seed ^ (uint)x * 0x9e3779b1u ^ (uint)y * 0x85ebca77u ^ (uint)z * 0xc2b2ae3du;
            h = (h ^ (h >> 16)) * 0x7feb352du;
            h = (h ^ (h >> 15)) * 0x846ca68bu;
            return h ^ (h >> 16);
        }
    }

    public static ushort Underground(int x, int y, int z, int depth, ushort rock)
    {
        // Underworld layer deep below caverns: wide open volcanic caves + Hellstone/Obsidian
        if (depth >= 180)
        {
            if (Caverns.GetNoise3D(x * 0.75f, y * 1.1f, z * 0.75f) > 0.12f) return 0;
            uint uh = Hash(x >> 3, y >> 3, z >> 3);
            if ((uh & 3) == 0 && Blocks.Model("GoldOre") > 0)
                return (ushort)Blocks.Model("GoldOre");
            return rock;
        }

        // Underground Cabin: deterministic wood-framed room carved in cavern pockets
        if (depth >= 24 && depth <= 90)
        {
            int cx = x >> 5, cy = y >> 4, cz = z >> 5;
            uint ch = Hash(cx, cy, cz);
            if ((ch % 29) == 0)
            {
                int lx = x & 31, ly = y & 15, lz = z & 31;
                if (lx >= 10 && lx <= 20 && ly >= 4 && ly <= 9 && lz >= 10 && lz <= 20)
                {
                    bool shell = lx == 10 || lx == 20 || ly == 4 || ly == 9 || lz == 10 || lz == 20;
                    return shell ? (ushort)Blocks.Model("Wood") : (ushort)0;
                }
            }
        }

        // Leave a roof below the topsoil. Caves widen in the cavern layer.
        float threshold = depth switch { < 12 => 0.56f, < 100 => 0.39f, _ => 0.27f };
        if (Caverns.GetNoise3D(x, y * 1.25f, z) > threshold) return 0;

        // A jittered vein inside each 8³ cell. Arithmetic shifts also work west
        // of the origin and below zero; no seams or periodic missing ore there.
        uint h = Hash(x >> 3, y >> 3, z >> 3);
        if ((h & 1) == 0) return rock;
        int dx = (x & 7) - 2 - (int)((h >> 1) & 3);
        int dy = (y & 7) - 2 - (int)((h >> 3) & 3);
        int dz = (z & 7) - 2 - (int)((h >> 5) & 3);
        if (dx * dx + 2 * dy * dy + dz * dz > 2 + ((h >> 7) & 3)) return rock;
        uint rarity = (h >> 10) % 100;
        string ore = rarity switch
        {
            < 10 when depth >= 60 => "GoldOre",
            < 30 when depth >= 25 => "SilverOre",
            < 60 when depth >= 10 => "IronOre",
            _ => "CopperOre"
        };
        return (ushort)Blocks.Model(ore);
    }

    public static void PlantTrees(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        const int radius = 5;
        const int cellSize = 10;
        if (origin.Y + size.Y < 8 || origin.Y > 140) return;
        ushort trunk = (ushort)Blocks.Model("Trunk");
        ushort leaves = (ushort)Blocks.Model("Leaves");

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

        // Include neighbouring cells whose canopies, branches, or roots cross a chunk edge.
        int minCz = FloorDiv(origin.Z - radius, cellSize);
        int maxCz = FloorDiv(origin.Z + size.Z - 1 + radius, cellSize);
        int minCx = FloorDiv(origin.X - radius, cellSize);
        int maxCx = FloorDiv(origin.X + size.X - 1 + radius, cellSize);

        for (int cz = minCz; cz <= maxCz; cz++)
        for (int cx = minCx; cx <= maxCx; cx++)
        {
            uint h = Hash(cx, 131, cz);
            int x = cx * cellSize + (int)(h % (cellSize - 2)) + 1;
            int z = cz * cellSize + (int)((h >> 4) % (cellSize - 2)) + 1;
            if (Math.Abs(x) < 7 && Math.Abs(z) < 7) continue;
            string biome = BiomeDetector.GetGenerationBiome(x, z);
            if (biome == "Desert" || (biome != "Jungle" && (h >> 8) % 5 < 2)) continue;

            int ground = BiomeDetector.GetSurfaceHeight(x, z);
            // Tall, slender Terraria-style trunk (11..19 blocks tall)
            int trunkHeight = 11 + (int)((h >> 12) % 9);
            int crown = ground + trunkHeight;
            int crownRadius = 3 + (int)((h >> 18) & 1); // 3 or 4 blocks wide
            int crownTop = crown + 3;
            int crownBottom = crown - 2;
            if (origin.Y > crownTop || origin.Y + size.Y <= ground + 1) continue;

            // 1. Trunk & Terraria-style flared roots at ground+1
            int rootMask = (int)((h >> 20) & 0xF);
            if (rootMask == 0) rootMask = 0b0101;

            // 2. Side branches along upper-middle trunk (up to 2 branches)
            int branchCount = 1 + (int)((h >> 24) & 1);
            int b1Dir = (int)((h >> 25) & 3);
            int b1Y = ground + 5 + (int)((h >> 27) % Math.Max(1, trunkHeight - 8));
            int b1HasLeaves = (int)((h >> 30) & 1);
            int b2Dir = (b1Dir + 1 + (int)((h >> 16) & 1)) & 3;
            int b2Y = Math.Min(crownBottom - 1, b1Y + 2 + (int)((h >> 17) & 1));

            static (int dx, int dz) DirOffset(int dir) => dir switch
            {
                0 => (1, 0),
                1 => (-1, 0),
                2 => (0, 1),
                _ => (0, -1)
            };

            var (b1x, b1z) = DirOffset(b1Dir);
            var (b2x, b2z) = DirOffset(b2Dir);

            int minWz = Math.Max(z - crownRadius - 1, origin.Z);
            int maxWz = Math.Min(z + crownRadius + 1, origin.Z + size.Z - 1);
            int minWx = Math.Max(x - crownRadius - 1, origin.X);
            int maxWx = Math.Min(x + crownRadius + 1, origin.X + size.X - 1);

            for (int wz = minWz; wz <= maxWz; wz++)
            for (int wx = minWx; wx <= maxWx; wx++)
            {
                int dx = wx - x;
                int dz = wz - z;
                int r2 = dx * dx + dz * dz;
                int offset = ((wz - origin.Z) * size.X + wx - origin.X) * size.Y;

                int minWy = Math.Max(ground + 1, origin.Y);
                int maxWy = Math.Min(crownTop, origin.Y + size.Y - 1);

                for (int wy = minWy; wy <= maxWy; wy++)
                {
                    ref ushort cell = ref data[offset + wy - origin.Y];

                    // Main slender trunk
                    if (r2 == 0 && wy <= crown)
                    {
                        cell = trunk;
                        continue;
                    }

                    // Flared roots at base (ground + 1)
                    if (wy == ground + 1 && r2 == 1)
                    {
                        int dirBit = dx == 1 ? 1 : dx == -1 ? 2 : dz == 1 ? 4 : 8;
                        if ((rootMask & dirBit) != 0 && cell == 0)
                        {
                            cell = trunk;
                            continue;
                        }
                    }

                    // Branch 1 (wood stub + optional leaf tuft)
                    if (wy == b1Y && dx == b1x && dz == b1z && cell == 0)
                    {
                        cell = trunk;
                        continue;
                    }
                    if (b1HasLeaves == 1 && cell == 0 &&
                        Math.Abs(dx - b1x * 2) <= 1 && Math.Abs(dz - b1z * 2) <= 1 &&
                        (wy == b1Y || wy == b1Y + 1) &&
                        (dx - b1x * 2) * (dx - b1x * 2) + (dz - b1z * 2) * (dz - b1z * 2) + (wy - b1Y) <= 1)
                    {
                        cell = leaves;
                        continue;
                    }

                    // Branch 2 (wood stub + leaf tuft)
                    if (branchCount >= 2 && b2Y > b1Y && b2Y < crownBottom)
                    {
                        if (wy == b2Y && dx == b2x && dz == b2z && cell == 0)
                        {
                            cell = trunk;
                            continue;
                        }
                        if (cell == 0 &&
                            Math.Abs(dx - b2x * 2) <= 1 && Math.Abs(dz - b2z * 2) <= 1 &&
                            (wy == b2Y || wy == b2Y + 1) &&
                            (dx - b2x * 2) * (dx - b2x * 2) + (dz - b2z * 2) * (dz - b2z * 2) + (wy - b2Y) <= 1)
                        {
                            cell = leaves;
                            continue;
                        }
                    }

                    // Lush, rounded Terraria-style multi-layered canopy
                    if (cell == 0 && wy >= crownBottom && wy <= crownTop)
                    {
                        float dy = (wy - (crown + 0.5f)) * 1.15f;
                        float dist2 = r2 + dy * dy;
                        float edgeNoise = ((Hash(wx, wy, wz) & 7) - 3) * 0.35f;
                        float maxR2 = crownRadius * crownRadius + 0.5f + edgeNoise;
                        if (dist2 <= maxR2)
                            cell = leaves;
                    }
                }
            }
        }
    }
}
