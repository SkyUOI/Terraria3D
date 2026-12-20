using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-UTILITY-MECH-TELEPORT-BATCH.</summary>
[TestSuite]
public partial class UtilityMechTeleportTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaUtilityItemsGoblinShopAndLocalization()
    {
        ModLoader.Initialize();
        string prev = TranslationServer.GetLocale();
        try
        {
            var items = new (string Id, int Icon, string En, string Zh, string TooltipEnPart)[]
            {
                ("Toolbelt", 407, "Toolbelt", "工具腰带", "placement range"),
                ("Toolbox", 1923, "Toolbox", "工具箱", "tool range"),
                ("LaserRuler", 2799, "Mechanical Ruler", "机械标尺", "measurement lines"),
                ("MechanicalLens", 3619, "Mechanical Lens", "机械透镜", "wire vision"),
                ("CellPhone", 3124, "Cell Phone", "手机", "return home"),
                ("Shellphone", 5358, "Shellphone (Home)", "贝壳电话（家）", "return home"),
                ("ShellphoneSpawn", 5359, "Shellphone (Spawn)", "贝壳电话（出生点）", "spawn"),
                ("ShellphoneOcean", 5360, "Shellphone (Ocean)", "贝壳电话（海洋）", "ocean"),
                ("ShellphoneHell", 5361, "Shellphone (Underworld)", "贝壳电话（地狱）", "underworld"),
                ("ShellphoneDummy", 5437, "Shellphone", "贝壳电话", "everything"),
                ("MagicConch", 4263, "Magic Conch", "魔法海螺", "ocean"),
                ("DemonConch", 4819, "Demon Conch", "恶魔海螺", "screams"),
            };
            foreach (var (id, icon, en, zh, tipPart) in items)
            {
                AssertBool(ModLoader.Content.Items.ContainsKey(id))
                    .OverrideFailureMessage($"missing utility item {id}").IsTrue();
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{icon}.png"))
                    .OverrideFailureMessage($"missing Item_{icon}.png").IsTrue();
                foreach (string locale in new[] { "en-US", "zh-Hans" })
                {
                    TranslationServer.SetLocale(locale);
                    bool english = locale == "en-US";
                    AssertString(TranslationServer.Translate($"Items.ItemName.{id}").ToString())
                        .IsEqual(english ? en : zh);
                    string tipKey = $"Items.ItemTooltip.{id}";
                    string tip = TranslationServer.Translate(tipKey).ToString();
                    AssertBool(tip != tipKey && tip.Length > 0)
                        .OverrideFailureMessage($"missing tooltip {tipKey}").IsTrue();
                    if (english)
                        AssertBool(tip.Contains(tipPart, System.StringComparison.OrdinalIgnoreCase))
                            .OverrideFailureMessage($"{id} tooltip '{tip}' missing '{tipPart}'").IsTrue();
                }
            }
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                string key = "Main.Controls.RightClick";
                string value = TranslationServer.Translate(key).ToString();
                AssertBool(value != key && value.Length > 0).IsTrue();
            }

            AssertBool(TownNpcSystem.HasShop("GoblinTinkerer")).IsTrue();
            var stock = TownNpcSystem.GetStock("GoblinTinkerer");
            AssertString(string.Join(",", stock))
                .IsEqual("RocketBoots,Ruler,TinkerersWorkshop,GrapplingHook,Toolbelt,SpikyBall,RubblemakerSmall");
            foreach (string id in stock)
            {
                AssertBool(ModLoader.Content.Items.ContainsKey(id))
                    .OverrideFailureMessage($"Goblin Tinkerer stock item {id} not registered").IsTrue();
            }
        }
        finally
        {
            TranslationServer.SetLocale(prev);
        }
    }
}
