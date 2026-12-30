using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 TorchID / Torch God / biome torch catalog:
/// all 24 TorchID.cs style indices (0..23), item ID mappings, water/lava survival rules
/// (ItemID.Sets.WaterTorches / TileObjectData sub-tiles 8, 11, 17), static and animated
/// TorchID.TorchColor values (including Demon, Rainbow and Shimmer dynamic colors),
/// flame/ember colors, and HostileProjectileDamageMultiplier 40-damage Torch God attacks.
/// </summary>
public static class TorchGodCatalog
{
    public const int TorchStyleCount = 24;

    public const int StyleTorch = 0;
    public const int StyleBlue = 1;
    public const int StyleRed = 2;
    public const int StyleGreen = 3;
    public const int StylePurple = 4;
    public const int StyleWhite = 5;
    public const int StyleYellow = 6;
    public const int StyleDemon = 7;
    public const int StyleCursed = 8;
    public const int StyleIce = 9;
    public const int StyleOrange = 10;
    public const int StyleIchor = 11;
    public const int StyleUltraBright = 12;
    public const int StyleBone = 13;
    public const int StyleRainbow = 14;
    public const int StylePink = 15;
    public const int StyleDesert = 16;
    public const int StyleCoral = 17;
    public const int StyleCorrupt = 18;
    public const int StyleCrimson = 19;
    public const int StyleHallowed = 20;
    public const int StyleJungle = 21;
    public const int StyleMushroom = 22;
    public const int StyleShimmer = 23;

    public const float TorchBaseDamage = 40f;

    /// <summary>Vanilla Item.cs IDs corresponding to every Tile 4 TorchID style (0..23).</summary>
    public static string StyleItemId(int style) => style switch
    {
        StyleBlue => "BlueTorch",
        StyleRed => "RedTorch",
        StyleGreen => "GreenTorch",
        StylePurple => "PurpleTorch",
        StyleWhite => "WhiteTorch",
        StyleYellow => "YellowTorch",
        StyleDemon => "DemonTorch",
        StyleCursed => "CursedTorch",
        StyleIce => "IceTorch",
        StyleOrange => "OrangeTorch",
        StyleIchor => "IchorTorch",
        StyleUltraBright => "UltrabrightTorch",
        StyleBone => "BoneTorch",
        StyleRainbow => "RainbowTorch",
        StylePink => "PinkTorch",
        StyleDesert => "DesertTorch",
        StyleCoral => "CoralTorch",
        StyleCorrupt => "CorruptTorch",
        StyleCrimson => "CrimsonTorch",
        StyleHallowed => "HallowedTorch",
        StyleJungle => "JungleTorch",
        StyleMushroom => "MushroomTorch",
        StyleShimmer => "ShimmerTorch",
        _ => "Torch",
    };

    /// <summary>Map any registered vanilla torch item ID back to its Tile 4 style (0..23).</summary>
    public static bool TryGetStyleFromItemId(string? itemId, out int style)
    {
        switch (itemId)
        {
            case "Torch": style = StyleTorch; return true;
            case "BlueTorch": style = StyleBlue; return true;
            case "RedTorch": style = StyleRed; return true;
            case "GreenTorch": style = StyleGreen; return true;
            case "PurpleTorch": style = StylePurple; return true;
            case "WhiteTorch": style = StyleWhite; return true;
            case "YellowTorch": style = StyleYellow; return true;
            case "DemonTorch": style = StyleDemon; return true;
            case "CursedTorch": style = StyleCursed; return true;
            case "IceTorch": style = StyleIce; return true;
            case "OrangeTorch": style = StyleOrange; return true;
            case "IchorTorch": style = StyleIchor; return true;
            case "UltrabrightTorch": style = StyleUltraBright; return true;
            case "BoneTorch": style = StyleBone; return true;
            case "RainbowTorch": style = StyleRainbow; return true;
            case "PinkTorch": style = StylePink; return true;
            case "DesertTorch": style = StyleDesert; return true;
            case "CoralTorch": style = StyleCoral; return true;
            case "CorruptTorch": style = StyleCorrupt; return true;
            case "CrimsonTorch": style = StyleCrimson; return true;
            case "HallowedTorch": style = StyleHallowed; return true;
            case "JungleTorch": style = StyleJungle; return true;
            case "MushroomTorch": style = StyleMushroom; return true;
            case "ShimmerTorch":
            case "AetherTorch":
                style = StyleShimmer; return true;
            default:
                style = -1;
                return false;
        }
    }

