using System;
using System.Collections.Generic;

namespace Terraria3D.items;

public readonly record struct TreeShakeContext(
    TreeKind Tree,
    bool Day,
    bool Raining,
    bool Windy,
    bool Halloween,
    bool TenthAnniversary,
    bool Remix,
    bool GetGood,
    bool NotTheBees,
    bool Drunk,
    bool PalmOasis,
    bool AshDeep);

public readonly record struct TreeShakeDrop(string ItemId, int Count);

public readonly record struct TreeShakeSpawn(int NpcId, int Count, bool Scatter);

public sealed class TreeShakeOutcome
{
    public List<TreeShakeDrop> Drops { get; } = new();
    public List<TreeShakeSpawn> Spawns { get; } = new();
    public List<int> Projectiles { get; } = new();

    public void AddDrop(string itemId, int count)
    {
        if (count > 0) Drops.Add(new TreeShakeDrop(itemId, count));
    }

    public void AddSpawn(int npcId, int count = 1, bool scatter = false)
    {
        if (count > 0) Spawns.Add(new TreeShakeSpawn(npcId, count, scatter));
    }
}

/// <summary>
/// Vanilla 1.4.5.8 WorldGen.ShakeTree outcome table (tile 5/72/323/583..634 family).
/// The 3D caller verifies a leafy tree top first, then feeds this deterministic roll order
/// with tree type and world/weather context. All branches preserve vanilla genRand call
/// order, including rolls consumed by type-mismatched branches.
/// </summary>
public static class TreeShakeRules
{
    public const int WandDropDenominator = 200;
    public const string LivingMahoganyWandItemId = "LivingMahoganyWand";
    public const string LivingMahoganyLeafWandItemId = "LivingMahoganyLeafWand";
    public const string JungleTrunkBlockId = "MahoganyTrunk";

    public static string? PickJungleTreeShakeDrop(int firstRoll, int secondRoll)
    {
        if (firstRoll == 0) return LivingMahoganyWandItemId;
        if (secondRoll == 0) return LivingMahoganyLeafWandItemId;
        return null;
    }

