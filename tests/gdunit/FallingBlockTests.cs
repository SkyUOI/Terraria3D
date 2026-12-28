using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-FALLING-SAND-SILT-SLUSH: vanilla TileID.Sets.Falling subset, registered block
/// models/drops, and generated falling block constants.
/// </summary>
[TestSuite]
public partial class FallingBlockTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void RegisteredFallingBlocksMatchVanillaFallingSet()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // Registered project subset of TileID.Sets.Falling(53,234,112,116,224,123,330,331,332,333,495).
        var expected = new (string Id, int Tile, string Drop)[]
        {
            ("Sand", 53, "SandBlock"),
            ("EbonsandBlock", 112, "EbonsandBlock"),
            ("CrimsandBlock", 234, "CrimsandBlock"),
            ("Pearlsand", 116, "PearlsandBlock"),
            ("SiltBlock", 123, "SiltBlock"),
            ("SlushBlock", 224, "SlushBlock"),
        };
        AssertInt(FallingBlockSystem.FallingBlockIds.Count).IsEqual(expected.Length);
        foreach (var (id, tile, drop) in expected)
        {
            AssertBool(FallingBlockSystem.IsFallingBlockId(id)).OverrideFailureMessage(id).IsTrue();
            AssertInt(Blocks.Model(id)).OverrideFailureMessage(id + " model").IsGreater(0);
            AssertInt(Blocks.TileId(id)).OverrideFailureMessage(id + " tile").IsEqual(tile);
            AssertString(Blocks.DropItemId(id)).OverrideFailureMessage(id + " drop").IsEqual(drop);
            AssertBool(ItemRegistry.Exists(drop)).OverrideFailureMessage(drop + " registered").IsTrue();
        }
        AssertString(FallingBlockSystem.FallingBlockIds.OrderBy(x => x).Aggregate((a, b) => a + "," + b))
            .IsEqual("CrimsandBlock,EbonsandBlock,Pearlsand,Sand,SiltBlock,SlushBlock");

        // Non-falling terrain remains unaffected.
        foreach (string id in new[] { "Stone", "Dirt", "Sandstone", "HardenedSand",
                     "CorruptSandstone", "CrimsonSandstone", "HallowSandstone", "Snow", "Ice" })
        {
            AssertBool(FallingBlockSystem.IsFallingBlockId(id)).OverrideFailureMessage(id).IsFalse();
        }
        AssertBool(FallingBlockSystem.IsFallingBlockId(null)).IsFalse();
        AssertBool(FallingBlockSystem.IsFallingBlockId("Air")).IsFalse();
        // Vanilla GetSandfallProjData damage for all six registered falling blocks.
        AssertInt(FallingBlockSystem.FallingBlockDamage).IsEqual(10);

        // Vanilla AI_010 destroys TileID 12 LifeCrystal on overlap; in this palette that is
        // LifeCrystalBlock (drops LifeCrystal). Ordinary terrain stays blocking.
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(Blocks.Model("LifeCrystalBlock"))).IsTrue();
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(Blocks.Model("Stone"))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(Blocks.Model("Sand"))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(0)).IsFalse();

        // Vanilla AI_010 topSlope(): only non-platform slopes 1/2 (shapes 2/3) smooth.
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone", 2))).IsTrue();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone", 3))).IsTrue();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone", 4))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone", 5))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone", 1))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("Stone"))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(Blocks.Model("WoodPlatform", 2))).IsFalse();
        AssertBool(FallingBlockSystem.IsSandfallSmoothedTopSlopeModel(0)).IsFalse();

        // Vanilla Projectile.Update fluid splash dust IDs.
        AssertInt(FallingBlockSystem.FluidSplashDustId(FluidType.Water)).IsEqual(33);
        AssertInt(FallingBlockSystem.FluidSplashDustId(FluidType.Lava)).IsEqual(35);
        AssertInt(FallingBlockSystem.FluidSplashDustId(FluidType.Honey)).IsEqual(152);
        AssertInt(FallingBlockSystem.FluidSplashDustId(FluidType.Shimmer)).IsEqual(308);
        AssertInt(FallingBlockSystem.FluidSplashDustId(FluidType.None)).IsEqual(-1);
    }
}
