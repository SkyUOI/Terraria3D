using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// For-the-Worthy Plantera hook thorn spawning (vanilla NPC aiStyle 52, localAI[3]):
/// when a hook reaches its anchor after being far away, WorldGen.SpawnPlanteraThorns
/// places 3-5 lines of 15-30 PlanteraThorns in empty cells around the hook.
/// </summary>
public partial class Boss
{
    public int PlanteraThornsSpawned { get; private set; }
    public int PlanteraThornSpawnEvents { get; private set; }

    internal int SpawnPlanteraThornsFromHook(Vector3 hookPosition)
    {
        if (TypeId != "Plantera" || IsDead || IsQueuedForDeletion()) return 0;
        if (!WorldPlan.GetGoodWorld) return 0;
        var system = MainScene?.Thorns;
        if (system == null) return 0;
        int placed = system.SpawnPlanteraThornsAt(hookPosition);
        if (placed > 0)
        {
            PlanteraThornsSpawned += placed;
            PlanteraThornSpawnEvents++;
        }
        return placed;
    }

    public int ForcePlanteraThornsFromHookForTest(Vector3 hookPosition)
    {
        if (TypeId != "Plantera" || IsDead || IsQueuedForDeletion()) return 0;
        var system = MainScene?.Thorns;
        if (system == null) return 0;
        int placed = system.SpawnPlanteraThornsAt(hookPosition);
        if (placed > 0)
        {
            PlanteraThornsSpawned += placed;
            PlanteraThornSpawnEvents++;
        }
        return placed;
    }
}