    public static TreeShakeOutcome Roll(TreeShakeContext ctx,
        Func<int, int, int> next, bool goldCritter)
    {
        var outcome = new TreeShakeOutcome();
        bool forest = ctx.Tree == TreeKind.Forest;
        bool hallowed = ctx.Tree == TreeKind.Hallowed;
        bool jungle = ctx.Tree == TreeKind.Jungle;
        bool snow = ctx.Tree == TreeKind.Snow;
        bool ash = ctx.Tree == TreeKind.Ash;
        bool crimson = ctx.Tree is TreeKind.Crimson or TreeKind.PalmCrimson;
        bool corrupt = ctx.Tree is TreeKind.Corrupt or TreeKind.PalmCorrupt;
        bool palm = ctx.Tree is TreeKind.Palm or TreeKind.PalmCorrupt or
            TreeKind.PalmCrimson or TreeKind.PalmHallowed;
        bool acornKind = forest || snow || hallowed || ash;

        int goodBombDenom = ctx.TenthAnniversary && !ctx.Remix ? 34 : 17;
        int goodBombProjectile = ctx.TenthAnniversary && !ctx.Remix ? 75 : 28;
        if (ctx.TenthAnniversary && ctx.NotTheBees && !ctx.Drunk && next(0, 50) == 0)
        {
            outcome.AddDrop("Beenade", next(12, 21));
            return outcome;
        }
        if (ctx.GetGood && next(0, goodBombDenom) == 0)
        {
            outcome.Projectiles.Add(goodBombProjectile);
            return outcome;
        }
        if (next(0, 300) == 0 && forest) { outcome.AddDrop("LivingWoodWand", 1); return outcome; }
        if (next(0, 300) == 0 && forest) { outcome.AddDrop("LeafWand", 1); return outcome; }
        if (next(0, 200) == 0 && jungle) { outcome.AddDrop(LivingMahoganyWandItemId, 1); return outcome; }
        if (next(0, 200) == 0 && jungle) { outcome.AddDrop(LivingMahoganyLeafWandItemId, 1); return outcome; }
        if (next(0, 1000) == 0 && forest) { outcome.AddDrop("AxeFairyPetItem", 1); return outcome; }
        if (next(0, 1000) == 0 && forest) { outcome.AddDrop("EucaluptusSap", 1); return outcome; }
        if (next(0, 100) == 0 && acornKind) { outcome.AddDrop("AcornSlingshot", 1); return outcome; }
        if (next(0, 7) == 0 && acornKind) { outcome.AddDrop("Acorn", next(1, 3)); return outcome; }
        if (next(0, 8) == 0 && ctx.Tree == TreeKind.Mushroom)
        {
            outcome.AddDrop("MushroomGrassSeeds", next(1, 2));
            return outcome;
        }
        if (next(0, 35) == 0 && ctx.Halloween)
        {
            outcome.AddDrop("RottenEgg", next(1, 3));
            return outcome;
        }
        if (next(0, 12) == 0)
        {
            string? dropId = TreeDropRules.WoodItemId(ctx.Tree);
            if (!string.IsNullOrEmpty(dropId)) outcome.AddDrop(dropId!, next(1, 4));
            return outcome;
        }
        if (next(0, 20) == 0)
        {
            string coin = "CopperCoin";
            int count = next(50, 100);
            if (next(0, 30) == 0)
            {
                coin = "GoldCoin";
                count = 1;
                if (next(0, 5) == 0) count++;
                if (next(0, 10) == 0) count++;
            }
            else if (next(0, 10) == 0)
            {
                coin = "SilverCoin";
                count = next(1, 21);
                if (next(0, 3) == 0) count += next(1, 21);
                if (next(0, 4) == 0) count += next(1, 21);
            }
            outcome.AddDrop(coin, count);
            return outcome;
        }
        if (next(0, 15) == 0 && (forest || hallowed))
        {
            int type3 = next(0, 5) switch
            {
                0 => 74,
                1 => 297,
                2 => 298,
                3 => 299,
                _ => 538,
            };
            if (goldCritter) type3 = next(0, 2) != 0 ? 539 : 442;
            outcome.AddSpawn(type3);
            return outcome;
        }
        if (next(0, 50) == 0 && hallowed && !ctx.Day)
        {
            int type4 = next(0, 3) switch { 0 => 583, 1 => 584, _ => 585 };
            if (ctx.TenthAnniversary && next(0, 4) != 0) type4 = 583;
            outcome.AddSpawn(type4);
            return outcome;
        }
        if (next(0, 50) == 0 && forest && !ctx.Day)
        {
            outcome.AddSpawn(611);
            return outcome;
        }
        if (next(0, 50) == 0 && jungle && ctx.Day)
        {
            outcome.AddSpawn(671 + next(0, 5));
            return outcome;
        }
        if (next(0, 40) == 0 && forest && !ctx.Day && ctx.Halloween)
        {
            outcome.AddSpawn(301);
            return outcome;
        }
        if (next(0, 50) == 0 && (forest || hallowed))
        {
            for (int i = 0; i < 5; i++)
            {
                int type5 = goldCritter ? 442 : next(0, 3) switch { 0 => 74, 1 => 297, _ => 298 };
                outcome.AddSpawn(type5, 1, scatter: true);
            }
            return outcome;
        }
        if (next(0, 40) == 0 && jungle)
        {
            for (int i = 0; i < 5; i++)
                outcome.AddSpawn(next(0, 2) == 0 ? 210 : 211, 1, scatter: true);
            return outcome;
        }
        if (next(0, 20) == 0 && palm && !ctx.PalmOasis)
        {
            outcome.AddSpawn(603);
            return outcome;
        }
        if (next(0, 30) == 0 && crimson) { outcome.AddSpawn(-22); return outcome; }
        if (next(0, 30) == 0 && corrupt) { outcome.AddSpawn(-11); return outcome; }
        if (next(0, 30) == 0 && jungle && !ctx.Day) { outcome.AddSpawn(51); return outcome; }
        if (next(0, 40) == 0 && jungle) { outcome.Projectiles.Add(655); return outcome; }
        if (next(0, 20) == 0 && (forest || hallowed) && !ctx.Raining && !ctx.Windy && ctx.Day)
        {
            outcome.AddSpawn(goldCritter ? 444 : 356);
            return outcome;
        }
        if (next(0, 20) == 0 && ash && ctx.AshDeep)
        {
            outcome.AddSpawn(next(0, 3) switch { 0 => 654, 1 => 653, _ => 655 });
            return outcome;
        }
        if (ctx.Remix && next(0, 20) == 0 && ash && ctx.AshDeep)
        {
            outcome.AddDrop("Rope", next(20, 41));
            return outcome;
        }
        if (next(0, 12) == 0 && forest)
        {
            outcome.AddDrop(next(0, 5) switch
            {
                0 => "Apple",
                1 => "Peach",
                2 => "Apricot",
                3 => "Grapefruit",
                _ => "Lemon",
            }, 1);
            return outcome;
        }
        if (next(0, 12) == 0 && snow)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Plum" : "Cherry", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && jungle)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Mango" : "Pineapple", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && palm && !ctx.PalmOasis)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Coconut" : "Banana", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && corrupt)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Elderberry" : "BlackCurrant", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && (hallowed || ctx.Tree == TreeKind.PalmHallowed))
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Dragonfruit" : "Starfruit", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && crimson)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "BloodOrange" : "Rambutan", 1);
            return outcome;
        }
        if (next(0, 12) == 0 && ash)
        {
            outcome.AddDrop(next(0, 2) != 0 ? "Pomegranate" : "SpicyPepper", 1);
            return outcome;
        }
        return outcome;
    }
}
