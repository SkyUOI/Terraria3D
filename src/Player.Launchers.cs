using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 launcher batch: Grenade Launcher (758), Rocket Launcher (759),
/// Proximity Mine Launcher (760), 12 Rocket ammo items and Projectiles 133-144 / 776-801.
/// </summary>
public partial class Player
{
    public int LauncherVolleysFired { get; private set; }
    public int LauncherProjectilesSpawned { get; private set; }
    public int LauncherMinesDestroyedOverCap { get; private set; }

    private ulong _launcherSpawnSequence;

    internal bool TryUseVanillaSpecialLauncherWeapon(string itemId)
    {
        if (!SpecialLauncherCatalog.TryGet(itemId, out var def)) return false;
        var selected = Inventory.SelectedItem;
        var prefix = ItemPrefix.Get(selected?.PrefixId ?? 0);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = def.UseTimeTicks / 60f * useSpeedMult;
        _swingDuration = def.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;

        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(def.BaseDamage, selected?.PrefixId ?? 0);
        float prefixKnockback = prefix?.KnockbackMult ?? 1f;
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        int critChance = RangedCritChance +
            Math.Max(selected?.Type?.CritBonus ?? 0, 0) +
            SelectedItemPrefixCritBonus;

        if (!TryConsumeLauncherAmmo(out var ammo)) return true;

        int rawTotalDamage = itemBaseDamage + ammo.Damage;
        int volleyDamage = rawTotalDamage <= 0 ? 0 : ComputeRangedDamage(rawTotalDamage);
        float knockback = def.Knockback * prefixKnockback + ammo.Knockback;
        float speedPxPerTick = def.ShootSpeedPxPerTick * shootSpeedMult;
        int projectileId = def.Kind switch
        {
            LauncherMovementKind.Grenade => ammo.GrenadeProjectileId,
            LauncherMovementKind.Rocket => ammo.RocketProjectileId,
            LauncherMovementKind.Mine => ammo.MineProjectileId,
            _ => def.DefaultProjectileId,
        };
        if (projectileId <= 0) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.9f;
        float speedWorld = SpecialLauncherCatalog.PxPerTickToWorldPerSec(speedPxPerTick);
        var projectile = SpecialLauncherProjectile.Create(projectileId, this, def.ItemId,
            volleyDamage, knockback, forward * speedWorld, critChance,
            SelectedItemPrefixArmorPenetration);
        projectile.SpawnSequence = ++_launcherSpawnSequence;
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        LauncherProjectilesSpawned++;

        // Player.cs line 41261: DestroyOldestProximityMinesOverMinesCap(20) right after firing.
        if (def.ItemNumericId == 760)
            EnforceLauncherMineCap(SpecialLauncherCatalog.MaxActiveProximityMines);

        LauncherVolleysFired++;
        if (selected != null)
            PlayItemUseOrBow(selected);
        return true;
    }

    private bool TryConsumeLauncherAmmo(out SpecialLauncherAmmoInfo ammo)
    {
        ammo = null!;
        ItemStack? stack = null;
        SpecialLauncherAmmoInfo? found = null;
        for (int i = 0; i < Inventory.Ammo.Length && stack == null; i++)
        {
            var candidate = Inventory.Ammo[i];
            if (candidate.IsEmpty) continue;
            if (SpecialLauncherCatalog.TryGetAmmo(candidate.ItemId, out var info))
            {
                stack = candidate;
                found = info;
            }
        }
        for (int i = 0; i < Inventory.Main.Length && stack == null; i++)
        {
            var candidate = Inventory.Main[i];
            if (candidate.IsEmpty) continue;
            if (SpecialLauncherCatalog.TryGetAmmo(candidate.ItemId, out var info))
            {
                stack = candidate;
                found = info;
            }
        }
        if (stack == null || found == null) return false;
        ammo = found;
        float saveChance = Mathf.Clamp(Equipment.GetAmmoSaveChanceForAmmo("rocket"), 0f, 1f);
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        if (!saved)
        {
            stack.Amount--;
            if (stack.Amount <= 0)
                stack.Clear();
        }
        return true;
    }

    private void EnforceLauncherMineCap(int cap)
    {
        if (GetTree() == null) return;
        var mines = new List<SpecialLauncherProjectile>();
        foreach (Node node in GetTree().GetNodesInGroup("special_launcher_projectile"))
        {
            if (node is SpecialLauncherProjectile p && p.OwnerPlayer == this &&
                p.Spec.IsProximityMine && !p.Finished && !p.HasExploded)
                mines.Add(p);
        }
        while (mines.Count > cap)
        {
            SpecialLauncherProjectile oldest = mines[0];
            for (int i = 1; i < mines.Count; i++)
            {
                var candidate = mines[i];
                if (candidate.RemainingUpdates < oldest.RemainingUpdates ||
                    (candidate.RemainingUpdates == oldest.RemainingUpdates &&
                     candidate.SpawnSequence < oldest.SpawnSequence))
                    oldest = candidate;
            }
            oldest.DetonateFromMineCap();
            LauncherMinesDestroyedOverCap++;
            mines.Remove(oldest);
        }
    }
}
