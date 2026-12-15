using System;
using Godot;

namespace Terraria3D;

/// <summary>Features are sampled in world space, independent of worker and chunk order.</summary>
internal static class WorldFeatures
{
    private static uint _seed;
    private static readonly FastNoiseLite Caverns = new() { Frequency = 0.038f, FractalOctaves = 2 };

    public const int SkyIslandCenterX = WorldPlan.SkyIslandX;
    public const int SkyIslandCenterZ = WorldPlan.SkyIslandZ;
    public static int SkyIslandTopY { get; private set; } = 94;

    public const int PondCenterX = WorldPlan.PondX;
    public const int PondCenterZ = WorldPlan.PondZ;
    public const int PondHalfX = 3; // interior cells 11..17 (7 blocks)
    public const int PondHalfZ = 2; // interior cells 10..14 (5 blocks)
    public static int PondTopY { get; private set; } = 51;

    public const int DungeonCenterX = WorldPlan.DungeonX;
    public const int DungeonCenterZ = WorldPlan.DungeonZ;
    public const int TempleCenterX = WorldPlan.TempleX;
    public const int TempleCenterZ = WorldPlan.TempleZ;
    public const int CorruptionCenterX = WorldPlan.CorruptionX;
    public const int CorruptionCenterZ = WorldPlan.CorruptionZ;
    public const int CrimsonCenterX = WorldPlan.CrimsonX;
    public const int CrimsonCenterZ = WorldPlan.CrimsonZ;
    public static int DungeonSurfaceY { get; private set; } = 55;
    public static int TempleSurfaceY { get; private set; } = 55;
    public static int CorruptionSurfaceY { get; private set; } = 55;
    public static int CrimsonSurfaceY { get; private set; } = 55;

    public static void Seed(int seed)
    {
        _seed = (uint)seed;
        Caverns.Seed = seed ^ 0x6c91;
        SkyIslandTopY = BiomeDetector.GetSurfaceHeight(SkyIslandCenterX, SkyIslandCenterZ) + 44;
        PondTopY = BiomeDetector.GetSurfaceHeight(PondCenterX, PondCenterZ);
        DungeonSurfaceY = BiomeDetector.GetSurfaceHeight(DungeonCenterX, DungeonCenterZ);
        TempleSurfaceY = BiomeDetector.GetSurfaceHeight(TempleCenterX, TempleCenterZ);
        CorruptionSurfaceY = BiomeDetector.GetSurfaceHeight(CorruptionCenterX, CorruptionCenterZ);
        CrimsonSurfaceY = BiomeDetector.GetSurfaceHeight(CrimsonCenterX, CrimsonCenterZ);
        WorldPlan.AetherCenterY = BiomeDetector.GetSurfaceHeight(WorldPlan.AetherX, WorldPlan.AetherZ)
            - WorldPlan.AetherSurfaceDepth;
    }

    private static void FillBox(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int y0, int y1, int z0, int z1, ushort block)
    {
        int ax = Math.Max(x0, origin.X), bx = Math.Min(x1, origin.X + size.X - 1);
        int ay = Math.Max(y0, origin.Y), by = Math.Min(y1, origin.Y + size.Y - 1);
        int az = Math.Max(z0, origin.Z), bz = Math.Min(z1, origin.Z + size.Z - 1);
        if (ax > bx || ay > by || az > bz) return;
        for (int z = az; z <= bz; z++)
            for (int x = ax; x <= bx; x++)
                for (int y = ay; y <= by; y++)
                    data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = block;
    }

    private static void BoxRing(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int y0, int y1, int z0, int z1, ushort block, bool roof = false, bool floor = false)
    {
        FillBox(data, origin, size, x0, x1, y0, y1, z0, z0, block);
        FillBox(data, origin, size, x0, x1, y0, y1, z1, z1, block);
        FillBox(data, origin, size, x0, x0, y0, y1, z0, z1, block);
        FillBox(data, origin, size, x1, x1, y0, y1, z0, z1, block);
        if (roof) FillBox(data, origin, size, x0, x1, y1, y1, z0, z1, block);
        if (floor) FillBox(data, origin, size, x0, x1, y0, y0, z0, z1, block);
    }

