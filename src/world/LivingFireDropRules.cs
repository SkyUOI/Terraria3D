using Godot;
using Terraria3D.entities;

namespace Terraria3D.world;

/// <summary>
/// Vanilla ItemDropDatabase.RegisterGlobalRules:
/// RegisterToGlobal(new ItemDropWithConditionRule(2701, 50, 20, 50,
/// new Conditions.LivingFlames())).
/// Conditions.LivingFlames: npc.lifeMax &gt; 5, npc.value &gt; 0, not friendly,
/// Main.hardMode, npc.position.Y / 16 &gt; Main.UnderworldLayer and not simulation.
/// 3D mapping: compressed terrain depth uses BiomeDetector.GetDepthLayer == Underworld
/// (depth &gt; 400 voxels below local surface); positive value reuses the PirateMap proxy.
/// </summary>
internal static class LivingFireDropRules
{
    public const string ItemId = "LivingFireBlock";
    public const int DropDenominator = 50;
    public const int MinAmount = 20;
    public const int MaxAmount = 50;
    public const int MinLifeMax = 6;
    public const int UnderworldDepthThreshold = 400;

    public static bool IsUnderworldDepth(int voxelY, int surfaceHeight) =>
        surfaceHeight - voxelY > UnderworldDepthThreshold;

    public static bool CanDrop(Main? main, Entity? victim, bool isSimulation = false,
        bool inUnderworldOverrideForTest = false)
    {
        if (main == null || victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        if (main.Network?.IsClient == true || isSimulation) return false;
        if (!main.IsHardmode) return false;
        if (!PirateMapDropRules.HasPositiveValue(victim)) return false;
        int lifeMax = victim.Health?.MaxHealth ?? 0;
        if (lifeMax < MinLifeMax) return false;
        if (inUnderworldOverrideForTest) return true;
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(victim.GlobalPosition);
        int x = Mathf.FloorToInt(local.X);
        int y = Mathf.FloorToInt(local.Y);
        int z = Mathf.FloorToInt(local.Z);
        int surface = BiomeDetector.GetSurfaceHeight(x, z);
        return IsUnderworldDepth(y, surface) && BiomeDetector.GetDepthLayer(y, surface) == DepthLayer.Underworld;
    }

    /// <summary>
    /// Roll Living Fire Block 1/50 for 20-50 blocks. <paramref name="forcedRoll"/> is a
    /// regression/showcase hook (0 succeeds, -1 uses the vanilla 1/50 roll).
    /// </summary>
    public static bool TryDropLivingFire(Entity? victim, int forcedRoll = -1, bool isSimulation = false,
        bool inUnderworldOverrideForTest = false)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        Main? main = victim.GetTree()?.CurrentScene as Main;
        if (!CanDrop(main, victim, isSimulation, inUnderworldOverrideForTest)) return false;
        int roll = forcedRoll >= 0 ? forcedRoll : GD.RandRange(0, DropDenominator - 1);
        if (roll != 0) return false;
        int amount = GD.RandRange(MinAmount, MaxAmount);
        return main?.SpawnManager?.SpawnDroppedItem(ItemId, amount, victim.GlobalPosition + Vector3.Up * 0.4f) != null;
    }
}
