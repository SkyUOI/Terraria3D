using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Sanguine Staff (Item 4269) support:
/// - Item 4269 is a summon weapon: damage 35, useTime/useAnimation 36, knockBack 3,
///   shoot 755 (Sanguine Bat), shootSpeed 10, buffType 213 BatOfLight, autoReuse,
///   UseSound Item83, one minion slot per cast.
/// - Vanilla Player.UpdateBuffs keeps Buff 213 while any owned Projectile 755 exists
///   and removes it when no Sanguine Bat remains; SyncSanguineStaffBuff mirrors that
///   from the active minion list.
/// </summary>
public partial class Player
{
    public const string SanguineStaffItemId = "SanguineStaff";
    public const string BatOfLightBuffId = "BatOfLight";

    public int ActiveSanguineBatCount
    {
        get
        {
            int count = 0;
            foreach (SummonMinion m in EnumerateActiveMinions())
                if (m.MinionKind == "SanguineBat") count++;
            return count;
        }
    }

    public void SyncSanguineStaffBuff()
    {
        bool anyBat = ActiveSanguineBatCount > 0;
        if (anyBat && !IsDead)
        {
            if (!HasBuff(BatOfLightBuffId))
                ApplyBuff(BatOfLightBuffId, 0f);
        }
        else if (HasBuff(BatOfLightBuffId))
        {
            RemoveBuff(BatOfLightBuffId);
        }
    }

    public void SyncSanguineStaffBuffForTest() => SyncSanguineStaffBuff();
}
