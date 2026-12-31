using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Metadata and item mapping for the vanilla Teleportation Pylon families.</summary>
public static class PylonTypes
{
    // Vanilla TeleportPylonType order (Tiles_597 styles 0..10 / Extra_182 frames 0..10):
    // SurfacePurity, Jungle, Hallow, Underground, Beach, Desert, Snow, GlowingMushroom,
    // Victory, Underworld, Shimmer.
    public static readonly string[] All =
        ["Purity", "Jungle", "Hallow", "Underground", "Ocean", "Desert", "Snow", "Mushroom", "Victory", "Underworld", "Shimmer"];

    public static string ItemIdFor(string type) => "TeleportationPylon" + type;

    public static string? TypeForItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !itemId.StartsWith("TeleportationPylon", System.StringComparison.Ordinal))
            return null;
        string suffix = itemId.Substring("TeleportationPylon".Length);
        foreach (string type in All)
        {
            if (type == suffix) return type;
        }
        return null;
    }

    public static string RequiredBiome(string type) => type switch
    {
        "Purity" => "Forest",
        "Jungle" => "Jungle",
        "Hallow" => "Hallow",
        "Underground" => "NormalUnderground",
        "Ocean" => "Ocean",
        "Desert" => "Desert",
        "Snow" => "Snow",
        "Mushroom" => "Mushroom",
        "Underworld" => "Underworld",
        "Shimmer" => "Aether",
        _ => string.Empty,
    };

    public static bool RequiresNpcs(string type) => type != "Victory";

    /// <summary>Vanilla Extra_182 11x1 pylon map icon frame (TeleportPylonType order).</summary>
    public static int MapStyleIndex(string type) => type switch
    {
        "Jungle" => 1,
        "Hallow" => 2,
        "Underground" => 3,
        "Ocean" => 4,
        "Desert" => 5,
        "Snow" => 6,
        "Mushroom" => 7,
        "Victory" => 8,
        "Underworld" => 9,
        "Shimmer" => 10,
        _ => 0,
    };

    public static Color CrystalColor(string type) => type switch
    {
        "Purity" => new Color(0.18f, 0.95f, 0.45f),
        "Jungle" => new Color(0.70f, 0.90f, 0.16f),
        "Desert" => new Color(1.00f, 0.58f, 0.14f),
        "Snow" => new Color(0.55f, 0.82f, 1.00f),
        "Hallow" => new Color(0.78f, 0.42f, 1.00f),
        "Underground" => new Color(0.35f, 0.47f, 0.90f),
        "Ocean" => new Color(0.20f, 0.72f, 0.95f),
        "Mushroom" => new Color(0.38f, 0.44f, 0.98f),
        "Victory" => new Color(1.00f, 0.85f, 0.25f),
        "Underworld" => new Color(1.00f, 0.32f, 0.16f),
        "Shimmer" => new Color(0.86f, 0.45f, 1.00f),
        _ => new Color(0.4f, 0.8f, 0.7f),
    };
}

/// <summary>
/// A placed Teleportation Pylon rendered as a real 3D pedestal + glowing crystal (no billboard
/// sprite), with persistent crystal color matching the vanilla pylon family.
/// </summary>
public partial class PlacedPylon : Node3D
{
    public string PylonType { get; set; } = "Purity";
    public Vector3I VoxelPos { get; set; }
    public bool IsNetworkProxy { get; set; }
    public string ItemId => PylonTypes.ItemIdFor(PylonType);
    public string DisplayName => ItemArt.Name(ItemId);

    private Node3D? _crystal;

