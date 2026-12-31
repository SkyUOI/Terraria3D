using Godot;

namespace Terraria3D;

/// <summary>Runtime/test helpers for vanilla ByOther death triggers.</summary>
public partial class Main
{
    public Vector3 WorldTopBoundaryWorldPosForTest() =>
        Terrain.ToGlobal(new Vector3(0.5f, WorldPlan.SkyCeilingY, 0.5f));

    public Vector3 WorldBottomBoundaryWorldPosForTest() =>
        Terrain.ToGlobal(new Vector3(0.5f, WorldPlan.MinWorldY, 0.5f));

    public Vector3 WorldUnderworldWorldPosForTest()
    {
        int surface = BiomeDetector.GetSurfaceHeight(0, 0);
        int y = surface - (WorldPlan.UnderworldBaseDepth - 56 + 24);
        return Terrain.ToGlobal(new Vector3(0.5f, y, 0.5f));
    }

    public void SetSkyblockWorldForTest(bool enabled) => WorldPlan.SetSkyblockWorld(enabled);
}
