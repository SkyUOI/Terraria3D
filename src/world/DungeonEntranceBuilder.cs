using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>Vanilla Terraria 1.4.6.2 Dungeon entrance archetypes (DungeonEntranceType.cs).</summary>
public enum DungeonEntranceStyle
{
    Legacy = 0,
    Dome = 1,
    Tower = 2,
}

/// <summary>Vanilla Terraria 1.4.6.2 Dungeon brick/wall palettes (DungeonCrawler.cs:50-98).</summary>
public enum DungeonColorPalette
{
    Blue = 0,
    Green = 1,
    Pink = 2,
}

/// <summary>Vanilla Terraria 1.4.6.2 Dungeon stained-glass window styles (WindowType.cs).</summary>
public enum DungeonWindowStyle
{
    RegularWindows = 0,
    SkeletronMosaic = 1,
    MoonLordMosaic = 2,
}

/// <summary>One WallSystem panel generated as part of a Dungeon entrance (stained glass, mullion, or wrought-iron fence).</summary>
public readonly record struct DungeonEntranceWall(Vector3I SolidCell, Vector3I Normal, string WallId);

/// <summary>One interactive PlacedHouseItem prop (door, campfire brazier, hanging lantern, or water candle).</summary>
public readonly record struct DungeonEntranceProp(Vector3I VoxelPos, string ItemId, bool IsDoor);

/// <summary>Resolved deterministic specification for one Dungeon site's surface entrance.</summary>
public readonly record struct DungeonEntranceSpec(
    int CenterX,
    int CenterZ,
    int TopY,
    int SurfaceY,
    int SiteSeed,
    int PorchDir,
    bool IsDrunkBuried,
    DungeonEntranceStyle Style,
    DungeonColorPalette Color,
    DungeonWindowStyle WindowStyle,
    bool DomeHasPillarTrees,
    int LanternVariant)
{
    public string BrickId => Color switch
    {
        DungeonColorPalette.Green => "GreenDungeonBrick",
        DungeonColorPalette.Pink => "PinkDungeonBrick",
        _ => "BlueDungeonBrick",
    };

    public string PlatformId => Color switch
    {
        DungeonColorPalette.Green => "GreenBrickPlatform",
        DungeonColorPalette.Pink => "PinkBrickPlatform",
        _ => "BlueBrickPlatform",
    };

    public string DoorId => Color switch
    {
        DungeonColorPalette.Green => "GreenDungeonDoor",
        DungeonColorPalette.Pink => "PinkDungeonDoor",
        _ => "BlueDungeonDoor",
    };

    // Vanilla DungeonCrawler.cs:60-88 window glass & contrasting edge wall pairs.
    public string WindowGlassWallId => Color switch
    {
        DungeonColorPalette.Green => "RedStainedGlass",
        DungeonColorPalette.Pink => "BlueStainedGlass",
        _ => "GreenStainedGlass",
    };

    public string WindowEdgeWallId => Color switch
    {
        DungeonColorPalette.Green => "PinkBrickWall",
        DungeonColorPalette.Pink => "BlueBrickWall",
        _ => "GreenBrickWall",
    };

    public string LanternId => LanternVariant switch
    {
        1 => "BrassLantern",
        2 => "CagedLantern",
        3 => "ChainLantern",
        4 => "AlchemyLantern",
        5 => "OilRagSconse",
        _ => "CarriageLantern",
    };
}

/// <summary>
/// Faithful monumental 3D voxel + architectural replication of vanilla Terraria 1.4.6.2 Dungeon entrances:
/// <list type="bullet">
/// <item><c>LegacyDungeonEntrance.cs</c>: towering 27x22x23 crenellated fortress keep with four 5x5
/// raised corner watchtowers (to +29), cruciform stained-glass clerestory lancets, 2x2 vaulted interior
/// columns, 26-long open-pillar colonnade porch (12 tall) where the Old Man waits, and sweeping stairs.</item>
/// <item><c>TowerDungeonEntrance.cs</c>: monumental 3-tier receding Gothic cathedral tower rising 60
/// blocks above ground, with 6 deep-corbelled outer Campfire brazier turrets, Wrought Iron Fence
/// balconies, recessed under-lobby, and full-scale Skeletron / Moon Lord stained-glass mosaics.</item>
/// <item><c>DomeDungeonEntrance.cs</c>: sweeping 39-wide vaulted stone Pantheon cupola (+24 tall)
/// hugged by an overgrown hillside berm, 6 wide-spaced stepped exterior columns crowned with ruined-
/// temple trees (75%), soaring gabled cathedral apse with full-scale mosaic, and recessed under-lobby.</item>
/// </list>
/// All voxel stamping is pure, chunk-order independent, and keeps the three subterranean catacomb
/// vaults (<c>y &lt;= TopY - 12</c>) and Drunk-world buried Dungeon Tree invariants intact.
/// </summary>
public static class DungeonEntranceBuilder
{
    public const int SiteHalfX = 52;
    public const int SiteHalfZ = 28;
    public const int SurfaceExclusionPadX = 48;
    public const int SurfaceExclusionPadZ = 26;
    public const int MaxEntranceHeightAboveTop = 64;
    public const int MinDepthBelowTop = 72;

    /// <summary>Optional test override (-1 = deterministic vanilla roll; 0 = Legacy, 1 = Dome, 2 = Tower).</summary>
    public static int EntranceStyleOverrideForTest { get; set; } = -1;

    /// <summary>Optional test override (-1 = deterministic vanilla roll; 0 = Blue, 1 = Green, 2 = Pink).</summary>
    public static int ColorOverrideForTest { get; set; } = -1;

    /// <summary>Optional test override (-1 = deterministic vanilla roll; 0 = Regular, 1 = Skeletron, 2 = MoonLord).</summary>
    public static int WindowStyleOverrideForTest { get; set; } = -1;

    /// <summary>Optional test override (-1 = vanilla 75% roll; 0 = bare pillars, 1 = pillar trees).</summary>
    public static int DomePillarTreesOverrideForTest { get; set; } = -1;

    public static void ResetTestOverrides()
    {
        EntranceStyleOverrideForTest = -1;
        ColorOverrideForTest = -1;
        WindowStyleOverrideForTest = -1;
        DomePillarTreesOverrideForTest = -1;
    }

    /// <summary>
    /// Resolve deterministic vanilla 1.4.6.2 Dungeon entrance settings for a site.
    /// Exact vanilla probabilities (DungeonCrawler.cs:179-185): Legacy 4/9, Dome 2/9, Tower 3/9.
    /// Drunk worlds bury the entrance under the giant Dungeon Tree using the sealed Legacy chamber.
    /// </summary>
    public static DungeonEntranceSpec Resolve(int cx, int cz, int topY, int surfaceY, int siteSeed)
    {
        bool drunk = WorldPlan.DrunkWorld;
        bool remix = WorldPlan.RemixTerrainActive;
        // Porch/stairs always extend inland (-DungeonSide) so they stay clear of the Ocean strip
        // even in Small worlds (explicit 2D->3D ocean-margin guard).
        int porchDir = WorldPlan.DungeonSide >= 0 ? -1 : 1;

        DungeonEntranceStyle style;
        if (drunk)
        {
            style = DungeonEntranceStyle.Legacy;
        }
        else if (EntranceStyleOverrideForTest is >= 0 and <= 2)
        {
            style = (DungeonEntranceStyle)EntranceStyleOverrideForTest;
        }
        else
        {
            // Vanilla DungeonCrawler.cs:179-185:
            //   default Legacy; if Next(3)==0 -> Dome; if Next(3)==0 -> Tower.
            uint r1 = WorldPlan.HashSeed(siteSeed, 0xD101u) % 3u;
            uint r2 = WorldPlan.HashSeed(siteSeed, 0xD102u) % 3u;
            style = DungeonEntranceStyle.Legacy;
            if (r1 == 0u) style = DungeonEntranceStyle.Dome;
            if (r2 == 0u) style = DungeonEntranceStyle.Tower;
        }

        DungeonColorPalette color;
        if (remix)
        {
            // Vanilla DungeonCrawler.cs:52-53: Remix forces Crimson -> Pink, Corruption -> Blue.
            color = WorldPlan.Evil == "Crimson" ? DungeonColorPalette.Pink : DungeonColorPalette.Blue;
        }
        else if (drunk)
        {
            // Keep buried Drunk entrance hall Blue so FinishDrunkGen & buried-tree tests stay stable.
            color = DungeonColorPalette.Blue;
        }
        else if (ColorOverrideForTest is >= 0 and <= 2)
        {
            color = (DungeonColorPalette)ColorOverrideForTest;
        }
        else
        {
            color = (DungeonColorPalette)(WorldPlan.HashSeed(siteSeed, 0xD103u) % 3u);
        }

        DungeonWindowStyle windowStyle = WindowStyleOverrideForTest is >= 0 and <= 2
            ? (DungeonWindowStyle)WindowStyleOverrideForTest
            : (DungeonWindowStyle)(WorldPlan.HashSeed(siteSeed, 0xD104u) % 3u);

        // Vanilla DomeDungeonEntrance.cs:53: flag2 = unifiedRandom.Next(4) != 0 (75% have pillar trees).
        bool domeTrees = DomePillarTreesOverrideForTest >= 0
            ? DomePillarTreesOverrideForTest != 0
            : (WorldPlan.HashSeed(siteSeed, 0xD105u) % 4u) != 0u;
        int lanternVariant = (int)(WorldPlan.HashSeed(siteSeed, 0xD106u) % 6u);

        return new DungeonEntranceSpec(
            cx, cz, topY, surfaceY, siteSeed, porchDir, drunk,
            style, color, windowStyle, domeTrees, lanternVariant);
    }

    /// <summary>Tight bounding volume covering the entire Dungeon entrance + subterranean catacomb wings.</summary>
    public static (Vector3I Origin, Vector3I Size) GetPaintRegion(in DungeonEntranceSpec spec)
    {
        if (spec.IsDrunkBuried)
        {
            // Buried Drunk entrance fits cleanly inside the classic 33x83x33 volume.
            return (new Vector3I(spec.CenterX - 16, spec.TopY - 72, spec.CenterZ - 16),
                new Vector3I(33, 83, 33));
        }

        int minX, maxX, minZ, maxZ, maxY;
        switch (spec.Style)
        {
            case DungeonEntranceStyle.Tower:
                minX = spec.CenterX - 27;
                maxX = spec.CenterX + 27;
                minZ = spec.CenterZ - 18;
                maxZ = spec.CenterZ + 22;
                maxY = spec.TopY + 62;
                break;
            case DungeonEntranceStyle.Dome:
                minX = spec.CenterX - 31;
                maxX = spec.CenterX + 31;
                minZ = spec.CenterZ - 22;
                maxZ = spec.CenterZ + 22;
                maxY = spec.TopY + 32;
                break;
            default: // Legacy
                minX = spec.PorchDir < 0 ? spec.CenterX - 50 : spec.CenterX - 16;
                maxX = spec.PorchDir < 0 ? spec.CenterX + 16 : spec.CenterX + 50;
                minZ = spec.CenterZ - 16;
                maxZ = spec.CenterZ + 17;
                maxY = spec.TopY + 31;
                break;
        }
        int minY = spec.TopY - 72;
        return (new Vector3I(minX, minY, minZ),
            new Vector3I(maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1));
    }

