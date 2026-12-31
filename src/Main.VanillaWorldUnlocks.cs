using System;
using Godot;
using Terraria3D.entities.npcs;

namespace Terraria3D;

/// <summary>
/// World-level vanilla NPC flags that are persisted in the .wld and drive item-use chat,
/// Traveling Merchant stock and town pet exchange:
/// NPC.combatBookWasUsed, NPC.combatBookVolumeTwoWasUsed, NPC.peddlersSatchelWasUsed,
/// NPC.boughtCat / boughtDog / boughtBunny.
/// </summary>
public partial class Main
{
    public bool CombatBookUsed { get; set; }
    public bool CombatBookVolumeTwoUsed { get; set; }
    public bool PeddlersSatchelUsed { get; set; }
    public bool BoughtCat { get; set; }
    public bool BoughtDog { get; set; }
    public bool BoughtBunny { get; set; }

    /// <summary>Test override for the vanilla pet variation reroll (0..5); -1 rolls randomly.</summary>
    public int PetExchangeRollOverrideForTest { get; set; } = -1;

    public bool IsPetLicensePurchased(string petTypeId) => petTypeId switch
    {
        "TownCat" => BoughtCat,
        "TownDog" => BoughtDog,
        "TownBunny" => BoughtBunny,
        _ => false,
    };

    public void MarkPetLicensePurchased(string petTypeId)
    {
        switch (petTypeId)
        {
            case "TownCat": BoughtCat = true; break;
            case "TownDog": BoughtDog = true; break;
            case "TownBunny": BoughtBunny = true; break;
        }
    }

    public void ResetVanillaWorldUnlocksForTest()
    {
        CombatBookUsed = false;
        CombatBookVolumeTwoUsed = false;
        PeddlersSatchelUsed = false;
        BoughtCat = false;
        BoughtDog = false;
        BoughtBunny = false;
        PetExchangeRollOverrideForTest = -1;
    }

    public Npc? FindTownPet(string petTypeId)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion() &&
                !npc.IsDead && npc.TypeId == petTypeId)
                return npc;
        }
        return null;
    }

    /// <summary>
    /// Vanilla <c>NPC.RerollVariationForNPCType</c>: reroll the surviving town pet's variation.
    /// Returns false when no pet of that type exists or the reroll does not change the variant.
    /// </summary>
    public bool TryRerollVanillaPetVariation(string petTypeId)
    {
        var pet = FindTownPet(petTypeId);
        if (pet == null) return false;
        int previous = pet.TownPetVariationIndex;
        int next = previous;
        int attempts = 0;
        while (attempts++ < 100 && next == previous)
        {
            next = PetExchangeRollOverrideForTest >= 0
                ? Math.Clamp(PetExchangeRollOverrideForTest, 0, Npc.VanillaTownPetVariantCount - 1)
                : (int)(GD.Randi() % Npc.VanillaTownPetVariantCount);
        }
        if (next == previous) return false;
        pet.TownPetVariationIndex = next;
        return true;
    }
}
