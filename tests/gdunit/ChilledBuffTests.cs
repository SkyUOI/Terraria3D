using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BUFF-CHILLED-ICY-BREATH: vanilla BuffID 46 Chilled registration, icon asset,
/// 0.75x speed effect and localized name/description.
/// </summary>
[TestSuite]
public partial class ChilledBuffTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ChilledBuffRegisteredWithIconLocalizationAndSpeedEffect()
    {
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Buffs.TryGetValue("Chilled", out var buff))
            .OverrideFailureMessage("Chilled buff must be registered").IsTrue();
        if (buff != null)
        {
            AssertString(buff.Name).IsEqual("Chilled");
            AssertBool(buff.Category == BuffCategory.Debuff).IsTrue();
            AssertFloat(buff.DefaultDuration).IsEqual(25f);
            AssertBool(buff.Cancelable).IsFalse();
            AssertObject(buff.Effects).IsNotNull();
            AssertFloat(buff.Effects!.SpeedMultiplier).IsEqual(-0.25f);
        }

        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_46.png"))
            .OverrideFailureMessage("missing vanilla Buff_46.png").IsTrue();

        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[] { "Game.BuffName.Chilled", "Game.BuffDescription.Chilled" })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing Chilled localization ({locale}): {key}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
    }
}
