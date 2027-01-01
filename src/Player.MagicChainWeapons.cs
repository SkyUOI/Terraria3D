using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Nettle Burst (Item 788 / Projectile chain 150-152) and
/// Crystal Vile Shard (Item 3051 / Projectile chain 494->493) dispatch.
/// </summary>
public partial class Player
{
    public int NettleBurstCastsForTest { get; private set; }
    public int CrystalVileShardCastsForTest { get; private set; }
    public int ChainNettleInitialUpgradeRollOverrideForTest { get; set; } = -1;
    public int ChainCrystalFinalThresholdRollOverrideForTest { get; set; } = -1;

    public MagicChainProjectile? SpawnMagicChainWeapon(string itemId, int baseDamage, float baseKnockback)
    {
        if (_camera3D == null || _main == null) return null;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.85f;
        var projectile = new MagicChainProjectile
        {
            Name = itemId + "Chain",
            OwnerPlayer = this,
            SourceItemId = itemId,
            OriginPosition = spawnPos,
            Direction = forward,
            BaseDamage = ComputeMagicDamage(baseDamage),
            BaseKnockback = ApplySelectedPrefixKnockback(baseKnockback),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ArmorPenetrationBonus = SelectedItemPrefixArmorPenetration + Equipment.AccessoryArmorPenetration,
            NettleInitialUpgradeRoll = ChainNettleInitialUpgradeRollOverrideForTest,
            CrystalFinalThresholdRoll = ChainCrystalFinalThresholdRollOverrideForTest,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        if (itemId == "NettleBurst") NettleBurstCastsForTest++;
        else if (itemId == "CrystalVileShard") CrystalVileShardCastsForTest++;
        return projectile;
    }
}
