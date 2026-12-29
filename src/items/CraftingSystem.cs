using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.achievements;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Evaluates Terraria crafting recipes against a player's inventory and performs crafting.
/// Recipes, including the vanilla set, are registered through the mod content pipeline.
/// </summary>
public static class CraftingSystem
{
    public static IEnumerable<Recipe> AllRecipes()
    {
        var seen = new HashSet<string>();
        if (ModLoader.Content?.Recipes == null)
            yield break;
        foreach (var r in ModLoader.Content.Recipes)
        {
            var recipe = ResolveRecipe(r);
            if (seen.Add(recipe.ResultItemId))
                yield return recipe;
        }
    }

    private static Recipe ResolveRecipe(Recipe recipe)
    {
        if (recipe.ResultItemId == "NightsEdge" && BiomeDetector.WorldEvil == "Crimson")
            return recipe with { Ingredients = [("BloodButcherer", 1), ("Muramasa", 1), ("BladeofGrass", 1), ("FieryGreatsword", 1)] };
        if (recipe.ResultItemId == "MechanicalWorm" && BiomeDetector.WorldEvil == "Crimson")
            return recipe with { Ingredients = [("Vertebrae", 6), ("IronBar", 5), ("SoulofNight", 6)] };
        return recipe;
    }

    public static bool CanCraft(Inventory inventory, Recipe recipe, IReadOnlySet<string>? nearbyStations = null,
        ItemStack[]? chest = null, bool inGraveyard = false)
    {
        // Vanilla Recipe.PlayerMeetsEnvironmentConditions: needGraveyardBiome (Ecto Mist).
        if (recipe.NeedEctoMist && !inGraveyard) return false;
        if (nearbyStations != null && !string.IsNullOrEmpty(recipe.RequiredStation) &&
            !nearbyStations.Contains(recipe.RequiredStation) &&
            !(recipe.RequiredStation == "MythrilAnvil" && nearbyStations.Contains("OrichalcumAnvil")) &&
            !(recipe.RequiredStation == "AdamantiteForge" && nearbyStations.Contains("TitaniumForge")))
            return false;
        if (recipe.ResultAmount <= 0 || !ItemRegistry.Exists(recipe.ResultItemId)) return false;
        foreach (var (id, amount) in recipe.Ingredients)
        {
            int supply = inventory.CountItem(id);
            if (supply < amount && chest != null)
                foreach (var item in chest)
                    if (item.ItemId == id) supply += item.Amount;
            if (amount <= 0 || supply < amount) return false;
        }
        return true;
    }

    public static List<Recipe> GetCraftableRecipes(Inventory inventory, IReadOnlySet<string>? nearbyStations = null,
        ItemStack[]? chest = null, bool inGraveyard = false) =>
        AllRecipes().Where(r => CanCraft(inventory, r, nearbyStations, chest, inGraveyard)).ToList();

    /// <summary>Localized crafting requirement line: station plus vanilla environment conditions.</summary>
    public static string RequirementsText(Recipe recipe)
    {
        string requirement = recipe.RequiredStation == null
            ? TranslationServer.Translate("Main.Terraria3D.Craft.ByHand").ToString()
            : ItemArt.Name(recipe.RequiredStation);
        if (recipe.NeedEctoMist)
            requirement += ", " + TranslationServer.Translate("Legacy.LegacyInterface.124").ToString();
        return requirement;
    }

    public static string StationDisplayName(string? stationId) => stationId switch
    {
        "WorkBench" => ItemArt.Name("WorkBench"),
        "Furnace" => ItemArt.Name("Furnace"),
        "IronAnvil" => ItemArt.Name("IronAnvil"),
        "DemonAltar" => ItemArt.Name("DemonAltar"),
        "MythrilAnvil" => ItemArt.Name("MythrilAnvil"),
        "OrichalcumAnvil" => ItemArt.Name("OrichalcumAnvil"),
        "AdamantiteForge" => ItemArt.Name("AdamantiteForge"),
        "TitaniumForge" => ItemArt.Name("TitaniumForge"),
        "LunarCraftingStation" => ItemArt.Name("LunarCraftingStation"),
        _ => TranslationServer.Translate("Main.Terraria3D.Craft.ByHand").ToString(),
    };

    public static bool TryCraft(Inventory inventory, Recipe recipe, IReadOnlySet<string>? nearbyStations = null,
        ItemStack[]? chest = null, bool toCursor = false, bool inGraveyard = false)
    {
        if (!CanCraft(inventory, recipe, nearbyStations, chest, inGraveyard)) return false;
        string result = recipe.ResultItemId;
        int limit = ItemRegistry.Get(result).MaxStack;
        if (toCursor && ((!inventory.Held.IsEmpty && inventory.Held.ItemId != result) ||
            inventory.Held.Amount + recipe.ResultAmount > limit)) return false;

        // Stage deductions to account for recipes that free a slot, shared stacks,
        // and supplies split across player inventory and an open chest.
        var deductions = new Dictionary<ItemStack, int>();
        foreach (var (id, amount) in recipe.Ingredients)
        {
            int need = amount;
            Take(inventory.Main);
            if (need > 0 && chest != null) Take(chest);
            if (need > 0) return false;
            void Take(ItemStack[] slots)
            {
                foreach (var slot in slots)
                {
                    if (slot.ItemId != id) continue;
                    int used = deductions.GetValueOrDefault(slot);
                    int take = Math.Min(need, slot.Amount - used);
                    deductions[slot] = used + take;
                    need -= take;
                    if (need == 0) break;
                }
            }
        }
        if (!toCursor)
        {
            int space = 0;
            foreach (var slot in inventory.Main)
            {
                int left = slot.Amount - deductions.GetValueOrDefault(slot);
                if (left == 0 || slot.ItemId == result) space += limit - left;
            }
            if (space < recipe.ResultAmount) return false;
        }
        foreach (var (slot, take) in deductions)
        {
            slot.Amount -= take;
            if (slot.Amount == 0) slot.Clear();
        }
        if (toCursor) inventory.Held = new ItemStack(result, inventory.Held.Amount + recipe.ResultAmount);
        else inventory.AddItem(result, recipe.ResultAmount);
        VanillaAchievementTriggers.NotifyItemCrafted(result);
        return true;
    }

    public static bool TryCraftById(Inventory inventory, string resultItemId, bool inGraveyard = false)
    {
        var recipe = AllRecipes().FirstOrDefault(r => r.ResultItemId == resultItemId);
        return recipe != null && TryCraft(inventory, recipe, null, null, false, inGraveyard);
    }
}
