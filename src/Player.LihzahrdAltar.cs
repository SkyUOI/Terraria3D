using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D;

/// <summary>
/// Vanilla Player.cs tile 237 Lihzahrd Altar interaction:
/// if !NPC.AnyNPCs(245) &amp;&amp; Main.hardMode &amp;&amp; NPC.downedPlantBoss, consume one
/// Lihzahrd Power Cell (1293) and spawn Golem (245) on the player.
/// </summary>
public partial class Player
{
    public bool TryUseLihzahrdAltar(PlacedStation? altar)
    {
        if (_main == null || altar == null || !GodotObject.IsInstanceValid(altar) ||
            altar.IsQueuedForDeletion() || altar.StationId != "LihzahrdAltar" || IsDead)
            return false;
        if (altar.GlobalPosition.DistanceTo(GlobalPosition) > 6.5f) return false;
        if (!_main.IsHardmode || !_main.IsBossDefeated("Plantera") || _main.SpawnManager == null)
            return false;
        foreach (Node node in GetTree()?.GetNodesInGroup("boss") ?? [])
        {
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead &&
                !boss.IsQueuedForDeletion() && boss.TypeId == "Golem")
                return false;
        }
        if (Inventory.CountItem("LihzahrdPowerCell") < 1) return false;
        Inventory.ConsumeItem("LihzahrdPowerCell", 1);
        _main.SpawnManager.SpawnBossNearPlayer("Golem");
        SoundManager.PlayBossRoar();
        return true;
    }
}
