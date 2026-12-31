using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Stardust Cell Staff (Item 3474 / Projectile 613) and
/// Stardust Dragon Staff (Item 3531 / Projectiles 625-628) helpers.
/// </summary>
public partial class Player
{
    public int StardustCellCounterShotsForTest { get; private set; }

    public void ResetStardustSummonsForTest()
    {
        StardustCellCounterShotsForTest = 0;
    }

    /// <summary>
    /// Vanilla Player.OnHit stardustMinion block (Player.cs 4907-4919): every active
    /// Stardust Cell not on localAI[1] cooldown rolls 1/2 to fire Projectile 614 at
    /// the struck NPC for projectile.damage / 3 at 20 px/tick and sets a 30-60 tick
    /// localAI cooldown on that cell.
    /// </summary>
    internal void NotifyStardustCellOnPlayerHit(Entity victim, int damage)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim) || victim.IsDead) return;
        if (_activeMinions.Count == 0) return;
        for (int i = 0; i < _activeMinions.Count; i++)
        {
            SummonMinion? minion = _activeMinions[i];
            if (minion == null || !GodotObject.IsInstanceValid(minion) ||
                minion.IsQueuedForDeletion() || minion.MinionKind != "StardustCell")
                continue;
            if (minion.TryStardustCellCounterShot(victim))
                StardustCellCounterShotsForTest++;
        }
    }
}
