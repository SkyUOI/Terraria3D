using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Metadata and item mapping for the vanilla Teleportation Pylon families.</summary>
public static class PylonTypes
{
    public static readonly string[] All = ["Purity", "Jungle", "Desert", "Snow", "Hallow", "Underground"];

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
        "Desert" => "Desert",
        "Snow" => "Snow",
        "Hallow" => "Hallow",
        "Underground" => "Underground",
        _ => string.Empty,
    };

    public static bool RequiresNpcs(string type) => type != "Victory";

    public static Color CrystalColor(string type) => type switch
    {
        "Purity" => new Color(0.18f, 0.95f, 0.45f),
        "Jungle" => new Color(0.70f, 0.90f, 0.16f),
        "Desert" => new Color(1.00f, 0.58f, 0.14f),
        "Snow" => new Color(0.55f, 0.82f, 1.00f),
        "Hallow" => new Color(0.78f, 0.42f, 1.00f),
        "Underground" => new Color(0.35f, 0.47f, 0.90f),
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
    public string ItemId => PylonTypes.ItemIdFor(PylonType);
    public string DisplayName => ItemArt.Name(ItemId);

    private Node3D? _crystal;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_pylon");
        BuildModel();
    }

    private void BuildModel()
    {
        Color color = PylonTypes.CrystalColor(PylonType);
        var model = new Node3D { Name = "PylonModel" };
        AddChild(model);

        var baseMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.23f, 0.26f, 0.36f),
            Roughness = 0.65f,
            Metallic = 0.25f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        var trimMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.48f, 0.52f, 0.64f),
            Roughness = 0.45f,
            Metallic = 0.35f,
        };
        var glowMat = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 0.2f,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.9f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };

        model.AddChild(new MeshInstance3D
        {
            Name = "PylonBase",
            Mesh = new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.46f, Height = 0.18f, RadialSegments = 8 },
            MaterialOverride = baseMat,
            Position = new Vector3(0f, 0.09f, 0f),
        });
        model.AddChild(new MeshInstance3D
        {
            Name = "PylonPillar",
            Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.62f, 0.24f) },
            MaterialOverride = baseMat,
            Position = new Vector3(0f, 0.49f, 0f),
        });
        model.AddChild(new MeshInstance3D
        {
            Name = "PylonTrim",
            Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.08f, 0.36f) },
            MaterialOverride = trimMat,
            Position = new Vector3(0f, 0.82f, 0f),
        });

        _crystal = new Node3D { Name = "PylonCrystalPivot", Position = new Vector3(0f, 1.22f, 0f) };
        model.AddChild(_crystal);
        var lower = new MeshInstance3D
        {
            Name = "PylonCrystalLower",
            Mesh = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.02f, Height = 0.46f, RadialSegments = 4 },
            MaterialOverride = glowMat,
            Position = new Vector3(0f, 0.23f, 0f),
        };
        var upper = new MeshInstance3D
        {
            Name = "PylonCrystalUpper",
            Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.32f, Height = 0.52f, RadialSegments = 4 },
            MaterialOverride = glowMat,
            Position = new Vector3(0f, 0.72f, 0f),
        };
        _crystal.AddChild(lower);
        _crystal.AddChild(upper);

        // Small floating shards hint at the vanilla pylon's orbiting crystal motes.
        for (int i = 0; i < 3; i++)
        {
            float angle = i * Mathf.Tau / 3f;
            model.AddChild(new MeshInstance3D
            {
                Name = $"PylonMote_{i}",
                Mesh = new BoxMesh { Size = Vector3.One * 0.09f },
                MaterialOverride = glowMat,
                Position = new Vector3(Mathf.Cos(angle) * 0.44f, 1.05f + i * 0.18f, Mathf.Sin(angle) * 0.44f),
                RotationDegrees = new Vector3(0f, Mathf.RadToDeg(angle), 45f),
            });
        }

        model.AddChild(new OmniLight3D
        {
            Name = "PylonGlow",
            LightColor = color,
            LightEnergy = 1.6f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
            Position = new Vector3(0f, 1.15f, 0f),
        });
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_crystal != null)
            _crystal.RotateY((float)delta * 0.9f);
    }
}

/// <summary>
/// Terraria 1.4.8.5 Pylon teleport validation (TeleportPylonsSystem.HandleTeleportRequest):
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

    public static string DetectRuntimeBiome(Main main, Vector3 worldPosition)
    {
        if (main.Terrain == null) return "Forest";
        try
        {
            var voxel = (Vector3I)main.Terrain.ToLocal(worldPosition).Floor();
            using var tool = main.Terrain.GetVoxelTool();
            return tool == null ? "Forest" : BiomeDetector.GetBiome(voxel, tool);
        }
        catch
        {
            return "Forest";
        }
    }

    public static bool AcceptsBiome(Main main, PlacedPylon pylon)
    {
        string type = pylon.PylonType;
        if (type == "Victory") return true;
        if (main?.Terrain == null) return false;
        Vector3I voxel = pylon.VoxelPos;
        int surface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        if (type == "Underground")
            return voxel.Y <= surface - 6;
        string biome = DetectRuntimeBiome(main, pylon.GlobalPosition);
        return type switch
        {
            "Purity" => biome == "Forest" && voxel.Y >= surface - 5,
            "Jungle" => biome == "Jungle",
            "Desert" => biome == "Desert",
            "Snow" => biome == "Snow",
            "Hallow" => biome == "Hallow",
            _ => false,
        };
    }

    public static string ValidateTeleport(Main? main, Player? player, PlacedPylon? destination)
    {
        if (main == null || player == null || destination == null) return ErrNotNear;
        var near = FindNearestPylon(player, InteractionRange);
        if (near == null) return ErrNotNear;
        if (HasActiveBoss(main)) return ErrDanger;
        int destinationNeed = PylonTypes.RequiresNpcs(destination.PylonType) ? 2 : 0;
        if (CountResidentsNear(main, destination) < destinationNeed) return ErrNotEnoughNpcs;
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
        SoundManager.Play("Item6", -4f, 0.04f);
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
