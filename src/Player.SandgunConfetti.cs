using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Sandgun (266) with Sand/Ebonsand/Pearlsand/Crimsand projectiles
/// 42/65/68/354, and the consumable Confetti Gun (1000) with Projectile 178.
/// </summary>
public partial class Player
{
    public int SandgunShotsFired { get; private set; }
    public int SandgunSandBlocksPlaced { get; private set; }
    public int ConfettiGunShotsFired { get; private set; }

    internal bool TryUseVanillaSandgunConfettiWeapon(string itemId)
    {
        if (!SandgunCatalog.TryGetWeapon(itemId, out var def)) return false;
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;

        if (def.Kind == SandgunFirearmKind.ConfettiGun)
        {
            float confettiSpeedWorld = def.ShootSpeedPxPerTick *
                SandgunCatalog.PxPerUpdateToWorldPerSec(def.ProjectileExtraUpdates);
            var projectile = new ConfettiGunProjectile
            {
                Name = "ConfettiGunShot",
                OwnerPlayer = this,
                SourceItemId = def.ItemId,
                Velocity = forward * confettiSpeedWorld,
            };
            _main.AddChild(projectile);
            projectile.GlobalPosition = origin;
            ConfettiGunShotsFired++;
            if (selected != null)
                PlayItemUseOrBow(selected);
            if (selected != null && !selected.IsEmpty)
            {
                selected.Amount--;
                if (selected.Amount <= 0)
                    selected.Clear();
            }
            return true;
        }

        if (!TryConsumeSandgunAmmo(out var ammo))
            return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        int damage = ComputeRangedDamage(itemBaseDamage) + ammo.DamageBonus;
        float prefixKnockback = prefix?.KnockbackMult ?? 1f;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float knockback = def.Knockback * prefixKnockback;
        float speedWorld = def.ShootSpeedPxPerTick * shootSpeedMult *
            SandgunCatalog.PxPerUpdateToWorldPerSec(def.ProjectileExtraUpdates);
        int critChance = RangedCritChance +
            Math.Max(selected?.Type?.CritBonus ?? 0, 0) +
            SelectedItemPrefixCritBonus;
        var sand = SandgunProjectile.Create(ammo, this, def.ItemId, damage, knockback,
            forward * speedWorld, critChance, SelectedItemPrefixArmorPenetration);
        sand.Name = "SandgunShot";
        _main.AddChild(sand);
        sand.GlobalPosition = origin;
        SandgunShotsFired++;
        if (selected != null)
            PlayItemUseOrBow(selected);
        return true;
    }

    private bool TryConsumeSandgunAmmo(out SandgunAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        SandgunAmmoInfo? found = null;
        foreach (var candidate in Inventory.Ammo)
        {
            if (candidate.IsEmpty) continue;
            if (SandgunCatalog.TryGetSandAmmo(candidate.ItemId, out var info))
            {
                stack = candidate;
                found = info;
                break;
            }
        }
        if (stack == null)
        {
            foreach (var candidate in Inventory.Main)
            {
                if (candidate.IsEmpty) continue;
                if (SandgunCatalog.TryGetSandAmmo(candidate.ItemId, out var info))
                {
                    stack = candidate;
                    found = info;
                    break;
                }
            }
        }
        if (stack == null || found == null) return false;
        ammo = found;
        float saveChance = Mathf.Clamp(Equipment.GetAmmoSaveChanceForAmmo("sand"), 0f, 1f);
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        if (!saved)
        {
            stack.Amount--;
            if (stack.Amount <= 0)
                stack.Clear();
        }
        return true;
    }

    /// <summary>
    /// Vanilla Sandgun Kill_ExplodeTiles aiStyle10 placement: convert impact point + normal
    /// into the adjacent air voxel and place the corresponding sand tile when supported.
    /// </summary>
    public bool TryPlaceSandgunBlock(Vector3 impactWorld, Vector3 surfaceNormal,
        string blockId, out Vector3I placedCell)
    {
        placedCell = default;
        if (_main?.Terrain == null) return false;
        Vector3 n = surfaceNormal.LengthSquared() > 0.0001f
            ? surfaceNormal.Normalized() : Vector3.Up;
        Vector3 local = _main.Terrain.ToLocal(impactWorld + n * 0.08f);
        var cell = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return TryPlaceSandgunBlockAtCell(cell, blockId, out placedCell);
    }

    public bool TryPlaceSandgunBlockAtWorldPosition(Vector3 worldPosition, string blockId,
        out Vector3I placedCell)
    {
        placedCell = default;
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(worldPosition);
        var cell = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return TryPlaceSandgunBlockAtCell(cell, blockId, out placedCell);
    }

    public bool TryPlaceSandgunBlockAtCell(Vector3I cell, string blockId, out Vector3I placedCell)
    {
        placedCell = cell;
        if (_main?.Terrain == null) return false;
        int model = Blocks.Model(blockId);
        if (model <= 0) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        // Vanilla: target tile must be inactive (!Main.tile[x,y].active()).
        if (tool.GetVoxel(cell) != 0) return false;
        // WorldGen.BlockBelowMakesSandFall rejects unsupported/floating placements.
        int below = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (below == 0 || !Blocks.IsSolidModel(below)) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.MiningSystem?.ClearBlockDamage(cell);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, cell);
        SandgunSandBlocksPlaced++;
        return true;
    }
}
