using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-NURSE-DRYAD-SERVICES-BATCH Dryad Joja Cola Purify action.</summary>
[TestSuite]
public partial class DryadStardewTests
{
    [TestCase]
    public void VanillaStardewDryadColaItemAndLocalization()
    {
        ModLoader.Initialize();
        AssertString(DryadStardewSystem.ColaItemId).IsEqual("JojaCola");
        AssertBool(ModLoader.Content.Items.ContainsKey("JojaCola"))
            .OverrideFailureMessage("JojaCola must be registered").IsTrue();
        foreach (string key in new[]
        {
            "Game.StardewTalk.GiveColaButtonText",
            "Game.StardewTalk.PlayerGivesCola",
            "Game.StardewTalk.PlayerHasColaAndIsHoldingIt",
            "Game.StardewTalk.PlayerHasColaButIsNotHoldingIt",
        })
        {
            string text = TranslationServer.Translate(key).ToString();
            AssertBool(text != key && text.Length > 0)
                .OverrideFailureMessage($"missing Stardew localization: {key}").IsTrue();
        }
    }
}
