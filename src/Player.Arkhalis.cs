using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Arkhalis (3368) and Terragrim (4144): useStyle 5 / channel
/// noMelee melee weapons with useAnimation 25, useTime 15, shootSpeed 15,
/// shoot 595 / 735. They spawn a single held aiStyle 75 flurry projectile centered
/// on the player, which stays alive while the item is channeled and dies on release.
/// </summary>
public partial class Player
{
    public int ArkhalisHeldSpawnedForTest { get; private set; }

    public void ResetArkhalisHeldForTest()
    {
        ArkhalisHeldSpawnedForTest = 0;
    }

    public ArkhalisHeldProjectile? ActiveArkhalisHeldForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("arkhalis_held"))
        {
            if (node is ArkhalisHeldProjectile held && held.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(held) && !held.Finished)
                return held;
        }
        return null;
    }

    internal bool TryUseArkhalisHeld(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return true;
        ArkhalisHeldProjectile? existing = ActiveArkhalisHeldForTest();
        if (existing != null && existing.SourceItemId == itemId)
        {
            existing.RefreshAim();
            return true;
        }
        if (existing != null)
            existing.QueueFree();
        var selected = Inventory.SelectedItem;
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        bool isArkhalis = itemId == "Arkhalis";
        float knockback = ApplySelectedPrefixKnockback(
            selected?.Type?.KnockBack ?? (isArkhalis ? 4f : 3f));
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration + (isArkhalis ? 20 : 0);
        var held = new ArkhalisHeldProjectile
        {
            Name = itemId + "HeldFlurry",
            OwnerPlayer = this,
            SourceItemId = itemId,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
        };
        _main.AddChild(held);
        held.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        ArkhalisHeldSpawnedForTest++;
        return true;
    }
}
