using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-TEMPLE-TRAPS: vanilla WorldGen.KillTile_GetItemDrops tile 135 style 6
/// (Lihzahrd Pressure Plate 1151) and tile 137 styles 1..4 (Super Dart Trap 1146,
/// Flame Trap 1147, Spiky Ball Trap 1148, Spear Trap 1149) generated in the Jungle Temple.
/// </summary>
[TestSuite]
public partial class TempleTrapSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TempleTrapItemsRegistrationAndNaturalSitesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (var (id, iconId) in new[]
                 {
                     ("SuperDartTrap", 1146), ("FlameTrap", 1147), ("SpikyBallTrap", 1148),
                     ("SpearTrap", 1149), ("LihzahrdPressurePlate", 1151),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Block).OverrideFailureMessage($"{id} Block").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack 999").IsEqual(999);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing Item_{iconId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"ItemIcons {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(WiringSystem.IsWiringDeviceItem(id)).OverrideFailureMessage($"{id} must be wiring device").IsTrue();
        }

        BiomeDetector.SeedAll(12345);
        WorldFeatures.Seed(12345);
        var sites = Main.GetTempleTrapSites();
        AssertInt(sites.Length).IsEqual(5);
        AssertString(sites[0].Type).IsEqual("LihzahrdPressurePlate");
        var trapTypes = sites.Skip(1).Select(s => s.Type).OrderBy(s => s).ToArray();
        AssertBool(trapTypes.SequenceEqual(new[] { "FlameTrap", "SpearTrap", "SpikyBallTrap", "SuperDartTrap" }))
            .OverrideFailureMessage("Temple traps must be the four Lihzahrd trap types").IsTrue();
        int cx = WorldFeatures.TempleCenterX, cz = WorldFeatures.TempleCenterZ;
        int floor = WorldFeatures.TempleTopY - 30;
        AssertInt(sites.Select(s => $"{s.Pos.X},{s.Pos.Y},{s.Pos.Z}").Distinct().Count())
            .OverrideFailureMessage("Temple trap cells must be distinct").IsEqual(5);
        foreach (var (pos, type) in sites)
        {
            AssertInt(pos.Y).OverrideFailureMessage($"{type} floor level").IsEqual(floor);
            AssertBool(Math.Abs(pos.X - cx) <= 9 && Math.Abs(pos.Z - cz) <= 9)
                .OverrideFailureMessage($"{type} inside Golem chamber").IsTrue();
        }

        // Runtime wiring devices map to vanilla tile 137 frame styles so the 210-pick gate
        // applies to the four Jungle Temple traps while Dart/VenomDart have no gate.
        AssertInt(MiningSystem.TrapStyleForDeviceType("DartTrap")).IsEqual(0);
        AssertInt(MiningSystem.TrapStyleForDeviceType("SuperDartTrap")).IsEqual(1);
        AssertInt(MiningSystem.TrapStyleForDeviceType("FlameTrap")).IsEqual(2);
        AssertInt(MiningSystem.TrapStyleForDeviceType("SpikyBallTrap")).IsEqual(3);
        AssertInt(MiningSystem.TrapStyleForDeviceType("SpearTrap")).IsEqual(4);
        AssertInt(MiningSystem.TrapStyleForDeviceType("VenomDartTrap")).IsEqual(5);
        AssertInt(MiningSystem.TrapStyleForDeviceType("Detonator")).IsEqual(-1);
        AssertInt(MiningSystem.TrapStyleForDeviceType(null)).IsEqual(-1);
    }
}
