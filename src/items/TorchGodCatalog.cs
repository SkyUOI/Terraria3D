using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.8.5 Torch God / biome torch constants:
/// TorchID.cs style indices (0 Torch, 7 Demon, 9 Ice, 13 Bone, 16 Desert,
/// 18 Corrupt, 19 Crimson, 20 Hallowed, 21 Jungle, 22 Mushroom, 23 Shimmer),
/// Item IDs for the matching item sprites, torch light colors and the
/// HostileProjectileDamageMultiplier 40-damage torch flame.
/// </summary>
public static class TorchGodCatalog
{
    public const int StyleTorch = 0;
    public const int StyleDemon = 7;
    public const int StyleIce = 9;
    public const int StyleBone = 13;
    public const int StyleDesert = 16;
    public const int StyleCorrupt = 18;
    public const int StyleCrimson = 19;
    public const int StyleHallowed = 20;
    public const int StyleJungle = 21;
    public const int StyleMushroom = 22;
    public const int StyleShimmer = 23;

    public const float TorchBaseDamage = 40f;

    /// <summary>Vanilla Item.cs IDs whose icons represent each placed torch style.</summary>
    public static string StyleItemId(int style) => style switch
    {
        StyleDemon => "DemonTorch",
        StyleIce => "IceTorch",
        StyleBone => "BoneTorch",
        StyleDesert => "DesertTorch",
        StyleCorrupt => "CorruptTorch",
        StyleCrimson => "CrimsonTorch",
        StyleHallowed => "HallowedTorch",
        StyleJungle => "JungleTorch",
        StyleMushroom => "MushroomTorch",
        StyleShimmer => "ShimmerTorch",
        _ => "Torch",
    };

    /// <summary>Vanilla TorchID.cs TorchColor values used by the tile light scanner.</summary>
    public static Color StyleLightColor(int style) => style switch
    {
        StyleDemon => new Color(0.72f, 0.3f, 0.72f),
        StyleIce => new Color(0.75f, 0.85f, 1.4f),
        StyleBone => new Color(0.95f, 0.75f, 1.3f),
        StyleDesert => new Color(1.4f, 0.85f, 0.55f),
        StyleCorrupt => new Color(0.95f, 0.4f, 1.4f),
        StyleCrimson => new Color(1.4f, 0.7f, 0.5f),
        StyleHallowed => new Color(1.25f, 0.6f, 1.2f),
        StyleJungle => new Color(0.75f, 1.45f, 0.9f),
        StyleMushroom => new Color(0.3f, 0.78f, 1.2f),
        StyleShimmer => new Color(0.9f, 0.65f, 1.1f),
        _ => new Color(1f, 0.95f, 0.8f),
    };

    /// <summary>Emissive dust/flame color for Torch God projectile 949 of each torch style.</summary>
    public static Color StyleFlameColor(int style) => style switch
    {
        StyleDemon => new Color(0.86f, 0.42f, 1f),
        StyleIce => new Color(0.55f, 0.82f, 1f),
        StyleBone => new Color(0.86f, 0.82f, 1f),
        StyleDesert => new Color(1f, 0.72f, 0.34f),
        StyleCorrupt => new Color(0.78f, 0.45f, 1f),
        StyleCrimson => new Color(1f, 0.46f, 0.3f),
        StyleHallowed => new Color(1f, 0.62f, 0.9f),
        StyleJungle => new Color(0.56f, 1f, 0.62f),
        StyleMushroom => new Color(0.42f, 0.76f, 1f),
        StyleShimmer => new Color(1f, 0.72f, 0.94f),
        _ => new Color(1f, 0.72f, 0.25f),
    };

    /// <summary>Vanilla Player.BiomeTorchPlaceStyle biome mapping (Forest keeps standard Torch 0).</summary>
    public static int StyleForBiome(string biome) => biome switch
    {
        "Snow" => StyleIce,
        "Desert" => StyleDesert,
        "Jungle" => StyleJungle,
        "Corruption" => StyleCorrupt,
        "Crimson" => StyleCrimson,
        "Hallow" => StyleHallowed,
        "Aether" => StyleShimmer,
        _ => StyleTorch,
    };

    /// <summary>
    /// Resolve the biome torch style at a world position. Underworld maps to Demon Torch
    /// (vanilla BiomeTorchPlaceStyle priority before biome checks), then the runtime biome
    /// block scan selects Ice/Desert/Jungle/evil/Hallow/Aether torches.
    /// </summary>
    public static int ResolveBiomeStyle(Main? main, Vector3 worldPos)
    {
        if (main?.Terrain == null) return StyleTorch;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        var voxel = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        int surface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        if (BiomeDetector.GetDepthLayer(voxel.Y, surface) == DepthLayer.Underworld)
            return StyleDemon;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return StyleTorch;
        return StyleForBiome(BiomeDetector.GetBiome(voxel, tool));
    }

    /// <summary>Vanilla HostileProjectileDamageMultiplier: Journey 0.5, Classic 1, Expert 2, Master 3.</summary>
    public static float DamageMultiplierForDifficulty(string? difficulty) => difficulty switch
    {
        "Journey" => 0.5f,
        "Expert" => 2f,
        "Master" or "Legendary" => 3f,
        _ => 1f,
    };

    /// <summary>Vanilla TorchAttack damage: (int)(40f * HostileProjectileDamageMultiplier.Sample(difficulty)).</summary>
    public static int TorchDamageForDifficulty(string? difficulty) =>
        (int)(TorchBaseDamage * DamageMultiplierForDifficulty(difficulty));
}