    public static bool IsTorchItem(string? itemId) => TryGetStyleFromItemId(itemId, out _);

    /// <summary>
    /// Vanilla ItemID.Sets.WaterTorches (523 Cursed, 1333 Ichor, 4384 Coral) and TileObjectData
    /// sub-tiles 8, 11, 17 (WaterDeath = false, LavaDeath = false, WaterPlacement/LavaPlacement = Allowed).
    /// </summary>
    public static bool IsWaterTorch(int style) =>
        style is StyleCursed or StyleIchor or StyleCoral;

    public static bool IsWaterTorchItem(string? itemId) =>
        TryGetStyleFromItemId(itemId, out int style) && IsWaterTorch(style);

    /// <summary>Vanilla TorchID.Sets.IsABiomeTorch (0, 7, 9, 13, 16, 18, 19, 20, 21, 22, 23).</summary>
    public static bool IsBiomeTorch(int style) => style is
        StyleTorch or StyleDemon or StyleIce or StyleBone or StyleDesert or
        StyleCorrupt or StyleCrimson or StyleHallowed or StyleJungle or StyleMushroom or StyleShimmer;

    /// <summary>Styles whose light and flame tint animate over time in vanilla TorchID.cs.</summary>
    public static bool IsDynamicColorStyle(int style) =>
        style is StyleDemon or StyleRainbow or StyleShimmer;

    /// <summary>Vanilla TorchID.cs base TorchColor values used by the tile light scanner.</summary>
    public static Color StyleLightColor(int style) => style switch
    {
        StyleBlue => new Color(0f, 0.1f, 1.3f),
        StyleRed => new Color(1f, 0.1f, 0.1f),
        StyleGreen => new Color(0f, 1f, 0.1f),
        StylePurple => new Color(0.9f, 0f, 0.9f),
        StyleWhite => new Color(1.4f, 1.4f, 1.4f),
        StyleYellow => new Color(0.9f, 0.9f, 0f),
        StyleDemon => new Color(0.72f, 0.3f, 0.72f),
        StyleCursed => new Color(1f, 1.6f, 0.5f),
        StyleIce => new Color(0.75f, 0.85f, 1.4f),
        StyleOrange => new Color(1f, 0.5f, 0f),
        StyleIchor => new Color(1.4f, 1.4f, 0.7f),
        StyleUltraBright => new Color(0.75f, 1.35f, 1.5f),
        StyleBone => new Color(0.95f, 0.75f, 1.3f),
        StyleRainbow => new Color(1f, 0.65f, 0.9f),
        StylePink => new Color(1f, 0f, 1f),
        StyleDesert => new Color(1.4f, 0.85f, 0.55f),
        StyleCoral => new Color(0.25f, 1.3f, 0.8f),
        StyleCorrupt => new Color(0.95f, 0.4f, 1.4f),
        StyleCrimson => new Color(1.4f, 0.7f, 0.5f),
        StyleHallowed => new Color(1.25f, 0.6f, 1.2f),
        StyleJungle => new Color(0.75f, 1.45f, 0.9f),
        StyleMushroom => new Color(0.3f, 0.78f, 1.2f),
        StyleShimmer => new Color(0.9f, 0.65f, 1.1f),
        _ => new Color(1f, 0.95f, 0.8f),
    };

    /// <summary>
    /// Live vanilla TorchID.TorchColor at <paramref name="timeSeconds"/>:
    /// - Demon (7): Main.demonTorch triangle wave at 0.01/tick (0.6/s).
    /// - Rainbow (14): Main.DiscoR/G/B 6-segment RGB wheel at 7/tick (~3.64s cycle).
    /// - Shimmer (23): Main.mouseTextColor (190..255) glow modulation.
    /// </summary>
    public static Color StyleDynamicLightColor(int style, double timeSeconds)
    {
        switch (style)
        {
            case StyleDemon:
                {
                    float d = TriangleWave((float)(timeSeconds * 0.6));
                    return new Color(0.5f * d + (1f - d), 0.3f, d + 0.5f * (1f - d));
                }
            case StyleRainbow:
                {
                    float hue = (float)((timeSeconds / 3.64) % 1.0);
                    if (hue < 0f) hue += 1f;
                    return Color.FromHsv(hue, 0.92f, 1f);
                }
            case StyleShimmer:
                {
                    float mouseTextColor = 190f + 65f * TriangleWave((float)(timeSeconds * 1.85));
                    float n1 = Math.Clamp(0.9f + (270f - mouseTextColor) / 900f, 0f, 1f);
                    float n2 = Math.Clamp(0.9f + (270f - mouseTextColor) / 125f, 0f, 1f);
                    return new Color(n1 * 0.9f, n2 * 0.55f, n1 * 1.2f);
                }
            default:
                return StyleLightColor(style);
        }
    }

