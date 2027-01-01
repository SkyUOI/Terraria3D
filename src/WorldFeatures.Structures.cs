using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class WorldFeatures
{
    /// <summary>True inside any ruined Underworld house or fortress footprint box (cleared/
    /// re-walled by StampHellHouse); no AshGrass flora is placed in those cells.</summary>
    private static bool IsInUnderworldStructureFootprint(int x, int y, int z)
    {
        const int half = 6;
        const int height = 14;
        static bool InHouse(int x, int y, int z, int hx, int hz, int floorY) =>
            Math.Abs(x - hx) <= half + 2 && Math.Abs(z - hz) <= half + 2 &&
            y >= floorY - 10 && y <= floorY + height + 2;
        if (InHouse(x, y, z, HellFortCenterX, HellFortCenterZ, HellFortFloorY)) return true;

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;
        const int grid = 56;
        int minGx = FloorDiv(x - 70, grid), maxGx = FloorDiv(x + 70, grid);
        int minGz = FloorDiv(z - 70, grid), maxGz = FloorDiv(z + 70, grid);
        for (int gz = minGz; gz <= maxGz; gz++)
            for (int gx = minGx; gx <= maxGx; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (Math.Abs(hx - HellFortCenterX) < 22 && Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                if (InHouse(x, y, z, hx, hz, floorY)) return true;
            }
        return false;
    }

    private static bool IsRemixMoundOverwriteCell(int x, int y, int z)
    {
        int rx = RemixMoundHalfX, rz = RemixMoundHalfZ;
        float nx = x / (float)rx, nz = z / (float)rz;
        if (nx * nx + nz * nz <= 1.0f &&
            y >= RemixSpawnFloorY - 6 && y <= RemixSpawnFloorY + 16)
            return true;
        float lx = x / (float)(rx + 1), lz = z / (float)(rz + 1);
        float ld = lx * lx + lz * lz;
        return y == RemixSpawnFloorY + 1 && ld <= 1.0f && ld >= 0.72f;
    }

    private static bool IsRemixMoundAshGrassSurface(int x, int y, int z)
    {
        int floorY = RemixSpawnFloorY;
        int rx = RemixMoundHalfX, rz = RemixMoundHalfZ;
        if (y == floorY)
        {
            float nx = x / (float)rx, nz = z / (float)rz;
            if (nx * nx + nz * nz > 1.0f) return false;
            bool core = Math.Abs(x) <= 6 && Math.Abs(z) <= 5;
            return !core;
        }
        if (y == floorY + 1)
        {
            // Deterministic Remix mound Ash Trees root at floorY+1; those cells are trunks,
            // not exposed AshGrass.
            (int tx, int tz)[] trees = [(8, 4), (-8, -3), (4, 7), (-5, -7)];
            foreach (var (tx, tz) in trees)
                if (x == tx && z == tz) return false;
            float lx = x / (float)(rx + 1), lz = z / (float)(rz + 1);
            float ld = lx * lx + lz * lz;
            return ld <= 1.0f && ld >= 0.72f;
        }
        return false;
    }

    /// <summary>
    /// Vanilla Aether/Shimmer cavern on the Jungle side outer cavern: Pearlstone-lined
    /// ellipsoid with a recessed 21x21 Shimmer pool five cells deep, two level cave
    /// openings along +/-X (ShimmerMakeBiomeOpening), and a walkable Pearlstone floor.
    /// FluidSystem adds the matching "AetherShimmer" static Shimmer volume at the same cells.
    /// </summary>
    private static void GenerateAetherAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        int rx = WorldPlan.AetherRadiusXZ, ry = WorldPlan.AetherRadiusY;
        int floorY = cy - ry / 2;
        int poolSolidY = floorY - AetherPoolDepth;
        int tunnelHalfZ = 2;
        int tunnelReach = rx + 18;
        int minX = cx - tunnelReach - 1, maxX = cx + tunnelReach + 1;
        int minZ = cz - rx - 2, maxZ = cz + rx + 2;
        int minY = poolSolidY - 2, maxY = cy + ry + 2;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;
        ushort pearl = (ushort)Blocks.Model("Pearlstone");
        if (pearl == 0) return;

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(maxY, origin.Y + size.Y - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        // Ellipsoid shell/floor bounds (tunnel reach is larger than the ellipsoid on X).
        int ex0 = Math.Max(cx - rx - 2, x0), ex1 = Math.Min(cx + rx + 2, x1);
        int ez0 = Math.Max(cz - rx - 2, z0), ez1 = Math.Min(cz + rx + 2, z1);
        for (int z = ez0; z <= ez1; z++)
            for (int x = ex0; x <= ex1; x++)
            {
                float nx = (x - cx) / (float)rx;
                float nz = (z - cz) / (float)rx;
                bool inPoolXZ = Math.Abs(x - cx) <= AetherPoolHalfXZ && Math.Abs(z - cz) <= AetherPoolHalfXZ;
                for (int y = y0; y <= y1; y++)
                {
                    float ny = (y - cy) / (float)ry;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.08f) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 0.80f)
                    {
                        if (inPoolXZ && y > poolSolidY && y <= floorY)
                        {
                            // Recessed pool basin; FluidSystem's AetherShimmer volume fills
                            // cells floorY-(depth-1) .. floorY (vanilla Shimmer liquid).
                            data[idx] = 0;
                        }
                        else if (y <= floorY)
                        {
                            data[idx] = pearl; // floor, pool floor, rim and basement
                        }
                        else
                        {
                            data[idx] = 0; // open cavern air above the Shimmer surface
                        }
                    }
                    else
                    {
                        data[idx] = pearl; // outer Pearlstone shell
                    }
                }
            }

        // Two cave openings on the +/-X sides (vanilla ShimmerMakeBiomeOpening): a 5x5
        // tunnel at floor level linking the Aether to surrounding caverns.
        int tx0 = Math.Max(x0, cx - tunnelReach), tx1 = Math.Min(x1, cx + tunnelReach);
        int tz0 = Math.Max(z0, cz - tunnelHalfZ), tz1 = Math.Min(z1, cz + tunnelHalfZ);
        if (tx0 <= tx1 && tz0 <= tz1)
        {
            for (int x = tx0; x <= tx1; x++)
                for (int z = tz0; z <= tz1; z++)
                {
                    bool inPoolTop = Math.Abs(x - cx) <= AetherPoolHalfXZ &&
                        Math.Abs(z - cz) <= AetherPoolHalfXZ;
                    if (!inPoolTop)
                        SetIfInBounds(data, origin, size, x, floorY, z, pearl);
                    for (int y = floorY + 1; y <= floorY + 5; y++)
                        SetIfInBounds(data, origin, size, x, y, z, 0);
                }
        }
    }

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
                int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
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

    /// <summary>
    /// Vanilla 1.4.6.2 Dungeon on the Snow/Dungeon outer edge:
    /// Delegates the surface entrance (Legacy fortified keep + colonnade porch, 3-tier Gothic
    /// Tower with corbelled brazier turrets, or overgrown Pantheon Dome with pillar trees) to
    /// <see cref="DungeonEntranceBuilder"/>, then stamps the deep descending brick shaft and 3
    /// interconnected subterranean catacomb wings (Blue/Pink/Green Brick platforms, cracked brick
    /// pit-trap strips, and Gold/Biome Chest vaults). Drunk worlds bury the entrance and grow a
    /// giant dungeon tree whose hollow trunk passage leads down into the entrance hall.
    /// </summary>
    private static void GenerateDungeonAt(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top, int dungeonSurfaceY, int siteSeed)
    {
        int maxY = WorldPlan.DrunkWorld
            ? dungeonSurfaceY + 32
            : top + DungeonEntranceBuilder.MaxEntranceHeightAboveTop;
        if (origin.X + size.X <= cx - DungeonEntranceBuilder.SiteHalfX ||
            origin.X > cx + DungeonEntranceBuilder.SiteHalfX ||
            origin.Z + size.Z <= cz - DungeonEntranceBuilder.SiteHalfZ ||
            origin.Z > cz + DungeonEntranceBuilder.SiteHalfZ ||
            origin.Y + size.Y <= top - DungeonEntranceBuilder.MinDepthBelowTop ||
            origin.Y > maxY) return;

        ushort blue = (ushort)Blocks.Model("BlueDungeonBrick");
        ushort pink = (ushort)Blocks.Model("PinkDungeonBrick");
        ushort green = (ushort)Blocks.Model("GreenDungeonBrick");
        ushort crackedBlue = (ushort)Blocks.Model("CrackedBlueBrick");
        ushort crackedPink = (ushort)Blocks.Model("CrackedPinkBrick");
        ushort crackedGreen = (ushort)Blocks.Model("CrackedGreenBrick");
        ushort bluePlat = (ushort)Blocks.Model("BlueBrickPlatform");
        ushort pinkPlat = (ushort)Blocks.Model("PinkBrickPlatform");
        ushort greenPlat = (ushort)Blocks.Model("GreenBrickPlatform");

        // 1. Vanilla 1.4.6.2 surface entrance (Legacy / Tower / Dome, or buried Drunk chamber).
        var spec = DungeonEntranceBuilder.Resolve(cx, cz, top, dungeonSurfaceY, siteSeed);
        DungeonEntranceBuilder.StampEntrance(data, origin, size, spec);

        // 2. Deep descending brick shaft (68 blocks deep) joining the entrance / under-lobby
        //    to the subterranean catacomb wings below.
        bool hasUnderLobby = !spec.IsDrunkBuried && spec.Style != DungeonEntranceStyle.Legacy;
        int shaftTopY = hasUnderLobby ? top - 6 : top - 1;
        for (int y = top - 68; y <= shaftTopY; y++)
        {
            int band = ((top - y) / 14) % 3;
            ushort wall = band == 1 ? pink : (band == 2 ? green : blue);
            BoxRing(data, origin, size, cx - 2, cx + 2, y, y, cz - 2, cz + 2, wall, floor: y == top - 68, roof: false);
        }
        FillBox(data, origin, size, cx - 1, cx + 1, top - 67, shaftTopY, cz - 1, cz + 1, 0);
        if (bluePlat != 0)
        {
            int firstPlatY = hasUnderLobby ? top - 8 : top - 4;
            for (int y = firstPlatY; y >= top - 64; y -= 4)
            {
                int side = ((top - y) / 4) & 1;
                ushort p = ((top - y) / 14) % 3 == 1 && pinkPlat != 0 ? pinkPlat
                    : (((top - y) / 14) % 3 == 2 && greenPlat != 0 ? greenPlat : bluePlat);
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz + 1, p);
            }
        }

        // Three subterranean Dungeon catacomb vaults (Blue, Pink, Green wings)
        (int ox, int oz, int yOff, int rx, int rz, ushort wall, ushort plat)[] vaults =
        [
            (0, 0, -18, 7, 6, blue, bluePlat),
            (-8, 6, -38, 7, 6, pink, pinkPlat),
            (8, -6, -60, 7, 6, green, greenPlat),
        ];
        foreach (var v in vaults)
        {
            int vx = cx + v.ox, vz = cz + v.oz, vy = top + v.yOff;
            BoxRing(data, origin, size, vx - v.rx, vx + v.rx, vy, vy + 6, vz - v.rz, vz + v.rz, v.wall,
                roof: true, floor: true);
            // Vanilla DungeonPitTrap places cracked dungeon bricks (TileID 481/482/483)
            // across a 3-wide floor strip in each style wing.
            ushort cracked = v.wall == pink ? crackedPink : (v.wall == green ? crackedGreen : crackedBlue);
            if (cracked != 0)
            {
                int innerMinZ = vz - v.rz + 1, innerMaxZ = vz + v.rz - 1;
                for (int tx = vx - 1; tx <= vx + 1; tx++)
                    for (int tz = innerMinZ; tz <= innerMaxZ; tz++)
                        SetIfInBounds(data, origin, size, tx, vy, tz, cracked);
            }
            FillBox(data, origin, size, vx - v.rx + 1, vx + v.rx - 1, vy + 1, vy + 5,
                vz - v.rz + 1, vz + v.rz - 1, 0);
            if (v.plat != 0)
                FillBox(data, origin, size, vx - v.rx + 2, vx + v.rx - 2, vy + 3, vy + 3, vz, vz, v.plat);
            // Connecting tunnel back to the central shaft
            int minX = Math.Min(cx, vx), maxX = Math.Max(cx, vx);
            int minZ = Math.Min(cz, vz), maxZ = Math.Max(cz, vz);
            BoxRing(data, origin, size, minX - 2, maxX + 2, vy, vy + 4, cz - 2, cz + 2, v.wall, roof: true, floor: true);
            FillBox(data, origin, size, minX - 1, maxX + 1, vy + 1, vy + 3, cz - 1, cz + 1, 0);
            BoxRing(data, origin, size, vx - 2, vx + 2, vy, vy + 4, minZ - 2, maxZ + 2, v.wall, roof: true, floor: true);
            FillBox(data, origin, size, vx - 1, vx + 1, vy + 1, vy + 3, minZ - 1, maxZ + 1, 0);
            // Re-open shaft interior
            FillBox(data, origin, size, cx - 1, cx + 1, vy + 1, vy + 5, cz - 1, cz + 1, 0);
        }

        if (WorldPlan.DrunkWorld)
            GenerateDrunkDungeonEntranceTree(data, origin, size, cx, cz, top, dungeonSurfaceY);
    }

    /// <summary>
    /// Vanilla Drunk-world Dungeon entrance (SpecialSeedFeatures.DungeonEntranceHasATree /
    /// DungeonEntranceIsUnderground, DungeonUtils.GenerateDungeonTree + MakePassage):
    /// a giant LivingWood (TileID 191) trunk rooted at the surface with closed canopy, hollow shaft, alternating
    /// LivingWoodPlatform ledges, and an open passage into the buried Dungeon roof.
    /// </summary>
    private static void GenerateDrunkDungeonEntranceTree(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int dungeonTop, int surface)
    {
        const int canopyR = 8;
        int trunkTop = surface + 24;
        if (origin.X + size.X <= cx - canopyR - 1 || origin.X > cx + canopyR + 1 ||
            origin.Z + size.Z <= cz - canopyR - 1 || origin.Z > cz + canopyR + 1 ||
            origin.Y + size.Y <= dungeonTop + 7 || origin.Y > trunkTop + 6)
            return;

        ushort livingWood = (ushort)Blocks.Model("LivingWood");
        if (livingWood == 0) livingWood = (ushort)Blocks.Model("Trunk");
        ushort branchTrunk = (ushort)Blocks.FrameVariantModel("LivingWood", TileFrameKind.TreeBranchOrRoot);
        if (branchTrunk == 0) branchTrunk = livingWood;
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort plat = (ushort)Blocks.Model("LivingWoodPlatform");
        if (livingWood == 0 || leaves == 0) return;
        if (plat == 0) plat = (ushort)Blocks.Model("WoodPlatform");

        // 5x5 trunk rising from above the buried dungeon roof to the canopy.
        FillBox(data, origin, size, cx - 2, cx + 2, dungeonTop + 9, trunkTop, cz - 2, cz + 2, livingWood);
        // Hollow 3x3 shaft from the surface opening down through the dungeon roof
        // into the entrance hall (top+8 is the hall roof, top+1..top+7 is open hall).
        FillBox(data, origin, size, cx - 1, cx + 1, dungeonTop + 8, surface + 3, cz - 1, cz + 1, 0);
        // Three-wide east/west doorways at the trunk base (vanilla 4-tile passage
        // opening compressed into the 3x3 hollow trunk interior).
        FillBox(data, origin, size, cx + 2, cx + 3, surface + 1, surface + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 3, cx - 2, surface + 1, surface + 3, cz - 1, cz + 1, 0);
        if (plat != 0)
        {
            for (int y = surface - 1; y >= dungeonTop + 12; y -= 3)
            {
                int side = ((surface - y) / 3) & 1;
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz, plat);
            }
        }

        // Flared roots around the dungeon entrance surface.
        int[] rootDx = [1, -1, 0, 0, 1, -1, 1, -1];
        int[] rootDz = [0, 0, 1, -1, 1, -1, -1, 1];
        for (int r = 0; r < rootDx.Length; r++)
        {
            int rootFrame = Blocks.FrameVariantModel("LivingWood",
                Blocks.TreeRootFrameForOffset(rootDx[r], rootDz[r]));
            ushort rootBlock = rootFrame > 0 ? (ushort)rootFrame : branchTrunk;
            for (int step = 2; step <= 5; step++)
            {
                int rx = cx + rootDx[r] * step;
                int rz = cz + rootDz[r] * step;
                int ry = surface + Math.Max(0, 3 - step);
                FillBox(data, origin, size, rx, rx, ry - 2, ry, rz, rz, rootBlock);
            }
        }

        // Lush closed canopy above the surface opening.
        int crownY = surface + 23;
        int x0 = Math.Max(cx - canopyR, origin.X), x1 = Math.Min(cx + canopyR, origin.X + size.X - 1);
        int z0 = Math.Max(cz - canopyR, origin.Z), z1 = Math.Min(cz + canopyR, origin.Z + size.Z - 1);
        int y0 = Math.Max(crownY - 4, origin.Y), y1 = Math.Min(crownY + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float dx = (wx - cx) / 7.8f;
                    float dz = (wz - cz) / 7.8f;
                    float dy = (wy - (crownY + 0.5f)) / 4.2f;
                    float n = ((Hash(wx, wy, wz) & 7u) - 3) * 0.05f;
                    if (dx * dx + dz * dz + dy * dy <= 1.02f + n)
                    {
                        int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                        if (data[idx] == 0) data[idx] = leaves;
                    }
                }
    }

    /// <summary>
    /// Vanilla Lihzahrd Jungle Temple (WorldGen.cs:13173):
    /// 100% subterranean LihzahrdBrick fortress buried deep inside the Underground Jungle
    /// (top = TempleTopY = surface - 72), featuring a west vestibule, descending LihzahrdPlatform
    /// trap gallery, upper treasury, and grand vaulted Golem Altar Chamber.
    /// </summary>
    private static void GenerateJungleTempleAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        if (origin.X + size.X <= cx - 14 || origin.X > cx + 14 ||
            origin.Z + size.Z <= cz - 14 || origin.Z > cz + 14 ||
            origin.Y + size.Y <= top - 34 || origin.Y > top + 6) return;

        ushort brick = (ushort)Blocks.Model("LihzahrdBrick");
        ushort plat = (ushort)Blocks.Model("LihzahrdPlatform");

        // Stepped subterranean Lihzahrd ziggurat shell buried in Underground Jungle Mud
        int[] layers = [8, 9, 10, 11, 12];
        for (int i = 0; i < layers.Length; i++)
        {
            int h = layers[i];
            int y = top - i;
            FillBox(data, origin, size, cx - h, cx + h, y, y, cz - h, cz + h, brick);
        }
        FillBox(data, origin, size, cx - 12, cx + 12, top - 32, top - 5, cz - 12, cz + 12, brick);

        // West temple entrance doorway & foyer (3-high corridor for the locked Lihzahrd door,
        // then 5-high foyer from top - 10 .. top - 6)
        FillBox(data, origin, size, cx - 14, cx - 5, top - 9, top - 7, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 6, cx + 6, top - 10, top - 6, cz - 5, cz + 5, 0);

        // Descending gallery shaft connecting foyer to Golem Altar Chamber
        FillBox(data, origin, size, cx - 5, cx - 2, top - 29, top - 9, cz - 2, cz + 2, 0);
        if (plat != 0)
        {
            for (int y = top - 12; y >= top - 26; y -= 4)
                FillBox(data, origin, size, cx - 5, cx - 2, y, y, cz - 1, cz + 1, plat);
        }

        // Grand vaulted Golem Boss Altar Chamber (19x11x19 at top - 30 .. top - 20)
        FillBox(data, origin, size, cx - 9, cx + 9, top - 30, top - 20, cz - 9, cz + 9, 0);
        // Lihzahrd pillars & elevated arena platforms
        for (int sx = -6; sx <= 6; sx += 12)
            for (int sz = -6; sz <= 6; sz += 12)
                FillBox(data, origin, size, cx + sx, cx + sx, top - 30, top - 20, cz + sz, cz + sz, brick);
        if (plat != 0)
        {
            FillBox(data, origin, size, cx - 7, cx + 7, top - 25, top - 25, cz - 2, cz - 2, plat);
            FillBox(data, origin, size, cx - 7, cx + 7, top - 25, top - 25, cz + 2, cz + 2, plat);
        }
        // Central Golem Lihzahrd Altar dais (solid at top - 30, altar sits at top - 29)
        FillBox(data, origin, size, cx - 1, cx + 1, top - 30, top - 30, cz - 1, cz + 1, brick);
    }

    private static void GenerateCorruptionChasmAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        if (origin.X + size.X <= cx - 8 || origin.X > cx + 8 ||
            origin.Z + size.Z <= cz - 8 || origin.Z > cz + 8 ||
            origin.Y + size.Y <= top - 38 || origin.Y > top + 3) return;
        ushort ebon = (ushort)Blocks.Model("Ebonstone");
        ushort corruptGrass = (ushort)Blocks.Model("CorruptGrass");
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
        for (int z = Math.Max(cz - 8, origin.Z); z <= Math.Min(cz + 8, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 8, origin.X); x <= Math.Min(cx + 8, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 8f) continue;
                for (int y = top; y <= top + 1; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 1.5f) data[idx] = 0;
                    else if (d <= 5.5f && (y == top || data[idx] != 0)) data[idx] = ebon;
                    else if (d <= 8f && y == top && corruptGrass != 0) data[idx] = corruptGrass;
                }
            }
    }

    private static void GenerateCrimsonChasmAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        if (origin.X + size.X <= cx - 10 || origin.X > cx + 10 ||
            origin.Z + size.Z <= cz - 10 || origin.Z > cz + 10 ||
            origin.Y + size.Y <= top - 32 || origin.Y > top + 4) return;
        ushort crim = (ushort)Blocks.Model("Crimstone");
        ushort flesh = (ushort)Blocks.Model("FleshBlock");
        ushort crimGrass = (ushort)Blocks.Model("CrimsonGrass");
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
        FillBox(data, origin, size, cx - 2, cx + 2, top - 31, top - 31, cz - 2, cz + 2, crim);
        for (int z = Math.Max(cz - 10, origin.Z); z <= Math.Min(cz + 10, origin.Z + size.Z - 1); z++)
            for (int x = Math.Max(cx - 10, origin.X); x <= Math.Min(cx + 10, origin.X + size.X - 1); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (d > 10f) continue;
                for (int y = top; y <= top + 2; y++)
                {
                    if (y < origin.Y || y >= origin.Y + size.Y) continue;
                    int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (d <= 2.2f) data[idx] = 0;
                    else if (d <= 7f && (y == top || data[idx] != 0)) data[idx] = d > 5.5f ? crim : flesh;
                    else if (d <= 10f && y == top && crimGrass != 0) data[idx] = crimGrass;
                }
            }
    }

    /// <summary>
    /// Vanilla Desert Pyramid (DunesAndPyramidLocations) + Underground Desert Antlion Cavern
    /// (DesertBiome.cs): Sandstone pyramid half-buried in Desert dunes with a descending
    /// interior passage into a Pharaoh Treasure Room, over a HardenedSand/Sandstone cavern.
    /// </summary>
    private static void GenerateDesertPyramidAndAntlionNestAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        if (origin.X + size.X <= cx - 18 || origin.X > cx + 18 ||
            origin.Z + size.Z <= cz - 18 || origin.Z > cz + 18 ||
            origin.Y + size.Y <= top - 118 || origin.Y > top + 12)
            return;

        ushort sandstoneBrick = (ushort)Blocks.Model("SandstoneBrick");
        ushort hardenedSand = (ushort)Blocks.Model("HardenedSand");
        ushort sandstone = (ushort)Blocks.Model("Sandstone");
        ushort amber = (ushort)Blocks.Model("AmberStoneBlock");
        if (sandstoneBrick == 0) sandstoneBrick = sandstone;
        if (hardenedSand == 0) hardenedSand = sandstone;

        // 1. Stepped SandstoneBrick Pyramid emerging from Desert dunes (top + 8 down to top - 14)
        for (int dy = 8; dy >= -14; dy--)
        {
            int half = 1 + (8 - dy);
            if (half > 13) half = 13;
            FillBox(data, origin, size, cx - half, cx + half, top + dy, top + dy, cz - half, cz + half, sandstoneBrick);
        }
        // Entrance tunnel from east dune slope descending into Pharaoh Chamber
        FillBox(data, origin, size, cx + 2, cx + 10, top + 1, top + 3, cz - 1, cz + 1, 0);
        for (int step = 0; step < 10; step++)
            FillBox(data, origin, size, cx + 2 - step, cx + 4 - step, top + 1 - step, top + 3 - step, cz - 1, cz + 1, 0);
        // Pharaoh Treasure Chamber (floor solid at top - 12, interior top - 11 .. top - 8)
        FillBox(data, origin, size, cx - 5, cx + 3, top - 11, top - 8, cz - 4, cz + 4, 0);
        FillBox(data, origin, size, cx - 6, cx + 4, top - 12, top - 12, cz - 5, cz + 5, sandstoneBrick);

        // 2. Vanilla Underground Desert Antlion Cavern (depth 65..112): HardenedSand + Sandstone honeycomb
        int antCy = top - 86;
        int x0 = Math.Max(cx - 17, origin.X), x1 = Math.Min(cx + 17, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 17, origin.Z), z1 = Math.Min(cz + 17, origin.Z + size.Z - 1);
        int y0 = Math.Max(antCy - 24, origin.Y), y1 = Math.Min(antCy + 22, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 16.5f;
                    float nz = (wz - cz) / 16.5f;
                    float ny = (wy - antCy) / 22.0f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    // Winding oval antlion burrows inside the Underground Desert
                    float burrow = Caverns.GetNoise3D(wx * 1.15f, wy * 1.6f, wz * 1.15f);
                    if (d < 0.82f && burrow > 0.08f)
                        data[idx] = 0;
                    else if (amber != 0 && ((Hash(wx >> 2, wy >> 2, wz >> 2) % 23u) == 0))
                        data[idx] = amber;
                    else
                        data[idx] = wy > antCy + 6 ? hardenedSand : sandstone;
                }
        // Solid Underground Desert shallow chest alcove
        FillBox(data, origin, size, cx - 3, cx + 3, antCy - 2, antCy - 2, cz - 3, cz + 3, sandstone);
        FillBox(data, origin, size, cx - 2, cx + 2, antCy - 1, antCy + 2, cz - 2, cz + 2, 0);
        // Deep Underground Desert chest alcove (vanilla deep primary group)
        FillBox(data, origin, size, cx - 10, cx - 5, top - 99, top - 99, cz - 7, cz - 2, sandstone);
        FillBox(data, origin, size, cx - 9, cx - 6, top - 98, top - 95, cz - 6, cz - 3, 0);
    }

    /// <summary>
    /// Vanilla Enchanted Sword Shrine (EnchantedSwordBiome.cs): narrow 1-block shaft descending
    /// from a Forest hill into a flower-lined subterranean grotto with an Enchanted Sword pedestal.
    /// </summary>
    private static void GenerateSwordShrineAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        int cy = top - 34;
        if (origin.X + size.X <= cx - 9 || origin.X > cx + 9 ||
            origin.Z + size.Z <= cz - 9 || origin.Z > cz + 9 ||
            origin.Y + size.Y <= cy - 6 || origin.Y > top + 1)
            return;

        ushort grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort flower = (ushort)Blocks.Model("SkyBlueFlower");

        // Iconic 1-block narrow vertical discovery shaft from surface down into shrine dome
        FillBox(data, origin, size, cx, cx, cy + 4, top, cz, cz, 0);

        // Rounded subterranean grotto with grassy central sword mound
        int x0 = Math.Max(cx - 8, origin.X), x1 = Math.Min(cx + 8, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 8, origin.Z), z1 = Math.Min(cz + 8, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - 5, origin.Y), y1 = Math.Min(cy + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 7.5f;
                    float nz = (wz - cz) / 7.5f;
                    float ny = (wy - cy) / 4.8f;
                    if (nx * nx + nz * nz + ny * ny > 1.0f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    data[idx] = wy <= cy - 3 ? dirt : (ushort)0;
                }
        // Central grassy mound for the Enchanted Sword Shrine sword-in-stone pedestal
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy - 2, cz - 2, cz + 2, dirt);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 2, cy - 2, cz - 2, cz + 2, grass);
        if (flower != 0)
        {
            SetIfInBounds(data, origin, size, cx - 2, cy - 1, cz, flower);
            SetIfInBounds(data, origin, size, cx + 2, cy - 1, cz, flower);
        }
    }

    /// <summary>
    /// Vanilla Underground Glowing Mushroom Biome (WorldGen GlowingMushroomPatches):
    /// Subterranean Mud cavern carpeted in glowing blue MushroomGrass with towering
    /// GlowingMushroomBlock giant mushrooms and a Mushroom Chest.
    /// </summary>
    private static void GenerateGlowingMushroomBiomeAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        const int rx = 15, ry = 8, rz = 13;
        if (origin.X + size.X <= cx - rx - 1 || origin.X > cx + rx + 1 ||
            origin.Z + size.Z <= cz - rz - 1 || origin.Z > cz + rz + 1 ||
            origin.Y + size.Y <= cy - ry - 1 || origin.Y > cy + ry + 1)
            return;

        ushort mud = (ushort)Blocks.Model("Mud");
        ushort mGrass = (ushort)Blocks.Model("MushroomGrass");
        ushort gShroom = (ushort)Blocks.Model("GlowingMushroomBlock");
        ushort plants = (ushort)Blocks.Model("MushroomPlants");
        if (mGrass == 0) mGrass = mud;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 14.2f;
                    float nz = (wz - cz) / 12.2f;
                    float ny = (wy - cy) / 7.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.66f && wy >= cy - 4)
                        data[idx] = 0;
                    else
                        data[idx] = (wy == cy - 5 && d <= 0.85f) ? mGrass : mud;
                }

        // Flat MushroomGrass floor & giant Glowing Mushrooms
        FillBox(data, origin, size, cx - 9, cx + 9, cy - 5, cy - 5, cz - 7, cz + 7, mGrass);
        FillBox(data, origin, size, cx - 8, cx + 8, cy - 4, cy + 3, cz - 6, cz + 6, 0);
        (int mx, int mz, int h)[] shrooms = [(-5, -3, 5), (5, -2, 6), (-4, 4, 4), (4, 4, 5)];
        if (gShroom != 0)
        {
            foreach (var s in shrooms)
            {
                int sx = cx + s.mx, sz = cz + s.mz;
                FillBox(data, origin, size, sx, sx, cy - 4, cy - 4 + s.h, sz, sz, gShroom);
                FillBox(data, origin, size, sx - 2, sx + 2, cy - 4 + s.h, cy - 4 + s.h, sz - 2, sz + 2, gShroom);
                FillBox(data, origin, size, sx - 1, sx + 1, cy - 3 + s.h, cy - 3 + s.h, sz - 1, sz + 1, gShroom);
            }
        }
        // Vanilla GlowingMushroomPlantsUnderground: small MushroomPlants cutouts on exposed
        // MushroomGrass floor surfaces (deterministic hash, seam-safe fixed structure bounds).
        if (plants != 0)
        {
            for (int pz = cz - 6; pz <= cz + 6; pz++)
                for (int px = cx - 8; px <= cx + 8; px++)
                {
                    if (px == cx && pz == cz) continue; // MushroomCave chest anchor cell
                    bool nearShroom = false;
                    foreach (var s in shrooms)
                        if (Math.Abs(px - (cx + s.mx)) <= 1 && Math.Abs(pz - (cz + s.mz)) <= 1)
                        {
                            nearShroom = true;
                            break;
                        }
                    if (nearShroom) continue;
                    if ((Hash(px, 0x71A2, pz) % 7u) != 0) continue;
                    SetIfInBounds(data, origin, size, px, cy - 4, pz, plants);
                }
        }
    }

    /// <summary>
    /// Vanilla Living Tree (WorldGen.GrowLivingTree_MakePassage): towering 5x5 LivingWood (TileID 191)
    /// trunk with flared gnarled roots, lush canopy, hollow LivingWoodPlatform descending shaft, and
    /// an underground Living Wood treasure chamber. Living Wood is a solid pickaxe-mined block,
    /// not an axe-chopped tree trunk.
    /// </summary>
    private static void GenerateLivingTreeAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int top)
    {
        const int canopyR = 8;
        const int trunkTopOffset = 26;
        const int roomBottomOffset = -26;
        if (origin.X + size.X <= cx - canopyR - 1 || origin.X > cx + canopyR + 1 ||
            origin.Z + size.Z <= cz - canopyR - 1 || origin.Z > cz + canopyR + 1 ||
            origin.Y + size.Y <= top + roomBottomOffset - 1 || origin.Y > top + trunkTopOffset + 6)
            return;

        ushort livingWood = (ushort)Blocks.Model("LivingWood");
        if (livingWood == 0) livingWood = (ushort)Blocks.Model("Trunk");
        ushort branchTrunk = (ushort)Blocks.FrameVariantModel("LivingWood", TileFrameKind.TreeBranchOrRoot);
        if (branchTrunk == 0) branchTrunk = livingWood;
        ushort leaves = (ushort)Blocks.Model("Leaves");
        ushort plat = (ushort)Blocks.Model("LivingWoodPlatform");
        if (livingWood == 0 || leaves == 0) return;
        if (plat == 0) plat = (ushort)Blocks.Model("WoodPlatform");

        FillBox(data, origin, size, cx - 2, cx + 2, top - 22, top + trunkTopOffset, cz - 2, cz + 2, livingWood);
        FillBox(data, origin, size, cx - 1, cx + 1, top - 24, top + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx + 2, cx + 3, top + 1, top + 3, cz, cz, 0);
        FillBox(data, origin, size, cx - 3, cx - 2, top + 1, top + 3, cz, cz, 0);
        if (plat != 0)
        {
            for (int y = top; y >= top - 21; y -= 3)
            {
                int side = ((top - y) / 3) & 1;
                SetIfInBounds(data, origin, size, cx + (side == 0 ? 1 : -1), y, cz, plat);
            }
        }

        int[] rootDx = [1, -1, 0, 0, 1, -1, 1, -1];
        int[] rootDz = [0, 0, 1, -1, 1, -1, -1, 1];
        for (int r = 0; r < rootDx.Length; r++)
        {
            int rootFrame = Blocks.FrameVariantModel("LivingWood",
                Blocks.TreeRootFrameForOffset(rootDx[r], rootDz[r]));
            ushort rootBlock = rootFrame > 0 ? (ushort)rootFrame : branchTrunk;
            for (int step = 2; step <= 5; step++)
            {
                int rx = cx + rootDx[r] * step;
                int rz = cz + rootDz[r] * step;
                int ry = top + Math.Max(0, 3 - step);
                FillBox(data, origin, size, rx, rx, ry - 2, ry, rz, rz, rootBlock);
            }
        }

        int crownY = top + trunkTopOffset;
        int x0 = Math.Max(cx - canopyR, origin.X), x1 = Math.Min(cx + canopyR, origin.X + size.X - 1);
        int z0 = Math.Max(cz - canopyR, origin.Z), z1 = Math.Min(cz + canopyR, origin.Z + size.Z - 1);
        int y0 = Math.Max(crownY - 4, origin.Y), y1 = Math.Min(crownY + 5, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float dx = (wx - cx) / 7.8f;
                    float dz = (wz - cz) / 7.8f;
                    float dy = (wy - (crownY + 0.5f)) / 4.2f;
                    float n = ((Hash(wx, wy, wz) & 7u) - 3) * 0.05f;
                    if (dx * dx + dz * dz + dy * dy <= 1.02f + n)
                    {
                        int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                        if (data[idx] == 0) data[idx] = leaves;
                    }
                }

        BoxRing(data, origin, size, cx - 4, cx + 4, top - 25, top - 21, cz - 4, cz + 4, livingWood,
            roof: true, floor: true);
        FillBox(data, origin, size, cx - 3, cx + 3, top - 24, top - 22, cz - 3, cz + 3, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, top - 22, top - 20, cz - 1, cz + 1, 0);
    }

    /// <summary>
    /// Vanilla Underground Beehive (HiveBiome.cs): authentic HiveBlock (Tile 225) + HoneyBlock /
    /// CrispyHoneyBlock multi-lobed dome deep inside Underground Jungle with honey pool & Larva stand.
    /// </summary>
    private static void GenerateBeehiveAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        const int rx = 11, ry = 9, rz = 11;
        if (origin.X + size.X <= cx - rx - 1 || origin.X > cx + rx + 1 ||
            origin.Z + size.Z <= cz - rz - 1 || origin.Z > cz + rz + 1 ||
            origin.Y + size.Y <= cy - ry - 1 || origin.Y > cy + ry + 1)
            return;

        ushort hiveBlock = (ushort)Blocks.Model("HiveBlock");
        ushort honeyBlock = (ushort)Blocks.Model("HoneyBlock");
        ushort crispy = (ushort)Blocks.Model("CrispyHoneyBlock");
        ushort honeyPlat = (ushort)Blocks.Model("HoneyPlatform");
        if (hiveBlock == 0) hiveBlock = honeyBlock;
        if (hiveBlock == 0) return;
        if (crispy == 0) crispy = hiveBlock;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 10.2f;
                    float nz = (wz - cz) / 10.2f;
                    float ny = (wy - cy) / 8.2f;
                    float lobe = MathF.Sin((wx - cx) * 0.45f) * MathF.Cos((wz - cz) * 0.45f) * 0.08f;
                    float d = nx * nx + nz * nz + ny * ny + lobe;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.62f)
                        data[idx] = 0;
                    else
                    {
                        uint roll = Hash(wx, wy, wz) & 7u;
                        data[idx] = roll == 0 ? crispy : (roll == 1 && honeyBlock != 0 ? honeyBlock : hiveBlock);
                    }
                }

        FillBox(data, origin, size, cx - 7, cx + 7, cy - 8, cy - 7, cz - 7, cz + 7, hiveBlock);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 6, cy - 4, cz - 2, cz + 2, honeyBlock != 0 ? honeyBlock : hiveBlock);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx + 3, cx + 5, cy - 4, cy - 4, cz - 1, cz + 1, crispy);
        FillBox(data, origin, size, cx + 3, cx + 5, cy - 3, cy - 1, cz - 1, cz + 1, 0);
        if (honeyPlat != 0)
        {
            FillBox(data, origin, size, cx - 5, cx - 2, cy, cy, cz - 1, cz + 1, honeyPlat);
            FillBox(data, origin, size, cx + 2, cx + 5, cy + 1, cy + 1, cz - 1, cz + 1, honeyPlat);
        }
        // Vanilla HiveBiome.CreateStandForLarva / BeeLarvaInBeehives: one Larva (Tile 231)
        // resting on the beehive floor/platform; breaking it summons Queen Bee.
        ushort larvaBlock = (ushort)Blocks.Model("Larva");
        if (larvaBlock != 0)
            SetIfInBounds(data, origin, size, cx + 4, cy + 2, cz, larvaBlock);
    }

    private static void GenerateMarbleCaveAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        const int rx = 14, ry = 7, rz = 11;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort marble = (ushort)Blocks.Model("Marble");
        ushort smooth = (ushort)Blocks.Model("MarbleBlock");
        ushort plat = (ushort)Blocks.Model("MarblePlatform");
        if (marble == 0) return;
        if (smooth == 0) smooth = marble;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
            {
                int stepY = ((int)(Hash(wx >> 2, 19, wz >> 2) & 3u) - 1);
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 13.0f;
                    float nz = (wz - cz) / 10.0f;
                    float ny = (wy - (cy + stepY * 0.35f)) / 6.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.64f && wy >= cy - 3 && wy <= cy + 3)
                        data[idx] = 0;
                    else
                        data[idx] = (wy == cy - 4 || ((Hash(wx, wy, wz) & 3u) == 0)) ? smooth : marble;
                }
            }

        FillBox(data, origin, size, cx - 7, cx + 7, cy - 4, cy - 4, cz - 5, cz + 5, smooth);
        FillBox(data, origin, size, cx - 6, cx + 6, cy - 3, cy + 2, cz - 4, cz + 4, 0);
        for (int px = -5; px <= 5; px += 10)
            for (int pz = -3; pz <= 3; pz += 6)
                FillBox(data, origin, size, cx + px, cx + px, cy - 3, cy + 3, cz + pz, cz + pz, smooth);
        if (plat != 0)
            FillBox(data, origin, size, cx - 4, cx + 4, cy, cy, cz - 3, cz - 3, plat);
    }

    private static void GenerateGraniteCaveAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        const int rx = 13, ry = 8, rz = 12;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort granite = (ushort)Blocks.Model("Granite");
        ushort smooth = (ushort)Blocks.Model("GraniteBlock");
        ushort plat = (ushort)Blocks.Model("GranitePlatform");
        if (granite == 0) return;
        if (smooth == 0) smooth = granite;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 12.2f;
                    float nz = (wz - cz) / 11.2f;
                    float ny = (wy - cy) / 7.2f;
                    float wave = MathF.Sin(wy * 0.4f) * 0.08f;
                    float d = nx * nx + nz * nz + ny * ny + wave;
                    if (d > 1.06f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.60f)
                        data[idx] = 0;
                    else
                        data[idx] = ((Hash(wx, wy, wz) & 3u) == 0) ? smooth : granite;
                }

        FillBox(data, origin, size, cx - 5, cx + 5, cy - 5, cy - 5, cz - 5, cz + 5, smooth);
        FillBox(data, origin, size, cx - 4, cx + 4, cy - 4, cy + 2, cz - 4, cz + 4, 0);
        if (plat != 0)
            FillBox(data, origin, size, cx - 5, cx + 5, cy - 1, cy - 1, cz, cz, plat);
    }

    private static void GenerateSpiderCaveAt(Span<ushort> data, Vector3I origin, Vector3I size, int cx, int cz, int cy)
    {
        const int rx = 10, ry = 7, rz = 10;
        if (origin.X + size.X <= cx - rx || origin.X > cx + rx ||
            origin.Z + size.Z <= cz - rz || origin.Z > cz + rz ||
            origin.Y + size.Y <= cy - ry || origin.Y > cy + ry)
            return;

        ushort spider = (ushort)Blocks.Model("SpiderBlock");
        ushort cobweb = (ushort)Blocks.Model("CobwebBlock");
        ushort webPlat = (ushort)Blocks.Model("SpiderPlatform");
        if (spider == 0) return;

        int x0 = Math.Max(cx - rx, origin.X), x1 = Math.Min(cx + rx, origin.X + size.X - 1);
        int z0 = Math.Max(cz - rz, origin.Z), z1 = Math.Min(cz + rz, origin.Z + size.Z - 1);
        int y0 = Math.Max(cy - ry, origin.Y), y1 = Math.Min(cy + ry, origin.Y + size.Y - 1);
        for (int wz = z0; wz <= z1; wz++)
            for (int wx = x0; wx <= x1; wx++)
                for (int wy = y0; wy <= y1; wy++)
                {
                    float nx = (wx - cx) / 9.2f;
                    float nz = (wz - cz) / 9.2f;
                    float ny = (wy - cy) / 6.2f;
                    float d = nx * nx + nz * nz + ny * ny;
                    if (d > 1.05f) continue;
                    int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
                    if (d <= 0.62f)
                    {
                        // Authentic vanilla Cobweb draping inside Spider Caves
                        bool nearEdge = d > 0.36f && (Hash(wx, wy, wz) % 3u) == 0;
                        data[idx] = (nearEdge && cobweb != 0 && !(wx == cx && wz == cz && wy == cy - 3)) ? cobweb : (ushort)0;
                    }
                    else
                        data[idx] = spider;
                }

        FillBox(data, origin, size, cx - 4, cx + 4, cy - 4, cy - 4, cz - 4, cz + 4, spider);
        FillBox(data, origin, size, cx - 2, cx + 2, cy - 3, cy, cz - 2, cz + 2, 0);
        if (webPlat != 0)
        {
            FillBox(data, origin, size, cx - 4, cx - 2, cy + 1, cy + 1, cz - 2, cz + 2, webPlat);
            FillBox(data, origin, size, cx + 2, cx + 4, cy, cy, cz - 2, cz + 2, webPlat);
        }
    }

    /// <summary>
    /// Vanilla Underworld (AddHellHouses + Ash Forest):
    /// Central Underworld (|x| <= UnderworldHellHouseHalfX) hosts Ruined Obsidian/Hellstone
    /// towers; outer flanks (|x| > UnderworldHellHouseHalfX) host vanilla Ash Forests with
    /// AshGrass terrain and AshTrunk flaming Ash Trees.
    /// </summary>
    private static void GenerateUnderworldHousesAndAshForest(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y > -340 || origin.Y + size.Y < -480) return;

        ushort obsBrick = (ushort)Blocks.Model("ObsidianBrick");
        ushort hellBrick = (ushort)Blocks.Model("HellstoneBrick");
        ushort obsPlat = (ushort)Blocks.Model("ObsidianPlatform");
        ushort ash = (ushort)Blocks.Model("AshBlock");
        ushort ashTrunk = (ushort)Blocks.Model("AshTrunk");
        ushort ashLeaves = (ushort)Blocks.Model("AshGrass");
        if (obsBrick == 0) return;
        if (hellBrick == 0) hellBrick = obsBrick;
        if (ash == 0) ash = _stone;

        // 0. Remix starting mound (WorldGen.GenerateUnderworldStartingMound): a safe Ash
        // terrace around the center where the player and Tax Collector spawn at the bottom.
        if (WorldPlan.RemixTerrainActive)
            GenerateRemixStartingMound(data, origin, size, ash, ashLeaves, ashTrunk, ashLeaves);

        // 1. Primary & infinite-region Ruined Obsidian Fortresses via WorldSiteRegistry.
        var hellSites = WorldSiteRegistry.GetSitesOverlapping(origin, size);
        for (int i = 0; i < hellSites.Count; i++)
        {
            var site = hellSites[i];
            if (site.Kind == WorldSiteKind.HellFort)
                StampHellHouse(data, origin, size, site.X, site.Z, site.AnchorY,
                    obsBrick, hellBrick, obsPlat, ash, useHellstonePrimary: false);
        }

        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

        // 2. Repeating procedural Ruined Houses ONLY in central Underworld (vanilla AddHellHouses 25%..75%)
        const int grid = 56;
        int minGx = FloorDiv(origin.X - 10, grid);
        int maxGx = FloorDiv(origin.X + size.X + 10, grid);
        int minGz = FloorDiv(origin.Z - 10, grid);
        int maxGz = FloorDiv(origin.Z + size.Z + 10, grid);
        for (int gz = minGz; gz <= maxGz; gz++)
            for (int gx = minGx; gx <= maxGx; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (Math.Abs(hx - HellFortCenterX) < 22 && Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                bool hellPrimary = ((h >> 24) % 5) == 0;
                StampHellHouse(data, origin, size, hx, hz, floorY, obsBrick, hellBrick, obsPlat, ash, hellPrimary);
            }

        // 3. Outer Underworld Ash Forest Trees (|x| > UnderworldHellHouseHalfX, WorldGen.cs:11555-11562)
        if (ashTrunk != 0)
        {
            const int treeCell = 14;
            int minTx = FloorDiv(origin.X - 4, treeCell);
            int maxTx = FloorDiv(origin.X + size.X + 4, treeCell);
            int minTz = FloorDiv(origin.Z - 4, treeCell);
            int maxTz = FloorDiv(origin.Z + size.Z + 4, treeCell);
            for (int tz = minTz; tz <= maxTz; tz++)
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    uint h = Hash(tx, 634, tz);
                    if ((h % 3u) != 0) continue;
                    int wx = tx * treeCell + 3 + (int)((h >> 4) % 8);
                    int wz = tz * treeCell + 3 + (int)((h >> 10) % 8);
                    if (Math.Abs(wx) <= WorldPlan.UnderworldHellHouseHalfX + 6) continue;
                    int surf = BiomeDetector.GetSurfaceHeight(wx, wz);
                    int floorDepth = 456 + Mathf.RoundToInt(UnderworldFloorNoise.GetNoise2D(wx, wz) * 14f);
                    int groundY = surf - floorDepth;
                    int th = 8 + (int)((h >> 16) % 6);
                    if (origin.Y > groundY + th + 3 || origin.Y + size.Y <= groundY) continue;
                    for (int dy = 1; dy <= th; dy++)
                        SetIfInBounds(data, origin, size, wx, groundY + dy, wz, ashTrunk);
                    if (ashLeaves != 0)
                    {
                        for (int dz = -2; dz <= 2; dz++)
                            for (int dx = -2; dx <= 2; dx++)
                                for (int dy = -1; dy <= 1; dy++)
                                    if (dx * dx + dz * dz + dy * dy <= 5)
                                        SetIfInBounds(data, origin, size, wx + dx, groundY + th + dy, wz + dz, ashLeaves);
                    }
                }
        }
    }

    /// <summary>
    /// Vanilla Remix GenerateUnderworldStartingMound compressed into a 23x21 Ash terrace
    /// centered on (0,0) with top solid cell at RemixSpawnFloorY, AshGrass outer rim and
    /// flaming AshTrees. The central 13x11 core is cleared 16 blocks high for safe spawning.
    /// </summary>
    private static void GenerateRemixStartingMound(Span<ushort> data, Vector3I origin, Vector3I size,
        ushort ash, ushort ashGrass, ushort ashTrunk, ushort ashLeaves)
    {
        int cx = 0, cz = 0, floorY = RemixSpawnFloorY;
        const int rx = RemixMoundHalfX;
        const int rz = RemixMoundHalfZ;
        const int clearAbove = 16;
        int minX = cx - rx - 1, maxX = cx + rx + 1;
        int minZ = cz - rz - 1, maxZ = cz + rz + 1;
        int minY = floorY - 7, maxY = floorY + clearAbove + 4;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort rim = ashGrass != 0 ? ashGrass : ash;
        for (int z = cz - rz; z <= cz + rz; z++)
            for (int x = cx - rx; x <= cx + rx; x++)
            {
                float nx = (x - cx) / (float)rx;
                float nz = (z - cz) / (float)rz;
                if (nx * nx + nz * nz > 1.0f) continue;
                bool core = Math.Abs(x - cx) <= 6 && Math.Abs(z - cz) <= 5;
                // Clear any Underworld vault/cave noise above the mound terrace.
                FillBox(data, origin, size, x, x, floorY + 1, floorY + clearAbove, z, z, 0);
                // Solid Ash body with a thin AshGrass top outside the spawn core.
                FillBox(data, origin, size, x, x, floorY - 6, floorY, z, z, ash);
                SetIfInBounds(data, origin, size, x, floorY, z, core ? ash : rim);
            }

        // Deterministic Ash Trees on the outer rim, clear of the spawn core.
        (int x, int z, int h)[] trees = [(8, 4, 6), (-8, -3, 5), (4, 7, 6), (-5, -7, 5)];
        if (ashTrunk != 0)
        {
            foreach (var (tx, tz, th) in trees)
            {
                for (int dy = 1; dy <= th; dy++)
                    SetIfInBounds(data, origin, size, tx, floorY + dy, tz, ashTrunk);
                if (ashLeaves != 0)
                {
                    for (int dz = -2; dz <= 2; dz++)
                        for (int dx = -2; dx <= 2; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                                if (dx * dx + dz * dz + dy * dy <= 5)
                                    SetIfInBounds(data, origin, size, tx + dx, floorY + th + dy, tz + dz, ashLeaves);
                }
            }
        }

        // Low perimeter Ash lip so the mound reads as a raised starting island.
        for (int z = cz - rz - 1; z <= cz + rz + 1; z++)
            for (int x = cx - rx - 1; x <= cx + rx + 1; x++)
            {
                float nx = x / (float)(rx + 1);
                float nz = z / (float)(rz + 1);
                if (nx * nx + nz * nz > 1.0f || nx * nx + nz * nz < 0.72f) continue;
                SetIfInBounds(data, origin, size, x, floorY + 1, z, rim);
            }
    }

    /// <summary>
    /// Deterministic first procedural Underworld Ruined House (same hash grid and floor
    /// height formula as GenerateUnderworldHousesAndAshForest) used for world decor sources.
    /// </summary>
    public static bool TryGetUnderworldRuinedHouse(out Vector3I floorCell)
    {
        const int grid = 56;
        for (int gz = -2; gz <= 2; gz++)
            for (int gx = -2; gx <= 2; gx++)
            {
                uint h = Hash(gx, 666, gz);
                if ((h % 3) != 0) continue;
                int hx = gx * grid + 10 + (int)((h >> 4) % 36);
                int hz = gz * grid + 10 + (int)((h >> 12) % 36);
                if (System.Math.Abs(hx) > WorldPlan.UnderworldHellHouseHalfX) continue;
                if (System.Math.Abs(hx - HellFortCenterX) < 22 && System.Math.Abs(hz - HellFortCenterZ) < 22)
                    continue;
                int surf = BiomeDetector.GetSurfaceHeight(hx, hz);
                int floorY = surf - WorldPlan.UnderworldBaseDepth + (int)((h >> 20) % 7) - 3;
                // StampHellHouse clears the mid-platform hole at cx+2..+4 / cz+2..+4.
                floorCell = new Vector3I(hx + 2, floorY + 1, hz + 2);
                return true;
            }
        floorCell = default;
        return false;
    }

    private static void StampHellHouse(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int floorY, ushort obsBrick, ushort hellBrick, ushort obsPlat, ushort ash, bool useHellstonePrimary)
    {
        const int half = 6;
        const int height = 14;
        if (origin.X + size.X <= cx - half - 3 || origin.X > cx + half + 3 ||
            origin.Z + size.Z <= cz - half - 3 || origin.Z > cz + half + 3 ||
            origin.Y + size.Y <= floorY - 12 || origin.Y > floorY + height + 3)
            return;

        ushort wall = useHellstonePrimary ? hellBrick : obsBrick;
        ushort accent = useHellstonePrimary ? obsBrick : hellBrick;

        FillBox(data, origin, size, cx - half - 2, cx + half + 2, floorY + 1, floorY + height + 2, cz - half - 2, cz + half + 2, 0);
        FillBox(data, origin, size, cx - half, cx + half, floorY - 10, floorY - 1, cz - half, cz + half, ash);

        BoxRing(data, origin, size, cx - half, cx + half, floorY, floorY + height, cz - half, cz + half, wall,
            roof: true, floor: true);
        FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 1, floorY + height - 1,
            cz - half + 1, cz + half - 1, 0);

        BoxRing(data, origin, size, cx - half, cx + half, floorY + 5, floorY + 5, cz - half, cz + half, accent);
        BoxRing(data, origin, size, cx - half, cx + half, floorY + 10, floorY + 10, cz - half, cz + half, accent);

        if (obsPlat != 0)
        {
            FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 5, floorY + 5, cz - half + 1, cz + half - 1, obsPlat);
            FillBox(data, origin, size, cx - half + 1, cx + half - 1, floorY + 10, floorY + 10, cz - half + 1, cz + half - 1, obsPlat);
            FillBox(data, origin, size, cx + 2, cx + 4, floorY + 5, floorY + 5, cz + 2, cz + 4, 0);
            FillBox(data, origin, size, cx - 4, cx - 2, floorY + 10, floorY + 10, cz - 4, cz - 2, 0);
        }

        FillBox(data, origin, size, cx - half, cx - half, floorY + 1, floorY + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx + half, cx + half, floorY + 1, floorY + 3, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 1, floorY + 3, cz - half, cz - half, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 1, floorY + 3, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + 6, floorY + 8, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx + half, cx + half, floorY + 6, floorY + 8, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx - 2, cx + 2, floorY + 6, floorY + 8, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - 2, cx + 2, floorY + 6, floorY + 8, cz - half, cz - half, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + 11, floorY + 13, cz - 1, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 1, floorY + 11, floorY + 13, cz + half, cz + half, 0);
        FillBox(data, origin, size, cx - 3, cx + 3, floorY + height, floorY + height, cz - 3, cz + 3, 0);
        FillBox(data, origin, size, cx - half, cx - half, floorY + height - 1, floorY + height, cz - 2, cz + 1, 0);
        FillBox(data, origin, size, cx - 1, cx + 2, floorY + height - 1, floorY + height, cz + half, cz + half, 0);
    }

    private static bool InLifeCrystalLod1ExactBox(int x, int y, int z) =>
        x >= -32 && x <= 31 && z >= -32 && z <= 31 && y >= -96 && y <= -33;

    private static bool RemixLifeCrystalCellOpen(int x, int y, int z)
    {
        int depth = BiomeDetector.GetSurfaceHeight(x, z) - y;
        if (y > WorldPlan.RemixFinishWorldSurfaceLineY) return false;
        bool inRoofCave = depth >= 0 && depth < WorldPlan.RemixCeilingDepth;
        bool inSurfaceBandCave = depth > WorldPlan.RemixSurfaceGroundDepth &&
            depth < WorldPlan.RemixMushroomLowDepth;
        if (!inRoofCave && !inSurfaceBandCave) return false;
        return RemixBaseBlock(x, y, z) == 0;
    }

    /// <summary>Vanilla AddLifeCrystal: 2x2 tile object anchored at left column x, bottom row y.</summary>
    private static bool LifeCrystalAnchorQualifies(int x, int y, int z)
    {
        if (_lifeCrystal == 0 || _lifeCrystalPart == 0) return false;
        if ((Hash(x, 1212, z) % 71u) != 0) return false;
        if (InLifeCrystalLod1ExactBox(x, y, z) ||
            InLifeCrystalLod1ExactBox(x + 1, y, z) ||
            InLifeCrystalLod1ExactBox(x, y + 1, z) ||
            InLifeCrystalLod1ExactBox(x + 1, y + 1, z)) return false;
        if (WorldPlan.RemixTerrainActive)
        {
            // Band-aware seam-safe probes against the base Remix terrain: all four cells
            // must be naturally open air in an allowed cave band and both bottom row
            // columns must rest on natural solid floor.
            if (!RemixLifeCrystalCellOpen(x, y, z) ||
                !RemixLifeCrystalCellOpen(x + 1, y, z) ||
                !RemixLifeCrystalCellOpen(x, y + 1, z) ||
                !RemixLifeCrystalCellOpen(x + 1, y + 1, z)) return false;
            return RemixBaseBlock(x, y - 1, z) != 0 && RemixBaseBlock(x + 1, y - 1, z) != 0;
        }
        int depthLeft = BiomeDetector.GetSurfaceHeight(x, z) - y;
        int depthRight = BiomeDetector.GetSurfaceHeight(x + 1, z) - y;
        // Bottom row depth 33..360 keeps both rows inside the vanilla 32..360 depth band.
        if (depthLeft < 33 || depthLeft > 360 || depthRight < 33 || depthRight > 360) return false;
        if (Underground(x, y - 1, z, depthLeft + 1, _stone) == 0 ||
            Underground(x + 1, y - 1, z, depthRight + 1, _stone) == 0) return false;
        if (Underground(x, y, z, depthLeft, _stone) != 0 ||
            Underground(x + 1, y, z, depthRight, _stone) != 0) return false;
        if (Underground(x, y + 1, z, depthLeft - 1, _stone) != 0 ||
            Underground(x + 1, y + 1, z, depthRight - 1, _stone) != 0) return false;
        return true;
    }

    private static void WriteLifeCrystalCell(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int y, int z, ushort model)
    {
        if (x < origin.X || x >= origin.X + size.X ||
            y < origin.Y || y >= origin.Y + size.Y ||
            z < origin.Z || z >= origin.Z + size.Z) return;
        int idx = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
        if (data[idx] == 0) data[idx] = model;
    }

    /// <summary>
    /// Vanilla LifeCrystals pass (WorldGen.cs:13919 + AddLifeCrystal): point-wise deterministically
    /// places natural glowing 2x2 LifeCrystalBlock hearts on open Underground/Cavern cave floors
    /// (mineable for one LifeCrystal). Compressed Remix mapping: vanilla j3 range
    /// worldSurface..maxTilesY-400 is below the worldSurface line Y=6 and above the Remix mushroom
    /// layer, so crystals appear on cave floors in the inverted roof (depth 0..191) below Y=6 and in
    /// the relocated surface band (depth 221..329), never on the relocated surface top, mushroom band,
    /// or Underworld. Strictly independent of chunk origin/size so overlapping buffers match identically.
    /// </summary>
    private static void PlaceNaturalLifeCrystals(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (_lifeCrystal == 0 || _lifeCrystalPart == 0 || origin.Y > 30 || origin.Y + size.Y < -360) return;
        int xMin = origin.X - 1, xMax = origin.X + size.X - 1;
        int yMin = origin.Y - 1, yMax = origin.Y + size.Y - 1;
        for (int z = origin.Z; z < origin.Z + size.Z; z++)
        {
            for (int ax = xMin; ax <= xMax; ax++)
            {
                if ((Hash(ax, 1212, z) % 71u) != 0) continue;
                for (int ay = yMin; ay <= yMax; ay++)
                {
                    if (!LifeCrystalAnchorQualifies(ax, ay, z)) continue;
                    // Adjacent qualifying anchors in the same rows would share a column;
                    // the leftmost raw anchor wins so overlapping buffers agree exactly.
                    if (LifeCrystalAnchorQualifies(ax - 1, ay, z)) continue;
                    WriteLifeCrystalCell(data, origin, size, ax, ay, z, _lifeCrystal);
                    WriteLifeCrystalCell(data, origin, size, ax + 1, ay, z, _lifeCrystalPart);
                    WriteLifeCrystalCell(data, origin, size, ax, ay + 1, z, _lifeCrystalPart);
                    WriteLifeCrystalCell(data, origin, size, ax + 1, ay + 1, z, _lifeCrystalPart);
                }
            }
        }
    }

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
        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(maxY, origin.Y + size.Y - 1);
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
                        if (y == top - 3) data[offset] = stone;
                        else if (y >= top - 2) data[offset] = 0;
                    }
                    else if (bank)
                    {
                        if (y < top && data[offset] == 0) data[offset] = y == top - 1 ? grass : dirt;
                        else if (y == top) data[offset] = grass;
                    }
                }
            }
    }

    /// <summary>
    /// Vanilla Floating Sky Islands (WorldGen.CloudIsland + IslandHouse) unified via
    /// <see cref="WorldSiteRegistry"/> (core islands in Region (0,0) + infinite regional islands).
    /// </summary>
    public static void GenerateSkyIslands(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y + size.Y < 190 || origin.Y > 360) return;
        var sites = WorldSiteRegistry.GetSitesOverlapping(origin, size);
        for (int i = 0; i < sites.Count; i++)
        {
            var site = sites[i];
            if (site.Kind == WorldSiteKind.SkyIsland)
                StampSkyIsland(data, origin, size, site.X, site.Z, site.AnchorY);
        }
    }

    /// <summary>Vanilla FinishRemixWorld converts Cloud/RainCloud (TileID 189/196) and
    /// Sunplate (TileID 202) sky tiles into LesionBlock 474 (Corruption) or FleshBlock 195
    /// (Crimson); Drunk+Remix splits by world X half around x=0.</summary>
    private static ushort RemixEvilSkyModel(int worldX, ushort fallback,
        ushort fleshBlock, ushort lesionBlock)
    {
        if (!WorldPlan.RemixTerrainActive) return fallback;
        bool crimson = WorldPlan.IsRemixFinishCrimsonSide(worldX, WorldPlan.Evil,
            WorldPlan.DrunkWorld, WorldPlan.Seed);
        ushort evil = crimson ? fleshBlock : lesionBlock;
        return evil != 0 ? evil : fallback;
    }

    private static void StampSkyIsland(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        int minX = cx - 14, maxX = cx + 14;
        int minZ = cz - 12, maxZ = cz + 12;
        int minY = top - 9, maxY = top + 7;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        // Vanilla FinishGetGoodWorld converts floating-island grass above the lowest cloud
        // row to CorruptGrass/CrimsonGrass; FinishRemixWorld then converts all active sky
        // tiles above Main.worldSurface to the world evil (Drunk+Remix splits by X half),
        // turning both grass and interior Stone into evil variants.
        string grassId = !WorldPlan.RemixTerrainActive && WorldPlan.GetGoodWorld
            ? (WorldPlan.Evil == "Crimson" ? "CrimsonGrass" : "CorruptGrass")
            : "Grass";
        ushort grass = (ushort)Blocks.Model(grassId);
        if (grass == 0) grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        ushort stone = (ushort)Blocks.Model("Stone");
        ushort cloud = (ushort)Blocks.Model("Cloud");
        ushort rainCloud = (ushort)Blocks.Model("RainCloud");
        ushort sunplate = (ushort)Blocks.Model("SunplateBlock");
        ushort skyPlat = (ushort)Blocks.Model("SkywarePlatform");
        ushort fleshBlock = (ushort)Blocks.Model("FleshBlock");
        ushort lesionBlock = (ushort)Blocks.Model("LesionBlock");
        if (cloud == 0) cloud = stone;
        if (rainCloud == 0) rainCloud = cloud;
        ushort skySunplate = RemixEvilSkyModel(cx, sunplate, fleshBlock, lesionBlock);

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(top, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                ushort cellCloud = RemixEvilSkyModel(x, cloud, fleshBlock, lesionBlock);
                ushort cellRainCloud = RemixEvilSkyModel(x, rainCloud, fleshBlock, lesionBlock);
                ushort cellGrass = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(grass, x, top)
                    : grass;
                ushort cellStone = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(stone, x, top)
                    : stone;
                for (int y = y0; y <= y1; y++)
                {
                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    if (y <= top - 1)
                    {
                        float cdx = (x - cx) / 13.0f;
                        float cdz = (z - cz) / 11.0f;
                        float cdy = (y - (top - 4.2f)) / 4.2f;
                        float puff = ((Hash(x >> 1, y, z >> 1) & 7u) - 3) * 0.045f;
                        if (cdx * cdx + cdz * cdz + cdy * cdy <= 1.0f + puff)
                            data[offset] = (y <= top - 6 && (Hash(x, y, z) & 3u) == 0) ? cellRainCloud : cellCloud;
                    }

                    float dx = (x - cx) / 9.5f;
                    float dz = (z - cz) / 7.5f;
                    float dy = (y - (top - 2.6f)) / 3.4f;
                    if (dx * dx + dz * dz + dy * dy <= 1f)
                        data[offset] = y == top ? cellGrass : (y >= top - 2 ? dirt : cellStone);
                }
            }

        if (sunplate != 0)
        {
            BoxRing(data, origin, size, cx - 3, cx + 3, top + 1, top + 5, cz - 3, cz + 3, skySunplate, roof: true, floor: false);
            FillBox(data, origin, size, cx - 2, cx + 2, top + 1, top + 4, cz - 2, cz + 2, 0);
            FillBox(data, origin, size, cx - 2, cx + 2, top + 6, top + 6, cz - 2, cz + 2, skySunplate);
            FillBox(data, origin, size, cx - 1, cx + 1, top + 1, top + 3, cz + 3, cz + 3, 0);
            FillBox(data, origin, size, cx, cx, top + 1, top + 2, cz - 3, cz - 3, 0);
            FillBox(data, origin, size, cx - 3, cx - 3, top + 2, top + 3, cz - 1, cz + 1, 0);
            FillBox(data, origin, size, cx + 3, cx + 3, top + 2, top + 3, cz - 1, cz + 1, 0);
            if (skyPlat != 0)
            {
                SetIfInBounds(data, origin, size, cx - 2, top + 3, cz - 2, skyPlat);
                SetIfInBounds(data, origin, size, cx + 2, top + 3, cz - 2, skyPlat);
            }
        }

        // Vanilla FinishGetGoodWorld kills small plants above floating-island grass that
        // was converted to evil grass; normal worlds keep their deterministic sky flora.
        if (!WorldPlan.GetGoodWorld)
            StampSkyIslandFlora(data, origin, size, cx, cz, top);
    }

    private static void StampSkyIslandFlora(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        if (tallGrass == 0 || marigold == 0 || blueFlower == 0) return;
        int py = top + 1;
        if (py < origin.Y || py >= origin.Y + size.Y) return;
        int x0 = Math.Max(cx - 10, origin.X), x1 = Math.Min(cx + 10, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 10, origin.Z), z1 = Math.Min(cz + 10, origin.Z + size.Z - 1);
        float dy = 2.6f / 3.4f;
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                // Keep the Sunplate IslandHouse interior/footprint clear.
                if (Math.Abs(x - cx) <= 3 && Math.Abs(z - cz) <= 3) continue;
                float dx = (x - cx) / 9.5f;
                float dz = (z - cz) / 7.5f;
                if (dx * dx + dz * dz + dy * dy > 1f) continue;
                uint h = Hash(x, 0x51F0, z);
                if (h % 3u != 0) continue;
                int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (py - origin.Y);
                if (data[offset] != 0) continue;
                data[offset] = ((h >> 8) % 3u) switch
                {
                    0 => marigold,
                    1 => blueFlower,
                    _ => tallGrass,
                };
            }
    }

    public static void GenerateSkyLakes(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (origin.Y + size.Y < 190 || origin.Y > 360) return;
        var sites = WorldSiteRegistry.GetSitesOverlapping(origin, size);
        for (int i = 0; i < sites.Count; i++)
        {
            var site = sites[i];
            if (site.Kind == WorldSiteKind.SkyLake)
                StampSkyLake(data, origin, size, site.X, site.Z, site.AnchorY);
        }
    }

    private static void StampSkyLake(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        int minX = cx - 13, maxX = cx + 13;
        int minZ = cz - 11, maxZ = cz + 11;
        int minY = top - 9, maxY = top + 1;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort cloud = (ushort)Blocks.Model("Cloud");
        ushort rainCloud = (ushort)Blocks.Model("RainCloud");
        ushort fleshBlock = (ushort)Blocks.Model("FleshBlock");
        ushort lesionBlock = (ushort)Blocks.Model("LesionBlock");
        string grassId = !WorldPlan.RemixTerrainActive && WorldPlan.GetGoodWorld
            ? (WorldPlan.Evil == "Crimson" ? "CrimsonGrass" : "CorruptGrass")
            : "Grass";
        ushort grass = (ushort)Blocks.Model(grassId);
        if (grass == 0) grass = (ushort)Blocks.Model("Grass");
        ushort dirt = (ushort)Blocks.Model("Dirt");
        if (cloud == 0) return;
        if (rainCloud == 0) rainCloud = cloud;

        int x0 = Math.Max(minX, origin.X), x1 = Math.Min(maxX, origin.X + size.X - 1);
        int z0 = Math.Max(minZ, origin.Z), z1 = Math.Min(maxZ, origin.Z + size.Z - 1);
        int y0 = Math.Max(minY, origin.Y), y1 = Math.Min(top, origin.Y + size.Y - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                ushort cellCloud = RemixEvilSkyModel(x, cloud, fleshBlock, lesionBlock);
                ushort cellRainCloud = RemixEvilSkyModel(x, rainCloud, fleshBlock, lesionBlock);
                ushort cellGrass = WorldPlan.RemixTerrainActive
                    ? RemixFinishConvertBlock(grass, x, top)
                    : grass;
                for (int y = y0; y <= y1; y++)
                {
                    float dx = (x - cx) / 12.0f;
                    float dz = (z - cz) / 10.0f;
                    float dy = (y - (top - 3.6f)) / 4.8f;
                    if (dx * dx + dz * dz + dy * dy > 1.0f) continue;

                    int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y);
                    bool inLakeBasin = Math.Abs(x - cx) <= 6 && Math.Abs(z - cz) <= 4 && y >= top - 3 && y <= top;
                    if (inLakeBasin)
                        data[offset] = 0;
                    else if (y == top && (Math.Abs(x - cx) >= 7 || Math.Abs(z - cz) >= 5))
                        data[offset] = Math.Abs(x - cx) <= 9 && Math.Abs(z - cz) <= 7 ? cellGrass : cellCloud;
                    else if (y == top - 1 && Math.Abs(x - cx) <= 9 && Math.Abs(z - cz) <= 7)
                        data[offset] = dirt;
                    else
                        data[offset] = (y <= top - 6 && (Hash(x, y, z) & 2u) == 0) ? cellRainCloud : cellCloud;
                }
            }

        // FinishGetGoodWorld plant cleanup also applies to grass on floating Sky Lake rims.
        if (!WorldPlan.GetGoodWorld)
            StampSkyLakeFlora(data, origin, size, cx, cz, top);
    }

    private static void StampSkyLakeFlora(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top)
    {
        ushort tallGrass = (ushort)Blocks.Model("TallGrass");
        ushort marigold = (ushort)Blocks.Model("YellowMarigold");
        ushort blueFlower = (ushort)Blocks.Model("SkyBlueFlower");
        if (tallGrass == 0 || marigold == 0 || blueFlower == 0) return;
        int py = top + 1;
        if (py < origin.Y || py >= origin.Y + size.Y) return;
        int x0 = Math.Max(cx - 9, origin.X), x1 = Math.Min(cx + 9, origin.X + size.X - 1);
        int z0 = Math.Max(cz - 7, origin.Z), z1 = Math.Min(cz + 7, origin.Z + size.Z - 1);
        float dy = 3.6f / 4.8f;
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int adx = Math.Abs(x - cx), adz = Math.Abs(z - cz);
                if (!(adx >= 7 || adz >= 5)) continue; // Sky Lake grass rim
                float dx = (x - cx) / 12.0f;
                float dz = (z - cz) / 10.0f;
                if (dx * dx + dz * dz + dy * dy > 1.0f) continue;
                uint h = Hash(x, 0x51F1, z);
                if (h % 3u != 0) continue;
                int offset = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (py - origin.Y);
                if (data[offset] != 0) continue;
                data[offset] = ((h >> 8) % 3u) switch
                {
                    0 => marigold,
                    1 => blueFlower,
                    _ => tallGrass,
                };
            }
    }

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

    /// <summary>
    /// Vanilla TerrainPass Dirt-Layer → Rock-Layer boundary (37..73 blocks below surface).
    /// </summary>
    public static int GetRockLayerDepth(int x, int z) =>
        55 + Mathf.RoundToInt(RockLayerNoise.GetNoise2D(x, z) * 18f);
}
