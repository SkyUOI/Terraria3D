using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-TAVERNKEEP-HELP-REWARD-BATCH.</summary>
[TestSuite]
public partial class BartenderHelpTests
{
    [TestCase]
    public void VanillaBartenderHelpRewardConstantsAnd11LineCycle()
    {
        ModLoader.Initialize();
        AssertString(BartenderHelpSystem.RewardItemId).IsEqual("DefenderMedal");
        AssertInt(BartenderHelpSystem.RewardAmount).IsEqual(10);
        AssertInt(BartenderHelpSystem.HelpLineCount).IsEqual(11);
        AssertBool(ModLoader.Content.Items.ContainsKey("DefenderMedal"))
            .OverrideFailureMessage("DefenderMedal item must be registered").IsTrue();
        AssertString(BartenderHelpSystem.HelpLineKey(0)).IsEqual("Town.BartenderHelpText.Help_1");
        AssertString(BartenderHelpSystem.HelpLineKey(9)).IsEqual("Town.BartenderHelpText.Help_10");
        AssertString(BartenderHelpSystem.HelpLineKey(10)).IsEqual("Town.BartenderHelpText.Help_11");
        AssertString(BartenderHelpSystem.HelpLineKey(11)).IsEqual("Town.BartenderHelpText.Help_1");
        AssertString(BartenderHelpSystem.HelpLineKey(21)).IsEqual("Town.BartenderHelpText.Help_11");
        foreach (string key in new[]
        {
            "Town.BartenderSpecialText.FirstHelp",
            "Town.BartenderHelpText.Help_1", "Town.BartenderHelpText.Help_10",
            "Town.BartenderHelpText.Help_11",
        })
        {
            string text = TranslationServer.Translate(key).ToString();
            AssertBool(text != key && text.Length > 0)
                .OverrideFailureMessage($"missing BartenderHelp localization: {key}").IsTrue();
        }
    }
}
