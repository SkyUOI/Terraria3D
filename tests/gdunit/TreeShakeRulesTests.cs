using System;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.ShakeTree outcome table (partial axe hits on leafy trees).
/// </summary>
[TestSuite]
public partial class TreeShakeRulesTests
{
    private static TreeShakeContext Ctx(TreeKind kind,
        bool day = true, bool raining = false, bool windy = false, bool halloween = false,
        bool tenth = false, bool remix = false, bool getGood = false, bool notBees = false,
        bool drunk = false, bool palmOasis = false, bool ashDeep = false) =>
        new(kind, day, raining, windy, halloween, tenth, remix, getGood, notBees, drunk,
            palmOasis, ashDeep);

    private static Func<int, int, int> RollAt(int zeroIndex, params int[] after)
    {
        int call = -1;
        return (min, max) =>
        {
            call++;
            int range = max - min;
            if (range <= 1) return min;
            if (call < zeroIndex) return min + 1;
            if (call == zeroIndex) return min;
            int idx = call - zeroIndex - 1;
            int value = idx < after.Length ? after[idx] : 1;
            return Math.Clamp(value, min, max - 1);
        };
    }

    private static Func<int, int, int> FailAll() =>
        (min, max) => max - min <= 1 ? min : min + 1;

    private static string? FirstDrop(TreeShakeOutcome o) =>
        o.Drops.Count > 0 ? o.Drops[0].ItemId : null;

    private static int FirstDropCount(TreeShakeOutcome o) =>
        o.Drops.Count > 0 ? o.Drops[0].Count : 0;

    private static TreeShakeOutcome Shake(TreeShakeContext ctx, int zeroIndex,
        bool gold = false, params int[] after) =>
        TreeShakeRules.Roll(ctx, RollAt(zeroIndex, after), gold);

