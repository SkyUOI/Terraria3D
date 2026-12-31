using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// POT-LOOT-VANILLA-SOURCES:
/// Vanilla WorldGen.SpawnThingsFromPot (WorldGen.cs:48143-48721) depth/styled rolls for
/// breakable pots, ported in src/items/PotLoot.cs. These tests drive every branch with a
/// scripted RNG sequence — matching vanilla call order (potion stash check first, then
/// the dedicated-server roll, then the num10 main roll) — and assert exact outputs.
/// </summary>
[TestSuite]
public partial class PotLootTests
{
    /// <summary>Scripted vanilla Next(min, max) stream (exclusive upper bound).</summary>
    private sealed class ScriptedRandom
    {
        private readonly Queue<int> _values = new();

        public ScriptedRandom Enqueue(params int[] values)
        {
            foreach (int v in values) _values.Enqueue(v);
            return this;
        }

        public PotLoot.RollNext Next => (min, max) =>
        {
            if (max <= min) return min;
            int value = _values.Dequeue();
            return Math.Clamp(value, min, max - 1);
        };
    }

    /// <summary>Per-test seeded RNG stream; independent instances keep parallel gdUnit
    /// workers from interleaving one shared generator.</summary>
    private static PotLoot.RollNext SeededNext(int seed)
    {
        var rng = new Random(seed);
        return (min, max) => max <= min ? min : rng.Next(min, max);
    }

    /// <summary>
    /// Main-line roll with the two mandatory gates pre-seeded: the dungeon Golden Key
    /// roll (WorldGen.cs:48225) always consumes Next(0,35) before the 1/45 potion-stash
    /// check (even without a dungeon wall), so <paramref name="potionRoll"/> is the potion
    /// gate and <paramref name="rest"/> follows into the num10 main roll.
    /// </summary>
    private static ScriptedRandom MainRoll(int potionRoll, params int[] rest)
    {
        var rng = new ScriptedRandom().Enqueue(1); // Golden Key gate miss
        rng.Enqueue(potionRoll);
        rng.Enqueue(rest);
        return rng;
    }

    private static PotLoot.Context BaseContext(PotLoot.RollNext next,
        PotLoot.PotDepthBand depth = PotLoot.PotDepthBand.UpperCavern, int style = 0) =>
        new()
        {
            Next = next,
            Depth = depth,
            PotStyle = style,
        };

    private static List<string> Ids(PotLoot.Result result) =>
        result.Drops.Select(d => d.ItemId).ToList();

    // ── Lucky Coin Portal ────────────────────────────────────────────────

    [TestCase]
    public void LuckRollOfZeroSpawnsCoinPortalInsteadOfLoot()
    {
        var ctx = BaseContext(new ScriptedRandom().Next);
        ctx.LuckRoll = _ => 0;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertBool(result.CoinPortal).IsTrue();
        AssertInt(result.Drops.Count).IsEqual(0);
    }

    [TestCase]
    public void LuckRangeGrowsWithStyleCoinMultiplier()
    {
        // WorldGen.cs:48214: range = 500 / ((num + 1) / 2); temple styles (10x -> num 7)
        // shrink the luck window to 125 while base pots stay at 500.
        int baseRange = 0, templeRange = 0;
        var ctx = BaseContext(SeededNext(7));
        ctx.LuckRoll = range =>
        {
            baseRange = range;
            return 1;
        };
        PotLoot.Roll(ctx);
        var temple = BaseContext(SeededNext(8), style: 25);
        temple.LuckRoll = range =>
        {
            templeRange = range;
            return 1;
        };
        PotLoot.Roll(temple);
        AssertInt(baseRange).IsEqual(500);
        AssertInt(templeRange).IsEqual(125);
    }

    // ── Dungeon wall Golden Key (CheckPot WorldGen.cs:48225) ─────────────

    [TestCase]
    public void DungeonWallPotDropsGoldenKeyOnZeroRoll()
    {
        var rng = new ScriptedRandom().Enqueue(0);
        var ctx = BaseContext(rng.Next);
        ctx.HasDungeonWall = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("GoldenKey");
    }

