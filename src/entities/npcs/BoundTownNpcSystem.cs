using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla bound town NPC chain (NPC 105 Bound Goblin, 106 Bound Wizard, 123 Bound Mechanic,
/// 354 Webbed Stylist, 376 Sleeping Angler, 589 Golfer Rescue):
/// - authentic sprite/name/dialogue data (NPCs.json, Legacy.LegacyDialog, Town.GolferSpecialText)
/// - vanilla spawn progression and environment conditions mapped onto the 3D macro world
/// - right-click rescue transform into the corresponding town NPC (107/108/124/353/369/588)
/// - savedGoblin/savedWizard/savedMech/savedStylist/savedAngler/savedGolfer world progress flags.
/// </summary>
public static class BoundTownNpcSystem
{
    public readonly record struct BoundNpcVisual(
        string Sprite, int Frames, bool AlwaysAnimate, float AnimationFps,
        int IdleFrame, int WalkStartFrame, int WalkFrameCount);

    private static readonly string[] Order =
    [
        "BoundMechanic", "BoundGoblin", "BoundWizard",
        "WebbedStylist", "SleepingAngler", "GolferRescue",
    ];

    private static readonly Dictionary<string, string> BoundToTown = new()
    {
        ["BoundGoblin"] = "GoblinTinkerer",
        ["BoundWizard"] = "Wizard",
        ["BoundMechanic"] = "Mechanic",
        ["WebbedStylist"] = "Stylist",
        ["SleepingAngler"] = "Angler",
        ["GolferRescue"] = "Golfer",
    };

    private static readonly Dictionary<string, string> TownToBound = new()
    {
        ["GoblinTinkerer"] = "BoundGoblin",
        ["Wizard"] = "BoundWizard",
        ["Mechanic"] = "BoundMechanic",
        ["Stylist"] = "WebbedStylist",
        ["Angler"] = "SleepingAngler",
        ["Golfer"] = "GolferRescue",
    };

    private static readonly Dictionary<string, BoundNpcVisual> Visuals = new()
    {
        // NPC_105/106/123/354 are single-frame vanilla trapped poses. Sleeping Angler (376)
        // uses its 2-frame sleeping loop; Golfer Rescue (589) rests on frame 0 of its 13-frame sheet.
        ["BoundGoblin"] = new("NPC_105", 1, false, 8f, 0, 0, 0),
        ["BoundWizard"] = new("NPC_106", 1, false, 8f, 0, 0, 0),
        ["BoundMechanic"] = new("NPC_123", 1, false, 8f, 0, 0, 0),
        ["WebbedStylist"] = new("NPC_354", 1, false, 8f, 0, 0, 0),
        ["SleepingAngler"] = new("NPC_376", 2, true, 2f, 0, 0, 2),
        ["GolferRescue"] = new("NPC_589", 13, false, 8f, 0, 0, 0),
    };

    public static IReadOnlyList<string> AllBoundTypes => Order;

    public static bool IsBoundType(string? typeId) =>
        !string.IsNullOrEmpty(typeId) && BoundToTown.ContainsKey(typeId);

    public static bool TryGetTownType(string? boundTypeId, out string townTypeId)
    {
        if (!string.IsNullOrEmpty(boundTypeId) && BoundToTown.TryGetValue(boundTypeId, out string? town))
        {
            townTypeId = town;
            return true;
        }
        townTypeId = string.Empty;
        return false;
    }

    public static string? TownTypeFor(string? boundTypeId) =>
        !string.IsNullOrEmpty(boundTypeId) && BoundToTown.TryGetValue(boundTypeId, out string? town) ? town : null;

    public static string? BoundTypeFor(string? typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return null;
        if (BoundToTown.ContainsKey(typeId)) return typeId;
        return TownToBound.TryGetValue(typeId, out string? bound) ? bound : null;
    }

    public static bool TryGetVisual(string? boundTypeId, out BoundNpcVisual visual)
    {
        if (!string.IsNullOrEmpty(boundTypeId) && Visuals.TryGetValue(boundTypeId, out visual))
            return true;
        visual = default;
        return false;
    }

    public static bool IsSiteBoundType(string? typeId) =>
        typeId is "WebbedStylist" or "SleepingAngler" or "GolferRescue";

    public static int RollDenominator(string? typeId) => typeId switch
    {
        "BoundGoblin" => 20,       // vanilla RollLuck(20) after downedGoblins
        "BoundWizard" => 20,       // vanilla RollLuck(20) in Hardmode
        "BoundMechanic" => 5,      // vanilla Main.rand.Next(5) inside the Dungeon spawn branch
        "WebbedStylist" => 8,      // vanilla Main.rand.Next(8) on spider walls
        "SleepingAngler" => 20,    // vanilla Main.rand.Next(20) in ocean/beach tiles
        "GolferRescue" => 20,      // vanilla Main.rand.Next(20) in Underground Desert
        _ => 20,
    };

    public static bool IsProgressMet(Main? main, string? typeId)
    {
        if (main?.Persistence == null || !IsBoundType(typeId)) return false;
        return typeId switch
        {
            "BoundGoblin" => main.Persistence.DownedGoblins,
            "BoundWizard" => main.Persistence.IsHardmode,
            "BoundMechanic" => main.IsBossDefeated("Skeletron"),
            // Stylist only needs the spider cave; Angler/Golfer have no boss gate.
            "WebbedStylist" or "SleepingAngler" or "GolferRescue" => true,
            _ => false,
        };
    }

    public static string SavedFlagName(string? typeId)
    {
        string? bound = BoundTypeFor(typeId);
        return bound switch
        {
            "BoundGoblin" => "savedGoblin",
            "BoundWizard" => "savedWizard",
            "BoundMechanic" => "savedMech",
            "WebbedStylist" => "savedStylist",
            "SleepingAngler" => "savedAngler",
            "GolferRescue" => "savedGolfer",
            _ => string.Empty,
        };
    }

    public static bool IsSaved(WorldPersistence? persistence, string? typeId)
    {
        if (persistence == null) return false;
        string? bound = BoundTypeFor(typeId);
        return bound switch
        {
            "BoundGoblin" => persistence.SavedGoblin,
            "BoundWizard" => persistence.SavedWizard,
            "BoundMechanic" => persistence.SavedMech,
            "WebbedStylist" => persistence.SavedStylist,
            "SleepingAngler" => persistence.SavedAngler,
            "GolferRescue" => persistence.SavedGolfer,
            _ => false,
        };
    }

    public static void MarkSaved(WorldPersistence? persistence, string? typeId)
    {
        if (persistence == null) return;
        string? bound = BoundTypeFor(typeId);
        switch (bound)
        {
            case "BoundGoblin":
                persistence.SavedGoblin = true;
                break;
            case "BoundWizard":
                persistence.SavedWizard = true;
                break;
            case "BoundMechanic":
                persistence.SavedMech = true;
                break;
            case "WebbedStylist":
                persistence.SavedStylist = true;
                break;
            case "SleepingAngler":
                persistence.SavedAngler = true;
                break;
            case "GolferRescue":
                persistence.SavedGolfer = true;
                break;
        }
    }

    public static bool HasActiveBoundNpc(Main? main, string? boundTypeId)
    {
        if (main == null || string.IsNullOrEmpty(boundTypeId)) return false;
        var tree = main.GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion() &&
                !npc.IsDead && npc.TypeId == boundTypeId)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Resolve the vanilla rescue dialogue key. Deterministic single lines for Goblin/Wizard/Mechanic;
    /// original random pools for Webbed Stylist (LegacyDialog 315-318), Sleeping Angler (353-355)
    /// and Golfer Rescue (GolferSpecialText.FirstMeeting1/2).
    /// </summary>
    public static string DialogueKey(string? boundTypeId, int roll = -1)
    {
        int Pick(int count) => roll >= 0 ? ((roll % count) + count) % count : GD.RandRange(0, count - 1);
        return boundTypeId switch
        {
            "BoundGoblin" => "Legacy.LegacyDialog.120",
            "BoundWizard" => "Legacy.LegacyDialog.137",
            "BoundMechanic" => "Legacy.LegacyDialog.156",
            "WebbedStylist" => $"Legacy.LegacyDialog.{315 + Pick(4)}",
            "SleepingAngler" => $"Legacy.LegacyDialog.{353 + Pick(3)}",
            "GolferRescue" => Pick(2) == 0
                ? "Town.GolferSpecialText.FirstMeeting1"
                : "Town.GolferSpecialText.FirstMeeting2",
            _ => string.Empty,
        };
    }

    public static string DialogueText(string? boundTypeId, int roll = -1)
    {
        string key = DialogueKey(boundTypeId, roll);
        if (string.IsNullOrEmpty(key)) return string.Empty;
        string translated = TranslationServer.Translate(key).ToString();
        return translated == key ? string.Empty : translated;
    }

    /// <summary>
    /// Vanilla spawn conditions mapped to the 3D void/height world:
    /// - 105 BoundGoblin: after Goblin Army victory, deeper than the rock layer, above Underworld.
    /// - 106 BoundWizard: Hardmode, deeper than the rock layer, above Underworld.
    /// - 123 BoundMechanic: after Skeletron, depth > rockLayerDepth / 5 (vanilla
    ///   (worldSurface * 4 + rockLayer) / 5), above Underworld.
    /// - 354 WebbedStylist: inside the generated Spider Cave (cobweb/spider cavern mapping).
    /// - 376 Sleeping Angler: Ocean beach/water surface strip (|x| >= OceanStartX).
    /// - 589 Golfer Rescue: Underground Desert antlion cavern around the Desert Pyramid.
    /// </summary>
    public static bool IsLocationValid(Main? main, string? typeId, Vector3 worldPosition)
    {
        if (main?.Terrain == null || !IsBoundType(typeId)) return false;
        Vector3 localVec = main.Terrain.ToLocal(worldPosition);
        int lx = Mathf.FloorToInt(localVec.X);
        int ly = Mathf.FloorToInt(localVec.Y);
        int lz = Mathf.FloorToInt(localVec.Z);
        int surface = BiomeDetector.GetSurfaceHeight(lx, lz);
        int depth = surface - ly;
        int playableSurface = WorldPlan.RemixTerrainActive
            ? BiomeDetector.GetPlayableSurfaceHeight(lx, lz) : surface;
        int playableDepth = playableSurface - ly;
        switch (typeId)
        {
            case "BoundGoblin":
            case "BoundWizard":
                {
                    int rockLayer = WorldFeatures.GetRockLayerDepth(lx, lz);
                    return depth > rockLayer && depth <= 400;
                }
            case "BoundMechanic":
                {
                    int rockLayer = WorldFeatures.GetRockLayerDepth(lx, lz);
                    int minDepth = Math.Max(5, rockLayer / 5);
                    return depth > minDepth && depth <= 400;
                }
            case "WebbedStylist":
                {
                    int dx = lx - WorldFeatures.SpiderCenterX;
                    int dz = lz - WorldFeatures.SpiderCenterZ;
                    return dx * dx + dz * dz <= 12 * 12 &&
                        Math.Abs(ly - WorldFeatures.SpiderCenterY) <= 8;
                }
            case "SleepingAngler":
                {
                    if (!WorldPlan.IsInOceanBandVoxelX(lx)) return false;
                    if (Math.Abs(lz) > WorldPlan.MacroHalfZ + 24) return false;
                    // Remix ocean/beach water sits at the relocated surface band.
                    return playableDepth >= -15 && playableDepth <= 25;
                }
            case "GolferRescue":
                {
                    int dx = lx - WorldFeatures.PyramidCenterX;
                    int dz = lz - WorldFeatures.PyramidCenterZ;
                    int gDepth = main.PyramidSurfaceY - ly;
                    return dx * dx + dz * dz <= 18 * 18 && gDepth >= 62 && gDepth <= 118;
                }
        }
        return false;
    }

    public static bool CanSpawn(Main? main, string? typeId, Vector3 worldPosition, bool bypassConditions = false)
    {
        if (main?.Persistence == null || main.SpawnManager == null || main.Terrain == null ||
            !IsBoundType(typeId))
            return false;
        if (IsSaved(main.Persistence, typeId) || HasActiveBoundNpc(main, typeId))
            return false;
        if (bypassConditions) return true;
        return IsProgressMet(main, typeId) && IsLocationValid(main, typeId, worldPosition);
    }

    public static Vector3 GetSpawnSite(Main? main, string? typeId)
    {
        if (main?.Terrain == null || !IsBoundType(typeId))
            return main?.GlobalPosition ?? Vector3.Zero;
        switch (typeId)
        {
            case "BoundGoblin":
                return main.Terrain.ToGlobal(new Vector3(
                    WorldFeatures.SpiderCenterX - 3 + 0.5f, WorldFeatures.SpiderCenterY - 2.2f,
                    WorldFeatures.SpiderCenterZ + 0.5f));
            case "BoundWizard":
                return main.Terrain.ToGlobal(new Vector3(
                    WorldFeatures.SpiderCenterX + 3 + 0.5f, WorldFeatures.SpiderCenterY - 2.2f,
                    WorldFeatures.SpiderCenterZ + 0.5f));
            case "BoundMechanic":
                return main.Terrain.ToGlobal(new Vector3(
                    WorldFeatures.SpiderCenterX + 0.5f, WorldFeatures.SpiderCenterY - 2.2f,
                    WorldFeatures.SpiderCenterZ - 3 + 0.5f));
            case "WebbedStylist":
                return main.Terrain.ToGlobal(new Vector3(
                    WorldFeatures.SpiderCenterX + 0.5f, WorldFeatures.SpiderCenterY - 2.2f,
                    WorldFeatures.SpiderCenterZ + 0.5f));
            case "SleepingAngler":
                {
                    int ax = WorldPlan.OceanStartX + 6;
                    int surface = BiomeDetector.GetPlayableSurfaceHeight(ax, 0);
                    return main.Terrain.ToGlobal(new Vector3(ax + 0.5f, surface + 2.1f, 0.5f));
                }
            case "GolferRescue":
                {
                    int antCy = main.PyramidSurfaceY - 86;
                    return main.Terrain.ToGlobal(new Vector3(
                        WorldFeatures.PyramidCenterX + 0.5f, antCy + 0.2f,
                        WorldFeatures.PyramidCenterZ + 0.5f));
                }
        }
        return main.Terrain.ToGlobal(new Vector3(
            0.5f, BiomeDetector.GetPlayableSurfaceHeight(0, 0) + 2.1f, 0.5f));
    }

    /// <summary>Find a free floor cell around the player for cavern bound NPC spawn rolls.</summary>
    public static Vector3 PickNearbyCaveSpawnSite(Main? main, string? typeId)
    {
        if (main?.Terrain == null || main.Player == null || !GodotObject.IsInstanceValid(main.Player))
            return GetSpawnSite(main, typeId);
        Vector3 localPlayer = main.Terrain.ToLocal(main.Player.GlobalPosition);
        var baseCell = (Vector3I)localPlayer.Floor();
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return main.Player.GlobalPosition;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            int distance = GD.RandRange(10, 20);
            int tx = baseCell.X + Mathf.RoundToInt(Mathf.Cos(angle) * distance);
            int tz = baseCell.Z + Mathf.RoundToInt(Mathf.Sin(angle) * distance);
            for (int dy = -8; dy <= 8; dy++)
            {
                var cell = new Vector3I(tx, baseCell.Y + dy, tz);
                if (!IsFloorAir(tool, cell)) continue;
                Vector3 candidate = main.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y + 0.1f, cell.Z + 0.5f));
                if (IsLocationValid(main, typeId, candidate)) return candidate;
            }
        }
        for (int radius = 0; radius <= 3; radius++)
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        var cell = baseCell + new Vector3I(dx, dy, dz);
                        if (!IsFloorAir(tool, cell)) continue;
                        Vector3 candidate = main.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y + 0.1f, cell.Z + 0.5f));
                        if (IsLocationValid(main, typeId, candidate)) return candidate;
                    }
        return GetSpawnSite(main, typeId);
    }

    private static bool IsFloorAir(VoxelTool tool, Vector3I cell) =>
        tool.GetVoxel(cell) == 0 &&
        tool.GetVoxel(cell + Vector3I.Up) == 0 &&
        tool.GetVoxel(cell + Vector3I.Down) != 0;
}