    /// <summary>
    /// Vanilla TileObjectData tile 597 (Style3x4) requires a valid bottom anchor and
    /// TETeleportationPylon.PlacementPreviewHook_CheckIfCanPlace rejects duplicate
    /// families. The 3-column vanilla floor check maps to the 3D anchor cell below.
    /// </summary>
    internal static bool CanPlaceAt(Main main, Vector3I voxelPos, string pylonType)
    {
        if (main?.Terrain == null || string.IsNullOrEmpty(pylonType)) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null || tool.GetVoxel(voxelPos) != 0) return false;
        if (PylonNetwork.HasPylonOfType(main, pylonType)) return false;
        if (PylonAt(main, voxelPos) != null) return false;
        if (!PlacedHouseItem.SupportsFloorAnchor(main, voxelPos + Vector3I.Down)) return false;
        return true;
    }

    private static PlacedPylon? PylonAt(Main main, Vector3I voxelPos)
    {
        if (main?.GetTree() == null) return null;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is PlacedPylon pylon && GodotObject.IsInstanceValid(pylon) &&
                !pylon.IsQueuedForDeletion() && pylon.GetParent() == main &&
                pylon.VoxelPos == voxelPos) return pylon;
        }
        return null;
    }

    /// <summary>
    /// Vanilla TETeleportationPylon.Framing_CheckTile support-loss framing: when the
    /// floor support below a pylon is removed/replaced without a valid anchor, the
    /// pylon is destroyed and drops its item. The vanilla 3-column floor check maps
    /// to the pylon's single 3D anchor cell below.
    /// </summary>
    internal static void SupportChanged(Main main, Vector3I cell)
    {
        if (main?.Terrain == null) return;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon) ||
                pylon.IsQueuedForDeletion() || pylon.GetParent() != main) continue;
            if (pylon.VoxelPos != cell + Vector3I.Up) continue;
            if (PlacedHouseItem.SupportsFloorAnchor(main, cell)) continue;
            pylon.TakePylon(main);
            return;
        }
    }

    /// <summary>
    /// Host/local reclaim of a placed pylon; clients submit a host-authoritative
    /// remove request and wait for the broadcast before freeing their mirror.
    /// </summary>
    internal bool TakePylon(Main main)
    {
        if (IsQueuedForDeletion()) return false;
        main.MiningSystem?.ClearFurnitureDamage(VoxelPos, ItemId);
        var net = main.Network;
        if (net is { SessionActive: true, IsClient: true })
            return net.RequestPylonRemove(VoxelPos);
        if (main.SpawnManager.SpawnDroppedItem(ItemId, 1,
                GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f)) == null)
            return false;
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostPylonRemoved(VoxelPos);
        QueueFree();
        return true;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_pylon");
        if (GetParent() is Main pylonMain)
            pylonMain.SpatialIndex.RegisterPylon(this);
        BuildModel();
    }

    public override void _ExitTree()
    {
        if (GetParent() is Main pylonMain)
            pylonMain.SpatialIndex.UnregisterPylon(this);
        base._ExitTree();
    }

    private StandardMaterial3D? _facets;
    private double _seconds;
    private int _style;

    private static Node3D LoadPart(string name, StandardMaterial3D material)
    {
        var part = LocalAssets.Scene($"res://src/pylons/{name}.glb")!.Instantiate<Node3D>();
        // Each Blender export contains a single mesh under its glTF root.
        part.GetChild<MeshInstance3D>(0).MaterialOverride = material;
        return part;
    }

    private void BuildModel()
    {
        // TeleportPylonType order differs from the inventory list.
        _style = PylonTypes.MapStyleIndex(PylonType);
        var model = new Node3D { Name = "PylonModel" };
        AddChild(model);
        model.AddChild(LoadPart(PylonType, new StandardMaterial3D
        {
            AlbedoTexture = LocalAssets.Image("Tiles_597"),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        }));

        _crystal = new Node3D { Name = "PylonCrystalPivot" };
        model.AddChild(_crystal);
        var atlas = LocalAssets.Image("Extra_181");
        _facets = new StandardMaterial3D
        {
            AlbedoTexture = atlas,
            EmissionEnabled = true,
            EmissionTexture = atlas,
            Emission = Colors.Black,
            EmissionEnergyMultiplier = 0.7f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        _crystal.AddChild(LoadPart("Crystal", _facets));
        _crystal.AddChild(new OmniLight3D
        {
            Name = "PylonGlow",
            LightColor = PylonTypes.CrystalColor(PylonType),
            LightEnergy = 0.35f,
            OmniRange = 2f,
        });
        UpdateCrystal();
    }

    public override void _Process(double delta)
    {
        _seconds += delta;
        UpdateCrystal();
    }

    private void UpdateCrystal()
    {
        if (_crystal == null || _facets == null) return;
        // TileDrawing.DrawTeleportationPylons, measured upward from the floor.
        float wave = Mathf.Sin((float)(_seconds % 5) * Mathf.Tau / 5);
        _crystal.Position = Vector3.Up * ((40 + 4 * wave) * Constants.BlockSize / 16);
        int frame = (((int)(_seconds * 60) + VoxelPos.X + VoxelPos.Y) & 63) / 8;
        _facets.Uv1Offset = new Vector3(_style / 14f, frame / 8f, 0);
    }
}

/// <summary>
/// Terraria 1.4.6.2 Pylon teleport validation (TeleportPylonsSystem.HandleTeleportRequest):
/// player must stand near a pylon, both source and destination need two housed town NPCs
/// and the destination must match its biome. Error keys reuse the vanilla localization keys.
/// </summary>
public static class PylonNetwork
{
    public const float InteractionRange = 5.5f;
    // SceneMetrics.ZoneScanSize is ~169×124 tiles; half extents converted to 0.5-unit voxels.
    public const float ResidentRadiusXZ = 42f;
    public const float ResidentRadiusY = 31f;
    public const float ResidentHomeLimit = 50f;

