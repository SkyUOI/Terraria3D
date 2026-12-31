using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class WorldFeatures
{
    /// <summary>
    /// Vanilla WorldGen.FinishDrunkGen converts SnowBlock (TileID 147) and IceBlock
    /// (TileID 161) within a 3x3 neighborhood of JungleGrass (TileID 60) into Mud
    /// (TileID 59). Compressed 3D mapping: report the min/max surface Y of natural
    /// JungleGrass columns in the surrounding 8 x/z neighbor columns (excluding ocean
    /// beach sand and carved surface-cave openings). A Snow/Ice voxel within Y +/- 1
    /// of that range converts to Mud in Drunk worlds.
    /// </summary>
    private static int NaturalJungleGrassSurfaceY(int x, int z)
    {
        if (WorldPlan.IsInOceanBeachStrip(x, z)) return -2;
        if (BiomeDetector.GetGenerationBiome(x, z) != "Jungle") return -2;
        int ny = BiomeDetector.GetSurfaceHeight(x, z);
        if (IsSurfaceCaveOpening(x, ny, z, 0)) return -2;
        return ny;
    }

    public static bool TryGetDrunkJungleGrassSurfaceRange(int x, int z, out int minY, out int maxY)
    {
        minY = int.MaxValue;
        maxY = int.MinValue;
        if (!WorldPlan.DrunkWorld || WorldPlan.RemixTerrainActive) return false;
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                int ny = NaturalJungleGrassSurfaceY(x + dx, z + dz);
                if (ny < 0) continue;
                if (ny < minY) minY = ny;
                if (ny > maxY) maxY = ny;
            }
        return minY != int.MaxValue;
    }

    public static bool IsDrunkSnowToMudCell(int x, int y, int z) =>
        TryGetDrunkJungleGrassSurfaceRange(x, z, out int minY, out int maxY) &&
        y >= minY - 1 && y <= maxY + 1;

    /// <summary>
    /// FinishDrunkGen snow-to-mud post-pass applied once to each generated chunk buffer
    /// (LOD0). Local JungleGrass cells convert Snow/Ice in their 3x3x3 neighborhood; the
    /// one-column ring outside the buffer supplies natural JungleGrass surface heights so
    /// conversions stay seam-free across chunk boundaries without querying biome/height
    /// noise for every interior Snow/Ice column.
    /// </summary>
    public static void ApplyDrunkSnowNearJungleGrass(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.DrunkWorld || WorldPlan.RemixTerrainActive) return;
        ushort snow = (ushort)Blocks.Model("Snow");
        ushort ice = (ushort)Blocks.Model("Ice");
        ushort mud = (ushort)Blocks.Model("Mud");
        ushort jungleGrass = (ushort)Blocks.Model("JungleGrass");
        if (mud == 0 || jungleGrass == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        bool hasSnowIce = false;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    ushort block = data[colBase + y];
                    if (block == snow || block == ice)
                    {
                        hasSnowIce = true;
                        continue;
                    }
                    if (block != jungleGrass) continue;
                    int x0 = Math.Max(0, x - 1), x1 = Math.Min(sx - 1, x + 1);
                    int y0 = Math.Max(0, y - 1), y1 = Math.Min(sy - 1, y + 1);
                    int z0 = Math.Max(0, z - 1), z1 = Math.Min(sz - 1, z + 1);
                    for (int nz = z0; nz <= z1; nz++)
                        for (int nx = x0; nx <= x1; nx++)
                        {
                            int nbBase = (nz * sx + nx) * sy;
                            for (int ny = y0; ny <= y1; ny++)
                            {
                                ushort nb = data[nbBase + ny];
                                if (nb == snow || nb == ice) data[nbBase + ny] = mud;
                            }
                        }
                }
            }
        if (!hasSnowIce) return;

        const int Unknown = int.MinValue;
        int[] ring = new int[(sx + 2) * (sz + 2)];
        Array.Fill(ring, Unknown);
        var heights = new int[8];
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                if (x != 0 && x != sx - 1 && z != 0 && z != sz - 1) continue;
                int colBase = (z * sx + x) * sy;
                bool columnSnowIce = false;
                for (int y = 0; y < sy; y++)
                {
                    ushort block = data[colBase + y];
                    if (block == snow || block == ice)
                    {
                        columnSnowIce = true;
                        break;
                    }
                }
                if (!columnSnowIce) continue;
                int heightCount = 0;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = x + dx, nz = z + dz;
                        if (nx >= 0 && nx < sx && nz >= 0 && nz < sz) continue;
                        int ridx = (nz + 1) * (sx + 2) + (nx + 1);
                        int h = ring[ridx];
                        if (h == Unknown)
                        {
                            h = NaturalJungleGrassSurfaceY(origin.X + nx, origin.Z + nz);
                            ring[ridx] = h;
                        }
                        if (h >= 0) heights[heightCount++] = h;
                    }
                if (heightCount == 0) continue;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    ushort block = data[idx];
                    if (block != snow && block != ice) continue;
                    int worldY = origin.Y + y;
                    for (int i = 0; i < heightCount; i++)
                    {
                        if (Math.Abs(worldY - heights[i]) <= 1)
                        {
                            data[idx] = mud;
                            break;
                        }
                    }
                }
            }
    }

    public static bool IsSurfaceCaveOpening(int x, int y, int z, int depth)
    {
        if (depth > 28) return false;
        if (x * x + z * z < 26 * 26) return false;
        if (WorldPlan.IsBounded
                ? Math.Abs(x) >= WorldPlan.OceanStartX - 8
                : (Math.Abs(x) >= WorldPlan.OceanStartX - 8 && Math.Abs(x) <= WorldPlan.OceanOuterEndX + 18 &&
                   Math.Abs(z) <= WorldPlan.MacroHalfZ + 22))
            return false;
        if (Math.Abs(x - PondCenterX) <= 8 && Math.Abs(z - PondCenterZ) <= 8) return false;
        if (WorldSiteRegistry.IsInsideSurfaceStructureExclusion(x, z)) return false;

        float sx = x + depth * 0.45f;
        float sz = z - depth * 0.30f;
        return SurfaceCaveNoise.GetNoise2D(sx, sz) > 0.64f;
    }

    public static ushort Underground(int x, int y, int z, int depth, ushort rock) =>
        Underground(x, y, z, depth, rock, _dirt != 0 ? _dirt : rock, "Forest", GetRockLayerDepth(x, z));

    /// <summary>Vanilla Remix GlowingMushroomPatches converts the Dirt layer below
    /// remixMushroomLayerLow to Mud (tile 59); compressed 3D mushroom band block.</summary>
    public static ushort RemixMushroomBandBlock(int x, int y, int z, int depthInBand)
    {
        EnsureBlockCache();
        ushort mud = _mud != 0 ? _mud : (_dirt != 0 ? _dirt : _stone);
        if (mud == 0) return 0;
        // Leave the top couple cells solid as the mud cap; below that open natural caves.
        if (depthInBand < 2) return mud;
        float n = Caverns.GetNoise3D(x, y * 1.25f, z);
        float ta = TunnelA.GetNoise3D(x, y * 1.15f, z);
        float tb = TunnelB.GetNoise3D(x + 41.3f, y * 1.15f - 17.9f, z - 29.1f);
        bool cave = n > 0.31f || (MathF.Abs(ta) < 0.115f && MathF.Abs(tb) < 0.115f);
        return cave ? (ushort)0 : mud;
    }

    public static ushort RemixMushroomGrassModel()
    {
        EnsureBlockCache();
        return _mushroomGrass != 0 ? _mushroomGrass : _mud;
    }

    public static ushort RemixMudModel()
    {
        EnsureBlockCache();
        return _mud != 0 ? _mud : _dirt;
    }

    /// <summary>
    /// Compressed 3D Remix base terrain model at one world cell (matching
    /// Generator.FillRemixTerrain before LOD0 decoration/structure passes). Used as the
    /// seam-free neighbor probe for FinishRemixWorld exposed-Dirt-to-Grass conversion
    /// outside the current chunk. Mushroom-band Mud/MushroomGrass surface variant is
    /// represented as Mud here; both are solid for exposure checks.
    /// </summary>
    public static ushort RemixBaseBlock(int worldX, int worldY, int worldZ)
    {
        ushort sandModel = (ushort)Blocks.Model("Sand");
        ushort sandstoneModel = (ushort)Blocks.Model("Sandstone");
        ushort mudModel = RemixMudModel();
        ushort mushroomGrassModel = RemixMushroomGrassModel();
        string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
        var biome = BiomeRegistry.Data[biomeName];
        int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
        int depthNormal = normalTop - worldY;
        if (depthNormal < 0) return 0;
        ushort Finish(ushort block) => RemixFinishConvertBlock(block, worldX, worldY);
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
        int rockLayerDepth = GetRockLayerDepth(worldX, worldZ);
        if (depthNormal < WorldPlan.RemixCeilingDepth)
        {
            int pseudoDepth = depthNormal + 80;
            ushort block = Underground(worldX, worldY, worldZ, pseudoDepth, rock, soil, biomeName, 1);
            if (depthNormal == 0 && block == 0)
                block = rock != 0 ? rock : (ushort)Blocks.Model("Stone");
            return Finish(block);
        }
        if (depthNormal < WorldPlan.RemixSurfaceGroundDepth) return 0;
        if (depthNormal == WorldPlan.RemixSurfaceGroundDepth) return Finish(surface);
        if (depthNormal <= WorldPlan.RemixSurfaceGroundDepth + 4) return Finish(soil);
        if (depthNormal < WorldPlan.RemixMushroomLowDepth)
        {
            int remixDepth = depthNormal - WorldPlan.RemixSurfaceGroundDepth;
            return Finish(Underground(worldX, worldY, worldZ, remixDepth, rock, soil, biomeName, rockLayerDepth));
        }
        if (depthNormal < WorldPlan.RemixMushroomHighDepth)
        {
            int bandDepth = depthNormal - WorldPlan.RemixMushroomLowDepth;
            ushort block = RemixMushroomBandBlock(worldX, worldY, worldZ, bandDepth);
            if (block != 0 && block == mudModel && mushroomGrassModel != 0)
                return Finish(mushroomGrassModel);
            return Finish(block);
        }
        return Finish(Underground(worldX, worldY, worldZ, depthNormal, rock, soil, biomeName, rockLayerDepth));
    }

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld converts active Dirt (TileID 0) in the Remix
    /// surface band (rockLayer &lt; y &lt; maxTilesY - 350) into Grass (TileID 2) whenever
    /// any neighboring tile is inactive/non-solid. Compressed 3D mapping: base-terrain
    /// LOD0 pass over depth RemixSurfaceGroundDepth..RemixMushroomLowDepth-1 using a
    /// 3x3x3 neighborhood; in-chunk neighbors read the generated array and boundary
    /// neighbors call RemixBaseBlock so chunk seams match overlap generation.
    /// </summary>
    public static void ApplyRemixExposedDirtGrass(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        if (origin.Y + size.Y <= -340 || origin.Y >= -100) return;
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort grass = (ushort)Blocks.Model("Grass");
        if (dirt == 0 || grass == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
                var biome = BiomeRegistry.Data[biomeName];
                int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != dirt) continue;
                    int worldY = origin.Y + y;
                    int depthNormal = normalTop - worldY;
                    if (depthNormal < WorldPlan.RemixSurfaceGroundDepth ||
                        depthNormal >= WorldPlan.RemixMushroomLowDepth)
                        continue;
                    bool exposed = false;
                    for (int dz = -1; dz <= 1 && !exposed; dz++)
                        for (int dx = -1; dx <= 1 && !exposed; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                if (dx == 0 && dy == 0 && dz == 0) continue;
                                int nx = x + dx, ny = y + dy, nz = z + dz;
                                ushort neighbor;
                                if ((uint)nx < (uint)sx && (uint)ny < (uint)sy && (uint)nz < (uint)sz)
                                    neighbor = data[(nz * sx + nx) * sy + ny];
                                else
                                    neighbor = RemixBaseBlock(worldX + dx, worldY + dy, worldZ + dz);
                                if (neighbor == 0)
                                {
                                    exposed = true;
                                    break;
                                }
                            }
                    if (exposed) data[idx] = RemixFinishConvertBlock(grass, worldX, worldY);
                }
            }
    }

    // Vanilla GlowingMushroomPatches (WorldGen.cs:10520) places seeded ShroomPatch
    // clusters in the Remix mushroom band. Compressed 3D mapping: a 2D grid of seeded
    // clusters in the band (depth RemixMushroomLowDepth..RemixMushroomHighDepth) with a
    // main ellipsoid + 2-3 satellite ellipsoids; blob interiors are open air caves,
    // inner shell is MushroomGrass and outer shell Mud. Giant GlowingMushroomBlock
    // mushrooms are stamped on deterministic cavity floors. All results are pure world
    // coordinates so chunk overlap/sub-buffer generation is identical.
    public const int RemixMushroomPatchCellSize = 40;

    private readonly record struct RemixMushroomBlob(int X, int Y, int Z, int Rx, int Ry, int Rz);

    private static bool TryGetRemixMushroomCluster(int gx, int gz, out int cx, out int cy,
        out int cz, out uint hash)
    {
        hash = Hash(gx, 0x5A00, gz);
        cx = cy = cz = 0;
        if ((hash & 3u) == 0) return false;
        cx = gx * RemixMushroomPatchCellSize + 12 + (int)((hash >> 2) % 17u);
        cz = gz * RemixMushroomPatchCellSize + 12 + (int)((hash >> 9) % 17u);
        int normalTop = BiomeDetector.GetSurfaceHeight(cx, cz);
        int depth = WorldPlan.RemixMushroomLowDepth + 14 + (int)((hash >> 16) % 33u);
        cy = normalTop - depth;
        return true;
    }

    private static RemixMushroomBlob GetRemixMushroomBlob(int gx, int gz, int cx, int cy, int cz,
        int blobIndex)
    {
        if (blobIndex == 0)
        {
            uint hx = Hash(gx, 0x5A02, gz), hy = Hash(gx, 0x5A03, gz), hz = Hash(gx, 0x5A04, gz);
            return new(cx, cy, cz, 7 + (int)(hx % 5u), 4 + (int)(hy % 3u), 7 + (int)(hz % 5u));
        }
        uint hs = Hash(gx, 0x5A10 + (blobIndex - 1), gz);
        int ox = (int)(hs % 25u) - 12;
        int oz = (int)((hs >> 8) % 25u) - 12;
        int oy = (int)((hs >> 16) % 5u) - 2;
        int rx = 3 + (int)((hs >> 20) % 3u);
        int rz = 3 + (int)((hs >> 24) % 3u);
        int ry = 3 + (int)((hs >> 28) % 2u);
        return new(cx + ox, cy + oy, cz + oz, rx, ry, rz);
    }

    private static float RemixMushroomBlobDistance(RemixMushroomBlob blob, int x, int y, int z)
    {
        float dx = (x - blob.X) / blob.Rx;
        float dy = (y - blob.Y) / blob.Ry;
        float dz = (z - blob.Z) / blob.Rz;
        float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float wobble = ((Hash(x, y ^ 0x5B00, z) & 7u) * 0.025f) - 0.0875f;
        return d + wobble;
    }

    private static bool InFixedGlowingMushroomBiomeZone(int x, int y, int z) =>
        Math.Abs(x - MushroomCenterX) <= 18 &&
        Math.Abs(y - MushroomCenterY) <= 10 &&
        Math.Abs(z - MushroomCenterZ) <= 16;

    private static ushort RemixMushroomClusterCell(ReadOnlySpan<RemixMushroomBlob> blobs,
        int x, int y, int z, ushort mud, ushort mushroomGrass)
    {
        float best = float.MaxValue;
        for (int i = 0; i < blobs.Length; i++)
        {
            float d = RemixMushroomBlobDistance(blobs[i], x, y, z);
            if (d < best) best = d;
        }
        if (best <= 0.68f) return 0;
        if (best <= 0.82f) return mushroomGrass != 0 ? mushroomGrass : mud;
        if (best <= 1.0f) return mud;
        return ushort.MaxValue;
    }

    public static bool HasRemixMushroomPatchCluster(int gx, int gz) =>
        (Hash(gx, 0x5A00, gz) & 3u) != 0;

    public static Vector3I RemixMushroomPatchClusterCenter(int gx, int gz) =>
        TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _)
            ? new Vector3I(cx, cy, cz)
            : Vector3I.Zero;

    /// <summary>Stamps Remix ShroomPatch cluster caves and giant glowing mushrooms into
    /// the generated LOD0 voxel buffer (world-coordinate deterministic, chunk-clipped).</summary>
    public static void DecorateRemixMushroomPatches(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        if (origin.Y + size.Y <= -380 || origin.Y >= -240) return;
        ushort mud = (ushort)Blocks.Model("Mud");
        ushort mushroomGrass = RemixMushroomGrassModel();
        ushort glow = (ushort)Blocks.Model("GlowingMushroomBlock");
        if (mud == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        static int FloorDiv(int v, int d) => v >= 0 ? v / d : (v - d + 1) / d;
        int gx0 = FloorDiv(origin.X - 22, RemixMushroomPatchCellSize);
        int gx1 = FloorDiv(origin.X + sx - 1 + 22, RemixMushroomPatchCellSize);
        int gz0 = FloorDiv(origin.Z - 22, RemixMushroomPatchCellSize);
        int gz1 = FloorDiv(origin.Z + sz - 1 + 22, RemixMushroomPatchCellSize);
        var blobBuffer = new RemixMushroomBlob[4];
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
            {
                if (!TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _))
                    continue;
                int satelliteCount = 2 + (int)(Hash(gx, 0x5A05, gz) & 1u);
                int blobCount = 1 + satelliteCount;
                for (int i = 0; i < blobCount; i++)
                    blobBuffer[i] = GetRemixMushroomBlob(gx, gz, cx, cy, cz, i);
                for (int blobIndex = 0; blobIndex < blobCount; blobIndex++)
                {
                    var b = blobBuffer[blobIndex];
                    int minX = Math.Max(b.X - b.Rx - 1, origin.X);
                    int maxX = Math.Min(b.X + b.Rx + 1, origin.X + sx - 1);
                    int minY = Math.Max(b.Y - b.Ry - 1, origin.Y);
                    int maxY = Math.Min(b.Y + b.Ry + 1, origin.Y + sy - 1);
                    int minZ = Math.Max(b.Z - b.Rz - 1, origin.Z);
                    int maxZ = Math.Min(b.Z + b.Rz + 1, origin.Z + sz - 1);
                    if (minX > maxX || minY > maxY || minZ > maxZ) continue;
                    for (int z = minZ; z <= maxZ; z++)
                        for (int x = minX; x <= maxX; x++)
                        {
                            int colBase = ((z - origin.Z) * sx + (x - origin.X)) * sy;
                            for (int y = minY; y <= maxY; y++)
                            {
                                if (InFixedGlowingMushroomBiomeZone(x, y, z)) continue;
                                float d = RemixMushroomBlobDistance(b, x, y, z);
                                if (d > 1.0f) continue;
                                ushort cell = d <= 0.68f
                                    ? (ushort)0
                                    : d <= 0.82f
                                        ? (mushroomGrass != 0 ? mushroomGrass : mud)
                                        : mud;
                                data[colBase + (y - origin.Y)] = cell;
                            }
                        }
                }
                if (glow == 0) continue;
                for (int blobIndex = 0; blobIndex < blobCount; blobIndex++)
                {
                    var blob = blobBuffer[blobIndex];
                    int mushroomCount = blobIndex == 0 ? 2 : 1;
                    for (int k = 0; k < mushroomCount; k++)
                    {
                        uint hm = Hash(gx, 0x5A20 + blobIndex * 8 + k, gz);
                        int spanX = Math.Max(1, blob.Rx / 3);
                        int spanZ = Math.Max(1, blob.Rz / 3);
                        int ox = (int)(hm % (uint)(spanX * 2 + 1)) - spanX;
                        int oz = (int)((hm >> 8) % (uint)(spanZ * 2 + 1)) - spanZ;
                        int mx = blob.X + ox, mz = blob.Z + oz;
                        int baseY = int.MinValue;
                        for (int y = blob.Y - blob.Ry - 1; y <= blob.Y; y++)
                        {
                            if (RemixMushroomClusterCell(blobBuffer.AsSpan(0, blobCount), mx, y, mz, mud, mushroomGrass) == 0)
                            {
                                baseY = y;
                                break;
                            }
                        }
                        if (baseY == int.MinValue) continue;
                        int height = 3 + (int)((hm >> 16) % 3u);
                        int topY = baseY + height;
                        for (int dy = 0; dy < height; dy++)
                            SetRemixPatchSolidCell(data, origin, size, mx, baseY + dy, mz, glow);
                        int capRadius = blobIndex == 0 ? 2 : 1;
                        for (int dz = -capRadius; dz <= capRadius; dz++)
                            for (int dx = -capRadius; dx <= capRadius; dx++)
                            {
                                if (capRadius == 2 && Math.Abs(dx) == 2 && Math.Abs(dz) == 2) continue;
                                SetRemixPatchSolidCell(data, origin, size, mx + dx, topY, mz + dz, glow);
                            }
                        if (capRadius == 2)
                            for (int dz = -1; dz <= 1; dz++)
                                for (int dx = -1; dx <= 1; dx++)
                                    SetRemixPatchSolidCell(data, origin, size, mx + dx, topY - 1, mz + dz, glow);
                    }
                }
            }
        ushort plants = (ushort)Blocks.Model("MushroomPlants");
        if (plants == 0 || mushroomGrass == 0) return;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                int normalTop = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int worldY = origin.Y + y;
                    int depth = normalTop - worldY;
                    if (depth < WorldPlan.RemixMushroomLowDepth ||
                        depth >= WorldPlan.RemixMushroomHighDepth)
                        continue;
                    if (InFixedGlowingMushroomBiomeZone(worldX, worldY, worldZ)) continue;
                    bool floorGrass = y > 0
                        ? data[idx - 1] == mushroomGrass
                        : RemixMushroomBandFloorIsGrassBelow(worldX, worldY - 1, worldZ, mud, mushroomGrass);
                    if (!floorGrass) continue;
                    if ((Hash(worldX, 0x71A1, worldZ) % 10u) != 0) continue;
                    data[idx] = plants;
                }
            }
    }

    private static bool RemixMushroomBandFloorIsGrassBelow(int x, int y, int z, ushort mud,
        ushort mushroomGrass)
    {
        if (InFixedGlowingMushroomBiomeZone(x, y, z))
            return RemixBaseBlock(x, y, z) != 0;
        ushort model = ushort.MaxValue;
        static int FloorDiv(int v, int d) => v >= 0 ? v / d : (v - d + 1) / d;
        int gx0 = FloorDiv(x - 18, RemixMushroomPatchCellSize);
        int gx1 = FloorDiv(x + 18, RemixMushroomPatchCellSize);
        int gz0 = FloorDiv(z - 18, RemixMushroomPatchCellSize);
        int gz1 = FloorDiv(z + 18, RemixMushroomPatchCellSize);
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
            {
                if (!TryGetRemixMushroomCluster(gx, gz, out int cx, out int cy, out int cz, out _))
                    continue;
                int satelliteCount = 2 + (int)(Hash(gx, 0x5A05, gz) & 1u);
                for (int b = 0; b <= satelliteCount; b++)
                {
                    var blob = GetRemixMushroomBlob(gx, gz, cx, cy, cz, b);
                    float d = RemixMushroomBlobDistance(blob, x, y, z);
                    if (d > 1.0f) continue;
                    model = d <= 0.68f ? (ushort)0 : d <= 0.82f ? mushroomGrass : mud;
                }
            }
        if (model != ushort.MaxValue) return model == mushroomGrass;
        // In the band, any solid base cell under an air cell vertically exposes Mud to air,
        // which FillRemixTerrain turns into MushroomGrass (same as RemixBaseBlock's solidity).
        return RemixBaseBlock(x, y, z) != 0;
    }

    private static void SetRemixPatchSolidCell(Span<ushort> data, Vector3I origin, Vector3I size,
        int worldX, int worldY, int worldZ, ushort model)
    {
        if (InFixedGlowingMushroomBiomeZone(worldX, worldY, worldZ)) return;
        int x = worldX - origin.X, y = worldY - origin.Y, z = worldZ - origin.Z;
        if ((uint)x >= (uint)size.X || (uint)y >= (uint)size.Y || (uint)z >= (uint)size.Z) return;
        data[(z * size.X + x) * size.Y + y] = model;
    }

    // Vanilla WorldGen.FinishGetGoodWorld scans every active Ash tile (TileID 57) and
    // converts 1/15 of them into full-lava pockets (unless Remix worldgen is active).
    // The 3D world has no cheap per-tile liquid byte, so the pass is compressed to the
    // Hell Fortress Underworld floor region and backed by persistent FluidSystem cells.
    public const int GoodAshLavaRegionHalfX = 28;
    public const int GoodAshLavaRegionHalfZ = 24;
    public const int GoodAshLavaSelectionModulus = 15;

    public static bool IsInGoodAshLavaRegion(int x, int z) =>
        Math.Abs(x - HellFortCenterX) <= GoodAshLavaRegionHalfX &&
        Math.Abs(z - HellFortCenterZ) <= GoodAshLavaRegionHalfZ;

    private static bool GoodAshLavaRoll(int x, int y, int z) =>
        (Hash(x ^ 0x57A5, y ^ 0x1F, z ^ 0x0A57) % GoodAshLavaSelectionModulus) == 0;
}
