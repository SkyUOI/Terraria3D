using System;
using GdUnit4;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-TAXCOLLECTOR-TAXES-BATCH.</summary>
[TestSuite]
public partial class TaxCollectorTests
{
    [TestCase]
    public void VanillaTaxRatesCapAndPriceAdjustmentConversion()
    {
        AssertInt(TaxCollectorSystem.CopperPerResident).IsEqual(50);
        AssertInt(TaxCollectorSystem.TaxCapCopper).IsEqual(250000);
        AssertBool(Math.Abs(TaxCollectorSystem.TaxThresholdMinutes - 60.0) < 0.0001).IsTrue();
        AssertInt(TaxCollectorSystem.TaxForTick(0)).IsEqual(0);
        AssertInt(TaxCollectorSystem.TaxForTick(-3)).IsEqual(0);
        AssertInt(TaxCollectorSystem.TaxForTick(27)).IsEqual(1350);
        AssertInt(TaxCollectorSystem.TaxForTick(10000)).IsEqual(250000);
        AssertInt(TaxCollectorSystem.PendingCoinsForTax(0, 1f)).IsEqual(0);
        AssertInt(TaxCollectorSystem.PendingCoinsForTax(-50, 1f)).IsEqual(0);
        AssertInt(TaxCollectorSystem.PendingCoinsForTax(150000, 1f)).IsEqual(150000);
        AssertInt(TaxCollectorSystem.PendingCoinsForTax(150000, 1.5f)).IsEqual(100000);
        AssertInt(TaxCollectorSystem.PendingCoinsForTax(150000, 0.75f)).IsEqual(200000);
        AssertBool(TaxCollectorSystem.IsTaxableResident("Guide")).IsTrue();
        AssertBool(TaxCollectorSystem.IsTaxableResident("TownCat")).IsFalse();
        AssertBool(TaxCollectorSystem.IsTaxableResident("TravellingMerchant")).IsFalse();
        AssertBool(TaxCollectorSystem.IsTaxableResident("SkeletonMerchant")).IsFalse();
        AssertBool(TaxCollectorSystem.IsTaxableResident("OldMan")).IsFalse();
    }
}
