using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.Convert conversion types 0..7 for the voxel block and wall
/// registries. Type IDs match Projectile AI 31 Solution projectiles:
/// 0 Green (Purify), 1 Purple (Corruption), 2 Blue (Hallow), 3 DarkBlue (Mushroom),
/// 4 Red (Crimson), 5 Sand, 6 Snow, 7 Dirt.
/// Tile rules follow TileID.Sets.Conversion and WorldGen.Convert switch cases 0..7,
/// including GolfGrass (477/492), evil JungleGrass (661/662) and all four thorn TileIDs.
/// </summary>
public static class WorldConvertRules
{
    public const int Purify = 0;
    public const int Corruption = 1;
    public const int Hallow = 2;
    public const int Mushroom = 3;
    public const int Crimson = 4;
    public const int Sand = 5;
    public const int Snow = 6;
    public const int Dirt = 7;
    /// <summary>Vanilla WorldGen.Convert case 11 used by Purification Powder (Projectile 10).</summary>
    public const int PowderPurification = 11;

    // Vanilla WorldGen.DoWorldIsInfected excludes these tile/wall types from the
    // world-wide conversion pass (tiles bool / walls bool in WorldGen.cs:1681-1683).
    private static readonly HashSet<int> InfectedExcludedTiles = [60, 109, 117, 164, 116, 403, 402];
    private static readonly HashSet<int> InfectedExcludedWalls =
        [64, 204, 205, 206, 207, 70, 265, 28, 219, 222];

    public static int InfectedConversionType(bool crimson) => crimson ? Crimson : Corruption;
    public static bool IsInfectedExcludedTile(int tileId) => InfectedExcludedTiles.Contains(tileId);
    public static bool IsInfectedExcludedWall(int wallType) => InfectedExcludedWalls.Contains(wallType);

    /// <summary>Convert one natural wall ID for the worldIsInfected seed pass.</summary>
    public static string ApplyInfectedWallId(string wallId, int conversionType)
    {
        if (string.IsNullOrEmpty(wallId) || conversionType is not (Corruption or Crimson)) return wallId;
        if (!WallCatalog.TryGetWallId(wallId, out int wallType) || IsInfectedExcludedWall(wallType))
            return wallId;
        return ConvertWallId(wallId, conversionType, aboveSurface: false, nearUnderworld: false, roll10: 0);
    }

    /// <summary>
    /// Vanilla WorldGen.DoWorldIsInfected per-tile conversion on a generated voxel buffer.
    /// Like the vanilla final secret-seed pass this runs after worldgen features and
    /// converts every non-excluded block in the world to Corruption or Crimson.
    /// </summary>
    public static int ApplyInfectedWorld(Span<ushort> data, Vector3I origin, Vector3I size, int conversionType)
    {
        if (conversionType is not (Corruption or Crimson)) return 0;
        if (size.X <= 0 || size.Y <= 0 || size.Z <= 0 || data.Length < size.X * size.Y * size.Z)
            return 0;
        int converted = 0;
        for (int z = 0; z < size.Z; z++)
        {
            for (int x = 0; x < size.X; x++)
            {
                int colBase = (z * size.X + x) * size.Y;
                for (int y = 0; y < size.Y; y++)
                {
                    ushort model = data[colBase + y];
                    if (model == 0) continue;
                    string id = Blocks.Id(model);
                    if (string.IsNullOrEmpty(id) || id == "Air") continue;
                    if (IsInfectedExcludedTile(Blocks.TileId(id))) continue;
                    int next = ConvertModel(model, conversionType);
                    if (next <= 0 || next == model) continue;
                    data[colBase + y] = (ushort)next;
                    converted++;
                }
            }
        }
        return converted;
    }

    // TileID.Sets.Conversion.Grass = { 2, 23, 199, 109, 477, 492 }
    private static readonly HashSet<string> GrassIds = new(StringComparer.Ordinal)
    {
        "Grass", "CorruptGrass", "CrimsonGrass", "HallowedGrass", "GolfGrass", "GolfGrassHallowed",
    };

    // TileID.Sets.Conversion.GolfGrass = { 477, 492 }.
    private static readonly HashSet<string> GolfGrassIds = new(StringComparer.Ordinal)
    {
        "GolfGrass", "GolfGrassHallowed",
    };

