using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D;

namespace Terraria3D.items;

/// <summary>What happens to a dropped item after soaking in Shimmer long enough.</summary>
public enum ShimmerAction
{
    None,
    ChangeItem,
    Decraft,
    CoinLuck,
    StartSlimeRain,
    UnlockRainbowSlime,
}

/// <summary>Result of resolving a dropped item's vanilla Shimmer animation.</summary>
public sealed record ShimmerResolution(
    ShimmerAction Action,
    string NewItemId = "",
    List<(string ItemId, int Amount)>? Drops = null,
    int RemainingAmount = 0);

/// <summary>
/// Vanilla 1.4.8.5 ShimmerTransforms / WorldItem.GetShimmered rules for dropped items.
/// Direct transform data is generated into <see cref="ShimmerTransformTable"/> from ItemID.cs.
/// Crafted items without a direct transform decraft through the project recipe registry.
/// </summary>
public static class ShimmerTransforms
{
    /// <summary>0.9 progress at +0.01 per 60 Hz tick (~1.5 s) before GetShimmered fires.</summary>
    public const float TransformSeconds = 1.5f;
    /// <summary>Post-transform shimmerTime counts down from 1 at 0.01 per tick (~1.67 s).</summary>
    public const float ShimmeredFadeSeconds = 1.0f / 60f / 0.01f;
    public const int MaxCoinLuckPoints = 1_000_000;

    public static string EquivalentId(string itemId, bool forDecraft = false)
    {
        if (forDecraft && ShimmerTransformTable.CountsAsItemForDecraft.TryGetValue(itemId, out string? decraft))
            return decraft;
        if (ShimmerTransformTable.CountsAsItem.TryGetValue(itemId, out string? equiv))
            return equiv;
        return itemId;
    }

    public static bool IsPostMoonlordLocked(string itemId, Main? main)
    {
        string equivalent = EquivalentId(itemId);
        return ShimmerTransformTable.PostMoonlord.Contains(equivalent) &&
            main?.IsBossDefeated("MoonLord") != true;
    }

    public static bool IsCommonCoin(string itemId) =>
        ShimmerTransformTable.CommonCoins.Contains(EquivalentId(itemId));

    private static readonly HashSet<string> RecordedMusicBoxItemIds =
        new(MusicBoxRecording.CueItemMap.Values, StringComparer.Ordinal);

    // Vanilla ShimmerTransforms.GetTransformToItem createTile == 139 (TileID.MusicBoxes)
    // special case. ItemID.Sets.ShimmerTransformToItem is checked first (handled by
    // ShimmerTransformTable.Direct, e.g. MusicBox -> MusicBoxSilence). Place styles swap
    // the Queen Bee / Torch God alternate pairs and collapse all other boxes to MusicBox.
    private static string MusicBoxTile139Target(string equivalent) => equivalent switch
    {
        "MusicBoxQueenBee" => "MusicBoxQueenBeeAlt",
        "MusicBoxQueenBeeAlt" => "MusicBoxQueenBee",
        "MusicBoxTorchGod" => "MusicBoxTorchGodAlt",
        "MusicBoxTorchGodAlt" => "MusicBoxTorchGod",
        "MusicBoxSilence" => "MusicBox",
        _ when RecordedMusicBoxItemIds.Contains(equivalent) => "MusicBox",
        _ => string.Empty,
    };

    // Vanilla ShimmerTransforms.GetLunarBrickTransformFromMoonPhase: maps
    // MoonPhase enum values (0 Full .. 7 ThreeQuartersAtRight); unknown -> MercuryBrick.
    public static string LunarBrickMoonPhaseTarget(int moonPhase) => moonPhase switch
    {
        0 => "HeavenforgeBrick",      // Full
        1 => "LunarRustBrick",        // ThreeQuartersAtLeft
        2 => "AstraBrick",            // HalfAtLeft
        3 => "DarkCelestialBrick",    // QuarterAtLeft
        4 => "MercuryBrick",          // Empty (default branch)
        5 => "StarRoyaleBrick",       // QuarterAtRight
        6 => "CryocoreBrick",         // HalfAtRight
        7 => "CosmicEmberBrick",      // ThreeQuartersAtRight
        _ => "MercuryBrick",
    };

    public static string GetDirectTarget(string itemId, Main? main)
    {
        string equivalent = EquivalentId(itemId);
        if (ShimmerTransformTable.Direct.TryGetValue(equivalent, out string? target))
            return ItemRegistry.Exists(target) ? target : string.Empty;
        string musicBoxTarget = MusicBoxTile139Target(equivalent);
        if (musicBoxTarget.Length > 0)
            return ItemRegistry.Exists(musicBoxTarget) ? musicBoxTarget : string.Empty;
        // Vanilla ShimmerTransforms.GetTransformToItem special case: Lunar Brick cycles
        // by Main.GetMoonPhase() (0..7, matching DayCycle.MoonPhase).
        if (equivalent == "LunarBrick")
        {
            string lunarTarget = LunarBrickMoonPhaseTarget(main?.DayCycleNode?.MoonPhase ?? 0);
            return ItemRegistry.Exists(lunarTarget) ? lunarTarget : string.Empty;
        }
        return string.Empty;
    }

