using GdUnit4;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.6.2 autofire rules: Item.autoReuse flags (Player.ItemCheck_AutoReuseLogic),
/// Main.SettingsEnabled_AutoReuseAllItems with the sItem.damage &gt; 0 gate
/// (Player.TryAllowingItemReuse), and settings persistence.
/// </summary>
[TestSuite]
public partial class AutoReuseRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaAutoReuseAndChannelFlagsMatchSource()
    {
        AssertInt(VanillaAutoReuse.AutoReuseCount).IsEqual(3835);
        AssertInt(VanillaAutoReuse.ChannelCount).IsEqual(135);

        // Intrinsic autoReuse items repeat while held regardless of the option.
        foreach (string id in new[] { "WoodenBow", "CopperShortsword", "WoodenSword", "LastPrism", "ChainKnife", "WandofFrosting" })
            AssertBool(VanillaAutoReuse.HasAutoReuse(id)).OverrideFailureMessage(id).IsFalse();
        foreach (string id in new[]
                 {
                     "SDMG", "Minishark", "CopperPickaxe", "DirtBlock", "Torch", "TerraBlade",
                     "NebulaBlaze", "SpectrePaintbrush", "LawnMower", "BloodRainBow", "ArcSurge",
                     "AshWoodWall", "Cave1Echo", "AngryBonesBanner", "Bunny",
                 })
            AssertBool(VanillaAutoReuse.HasAutoReuse(id)).OverrideFailureMessage(id).IsTrue();
        AssertBool(VanillaAutoReuse.HasAutoReuse(null)).IsFalse();
        AssertBool(VanillaAutoReuse.HasAutoReuse(string.Empty)).IsFalse();

        // Channel flags: LastPrism/MagicMissile/Terrarian channel, SDMG/WoodenBow do not.
        AssertBool(VanillaAutoReuse.IsChannelItem("LastPrism")).IsTrue();
        AssertBool(VanillaAutoReuse.IsChannelItem("MagicMissile")).IsTrue();
        AssertBool(VanillaAutoReuse.IsChannelItem("Terrarian")).IsTrue();
        AssertBool(VanillaAutoReuse.IsChannelItem("GolfClubIron")).IsTrue();
        AssertBool(VanillaAutoReuse.IsChannelItem("SDMG")).IsFalse();
        AssertBool(VanillaAutoReuse.IsChannelItem("WoodenBow")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HeldUseRulesMirrorTryAllowingItemReuse()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);

        // Option off: only Item.autoReuse items repeat.
        AssertBool(AutoReuseRules.AllowsHeldUse("WoodenBow", 4, false)).IsFalse();
        AssertBool(AutoReuseRules.AllowsHeldUse("CopperShortsword", 8, false)).IsFalse();
        AssertBool(AutoReuseRules.AllowsHeldUse("SDMG", 85, false)).IsTrue();
        AssertBool(AutoReuseRules.AllowsHeldUse("DirtBlock", 0, false)).IsTrue();

        // Option on: any item with sItem.damage > 0 repeats.
        AssertBool(AutoReuseRules.AllowsHeldUse("WoodenBow", 4, true)).IsTrue();
        AssertBool(AutoReuseRules.AllowsHeldUse("CopperShortsword", 8, true)).IsTrue();
        AssertBool(AutoReuseRules.AllowsHeldUse("WoodenSword", 0, true)).IsFalse();
        AssertBool(AutoReuseRules.AllowsHeldUse("LastPrism", 100, true)).IsTrue();
        AssertBool(AutoReuseRules.AllowsHeldUse(null, 10, true)).IsFalse();
        AssertBool(AutoReuseRules.AllowsHeldUse(string.Empty, 10, true)).IsFalse();

        AssertBool(AutoReuseRules.AllowsHeldUse(new ItemStack("WoodenBow", 1), false)).IsFalse();
        AssertBool(AutoReuseRules.AllowsHeldUse(new ItemStack("WoodenBow", 1), true)).IsTrue();
        AssertBool(AutoReuseRules.AllowsHeldUse(ItemStack.Empty, true)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AutoReuseSettingDefaultsOffAndPersists()
    {
        AssertBool(GameSettings.AutoReuseAllItems).IsFalse();
        bool original = GameSettings.AutoReuseAllItems;
        try
        {
            GameSettings.AutoReuseAllItems = true;
            GameSettings.Save();
            GameSettings.AutoReuseAllItems = false;
            GameSettings.Load();
            AssertBool(GameSettings.AutoReuseAllItems).IsTrue();
            GameSettings.AutoReuseAllItems = false;
            GameSettings.Save();
            GameSettings.AutoReuseAllItems = true;
            GameSettings.Load();
            AssertBool(GameSettings.AutoReuseAllItems).IsFalse();
        }
        finally
        {
            GameSettings.AutoReuseAllItems = original;
            GameSettings.Save();
        }
    }
}
