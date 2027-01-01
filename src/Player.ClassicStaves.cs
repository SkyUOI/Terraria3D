using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 classic summon staff support:
/// - Optic Staff 2535 spawns a linked pair Projectile 387 Retanimini (1 minion slot)
///   and Projectile 388 Spazmamini (0 minion slots); 388 dies when its 387 is gone.
/// - Slot eviction mimics Player.DespawnMinionsOverCap: lowest minionSlots first
///   (0-slot Spazmamini before 1-slot minions), then oldest.
/// </summary>
public partial class Player
{
    private int _nextTwinPairId;

    public int ClassicSummonPairSpawnsForTest { get; private set; }

    public void ResetClassicStaffSpawnsForTest()
    {
        ClassicSummonPairSpawnsForTest = 0;
        _nextTwinPairId = 0;
    }

    internal int AllocateTwinPairId() => ++_nextTwinPairId;

    internal IEnumerable<SummonMinion> EnumerateActiveMinions()
    {
        for (int i = 0; i < _activeMinions.Count; i++)
        {
            SummonMinion? m = _activeMinions[i];
            if (m != null && GodotObject.IsInstanceValid(m) && !m.IsQueuedForDeletion())
                yield return m;
        }
    }

    public SummonMinion? FindActiveMinionByKindForTest(string kind)
    {
        foreach (SummonMinion m in EnumerateActiveMinions())
        {
            if (m.MinionKind == kind) return m;
        }
        return null;
    }

    public int ActiveMinionCountForTest()
    {
        int count = 0;
        foreach (SummonMinion _ in EnumerateActiveMinions()) count++;
        return count;
    }

    internal int GetMinionOrdinal(SummonMinion minion)
    {
        int ordinal = 0;
        for (int i = 0; i < _activeMinions.Count; i++)
        {
            SummonMinion? m = _activeMinions[i];
            if (ReferenceEquals(m, minion)) break;
            if (m != null && GodotObject.IsInstanceValid(m) && !m.IsQueuedForDeletion() &&
                m.MinionKind == minion.MinionKind)
                ordinal++;
        }
        return ordinal;
    }

    internal bool HasActiveTwinPrimary(int pairId, SummonMinion? exclude = null)
    {
        foreach (SummonMinion m in EnumerateActiveMinions())
        {
            if (ReferenceEquals(m, exclude)) continue;
            if (m.MinionKind == "Retanimini" && m.TwinPairId == pairId)
                return true;
        }
        return false;
    }

    internal void RemoveMinionAndLinkedTwins(SummonMinion minion)
    {
        if (minion == null) return;
        int pairId = minion.TwinPairId;
        if (pairId != 0)
        {
            for (int i = _activeMinions.Count - 1; i >= 0; i--)
            {
                SummonMinion? other = _activeMinions[i];
                if (other == null || ReferenceEquals(other, minion)) continue;
                if (other.TwinPairId == pairId)
                {
                    _activeMinions.RemoveAt(i);
                    if (GodotObject.IsInstanceValid(other) && !other.IsQueuedForDeletion())
                        other.QueueFree();
                }
            }
        }
        bool removedDeadCells = minion.IsDeadCellsMinion;
        bool removedForbidden = minion.MinionKind == "ForbiddenMinion";
        _activeMinions.Remove(minion);
        if (GodotObject.IsInstanceValid(minion) && !minion.IsQueuedForDeletion())
            minion.QueueFree();
        if (removedDeadCells)
            SyncDeadCellsMinionBuffs();
        if (removedForbidden)
            SyncForbiddenMinionBuff();
    }

    /// <summary>Kill the lowest-minionSlots active minion (vanilla DespawnMinionsOverCap order).</summary>
    internal bool TryEvictWeakestMinionForSlot()
    {
        int bestIndex = -1;
        int bestCost = int.MaxValue;
        for (int i = 0; i < _activeMinions.Count; i++)
        {
            SummonMinion? m = _activeMinions[i];
            if (m == null || !GodotObject.IsInstanceValid(m) || m.IsQueuedForDeletion())
            {
                _activeMinions.RemoveAt(i);
                i--;
                continue;
            }
            int cost = Mathf.Max(0, m.MinionSlotCost);
            if (cost < bestCost)
            {
                bestCost = cost;
                bestIndex = i;
            }
        }
        if (bestIndex < 0) return false;
        RemoveMinionAndLinkedTwins(_activeMinions[bestIndex]);
        return true;
    }
}
