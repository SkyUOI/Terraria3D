using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Evaluates Terraria crafting recipes against a player's inventory and performs crafting.
/// Combines mod-registered recipes with core vanilla Terraria starter recipes.
/// </summary>
public static class CraftingSystem
{
    private static readonly Recipe[] BuiltInRecipes =
    [
        // Starter & Stations
        new("Torch", 3, [("Wood", 1), ("Gel", 1)]),
        new("WorkBench", 1, [("Wood", 10)]),
        new("Furnace", 1, [("StoneBlock", 20), ("Wood", 4), ("Torch", 3)], "WorkBench"),
        new("IronAnvil", 1, [("IronBar", 5)], "WorkBench"),
        new("Chest", 1, [("Wood", 8), ("IronBar", 2)], "WorkBench"),
        new("WoodenTable", 1, [("Wood", 8)], "WorkBench"),
        new("WoodenChair", 1, [("Wood", 4)], "WorkBench"),
        new("WoodenDoor", 1, [("Wood", 6)], "WorkBench"),
        new("WoodWall", 4, [("Wood", 1)], "WorkBench"),
        new("StoneWall", 4, [("StoneBlock", 1)], "WorkBench"),
        new("WoodPlatform", 2, [("Wood", 1)]),
        new("LesserHealingPotion", 1, [("Gel", 2), ("StoneBlock", 1)]),

        // Magic Weapons & Progression Swords
        new("WandOfSparking", 1, [("Wood", 6), ("Torch", 3)], "WorkBench"),
        new("AmethystStaff", 1, [("CopperBar", 10), ("Gel", 5)], "IronAnvil"),
        new("DiamondStaff", 1, [("GoldBar", 10), ("Gel", 10)], "IronAnvil"),
        new("WaterBolt", 1, [("SilverBar", 8), ("LesserManaPotion", 2)], "WorkBench"),
        new("Starfury", 1, [("GoldBar", 12), ("Torch", 8)], "IronAnvil"),
        new("NightsEdge", 1, [("GoldBroadsword", 1), ("SilverBroadsword", 1), ("IronBroadsword", 1)], "IronAnvil"),
        new("Excalibur", 1, [("GoldBar", 18)], "IronAnvil"),
        new("TerraBlade", 1, [("NightsEdge", 1), ("Excalibur", 1)], "IronAnvil"),
        new("MoltenHelmet", 1, [("GoldBar", 15), ("Torch", 10)], "IronAnvil"),
        new("MoltenBreastplate", 1, [("GoldBar", 22), ("Torch", 15)], "IronAnvil"),
        new("MoltenGreaves", 1, [("GoldBar", 18), ("Torch", 12)], "IronAnvil"),
        new("HallowedHelmet", 1, [("GoldBar", 16), ("SilverBar", 12)], "IronAnvil"),
        new("HallowedPlateMail", 1, [("GoldBar", 24), ("SilverBar", 16)], "IronAnvil"),
        new("HallowedGreaves", 1, [("GoldBar", 20), ("SilverBar", 14)], "IronAnvil"),

        // Wood Tier
        new("WoodenSword", 1, [("Wood", 7)], "WorkBench"),
        new("WoodenBow", 1, [("Wood", 10)], "WorkBench"),
        new("WoodHelmet", 1, [("Wood", 20)], "WorkBench"),
        new("WoodBreastplate", 1, [("Wood", 30)], "WorkBench"),
        new("WoodGreaves", 1, [("Wood", 25)], "WorkBench"),
        new("WoodenArrow", 25, [("Wood", 1), ("StoneBlock", 1)], "WorkBench"),

        // Smelting / Glass (vanilla Terraria ratios)
        new("Glass", 1, [("SandBlock", 2)], "Furnace"),
        new("Bottle", 2, [("Glass", 1)], "Furnace"),
        new("GoldCrown", 1, [("GoldBar", 5), ("Ruby", 1)], "IronAnvil"),
        new("CobaltBar", 1, [("CobaltOre", 3)], "Furnace"),
        new("PalladiumBar", 1, [("PalladiumOre", 3)], "Furnace"),
        new("MythrilBar", 1, [("MythrilOre", 4)], "Furnace"),
        new("OrichalcumBar", 1, [("OrichalcumOre", 4)], "Furnace"),
        new("MythrilAnvil", 1, [("MythrilBar", 10)], "IronAnvil"),
        new("OrichalcumAnvil", 1, [("OrichalcumBar", 12)], "IronAnvil"),
        new("AdamantiteForge", 1, [("AdamantiteOre", 30)], "MythrilAnvil"),
        new("TitaniumForge", 1, [("TitaniumOre", 30)], "MythrilAnvil"),
        new("AdamantiteBar", 1, [("AdamantiteOre", 4)], "AdamantiteForge"),
        new("TitaniumBar", 1, [("TitaniumOre", 4)], "AdamantiteForge"),
        new("CobaltPickaxe", 1, [("CobaltBar", 15)], "IronAnvil"),
        new("PalladiumPickaxe", 1, [("PalladiumBar", 18)], "IronAnvil"),
        new("MythrilPickaxe", 1, [("MythrilBar", 15)], "MythrilAnvil"),
        new("OrichalcumPickaxe", 1, [("OrichalcumBar", 18)], "MythrilAnvil"),
        new("AdamantitePickaxe", 1, [("AdamantiteBar", 18)], "MythrilAnvil"),
        new("TitaniumPickaxe", 1, [("TitaniumBar", 20)], "MythrilAnvil"),
        new("CopperBar", 1, [("CopperOre", 3)], "Furnace"),
        new("IronBar", 1, [("IronOre", 3)], "Furnace"),
        new("SilverBar", 1, [("SilverOre", 4)], "Furnace"),
        new("GoldBar", 1, [("GoldOre", 4)], "Furnace"),

        // Copper Tier
        new("CopperBroadsword", 1, [("CopperBar", 8)], "IronAnvil"),
        new("CopperBow", 1, [("CopperBar", 7)], "IronAnvil"),
        new("CopperHelmet", 1, [("CopperBar", 15)], "IronAnvil"),
        new("CopperChainmail", 1, [("CopperBar", 25)], "IronAnvil"),
        new("CopperGreaves", 1, [("CopperBar", 20)], "IronAnvil"),

        // Iron Tier
        new("IronBroadsword", 1, [("IronBar", 8)], "IronAnvil"),
        new("IronBow", 1, [("IronBar", 7)], "IronAnvil"),
        new("IronPickaxe", 1, [("IronBar", 12), ("Wood", 3)], "IronAnvil"),
        new("IronHelmet", 1, [("IronBar", 15)], "IronAnvil"),
        new("IronChainmail", 1, [("IronBar", 25)], "IronAnvil"),
        new("IronGreaves", 1, [("IronBar", 20)], "IronAnvil"),

        // Silver Tier
        new("SilverBroadsword", 1, [("SilverBar", 8)], "IronAnvil"),
        new("SilverBow", 1, [("SilverBar", 7)], "IronAnvil"),
        new("SilverPickaxe", 1, [("SilverBar", 12), ("Wood", 4)], "IronAnvil"),
        new("SilverHelmet", 1, [("SilverBar", 20)], "IronAnvil"),
        new("SilverChainmail", 1, [("SilverBar", 30)], "IronAnvil"),
        new("SilverGreaves", 1, [("SilverBar", 25)], "IronAnvil"),

        // Gold Tier
        new("GoldBroadsword", 1, [("GoldBar", 8)], "IronAnvil"),
        new("GoldBow", 1, [("GoldBar", 7)], "IronAnvil"),
        new("GoldPickaxe", 1, [("GoldBar", 12), ("Wood", 4)], "IronAnvil"),
        new("GoldHelmet", 1, [("GoldBar", 25)], "IronAnvil"),
        new("GoldChainmail", 1, [("GoldBar", 35)], "IronAnvil"),
        new("GoldGreaves", 1, [("GoldBar", 30)], "IronAnvil"),

        // Boss Summon — vanilla 1.4.8.5 ingredients (stations mapped to existing
        // 3D crafting stations; mechanical summons use the project's IronAnvil tier).
        new("SuspiciousLookingEye", 1, [("Lens", 6)], "DemonAltar"),
        new("SlimeCrown", 1, [("Gel", 20), ("GoldCrown", 1)], "DemonAltar"),
        new("WormFood", 1, [("VilePowder", 30), ("RottenChunk", 15)], "DemonAltar"),
        new("BloodySpine", 1, [("ViciousPowder", 30), ("Vertebrae", 15)], "DemonAltar"),
        new("VilePowder", 5, [("VileMushroom", 1)], "WorkBench"),
        new("ViciousPowder", 5, [("ViciousMushroom", 1)], "WorkBench"),
        new("Abeemination", 1, [("HoneyBlock", 5), ("Stinger", 1), ("Hive", 5), ("BottledHoney", 1)]),
        new("ClothierVoodooDoll", 1, [("GoldBar", 4), ("Wood", 12)], "WorkBench"),
        new("GuideVoodooDoll", 1, [("GoldBar", 6), ("Torch", 10)], "IronAnvil"),
        new("LunarBar", 1, [("LunarOre", 4)], "LunarCraftingStation"),
        new("CelestialSigil", 1, [("FragmentSolar", 12), ("FragmentVortex", 12), ("FragmentNebula", 12), ("FragmentStardust", 12)], "LunarCraftingStation"),
        new("SolarFlareHelmet", 1, [("FragmentSolar", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("SolarFlareBreastplate", 1, [("FragmentSolar", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("SolarFlareLeggings", 1, [("FragmentSolar", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("VortexHelmet", 1, [("FragmentVortex", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("VortexBreastplate", 1, [("FragmentVortex", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("VortexLeggings", 1, [("FragmentVortex", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("NebulaHelmet", 1, [("FragmentNebula", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("NebulaBreastplate", 1, [("FragmentNebula", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("NebulaLeggings", 1, [("FragmentNebula", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("StardustHelmet", 1, [("FragmentStardust", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("StardustBreastplate", 1, [("FragmentStardust", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("StardustLeggings", 1, [("FragmentStardust", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("MechanicalEye", 1, [("Lens", 3), ("IronBar", 5), ("SoulofLight", 6)], "MythrilAnvil"),
        new("MechanicalWorm", 1, [("RottenChunk", 6), ("IronBar", 5), ("SoulofNight", 6)], "MythrilAnvil"),
        new("MechanicalSkull", 1, [("Bone", 30), ("IronBar", 5), ("SoulofLight", 3), ("SoulofNight", 3)], "MythrilAnvil"),

        // Tools, Summoner, Special Equipment, Fishing & Wiring
        new("MoltenPickaxe", 1, [("GoldBar", 16), ("Torch", 12)], "IronAnvil"),
        new("WoodenHammer", 1, [("Wood", 8)], "WorkBench"),
        new("GrapplingHook", 1, [("IronBar", 6), ("Wood", 4)], "IronAnvil"),
        new("SlimeStaff", 1, [("Wood", 10), ("Gel", 15)], "WorkBench"),
        new("ImpStaff", 1, [("GoldBar", 12), ("Torch", 10)], "IronAnvil"),
        new("LeatherWhip", 1, [("Wood", 8), ("Gel", 8)], "WorkBench"),
        new("WoodFishingPole", 1, [("Wood", 8)], "WorkBench"),
        new("EmptyBucket", 1, [("IronBar", 1)], "IronAnvil"),
        new("Wire", 10, [("CopperBar", 1)], "IronAnvil"),
        new("Switch", 1, [("IronBar", 1), ("Wood", 2)], "IronAnvil"),
        new("Teleporter", 2, [("GoldBar", 4), ("Wire", 5)], "IronAnvil"),
    ];

    public static IEnumerable<Recipe> AllRecipes()
    {
        var seen = new HashSet<string>();
        if (ModLoader.Content?.Recipes != null)
        {
            foreach (var r in ModLoader.Content.Recipes)
            {
                if (seen.Add(r.ResultItemId))
                    yield return r;
            }
        }
        foreach (var r in BuiltInRecipes)
        {
            var recipe = ResolveRecipe(r);
            if (seen.Add(recipe.ResultItemId))
                yield return recipe;
        }
    }

    private static Recipe ResolveRecipe(Recipe recipe)
    {
        if (recipe.ResultItemId == "MechanicalWorm" && BiomeDetector.WorldEvil == "Crimson")
            return recipe with { Ingredients = [("Vertebrae", 6), ("IronBar", 5), ("SoulofNight", 6)] };
        return recipe;
    }

    public static bool CanCraft(Inventory inventory, Recipe recipe, IReadOnlySet<string>? nearbyStations = null,
        ItemStack[]? chest = null)
    {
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
        ItemStack[]? chest = null) => AllRecipes().Where(r => CanCraft(inventory, r, nearbyStations, chest)).ToList();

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
        ItemStack[]? chest = null, bool toCursor = false)
    {
        if (!CanCraft(inventory, recipe, nearbyStations, chest)) return false;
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
        return true;
    }

    public static bool TryCraftById(Inventory inventory, string resultItemId)
    {
        var recipe = AllRecipes().FirstOrDefault(r => r.ResultItemId == resultItemId);
        return recipe != null && TryCraft(inventory, recipe);
    }
}
