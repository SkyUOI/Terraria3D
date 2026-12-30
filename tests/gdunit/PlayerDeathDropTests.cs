using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// PLAYER-DEATH-DROP-ITEMS-COINS: pure vanilla Player.DropItems / DropCoins rule audit
/// (Player.cs:45388-45491, KillMe Player.cs:32130-32221).
/// </summary>
[TestSuite]
public partial class PlayerDeathDropTests
{
    [TestCase]
    public void DifficultyLargeGemAndStarterToolRulesMatchVanilla()
    {
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("Classic")).IsTrue();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("Softcore")).IsTrue();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("Creative")).IsTrue();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop(null)).IsTrue();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("")).IsTrue();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("Mediumcore")).IsFalse();
        AssertBool(PlayerDeathDropRules.UsesGemsOnlyDrop("Hardcore")).IsFalse();

        foreach (string gem in new[]
                 {
                     "LargeAmethyst", "LargeTopaz", "LargeSapphire", "LargeEmerald",
                     "LargeRuby", "LargeDiamond", "LargeAmber",
                 })
            AssertBool(PlayerDeathDropRules.IsLargeGem(gem)).OverrideFailureMessage(gem).IsTrue();
        foreach (string other in new[] { "Amethyst", "Ruby", "DirtBlock", "CopperCoin", "", null })
            AssertBool(PlayerDeathDropRules.IsLargeGem(other)).OverrideFailureMessage($"unexpected large gem '{other ?? "null"}'").IsFalse();

        foreach (string tool in new[] { "CopperShortsword", "CopperPickaxe", "CopperAxe" })
            AssertBool(PlayerDeathDropRules.IsStarterTool(tool)).OverrideFailureMessage(tool).IsTrue();
        foreach (string other in new[] { "IronPickaxe", "WoodenSword", "DirtBlock", "", null })
            AssertBool(PlayerDeathDropRules.IsStarterTool(other)).OverrideFailureMessage($"unexpected starter tool '{other ?? "null"}'").IsFalse();
    }

    [TestCase]
    public void CoinDropFractionsMatchClassicExpertMasterAndJourney()
    {
        // Vanilla DropCoins: keep stack/2 on Classic/Journey, stack/4 on Expert,
        // keep 0 (drop everything) on Master. Integer division rounds toward zero.
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(5, "Classic")).IsEqual(2);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(5, "Classic")).IsEqual(3);
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(1, "Classic")).IsEqual(0);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(1, "Classic")).IsEqual(1);
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(99, "Journey")).IsEqual(49);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(99, "Journey")).IsEqual(50);

        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(4, "Expert")).IsEqual(1);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(4, "Expert")).IsEqual(3);
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(3, "Expert")).IsEqual(0);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(3, "Expert")).IsEqual(3);
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(99, "Expert")).IsEqual(24);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(99, "Expert")).IsEqual(75);

        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(100, "Master")).IsEqual(0);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(100, "Master")).IsEqual(100);
        AssertInt(PlayerDeathDropRules.CoinsKeptOnDeath(0, "Classic")).IsEqual(0);
        AssertInt(PlayerDeathDropRules.CoinsDroppedOnDeath(0, "Classic")).IsEqual(0);
    }
}