    [TestCase]
    public void DungeonWallGoldenKeyRequiresBelowSurfaceDepths()
    {
        // The key roll happens before the potion stash; surface pots fall through.
        var rng = new ScriptedRandom().Enqueue(0, 1, 1, 2); // key gate 0, potion miss, num10, torch amount
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.Surface);
        ctx.HasDungeonWall = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertBool(result.Drops.Any(d => d.ItemId == "GoldenKey")).IsFalse();
        AssertThat(Ids(result)).ContainsExactly("Torch");
    }

    // ── Potion stash (WorldGen.cs:48283-48441) ───────────────────────────

    [TestCase]
    public void SurfacePotionStashRollsIronskinOnZero()
    {
        var rng = MainRoll(0, 0);
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.Surface);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("IronskinPotion");
    }

    [TestCase]
    public void UpperCavernRollSevenStacksMiningPlusRecallPotion()
    {
        // WorldGen.cs:48339: independent `num7 >= 7` if stacks RecallPotion on top of
        // the num7 == 7 MiningPotion drop.
        var rng = MainRoll(0, 7, 2);
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.UpperCavern);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("MiningPotion", "RecallPotion");
        AssertInt(result.Drops[1].Amount).IsEqual(2);
    }

    [TestCase]
    public void UnderworldStashRollsObsidianSkinAndPotionOfReturn()
    {
        // WorldGen.cs:48404 + 48436: underworld roll 3 -> ObsidianSkinPotion, then a
        // separate 1/5 roll adds PotionOfReturn.
        var rng = MainRoll(0, 3, 0);
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.Underworld);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("ObsidianSkinPotion", "PotionOfReturn");
    }

    [TestCase]
    public void ExpertDoublesThePotionStashChance()
    {
        // WorldGen.cs:48283: expert mode rolls Main.rand.Next(45) a second time.
        var rng = MainRoll(44, 0, 0);
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.Surface);
        ctx.ExpertMode = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("IronskinPotion");
    }

    // ── Dedicated server Wormhole Potion (WorldGen.cs:48443) ─────────────

    [TestCase]
    public void DedicatedServersRollWormholePotions()
    {
        var rng = MainRoll(1, 0);
        var ctx = BaseContext(rng.Next);
        ctx.DedicatedServer = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("WormholePotion");
    }

    // ── Heart branch (WorldGen.cs:48471-48485) ───────────────────────────

    [TestCase]
    public void HurtPlayersRollHeartPickupsOnZero()
    {
        var rng = MainRoll(1, 0, 0);
        var ctx = BaseContext(rng.Next);
        ctx.PlayerHurt = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("Heart");
        AssertInt(result.Drops[0].Amount).IsEqual(2);
    }

    [TestCase]
    public void HealthyPlayersWithNoTorchesRerollIntoTorches()
    {
        // num10 == 0 falls through to the torch branch via the scarcity gate.
        var rng = MainRoll(1, 0, 2);
        var ctx = BaseContext(rng.Next);
        ctx.TorchCount = 5;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("Torch");
        AssertInt(result.Drops[0].Amount).IsEqual(2);
    }

    // ── Torch branch (WorldGen.cs:48498-48544) ───────────────────────────

    [TestCase]
    public void CrimsonStylePotsDropCrimsonTorchesWithBonus()
    {
        var rng = MainRoll(1, 1, 2, 2);
        var ctx = BaseContext(rng.Next, style: 22);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("CrimsonTorch");
        AssertInt(result.Drops[0].Amount).IsEqual(4); // Next(2,7)=2 + crimson Next(2,7)=2
    }

    [TestCase]
    public void WaterloggedPotsStoreGlowsticks()
    {
        var rng = MainRoll(1, 1, 2, 2);
        var ctx = BaseContext(rng.Next);
        ctx.InLiquid = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("Glowstick");
    }

    [TestCase]
    public void SnowStylePotsDropIceTorchesWithoutBiomeBonus()
    {
        var rng = MainRoll(1, 1, 2, 2);
        var ctx = BaseContext(rng.Next, style: 4);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("IceTorch");
        AssertInt(result.Drops[0].Amount).IsEqual(2);
    }

    // ── Vampire seed wood (WorldGen.cs:48487-48496) ──────────────────────

    [TestCase]
    public void VampireSeedJunglePotsStoreRichMahogany()
    {
        var rng = MainRoll(1, 0, 0, 15);
        var ctx = BaseContext(rng.Next, style: 7);
        ctx.VampireWorld = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("RichMahogany");
        AssertInt(result.Drops[0].Amount).IsEqual(15);
    }

    // ── Ammo branch (WorldGen.cs:48547-48560) ────────────────────────────

    [TestCase]
    public void PreHardmodeAboveRockLayerHalfRollsShurikens()
    {
        var rng = MainRoll(1, 2, 10, 0); // ammo amount roll first, then the variant gate
        var ctx = BaseContext(rng.Next);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("Shuriken");
        AssertInt(result.Drops[0].Amount).IsEqual(10);
    }

    [TestCase]
    public void UnderworldPotsDropHellfireArrows()
    {
        // Vanilla skips the above-rock shuriken roll when flag (j < rockLayer) is false.
        var rng = MainRoll(1, 2, 15);
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.Underworld);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("HellfireArrow");
    }

    [TestCase]
    public void HardmodePotsRollUnholyArrowsOnZero()
    {
        var rng = MainRoll(1, 2, 1, 1, 15);
        var ctx = BaseContext(rng.Next);
        ctx.HardMode = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("UnholyArrow");
    }

    // ── Healing branch (WorldGen.cs:48561-48572) ─────────────────────────

    [TestCase]
    public void PreHardmodeSurfacePotsDropLesserHealingPotions()
    {
        var rng = MainRoll(1, 3);
        var ctx = BaseContext(rng.Next);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("LesserHealingPotion");
        AssertInt(result.Drops[0].Amount).IsEqual(1);
    }

    [TestCase]
    public void HardmodePotsDropFullHealingPotions()
    {
        var rng = MainRoll(1, 3);
        var ctx = BaseContext(rng.Next);
        ctx.HardMode = true;
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("HealingPotion");
        AssertInt(result.Drops[0].Amount).IsEqual(1);
    }

    // ── Bomb branch (WorldGen.cs:48573-48586) ────────────────────────────

    [TestCase]
    public void DesertStylePotsHideScarabBombs()
    {
        var rng = MainRoll(1, 4, 2);
        var ctx = BaseContext(rng.Next, style: 34);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("ScarabBomb");
        AssertInt(result.Drops[0].Amount).IsEqual(3); // Next(0,4)=2 + 1
    }

    // ── Rope branch (WorldGen.cs:48589-48593) ────────────────────────────

    [TestCase]
    public void PreHardmodePotsDropRopeCoilsOnRollFive()
    {
        var rng = MainRoll(1, 5, 20);
        var ctx = BaseContext(rng.Next);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("Rope");
        AssertInt(result.Drops[0].Amount).IsEqual(20);
    }

    // ── Coin branch (WorldGen.cs:48595-48721) ────────────────────────────

    [TestCase]
    public void CoinRollsDenominateAndNeverGoNegative()
    {
        // Base 300 copper (LowerCavern pays no depth multiplier) with all bonus
        // multipliers missing: splits into exactly 3 silver coins.
        var rng = MainRoll(1, 6,
            100,           // base value offset -> 200 + 100 = 300
            0,             // jitter multiplier no-op
            1, 1, 1, 1, 1, // five bonus gates all miss
            1);            // silver split gate miss keeps 3
        var ctx = BaseContext(rng.Next, depth: PotLoot.PotDepthBand.LowerCavern);
        PotLoot.Result result = PotLoot.Roll(ctx);
        AssertThat(Ids(result)).ContainsExactly("SilverCoin");
        AssertInt(result.Drops[0].Amount).IsEqual(3);
    }

    private static long CoinValue(PotLoot.Context ctx)
    {
        PotLoot.Result result = PotLoot.Roll(ctx);
        return result.Drops.Sum(d => d.ItemId switch
        {
            "CopperCoin" => (long)d.Amount,
            "SilverCoin" => d.Amount * 100L,
            "GoldCoin" => d.Amount * 10000L,
            "PlatinumCoin" => d.Amount * 1000000L,
            _ => 0,
        });
    }

    [TestCase]
    public void TempleStylePotsPayAboutSevenTimesTheCoins()
    {
        // WorldGen.cs:48180-48181: styles 25-27 pay num = 10 -> (10 * 2 + 1) / 3 = 7x.
        // Paired seeds: both runs draw identical streams, isolating the style multiplier.
        long baseTotal = 0, templeTotal = 0;
        for (int i = 0; i < 300; i++)
        {
            baseTotal += CoinValue(BaseContext(SeededNext(4000 + i)));
            templeTotal += CoinValue(BaseContext(SeededNext(4000 + i), style: 25));
        }

        float ratio = templeTotal / (float)Math.Max(1, baseTotal);
        AssertBool(MathF.Abs(ratio - 7f) < 1.2f)
            .OverrideFailureMessage($"temple/base coin ratio {ratio} should be ~7x").IsTrue();
    }

    [TestCase]
    public void BossProgressRaisesPotCoinValues()
    {
        // Three 1.1x boss multipliers = 1.331x; paired seeds isolate the multipliers.
        long plain = 0, bosses = 0;
        for (int i = 0; i < 300; i++)
        {
            plain += CoinValue(BaseContext(SeededNext(8000 + i)));
            var ctx = BaseContext(SeededNext(8000 + i));
            ctx.DownedBoss1 = ctx.DownedBoss2 = ctx.DownedBoss3 = true;
            bosses += CoinValue(ctx);
        }

        float ratio = bosses / (float)Math.Max(1, plain);
        AssertBool(MathF.Abs(ratio - 1.331f) < 0.25f)
            .OverrideFailureMessage($"boss/plain coin ratio {ratio} should be ~1.331x").IsTrue();
    }
}
