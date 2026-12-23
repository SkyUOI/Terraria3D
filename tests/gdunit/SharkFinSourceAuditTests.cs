using System;
using System.Linq;
using GdUnit4;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SHARKFIN-SANDSHARK-SOURCE:
/// Vanilla ItemDropDatabase.RegisterMiscDrops rolls Shark Fin (ItemID 319) at 1/8
/// for SandShark 542, SandsharkCorrupt 543, SandsharkCrimson 544, SandsharkHallow 545
/// while retaining the common 20-55 copper coins.
/// </summary>
[TestSuite]
public partial class SharkFinSourceAuditTests
{
    private static readonly string[] SandSharkIds =
    [
        "SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow",
    ];

    [TestCase]
    public void SandSharkVariantsDropSharkFinAtOneEighth()
    {
        ModLoader.Initialize();
        var tables = ModLoader.Content.LootTables;
        foreach (string id in SandSharkIds)
        {
            AssertBool(tables.TryGetValue(id, out var entries))
                .OverrideFailureMessage($"Missing loot table for {id}").IsTrue();
            if (!tables.TryGetValue(id, out entries)) continue;
            var fin = entries.FirstOrDefault(e => e.ItemId == "SharkFin");
            AssertObject(fin).OverrideFailureMessage($"{id} missing SharkFin").IsNotNull();
            if (fin == null) continue;
            AssertBool(MathF.Abs(fin.DropChance - 0.125f) < 0.0001f)
                .OverrideFailureMessage($"{id} SharkFin chance {fin.DropChance} != 1/8").IsTrue();
            AssertInt(fin.MinAmount).OverrideFailureMessage($"{id} SharkFin min").IsEqual(1);
            AssertInt(fin.MaxAmount).OverrideFailureMessage($"{id} SharkFin max").IsEqual(1);
            var coin = entries.FirstOrDefault(e => e.ItemId == "CopperCoin");
            AssertObject(coin).OverrideFailureMessage($"{id} missing CopperCoin").IsNotNull();
            if (coin == null) continue;
            AssertBool(MathF.Abs(coin.DropChance - 1f) < 0.0001f).IsTrue();
            AssertInt(coin.MinAmount).IsEqual(20);
            AssertInt(coin.MaxAmount).IsEqual(55);
        }
    }
}