    /// <summary>Vanilla Old Man standing voxel cell on the entrance porch or central lobby floor.</summary>
    public static Vector3I GetOldManSpawnVoxel(in DungeonEntranceSpec spec)
    {
        if (spec.IsDrunkBuried)
            return new Vector3I(spec.CenterX - WorldPlan.DungeonSide * 3, spec.TopY + 1, spec.CenterZ - 3);
        return spec.Style switch
        {
            DungeonEntranceStyle.Legacy => new Vector3I(spec.CenterX + spec.PorchDir * 25, spec.TopY + 1, spec.CenterZ),
            _ => new Vector3I(spec.CenterX, spec.TopY + 1, spec.CenterZ),
        };
    }

    /// <summary>Stamp the voxel masonry, terrain clearance, foundations, stairs, windows, and under-lobby.</summary>
    public static void StampEntrance(Span<ushort> data, Vector3I origin, Vector3I size, in DungeonEntranceSpec spec)
    {
        ushort brick = (ushort)Blocks.Model(spec.BrickId);
        if (brick == 0) brick = (ushort)Blocks.Model("BlueDungeonBrick");
        if (brick == 0) return;

        ushort s1 = ModelOrFallback(spec.BrickId, (int)BlockShape.Slope1, brick);
        ushort s2 = ModelOrFallback(spec.BrickId, (int)BlockShape.Slope2, brick);
        ushort s3 = ModelOrFallback(spec.BrickId, (int)BlockShape.Slope3, brick);
        ushort s4 = ModelOrFallback(spec.BrickId, (int)BlockShape.Slope4, brick);
        ushort half = ModelOrFallback(spec.BrickId, (int)BlockShape.Half, brick);

        ushort plat = (ushort)Blocks.Model(spec.PlatformId);
        if (plat == 0) plat = (ushort)Blocks.Model("BlueBrickPlatform");
        ushort shelf = (ushort)Blocks.Model("DungeonShelf");
        if (shelf == 0) shelf = plat;

        if (spec.IsDrunkBuried)
        {
            StampBuriedDrunkEntrance(data, origin, size, spec, brick);
            return;
        }

        switch (spec.Style)
        {
            case DungeonEntranceStyle.Tower:
                StampTowerEntrance(data, origin, size, spec, brick, s1, s2, s3, s4, plat, shelf);
                break;
            case DungeonEntranceStyle.Dome:
                StampDomeEntrance(data, origin, size, spec, brick, s1, s2, s3, s4, plat, shelf);
                break;
            default:
                StampLegacyEntrance(data, origin, size, spec, brick, s1, s2, s3, s4, half, plat, shelf);
                break;
        }
    }