    public const string ErrNotNear = "Main.Net.CannotTeleportToPylonBecausePlayerIsNotNearAPylon";
    public const string ErrNotEnoughNpcs = "Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCs";
    public const string ErrNotEnoughNpcsAtCurrent = "Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCsAtCurrentPylon";
    public const string ErrBiome = "Main.Net.CannotTeleportToPylonBecauseNotMeetingBiomeRequirements";
    public const string ErrDanger = "Main.Net.CannotTeleportToPylonBecauseThereIsDanger";

    public static PlacedPylon? FindNearestPylon(Player? player, float maxDistance = InteractionRange)
    {
        if (player == null || !GodotObject.IsInstanceValid(player) || !player.IsInsideTree()) return null;
        PlacedPylon? best = null;
        float bestDistance = maxDistance;
        foreach (Node node in player.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon)) continue;
            float distance = pylon.GlobalPosition.DistanceTo(player.GlobalPosition);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = pylon;
            }
        }
        return best;
    }

    public static List<PlacedPylon> GetPylons(Node context)
    {
        var result = new List<PlacedPylon>();
        if (!context.IsInsideTree()) return result;
        foreach (Node node in context.GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is PlacedPylon pylon && GodotObject.IsInstanceValid(pylon))
                result.Add(pylon);
        }
        return result;
    }

    public static bool HasPylonOfType(Node context, string type)
    {
        foreach (var pylon in GetPylons(context))
            if (pylon.PylonType == type) return true;
        return false;
    }

    public static int CountResidentsNear(Main? main, PlacedPylon pylon)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree()) return 0;
        int count = 0;
        Vector3 center = pylon.GlobalPosition;
        foreach (Node node in main.GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead || !npc.HasMovedIn) continue;
            Vector3 home = npc.HomePosition == Vector3.Zero ? npc.GlobalPosition : npc.HomePosition;
            if (home.DistanceTo(npc.GlobalPosition) > ResidentHomeLimit) continue;
            float dx = home.X - center.X;
            float dz = home.Z - center.Z;
            if (dx * dx + dz * dz > ResidentRadiusXZ * ResidentRadiusXZ) continue;
            if (Mathf.Abs(home.Y - center.Y) > ResidentRadiusY) continue;
            count++;
        }
        return count;
    }

    public const string ErrTemple = "Main.Net.CannotTeleportToPylonBecauseAccessingLihzahrdTempleEarly";

    // Vanilla SceneMetrics / Main.worldSurface mapping. Project world Y grows upward
    // while Terraria's Y grows downward, so vanilla above-surface tests invert.
    public static int WorldSurfaceY => BiomeDetector.GetPlayableSurfaceHeight(0, 0);
    public const int UnderworldDepthFromSurface = 400;

    public static Vector3I CellOf(Main main, PlacedPylon pylon)
    {
        if (pylon.VoxelPos != Vector3I.Zero || main.Terrain == null) return pylon.VoxelPos;
        return (Vector3I)main.Terrain.ToLocal(pylon.GlobalPosition).Floor();
    }

    public static string DetectRuntimeBiome(Main main, Vector3I cell)
    {
        if (main?.Terrain == null) return "Forest";
        try
        {
            using var tool = main.Terrain.GetVoxelTool();
            return tool == null ? "Forest" : BiomeDetector.GetBiome(cell, tool);
        }
        catch
        {
            return "Forest";
        }
    }

    public static string DetectRuntimeBiome(Main main, Vector3 worldPosition)
    {
        if (main?.Terrain == null) return "Forest";
        try
        {
            var cell = (Vector3I)main.Terrain.ToLocal(worldPosition).Floor();
            return DetectRuntimeBiome(main, cell);
        }
        catch
        {
            return "Forest";
        }
    }

    /// <summary>
    /// Vanilla TeleportPylonsSystem.DoesPylonAcceptTeleportation for all 11 pylon families:
    /// SurfacePurity (surface Forest away from the ocean/other biomes), Jungle/Hallow/Snow/Desert,
    /// Beach (ocean band between 35% height and world surface), GlowingMushroom, Underground
    /// (at/below world surface), Victory (anywhere), Underworld (depth &gt; 400) and Shimmer (Aether).
    /// </summary>
    public static bool AcceptsBiome(Main main, PlacedPylon pylon)
    {
        if (main == null || pylon == null) return false;
        string type = pylon.PylonType;
        if (type == "Victory") return true;
        if (main.Terrain == null) return false;
        Vector3I cell = CellOf(main, pylon);
        int surfaceY = WorldSurfaceY;
        switch (type)
        {
            case "Purity":
                if (cell.Y < surfaceY) return false;
                if (WorldPlan.IsInOceanBandVoxelX(cell.X)) return false;
                return DetectRuntimeBiome(main, cell) == "Forest";
            case "Jungle":
                return DetectRuntimeBiome(main, cell) == "Jungle";
            case "Hallow":
                return DetectRuntimeBiome(main, cell) == "Hallow";
            case "Snow":
                return DetectRuntimeBiome(main, cell) == "Snow";
            case "Desert":
                return DetectRuntimeBiome(main, cell) == "Desert";
            case "Ocean":
                if (WorldPlan.RemixTerrainActive)
                    return WorldPlan.IsInOceanBandVoxelX(cell.X) &&
                        DetectRuntimeBiome(main, cell) == "Ocean";
                return WorldPlan.IsInOceanBandVoxelX(cell.X) &&
                    cell.Y >= Mathf.RoundToInt(surfaceY * 0.35f) && cell.Y <= surfaceY;
            case "Mushroom":
                return DetectRuntimeBiome(main, cell) == "Mushroom";
            case "Underground":
                // Vanilla PositionInTiles.Y >= Main.worldSurface (Y-down) -> Y-up <= surface.
                return cell.Y <= surfaceY;
            case "Underworld":
                if (WorldPlan.RemixTerrainActive)
                    return BiomeDetector.GetDepthLayerAt(cell.X, cell.Y, cell.Z) == DepthLayer.Underworld;
                return surfaceY - cell.Y > UnderworldDepthFromSurface;
            case "Shimmer":
                return DetectRuntimeBiome(main, cell) == "Aether";
            default:
                return false;
        }
    }

    /// <summary>
    /// 3D mapping of vanilla HandleTeleportRequest's Lihzahrd Temple early-access guard
    /// (wall == 87 below worldSurface before Plantera): blocks pylons inside the carved
    /// Jungle Temple interior until Plantera is defeated.
    /// </summary>
    public static bool IsInsideLihzahrdTemple(Main main, PlacedPylon pylon)
    {
        if (main == null || pylon == null) return false;
        Vector3I cell = CellOf(main, pylon);
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ, top = WorldFeatures.TempleTopY;
        if (Math.Abs(cell.X - cx) > 14 || Math.Abs(cell.Z - cz) > 14) return false;
        return cell.Y <= top - 5 && cell.Y >= top - 34;
    }

    public static string ValidateTeleport(Main? main, Player? player, PlacedPylon? destination)
    {
        if (main == null || player == null || destination == null) return ErrNotNear;
        var near = FindNearestPylon(player, InteractionRange);
        if (near == null) return ErrNotNear;
        if (HasActiveBoss(main)) return ErrDanger;
        int destinationNeed = PylonTypes.RequiresNpcs(destination.PylonType) ? 2 : 0;
        if (CountResidentsNear(main, destination) < destinationNeed) return ErrNotEnoughNpcs;
        if (!main.IsBossDefeated("Plantera") && IsInsideLihzahrdTemple(main, destination)) return ErrTemple;
        if (!AcceptsBiome(main, destination)) return ErrBiome;

        bool anyNear = false;
        bool anyNpcEnough = false;
        bool currentOk = false;
        foreach (var pylon in GetPylons(main))
        {
            if (pylon.GlobalPosition.DistanceTo(player.GlobalPosition) > InteractionRange) continue;
            anyNear = true;
            int need = PylonTypes.RequiresNpcs(pylon.PylonType) ? 2 : 0;
            bool npcOk = CountResidentsNear(main, pylon) >= need;
            bool biomeOk = AcceptsBiome(main, pylon);
            if (npcOk) anyNpcEnough = true;
            if (npcOk && biomeOk)
            {
                currentOk = true;
                break;
            }
        }
        if (!anyNear) return ErrNotNear;
        if (!currentOk)
            return anyNpcEnough ? ErrBiome : ErrNotEnoughNpcsAtCurrent;
        return string.Empty;
    }

    public static bool TryTeleport(Main? main, Player? player, PlacedPylon? destination, out string errorKey)
    {
        errorKey = ValidateTeleport(main, player, destination);
        if (!string.IsNullOrEmpty(errorKey)) return false;
        if (player == null || destination == null) return false;
        player.GlobalPosition = destination.GlobalPosition + Vector3.Up * 1.1f;
        player.Velocity = Vector3.Zero;
        SoundManager.PlayLegacyNamedCue("Item_6");
        return true;
    }

    private static bool HasActiveBoss(Main main)
    {
        if (!main.IsInsideTree()) return false;
        foreach (Node node in main.GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead)
                return true;
        }
        return false;
    }
}