    /// <summary>
    /// Vanilla-inspired structures using authentic Terraria tile palettes:
    /// Blue/Pink/Green Brick Dungeon with surface tower and descending shaft,
    /// Lihzahrd Jungle Temple stepped ziggurat, Corruption Ebonstone chasm,
    /// and Crimson Crimstone/Flesh chasm.
    /// </summary>
    public static void GenerateStructures(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        GenerateDungeon(data, origin, size);
        GenerateJungleTemple(data, origin, size);
        GenerateCorruptionChasm(data, origin, size);
        GenerateCrimsonChasm(data, origin, size);
        GenerateAether(data, origin, size);
    }

    /// <summary>
    /// Deterministic Aether/Shimmer cavern from WorldPlan: a Pearlstone-lined ellipsoid
    /// with a glowing ShimmerBlock basin, carved deep below the surface clear of other sites.
    /// </summary>
    private static void GenerateAether(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = WorldPlan.AetherX, cz = WorldPlan.AetherZ, cy = WorldPlan.AetherCenterY;
        int rx = WorldPlan.AetherRadiusXZ, ry = WorldPlan.AetherRadiusY;
        int minX = cx - rx - 2, maxX = cx + rx + 2;
        int minZ = cz - rx - 2, maxZ = cz + rx + 2;
        int minY = cy - ry - 2, maxY = cy + ry + 2;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;
        ushort pearl = (ushort)Blocks.Model("Pearlstone");
        ushort shimmer = (ushort)Blocks.Model("ShimmerBlock");
        if (pearl == 0 || shimmer == 0) return;

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float nx = (x - cx) / (float)rx;
                float nz = (z - cz) / (float)rx;
                for (int y = y0; y <= y1; y++)
                {
                    float ny = (y - cy) / (float)ry;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.08f) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 0.80f)
                    {
                        float basin = cy - ry * 0.52f + ((int)(Hash(x >> 2, 77, z >> 2) & 7u) - 3) * 0.14f;
                        data[idx] = y <= basin ? shimmer : (ushort)0;
                    }
                    else
                    {
                        data[idx] = (Hash(x, y, z) & 7u) == 0 ? shimmer : pearl;
                    }
                }
            }
    }

    /// <summary>
    /// Apply the Hardmode V-strip conversion to a generated chunk buffer when Hardmode is active.
    /// Newly streamed chunks are converted deterministically just like vanilla StartHardmode.
    /// </summary>
    public static void ApplyHardmodeVStrip(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.HardmodeActive) return;
        int zMin = WorldPlan.SpawnZ - WorldPlan.VStripHalfExtentZ;
        int zMax = WorldPlan.SpawnZ + WorldPlan.VStripHalfExtentZ;
        if (origin.Z + size.Z <= zMin || origin.Z > zMax) return;
        int xMin = -WorldPlan.VSurfaceHalfWidth - WorldPlan.VStripHalfThickness - 1;
        int xMax = WorldPlan.VSurfaceHalfWidth + WorldPlan.VStripHalfThickness + 1;
        if (origin.X + size.X <= xMin || origin.X > xMax) return;

        for (int z = Math.Max(zMin, origin.Z); z <= Math.Min(zMax, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(xMin, origin.X); x <= Math.Min(xMax, origin.X + size.X - 1); x++)
            {
                int surface = BiomeDetector.GetSurfaceHeight(x, z);
                int yLo = Math.Max(origin.Y, surface - WorldPlan.VDepth - 2);
                int yHi = Math.Min(origin.Y + size.Y - 1, surface + 2);
                for (int y = yLo; y <= yHi; y++)
                {
                    if (!WorldPlan.IsHardmodeArmCell(x, y, z, surface, out string biome)) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    int model = data[idx];
                    if (model == 0) continue;
                    int next = WorldPlan.ConvertModel(model, biome);
                    if (next != model) data[idx] = (ushort)next;
                }
            }
    }

    private static void GenerateDungeon(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = DungeonCenterX, cz = DungeonCenterZ, top = DungeonSurfaceY;
        if (origin.X + size.X <= cx - 8 || origin.X > cx + 8 ||
            origin.Z + size.Z <= cz - 8 || origin.Z > cz + 8 ||
            origin.Y + size.Y <= top - 44 || origin.Y > top + 11) return;

        ushort blue = (ushort)Blocks.Model("BlueDungeonBrick");
        ushort pink = (ushort)Blocks.Model("PinkDungeonBrick");
        ushort green = (ushort)Blocks.Model("GreenDungeonBrick");

        // Surface entrance tower (9x9, hollow, with west doorway and open floor hole)
        FillBox(data, origin, size, cx - 4, cx + 4, top, top, cz - 4, cz + 4, blue);
        FillBox(data, origin, size, cx - 4, cx + 4, top + 8, top + 8, cz - 4, cz + 4, blue);
        FillBox(data, origin, size, cx - 4, cx + 4, top + 1, top + 7, cz - 4, cz - 4, blue);
        FillBox(data, origin, size, cx - 4, cx + 4, top + 1, top + 7, cz + 4, cz + 4, blue);
        FillBox(data, origin, size, cx - 4, cx - 4, top + 1, top + 7, cz - 4, cz + 4, blue);
        FillBox(data, origin, size, cx + 4, cx + 4, top + 1, top + 7, cz - 4, cz + 4, blue);
        FillBox(data, origin, size, cx - 3, cx + 3, top + 1, top + 7, cz - 3, cz + 3, 0);
        // West entrance and floor hole down the shaft
        FillBox(data, origin, size, cx - 7, cx - 5, top + 1, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 4, cx - 4, top + 1, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, top, top, cz - 1, cz + 1, 0);

        // Vertical dungeon shaft with colored brick bands and side chambers
        for (int y = top - 41; y <= top - 1; y++)
        {
            int band = ((top - y) / 9) % 3;
            ushort wall = band == 1 ? pink : (band == 2 ? green : blue);
            BoxRing(data, origin, size, cx - 2, cx + 2, y, y, cz - 2, cz + 2, wall, floor: y == top - 41, roof: false);
        }
        FillBox(data, origin, size, cx - 1, cx + 1, top - 40, top - 1, cz - 1, cz + 1, 0);
        // Keep the bottom brick floor at top - 41 solid beneath the shaft.

        // Lower dungeon rooms
        ushort[] roomWalls = [blue, pink, green];
        for (int i = 0; i < 2; i++)
        {
            int roomY = top - 16 - i * 16;
            int rx = i == 0 ? 6 : 5;
            int rz = i == 0 ? 5 : 6;
            BoxRing(data, origin, size, cx - rx, cx + rx, roomY, roomY + 4, cz - rz, cz + rz,
                roomWalls[i], roof: true, floor: true);
            FillBox(data, origin, size, cx - rx + 1, cx + rx - 1, roomY + 1, roomY + 3,
                cz - rz + 1, cz + rz - 1, 0);
            // chamber connects to the central shaft
            FillBox(data, origin, size, cx - 1, cx + 1, roomY + 1, roomY + 3, cz - 1, cz + 1, 0);
        }
    }

    private static void GenerateJungleTemple(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = TempleCenterX, cz = TempleCenterZ, top = TempleSurfaceY;
        if (origin.X + size.X <= cx - 9 || origin.X > cx + 9 ||
            origin.Z + size.Z <= cz - 9 || origin.Z > cz + 9 ||
            origin.Y + size.Y <= top - 15 || origin.Y > top + 10) return;

        ushort brick = (ushort)Blocks.Model("LihzahrdBrick");
        // Stepped ziggurat body
        int[] half = [6, 5, 4, 3, 2, 1];
        for (int layer = 0; layer < half.Length; layer++)
        {
            int h = half[layer];
            int y = top + 1 + layer;
            FillBox(data, origin, size, cx - h, cx + h, y, y, cz - h, cz + h, brick);
        }
        // Foundation into the ground
        FillBox(data, origin, size, cx - 6, cx + 6, top - 8, top, cz - 6, cz + 6, brick);

        // Entrance corridor from the west face + central shrine chamber
        FillBox(data, origin, size, cx - 8, cx - 1, top + 1, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 8, cx - 7, top + 1, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 3, cx + 3, top + 1, top + 3, cz - 3, cz + 3, 0);

        // Underground shrine room and connecting shaft
        BoxRing(data, origin, size, cx - 5, cx + 5, top - 13, top - 9, cz - 5, cz + 5, brick, roof: true, floor: true);
        FillBox(data, origin, size, cx - 4, cx + 4, top - 12, top - 10, cz - 4, cz + 4, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, top - 12, top + 1, cz - 1, cz + 1, 0);
    }

    private static void GenerateCorruptionChasm(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = CorruptionCenterX, cz = CorruptionCenterZ, top = CorruptionSurfaceY;
        if (origin.X + size.X <= cx - 7 || origin.X > cx + 7 ||
            origin.Z + size.Z <= cz - 7 || origin.Z > cz + 7 ||
            origin.Y + size.Y <= top - 38 || origin.Y > top + 3) return;
        ushort ebon = (ushort)Blocks.Model("Ebonstone");
        // Solid floor at the bottom of the chasm so its treasure chest rests on stone.
        FillBox(data, origin, size, cx - 2, cx + 2, top - 37, top - 37, cz - 2, cz + 2, ebon);
        for (int y = top - 36; y <= top + 1; y++)
        {
            int jag = (int)((Hash(cx, y >> 1, cz) >> 4) & 1u);
            float outer = 3.0f + jag * 0.6f;
            float inner = 1.3f;
            int x0 = Math.Max(cx - 4, origin.X), x1 = Math.Min(cx + 4, origin.X + size.X - 1);
            int z0 = Math.Max(cz - 4, origin.Z), z1 = Math.Min(cz + 4, origin.Z + size.Z - 1);
            if (y < origin.Y || y >= origin.Y + size.Y) continue;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                    if (d <= outer && d > inner)
                        data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = ebon;
                    else if (d <= inner)
                        data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = 0;
                }
        }
        // Corrupted surface patch around the chasm mouth
        for (int z = Math.Max(cz - 7, origin.Z); z <= Math.Min(cz + 7, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 7, origin.X); x <= Math.Min(cx + 7, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 7f) continue;
                for (int y = top; y <= top + 1; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 1.5f) data[idx] = 0;
                    else if (d <= 5.5f && (y == top || data[idx] != 0)) data[idx] = ebon;
                }
            }
    }

    private static void GenerateCrimsonChasm(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = CrimsonCenterX, cz = CrimsonCenterZ, top = CrimsonSurfaceY;
        if (origin.X + size.X <= cx - 9 || origin.X > cx + 9 ||
            origin.Z + size.Z <= cz - 9 || origin.Z > cz + 9 ||
            origin.Y + size.Y <= top - 32 || origin.Y > top + 4) return;
        ushort crim = (ushort)Blocks.Model("Crimstone");
        ushort flesh = (ushort)Blocks.Model("FleshBlock");
        for (int y = top - 30; y <= top + 2; y++)
        {
            int x0 = Math.Max(cx - 8, origin.X), x1 = Math.Min(cx + 8, origin.X + size.X - 1);
            int z0 = Math.Max(cz - 8, origin.Z), z1 = Math.Min(cz + 8, origin.Z + size.Z - 1);
            if (y < origin.Y || y >= origin.Y + size.Y) continue;
            float outer = y > top - 3 ? 5.0f : 3.6f;
            float inner = y > top - 3 ? 2.2f : 1.6f;
            float lining = inner + 1.1f;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= inner) data[idx] = 0;
                    else if (d <= lining) data[idx] = flesh;
                    else if (d <= outer) data[idx] = crim;
                }
        }
        // Solid crimson floor at the bottom of the chasm
        FillBox(data, origin, size, cx - 2, cx + 2, top - 31, top - 31, cz - 2, cz + 2, crim);
        // Crimson surface dome rim
        for (int z = Math.Max(cz - 9, origin.Z); z <= Math.Min(cz + 9, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 9, origin.X); x <= Math.Min(cx + 9, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 9f) continue;
                for (int y = top; y <= top + 2; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 2.2f) data[idx] = 0;
                    else if (d <= 7f && (y == top || data[idx] != 0)) data[idx] = d > 5.5f ? crim : flesh;
                }
            }
    }

    /// <summary>
    /// Carve a small rectangular starter pond with a 2-block-deep water basin and a bank rim
    /// at ground level. The water volume placed by Main fills the carved interior exactly.
    /// </summary>
    public static void CarveStarterPond(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        int cx = PondCenterX, cz = PondCenterZ;
        int top = PondTopY;
        int minX = cx - PondHalfX - 1, maxX = cx + PondHalfX + 1;
        int minZ = cz - PondHalfZ - 1, maxZ = cz + PondHalfZ + 1;
        int minY = top - 3, maxY = top;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort grass = (ushort)Blocks.Model("Grass");
        ushort stone = (ushort)Blocks.Model("Stone");
        int x0 = Math.Max(minX, origin.X);
        int x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z);
        int z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y);
        int y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                bool interior = Math.Abs(x - cx) <= PondHalfX && Math.Abs(z - cz) <= PondHalfZ;
                bool bank = Math.Abs(x - cx) == PondHalfX + 1 || Math.Abs(z - cz) == PondHalfZ + 1;
                if (!interior && !bank) continue;
                for (int y = y0; y <= y1; y++)
                {
                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (interior)
                    {
                        if (y == top - 3)
                            data[offset] = stone;
                        else if (y >= top - 2)
                            data[offset] = 0; // water basin cells (filled by FluidSystem)
                    }
                    else if (bank)
                    {
                        if (y < top && data[offset] == 0)
                            data[offset] = y == top - 1 ? grass : dirt;
                        else if (y == top)
                            data[offset] = grass;
                    }
                }
            }
    }

    /// <summary>
    /// Floating Sky Island: a solid grass-topped elliptical island in the sky that supports
    /// the Skyware chest. Deterministic in world space so overlapping chunks match exactly.
    /// </summary>
    public static void GenerateSkyIsland(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        const int cx = SkyIslandCenterX;
        const int cz = SkyIslandCenterZ;
        int top = SkyIslandTopY;
        int minX = cx - 11, maxX = cx + 11;
        int minZ = cz - 9, maxZ = cz + 9;
        int minY = top - 7, maxY = top + 1;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort stone = (ushort)Blocks.Model("Stone");
        int x0 = Math.Max(minX, origin.X);
        int x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z);
        int z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y);
        int y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    float dx = (x - cx) / 9.5f;
                    float dz = (z - cz) / 7.5f;
                    float dy = (y - (top - 2.6f)) / 3.4f;
                    float d = dx * dx + dz * dz + dy * dy;
                    if (d > 1f) continue;
                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    data[offset] = y == top ? grass : (y >= top - 2 ? dirt : stone);
                }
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

    /// <summary>
    /// Deterministic wild grass and flowers on Grass surface cells. Non-solid decoration
    /// generated like Terraria TileID.Plants/Plants2, cut by tools or replaced by placement.
    /// </summary>
    public static void PlantDecorations(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y + size.Y < 8 || origin.Y > 140) return;
        ushort grass = (ushort)Blocks.Model("Grass");
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        if (grass == 0 || tallGrass == 0 || marigold == 0 || blueFlower == 0) return;

        for (int z = origin.Z; z < origin.Z + size.Z; z++)
            for (int x = origin.X; x < origin.X + size.X; x++)
            {
                uint h = Hash(x, 733, z);
                if (h % 15 != 0) continue;
                string biomeName = BiomeDetector.GetGenerationBiome(x, z);
                if (!BiomeRegistry.Data.TryGetValue(biomeName, out var biome) || biome.SurfaceBlock != "Grass") continue;
                int ground = BiomeDetector.GetSurfaceHeight(x, z);
                int y = ground + 1;
                if (y <= origin.Y || y >= origin.Y + size.Y) continue;
                int baseIndex = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                int index = baseIndex + (y - origin.Y);
                if (data[index - 1] != grass || data[index] != 0) continue;
                uint pick = h >> 8;
                data[index] = pick % 7 == 0 ? marigold : (pick % 5 == 0 ? blueFlower : tallGrass);
            }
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
                if (Math.Abs(x - PondCenterX) <= PondHalfX + 2 && Math.Abs(z - PondCenterZ) <= PondHalfZ + 2) continue;
                if (Math.Abs(x - DungeonCenterX) <= 7 && Math.Abs(z - DungeonCenterZ) <= 7) continue;
                if (Math.Abs(x - TempleCenterX) <= 9 && Math.Abs(z - TempleCenterZ) <= 9) continue;
                if (Math.Abs(x - CorruptionCenterX) <= 8 && Math.Abs(z - CorruptionCenterZ) <= 8) continue;
                if (Math.Abs(x - CrimsonCenterX) <= 8 && Math.Abs(z - CrimsonCenterZ) <= 8) continue;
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
