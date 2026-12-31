using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class WorldFeatures
{
    /// <summary>
    /// Vanilla WorldGen.NotTheBees terrain postprocess (called repeatedly during worldgen):
    /// most natural grass/dirt/stone inside the upper map converts to JungleGrass/Mud/Hive
    /// with MushroomGrass/CrispyHoneyBlock in the lava-adjacent band; SlushBlock becomes
    /// HoneyBlock and ocean-strip Sand becomes HoneyBlock. Ores, dungeon/temple bricks,
    /// clay/silt, clouds, wood, structures and the Underworld keep their identities.
    /// Remix + Not the Bees (Get Fixed Boi/Zenith) compressed mapping converts the
    /// relocated surface/underground/mushroom bands (depth 220..394) only in the central
    /// map, preserving the outer 1/7 evil strips (|x| >= 129) and inverted roof/headroom/
    /// Underworld, matching Vanilla NotTheBees' Remix skip conditions.
    /// Compressed 3D mapping is pure world coordinates so chunks overlap seamlessly.
    /// </summary>
    public static void ApplyNotTheBeesTerrain(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.NotTheBeesWorld) return;
        EnsureBlockCache();
        if (_notTheBeesMap.Count == 0) RefreshBlockCache();
        if (_notTheBeesMap.Count == 0) return;
        ushort jungleGrass = _jungleGrass;
        ushort mushroomGrass = _mushroomGrass;
        ushort mud = _mud;
        ushort hive = _hiveBlock;
        ushort honey = _honeyBlock;
        ushort crispy = _crispyHoneyBlock;
        ushort sand = _sandModel;
        if (hive == 0 || mud == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int worldX = origin.X + x;
                int worldZ = origin.Z + z;
                // Vanilla dungeon-side NotTheBees skip: preserve normal terrain/sand on the
                // Dungeon-side ocean and coastal strip (project Dungeon is East).
                if (!WorldPlan.RemixTerrainActive && WorldPlan.IsInNotTheBeesDungeonSideOceanCoast(worldX))
                    continue;
                int surface = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
                int colBase = (z * sx + x) * sy;
                for (int y = 0; y < sy; y++)
                {
                    ushort model = data[colBase + y];
                    if (model == 0) continue;
                    int worldY = origin.Y + y;
                    // Vanilla FinishNotTheBees: For the Worthy + Not the Bees converts
                    // HellstoneBrick (76) to CrispyHoneyBlock (230) everywhere.
                    if (WorldPlan.GetGoodWorld && _hellstoneBrick != 0 && model == _hellstoneBrick && crispy != 0)
                    {
                        data[colBase + y] = crispy;
                        continue;
                    }
                    // Vanilla FinishNotTheBees: Vines(52) supported by JungleGrass(60) or
                    // JungleVines(62) become JungleVines(62). y-1 was already visited so the
                    // supporting ground cell reflects the Not the Bees conversion.
                    if (_vines != 0 && model == _vines && _jungleVines != 0 && y > 0)
                    {
                        ushort below = data[colBase + y - 1];
                        if (below == _jungleGrass || below == _jungleVines)
                        {
                            data[colBase + y] = _jungleVines;
                            continue;
                        }
                    }
                    int depth = surface - worldY;
                    if (WorldPlan.RemixTerrainActive)
                    {
                        // Remix+NotBees central surface/underground/mushroom bands only;
                        // keep outer evil strips (FinishRemixWorld) and roof/Underworld.
                        if (depth < WorldPlan.RemixSurfaceGroundDepth ||
                            depth >= WorldPlan.RemixMushroomHighDepth) continue;
                        if (System.Math.Abs(worldX) >= WorldPlan.RemixOuterEvilStripMinAbsX) continue;
                    }
                    else if (depth < 0 || depth > NotTheBeesCrispyBottomDepth)
                    {
                        continue;
                    }
                    ushort next = model;
                    if (_notTheBeesMap.TryGetValue(model, out byte kind))
                    {
                        next = kind switch
                        {
                            1 => depth >= NotTheBeesLavaLineDepth ? mushroomGrass : jungleGrass,
                            2 => mud,
                            3 => honey,
                            4 => depth >= NotTheBeesLavaLineDepth ? crispy : hive,
                            _ => model,
                        };
                    }
                    else if (model == sand && WorldPlan.IsInNotTheBeesOppositeOceanCoast(worldX))
                    {
                        next = honey;
                    }
                    // Vanilla FinishNotTheBees SpreadGrass(59 -> 60/70): exposed Mud grows
                    // JungleGrass above the lava line or MushroomGrass below it. Uses the
                    // original above cell (not yet visited in ascending Y order) so overlap
                    // matches except at the top buffer row, where the neighbor is unknown.
                    if (next == mud && y + 1 < sy && data[colBase + y + 1] == 0)
                    {
                        next = depth >= NotTheBeesLavaLineDepth ? mushroomGrass : jungleGrass;
                    }
                    // Vanilla FinishNotTheBees: JungleGrass within 20 tiles of Ebonstone or
                    // Crimstone becomes Corrupt/CrimsonJungleGrass (TileIDs 661/662).
                    else if (next == jungleGrass &&
                        TryNotTheBeesNearEvilChasm(worldX, worldY, worldZ, out bool crimsonNear))
                    {
                        ushort evilGrass = crimsonNear ? _crimsonJungleGrass : _corruptJungleGrass;
                        if (evilGrass != 0) next = evilGrass;
                    }
                    if (next != 0 && next != model) data[colBase + y] = next;
                }
            }
    }

    private static bool TryNotTheBeesNearEvilChasm(int worldX, int worldY, int worldZ, out bool crimson)
    {
        crimson = false;
        if (WorldPlan.HasCorruption && NotTheBeesNearChasm(CorruptionCenterX, CorruptionCenterZ, CorruptionSurfaceY,
                worldX, worldY, worldZ, 3.6f, 5.5f)) return true;
        if (WorldPlan.HasCrimson && NotTheBeesNearChasm(CrimsonCenterX, CrimsonCenterZ, CrimsonSurfaceY,
                worldX, worldY, worldZ, 5.0f, 7.0f))
        {
            crimson = true;
            return true;
        }
        return false;
    }

    private static bool NotTheBeesNearChasm(int cx, int cz, int top, int worldX, int worldY, int worldZ,
        float shaftRadius, float capRadius)
    {
        float dx = worldX - cx, dz = worldZ - cz;
        float radial = MathF.Sqrt(dx * dx + dz * dz);
        float dyShaft = worldY > top + 1 ? worldY - (top + 1) : (worldY < top - 37 ? (top - 37) - worldY : 0f);
        float drShaft = MathF.Max(0f, radial - shaftRadius);
        float dyCap = MathF.Min(MathF.Abs(worldY - top), MathF.Abs(worldY - (top + 1)));
        float drCap = MathF.Max(0f, radial - capRadius);
        float distSq = MathF.Min(dyShaft * dyShaft + drShaft * drShaft, dyCap * dyCap + drCap * drCap);
        return distSq <= 20f * 20f;
    }

    /// <summary>
    /// Vanilla WorldGen.NotTheBees background-wall pass (WallID ids). Preserves MudUnsafe
    /// (15), JungleUnsafe (64/204..207), LihzahrdBrickUnsafe (87), DiscWall (82), Cloud (73),
    /// SpiderUnsafe (62), Granite/Marble, Hell/Obsidian brick, Iridescent/Mudstone/Mahogany,
    /// GoldBrick, sand/hardened-sand/sandstone, LivingWoodUnsafe, glass walls, dungeon walls
    /// and the Dirt/Grass special cases (2 stays 2, 196..199 stay, 63 -> 64). Every other
    /// positive natural wall converts to HiveUnsafe (86). The project catalog exposes
    /// HiveWall (108), whose Wall_108 sheet is identical to vanilla Wall_86 (BlendGroup 86=108).
    /// </summary>
    public static int NotTheBeesConvertWallType(int wallId)
    {
        if (wallId <= 0) return wallId;
        if (wallId == 2 || (wallId >= 196 && wallId <= 199)) return wallId;
        if (wallId == 63) return 64;
        if (wallId == 3 || wallId == 83 || wallId == 73 || wallId == 62 ||
            wallId == 180 || wallId == 178 || wallId == 13 || wallId == 14 ||
            wallId == 312 || wallId == 313 || wallId == 10 || wallId == 23 ||
            wallId == 24 || wallId == 42 || wallId == 34 || wallId == 82 ||
            wallId == 87 || wallId == 187 || wallId == 216 || wallId == 244 ||
            wallId == 15 || wallId == 64 || (wallId >= 204 && wallId <= 207) ||
            wallId == 21 || (wallId >= 88 && wallId <= 93) ||
            wallId == 241 || wallId == 242 || wallId == 243 ||
            wallId == 7 || wallId == 8 || wallId == 9 || (wallId >= 94 && wallId <= 99))
            return wallId;
        return 86;
    }

    /// <summary>Maps a catalog wall id through NotTheBeesConvertWallType. HiveUnsafe (86)
    /// resolves to the project's HiveWall item id (108, identical Wall_86/Wall_108 sheet).</summary>
    public static string NotTheBeesWallIdFor(string wallId)
    {
        if (!world.WallCatalog.TryGetWallId(wallId, out int numeric)) return wallId;
        int mapped = NotTheBeesConvertWallType(numeric);
        if (mapped == 86 || mapped == 108) return "HiveWall";
        return mapped == numeric ? wallId : wallId;
    }

    /// <summary>Vanilla FinishRemixWorld/SpreadingGrass evil conversion cells: active base
    /// terrain above Main.worldSurface (compressed horizontal line Y=6) or anywhere inside
    /// the outer 1/7 X strips (|worldX| >= 129).</summary>
    public static bool IsRemixFinishEvilCell(int worldX, int worldY) =>
        WorldPlan.RemixTerrainActive &&
        (worldY > WorldPlan.RemixFinishWorldSurfaceLineY || WorldPlan.IsInRemixOuterEvilStrip(worldX));

    /// <summary>Converts one voxel model using the vanilla Convert type 1 (Corruption) or
    /// type 4 (Crimson) sets for FinishRemixWorld/SpreadingGrass. Drunk+Remix splits the
    /// target evil by world X half using GenVars.crimsonLeft. Pure world-coordinate mapping
    /// so overlapping chunk/sub-buffer generation is identical.</summary>
    public static ushort RemixFinishConvertBlock(ushort model, int worldX, int worldY)
    {
        if (model == 0 || !IsRemixFinishEvilCell(worldX, worldY)) return model;
        EnsureBlockCache();
        bool crimson = WorldPlan.IsRemixFinishCrimsonSide(
            worldX, WorldPlan.Evil, WorldPlan.DrunkWorld, WorldPlan.Seed);
        var map = crimson ? _remixEvilCrimson : _remixEvilCorruption;
        return map.TryGetValue(model, out ushort next) ? next : model;
    }

    private static void EnsureBlockCache()
    {
        if (_stone == 0 && Blocks.Model("Stone") > 0)
            RefreshBlockCache();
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

    private static void SetIfInBounds(Span<ushort> data, Vector3I origin, Vector3I size,
        int wx, int wy, int wz, ushort block)
    {
        if (wx < origin.X || wx >= origin.X + size.X ||
            wy < origin.Y || wy >= origin.Y + size.Y ||
            wz < origin.Z || wz >= origin.Z + size.Z)
            return;
        data[((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y)] = block;
    }

    /// <summary>
    /// Vanilla 1.4.6.2 structures & micro-biomes in 3D, unified across bounded and infinite worlds
    /// via <see cref="WorldSiteRegistry"/> (Region (0,0) only for Small/Medium/Large; deterministic
    /// 384-voxel macro regions for Infinite worlds).
    /// </summary>
    public static void GenerateStructures(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        PlaceNaturalLifeCrystals(data, origin, size);
        var sites = WorldSiteRegistry.GetSitesOverlapping(origin, size);
        for (int i = 0; i < sites.Count; i++)
        {
            var site = sites[i];
            switch (site.Kind)
            {
                case WorldSiteKind.Dungeon:
                    GenerateDungeonAt(data, origin, size, site.X, site.Z, site.AnchorY, site.SurfaceY, site.Seed);
                    break;
                case WorldSiteKind.JungleTemple:
                    GenerateJungleTempleAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.CorruptionChasm:
                    if (WorldPlan.HasCorruption)
                        GenerateCorruptionChasmAt(data, origin, size, site.X, site.Z, site.SurfaceY);
                    break;
                case WorldSiteKind.CrimsonChasm:
                    if (WorldPlan.HasCrimson)
                        GenerateCrimsonChasmAt(data, origin, size, site.X, site.Z, site.SurfaceY);
                    break;
                case WorldSiteKind.Aether:
                    GenerateAetherAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.LivingTree:
                    GenerateLivingTreeAt(data, origin, size, site.X, site.Z, site.SurfaceY);
                    break;
                case WorldSiteKind.DesertPyramid:
                    GenerateDesertPyramidAndAntlionNestAt(data, origin, size, site.X, site.Z, site.SurfaceY);
                    break;
                case WorldSiteKind.SwordShrine:
                    GenerateSwordShrineAt(data, origin, size, site.X, site.Z, site.SurfaceY);
                    break;
                case WorldSiteKind.GlowingMushroom:
                    GenerateGlowingMushroomBiomeAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.Beehive:
                    GenerateBeehiveAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.MarbleCave:
                    GenerateMarbleCaveAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.GraniteCave:
                    GenerateGraniteCaveAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
                case WorldSiteKind.SpiderCave:
                    GenerateSpiderCaveAt(data, origin, size, site.X, site.Z, site.AnchorY);
                    break;
            }
        }
        GenerateUnderworldHousesAndAshForest(data, origin, size);
        ApplyRemixCentralUnderworldClear(data, origin, size);
        PlantAshPlants(data, origin, size);
    }

    /// <summary>
    /// Vanilla WorldGen.FinishRemixWorld central Underworld clearing pass. Converts
    /// TileID 58 Hellstone (HellstoneOre model) to AshBlock and kills Obsidian,
    /// CrispyHoneyBlock and ShimmerBlock inside the central cleared band after all
    /// structures. Point-wise and seam-safe.
    /// </summary>
    public static void ApplyRemixCentralUnderworldClear(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        int x0 = Math.Max(origin.X, RemixCentralClearMinX);
        int x1 = Math.Min(origin.X + size.X - 1, RemixCentralClearMaxX);
        int y0 = Math.Max(origin.Y, RemixSpawnFloorY - RemixCentralClearBottomBelowSpawn);
        int y1 = origin.Y + size.Y - 1;
        if (x0 > x1 || y0 > y1) return;
        EnsureBlockCache();
        ushort hellstone = _hellstoneOre, ash = _ash, obsidian = _obsidian;
        ushort crispy = _crispyHoneyBlock, shimmer = _shimmerBlock;
        if (hellstone == 0 && obsidian == 0 && crispy == 0 && shimmer == 0) return;
        for (int z = origin.Z; z < origin.Z + size.Z; z++)
            for (int x = x0; x <= x1; x++)
            {
                int colBase = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                for (int y = y0; y <= y1; y++)
                {
                    if (!IsInRemixCentralClearedCell(x, y, z)) continue;
                    int idx = colBase + (y - origin.Y);
                    ushort model = data[idx];
                    if (model == 0) continue;
                    if (hellstone != 0 && model == hellstone)
                    {
                        if (ash != 0) data[idx] = ash;
                    }
                    else if ((obsidian != 0 && model == obsidian) ||
                        (crispy != 0 && model == crispy) ||
                        (shimmer != 0 && model == shimmer))
                    {
                        data[idx] = 0;
                    }
                }
            }
    }

    /// <summary>
    /// Vanilla GrassPlantsEvilPlantsAndPumpkinsOnSurface pass (WorldGen.cs:16724):
    /// every exposed AshGrass (TileID 633) cell gets an AshPlants (TileID 637) cutout.
    /// Compressed 3D mapping: outer Underworld Ash Forest floors and the Remix
    /// starting mound AshGrass rim/lip, excluding ruined Underworld house footprints.
    /// Runs after all structures so trees/houses/chests are never overwritten, and uses
    /// a pure world-coordinate floor probe for a sub-buffer's bottom row so overlap
    /// generation matches full chunks exactly.
    /// </summary>
    public static void PlantAshPlants(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        EnsureBlockCache();
        if (_ashGrass == 0 || _ashPlantFrames[0] == 0) return;
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
            {
                int worldX = origin.X + x, worldZ = origin.Z + z;
                int colBase = (z * size.X + x) * size.Y;
                for (int y = 0; y < size.Y; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int worldY = origin.Y + y;
                    if (!IsAshGrassForPlantSurfaceAt(worldX, worldY - 1, worldZ)) continue;
                    if (y > 0 && data[idx - 1] != _ashGrass) continue;
                    data[idx] = PickAshPlantModel(worldX, worldY, worldZ);
                }
            }
    }

    /// <summary>Vanilla Tile 637 AshPlants frame selection: default random frame 0..5;
    /// FinishRemixWorld central Underworld bands override flowers to frames 6..10.</summary>
    private static ushort PickAshPlantModel(int worldX, int worldY, int worldZ)
    {
        uint h = Hash(worldX, 0x637, worldZ);
        int frame = (int)(h % 6u);
        if (WorldPlan.RemixTerrainActive && IsInRemixCentralClearedCell(worldX, worldY, worldZ))
            frame = 6 + (int)((h >> 8) % 5u);
        ushort model = _ashPlantFrames[frame];
        return model != 0 ? model : _ashPlantFrames[0];
    }

    private static bool IsAshGrassForPlantSurfaceAt(int worldX, int worldY, int worldZ)
    {
        if (IsInUnderworldStructureFootprint(worldX, worldY, worldZ)) return false;
        if (WorldPlan.RemixTerrainActive && IsRemixMoundOverwriteCell(worldX, worldY, worldZ))
            return IsRemixMoundAshGrassSurface(worldX, worldY, worldZ);
        int depth = BiomeDetector.GetSurfaceHeight(worldX, worldZ) - worldY;
        if (depth < WorldPlan.UnderworldBaseDepth) return false;
        return UnderworldBlock(worldX, worldY, worldZ, depth, _ash) == _ashGrass;
    }

    // ── Vanilla MossAndMossCaves + LongMoss generation ───────────────

    public const int NaturalMossPatchCellSize = 28;
    public const int NaturalNeonMossCellSize = 96;
    private const int NaturalMossMaxRadiusXZ = 10;
    private const int NaturalMossMaxRadiusY = 20;
    private static readonly (int Dx, int Dy, int Dz)[] NaturalMossExposureDirs =
    [
        (0, -1, 0), (0, 1, 0), (-1, 0, 0), (1, 0, 0), (0, 0, -1), (0, 0, 1),
    ];

    private readonly record struct MossBlob(int X, int Y, int Z, int Rx, int Ry, int Rz, int Style);

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

    /// <summary>Vanilla setMoss/randMoss: primary moss color by X third (Green..Purple).</summary>
    public static int PrimaryMossStyleForX(int x)
    {
        int third = WorldPlan.MacroHalfX / 3;
        if (x < -third) return _primaryMossColor0;
        if (x < third) return _primaryMossColor1;
        return _primaryMossColor2;
    }

    public static int NeonMossStyle => _neonMossStyle;

    private static bool TryGetPrimaryMossBlob(int gx, int gz, out MossBlob blob)
    {
        uint h = Hash(gx, 0x4D11, gz);
        if ((h % 5u) >= 2u)
        {
            blob = default;
            return false;
        }
        int cx = gx * NaturalMossPatchCellSize + 4 + (int)((h >> 3) % 20u);
        int cz = gz * NaturalMossPatchCellSize + 4 + (int)((h >> 9) % 20u);
        int surface = BiomeDetector.GetSurfaceHeight(cx, cz);
        int rockDepth = GetRockLayerDepth(cx, cz);
        int minDepth = rockDepth + 28;
        int maxDepth = Math.Min(340, WorldPlan.UnderworldBaseDepth - 36);
        if (maxDepth <= minDepth) maxDepth = minDepth + 1;
        int depth = minDepth + (int)((h >> 17) % (uint)(maxDepth - minDepth + 1));
        int rx = 7 + (int)((h >> 5) % 4u);
        int rz = 7 + (int)((h >> 11) % 4u);
        int ry = 12 + (int)((h >> 21) % 7u);
        blob = new MossBlob(cx, surface - depth, cz, rx, ry, rz, PrimaryMossStyleForX(cx));
        return true;
    }

    private static bool TryGetNeonMossBlob(int gx, int gz, out MossBlob blob)
    {
        uint h = Hash(gx, 0x4D22, gz);
        if ((h & 1u) != 0)
        {
            blob = default;
            return false;
        }
        int cx = gx * NaturalNeonMossCellSize + 10 + (int)((h >> 4) % 72u);
        int cz = gz * NaturalNeonMossCellSize + 10 + (int)((h >> 11) % 72u);
        int surface = BiomeDetector.GetSurfaceHeight(cx, cz);
        int rockDepth = GetRockLayerDepth(cx, cz);
        int minDepth = rockDepth + 18;
        int maxDepth = Math.Min(360, WorldPlan.UnderworldBaseDepth - 24);
        if (maxDepth <= minDepth) maxDepth = minDepth + 1;
        int depth = minDepth + (int)((h >> 19) % (uint)(maxDepth - minDepth + 1));
        int rx = 6 + (int)((h >> 6) % 4u);
        int rz = 6 + (int)((h >> 13) % 4u);
        int ry = 14 + (int)((h >> 23) % 7u);
        blob = new MossBlob(cx, surface - depth, cz, rx, ry, rz, _neonMossStyle);
        return true;
    }

    private static bool InMossBlob(in MossBlob blob, int x, int y, int z)
    {
        float dx = (x - blob.X) / (float)blob.Rx;
        float dy = (y - blob.Y) / (float)blob.Ry;
        float dz = (z - blob.Z) / (float)blob.Rz;
        return dx * dx + dy * dy + dz * dz <= 1.0f;
    }

    private static bool NaturalMossBlobTouchesChunk(in MossBlob blob, Vector3I origin, Vector3I size, int pad)
    {
        return blob.X + blob.Rx + pad >= origin.X &&
            blob.X - blob.Rx - pad < origin.X + size.X &&
            blob.Y + blob.Ry + pad >= origin.Y &&
            blob.Y - blob.Ry - pad < origin.Y + size.Y &&
            blob.Z + blob.Rz + pad >= origin.Z &&
            blob.Z - blob.Rz - pad < origin.Z + size.Z;
    }

    /// <summary>Base generated terrain model at a world coordinate (normal or Remix).</summary>
    public static ushort BaseBlock(int worldX, int worldY, int worldZ)
    {
        if (WorldPlan.RemixTerrainActive) return RemixBaseBlock(worldX, worldY, worldZ);
        string biomeName = BiomeDetector.GetGenerationBiome(worldX, worldZ);
        var biome = BiomeRegistry.Data[biomeName];
        int height = BiomeDetector.GetSurfaceHeight(worldX, worldZ, biome);
        int depth = height - worldY;
        if (depth < 0) return 0;
        bool inOceanBeach = WorldPlan.IsInOceanBeachStrip(worldX, worldZ) && _sandModel != 0;
        ushort rock = inOceanBeach && _sandstoneModel != 0
            ? _sandstoneModel
            : (ushort)Blocks.Model(biome.UndergroundBlock);
        ushort soil = inOceanBeach
            ? _sandModel
            : (ushort)Blocks.Model(biome.SubsurfaceBlock);
        ushort surface = inOceanBeach
            ? _sandModel
            : (ushort)Blocks.Model(biome.SurfaceBlock);
        if (depth == 0)
            return IsSurfaceCaveOpening(worldX, worldY, worldZ, depth) ? (ushort)0 : surface;
        if (depth < 5)
            return IsSurfaceCaveOpening(worldX, worldY, worldZ, depth) ? (ushort)0 : soil;
        return Underground(worldX, worldY, worldZ, depth, rock, soil, biomeName,
            GetRockLayerDepth(worldX, worldZ));
    }

    private static bool IsExposedInBufferOrBase(Span<ushort> data, Vector3I origin, Vector3I size,
        int worldX, int worldY, int worldZ)
    {
        foreach (var (dx, dy, dz) in NaturalMossExposureDirs)
        {
            int nx = worldX + dx, ny = worldY + dy, nz = worldZ + dz;
            int lx = nx - origin.X, ly = ny - origin.Y, lz = nz - origin.Z;
            ushort neighbor;
            if ((uint)lx < (uint)size.X && (uint)ly < (uint)size.Y && (uint)lz < (uint)size.Z)
                neighbor = data[(lz * size.X + lx) * size.Y + ly];
            else
                neighbor = BaseBlock(nx, ny, nz);
            if (neighbor == 0) return true;
        }
        return false;
    }

    private static bool IsExposedBaseStone(int worldX, int worldY, int worldZ)
    {
        if (BaseBlock(worldX, worldY, worldZ) != _stone) return false;
        return BaseBlock(worldX, worldY - 1, worldZ) == 0 ||
            BaseBlock(worldX, worldY + 1, worldZ) == 0 ||
            BaseBlock(worldX - 1, worldY, worldZ) == 0 ||
            BaseBlock(worldX + 1, worldY, worldZ) == 0 ||
            BaseBlock(worldX, worldY, worldZ - 1) == 0 ||
            BaseBlock(worldX, worldY, worldZ + 1) == 0;
    }

    private static int NaturalMossStyleAt(int worldX, int worldY, int worldZ)
    {
        int surface = BiomeDetector.GetSurfaceHeight(worldX, worldZ);
        int depth = surface - worldY;
        int maxDepth = Math.Min(360, WorldPlan.UnderworldBaseDepth - 24);
        if (depth < GetRockLayerDepth(worldX, worldZ) - 4 || depth > maxDepth + NaturalMossMaxRadiusY)
            return -1;

        int gx0 = FloorDiv(worldX - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gx1 = FloorDiv(worldX + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz0 = FloorDiv(worldZ - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz1 = FloorDiv(worldZ + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int style = -1;
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
                if (TryGetPrimaryMossBlob(gx, gz, out var blob) && InMossBlob(blob, worldX, worldY, worldZ))
                    style = blob.Style;

        int ngx0 = FloorDiv(worldX - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngx1 = FloorDiv(worldX + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz0 = FloorDiv(worldZ - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz1 = FloorDiv(worldZ + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        for (int gz = ngz0; gz <= ngz1; gz++)
            for (int gx = ngx0; gx <= ngx1; gx++)
                if (TryGetNeonMossBlob(gx, gz, out var blob) && InMossBlob(blob, worldX, worldY, worldZ))
                    return blob.Style;
        return style;
    }

    private static ushort NaturalMossBlockModelAt(int worldX, int worldY, int worldZ)
    {
        int style = NaturalMossStyleAt(worldX, worldY, worldZ);
        if (style < 0 || !IsExposedBaseStone(worldX, worldY, worldZ)) return 0;
        return _mossModels[style];
    }

    private static int MossStyleForModel(ushort model)
    {
        if (model == 0) return -1;
        for (int i = 0; i < 11; i++)
            if (_mossModels[i] == model || _mossBrickModels[i] == model) return i;
        return -1;
    }

    /// <summary>
    /// Vanilla WorldGen.MossAndMossCaves (primary moss patches + neon moss biomes) followed
    /// by the WorldGen LongMoss pass. 2D XY moss blobs map to 3D ellipsoids in the cavern
    /// layer; only exposed Stone becomes moss; every air cell adjacent to moss/moss-brick
    /// receives a TileID 184 LongMoss with vanilla support priority (below, above, left,
    /// right, then 3D -Z/+Z), style and deterministic frame variant.
    /// </summary>
    public static void ApplyNaturalMoss(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        EnsureBlockCache();
        if (_stone == 0 || _mossModels[0] == 0) return;
        int sx = size.X, sy = size.Y, sz = size.Z;
        var primaryBlobs = new List<MossBlob>();
        var neonBlobs = new List<MossBlob>();

        int gx0 = FloorDiv(origin.X - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gx1 = FloorDiv(origin.X + sx - 1 + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz0 = FloorDiv(origin.Z - NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        int gz1 = FloorDiv(origin.Z + sz - 1 + NaturalMossMaxRadiusXZ, NaturalMossPatchCellSize);
        for (int gz = gz0; gz <= gz1; gz++)
            for (int gx = gx0; gx <= gx1; gx++)
                if (TryGetPrimaryMossBlob(gx, gz, out var blob) &&
                    NaturalMossBlobTouchesChunk(blob, origin, size, 1))
                    primaryBlobs.Add(blob);

        int ngx0 = FloorDiv(origin.X - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngx1 = FloorDiv(origin.X + sx - 1 + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz0 = FloorDiv(origin.Z - NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        int ngz1 = FloorDiv(origin.Z + sz - 1 + NaturalMossMaxRadiusXZ, NaturalNeonMossCellSize);
        for (int gz = ngz0; gz <= ngz1; gz++)
            for (int gx = ngx0; gx <= ngx1; gx++)
                if (TryGetNeonMossBlob(gx, gz, out var blob) &&
                    NaturalMossBlobTouchesChunk(blob, origin, size, 1))
                    neonBlobs.Add(blob);

        if (primaryBlobs.Count == 0 && neonBlobs.Count == 0) return;

        foreach (var blob in primaryBlobs)
            StampNaturalMossBlob(data, origin, size, blob);
        foreach (var blob in neonBlobs)
            StampNaturalMossBlob(data, origin, size, blob);

        // Vanilla GenPassNameID.LongMoss: air cells adjacent to moss/moss-brick receive
        // TileID 184 cutout fronds.
        for (int z = 0; z < sz; z++)
            for (int x = 0; x < sx; x++)
            {
                int colBase = (z * sx + x) * sy;
                int wx = origin.X + x, wz = origin.Z + z;
                for (int y = 0; y < sy; y++)
                {
                    int idx = colBase + y;
                    if (data[idx] != 0) continue;
                    int wy = origin.Y + y;
                    int supportStyle = -1;
                    int face = -1;
                    int style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y - 1, z, wx, wy - 1, wz));
                    if (style >= 0) { supportStyle = style; face = 0; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y + 1, z, wx, wy + 1, wz))) >= 0)
                    { supportStyle = style; face = 1; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x - 1, y, z, wx - 1, wy, wz))) >= 0)
                    { supportStyle = style; face = 2; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x + 1, y, z, wx + 1, wy, wz))) >= 0)
                    { supportStyle = style; face = 3; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y, z - 1, wx, wy, wz - 1))) >= 0)
                    { supportStyle = style; face = 4; }
                    else if ((style = MossStyleForModel(MossNeighborModelAt(data, origin, size, x, y, z + 1, wx, wy, wz + 1))) >= 0)
                    { supportStyle = style; face = 5; }
                    if (supportStyle < 0) continue;
                    int variant = (int)(Hash(wx, 0x184 + wy * 131, wz) % 3u);
                    ushort longMoss = _longMossModels[(supportStyle * 6 + face) * 3 + variant];
                    if (longMoss != 0) data[idx] = longMoss;
                }
            }
    }

    private static void StampNaturalMossBlob(Span<ushort> data, Vector3I origin, Vector3I size,
        in MossBlob blob)
    {
        int sx = size.X, sy = size.Y, sz = size.Z;
        int minX = Math.Max(origin.X, blob.X - blob.Rx);
        int maxX = Math.Min(origin.X + sx - 1, blob.X + blob.Rx);
        int minY = Math.Max(origin.Y, blob.Y - blob.Ry);
        int maxY = Math.Min(origin.Y + sy - 1, blob.Y + blob.Ry);
        int minZ = Math.Max(origin.Z, blob.Z - blob.Rz);
        int maxZ = Math.Min(origin.Z + sz - 1, blob.Z + blob.Rz);
        if (minX > maxX || minY > maxY || minZ > maxZ) return;
        for (int wz = minZ; wz <= maxZ; wz++)
            for (int wx = minX; wx <= maxX; wx++)
            {
                int colBase = ((wz - origin.Z) * sx + (wx - origin.X)) * sy;
                for (int wy = minY; wy <= maxY; wy++)
                {
                    int idx = colBase + (wy - origin.Y);
                    if (data[idx] != _stone) continue;
                    if (!InMossBlob(blob, wx, wy, wz)) continue;
                    if (!IsExposedInBufferOrBase(data, origin, size, wx, wy, wz)) continue;
                    data[idx] = _mossModels[blob.Style];
                }
            }
    }

    private static ushort MossNeighborModelAt(Span<ushort> data, Vector3I origin, Vector3I size,
        int lx, int ly, int lz, int wx, int wy, int wz)
    {
        if ((uint)lx < (uint)size.X && (uint)ly < (uint)size.Y && (uint)lz < (uint)size.Z)
            return data[(lz * size.X + lx) * size.Y + ly];
        return NaturalMossBlockModelAt(wx, wy, wz);
    }

    public static Godot.Collections.Dictionary NaturalMossBlobInfoForTest(int gx, int gz, bool neon)
    {
        MossBlob blob = default;
        bool found = neon
            ? TryGetNeonMossBlob(gx, gz, out blob)
            : TryGetPrimaryMossBlob(gx, gz, out blob);
        var result = new Godot.Collections.Dictionary { ["found"] = found };
        if (!found) return result;
        result["x"] = blob.X;
        result["y"] = blob.Y;
        result["z"] = blob.Z;
        result["rx"] = blob.Rx;
        result["ry"] = blob.Ry;
        result["rz"] = blob.Rz;
        result["style"] = blob.Style;
        return result;
    }
}