    // TileID.Sets.Conversion.JungleGrass = { 60, 661, 662 }.
    private static readonly HashSet<string> JungleGrassIds = new(StringComparer.Ordinal)
    {
        "JungleGrass", "CorruptJungleGrass", "CrimsonJungleGrass",
    };

    // TileID.Sets.Conversion.Stone = { 1, 25, 117, 203 }
    private static readonly HashSet<string> StoneIds = new(StringComparer.Ordinal)
    {
        "Stone", "Ebonstone", "Pearlstone", "Crimstone",
    };

    // Main.tileMoss (TileIDs 179..183, 381, 534, 536, 539, 625, 627).
    private static readonly HashSet<string> MossIds = new(StringComparer.Ordinal)
    {
        "GreenMoss", "BrownMoss", "RedMoss", "BlueMoss", "PurpleMoss",
        "LavaMoss", "KryptonMoss", "XenonMoss", "ArgonMoss", "VioletMoss", "RainbowMoss",
    };

    // TileID.Sets.Conversion.Ice = { 161, 163, 164, 200 }
    private static readonly HashSet<string> IceIds = new(StringComparer.Ordinal)
    {
        "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock",
    };

    // TileID.Sets.Conversion.Sand = { 53, 112, 116, 234 }
    private static readonly HashSet<string> SandIds = new(StringComparer.Ordinal)
    {
        "Sand", "EbonsandBlock", "Pearlsand", "CrimsandBlock",
    };

    // TileID.Sets.Conversion.HardenedSand = { 397, 398, 402, 399 }
    private static readonly HashSet<string> HardenedSandIds = new(StringComparer.Ordinal)
    {
        "HardenedSand", "CorruptHardenedSand", "HallowHardenedSand", "CrimsonHardenedSand",
    };

    // TileID.Sets.Conversion.Sandstone = { 396, 400, 403, 401 }
    private static readonly HashSet<string> SandstoneIds = new(StringComparer.Ordinal)
    {
        "Sandstone", "CorruptSandstone", "HallowSandstone", "CrimsonSandstone",
    };

    // TileID.Sets.Conversion.Thorn = { 32, 352, 69, 655 }.
    private static readonly HashSet<string> ThornIds = new(StringComparer.Ordinal)
    {
        "CorruptThorns", "CrimsonThorns", "JungleThorns", "PlanteraThorns",
    };

    // WallID.Sets.Conversion sets (registered IDs resolve through WallCatalog).
    private static readonly HashSet<int> WallGrass = new()
    {
        63, 64, 65, 66, 67, 68, 69, 70, 81, 264, 265, 268,
    };

    private static readonly HashSet<int> WallStone = new()
    {
        1, 61, 185, 3, 28, 83, 262, 274, 246, 248, 269, 349,
    };

    private static readonly HashSet<int> WallDirt = new() { 2, 16 };
    private static readonly HashSet<int> WallSnow = new() { 40, 249 };
    private static readonly HashSet<int> WallIce = new() { 71, 266 };

    private static readonly HashSet<int> WallSandstone = new()
    {
        187, 220, 222, 221, 275, 308, 310, 309,
    };

    private static readonly HashSet<int> WallHardenedSand = new()
    {
        216, 217, 219, 218, 304, 305, 307, 306,
    };

    private static readonly HashSet<int> WallNew1 = new()
    {
        188, 192, 200, 204, 212, 276, 280, 288, 292, 300,
    };

    private static readonly HashSet<int> WallNew2 = new()
    {
        189, 193, 201, 205, 213, 277, 281, 289, 293, 301,
    };

    private static readonly HashSet<int> WallNew3 = new()
    {
        190, 194, 202, 206, 214, 278, 282, 290, 294, 302,
    };

    private static readonly HashSet<int> WallNew4 = new()
    {
        191, 195, 203, 207, 215, 279, 283, 291, 295, 303,
    };