    [TestCase]
    [RequireGodotRuntime]
    public void ShakeTreePrefixBranchesAndFlagsMatchVanilla()
    {
        // TenthAnniversary + Not the Bees + not Drunk 1/50 Beenade.
        var beenade = TreeShakeRules.Roll(
            Ctx(TreeKind.Forest, tenth: true, notBees: true), RollAt(0, 15), false);
        AssertString(FirstDrop(beenade)).IsEqual("Beenade");
        AssertInt(FirstDropCount(beenade)).IsEqual(15);

        // For the Worthy TrapBomb 1136; Tenth+not Remix uses denominator 34/projectile 75.
        var fw = TreeShakeRules.Roll(Ctx(TreeKind.Forest, getGood: true), RollAt(0), false);
        AssertInt(fw.Projectiles.Count).IsEqual(1);
        AssertInt(fw.Projectiles[0]).IsEqual(1136);
        AssertInt(TreeShakeRules.GoodBombProjectileId(tenthAnniversary: false, remix: false)).IsEqual(1136);
        AssertInt(TreeShakeRules.GoodBombProjectileId(tenthAnniversary: true, remix: false)).IsEqual(75);
        AssertInt(TreeShakeRules.GoodBombProjectileId(tenthAnniversary: true, remix: true)).IsEqual(1136);
        var fwTenth = TreeShakeRules.Roll(
            Ctx(TreeKind.Forest, getGood: true, tenth: true), RollAt(0), false);
        AssertInt(fwTenth.Projectiles[0]).IsEqual(75);

        // Prefix item chain: 300/300/200/200/1000/1000/100/7/8/35/12.
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 0))).IsEqual("LivingWoodWand");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 1))).IsEqual("LeafWand");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Jungle), 2))).IsEqual("LivingMahoganyWand");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Jungle), 3))).IsEqual("LivingMahoganyLeafWand");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 4))).IsEqual("AxeFairyPetItem");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 5))).IsEqual("EucaluptusSap");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 6))).IsEqual("AcornSlingshot");
        var acorn = Shake(Ctx(TreeKind.Forest), 7, false, 2);
        AssertString(FirstDrop(acorn)).IsEqual("Acorn");
        AssertInt(FirstDropCount(acorn)).IsEqual(2);
        var mushroom = Shake(Ctx(TreeKind.Mushroom), 8, false, 1);
        AssertString(FirstDrop(mushroom)).IsEqual("MushroomGrassSeeds");
        AssertInt(FirstDropCount(mushroom)).IsEqual(1);
        var egg = Shake(Ctx(TreeKind.Forest, halloween: true), 9, false, 2);
        AssertString(FirstDrop(egg)).IsEqual("RottenEgg");
        AssertInt(FirstDropCount(egg)).IsEqual(2);
        var wood = Shake(Ctx(TreeKind.Jungle), 10, false, 3);
        AssertString(FirstDrop(wood)).IsEqual("RichMahogany");
        AssertInt(FirstDropCount(wood)).IsEqual(3);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TreeShakeExplosionProtectedTileRulesMatchVanilla()
    {
        // Vanilla Projectile.CanExplodeTile protected switch and dungeon/ore/seed gates.
        foreach (int protectedTile in new[]
                 {
                     26, 88, 121, 122, 150, 211, 226, 237, 248, 249, 250, 346, 470, 475,
                     504, 685, 686, 41, 43, 44, 677, 678, 679,
                 })
            AssertBool(TreeShakeRules.CanExplodeTile(protectedTile, hardmode: true,
                getGoodWorld: false, downedGolem: true)).OverrideFailureMessage(
                $"Tile {protectedTile} must be protected from Tree Shake explosion").IsFalse();

        foreach (int hardmodeOre in new[] { 107, 108, 111, 221, 222, 223 })
        {
            AssertBool(TreeShakeRules.CanExplodeTile(hardmodeOre, hardmode: true,
                getGoodWorld: true, downedGolem: true)).OverrideFailureMessage(
                $"{hardmodeOre} should stay protected without explodeHardmodeOres").IsFalse();
            AssertBool(TreeShakeRules.CanExplodeTile(hardmodeOre, hardmode: true,
                getGoodWorld: true, downedGolem: true, explodeHardmodeOres: true)).IsTrue();
        }

        AssertBool(TreeShakeRules.CanExplodeTile(37, hardmode: false, false, false)).IsFalse();
        AssertBool(TreeShakeRules.CanExplodeTile(37, hardmode: true, false, false)).IsTrue();
        AssertBool(TreeShakeRules.CanExplodeTile(58, hardmode: false, false, false)).IsFalse();
        AssertBool(TreeShakeRules.CanExplodeTile(77, hardmode: false, false, false,
            underworld: true)).IsFalse();
        AssertBool(TreeShakeRules.CanExplodeTile(77, hardmode: true, false, false,
            underworld: true)).IsTrue();
        AssertBool(TreeShakeRules.CanExplodeTile(48, hardmode: true, getGoodWorld: true,
            downedGolem: false)).IsFalse();
        AssertBool(TreeShakeRules.CanExplodeTile(232, hardmode: true, getGoodWorld: false,
            downedGolem: false)).IsTrue();
        AssertBool(TreeShakeRules.CanExplodeTile(137, hardmode: true, getGoodWorld: false,
            downedGolem: false)).IsFalse();
        AssertBool(TreeShakeRules.CanExplodeTile(137, hardmode: true, getGoodWorld: false,
            downedGolem: true)).IsTrue();
        AssertBool(TreeShakeRules.CanExplodeTile(1, hardmode: false, getGoodWorld: false,
            downedGolem: false)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShakeTreeCoinsCrittersAndBiomeBranchesMatchVanilla()
    {
        // Coins: copper 50..99, silver 1..20 (+bonus), gold 1..2 (+bonus).
        var copper = Shake(Ctx(TreeKind.Forest), 11, false, 75);
        AssertString(FirstDrop(copper)).IsEqual("CopperCoin");
        AssertInt(FirstDropCount(copper)).IsEqual(75);
        var gold = Shake(Ctx(TreeKind.Forest), 11, false, 75, 0, 1, 0);
        AssertString(FirstDrop(gold)).IsEqual("GoldCoin");
        AssertInt(FirstDropCount(gold)).IsEqual(2);
        var silver = Shake(Ctx(TreeKind.Forest), 11, false, 75, 1, 0, 5, 0, 4, 1);
        AssertString(FirstDrop(silver)).IsEqual("SilverCoin");
        AssertInt(FirstDropCount(silver)).IsEqual(9);

        // Critter branches.
        var critter = Shake(Ctx(TreeKind.Forest), 12, false, 2);
        AssertInt(critter.Spawns[0].NpcId).IsEqual(298);
        var goldCritter = Shake(Ctx(TreeKind.Forest), 12, true, 1);
        AssertInt(goldCritter.Spawns[0].NpcId).IsEqual(539);
        var fairy = Shake(Ctx(TreeKind.Hallowed, day: false), 13, false, 1);
        AssertInt(fairy.Spawns[0].NpcId).IsEqual(584);
        var owl = Shake(Ctx(TreeKind.Forest, day: false), 14);
        AssertInt(owl.Spawns[0].NpcId).IsEqual(611);
        var macaw = Shake(Ctx(TreeKind.Jungle), 15, false, 2);
        AssertInt(macaw.Spawns[0].NpcId).IsEqual(673);
        var raven = Shake(Ctx(TreeKind.Forest, day: false, halloween: true), 16);
        AssertInt(raven.Spawns[0].NpcId).IsEqual(301);
        var scatter = Shake(Ctx(TreeKind.Forest), 17, false, 0, 1, 2, 0, 1);
        AssertInt(scatter.Spawns.Count).IsEqual(5);
        AssertInt(scatter.Spawns[0].NpcId).IsEqual(74);
        AssertBool(scatter.Spawns[0].Scatter).IsTrue();
        AssertInt(scatter.Spawns[2].NpcId).IsEqual(298);
        var bees = Shake(Ctx(TreeKind.Jungle), 18, false, 0, 1, 0, 1, 0);
        AssertInt(bees.Spawns.Count).IsEqual(5);
        AssertInt(bees.Spawns[0].NpcId).IsEqual(210);
        AssertInt(bees.Spawns[1].NpcId).IsEqual(211);
        var seagull = Shake(Ctx(TreeKind.Palm), 19);
        AssertInt(seagull.Spawns[0].NpcId).IsEqual(603);
        AssertInt(Shake(Ctx(TreeKind.Crimson), 20).Spawns[0].NpcId).IsEqual(-22);
        AssertInt(Shake(Ctx(TreeKind.Corrupt), 21).Spawns[0].NpcId).IsEqual(-11);
        AssertInt(Shake(Ctx(TreeKind.Jungle, day: false), 22).Spawns[0].NpcId).IsEqual(51);
        AssertInt(Shake(Ctx(TreeKind.Jungle), 23).Projectiles[0]).IsEqual(655);
        AssertInt(Shake(Ctx(TreeKind.Forest), 24).Spawns[0].NpcId).IsEqual(356);
        AssertInt(Shake(Ctx(TreeKind.Forest), 24, true).Spawns[0].NpcId).IsEqual(444);
        AssertInt(Shake(Ctx(TreeKind.Ash, ashDeep: true), 25, false, 0).Spawns[0].NpcId).IsEqual(654);
        AssertInt(Shake(Ctx(TreeKind.Ash, ashDeep: true), 25, false, 1).Spawns[0].NpcId).IsEqual(653);
        var rope = Shake(Ctx(TreeKind.Ash, remix: true, ashDeep: true), 26, false, 30);
        AssertString(FirstDrop(rope)).IsEqual("Rope");
        AssertInt(FirstDropCount(rope)).IsEqual(30);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShakeTreeFruitBranchesAndEmptyFailuresMatchVanilla()
    {
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 26, false, 3))).IsEqual("Grapefruit");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Forest), 26, false, 0))).IsEqual("Apple");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Snow), 27, false, 0))).IsEqual("Cherry");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Snow), 27, false, 1))).IsEqual("Plum");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Jungle), 28, false, 0))).IsEqual("Pineapple");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Jungle), 28, false, 1))).IsEqual("Mango");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Palm), 29, false, 0))).IsEqual("Banana");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Palm), 29, false, 1))).IsEqual("Coconut");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Corrupt), 30, false, 0))).IsEqual("BlackCurrant");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Corrupt), 30, false, 1))).IsEqual("Elderberry");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Hallowed), 31, false, 0))).IsEqual("Starfruit");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Hallowed), 31, false, 1))).IsEqual("Dragonfruit");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Crimson), 32, false, 0))).IsEqual("Rambutan");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Crimson), 32, false, 1))).IsEqual("BloodOrange");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Ash), 33, false, 0))).IsEqual("SpicyPepper");
        AssertString(FirstDrop(Shake(Ctx(TreeKind.Ash), 33, false, 1))).IsEqual("Pomegranate");

        // All branches fail: no drops/spawns/projectiles.
        var empty = TreeShakeRules.Roll(Ctx(TreeKind.Forest), FailAll(), false);
        AssertInt(empty.Drops.Count).IsEqual(0);
        AssertInt(empty.Spawns.Count).IsEqual(0);
        AssertInt(empty.Projectiles.Count).IsEqual(0);

        // Palm oasis blocks palm-only branches.
        var oasis = TreeShakeRules.Roll(Ctx(TreeKind.Palm, palmOasis: true), FailAll(), false);
        AssertInt(oasis.Drops.Count).IsEqual(0);
        // Non-clear weather blocks butterfly branch.
        var rainy = TreeShakeRules.Roll(Ctx(TreeKind.Forest, raining: true), RollAt(24), false);
        AssertInt(rainy.Spawns.Count).IsEqual(0);
        var windy = TreeShakeRules.Roll(Ctx(TreeKind.Forest, windy: true), RollAt(24), false);
        AssertInt(windy.Spawns.Count).IsEqual(0);
        var night = TreeShakeRules.Roll(Ctx(TreeKind.Forest, day: false), RollAt(24), false);
        AssertInt(night.Spawns.Count).IsEqual(0);
    }
}
