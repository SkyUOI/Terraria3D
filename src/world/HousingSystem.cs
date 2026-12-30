using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities.npcs;

namespace Terraria3D.world;

public enum HousingFailure
{
    None,
    StartedInSolid,
    TooSmall,
    TooBig,
    MissingWall,
    MissingLight,
    MissingDoor,
    MissingTable,
    MissingChair,
    NoStandingSpace,
    EvilBiome,
    Occupied,
}

/// <summary>Result of a 3D housing query/assignment, with vanilla-style failure feedback.</summary>
public sealed class HousingCheckResult
{
    public bool IsValid => Failure == HousingFailure.None;
    public HousingFailure Failure { get; init; }
    public string FailureId => Failure == HousingFailure.None ? string.Empty : Failure.ToString();
    public string FailureKey { get; init; } = string.Empty;
    public IReadOnlyList<string> MissingFurnitureKeys { get; init; } = Array.Empty<string>();
    public int InteriorCells { get; init; }
    public Vector3I InteriorMin { get; init; }
    public Vector3I InteriorMax { get; init; }
    public Vector3I SeedCell { get; init; }
    public Vector3I HomeCell { get; init; }
    public string OccupantTypeId { get; init; } = string.Empty;
}

/// <summary>
/// Terraria 1.4.6.2 housing rules mapped onto the 3D voxel world.
/// Explicit 3D mapping:
/// - One voxel maps to one Terraria tile. Flood fill through air (doors count as enclosed
///   doorway cells in either pose) mirrors WorldGen.StartRoomCheck/CheckRoom.
/// - Interior volume must be 60..750 voxels (vanilla numRoomTiles), bounded by the vanilla
///   100-tile room span.
/// - Background walls are placed panels in this project (Walls.PlaceWall), so the vanilla
///   per-tile wall coverage check is relaxed to at least one placed wall facing the interior.
/// - Room needs a placed light source, table/work bench, chair and a door adjacent to the
///   interior (vanilla RoomNeeds). Standing space requires 3 vertical interior voxels above
///   a solid floor (vanilla 3-tile player clearance).
/// - World evil tiles within the tested room bounds (>= 50, like WorldGen.ScoreRoom's
///   TileScanGroup.TotalGoodEvil threshold) corrupt the housing.
/// - A room already used as another housed NPC's HomePosition is occupied.
/// </summary>
public static class HousingSystem
{
    public const int MinRoomTiles = 60;
    public const int MaxRoomTiles = 750;
    public const int MaxRoomSize = 100;
    public const int EvilTileThreshold = 50;
    public static readonly Vector3I[] Directions =
        [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];

    private static readonly HashSet<string> EvilBlocks = new(StringComparer.Ordinal)
    {
        "CorruptGrass", "Ebonstone", "EbonsandBlock",
        "CrimsonGrass", "Crimstone", "FleshBlock",
    };