    /// <summary>Maps a Clentaminator mode or Solution item ID to a vanilla conversion type.</summary>
    public static bool TryConversionTypeForMode(string? mode, out int conversionType)
    {
        string normalized = (mode ?? string.Empty).Trim();
        conversionType = normalized switch
        {
            "GreenSolution" or "Purify" or "Green" => Purify,
            "PurpleSolution" or "Corruption" or "Purple" => Corruption,
            "BlueSolution" or "Hallow" or "Blue" => Hallow,
            "DarkBlueSolution" or "GlowingMushroom" or "Mushroom" or "DarkBlue" => Mushroom,
            "RedSolution" or "Crimson" or "Red" => Crimson,
            "SandSolution" or "Sand" => Sand,
            "SnowSolution" or "Snow" => Snow,
            "DirtSolution" or "Dirt" => Dirt,
            _ => -1,
        };
        return conversionType >= 0;
    }

    /// <summary>
    /// Vanilla WorldGen.Convert type 0..7 tile conversion for a registered block ID.
    /// Returns the same ID when unchanged, a different block ID when converted, or
    /// <see cref="string.Empty"/> when vanilla KillTile destroys the block.
    /// </summary>
    public static string ConvertBlockId(
        string id,
        int conversionType,
        bool exposedToAir = false,
        bool belowMakesHardenedSand = false,
        bool adjacentHallowedGrass = false)
    {
        if (string.IsNullOrEmpty(id) || id == "Air") return id ?? string.Empty;
        switch (conversionType)
        {
            case Purify:
                // WorldGen.Convert case 0.
                if (id == "MushroomGrass") return "JungleGrass";
                if (id == "GolfGrassHallowed") return "GolfGrass";
                if (JungleGrassIds.Contains(id) && id != "JungleGrass") return "JungleGrass";
                if (GrassIds.Contains(id) && id != "Grass" && id != "GolfGrass") return "Grass";
                if (StoneIds.Contains(id)) return id == "Stone" ? id : "Stone";
                if (IceIds.Contains(id)) return id == "Ice" ? id : "Ice";
                if (SandIds.Contains(id)) return id == "Sand" ? id : "Sand";
                if (HardenedSandIds.Contains(id))
                    return id == "HardenedSand" ? id : "HardenedSand";
                if (SandstoneIds.Contains(id)) return id == "Sandstone" ? id : "Sandstone";
                // Vanilla case 0 kills only Corrupt/Crimson thorns (32/352); 69/655 stay.
                if (id is "CorruptThorns" or "CrimsonThorns") return string.Empty;
                // Keep the project's tree conversion behavior (Pearlwood trees restore to normal).
                if (id == "PearlwoodTrunk") return "Trunk";
                return id;

            case PowderPurification:
                // WorldGen.Convert case 11 (Purification Powder / Projectile 10).
                // Unlike Green Solution case 0 this leaves MushroomGrass and thorns
                // untouched; tile sets match TileID.Sets.Conversion.
                if (GolfGrassIds.Contains(id)) return id == "GolfGrass" ? id : "GolfGrass";
                if (JungleGrassIds.Contains(id)) return id == "JungleGrass" ? id : "JungleGrass";
                if (GrassIds.Contains(id)) return id == "Grass" ? id : "Grass";
                if (StoneIds.Contains(id)) return id == "Stone" ? id : "Stone";
                if (IceIds.Contains(id)) return id == "Ice" ? id : "Ice";
                if (SandIds.Contains(id)) return id == "Sand" ? id : "Sand";
                if (HardenedSandIds.Contains(id))
                    return id == "HardenedSand" ? id : "HardenedSand";
                if (SandstoneIds.Contains(id)) return id == "Sandstone" ? id : "Sandstone";
                return id;

            case Corruption:
                // WorldGen.Convert case 1.
                if (MossIds.Contains(id) || StoneIds.Contains(id))
                    return id == "Ebonstone" ? id : "Ebonstone";
                if (JungleGrassIds.Contains(id) && id != "CorruptJungleGrass")
                    return "CorruptJungleGrass";
                if (GrassIds.Contains(id)) return id == "CorruptGrass" ? id : "CorruptGrass";
                if (IceIds.Contains(id)) return id == "PurpleIceBlock" ? id : "PurpleIceBlock";
                if (SandIds.Contains(id)) return id == "EbonsandBlock" ? id : "EbonsandBlock";
                if (HardenedSandIds.Contains(id))
                    return id == "CorruptHardenedSand" ? id : "CorruptHardenedSand";
                if (SandstoneIds.Contains(id))
                    return id == "CorruptSandstone" ? id : "CorruptSandstone";
                if (ThornIds.Contains(id)) return id == "CorruptThorns" ? id : "CorruptThorns";
                return id;

            case Hallow:
                // WorldGen.Convert case 2.
                if (MossIds.Contains(id) || StoneIds.Contains(id))
                    return id == "Pearlstone" ? id : "Pearlstone";
                if (GolfGrassIds.Contains(id) && id != "GolfGrassHallowed")
                    return "GolfGrassHallowed";
                if (GrassIds.Contains(id) && id != "HallowedGrass" && id != "GolfGrassHallowed")
                    return "HallowedGrass";
                if (IceIds.Contains(id)) return id == "PinkIceBlock" ? id : "PinkIceBlock";
                if (SandIds.Contains(id)) return id == "Pearlsand" ? id : "Pearlsand";
                if (HardenedSandIds.Contains(id))
                    return id == "HallowHardenedSand" ? id : "HallowHardenedSand";
                if (SandstoneIds.Contains(id))
                    return id == "HallowSandstone" ? id : "HallowSandstone";
                if (ThornIds.Contains(id)) return string.Empty;
                if (id == "Mud" && adjacentHallowedGrass) return "Dirt";
                return id;

            case Mushroom:
                // WorldGen.Convert case 3.
                if (id == "JungleGrass") return "MushroomGrass";
                if (ThornIds.Contains(id)) return string.Empty;
                return id;

            case Crimson:
                // WorldGen.Convert case 4.
                if (MossIds.Contains(id) || StoneIds.Contains(id))
                    return id == "Crimstone" ? id : "Crimstone";
                if (JungleGrassIds.Contains(id) && id != "CrimsonJungleGrass")
                    return "CrimsonJungleGrass";
                if (GrassIds.Contains(id)) return id == "CrimsonGrass" ? id : "CrimsonGrass";
                if (IceIds.Contains(id)) return id == "RedIceBlock" ? id : "RedIceBlock";
                if (SandIds.Contains(id)) return id == "CrimsandBlock" ? id : "CrimsandBlock";
                if (HardenedSandIds.Contains(id))
                    return id == "CrimsonHardenedSand" ? id : "CrimsonHardenedSand";
                if (SandstoneIds.Contains(id))
                    return id == "CrimsonSandstone" ? id : "CrimsonSandstone";
                if (ThornIds.Contains(id)) return id == "CrimsonThorns" ? id : "CrimsonThorns";
                return id;

            case Sand:
                // WorldGen.Convert case 5.
                // Vanilla excludes JungleThorns (69) from the kill branch and Sand (53)
                // from the surface conversion branch.
                if (ThornIds.Contains(id) && id != "JungleThorns") return string.Empty;
                if (id != "Sand" &&
                    (GrassIds.Contains(id) || SandIds.Contains(id) || id == "Snow" || id == "Dirt"))
                    return belowMakesHardenedSand ? "HardenedSand" : "Sand";
                if (HardenedSandIds.Contains(id))
                    return id == "HardenedSand" ? id : "HardenedSand";
                if (MossIds.Contains(id) || StoneIds.Contains(id) || IceIds.Contains(id) ||
                    SandstoneIds.Contains(id))
                    return "Sandstone";
                return id;

            case Snow:
                // WorldGen.Convert case 6. Vanilla excludes JungleThorns (69) from kill.
                if (ThornIds.Contains(id) && id != "JungleThorns") return string.Empty;
                if (GrassIds.Contains(id) || SandIds.Contains(id) || HardenedSandIds.Contains(id) ||
                    id == "Snow" || id == "Dirt")
                    return id == "Snow" ? id : "Snow";
                if (MossIds.Contains(id) || StoneIds.Contains(id) || IceIds.Contains(id) ||
                    SandstoneIds.Contains(id))
                    return id == "Ice" ? id : "Ice";
                return id;

            case Dirt:
                // WorldGen.Convert case 7. Vanilla excludes JungleThorns (69) from kill.
                if (ThornIds.Contains(id) && id != "JungleThorns") return string.Empty;
                if (StoneIds.Contains(id) || IceIds.Contains(id) || SandstoneIds.Contains(id))
                    return id == "Stone" ? id : "Stone";
                if (GolfGrassIds.Contains(id) && id != "GolfGrass") return "GolfGrass";
                if (GrassIds.Contains(id) && id != "Grass" && id != "GolfGrass") return "Grass";
                if (SandIds.Contains(id) || HardenedSandIds.Contains(id) ||
                    id == "Snow" || id == "Dirt")
                    return exposedToAir ? "Grass" : "Dirt";
                return id;

            default:
                return id;
        }
    }