    /// <summary>Emissive dust/flame color for placed embers and Torch God projectile 949.</summary>
    public static Color StyleFlameColor(int style) => style switch
    {
        StyleBlue => new Color(0.28f, 0.52f, 1f),
        StyleRed => new Color(1f, 0.25f, 0.22f),
        StyleGreen => new Color(0.25f, 1f, 0.35f),
        StylePurple => new Color(0.82f, 0.28f, 1f),
        StyleWhite => new Color(0.96f, 0.98f, 1f),
        StyleYellow => new Color(1f, 0.94f, 0.25f),
        StyleDemon => new Color(0.86f, 0.42f, 1f),
        StyleCursed => new Color(0.55f, 1f, 0.22f),
        StyleIce => new Color(0.55f, 0.82f, 1f),
        StyleOrange => new Color(1f, 0.56f, 0.14f),
        StyleIchor => new Color(1f, 0.94f, 0.35f),
        StyleUltraBright => new Color(0.55f, 0.96f, 1f),
        StyleBone => new Color(0.86f, 0.82f, 1f),
        StyleRainbow => new Color(1f, 0.55f, 0.9f),
        StylePink => new Color(1f, 0.38f, 0.88f),
        StyleDesert => new Color(1f, 0.72f, 0.34f),
        StyleCoral => new Color(0.32f, 0.96f, 0.72f),
        StyleCorrupt => new Color(0.78f, 0.45f, 1f),
        StyleCrimson => new Color(1f, 0.46f, 0.3f),
        StyleHallowed => new Color(0.62f, 0.9f, 1f),
        StyleJungle => new Color(0.56f, 1f, 0.62f),
        StyleMushroom => new Color(0.42f, 0.76f, 1f),
        StyleShimmer => new Color(1f, 0.72f, 0.94f),
        _ => new Color(1f, 0.72f, 0.25f),
    };

    public static Color StyleDynamicFlameColor(int style, double timeSeconds) => style switch
    {
        StyleDemon or StyleRainbow or StyleShimmer => StyleDynamicLightColor(style, timeSeconds),
        _ => StyleFlameColor(style),
    };

    /// <summary>
    /// Resolve the player's currently held torch style and lit state (vanilla Player.cs:41593):
    /// - Any of the 24 torch items emits light in hand (with BiomeTorchHoldStyle for normal Torch).
    /// - Submerged in liquid extinguishes non-water torches; Cursed/Ichor/Coral stay lit underwater.
    /// - Active Torch God event (happyFunTorchTime) suppresses held torch light and flame.
    /// </summary>
    public static bool TryResolveHeldTorch(Main? main, Player? player, out int style, out bool isLit, out bool isSubmerged)
    {
        style = -1;
        isLit = false;
        isSubmerged = false;
        if (player == null || !GodotObject.IsInstanceValid(player)) return false;
        var selected = player.Inventory?.SelectedItem;
        if (selected == null || selected.IsEmpty || !TryGetStyleFromItemId(selected.ItemId, out style))
            return false;

        if (style == StyleTorch && player.UnlockedBiomeTorches && player.UsingBiomeTorches && main != null)
            style = ResolveBiomeStyle(main, player.GlobalPosition);

        FluidType fluid = main?.FluidSystem?.GetFluidAt(player.GlobalPosition + Vector3.Up * Constants.BlockSize) ?? FluidType.None;
        if (fluid == FluidType.None)
            fluid = main?.FluidSystem?.GetFluidAt(player.GlobalPosition) ?? FluidType.None;
        isSubmerged = fluid != FluidType.None;
        bool happyFunTorchTime = main?.TorchGod?.IsEventActive == true;
        bool allowedInFluid = !isSubmerged || IsWaterTorch(style);
        isLit = allowedInFluid && !happyFunTorchTime;
        return true;
    }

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
        if (BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld)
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

    private static float TriangleWave(float t)
    {
        float mod = t % 2f;
        if (mod < 0f) mod += 2f;
        return mod <= 1f ? mod : 2f - mod;
    }
}
