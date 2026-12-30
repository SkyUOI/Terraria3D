using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BUFF-STONED-MEDUSA: vanilla BuffID 156 Stoned registration, Buff_156 icon,
/// localized name/description, 20*EnemyDamageMultiplier burst and fall formula.
/// </summary>
[TestSuite]
public partial class StonedBuffTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void StonedBuffRegisteredWithIconLocalizationAndDamageHelpers()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Stoned", out var buff))
            .OverrideFailureMessage("Stoned buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Stoned");
            AssertBool(buff.Category == BuffCategory.Debuff).IsTrue();
            AssertFloat(buff.DefaultDuration).IsEqual(5.5f);
            AssertBool(buff.Cancelable).IsFalse();
            AssertObject(buff.Effects).IsNull();
        }

        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_156.png"))
            .OverrideFailureMessage("missing vanilla Buff_156.png").IsTrue();

        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                string nameKey = "Game.BuffName.Stoned";
                string descKey = "Game.BuffDescription.Stoned";
                string name = TranslationServer.Translate(nameKey).ToString();
                string desc = TranslationServer.Translate(descKey).ToString();
                AssertBool(name != nameKey && name.Length > 0)
                    .OverrideFailureMessage($"missing Stoned name ({locale})").IsTrue();
                AssertBool(desc != descKey && desc.Length > 0)
                    .OverrideFailureMessage($"missing Stoned description ({locale})").IsTrue();
            }
            TranslationServer.SetLocale("en-US");
            AssertString(TranslationServer.Translate("Game.BuffName.Stoned").ToString())
                .IsEqual("Stoned");
            AssertString(TranslationServer.Translate("Game.BuffDescription.Stoned").ToString())
                .IsEqual("You are completely petrified!");
            TranslationServer.SetLocale("zh-Hans");
            AssertString(TranslationServer.Translate("Game.BuffName.Stoned").ToString())
                .IsEqual("石化");
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }

        // Vanilla Player.Update: (int)(20.0 * EnemyDamageMultiplier.Sample(difficulty)).
        AssertInt(Player.StonedBurstDamage("Journey")).IsEqual(10);
        AssertInt(Player.StonedBurstDamage("Classic")).IsEqual(20);
        AssertInt(Player.StonedBurstDamage("Expert")).IsEqual(40);
        AssertInt(Player.StonedBurstDamage("Master")).IsEqual(60);
        AssertInt(Player.StonedBurstDamage("Legendary")).IsEqual(106);

        // Vanilla landing while stoned: (int)(((float)num11 * gravDir - 2f) * 20f).
        AssertInt(Player.StonedFallDamage(-1)).IsEqual(0);
        AssertInt(Player.StonedFallDamage(0)).IsEqual(0);
        AssertInt(Player.StonedFallDamage(2)).IsEqual(0);
        AssertInt(Player.StonedFallDamage(3)).IsEqual(20);
        AssertInt(Player.StonedFallDamage(4)).IsEqual(40);
        AssertInt(Player.StonedFallDamage(5)).IsEqual(60);
    }
}
