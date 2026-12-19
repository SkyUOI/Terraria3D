using GdUnit4;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-SPECIAL-NPC-HAPPINESS-ACTIONS-BATCH.</summary>
[TestSuite]
public partial class SpecialNpcHappinessTests
{
    [TestCase]
    public void VanillaProcessMoodEarlyReturnNpcSet()
    {
        // ShopHelper.ProcessMood: type 368, type 453, IsTownPet and IsNotReallyTownNPC (37/368/453).
        foreach (string id in new[]
        {
            "TravellingMerchant", "SkeletonMerchant", "OldMan",
            "TownCat", "TownDog", "TownBunny",
            "TownSlimeBlue", "TownSlimeGreen", "TownSlimeOld", "TownSlimePurple",
            "TownSlimeRainbow", "TownSlimeRed", "TownSlimeYellow", "TownSlimeCopper",
        })
            AssertBool(NpcHappiness.ShowsHappinessReport(id))
                .OverrideFailureMessage($"special NPC should skip happiness: {id}").IsFalse();

        foreach (string id in new[]
        {
            "Guide", "Merchant", "Nurse", "ArmsDealer", "Dryad", "Demolitionist", "DyeTrader",
            "GoblinTinkerer", "Clothier", "Wizard", "Mechanic", "Steampunker", "BestiaryGirl",
            "Golfer", "Cyborg", "PartyGirl", "WitchDoctor", "Pirate", "Stylist", "Truffle",
            "Painter", "Princess", "SantaClaus", "Angler", "TaxCollector", "Tavernkeep",
        })
            AssertBool(NpcHappiness.ShowsHappinessReport(id))
                .OverrideFailureMessage($"town NPC should keep happiness: {id}").IsTrue();

        AssertBool(NpcHappiness.ShowsHappinessReport(null)).IsFalse();
        AssertBool(NpcHappiness.ShowsHappinessReport("")).IsFalse();
    }
}