    /// <summary>
    /// Collect all WallSystem panels (stained glass windows, mosaics, mullions, wrought-iron fences),
    /// interactive doors, campfires, lanterns, water candles, and torches for a Dungeon entrance.
    /// </summary>
    public static void CollectEntranceDetails(
        in DungeonEntranceSpec spec,
        List<DungeonEntranceWall> walls,
        List<DungeonEntranceProp> props,
        List<Vector3I> torches)
    {
        if (spec.IsDrunkBuried)
        {
            torches.Add(new Vector3I(spec.CenterX - 4, spec.TopY + 3, spec.CenterZ - 3));
            torches.Add(new Vector3I(spec.CenterX + 4, spec.TopY + 3, spec.CenterZ + 3));
            return;
        }

        switch (spec.Style)
        {
            case DungeonEntranceStyle.Tower:
                CollectTowerDetails(spec, walls, props, torches);
                break;
            case DungeonEntranceStyle.Dome:
                CollectDomeDetails(spec, walls, props, torches);
                break;
            default:
                CollectLegacyDetails(spec, walls, props, torches);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // 0. Buried Drunk-World Legacy Entrance (LegacyDungeonEntrance buried mode)
    // -------------------------------------------------------------------------

    private static void StampBuriedDrunkEntrance(Span<ushort> data, Vector3I origin, Vector3I size,
        in DungeonEntranceSpec spec, ushort brick)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY;
        // Preserve exact buried hall footprint (cx-5..cx+5, top..top+8, cz-5..cz+5) so the hollow
        // Drunk Dungeon Tree descends directly through the roof at top+8, zero bricks appear near
        // the surface, and FinishDrunkGen deterministic column scan remains invariant.
        FillBox(data, origin, size, cx - 5, cx + 5, top - 3, top, cz - 5, cz + 5, brick);
        BoxRing(data, origin, size, cx - 5, cx + 5, top + 1, top + 8, cz - 5, cz + 5, brick, roof: true, floor: false);
        FillBox(data, origin, size, cx - 4, cx + 4, top + 1, top + 7, cz - 4, cz + 4, 0);
        // Open descending floor pit into central shaft.
        FillBox(data, origin, size, cx - 1, cx + 1, top - 3, top, cz - 1, cz + 1, 0);
    }

    // -------------------------------------------------------------------------
    // 1. Legacy Dungeon Entrance (LegacyDungeonEntrance.cs — ~1.5x monumental scale)
    // -------------------------------------------------------------------------

    private static void StampLegacyEntrance(Span<ushort> data, Vector3I origin, Vector3I size,
        in DungeonEntranceSpec spec, ushort brick, ushort s1, ushort s2, ushort s3, ushort s4,
        ushort half, ushort plat, ushort shelf)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;
        int porchNearX = cx + dir * 14;
        int porchFarX = cx + dir * 38;
        int pMinX = Math.Min(porchNearX, porchFarX);
        int pMaxX = Math.Max(porchNearX, porchFarX);

        // 1. Organic hillside clearance above Keep & Colonnade Porch, re-grassing exposed cuts.
        int clearMinX = dir < 0 ? cx - 40 : cx - 14;
        int clearMaxX = dir < 0 ? cx + 14 : cx + 40;
        ClearTerrainAmphitheater(data, origin, size, clearMinX, clearMaxX, cz - 12, cz + 12, top + 1, top + 36, 7);

        // 2. Deep masonry foundation plinths (anchors Keep & Colonnade solidly into any hillside).
        FillFoundation(data, origin, size, cx, cz, top, cx - 13, cx + 13, cz - 11, cz + 11, brick);
        FillFoundation(data, origin, size, cx, cz, top, pMinX, pMaxX, cz - 8, cz + 8, brick);

        // Exterior stepped stone plinth trim around Keep base.
        FillBox(data, origin, size, cx - 14, cx - 14, top - 2, top + 1, cz - 11, cz + 11, brick);
        FillBox(data, origin, size, cx + 14, cx + 14, top - 2, top + 1, cz - 11, cz + 11, brick);
        FillBox(data, origin, size, cx - 13, cx + 13, top - 2, top + 1, cz - 12, cz - 12, brick);
        FillBox(data, origin, size, cx - 13, cx + 13, top - 2, top + 1, cz + 12, cz + 12, brick);
        FillBox(data, origin, size, cx - 14, cx - 14, top + 2, top + 2, cz - 11, cz + 11, s2);
        FillBox(data, origin, size, cx + 14, cx + 14, top + 2, top + 2, cz - 11, cz + 11, s1);

        // 3. Main Fortress Keep (27x22x23 outer, 21x19x19 vaulted hall, 3-thick lower / 2-thick upper walls).
        FillBox(data, origin, size, cx - 13, cx + 13, top + 1, top + 22, cz - 11, cz + 11, brick);
        FillBox(data, origin, size, cx - 10, cx + 10, top + 1, top + 19, cz - 9, cz + 9, 0);

        // Corbelled Keep cornice overhang along East/West walls (top + 20..22).
        FillBox(data, origin, size, cx - 14, cx - 14, top + 21, top + 22, cz - 11, cz + 11, brick);
        FillBox(data, origin, size, cx + 14, cx + 14, top + 21, top + 22, cz - 11, cz + 11, brick);
        FillBox(data, origin, size, cx - 14, cx - 14, top + 20, top + 20, cz - 11, cz + 11, s4);
        FillBox(data, origin, size, cx + 14, cx + 14, top + 20, top + 20, cz - 11, cz + 11, s3);

        // 4. Four Monumental 5x5 Raised Corner Watchtowers (LegacyDungeonEntrance.cs:96-143 in 3D).
        (int tx0, int tx1, int tz0, int tz1)[] turrets =
        [
            (cx - 14, cx - 10, cz - 12, cz - 8),
            (cx + 10, cx + 14, cz - 12, cz - 8),
            (cx - 14, cx - 10, cz + 8, cz + 12),
            (cx + 10, cx + 14, cz + 8, cz + 12),
        ];
        foreach (var (tx0, tx1, tz0, tz1) in turrets)
        {
            BoxRing(data, origin, size, tx0, tx1, top + 23, top + 28, tz0, tz1, brick, roof: true, floor: false);
            FillBox(data, origin, size, tx0 + 1, tx1 - 1, top + 23, top + 27, tz0 + 1, tz1 - 1, 0);
            // Tall narrow arrow-slits centered on every outer face.
            int mx = (tx0 + tx1) / 2, mz = (tz0 + tz1) / 2;
            FillBox(data, origin, size, tx0, tx0, top + 24, top + 26, mz, mz, 0);
            FillBox(data, origin, size, tx1, tx1, top + 24, top + 26, mz, mz, 0);
            FillBox(data, origin, size, mx, mx, top + 24, top + 26, tz0, tz0, 0);
            FillBox(data, origin, size, mx, mx, top + 24, top + 26, tz1, tz1, 0);
            // Turret crown battlements (top + 29..30).
            foreach (int bx in new[] { tx0, mx, tx1 })
            {
                SetIfInBounds(data, origin, size, bx, top + 29, tz0, brick);
                SetIfInBounds(data, origin, size, bx, top + 29, tz1, brick);
            }
            SetIfInBounds(data, origin, size, tx0, top + 29, mz, brick);
            SetIfInBounds(data, origin, size, tx1, top + 29, mz, brick);
            // Corner finials rising one block taller.
            SetIfInBounds(data, origin, size, tx0, top + 30, tz0, half);
            SetIfInBounds(data, origin, size, tx1, top + 30, tz0, half);
            SetIfInBounds(data, origin, size, tx0, top + 30, tz1, half);
            SetIfInBounds(data, origin, size, tx1, top + 30, tz1, half);
        }

        // 5. Keep Roof Crenellated Parapet (LegacyDungeonEntrance.cs:145-169).
        for (int x = cx - 9; x <= cx + 9; x++)
        {
            bool merlon = ((x - cx + 100) % 4) < 2;
            SetIfInBounds(data, origin, size, x, top + 23, cz - 11, brick);
            SetIfInBounds(data, origin, size, x, top + 23, cz + 11, brick);
            if (merlon)
            {
                FillBox(data, origin, size, x, x, top + 24, top + 25, cz - 11, cz - 11, brick);
                FillBox(data, origin, size, x, x, top + 24, top + 25, cz + 11, cz + 11, brick);
            }
        }
        for (int z = cz - 7; z <= cz + 7; z++)
        {
            bool merlon = ((z - cz + 100) % 4) < 2;
            SetIfInBounds(data, origin, size, cx - 13, top + 23, z, brick);
            SetIfInBounds(data, origin, size, cx + 13, top + 23, z, brick);
            if (merlon)
            {
                FillBox(data, origin, size, cx - 13, cx - 13, top + 24, top + 25, z, z, brick);
                FillBox(data, origin, size, cx + 13, cx + 13, top + 24, top + 25, z, z, brick);
            }
        }

        // 6. Keep Interior 2x2 Vaulted Columns, Flared Capitals & Transverse Ceiling Rib Arches.
        foreach (int px in new[] { cx - 7, cx + 6 })
            foreach (int pz in new[] { cz - 6, cz + 5 })
            {
                FillBox(data, origin, size, px, px + 1, top + 1, top + 19, pz, pz + 1, brick);
                // Flared capitals & stone plinth bases.
                FillBox(data, origin, size, px - 1, px - 1, top + 19, top + 19, pz, pz + 1, s4);
                FillBox(data, origin, size, px + 2, px + 2, top + 19, top + 19, pz, pz + 1, s3);
                FillBox(data, origin, size, px - 1, px - 1, top + 1, top + 1, pz, pz + 1, s2);
                FillBox(data, origin, size, px + 2, px + 2, top + 1, top + 1, pz, pz + 1, s1);
            }
        // Soaring transverse ceiling ribs & upper balcony platforms inside the Keep.
        FillBox(data, origin, size, cx - 10, cx + 10, top + 19, top + 19, cz - 6, cz - 5, brick);
        FillBox(data, origin, size, cx - 10, cx + 10, top + 19, top + 19, cz + 5, cz + 6, brick);
        if (plat != 0)
        {
            FillBox(data, origin, size, cx - 10, cx - 8, top + 7, top + 7, cz - 4, cz + 4, plat);
            FillBox(data, origin, size, cx + 8, cx + 10, top + 7, top + 7, cz - 4, cz + 4, plat);
            FillBox(data, origin, size, cx - 10, cx - 8, top + 13, top + 13, cz - 4, cz + 4, shelf);
            FillBox(data, origin, size, cx + 8, cx + 10, top + 13, top + 13, cz - 4, cz + 4, shelf);
        }

        // 7. Tall Cruciform Stained-Glass Clerestory Gothic Windows (5 wide x 10 tall!).
        foreach (int wx in new[] { cx - 5, cx + 5 })
        {
            CarveLancetWindowZ(data, origin, size, wx, top + 7, 5, 10, cz - 11, cz - 10, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, wx, top + 7, 5, 10, cz + 10, cz + 11, s3, s4, shelf);
        }
        // Grand cathedral window on the back (ocean-facing) wall (5 wide x 11 tall).
        int backOuterX = cx - dir * 13;
        int backInnerX = cx - dir * 11;
        CarveLancetWindowX(data, origin, size, Math.Min(backOuterX, backInnerX), Math.Max(backOuterX, backInnerX),
            top + 6, 5, 11, cz, brick, shelf);

        // 8. South Keep Side Portal (2-wide x 3-tall doorway for interactive DungeonDoor + stone landing).
        FillBox(data, origin, size, cx, cx + 1, top + 1, top + 3, cz + 10, cz + 12, 0);
        FillFoundation(data, origin, size, cx, cz, top, cx - 2, cx + 3, cz + 12, cz + 15, brick);
        FillBox(data, origin, size, cx - 2, cx + 3, top + 1, top + 6, cz + 12, cz + 15, 0);

        // 9. Grand Extended Open Colonnade / Porch Wing (25 long x 12 tall x 17 deep!).
        // Thick porch roof slab & cornice overhang (top + 10 .. top + 12).
        FillBox(data, origin, size, pMinX, pMaxX, top + 10, top + 12, cz - 8, cz + 8, brick);
        // Clear sweeping 9-block-tall open colonnade gallery!
        FillBox(data, origin, size, pMinX, pMaxX, top + 1, top + 9, cz - 8, cz + 8, 0);

        // Periodic monumental 2x2 masonry columns along North (cz - 8..-7) & South (cz + 7..8) sides!
        int[] pillarOffsets = [16, 22, 28, 34];
        foreach (int off in pillarOffsets)
        {
            int pxA = cx + dir * off;
            int pxB = cx + dir * (off + 1);
            int lx0 = Math.Min(pxA, pxB), lx1 = Math.Max(pxA, pxB);
            FillBox(data, origin, size, lx0, lx1, top + 1, top + 9, cz - 8, cz - 7, brick);
            FillBox(data, origin, size, lx0, lx1, top + 1, top + 9, cz + 7, cz + 8, brick);
            // Wide Gothic arch spandrels bridging columns beneath the porch eaves.
            FillBox(data, origin, size, lx0 - 1, lx0 - 1, top + 9, top + 9, cz - 8, cz - 7, brick);
            FillBox(data, origin, size, lx1 + 1, lx1 + 1, top + 9, top + 9, cz - 8, cz - 7, brick);
            FillBox(data, origin, size, lx0 - 1, lx0 - 1, top + 8, top + 8, cz - 8, cz - 7, s4);
            FillBox(data, origin, size, lx1 + 1, lx1 + 1, top + 8, top + 8, cz - 8, cz - 7, s3);

            FillBox(data, origin, size, lx0 - 1, lx0 - 1, top + 9, top + 9, cz + 7, cz + 8, brick);
            FillBox(data, origin, size, lx1 + 1, lx1 + 1, top + 9, top + 9, cz + 7, cz + 8, brick);
            FillBox(data, origin, size, lx0 - 1, lx0 - 1, top + 8, top + 8, cz + 7, cz + 8, s4);
            FillBox(data, origin, size, lx1 + 1, lx1 + 1, top + 8, top + 8, cz + 7, cz + 8, s3);
        }

        // Monumental Front Portico Facade at cx + dir * 37..38 with 7-wide x 8-tall arched gateway!
        int portX0 = Math.Min(cx + dir * 37, cx + dir * 38);
        int portX1 = Math.Max(cx + dir * 37, cx + dir * 38);
        FillBox(data, origin, size, portX0, portX1, top + 1, top + 9, cz - 8, cz + 8, brick);
        FillBox(data, origin, size, portX0, portX1, top + 1, top + 8, cz - 3, cz + 3, 0);
        // Stepped Gothic arch crown on front portico opening.
        FillBox(data, origin, size, portX0, portX1, top + 7, top + 8, cz - 3, cz - 3, brick);
        FillBox(data, origin, size, portX0, portX1, top + 7, top + 8, cz + 3, cz + 3, brick);
        FillBox(data, origin, size, portX0, portX1, top + 8, top + 8, cz - 2, cz - 2, brick);
        FillBox(data, origin, size, portX0, portX1, top + 8, top + 8, cz + 2, cz + 2, brick);

        // Outer Porch Corner Watchtowers (4x4, rising to top + 17; LegacyDungeonEntrance.cs:342-383).
        int ptX0 = Math.Min(cx + dir * 35, cx + dir * 38);
        int ptX1 = Math.Max(cx + dir * 35, cx + dir * 38);
        foreach (int ptZ0 in new[] { cz - 8, cz + 5 })
        {
            BoxRing(data, origin, size, ptX0, ptX1, top + 13, top + 16, ptZ0, ptZ0 + 3, brick, roof: true, floor: false);
            FillBox(data, origin, size, ptX0 + 1, ptX1 - 1, top + 13, top + 15, ptZ0 + 1, ptZ0 + 2, 0);
            SetIfInBounds(data, origin, size, ptX0, top + 17, ptZ0, brick);
            SetIfInBounds(data, origin, size, ptX1, top + 17, ptZ0, brick);
            SetIfInBounds(data, origin, size, ptX0, top + 17, ptZ0 + 3, brick);
            SetIfInBounds(data, origin, size, ptX1, top + 17, ptZ0 + 3, brick);
            SetIfInBounds(data, origin, size, ptX0 + 1, top + 17, ptZ0, half);
            SetIfInBounds(data, origin, size, ptX0 + 2, top + 17, ptZ0, half);
            SetIfInBounds(data, origin, size, ptX0 + 1, top + 17, ptZ0 + 3, half);
            SetIfInBounds(data, origin, size, ptX0 + 2, top + 17, ptZ0 + 3, half);
        }

        // Porch Roof Battlements (LegacyDungeonEntrance.cs:388-412).
        for (int x = pMinX; x <= pMaxX; x++)
        {
            if (x >= ptX0 && x <= ptX1) continue;
            bool merlon = ((x - cx + 100) % 4) < 2;
            SetIfInBounds(data, origin, size, x, top + 13, cz - 8, brick);
            SetIfInBounds(data, origin, size, x, top + 13, cz + 8, brick);
            if (merlon)
            {
                FillBox(data, origin, size, x, x, top + 14, top + 15, cz - 8, cz - 8, brick);
                FillBox(data, origin, size, x, x, top + 14, top + 15, cz + 8, cz + 8, brick);
            }
        }
        for (int z = cz - 4; z <= cz + 4; z++)
        {
            bool merlon = ((z - cz + 100) % 3) < 2;
            SetIfInBounds(data, origin, size, porchFarX, top + 13, z, brick);
            if (merlon) FillBox(data, origin, size, porchFarX, porchFarX, top + 14, top + 15, z, z, brick);
        }

        // 10. Keep-to-Porch Grand Vaulted Archway (5-wide x 7-tall; LegacyDungeonEntrance.cs:514-543).
        int gateX0 = Math.Min(cx + dir * 11, cx + dir * 13);
        int gateX1 = Math.Max(cx + dir * 11, cx + dir * 13);
        FillBox(data, origin, size, gateX0, gateX1, top + 1, top + 7, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, gateX0, gateX1, top + 7, top + 7, cz - 2, cz - 2, brick);
        FillBox(data, origin, size, gateX0, gateX1, top + 7, top + 7, cz + 2, cz + 2, brick);

        // 11. Sweeping 9-Wide Exterior Dungeon Stairs (DungeonUtils.GenerateDungeonStairs).
        StampExteriorStairsX(data, origin, size, cx, cz, top, porchFarX + dir, dir, 9, 4, brick, s1, s2);

        // 12. Open central descending stairwell inside the Keep floor.
        FillBox(data, origin, size, cx - 1, cx + 1, top - 3, top, cz - 1, cz + 1, 0);
        if (plat != 0)
            FillBox(data, origin, size, cx - 1, cx + 1, top, top, cz + 1, cz + 1, plat);
    }

    private static void CollectLegacyDetails(in DungeonEntranceSpec spec,
        List<DungeonEntranceWall> walls, List<DungeonEntranceProp> props, List<Vector3I> torches)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;
        string glass = spec.WindowGlassWallId;
        string edge = spec.WindowEdgeWallId;

        // Keep tall 5x10 cruciform stained-glass clerestory windows (North, South, Back walls).
        foreach (int wx in new[] { cx - 5, cx + 5 })
        {
            EmitBasicLancetWindowZ(walls, wx, top + 7, 5, 10, cz - 11, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, wx, top + 7, 5, 10, cz + 10, Vector3I.Back, glass, edge);
        }
        int backWallCellX = dir < 0 ? cx + 12 : cx - 13;
        EmitBasicLancetWindowX(walls, backWallCellX, Vector3I.Right, top + 6, 5, 11, cz, glass, edge);

