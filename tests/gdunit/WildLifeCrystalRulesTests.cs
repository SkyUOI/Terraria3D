using GdUnit4;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// 2x2 Life Crystal footprint: anchor + 3 companion part models all map to block ID
/// LifeCrystalBlock (tile 12), keep full-cell collision and participate in echo coating
/// and sandfall destruction as one solid 2x2 tile object.
/// </summary>
[TestSuite]
public partial class WildLifeCrystalRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AnchorAndPartModelsMapToSameBlockAndSandfallSet()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        int anchor = Blocks.Model("LifeCrystalBlock");
        int part = Blocks.Model("LifeCrystalBlockPart");
        AssertInt(anchor).IsGreater(0);
        AssertInt(part).IsGreater(anchor); // appended after every existing library model
        AssertString(Blocks.Id(anchor)).IsEqual("LifeCrystalBlock");
        AssertString(Blocks.Id(part)).IsEqual("LifeCrystalBlock");
        AssertInt(Blocks.TileId(Blocks.Id(part))).IsEqual(12);
        AssertBool(Blocks.IsFullSolidModel(anchor)).IsTrue();
        AssertBool(Blocks.IsFullSolidModel(part)).IsTrue();
        AssertInt(Blocks.ShapeOf(part)).IsEqual(0);

        int coatedAnchor = Blocks.CoatedModel(anchor);
        int coatedPart = Blocks.CoatedModel(part);
        AssertInt(coatedAnchor).IsGreater(0);
        AssertInt(coatedPart).IsGreater(0);
        AssertBool(Blocks.IsCoatedModel(coatedPart)).IsTrue();
        AssertInt(Blocks.BaseModel(coatedPart)).IsEqual(part);
        AssertString(Blocks.Id(coatedPart)).IsEqual("LifeCrystalBlock");
        AssertBool(Blocks.IsFullSolidModel(coatedPart)).IsTrue();

        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(anchor)).IsTrue();
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(part)).IsTrue();
        AssertBool(FallingBlockSystem.IsSandfallDestroyedModel(coatedPart)).IsTrue();
        AssertString(Blocks.DropItemId("LifeCrystalBlock")).IsEqual("LifeCrystal");
        AssertInt(Blocks.Model("LifeCrystalBlockPart")).IsEqual(part);
    }
}
