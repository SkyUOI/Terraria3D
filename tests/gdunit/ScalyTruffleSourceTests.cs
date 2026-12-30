using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SCALYTRUFFLE-FISHING-OVERLAP: vanilla 1.4.6.2 GameContentFishDropPopulator
/// ScalyTruffle (2429) rules: Legendary 2/3 roll in Corruption/Crimson/Hallow drops when
/// ZoneSnow + rolled Corruption/Crimson or ZoneHallow + HardMode + heightLevel 3.
/// </summary>
[TestSuite]
public partial class ScalyTruffleSourceTests
{
    private static readonly FishingCatchContext Base = new(
        HardMode: false, InWater: true, InLava: false, InHoney: false, CanFishInLava: false,
        Crate: false, Common: false, Uncommon: false, Rare: false, VeryRare: false, Legendary: true,
        BloodMoon: false, DidNotUseCombatBook: true, DownedBoss3: false, Water1000: false,
        RolledCorruption: false, RolledCrimson: false, RolledJungle: false, RolledSnow: false,
        RolledDesert: false, ZoneHallow: false, ZoneSnow: false, ZoneDesert: false,
        ZoneBeach: false, Ocean: false, ZoneDungeon: false, GlowingMushrooms: false, HeightLevel: 3);

    private static string Catch(FishingCatchContext context, params int[] rolls)
    {
        var queue = new Queue<int>(rolls);
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        return FishingLoot.SelectCatch(context, Next) ?? string.Empty;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ScalyTruffleFishingRulesMatchVanillaDropOrderAndConditions()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertBool(items.ContainsKey("ScalyTruffle")).OverrideFailureMessage("Missing ScalyTruffle item").IsTrue();
        var info = items["ScalyTruffle"];
        AssertInt(info.MaxStack).OverrideFailureMessage("ScalyTruffle maxStack 1").IsEqual(1);
        AssertBool(info.Category == ItemCategory.Accessory).OverrideFailureMessage("ScalyTruffle Accessory").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_2429.png"))
            .OverrideFailureMessage("Missing vanilla Item_2429.png").IsTrue();
        AssertObject(ItemIcons.Icon("ScalyTruffle")).OverrideFailureMessage("ScalyTruffle icon mapping").IsNotNull();
        string key = "Items.ItemName.ScalyTruffle";
        string translated = TranslationServer.Translate(key).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != key && !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized ScalyTruffle name").IsTrue();

        // RareDrops always roll FrogLeg 1/5, BalloonPufferfish 1/5, ZephyrFish 1/10 and
        // BombFish 1/5 (BombFish then checks rarity !legendary && !veryrare && uncommon).
        // ScalyTruffle then rolls Next(3) < 2 in Corruption/Crimson/Hallow block order.
        foreach (var context in new[]
                 {
                     Base with { RolledCorruption = true, ZoneSnow = true, RolledSnow = true, HardMode = true },
                     Base with { RolledCrimson = true, ZoneSnow = true, RolledSnow = true, HardMode = true },
                     Base with { ZoneHallow = true, ZoneSnow = true, RolledSnow = true, HardMode = true },
                 })
        {
            AssertString(Catch(context, 1, 1, 1, 1, 0)).OverrideFailureMessage("ScalyTruffle roll 0/3").IsEqual("ScalyTruffle");
            AssertString(Catch(context, 1, 1, 1, 1, 1)).OverrideFailureMessage("ScalyTruffle roll 1/3").IsEqual("ScalyTruffle");
            AssertBool(Catch(context, 1, 1, 1, 1, 2) != "ScalyTruffle")
                .OverrideFailureMessage("ScalyTruffle roll 2/3 must fail").IsTrue();
        }

        // Non-HardMode, wrong height level, and missing ZoneSnow/corruption never match.
        var corruptSnow = Base with { RolledCorruption = true, ZoneSnow = true, RolledSnow = true, HardMode = true };
        AssertBool(Catch(corruptSnow with { HardMode = false }, 1, 1, 1, 1, 0) != "ScalyTruffle").IsTrue();
        AssertBool(Catch(corruptSnow with { HeightLevel = 2 }, 1, 1, 1, 1, 0) != "ScalyTruffle").IsTrue();
        AssertBool(Catch(corruptSnow with { ZoneSnow = false }, 1, 1, 1, 1, 0) != "ScalyTruffle").IsTrue();
        AssertBool(Catch(corruptSnow with { RolledCorruption = false }, 1, 1, 1, 1, 0) != "ScalyTruffle").IsTrue();
        // Snow without any infection resolves to SnowDrops: after RareDrops' four rolls,
        // FrostDaggerfish 1/12 + 1/6, FrostMinnow/AtlanticCod 1/1 and SpecularFish Any 1/3.
        AssertString(Catch(Base with { RolledSnow = true, ZoneSnow = true, HardMode = true },
                1, 1, 1, 1, 1, 1, 0, 0, 0))
            .OverrideFailureMessage("Snow-only legendary roll should reach SnowDrops").IsEqual("SpecularFish");
    }
}
