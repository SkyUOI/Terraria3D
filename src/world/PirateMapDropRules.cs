using Godot;
using Terraria3D.entities;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 global drop rules: ItemDropDatabase.RegisterToGlobal(
/// ItemDropRule.ByCondition(new Conditions.PirateMap(), 1315, 100)).
/// Conditions.PirateMap: npc.value &gt; 0, Hardmode, npc position Y below worldSurface + 10,
/// npc center X inside 380 tiles of the left/right world edge and not in simulation.
/// 3D mapping: ocean bands are the outer X strips of the macro map (WorldPlan.OceanStartX
/// through ±MacroHalfX and beyond), "surface" is the local terrain surface height and
/// "worldSurface + 10" allows entities at or up to 10 voxel blocks below that surface.
/// EntityCategory.Boss and boss/minion groups are treated as zero-value NPCs.
/// </summary>
internal static class PirateMapDropRules
{
    public const string ItemId = "PirateMap";
    public const int DropDenominator = 100;
    public const int SurfaceToleranceBlocks = 10;

    /// <summary>Vanilla info.npc.value &gt; 0 approximation for project entity data.</summary>
    public static bool HasPositiveValue(Entity? victim)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        if (string.IsNullOrEmpty(victim.TypeId)) return false;
        if (victim is Npc || victim.IsInGroup("npc")) return false;
        if (victim.IsInGroup("boss") || victim.IsInGroup("boss_part") || victim.IsInGroup("boss_minion"))
            return false;
        if (EntityRegistry.Exists(victim.TypeId))
        {
            var category = EntityRegistry.Get(victim.TypeId).Category;
            if (category is EntityCategory.Npc or EntityCategory.Critter) return false;
        }
        return true;
    }

    public static bool IsSurfacePosition(Main? main, Vector3 worldPosition)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldPosition);
        int x = Mathf.FloorToInt(local.X);
        int z = Mathf.FloorToInt(local.Z);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
        return local.Y >= surface - SurfaceToleranceBlocks;
    }

    public static bool CanDropPirateMap(Main? main, Entity? victim, Vector3 worldPosition,
        bool isSimulation = false)
    {
        if (main == null || main.Terrain == null || main.Network?.IsClient == true) return false;
        if (!main.IsHardmode || isSimulation) return false;
        if (!HasPositiveValue(victim)) return false;
        Vector3 local = main.Terrain.ToLocal(worldPosition);
        if (!WorldPlan.IsInOceanBandVoxelX(local.X)) return false;
        return IsSurfacePosition(main, worldPosition);
    }

    /// <summary>
    /// Roll and spawn the global 1/100 PirateMap drop. <paramref name="forcedRoll"/> is a
    /// regression/showcase hook (0..99, rolls of 0 succeed; -1 uses the vanilla 1/100 roll).
    /// </summary>
    public static bool TryDropPirateMap(Entity? victim, int forcedRoll = -1)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        Main? main = victim.GetTree()?.CurrentScene as Main;
        if (!CanDropPirateMap(main, victim, victim.GlobalPosition)) return false;
        int roll = forcedRoll >= 0 ? forcedRoll : GD.RandRange(0, DropDenominator - 1);
        if (roll != 0) return false;
        if (main?.SpawnManager == null) return false;
        DroppedItem? drop = main.SpawnManager.SpawnDroppedItem(ItemId, 1,
            victim.GlobalPosition + Vector3.Up * 0.4f);
        return drop != null;
    }
}