    public static string Tr(string key, string fallback)
    {
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) || value == key ? fallback : value;
    }

    public static HousingCheckResult Check(Main? main, Vector3 center, float radius = 8.0f, Npc? ignoreNpc = null)
    {
        if (main?.Terrain == null)
            return Fail(HousingFailure.StartedInSolid, "Town.TownNPCHousingFailureReasons.RoomCheckStartedInASolidTile");
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null)
            return Fail(HousingFailure.StartedInSolid, "Town.TownNPCHousingFailureReasons.RoomCheckStartedInASolidTile");

        Vector3I ToCell(Vector3 world) => (Vector3I)main.Terrain.ToLocal(world).Floor();
        Vector3I seed = ToCell(center);
        if (tool.GetVoxel(seed) != 0)
            return Fail(HousingFailure.StartedInSolid, "Town.TownNPCHousingFailureReasons.RoomCheckStartedInASolidTile", seedCell: seed);

        var doorCells = new HashSet<Vector3I>();
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem f || !GodotObject.IsInstanceValid(f) ||
                f.IsQueuedForDeletion() || f.GetParent() != main ||
                !PlacedHouseItem.IsDoorFurniture(f.FurnitureId))
                continue;
            if (PlacedHouseItem.IsPanel(f.FurnitureId))
            {
                // Housing counts the doorway as enclosed in either pose (both open/closed panels).
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 2; x++)
                        doorCells.Add(f.VoxelPos + new Vector3I(x, y, 0));
            }
            else doorCells.Add(ToCell(f.GlobalPosition));
        }

        int maxHalfXZ = Mathf.Max(16, Mathf.RoundToInt(radius / Constants.BlockSize));
        int maxHalfY = Mathf.Max(16, Mathf.RoundToInt(radius / Constants.BlockSize));
        var visited = new HashSet<Vector3I> { seed };
        var queue = new Queue<Vector3I>();
        queue.Enqueue(seed);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var dir in Directions)
            {
                var next = cur + dir;
                if (Math.Abs(next.X - seed.X) > maxHalfXZ || Math.Abs(next.Z - seed.Z) > maxHalfXZ ||
                    Math.Abs(next.Y - seed.Y) > maxHalfY)
                    return Fail(HousingFailure.TooBig, "Town.TownNPCHousingFailureReasons.RoomIsTooBig",
                        visited.Count, seedCell: seed);
                if (doorCells.Contains(next) || tool.GetVoxel(next) != 0) continue;
                if (!visited.Add(next)) continue;
                if (visited.Count > MaxRoomTiles ||
                    Math.Abs(next.X - seed.X) > MaxRoomSize || Math.Abs(next.Y - seed.Y) > MaxRoomSize ||
                    Math.Abs(next.Z - seed.Z) > MaxRoomSize)
                    return Fail(HousingFailure.TooBig, "Town.TownNPCHousingFailureReasons.RoomIsTooBig",
                        visited.Count, seedCell: seed);
                queue.Enqueue(next);
            }
        }

        ComputeBounds(visited, out var min, out var max);
        if (visited.Count < MinRoomTiles)
            return Fail(HousingFailure.TooSmall, "Town.TownNPCHousingFailureReasons.RoomIsTooSmall",
                visited.Count, min, max, seed);

        bool hasLight = false, hasTable = false, hasChair = false;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_torch"))
        {
            if (node is Node3D torch && GodotObject.IsInstanceValid(torch) &&
                !torch.IsQueuedForDeletion() && visited.Contains(ToCell(torch.GlobalPosition)))
                hasLight = true;
        }
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                !st.IsQueuedForDeletion() && st.StationId == "WorkBench" &&
                visited.Contains(ToCell(st.GlobalPosition)))
                hasTable = true;
        }
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem f || !GodotObject.IsInstanceValid(f) ||
                f.IsQueuedForDeletion() || f.GetParent() != main)
                continue;
            Vector3I cell = ToCell(f.GlobalPosition);
            if (!visited.Contains(cell)) continue;
            if (PlacedHouseItem.IsTableSurfaceFurniture(f.FurnitureId)) hasTable = true;
            if (PlacedHouseItem.IsChairFurniture(f.FurnitureId)) hasChair = true;
            if (PlacedHouseItem.IsLightSourceFurniture(f.FurnitureId)) hasLight = true;
        }
        bool hasDoor = false;
        foreach (var doorCell in doorCells)
        {
            foreach (var dir in Directions)
                if (visited.Contains(doorCell + dir)) { hasDoor = true; break; }
            if (hasDoor) break;
        }

        if (main.Walls == null || !main.Walls.HasWallFacing(visited))
            return Fail(HousingFailure.MissingWall, "Town.TownNPCHousingFailureReasons.HoleInWallIsTooBig",
                visited.Count, min, max, seed);

        var missingKeys = new List<string>();
        if (!hasLight) missingKeys.Add("Main.Game.HouseLightSource");
        if (!hasDoor) missingKeys.Add("Main.Game.HouseDoor");
        if (!hasTable) missingKeys.Add("Main.Game.HouseTable");
        if (!hasChair) missingKeys.Add("Main.Game.HouseChair");
        if (missingKeys.Count > 0)
        {
            HousingFailure failure = !hasLight ? HousingFailure.MissingLight
                : !hasDoor ? HousingFailure.MissingDoor
                : !hasTable ? HousingFailure.MissingTable
                : HousingFailure.MissingChair;
            string key = !hasLight ? "Main.Game.HouseLightSource"
                : !hasDoor ? "Main.Game.HouseDoor"
                : !hasTable ? "Main.Game.HouseTable"
                : "Main.Game.HouseChair";
            return new HousingCheckResult
            {
                Failure = failure,
                FailureKey = key,
                MissingFurnitureKeys = missingKeys,
                InteriorCells = visited.Count,
                InteriorMin = min,
                InteriorMax = max,
                SeedCell = seed,
            };
        }

        if (FindOccupant(main, visited, ToCell, ignoreNpc) is { } occupant)
            return new HousingCheckResult
            {
                Failure = HousingFailure.Occupied,
                FailureKey = "Legacy.LegacyInterface.41",
                InteriorCells = visited.Count,
                InteriorMin = min,
                InteriorMax = max,
                SeedCell = seed,
                OccupantTypeId = occupant.TypeId,
            };

        if (CountEvilTiles(main, tool, min, max) >= EvilTileThreshold)
            return Fail(HousingFailure.EvilBiome, "Legacy.LegacyInterface.42",
                visited.Count, min, max, seed);

        Vector3I homeCell = Vector3I.Zero;
        bool hasStandingSpace = false;
        foreach (var cell in visited)
        {
            if (!visited.Contains(cell + Vector3I.Up) || !visited.Contains(cell + Vector3I.Up * 2)) continue;
            if (tool.GetVoxel(cell + Vector3I.Down) == 0) continue;
            hasStandingSpace = true;
            if (homeCell == Vector3I.Zero) homeCell = cell;
            break;
        }
        if (!hasStandingSpace)
            return Fail(HousingFailure.NoStandingSpace, "Town.TownNPCHousingFailureReasons.RoomHasNoStandingSpace",
                visited.Count, min, max, seed);

        return new HousingCheckResult
        {
            Failure = HousingFailure.None,
            FailureKey = string.Empty,
            InteriorCells = visited.Count,
            InteriorMin = min,
            InteriorMax = max,
            SeedCell = seed,
            HomeCell = homeCell,
        };
    }

    private static HousingCheckResult Fail(HousingFailure failure, string key, int cells = 0,
        Vector3I min = default, Vector3I max = default, Vector3I seedCell = default) => new()
        {
            Failure = failure,
            FailureKey = key,
            InteriorCells = cells,
            InteriorMin = min,
            InteriorMax = max,
            SeedCell = seedCell,
        };

    private static void ComputeBounds(HashSet<Vector3I> cells, out Vector3I min, out Vector3I max)
    {
        min = new Vector3I(int.MaxValue, int.MaxValue, int.MaxValue);
        max = new Vector3I(int.MinValue, int.MinValue, int.MinValue);
        foreach (var c in cells)
        {
            min = new Vector3I(Math.Min(min.X, c.X), Math.Min(min.Y, c.Y), Math.Min(min.Z, c.Z));
            max = new Vector3I(Math.Max(max.X, c.X), Math.Max(max.Y, c.Y), Math.Max(max.Z, c.Z));
        }
    }

    private static Npc? FindOccupant(Main main, HashSet<Vector3I> visited,
        Func<Vector3, Vector3I> toCell, Npc? ignoreNpc)
    {
        foreach (Node node in main.GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc other || !GodotObject.IsInstanceValid(other) || other.IsDead ||
                other == ignoreNpc || !other.HasMovedIn || other.IsBoundTownNpc ||
                other.TypeId is "OldMan" or "TravellingMerchant" or "SkeletonMerchant")
                continue;
            Vector3 home = other.HomePosition == Vector3.Zero ? other.GlobalPosition : other.HomePosition;
            if (visited.Contains(toCell(home))) return other;
        }
        return null;
    }

    private static int CountEvilTiles(Main main, VoxelTool tool, Vector3I min, Vector3I max)
    {
        int count = 0;
        // Vanilla WorldGen.ScoreRoom scans the room box with a 2-tile margin for evil tiles.
        for (int x = min.X - 2; x <= max.X + 2; x++)
            for (int y = min.Y - 2; y <= max.Y + 2; y++)
                for (int z = min.Z - 2; z <= max.Z + 2; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (model <= 0) continue;
                    if (EvilBlocks.Contains(Blocks.Id(model))) count++;
                }
        return count;
    }

    /// <summary>Vanilla LegacyInterface.39/40/41/42 and TownNPCHousingFailureReasons feedback.</summary>
    public static string Describe(HousingCheckResult? result)
    {
        if (result == null) return Tr("Legacy.LegacyInterface.40", "This is not valid housing.");
        if (result.IsValid) return Tr("Legacy.LegacyInterface.39", "This housing is suitable.");
        if (result.MissingFurnitureKeys.Count > 0)
        {
            int n = Math.Clamp(result.MissingFurnitureKeys.Count, 1, 4);
            string pattern = Tr($"Main.Game.HouseMissing_{n}", "This house is missing furniture.");
            object[] parts = result.MissingFurnitureKeys.Take(n).Select(k => (object)DescribeMissingKey(k)).ToArray();
            try { return string.Format(pattern, parts); }
            catch { return Tr("Legacy.LegacyInterface.40", "This is not valid housing."); }
        }
        string fallback = result.Failure switch
        {
            HousingFailure.Occupied => "This housing is already occupied.",
            HousingFailure.EvilBiome => "This housing is corrupted.",
            _ => "This is not valid housing.",
        };
        return Tr(result.FailureKey, fallback);
    }

    private static string DescribeMissingKey(string key) => key switch
    {
        "Main.Game.HouseLightSource" => Tr("Main.Game.HouseLightSource", "a light source"),
        "Main.Game.HouseDoor" => Tr("Main.Game.HouseDoor", "a door"),
        "Main.Game.HouseTable" => Tr("Main.Game.HouseTable", "a table"),
        "Main.Game.HouseChair" => Tr("Main.Game.HouseChair", "a chair"),
        _ => Tr(key, key),
    };

    /// <summary>Validate a room and assign the NPC's home if valid; returns the validation result.</summary>
    public static HousingCheckResult TryMoveIn(Main main, Npc npc, Vector3 center, float radius = 8.0f)
    {
        var result = Check(main, center, radius, npc);
        if (!result.IsValid || main.Terrain == null) return result;
        Vector3I cell = result.HomeCell != Vector3I.Zero ? result.HomeCell : result.SeedCell;
        npc.HomePosition = main.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0.02f, 0.5f));
        npc.HasMovedIn = true;
        if (!string.IsNullOrEmpty(main.WorldName))
            main.Persistence.Save(main.WorldName, main);
        return result;
    }

    public static HousingCheckResult Evict(Main main, Npc npc)
    {
        npc.HasMovedIn = false;
        if (!string.IsNullOrEmpty(main.WorldName))
            main.Persistence.Save(main.WorldName, main);
        return new HousingCheckResult { Failure = HousingFailure.None };
    }

    /// <summary>Vanilla NPCHeadID default head mapping for the project's town roster.</summary>
    public static int HeadIndexForType(string typeId) => typeId switch
    {
        "Guide" => 1,
        "Merchant" => 2,
        "Nurse" => 3,
        "Demolitionist" => 4,
        "Dryad" => 5,
        "ArmsDealer" => 6,
        "Clothier" => 7,
        "Mechanic" => 8,
        "GoblinTinkerer" => 9,
        "Wizard" => 10,
        "SantaClaus" => 11,
        "Truffle" => 12,
        "Steampunker" => 13,
        "DyeTrader" => 14,
        "PartyGirl" => 15,
        "Cyborg" => 16,
        "Painter" => 17,
        "WitchDoctor" => 18,
        "Pirate" => 19,
        "Stylist" => 20,
        "TravellingMerchant" => 21,
        "Angler" => 22,
        "TaxCollector" => 23,
        "Tavernkeep" => 24,
        "Golfer" => 25,
        "BestiaryGirl" => 26,
        "TownCat" => 27,
        "TownDog" => 33,
        "TownBunny" => 39,
        "Princess" => 45,
        "TownSlimeBlue" => 46,
        "TownSlimeGreen" => 47,
        "TownSlimeOld" => 48,
        "TownSlimePurple" => 49,
        "TownSlimeRainbow" => 50,
        "TownSlimeRed" => 51,
        "TownSlimeYellow" => 52,
        "TownSlimeCopper" => 53,
        _ => 0,
    };
}