    /// <summary>
    /// Convert a voxel model through <see cref="ConvertBlockId"/> while preserving its
    /// hammer shape and Echo coating. Returns 0 when the block is killed.
    /// </summary>
    public static int ConvertModel(
        int model,
        int conversionType,
        bool exposedToAir = false,
        bool belowMakesHardenedSand = false,
        bool adjacentHallowedGrass = false)
    {
        if (model <= 0) return model;
        string id = Blocks.Id(model);
        string nextId = ConvertBlockId(id, conversionType, exposedToAir,
            belowMakesHardenedSand, adjacentHallowedGrass);
        if (nextId == id) return model;
        if (nextId.Length == 0) return 0;
        int shape = Blocks.ShapeOf(model);
        int nextModel = Blocks.Model(nextId, shape);
        if (nextModel <= 0) nextModel = Blocks.Model(nextId);
        if (nextModel <= 0) return model;
        if (Blocks.IsCoatedModel(model))
        {
            int coated = Blocks.CoatedModel(nextModel);
            if (coated > 0) nextModel = coated;
        }
        return nextModel;
    }

    /// <summary>
    /// Vanilla WorldGen.Convert type 0..7 wall conversion by WallID.
    /// <paramref name="aboveSurface"/> maps the 2D check j &lt; Main.worldSurface
    /// (voxel Y increases upward). <paramref name="nearUnderworld"/> maps the lower
    /// half-depth branch used for MushroomUnsafe (80) purification. <paramref name="roll10"/>
    /// is the deterministic genRand.Next(10) roll for 63/65 GrassUnsafe selection.
    /// </summary>
    public static int ConvertWallId(
        int wallType,
        int conversionType,
        bool aboveSurface = false,
        bool nearUnderworld = false,
        int roll10 = 0)
    {
        if (wallType <= 0) return wallType;
        switch (conversionType)
        {
            case Purify:
                {
                    if (wallType is 69 or 70 or 81)
                    {
                        if (aboveSurface) return ((roll10 % 10 + 10) % 10) != 0 ? 63 : 65;
                        return 64;
                    }
                    if (wallType == 262) return 61;
                    if (wallType == 274) return 185;
                    if (wallType == 292) return 204;
                    if (wallType == 293) return 205;
                    if (wallType == 294) return 206;
                    if (wallType == 295) return 207;
                    if (wallType is 61 or 185 or 204 or 205 or 206 or 207) return wallType;
                    if (WallStone.Contains(wallType) && wallType != 349) return 349;
                    if (WallNew1.Contains(wallType) && wallType != 212) return 212;
                    if (WallNew2.Contains(wallType) && wallType != 213) return 213;
                    if (WallNew3.Contains(wallType) && wallType != 214) return 214;
                    if (WallNew4.Contains(wallType) && wallType != 215) return 215;
                    if (wallType == 80)
                        return aboveSurface || nearUnderworld ? 15 : 64;
                    if (WallHardenedSand.Contains(wallType) && wallType != 216) return 216;
                    if (WallSandstone.Contains(wallType) && wallType != 187) return 187;
                    return wallType;
                }
            case Corruption:
                if (WallGrass.Contains(wallType) && wallType != 69) return 69;
                if (WallStone.Contains(wallType) && wallType != 3) return 3;
                if (WallHardenedSand.Contains(wallType) && wallType != 217) return 217;
                if (WallSandstone.Contains(wallType) && wallType != 220) return 220;
                if (WallNew1.Contains(wallType) && wallType != 188) return 188;
                if (WallNew2.Contains(wallType) && wallType != 189) return 189;
                if (WallNew3.Contains(wallType) && wallType != 190) return 190;
                if (WallNew4.Contains(wallType) && wallType != 191) return 191;
                return wallType;
            case Hallow:
                if (WallGrass.Contains(wallType) && wallType != 70) return 70;
                if (WallStone.Contains(wallType) && wallType != 28) return 28;
                if (WallHardenedSand.Contains(wallType) && wallType != 219) return 219;
                if (WallSandstone.Contains(wallType) && wallType != 222) return 222;
                if (WallNew1.Contains(wallType) && wallType != 200) return 200;
                if (WallNew2.Contains(wallType) && wallType != 201) return 201;
                if (WallNew3.Contains(wallType) && wallType != 202) return 202;
                if (WallNew4.Contains(wallType) && wallType != 203) return 203;
                return wallType;
            case Mushroom:
                return wallType is 64 or 67 or 15 or 247 ? 80 : wallType;
            case Crimson:
                if (WallGrass.Contains(wallType) && wallType != 81) return 81;
                if (WallStone.Contains(wallType) && wallType != 83) return 83;
                if (WallHardenedSand.Contains(wallType) && wallType != 218) return 218;
                if (WallSandstone.Contains(wallType) && wallType != 221) return 221;
                if (WallNew1.Contains(wallType) && wallType != 192) return 192;
                if (WallNew2.Contains(wallType) && wallType != 193) return 193;
                if (WallNew3.Contains(wallType) && wallType != 194) return 194;
                if (WallNew4.Contains(wallType) && wallType != 195) return 195;
                return wallType;
            case Sand:
                if ((WallStone.Contains(wallType) || WallNew1.Contains(wallType) ||
                     WallNew2.Contains(wallType) || WallNew3.Contains(wallType) ||
                     WallNew4.Contains(wallType) || WallIce.Contains(wallType) ||
                     WallSandstone.Contains(wallType)) && wallType != 187)
                    return 187;
                if ((WallHardenedSand.Contains(wallType) || WallDirt.Contains(wallType) ||
                     WallSnow.Contains(wallType)) && wallType != 216)
                    return 216;
                return wallType;
            case Snow:
                if ((WallStone.Contains(wallType) || WallNew1.Contains(wallType) ||
                     WallNew2.Contains(wallType) || WallNew3.Contains(wallType) ||
                     WallNew4.Contains(wallType) || WallIce.Contains(wallType) ||
                     WallSandstone.Contains(wallType)) && wallType != 71)
                    return 71;
                if ((WallHardenedSand.Contains(wallType) || WallDirt.Contains(wallType) ||
                     WallSnow.Contains(wallType)) && wallType != 40)
                    return 40;
                return wallType;
            case Dirt:
                {
                    bool cave7Or8 = wallType is 61 or 185 or 262 or 274;
                    if ((WallStone.Contains(wallType) || WallIce.Contains(wallType) ||
                         WallSandstone.Contains(wallType)) && wallType != 349 && !cave7Or8)
                        return 349;
                    if (wallType == 262) return 61;
                    if (wallType == 274) return 185;
                    if ((WallHardenedSand.Contains(wallType) || WallSnow.Contains(wallType) ||
                         WallDirt.Contains(wallType)) && wallType != 2)
                        return 2;
                    if (WallNew1.Contains(wallType) && wallType != 212) return 212;
                    if (WallNew2.Contains(wallType) && wallType != 213) return 213;
                    if (WallNew3.Contains(wallType) && wallType != 214) return 214;
                    if (WallNew4.Contains(wallType) && wallType != 215) return 215;
                    return wallType;
                }
            default:
                return wallType;
        }
    }

    /// <summary>String wrapper for <see cref="ConvertWallId"/> using WallCatalog names.</summary>
    public static string ConvertWallId(
        string wallId,
        int conversionType,
        bool aboveSurface = false,
        bool nearUnderworld = false,
        int roll10 = 0)
    {
        if (string.IsNullOrEmpty(wallId)) return wallId ?? string.Empty;
        if (!WallCatalog.TryGetWallId(wallId, out int wallType)) return wallId;
        int next = ConvertWallId(wallType, conversionType, aboveSurface, nearUnderworld, roll10);
        if (next == wallType) return wallId;
        string? targetId = WallCatalog.WallIdForNumber(next);
        return string.IsNullOrEmpty(targetId) ? wallId : targetId;
    }
}
