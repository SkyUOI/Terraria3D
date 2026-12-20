using System;
using System.Text.Json;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-INFO-GADGETS-HUD-BATCH (vanilla informational accessories).</summary>
[TestSuite]
public partial class InfoGadgetTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaInfoGadgetsIconsTextsAndSaveField()
    {
        ModLoader.Initialize();
        string prev = TranslationServer.GetLocale();
        try
        {
            int[] itemIds =
            [
                15, 16, 17, 18, 393, 395, 707, 708, 709, 3036, 3037, 3084, 3095,
                3096, 3099, 3102, 3118, 3119, 3120, 3121, 3122, 3123, 3124,
                5358, 5359, 5360, 5361, 5437,
            ];
            foreach (int id in itemIds)
            {
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{id}.png"))
                    .OverrideFailureMessage($"missing info item icon Item_{id}.png").IsTrue();
            }

            var expectedItems = new (string Id, string En, string Zh)[]
            {
                ("CopperWatch", "Copper Watch", "铜表"),
                ("SilverWatch", "Silver Watch", "银表"),
                ("GoldWatch", "Gold Watch", "金表"),
                ("TinWatch", "Tin Watch", "锡表"),
                ("TungstenWatch", "Tungsten Watch", "钨表"),
                ("PlatinumWatch", "Platinum Watch", "铂金表"),
                ("DepthMeter", "Depth Meter", "深度计"),
                ("Compass", "Compass", "罗盘"),
                ("GPS", "GPS", "全球定位系统"),
                ("WeatherRadio", "Weather Radio", "天气收音机"),
                ("Sextant", "Sextant", "六分仪"),
                ("FishermansGuide", "Fisherman's Pocket Guide", "渔民袖珍宝典"),
                ("FishFinder", "Fish Finder", "探鱼器"),
                ("Radar", "Radar", "雷达"),
                ("TallyCounter", "Tally Counter", "杀怪计数器"),
                ("Stopwatch", "Stopwatch", "秒表"),
                ("MetalDetector", "Metal Detector", "金属探测器"),
                ("LifeformAnalyzer", "Lifeform Analyzer", "生命体分析机"),
                ("DPSMeter", "DPS Meter", "每秒伤害计数器"),
                ("GoblinTech", "Goblin Tech", "哥布林数据仪"),
                ("REK", "R.E.K. 3000", "R.E.K.3000"),
                ("PDA", "PDA", "个人数字助手"),
                ("CellPhone", "Cell Phone", "手机"),
                ("ShellphoneDummy", "Shellphone", "贝壳电话"),
            };
            foreach (var (id, en, zh) in expectedItems)
            {
                AssertBool(ModLoader.Content.Items.TryGetValue(id, out _))
                    .OverrideFailureMessage($"missing info item {id}").IsTrue();
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool english = locale == "en-US";
                    AssertString(TranslationServer.Translate($"Items.ItemName.{id}").ToString())
                        .IsEqual(english ? en : zh);
                }
            }

            for (int i = 3; i <= 13; i++)
                AssertBool(ResourceLoader.Exists($"res://resources/images/InfoIcon_{i}.png"))
                    .OverrideFailureMessage($"missing InfoIcon_{i}.png").IsTrue();

            var labels = new (int Id, string En, string Zh)[]
            {
                (95, "Time", "时间"), (96, "Weather", "天气"), (97, "Fishing", "钓鱼"),
                (98, "Position", "位置"), (99, "Depth", "深度"), (100, "Creature Count", "生物数"),
                (101, "Kill Count", "击杀数"), (102, "Moon Phase", "月相"),
                (103, "Movement Speed", "移动速度"), (104, "Treasure", "宝藏"),
                (105, "Rare Creatures", "稀有生物"), (106, "Damage Per Second", "每秒伤害"),
            };
            foreach (var (id, en, zh) in labels)
            {
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool english = locale == "en-US";
                    AssertString(TranslationServer.Translate($"Legacy.LegacyInterface.{id}").ToString())
                        .IsEqual(english ? en : zh);
                }
            }

            var formatKeys = new[]
            {
                "Main.GameUI.FishingPower", "Main.GameUI.DPS", "Main.GameUI.Speed",
                "Main.GameUI.Depth", "Main.GameUI.OreDetected", "Main.GameUI.EnemiesNearby",
                "Main.GameUI.CompassEast", "Main.GameUI.CompassWest",
            };
            foreach (string key in formatKeys)
            {
                string en = TranslationServer.Translate(key).ToString();
                AssertBool(en != key && en.Contains("{0}"))
                    .OverrideFailureMessage($"missing/unformatted {key}").IsTrue();
            }
            TranslationServer.SetLocale("zh-Hans");
            AssertString(TranslationServer.Translate("Main.GameUI.TimeAtMorning").ToString()).IsEqual("上午");
            AssertString(TranslationServer.Translate("Main.GameUI.FullMoon").ToString()).IsEqual("满月");
            AssertString(TranslationServer.Translate("Main.GameUI.NoEnemiesNearby").ToString()).IsEqual("附近没有敌人");

            // hideInfo persistence field round-trips and missing field keeps legacy defaults.
            var saved = new PlrData("tester") { HideInfo = new bool[Player.InfoHideSlotCount] };
            saved.HideInfo[0] = true;
            saved.HideInfo[12] = true;
            string json = JsonSerializer.Serialize(saved);
            var restored = JsonSerializer.Deserialize<PlrData>(json);
            AssertObject(restored).IsNotNull();
            AssertBool(restored!.HideInfo.Length == Player.InfoHideSlotCount).IsTrue();
            AssertBool(restored.HideInfo[0] && restored.HideInfo[12] && !restored.HideInfo[1]).IsTrue();
            var legacy = JsonSerializer.Deserialize<PlrData>("{\"Name\":\"legacy\"}");
            AssertObject(legacy).IsNotNull();
            AssertBool(legacy!.HideInfo != null && legacy.HideInfo.Length == 0).IsTrue();
        }
        finally
        {
            TranslationServer.SetLocale(prev);
        }
    }
}