        // Interactive Dungeon Door in South Keep portal.
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 1, cz + 11), spec.DoorId, IsDoor: true));

        // Hanging Dungeon Lanterns suspended high along the 9-tall Colonnade & inside the 19-tall Keep.
        string lantern = spec.LanternId;
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 19, top + 9, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 25, top + 9, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 31, top + 9, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 4, top + 18, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 4, top + 18, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 18, cz - 4), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 18, cz + 4), lantern, IsDoor: false));

        // Iconic Water Candles flanking the grand colonnade & Keep archway.
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 15, top + 1, cz - 5), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 15, top + 1, cz + 5), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 35, top + 1, cz - 5), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + dir * 35, top + 1, cz + 5), "WaterCandle", IsDoor: false));

        // Warm torches framing the front portico, Keep archway, and high window backlights.
        torches.Add(new Vector3I(cx + dir * 39, top + 4, cz - 4));
        torches.Add(new Vector3I(cx + dir * 39, top + 4, cz + 4));
        torches.Add(new Vector3I(cx + dir * 10, top + 5, cz - 3));
        torches.Add(new Vector3I(cx + dir * 10, top + 5, cz + 3));
        torches.Add(new Vector3I(cx - 2, top + 11, cz - 9));
        torches.Add(new Vector3I(cx + 2, top + 11, cz - 9));
        torches.Add(new Vector3I(cx - 2, top + 11, cz + 9));
        torches.Add(new Vector3I(cx + 2, top + 11, cz + 9));
    }

    // -------------------------------------------------------------------------
    // 2. Tower Dungeon Entrance (TowerDungeonEntrance.cs — ~1.5x soaring cathedral)
    // -------------------------------------------------------------------------

    private static void StampTowerEntrance(Span<ushort> data, Vector3I origin, Vector3I size,
        in DungeonEntranceSpec spec, ushort brick, ushort s1, ushort s2, ushort s3, ushort s4,
        ushort plat, ushort shelf)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;

        // 1. Clear hillside envelope tightly around the 3-tier Gothic Tower & re-grass sloped edges.
        ClearTerrainAmphitheater(data, origin, size, cx - 20, cx + 20, cz - 14, cz + 15, top + 1, top + 64, 7);

        // 2. Deep masonry foundation beneath Tier 1 footprint (31x25).
        FillFoundation(data, origin, size, cx, cz, top, cx - 15, cx + 15, cz - 12, cz + 12, brick);

        // 3. Three Monumental Receding Gothic Stories (TowerDungeonEntrance.cs:76-94, 223-273).
        // Tier 1: outer 31x19x25 (inner 25x17x19), roof deck at top+18..top+19.
        FillBox(data, origin, size, cx - 15, cx + 15, top + 1, top + 19, cz - 12, cz + 12, brick);
        FillBox(data, origin, size, cx - 12, cx + 12, top + 1, top + 17, cz - 9, cz + 9, 0);

        // Tier 2: outer 25x15x19 (inner 21x13x15), y = top+18..top+33, open soaring atrium inside!
        FillBox(data, origin, size, cx - 12, cx + 12, top + 18, top + 33, cz - 9, cz + 9, brick);
        FillBox(data, origin, size, cx - 10, cx + 10, top + 18, top + 31, cz - 7, cz + 7, 0);

        // Tier 3: outer 21x26x15 (inner 17x24x11), y = top+32..top+57, roof crown at top+56..top+57!
        FillBox(data, origin, size, cx - 10, cx + 10, top + 32, top + 57, cz - 7, cz + 7, brick);
        FillBox(data, origin, size, cx - 8, cx + 8, top + 32, top + 55, cz - 5, cz + 5, 0);

        // Sweeping ceiling corner wedges inside Tier 3 crown (TowerDungeonEntrance.cs:339-340).
        StampBottomWedgeX(data, origin, size, cx - 8, top + 55, cz - 5, cz + 5, 4, leftSlope: false, brick, s3, s4);
        StampBottomWedgeX(data, origin, size, cx + 8, top + 55, cz - 5, cz + 5, 4, leftSlope: true, brick, s3, s4);

        // 4. Six Monumental Corbelled Outer Brazier Turrets across all 3 tiers (TowerDungeonEntrance.cs:294-312 & 479-505).
        (int ox, int corniceY)[] turretTiers =
        [
            (16, top + 18),
            (13, top + 32),
            (11, top + 54),
        ];
        foreach (var (ox, corniceY) in turretTiers)
        {
            foreach (int side in new[] { -1, 1 })
            {
                int px = cx + side * (ox + 2);
                // Deep 4-step sloped corbel bracket supporting the turret overhang.
                StampBottomWedgeX(data, origin, size, cx + side * ox, corniceY, cz - 2, cz + 2, 4,
                    leftSlope: side < 0, brick, s3, s4);
                // Stepped 5x5 base plinth -> 3x3 turret crown (brazier Campfire sits at corniceY + 6).
                FillBox(data, origin, size, px - 2, px + 2, corniceY, corniceY + 2, cz - 2, cz + 2, brick);
                FillBox(data, origin, size, px - 1, px + 1, corniceY + 3, corniceY + 5, cz - 1, cz + 1, brick);
            }
        }

        // 5. Tiered Balcony Battlement Merlons (Wrought Iron Fences span cleanly between merlons).
        // Tier 1 balcony merlons at top+20..top+22.
        foreach (int bx in new[] { cx - 15, cx - 10, cx - 5, cx, cx + 5, cx + 10, cx + 15 })
        {
            FillBox(data, origin, size, bx, bx, top + 20, top + 21, cz - 12, cz - 12, brick);
            FillBox(data, origin, size, bx, bx, top + 20, top + 21, cz + 12, cz + 12, brick);
        }
        // Tier 2 balcony merlons at top+34..top+35.
        foreach (int bx in new[] { cx - 12, cx - 8, cx - 4, cx + 4, cx + 8, cx + 12 })
        {
            FillBox(data, origin, size, bx, bx, top + 34, top + 35, cz - 9, cz - 9, brick);
            FillBox(data, origin, size, bx, bx, top + 34, top + 35, cz + 9, cz + 9, brick);
        }
        // Tier 3 roof crown battlements at top+58..top+60.
        foreach (int bx in new[] { cx - 10, cx - 6, cx - 2, cx + 2, cx + 6, cx + 10 })
        {
            FillBox(data, origin, size, bx, bx, top + 58, top + 59, cz - 7, cz - 7, brick);
            FillBox(data, origin, size, bx, bx, top + 58, top + 59, cz + 7, cz + 7, brick);
        }
        foreach (int bz in new[] { cz - 4, cz, cz + 4 })
        {
            FillBox(data, origin, size, cx - 10, cx - 10, top + 58, top + 59, bz, bz, brick);
            FillBox(data, origin, size, cx + 10, cx + 10, top + 58, top + 59, bz, bz, brick);
        }

        // 6. Interior 2x2 Cathedral Columns & Multi-Level Platform Galleries.
        foreach (int px in new[] { cx - 8, cx + 7 })
            foreach (int pz in new[] { cz - 6, cz + 5 })
            {
                FillBox(data, origin, size, px, px + 1, top + 1, top + 17, pz, pz + 1, brick);
                FillBox(data, origin, size, px - 1, px - 1, top + 17, top + 17, pz, pz + 1, s4);
                FillBox(data, origin, size, px + 2, px + 2, top + 17, top + 17, pz, pz + 1, s3);
                FillBox(data, origin, size, px - 1, px - 1, top + 1, top + 1, pz, pz + 1, s2);
                FillBox(data, origin, size, px + 2, px + 2, top + 1, top + 1, pz, pz + 1, s1);
            }
        if (plat != 0)
        {
            FillBox(data, origin, size, cx - 12, cx - 10, top + 6, top + 6, cz - 7, cz + 7, plat);
            FillBox(data, origin, size, cx + 10, cx + 12, top + 6, top + 6, cz - 7, cz + 7, plat);
            FillBox(data, origin, size, cx - 12, cx - 10, top + 12, top + 12, cz - 7, cz + 7, plat);
            FillBox(data, origin, size, cx + 10, cx + 12, top + 12, top + 12, cz - 7, cz + 7, plat);
            FillBox(data, origin, size, cx - 10, cx - 8, top + 20, top + 20, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx + 8, cx + 10, top + 20, top + 20, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx - 10, cx - 8, top + 26, top + 26, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx + 8, cx + 10, top + 26, top + 26, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx - 8, cx - 6, top + 34, top + 34, cz - 4, cz + 4, plat);
            FillBox(data, origin, size, cx + 6, cx + 8, top + 34, top + 34, cz - 4, cz + 4, plat);
            FillBox(data, origin, size, cx - 8, cx - 6, top + 41, top + 41, cz - 4, cz + 4, shelf);
            FillBox(data, origin, size, cx + 6, cx + 8, top + 41, top + 41, cz - 4, cz + 4, shelf);
        }

        // 7. Soaring Gothic Stained-Glass & Full-Scale Mosaic Windows across all 3 stories!
        // Tier 1: twin tall 5x11 cruciform arched lancet windows on North & South facades.
        foreach (int wx in new[] { cx - 7, cx + 7 })
        {
            CarveLancetWindowZ(data, origin, size, wx, top + 4, 5, 11, cz - 12, cz - 10, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, wx, top + 4, 5, 11, cz + 10, cz + 12, s3, s4, shelf);
        }
        // Tier 2: triple stepped Gothic lancets on North & South facades (center 5x10, sides 3x8).
        CarveLancetWindowZ(data, origin, size, cx - 6, top + 21, 3, 8, cz - 9, cz - 8, s3, s4, shelf);
        CarveLancetWindowZ(data, origin, size, cx, top + 21, 5, 10, cz - 9, cz - 8, s3, s4, shelf);
        CarveLancetWindowZ(data, origin, size, cx + 6, top + 21, 3, 8, cz - 9, cz - 8, s3, s4, shelf);
        CarveLancetWindowZ(data, origin, size, cx - 6, top + 21, 3, 8, cz + 8, cz + 9, s3, s4, shelf);
        CarveLancetWindowZ(data, origin, size, cx, top + 21, 5, 10, cz + 8, cz + 9, s3, s4, shelf);
        CarveLancetWindowZ(data, origin, size, cx + 6, top + 21, 3, 8, cz + 8, cz + 9, s3, s4, shelf);

        // Tier 3: grand cathedral windows or FULL-SCALE 15x18 Skeletron / 15x17 Moon Lord Mosaic (starts at top + 36, above Tier 2 railing)!
        if (spec.WindowStyle == DungeonWindowStyle.RegularWindows)
        {
            CarveLancetWindowZ(data, origin, size, cx - 5, top + 36, 3, 15, cz - 7, cz - 6, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx, top + 36, 5, 18, cz - 7, cz - 6, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx + 5, top + 36, 3, 15, cz - 7, cz - 6, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx - 5, top + 36, 3, 15, cz + 6, cz + 7, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx, top + 36, 5, 18, cz + 6, cz + 7, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx + 5, top + 36, 3, 15, cz + 6, cz + 7, s3, s4, shelf);
        }
        else
        {
            CarveMosaicApertureZ(data, origin, size, cx, top + 36, 15, 18, cz - 7, cz - 6, s3, s4);
            CarveMosaicApertureZ(data, origin, size, cx, top + 36, 15, 18, cz + 6, cz + 7, s3, s4);
        }

        // 8. Grand Symmetrical Arched Entrances (5-wide x 7-tall) + Interactive South Doorway + Sweeping Stairs!
        FillBox(data, origin, size, cx - 15, cx - 13, top + 1, top + 7, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx - 15, cx - 13, top + 7, top + 7, cz - 2, cz - 2, brick);
        FillBox(data, origin, size, cx - 15, cx - 13, top + 7, top + 7, cz + 2, cz + 2, brick);
        FillBox(data, origin, size, cx + 13, cx + 15, top + 1, top + 7, cz - 2, cz + 2, 0);
        FillBox(data, origin, size, cx + 13, cx + 15, top + 7, top + 7, cz - 2, cz - 2, brick);
        FillBox(data, origin, size, cx + 13, cx + 15, top + 7, top + 7, cz + 2, cz + 2, brick);

        // South doorway (2-wide x 3-tall for interactive DungeonDoor inside a recessed 4-wide Gothic portal frame).
        FillBox(data, origin, size, cx, cx + 1, top + 1, top + 3, cz + 10, cz + 12, 0);
        FillBox(data, origin, size, cx - 1, cx + 2, top + 1, top + 5, cz + 12, cz + 12, 0);
        SetIfInBounds(data, origin, size, cx - 1, top + 5, cz + 12, s3);
        SetIfInBounds(data, origin, size, cx + 2, top + 5, cz + 12, s4);

        // Sweeping Exterior Staircases descending from inland & South approaches.
        StampExteriorStairsX(data, origin, size, cx, cz, top, cx + dir * 16, dir, 9, 3, brick, s1, s2);
        StampExteriorStairsZ(data, origin, size, cx, cz, top, cz + 13, 1, 8, 3, brick);

        // 9. Recessed Under-Lobby beneath the main floor (TowerDungeonEntrance.cs:109-219).
        StampRecessedUnderLobby(data, origin, size, cx, cz, top, brick, plat);
    }

    private static void CollectTowerDetails(in DungeonEntranceSpec spec,
        List<DungeonEntranceWall> walls, List<DungeonEntranceProp> props, List<Vector3I> torches)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;
        string glass = spec.WindowGlassWallId;
        string edge = spec.WindowEdgeWallId;

        // Tier 1 twin 5x11 cruciform stained-glass lancets (North & South).
        foreach (int wx in new[] { cx - 7, cx + 7 })
        {
            EmitBasicLancetWindowZ(walls, wx, top + 4, 5, 11, cz - 11, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, wx, top + 4, 5, 11, cz + 10, Vector3I.Back, glass, edge);
        }

        // Tier 2 triple Gothic lancet windows (North & South).
        EmitBasicLancetWindowZ(walls, cx - 6, top + 21, 3, 8, cz - 9, Vector3I.Back, glass, edge);
        EmitBasicLancetWindowZ(walls, cx, top + 21, 5, 10, cz - 9, Vector3I.Back, glass, edge);
        EmitBasicLancetWindowZ(walls, cx + 6, top + 21, 3, 8, cz - 9, Vector3I.Back, glass, edge);
        EmitBasicLancetWindowZ(walls, cx - 6, top + 21, 3, 8, cz + 8, Vector3I.Back, glass, edge);
        EmitBasicLancetWindowZ(walls, cx, top + 21, 5, 10, cz + 8, Vector3I.Back, glass, edge);
        EmitBasicLancetWindowZ(walls, cx + 6, top + 21, 3, 8, cz + 8, Vector3I.Back, glass, edge);

        // Tier 3 grand cathedral windows or FULL-SCALE 15x18 Skeletron / 15x17 Moon Lord Mosaic (top + 36)!
        if (spec.WindowStyle == DungeonWindowStyle.RegularWindows)
        {
            EmitBasicLancetWindowZ(walls, cx - 5, top + 36, 3, 15, cz - 7, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx, top + 36, 5, 18, cz - 7, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx + 5, top + 36, 3, 15, cz - 7, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx - 5, top + 36, 3, 15, cz + 6, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx, top + 36, 5, 18, cz + 6, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx + 5, top + 36, 3, 15, cz + 6, Vector3I.Back, glass, edge);
        }
        else if (spec.WindowStyle == DungeonWindowStyle.SkeletronMosaic)
        {
            EmitSkeletronMosaicZ(walls, cx, top + 36, cz - 7, Vector3I.Back, "ObsidianBrickWall");
            EmitSkeletronMosaicZ(walls, cx, top + 36, cz + 6, Vector3I.Back, "ObsidianBrickWall");
        }
        else
        {
            EmitMoonLordMosaicZ(walls, cx, top + 36, cz - 7, Vector3I.Back, "ObsidianBrickWall");
            EmitMoonLordMosaicZ(walls, cx, top + 36, cz + 6, Vector3I.Back, "ObsidianBrickWall");
        }

        // Wrought Iron Fence railings across all 3 balcony parapets (skipping solid stone merlons).
        EmitFenceLineX(walls, cx - 14, cx + 14, top + 20, cz - 12, Vector3I.Forward, cx - 10, cx - 5, cx, cx + 5, cx + 10);
        EmitFenceLineX(walls, cx - 14, cx + 14, top + 20, cz + 12, Vector3I.Back, cx - 10, cx - 5, cx, cx + 5, cx + 10);
        EmitFenceLineX(walls, cx - 11, cx + 11, top + 34, cz - 9, Vector3I.Forward, cx - 8, cx - 4, cx + 4, cx + 8);
        EmitFenceLineX(walls, cx - 11, cx + 11, top + 34, cz + 9, Vector3I.Back, cx - 8, cx - 4, cx + 4, cx + 8);
        EmitFenceLineX(walls, cx - 9, cx + 9, top + 58, cz - 7, Vector3I.Forward, cx - 6, cx - 2, cx + 2, cx + 6);
        EmitFenceLineX(walls, cx - 9, cx + 9, top + 58, cz + 7, Vector3I.Back, cx - 6, cx - 2, cx + 2, cx + 6);

        // Six Monumental Corbelled Outer Brazier Turrets: Campfires (Tile 215) + Wrought Iron Fence cages!
        (int ox, int corniceY)[] turretTiers =
        [
            (16, top + 18),
            (13, top + 32),
            (11, top + 54),
        ];
        foreach (var (ox, corniceY) in turretTiers)
        {
            foreach (int side in new[] { -1, 1 })
            {
                int px = cx + side * (ox + 2);
                int fireY = corniceY + 6;
                props.Add(new DungeonEntranceProp(new Vector3I(px, fireY, cz), "Campfire", IsDoor: false));
                EmitFenceLineX(walls, px - 1, px + 1, fireY, cz - 1, Vector3I.Forward);
                EmitFenceLineX(walls, px - 1, px + 1, fireY, cz + 1, Vector3I.Back);
                EmitFenceLineZ(walls, cz - 1, cz + 1, fireY, px - 1, Vector3I.Left);
                EmitFenceLineZ(walls, cz - 1, cz + 1, fireY, px + 1, Vector3I.Right);
            }
        }

        // Interactive Dungeon Door in South portal.
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 1, cz + 11), spec.DoorId, IsDoor: true));

        // Hanging Dungeon Lanterns & Water Candles inside the 55-tall cathedral atrium!
        string lantern = spec.LanternId;
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 5, top + 16, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 5, top + 16, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 54, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 4, top + 54, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 4, top + 54, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 6, top + 1, cz - 6), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 6, top + 1, cz + 6), "WaterCandle", IsDoor: false));

        // Portal torches, atrium stained-glass backlighting torches & under-lobby lighting.
        torches.Add(new Vector3I(cx + dir * 16, top + 4, cz - 3));
        torches.Add(new Vector3I(cx + dir * 16, top + 4, cz + 3));
        torches.Add(new Vector3I(cx - 2, top + 4, cz + 13));
        torches.Add(new Vector3I(cx + 3, top + 4, cz + 13));
        torches.Add(new Vector3I(cx - 10, top + 24, cz));
        torches.Add(new Vector3I(cx + 10, top + 24, cz));
        torches.Add(new Vector3I(cx - 8, top + 44, cz));
        torches.Add(new Vector3I(cx + 8, top + 44, cz));
        torches.Add(new Vector3I(cx - 4, top - 3, cz - 5));
        torches.Add(new Vector3I(cx + 4, top - 3, cz + 5));
    }

    // -------------------------------------------------------------------------
    // 3. Dome Dungeon Entrance (DomeDungeonEntrance.cs — ~1.5x monumental Pantheon)
    // -------------------------------------------------------------------------

    private static void StampDomeEntrance(Span<ushort> data, Vector3I origin, Vector3I size,
        in DungeonEntranceSpec spec, ushort brick, ushort s1, ushort s2, ushort s3, ushort s4,
        ushort plat, ushort shelf)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;

        // 1. Clear hillside envelope tightly around the sweeping Dome & re-grass tapered cuts.
        ClearTerrainAmphitheater(data, origin, size, cx - 22, cx + 22, cz - 20, cz + 20, top + 1, top + 44, 7);

        // 2. Deep circular masonry foundation beneath Dome base (39-block diameter!).
        const int outerR = 19;
        const int innerR = 15;
        const int outerH = 24;
        const int innerH = 20;
        int fx0 = Math.Max(cx - outerR, origin.X), fx1 = Math.Min(cx + outerR, origin.X + size.X - 1);
        int fz0 = Math.Max(cz - outerR, origin.Z), fz1 = Math.Min(cz + outerR, origin.Z + size.Z - 1);
        for (int wz = fz0; wz <= fz1; wz++)
            for (int wx = fx0; wx <= fx1; wx++)
            {
                int dx = wx - cx, dz = wz - cz;
                if (dx * dx + dz * dz > outerR * outerR + 6) continue;
                int minY = FoundationMinY(cx, cz, top, wx, wz);
                FillBox(data, origin, size, wx, wx, minY, top, wz, wz, brick);
            }

        // 3. Sweeping Vaulted Stone Cupola Dome + Overgrown Earth/Grass Berm Skirt (DomeDungeonEntrance.cs:251-278).
        string localBiome = BiomeDetector.GetGenerationBiome(cx, cz);
        ushort bermFill = localBiome == "Desert"
            ? (ushort)Blocks.Model("Sand")
            : (localBiome == "Snow" ? (ushort)Blocks.Model("Snow") : (ushort)Blocks.Model("Dirt"));
        ushort bermTop = localBiome == "Desert"
            ? (ushort)Blocks.Model("Sand")
            : (localBiome == "Snow" ? (ushort)Blocks.Model("Snow") : (ushort)Blocks.Model("Grass"));
        if (bermFill == 0) bermFill = (ushort)Blocks.Model("Dirt");
        if (bermTop == 0) bermTop = bermFill;

        int dx0 = Math.Max(cx - 22, origin.X), dx1 = Math.Min(cx + 22, origin.X + size.X - 1);
        int dz0 = Math.Max(cz - 22, origin.Z), dz1 = Math.Min(cz + 22, origin.Z + size.Z - 1);
        int dy0 = Math.Max(top + 1, origin.Y), dy1 = Math.Min(top + outerH + 1, origin.Y + size.Y - 1);
        for (int wz = dz0; wz <= dz1; wz++)
            for (int wx = dx0; wx <= dx1; wx++)
            {
                float nx = (wx - cx) / (float)outerR;
                float nz = (wz - cz) / (float)outerR;
                float r2Outer = nx * nx + nz * nz;
                float inx = (wx - cx) / (float)innerR;
                float inz = (wz - cz) / (float)innerR;
                float r2Inner = inx * inx + inz * inz;
                float bnx = (wx - cx) / 21.8f;
                float bnz = (wz - cz) / 21.8f;
                float r2Berm = bnx * bnx + bnz * bnz;
                if (r2Berm > 1.04f) continue;

                for (int wy = dy0; wy <= dy1; wy++)
                {
                    int dy = wy - top;
                    float nyOuter = dy / (float)outerH;
                    float nyInner = dy / (float)innerH;
                    float dOuter = r2Outer + nyOuter * nyOuter;
                    float dInner = r2Inner + nyInner * nyInner;

                    if (dInner <= 1.0f)
                    {
                        SetIfInBounds(data, origin, size, wx, wy, wz, 0);
                    }
                    else if (dOuter <= 1.0f)
                    {
                        // Smooth exterior dome slope ONLY at true outer X-step edges (never striped).
                        float nyAbove = (dy + 1) / (float)outerH;
                        bool exposedTop = r2Outer + nyAbove * nyAbove > 1.0f;
                        int stepDir = wx < cx ? -1 : 1;
                        float nxOut = (wx + stepDir - cx) / (float)outerR;
                        float nxIn = (wx - stepDir - cx) / (float)outerR;
                        bool exposedOut = nxOut * nxOut + nz * nz + nyOuter * nyOuter > 1.0f;
                        bool backedIn = nxIn * nxIn + nz * nz + nyAbove * nyAbove <= 1.0f;
                        ushort cellBlock = brick;
                        if (exposedTop && exposedOut && backedIn && Math.Abs(wx - cx) >= 7 && Math.Abs(wz - cz) <= 10)
                            cellBlock = wx < cx ? s2 : s1;
                        SetIfInBounds(data, origin, size, wx, wy, wz, cellBlock);
                    }
                    else if (dy <= 13)
                    {
                        // Sweeping overgrown hillside earth mound hugging the outer dome shoulder.
                        float nyBerm = dy / 15.5f;
                        if (r2Berm + nyBerm * nyBerm <= 1.0f)
                        {
                            float nyBermNext = (dy + 1) / 15.5f;
                            bool isSurface = dy == 13 || r2Berm + nyBermNext * nyBermNext > 1.0f;
                            SetIfInBounds(data, origin, size, wx, wy, wz, isSurface ? bermTop : bermFill);
                        }
                    }
                }
            }

        // 4. Six Monumental Well-Spaced Exterior Pantheon Columns + Ruined-Temple Trees (DomeDungeonEntrance.cs:367-395).
        ushort trunk = (ushort)Blocks.Model("Trunk");
        ushort leaves = (ushort)Blocks.Model("Leaves");
        (int ox, int oz, int topOffset, int halfW)[] pillars =
        [
            (-17, 7, 16, 2), (17, 7, 16, 2),
            (-13, -9, 22, 2), (13, -9, 22, 2),
            (-7, -4, 28, 1), (7, -4, 28, 1),
        ];
        foreach (var (ox, oz, topOffset, halfW) in pillars)
        {
            int px = cx + ox, pz = cz + oz, pTop = top + topOffset;
            int pMinY = FoundationMinY(cx, cz, top, px, pz);
            // Massive stone masonry pier rising cleanly out of the dome flanks.
            FillBox(data, origin, size, px - halfW, px + halfW, pMinY, pTop, pz - halfW, pz + halfW, brick);
            if (spec.DomeHasPillarTrees && trunk != 0 && leaves != 0)
            {
                // Lush mossy dirt/grass cap + tall weathered tree growing atop each stone column!
                FillBox(data, origin, size, px - halfW, px + halfW, pTop, pTop, pz - halfW, pz + halfW, bermTop);
                int treeH = 6 + (int)((WorldPlan.HashSeed(spec.SiteSeed, (uint)(px * 31 + pz * 17)) % 4u));
                FillBox(data, origin, size, px, px, pTop + 1, pTop + treeH, pz, pz, trunk);
                int crownY = pTop + treeH + 1;
                for (int lz = pz - 3; lz <= pz + 3; lz++)
                    for (int lx = px - 3; lx <= px + 3; lx++)
                        for (int ly = crownY - 1; ly <= crownY + 3; ly++)
                        {
                            int ldx = lx - px, ldz = lz - pz, ldy = ly - crownY;
                            if (ldx * ldx + ldz * ldz + ldy * ldy * 2 <= 10)
                                SetIfAirInBounds(data, origin, size, lx, ly, lz, leaves);
                        }
            }
        }

        // 5. Interior 2x2 Cathedral Columns & Multi-Level Suspended Reading Balconies (DomeDungeonEntrance.cs:337-365).
        foreach (int px in new[] { cx - 8, cx + 7 })
        {
            FillBox(data, origin, size, px, px + 1, top + 1, top + 17, cz - 1, cz, brick);
            FillBox(data, origin, size, px - 1, px - 1, top + 1, top + 1, cz - 1, cz, s2);
            FillBox(data, origin, size, px + 2, px + 2, top + 1, top + 1, cz - 1, cz, s1);
            FillBox(data, origin, size, px - 1, px - 1, top + 17, top + 17, cz - 1, cz, s4);
            FillBox(data, origin, size, px + 2, px + 2, top + 17, top + 17, cz - 1, cz, s3);
        }
        if (plat != 0)
        {
            FillBox(data, origin, size, cx - 13, cx - 10, top + 6, top + 6, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx + 10, cx + 13, top + 6, top + 6, cz - 5, cz + 5, plat);
            FillBox(data, origin, size, cx - 11, cx - 8, top + 12, top + 12, cz - 4, cz + 4, shelf);
            FillBox(data, origin, size, cx + 8, cx + 11, top + 12, top + 12, cz - 4, cz + 4, shelf);
        }

        // 6. Grand North Cathedral Apse Gable (19 wide x 22 tall) with Full-Scale Mosaic or Triple Lancets!
        FillFoundation(data, origin, size, cx, cz, top, cx - 9, cx + 9, cz - 18, cz - 10, brick);
        FillBox(data, origin, size, cx - 9, cx + 9, top + 1, top + 21, cz - 18, cz - 10, brick);
        // Carve sweeping vaulted interior apse hall (cz - 15 .. cz - 8) while keeping solid side walls
        // at cx +/- 9 all the way into the Dome shell so zero sky slivers appear along the transept!
        FillBox(data, origin, size, cx - 8, cx + 8, top + 1, top + 20, cz - 15, cz - 8, 0);
        // Pitched Gothic gable pediment crowning the North apse.
        for (int g = 0; g <= 6; g++)
        {
            int half = 9 - g;
            FillBox(data, origin, size, cx - half, cx + half, top + 22 + g, top + 22 + g, cz - 18, cz - 11, brick);
            if (half > 0)
            {
                FillBox(data, origin, size, cx - half - 1, cx - half - 1, top + 22 + g, top + 22 + g, cz - 18, cz - 11, s2);
                FillBox(data, origin, size, cx + half + 1, cx + half + 1, top + 22 + g, top + 22 + g, cz - 18, cz - 11, s1);
            }
        }
        if (spec.WindowStyle == DungeonWindowStyle.RegularWindows)
        {
            CarveLancetWindowZ(data, origin, size, cx - 5, top + 3, 3, 12, cz - 18, cz - 16, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx, top + 3, 5, 16, cz - 18, cz - 16, s3, s4, shelf);
            CarveLancetWindowZ(data, origin, size, cx + 5, top + 3, 3, 12, cz - 18, cz - 16, s3, s4, shelf);
        }
        else
        {
            CarveMosaicApertureZ(data, origin, size, cx, top + 2, 15, 18, cz - 18, cz - 16, s3, s4);
        }

        // 7. Grand Arched Entrance Portals, Interactive South Doorway & Sweeping Stairs!
        // Inland portico frame projecting proudly through dome wall + earthen berm (7-wide x 7-tall arch!).
        int portInX = cx + dir * 14;
        int portOutX = cx + dir * 22;
        int px0 = Math.Min(portInX, portOutX), px1 = Math.Max(portInX, portOutX);
        FillBox(data, origin, size, px0, px1, top, top + 9, cz - 5, cz + 5, brick);
        FillFoundation(data, origin, size, cx, cz, top, px0, px1, cz - 5, cz + 5, brick);
        FillBox(data, origin, size, px0, px1, top + 1, top + 7, cz - 3, cz + 3, 0);
        FillBox(data, origin, size, portOutX, portOutX, top + 6, top + 7, cz - 3, cz - 3, brick);
        FillBox(data, origin, size, portOutX, portOutX, top + 6, top + 7, cz + 3, cz + 3, brick);
        FillBox(data, origin, size, portOutX, portOutX, top + 7, top + 7, cz - 2, cz - 2, brick);
        FillBox(data, origin, size, portOutX, portOutX, top + 7, top + 7, cz + 2, cz + 2, brick);
        // Sweeping exterior staircase from inland portico.
        StampExteriorStairsX(data, origin, size, cx, cz, top, portOutX + dir, dir, 9, 3, brick, s1, s2);

        // South arched doorway portal fitted with interactive DungeonDoor.
        FillBox(data, origin, size, cx - 3, cx + 4, top, top + 6, cz + 14, cz + 20, brick);
        FillFoundation(data, origin, size, cx, cz, top, cx - 3, cx + 4, cz + 14, cz + 20, brick);
        FillBox(data, origin, size, cx, cx + 1, top + 1, top + 3, cz + 14, cz + 21, 0);
        FillBox(data, origin, size, cx - 1, cx + 2, top + 1, top + 5, cz + 18, cz + 21, 0);

        // 8. Recessed Under-Lobby & Central Catacomb Descent (DomeDungeonEntrance.cs:112-218).
        StampRecessedUnderLobby(data, origin, size, cx, cz, top, brick, plat);
    }

    private static void CollectDomeDetails(in DungeonEntranceSpec spec,
        List<DungeonEntranceWall> walls, List<DungeonEntranceProp> props, List<Vector3I> torches)
    {
        int cx = spec.CenterX, cz = spec.CenterZ, top = spec.TopY, dir = spec.PorchDir;
        string glass = spec.WindowGlassWallId;
        string edge = spec.WindowEdgeWallId;

        // North Cathedral Apse Stained-Glass / Full-Scale Mosaic Window.
        if (spec.WindowStyle == DungeonWindowStyle.RegularWindows)
        {
            EmitBasicLancetWindowZ(walls, cx - 5, top + 3, 3, 12, cz - 17, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx, top + 3, 5, 16, cz - 17, Vector3I.Back, glass, edge);
            EmitBasicLancetWindowZ(walls, cx + 5, top + 3, 3, 12, cz - 17, Vector3I.Back, glass, edge);
        }
        else if (spec.WindowStyle == DungeonWindowStyle.SkeletronMosaic)
        {
            EmitSkeletronMosaicZ(walls, cx, top + 2, cz - 17, Vector3I.Back, "ObsidianBrickWall");
        }
        else
        {
            EmitMoonLordMosaicZ(walls, cx, top + 2, cz - 17, Vector3I.Back, "ObsidianBrickWall");
        }

        // Interactive Dungeon Door in South portal.
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 1, cz + 17), spec.DoorId, IsDoor: true));

        // Hanging Dungeon Lanterns & Water Candles inside the 20-tall vaulted Dome cathedral & apse.
        string lantern = spec.LanternId;
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 19, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 5, top + 17, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 5, top + 17, cz), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx, top + 19, cz - 12), lantern, IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 9, top + 13, cz - 2), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 9, top + 13, cz - 2), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx - 5, top + 1, cz - 9), "WaterCandle", IsDoor: false));
        props.Add(new DungeonEntranceProp(new Vector3I(cx + 5, top + 1, cz - 9), "WaterCandle", IsDoor: false));

        // Portal, apse backlight & under-lobby torches.
        torches.Add(new Vector3I(cx + dir * 23, top + 4, cz - 4));
        torches.Add(new Vector3I(cx + dir * 23, top + 4, cz + 4));
        torches.Add(new Vector3I(cx - 1, top + 4, cz + 20));
        torches.Add(new Vector3I(cx + 2, top + 4, cz + 20));
        torches.Add(new Vector3I(cx - 8, top + 10, cz - 14));
        torches.Add(new Vector3I(cx + 8, top + 10, cz - 14));
        torches.Add(new Vector3I(cx - 4, top - 3, cz - 5));
        torches.Add(new Vector3I(cx + 4, top - 3, cz + 5));
    }

    // -------------------------------------------------------------------------
    // Shared Architectural Helpers (Foundations, Stairs, Under-Lobby, Windows, Mosaics)
    // -------------------------------------------------------------------------

    private static void StampRecessedUnderLobby(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top, ushort brick, ushort plat)
    {
        // Under-lobby shell (top - 6 floor .. top - 1 ceiling, staying above Blue vault roof at top - 12).
        FillBox(data, origin, size, cx - 8, cx + 8, top - 6, top - 1, cz - 6, cz + 6, brick);
        FillBox(data, origin, size, cx - 7, cx + 7, top - 5, top - 1, cz - 5, cz + 5, 0);
        // Side descent wells through main floor covered with Dungeon Platforms (Tower/Dome vanilla layout).
        FillBox(data, origin, size, cx - 7, cx - 5, top, top, cz - 1, cz + 1, plat != 0 ? plat : (ushort)0);
        FillBox(data, origin, size, cx + 5, cx + 7, top, top, cz - 1, cz + 1, plat != 0 ? plat : (ushort)0);
        // Central bridge stays solid at y = top so Old Man stands safely in the middle of the hall!
        FillBox(data, origin, size, cx - 3, cx + 3, top, top, cz - 3, cz + 3, brick);
        // Open central descent pit through the under-lobby floor into the main shaft below.
        FillBox(data, origin, size, cx - 1, cx + 1, top - 6, top - 6, cz - 1, cz + 1, 0);
        if (plat != 0)
            FillBox(data, origin, size, cx - 1, cx + 1, top - 6, top - 6, cz + 1, cz + 1, plat);
    }

    private static void StampExteriorStairsX(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top, int startX, int dir, int steps, int halfZ,
        ushort brick, ushort s1, ushort s2)
    {
        // Adaptive vanilla DungeonUtils.GenerateDungeonStairs:
        // - Downhill or level ground: descend 1 block per step until meeting local surface height
        //   (never digging a rectangular moat below the hillside!).
        // - Uphill slope directly outside the portal: step cleanly UP to meet the hillside surface!
        int probeSurf = WorldFeatures.GetPlayableSurfaceY(startX + dir * Math.Min(steps, 6), cz);
        bool ascending = probeSurf > top + 1;
        ushort balustradeSlope = (ascending ? dir < 0 : dir > 0) ? s1 : s2;

        for (int s = 0; s < steps; s++)
        {
            int sx = startX + dir * s;
            if (sx < origin.X || sx >= origin.X + size.X) continue;
            int stepY = ascending ? top + s : top - 1 - s;
            int centerSurf = WorldFeatures.GetPlayableSurfaceY(sx, cz);
            if (!ascending && stepY < centerSurf - 1) break;
            if (ascending && stepY > centerSurf + 1) break;

            for (int wz = Math.Max(cz - halfZ, origin.Z); wz <= Math.Min(cz + halfZ, origin.Z + size.Z - 1); wz++)
            {
                int minY = FoundationMinY(cx, cz, top, sx, wz);
                FillBox(data, origin, size, sx, sx, Math.Min(minY, stepY - 2), stepY, wz, wz, brick);
                FillBox(data, origin, size, sx, sx, stepY + 1, stepY + 7, wz, wz, 0);
            }
            // Flanking stepped stone balustrades with smooth sloped coping!
            foreach (int bz in new[] { cz - halfZ - 1, cz + halfZ + 1 })
            {
                if (bz < origin.Z || bz >= origin.Z + size.Z) continue;
                int minY = FoundationMinY(cx, cz, top, sx, bz);
                FillBox(data, origin, size, sx, sx, Math.Min(minY, stepY - 2), stepY + 1, bz, bz, brick);
                SetIfInBounds(data, origin, size, sx, stepY + 2, bz, balustradeSlope);
                FillBox(data, origin, size, sx, sx, stepY + 3, stepY + 8, bz, bz, 0);
            }
        }
    }

    private static void StampExteriorStairsZ(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top, int startZ, int dirZ, int steps, int halfX, ushort brick)
    {
        int probeSurf = WorldFeatures.GetPlayableSurfaceY(cx, startZ + dirZ * Math.Min(steps, 5));
        bool ascending = probeSurf > top + 1;
        for (int s = 0; s < steps; s++)
        {
            int sz = startZ + dirZ * s;
            if (sz < origin.Z || sz >= origin.Z + size.Z) continue;
            int stepY = ascending ? top + s : top - 1 - s;
            int centerSurf = WorldFeatures.GetPlayableSurfaceY(cx, sz);
            if (!ascending && stepY < centerSurf - 1) break;
            if (ascending && stepY > centerSurf + 1) break;

            for (int wx = Math.Max(cx - halfX, origin.X); wx <= Math.Min(cx + halfX + 1, origin.X + size.X - 1); wx++)
            {
                int minY = FoundationMinY(cx, cz, top, wx, sz);
                FillBox(data, origin, size, wx, wx, Math.Min(minY, stepY - 2), stepY, sz, sz, brick);
                FillBox(data, origin, size, wx, wx, stepY + 1, stepY + 7, sz, sz, 0);
            }
            foreach (int bx in new[] { cx - halfX - 1, cx + halfX + 2 })
            {
                if (bx < origin.X || bx >= origin.X + size.X) continue;
                int minY = FoundationMinY(cx, cz, top, bx, sz);
                FillBox(data, origin, size, bx, bx, Math.Min(minY, stepY - 2), stepY + 1, sz, sz, brick);
                FillBox(data, origin, size, bx, bx, stepY + 2, stepY + 7, sz, sz, 0);
            }
        }
    }

    private static void StampBottomWedgeX(Span<ushort> data, Vector3I origin, Vector3I size,
        int anchorX, int topY, int z0, int z1, int depth, bool leftSlope,
        ushort brick, ushort s3, ushort s4)
    {
        // Vanilla DungeonUtils.GenerateBottomWedge: triangular underside corbel bracket.
        ushort slope = leftSlope ? s4 : s3;
        for (int i = 0; i < depth; i++)
        {
            int wx = leftSlope ? anchorX - i : anchorX + i;
            int height = depth - i;
            FillBox(data, origin, size, wx, wx, topY - height + 1, topY, z0, z1, brick);
            FillBox(data, origin, size, wx, wx, topY - height, topY - height, z0, z1, slope);
        }
    }

    private static void CarveLancetWindowZ(Span<ushort> data, Vector3I origin, Vector3I size,
        int centerX, int bottomY, int width, int height, int z0, int z1,
        ushort s3, ushort s4, ushort sillPlatform)
    {
        int halfW = width / 2;
        FillBox(data, origin, size, centerX - halfW, centerX + halfW, bottomY, bottomY + height - 1, z0, z1, 0);
        // Gothic arched top corners using inverted slopes (matching DungeonWindowBasic's arched top).
        if (width >= 3 && height >= 3)
        {
            FillBox(data, origin, size, centerX - halfW, centerX - halfW, bottomY + height - 1, bottomY + height - 1, z0, z1, s3);
            FillBox(data, origin, size, centerX + halfW, centerX + halfW, bottomY + height - 1, bottomY + height - 1, z0, z1, s4);
        }
        // Decorative window sill platform ledge (DungeonWindowBasic.cs:89-99).
        if (sillPlatform != 0)
            FillBox(data, origin, size, centerX - halfW, centerX + halfW, bottomY - 1, bottomY - 1, z0, z0, sillPlatform);
    }

    private static void CarveLancetWindowX(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int bottomY, int widthZ, int height, int centerZ, ushort brick, ushort sillPlatform)
    {
        int halfZ = widthZ / 2;
        FillBox(data, origin, size, x0, x1, bottomY, bottomY + height - 1, centerZ - halfZ, centerZ + halfZ, 0);
        if (widthZ >= 3 && height >= 3)
        {
            FillBox(data, origin, size, x0, x1, bottomY + height - 1, bottomY + height - 1, centerZ - halfZ, centerZ - halfZ, brick);
            FillBox(data, origin, size, x0, x1, bottomY + height - 1, bottomY + height - 1, centerZ + halfZ, centerZ + halfZ, brick);
        }
        if (sillPlatform != 0)
            FillBox(data, origin, size, x0, x0, bottomY - 1, bottomY - 1, centerZ - halfZ, centerZ + halfZ, sillPlatform);
    }

    private static void CarveMosaicApertureZ(Span<ushort> data, Vector3I origin, Vector3I size,
        int centerX, int bottomY, int width, int height, int z0, int z1, ushort s3, ushort s4)
    {
        int halfW = width / 2;
        FillBox(data, origin, size, centerX - halfW, centerX + halfW, bottomY, bottomY + height - 1, z0, z1, 0);
        FillBox(data, origin, size, centerX - halfW, centerX - halfW, bottomY + height - 1, bottomY + height - 1, z0, z1, s3);
        FillBox(data, origin, size, centerX + halfW, centerX + halfW, bottomY + height - 1, bottomY + height - 1, z0, z1, s4);
    }

    private static void EmitBasicLancetWindowZ(List<DungeonEntranceWall> walls,
        int centerX, int bottomY, int width, int height, int wallCellZ, Vector3I normal,
        string glassWall, string edgeWall)
    {
        int halfW = width / 2;
        int midY = bottomY + height / 2;
        for (int dy = 0; dy < height; dy++)
        {
            int y = bottomY + dy;
            for (int dx = -halfW; dx <= halfW; dx++)
            {
                if (dy == height - 1 && Math.Abs(dx) == halfW && width >= 3) continue;
                // Vanilla DungeonWindowBasic.cs:47: cruciform mullion on center column & mid row!
                bool isMullion = (width >= 5 && (dx == 0 || y == midY)) || (width < 5 && height >= 6 && y == midY && dx == 0);
                walls.Add(new DungeonEntranceWall(
                    new Vector3I(centerX + dx, y, wallCellZ), normal,
                    isMullion ? edgeWall : glassWall));
            }
        }
    }

    private static void EmitBasicLancetWindowX(List<DungeonEntranceWall> walls,
        int wallCellX, Vector3I normal, int bottomY, int widthZ, int height, int centerZ,
        string glassWall, string edgeWall)
    {
        int halfZ = widthZ / 2;
        int midY = bottomY + height / 2;
        for (int dy = 0; dy < height; dy++)
        {
            int y = bottomY + dy;
            for (int dz = -halfZ; dz <= halfZ; dz++)
            {
                if (dy == height - 1 && Math.Abs(dz) == halfZ && widthZ >= 3) continue;
                bool isMullion = (widthZ >= 5 && (dz == 0 || y == midY)) || (widthZ < 5 && height >= 6 && y == midY && dz == 0);
                walls.Add(new DungeonEntranceWall(
                    new Vector3I(wallCellX, y, centerZ + dz), normal,
                    isMullion ? edgeWall : glassWall));
            }
        }
    }

    /// <summary>
    /// Full-scale vanilla DungeonWindowMosaic.Window_Skeletron (15x18: YellowStainedGlass 89 skull
    /// + dark framing for hollow angled eye sockets, triangular nasal cavity, cheekbones &amp; grinning jaw teeth).
    /// </summary>
    private static void EmitSkeletronMosaicZ(List<DungeonEntranceWall> walls,
        int centerX, int bottomY, int wallCellZ, Vector3I normal, string edgeWall)
    {
        ReadOnlySpan<string> rows =
        [
            "EEEEEGGGGGEEEEE", // row 0 (chin)
            "EEEEGGGGGGGEEEE", // row 1 (lower jaw)
            "EEEGGGGGGGGGEEE", // row 2 (jawline)
            "EEEGEGEGEGEGEEE", // row 3 (lower teeth)
            "EEEGEGEGEGEGEEE", // row 4 (upper teeth)
            "EEEGEGEGEGEGEEE", // row 5 (teeth ridge)
            "EEGGGGGGGGGGGEE", // row 6 (upper lip / cheekbones)
            "EGGGGGGEEGGGGGE", // row 7 (nose cavity base)
            "GGGGGGEEEGGGGGG", // row 8 (nose cavity)
            "GGGGGGGEEGGGGGG", // row 9 (nose bridge)
            "GGEEEGGGGGEEEGG", // row 10 (eye sockets lower)
            "GGEEEGGGGGEEEGG", // row 11 (eye sockets mid)
            "GGGEEGGGGGEEGGG", // row 12 (eye sockets upper brow)
            "GGGGGGGGGGGGGGG", // row 13 (brow ridge)
            "EGGGGGGGGGGGGGE", // row 14 (forehead)
            "EEGGGGGGGGGGGEE", // row 15 (cranium)
            "EEEGGGGGGGGGEEE", // row 16 (dome)
            "EEEEEGGGGGEEEEE", // row 17 (crown)
        ];
        EmitMosaicPatternZ(walls, centerX, bottomY, wallCellZ, normal, rows, "YellowStainedGlass", edgeWall);
    }

    /// <summary>
    /// Full-scale vanilla DungeonWindowMosaic.Window_MoonLord (15x17: GreenStainedGlass 91 five-eye
    /// eldritch pattern with tall vertical forehead eye + upper and lower angled side eyes).
    /// </summary>
    private static void EmitMoonLordMosaicZ(List<DungeonEntranceWall> walls,
        int centerX, int bottomY, int wallCellZ, Vector3I normal, string edgeWall)
    {
        ReadOnlySpan<string> rows =
        [
            "EEEGGGEEEGGGEEE", // row 0 (lower eyes bottom)
            "EEGGGGGEEGGGGGE", // row 1 (lower eyes)
            "EEGGEEGEGEEGGEE", // row 2 (lower eye pupils)
            "EEEGGGEEEGGGEEE", // row 3 (lower eyes top)
            "EEEEEEEEEEEEEEE", // row 4
            "EEGGGGEEEGGGGEE", // row 5 (upper side eyes bottom)
            "EGGGGGGEEGGGGGE", // row 6 (upper side eyes)
            "EGGGEEGEGEEGGGE", // row 7 (upper side eye pupils)
            "EGGGGGGEEGGGGGE", // row 8 (upper side eyes)
            "EEGGGGEEEGGGGEE", // row 9 (upper side eyes top)
            "EEEEEEEEEEEEEEE", // row 10
            "EEEEEEGGGEEEEEE", // row 11 (forehead 3rd eye bottom)
            "EEEEEGGGGGEEEEE", // row 12
            "EEEEGGGEGGGEEEE", // row 13 (3rd eye pupil)
            "EEEEGGGEGGGEEEE", // row 14 (3rd eye pupil)
            "EEEEEGGGGGEEEEE", // row 15
            "EEEEEEGGGEEEEEE", // row 16 (3rd eye crown)
        ];
        EmitMosaicPatternZ(walls, centerX, bottomY, wallCellZ, normal, rows, "GreenStainedGlass", edgeWall);
    }

    private static void EmitMosaicPatternZ(List<DungeonEntranceWall> walls,
        int centerX, int bottomY, int wallCellZ, Vector3I normal,
        ReadOnlySpan<string> rows, string glassWall, string edgeWall)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            int halfW = row.Length / 2;
            for (int c = 0; c < row.Length; c++)
            {
                char ch = row[c];
                if (ch == '.') continue;
                string wallId = ch == 'G' ? glassWall : edgeWall;
                walls.Add(new DungeonEntranceWall(
                    new Vector3I(centerX + c - halfW, bottomY + r, wallCellZ), normal, wallId));
            }
        }
    }

    private static void EmitFenceLineX(List<DungeonEntranceWall> walls,
        int x0, int x1, int y, int z, Vector3I normal, params int[] skipXs)
    {
        for (int x = x0; x <= x1; x++)
        {
            bool skip = false;
            for (int i = 0; i < skipXs.Length; i++)
                if (skipXs[i] == x) { skip = true; break; }
            if (!skip)
                walls.Add(new DungeonEntranceWall(new Vector3I(x, y, z), normal, "WroughtIronFence"));
        }
    }

    private static void EmitFenceLineZ(List<DungeonEntranceWall> walls,
        int z0, int z1, int y, int x, Vector3I normal)
    {
        for (int z = z0; z <= z1; z++)
            walls.Add(new DungeonEntranceWall(new Vector3I(x, y, z), normal, "WroughtIronFence"));
    }

    private static void ClearTerrainAmphitheater(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int z0, int z1, int yMin, int yMax, int slopeRing)
    {
        int ax = Math.Max(x0 - slopeRing, origin.X);
        int bx = Math.Min(x1 + slopeRing, origin.X + size.X - 1);
        int az = Math.Max(z0 - slopeRing, origin.Z);
        int bz = Math.Min(z1 + slopeRing, origin.Z + size.Z - 1);
        int ay = Math.Max(yMin - 1, origin.Y);
        int by = Math.Min(yMax, origin.Y + size.Y - 1);
        if (ax > bx || az > bz || ay > by) return;

        ushort grass = (ushort)Blocks.Model("Grass");
        ushort snow = (ushort)Blocks.Model("Snow");
        ushort sand = (ushort)Blocks.Model("Sand");

        for (int wz = az; wz <= bz; wz++)
        {
            int dzOut = wz < z0 ? z0 - wz : (wz > z1 ? wz - z1 : 0);
            for (int wx = ax; wx <= bx; wx++)
            {
                int dxOut = wx < x0 ? x0 - wx : (wx > x1 ? wx - x1 : 0);
                // Smooth Euclidean distance outside the building footprint for an organic hillside cut!
                float outDist = MathF.Sqrt(dxOut * dxOut + dzOut * dzOut);
                if (outDist > slopeRing) continue;
                int colMinY = yMin + (int)MathF.Floor(outDist * 1.15f);
                if (colMinY > by) continue;

                int colBase = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y;
                int startY = Math.Max(colMinY, origin.Y);
                for (int wy = startY; wy <= by; wy++)
                    data[colBase + (wy - origin.Y)] = 0;

                // Re-grass / re-snow the newly exposed ground block right below the cut using
                // analytical surface height (100% chunk-seam independent!) so no bare dirt scar remains.
                int surfY = colMinY - 1;
                if (surfY >= origin.Y && surfY < origin.Y + size.Y &&
                    WorldFeatures.GetPlayableSurfaceY(wx, wz) >= colMinY)
                {
                    int surfIdx = colBase + (surfY - origin.Y);
                    if (data[surfIdx] != 0)
                    {
                        string biome = BiomeDetector.GetGenerationBiome(wx, wz);
                        ushort cap = biome == "Snow" ? snow : (biome == "Desert" ? sand : grass);
                        if (cap != 0) data[surfIdx] = cap;
                    }
                }
            }
        }
    }

    private static void FillFoundation(Span<ushort> data, Vector3I origin, Vector3I size,
        int cx, int cz, int top, int x0, int x1, int z0, int z1, ushort brick)
    {
        int ax = Math.Max(x0, origin.X), bx = Math.Min(x1, origin.X + size.X - 1);
        int az = Math.Max(z0, origin.Z), bz = Math.Min(z1, origin.Z + size.Z - 1);
        if (ax > bx || az > bz) return;
        for (int wz = az; wz <= bz; wz++)
            for (int wx = ax; wx <= bx; wx++)
            {
                int minY = FoundationMinY(cx, cz, top, wx, wz);
                FillBox(data, origin, size, wx, wx, minY, top, wz, wz, brick);
            }
    }

    private static int FoundationMinY(int cx, int cz, int top, int wx, int wz)
    {
        // Directly above the subterranean Blue Dungeon vault (roof at top - 12), stop foundation
        // cleanly at top - 11 so the vault shell and interior decor stay untouched.
        if (Math.Abs(wx - cx) <= 8 && Math.Abs(wz - cz) <= 7)
            return top - 11;
        int surf = WorldFeatures.GetPlayableSurfaceY(wx, wz);
        return Math.Clamp(Math.Min(top - 11, surf - 2), top - 24, top - 11);
    }

    private static ushort ModelOrFallback(string id, int shape, ushort fallback)
    {
        int m = Blocks.Model(id, shape);
        return m > 0 ? (ushort)m : fallback;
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

    private static void SetIfAirInBounds(Span<ushort> data, Vector3I origin, Vector3I size,
        int wx, int wy, int wz, ushort block)
    {
        if (wx < origin.X || wx >= origin.X + size.X ||
            wy < origin.Y || wy >= origin.Y + size.Y ||
            wz < origin.Z || wz >= origin.Z + size.Z)
            return;
        int idx = ((wz - origin.Z) * size.X + (wx - origin.X)) * size.Y + (wy - origin.Y);
        if (data[idx] == 0) data[idx] = block;
    }
}