    public static long GetCoinLuckPoints(string itemId, int amount)
    {
        string equivalent = EquivalentId(itemId);
        amount = Math.Max(0, amount);
        return equivalent switch
        {
            "CopperCoin" => amount,
            "SilverCoin" => amount * 100L,
            "GoldCoin" => amount * 10_000L,
            "PlatinumCoin" => (amount > 1 ? 1 : amount) * 1_000_000L,
            _ => 0L,
        };
    }

    private static Recipe? FindDecraftRecipe(string itemId, Main? main)
    {
        string decraftEquivalent = EquivalentId(itemId, forDecraft: true);
        Recipe? recipe = null;
        foreach (var r in CraftingSystem.AllRecipes())
        {
            if (r.ResultItemId != decraftEquivalent || r.ResultAmount <= 0)
                continue;
            recipe = r;
            break;
        }
        if (recipe == null)
            return null;
        // ShimmerTransforms.RecipeSets: recipes using Bone are post-Skeletron, those using
        // Lihzahrd Brick are post-Golem (the two vanilla ingredients 154 / 1101).
        if (recipe.Ingredients.Any(i => i.ItemId == "Bone") &&
            main?.IsBossDefeated("Skeletron") != true)
            return null;
        if (recipe.Ingredients.Any(i => i.ItemId == "LihzahrdBrick") &&
            main?.IsBossDefeated("Golem") != true)
            return null;
        return recipe;
    }

    public static bool CanShimmer(string itemId, int amount, Main? main)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId))
            return false;
        string equivalent = EquivalentId(itemId);
        if (IsPostMoonlordLocked(itemId, main))
            return false;
        if (ShimmerTransformTable.CommonCoins.Contains(equivalent))
            return true;
        if (equivalent == "GelBalloon")
            return !HasRainbowSlimeTownPet(main);
        if (equivalent == "SlimeCrown")
            return main?.WorldEvents?.IsSlimeRain != true;
        if (GetDirectTarget(itemId, main).Length > 0)
            return true;
        Recipe? recipe = FindDecraftRecipe(itemId, main);
        return recipe != null && amount / recipe.ResultAmount > 0;
    }

    public static ShimmerResolution Resolve(string itemId, int amount, Main? main)
    {
        if (!CanShimmer(itemId, amount, main))
            return new ShimmerResolution(ShimmerAction.None, RemainingAmount: amount);
        string equivalent = EquivalentId(itemId);
        if (ShimmerTransformTable.CommonCoins.Contains(equivalent))
            return new ShimmerResolution(ShimmerAction.CoinLuck, RemainingAmount: 0);
        if (equivalent == "GelBalloon")
            return new ShimmerResolution(ShimmerAction.UnlockRainbowSlime, RemainingAmount: Math.Max(0, amount - 1));
        if (equivalent == "SlimeCrown")
            return new ShimmerResolution(ShimmerAction.StartSlimeRain, RemainingAmount: Math.Max(0, amount - 1));

        string direct = GetDirectTarget(itemId, main);
        if (direct.Length > 0)
            return new ShimmerResolution(ShimmerAction.ChangeItem, direct, RemainingAmount: amount);

        Recipe? recipe = FindDecraftRecipe(itemId, main);
        if (recipe == null)
            return new ShimmerResolution(ShimmerAction.None, RemainingAmount: amount);
        int crafts = amount / recipe.ResultAmount;
        if (crafts <= 0)
            return new ShimmerResolution(ShimmerAction.None, RemainingAmount: amount);
        var drops = new List<(string ItemId, int Amount)>();
        foreach (var (ingredient, qty) in recipe.Ingredients)
        {
            if (string.IsNullOrEmpty(ingredient) || qty <= 0 || !ItemRegistry.Exists(ingredient))
                continue;
            int total = qty * crafts;
            int maxStack = Math.Max(1, ItemRegistry.Get(ingredient).MaxStack);
            while (total > 0)
            {
                int chunk = Math.Min(total, maxStack);
                drops.Add((ingredient, chunk));
                total -= chunk;
            }
        }
        int remaining = amount - crafts * recipe.ResultAmount;
        return new ShimmerResolution(ShimmerAction.Decraft, Drops: drops, RemainingAmount: remaining);
    }

    public static bool HasRainbowSlimeTownPet(Main? main)
    {
        if (main?.GetTree() == null) return false;
        foreach (Node node in main.GetTree().GetNodesInGroup("npc"))
        {
            if (node is entities.npcs.Npc npc &&
                GodotObject.IsInstanceValid(npc) &&
                npc.TypeId == "TownSlimeRainbow")
                return true;
        }
        return false;
    }
}
