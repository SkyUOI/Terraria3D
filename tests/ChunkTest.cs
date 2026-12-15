using GdUnit4;
using Godot;
using Terraria3D;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

[TestSuite]
public class ChunkTest
{
    [TestCase]
    public void WorldConstantsMatchTerraria3DSpec()
    {
        AssertInt(Constants.ChunkX).IsEqual(16);
        AssertInt(Constants.ChunkY).IsEqual(16);
        AssertInt(Constants.ChunkZ).IsEqual(16);
        AssertFloat(Constants.BlockSize).IsEqualApprox(0.5f, 0.0001f);
        AssertInt(Constants.YLimit).IsEqual(8400);
        AssertInt(Constants.DayTime).IsEqual(24 * 60);
    }

    [TestCase]
    public void BlockPaletteShapingAndCutoutRules()
    {
        AssertBool(BlockPalette.SupportsShaping("Dirt")).IsTrue();
        AssertBool(BlockPalette.SupportsShaping("Stone")).IsTrue();
        AssertBool(BlockPalette.SupportsShaping("Trunk")).IsFalse();
        AssertBool(BlockPalette.SupportsShaping("Leaves")).IsFalse();
        AssertBool(BlockPalette.SupportsShaping("Air")).IsFalse();
        AssertBool(BlockPalette.IsCutoutPlant("TallGrass")).IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("Dirt")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VoxelBufferRoundTripWorks()
    {
        var buffer = ClassDB.Instantiate("VoxelBuffer").AsGodotObject();
        AssertObject(buffer).IsNotNull();
        buffer.Call("create", Constants.ChunkX, Constants.ChunkY, Constants.ChunkZ);
        buffer.Call("fill_area", 3, Vector3I.Zero, new Vector3I(16, 4, 16), 0);
        AssertInt(buffer.Call("get_voxel", 15, 3, 15, 0).AsInt32()).IsEqual(3);
        AssertInt(buffer.Call("get_voxel", 0, 4, 0, 0).AsInt32()).IsEqual(0);
    }
}
