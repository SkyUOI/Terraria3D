using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BUFF-FROSTBURN-ICHOR-DEBUFFS: vanilla BuffID 44 Frostburn (8 HP/s) and
/// BuffID 69 Ichor (-15 defense) registry, icons, localization and tick effects.
/// </summary>
[TestSuite]
public partial class FrostburnIchorBuffTests
{
    private static void Tick(BuffManager buffs, Player player, int frames, float delta)
    {
        for (int i = 0; i < frames; i++)
            buffs.Process(delta, player);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FrostburnAndIchorRegisteredWithIconsLocalizationAndEffects()
    {
        ModLoader.Initialize();
        BuffRegistry.SetRegistry(ModLoader.Content.Buffs);

        AssertBool(ModLoader.Content.Buffs.TryGetValue("Frostburn", out var frostburn))
            .OverrideFailureMessage("Frostburn buff must be registered").IsTrue();
        if (frostburn != null)
        {
            AssertString(frostburn.Name).IsEqual("Frostburn");
            AssertBool(frostburn.Category == BuffCategory.Debuff).IsTrue();
            AssertFloat(frostburn.DefaultDuration).IsEqual(6f);
            AssertBool(frostburn.Cancelable).IsFalse();
            AssertObject(frostburn.Effects).IsNotNull();
            if (frostburn.Effects != null)
            {
                AssertFloat(frostburn.Effects.DamagePerSec).IsEqual(8f);
                AssertInt(frostburn.Effects.DefenseBonus).IsEqual(0);
            }
        }

        AssertBool(ModLoader.Content.Buffs.TryGetValue("Ichor", out var ichor))
            .OverrideFailureMessage("Ichor buff must be registered").IsTrue();
        if (ichor != null)
        {
            AssertString(ichor.Name).IsEqual("Ichor");
            AssertBool(ichor.Category == BuffCategory.Debuff).IsTrue();
            AssertFloat(ichor.DefaultDuration).IsEqual(15f);
            AssertBool(ichor.Cancelable).IsFalse();
            AssertObject(ichor.Effects).IsNotNull();
            if (ichor.Effects != null)
            {
                AssertInt(ichor.Effects.DefenseBonus).IsEqual(-15);
                AssertFloat(ichor.Effects.DamagePerSec).IsEqual(0f);
            }
        }

        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_44.png"))
            .OverrideFailureMessage("missing vanilla Buff_44.png").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_69.png"))
            .OverrideFailureMessage("missing vanilla Buff_69.png").IsTrue();

        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[]
                {
                    "Game.BuffName.Frostburn", "Game.BuffDescription.Frostburn",
                    "Game.BuffName.Ichor", "Game.BuffDescription.Ichor",
                })
                {
                    string text = TranslationServer.Translate(key).ToString();
                    AssertBool(text != key && text.Length > 0)
                        .OverrideFailureMessage($"missing debuff localization ({locale}): {key}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }

        var player = new Player { Health = 50, HealthMax = 100 };
        try
        {
            player.Buffs.ApplyBuff("Frostburn", 6f, log: false);
            Tick(player.Buffs, player, 60, 1f / 60f);
            AssertInt(player.Health).OverrideFailureMessage(
                "Frostburn 8 HP/s should deal 8 damage over one second").IsEqual(42);
            Tick(player.Buffs, player, 30, 1f / 60f);
            AssertInt(player.Health).OverrideFailureMessage(
                "Frostburn should deal 4 more damage over half a second").IsEqual(38);

            player.Buffs.RemoveBuff("Frostburn");
            player.Buffs.ApplyBuff("Ichor", 15f, log: false);
            Tick(player.Buffs, player, 1, 1f / 60f);
            var combined = player.Buffs.GetCombinedEffects();
            AssertInt(combined.DefenseBonus).OverrideFailureMessage(
                "Ichor must reduce defense by 15").IsEqual(-15);
            AssertFloat(combined.DamagePerSec).IsEqual(0f);
        }
        finally
        {
            player.Free();
        }
    }
}
