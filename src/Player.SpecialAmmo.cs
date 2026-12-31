using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Shared special-ammo firing helper and vanilla static NPC immunity map
/// (Projectile.cs usesIDStaticNPCImmunity, e.g. Exploding Bullet 286 60 ticks).
/// </summary>
public partial class Player
{
    public int SpecialAmmoProjectilesSpawned { get; private set; }

    private readonly Dictionary<string, double> _specialAmmoStaticHitUntil = new();

    internal SpecialAmmoProjectile SpawnSpecialAmmoProjectile(int projectileId,
        string sourceItemId, int damage, int critChance, float knockback, Vector3 velocity,
        Vector3 origin) =>
        SpawnSpecialAmmoProjectileWithStats(projectileId, sourceItemId, damage, critChance,
            knockback, velocity, origin, SelectedItemPrefixArmorPenetration);

    internal SpecialAmmoProjectile SpawnSpecialAmmoProjectileWithStats(int projectileId,
        string sourceItemId, int damage, int critChance, float knockback, Vector3 velocity,
        Vector3 origin, int armorPenetration)
    {
        var projectile = SpecialAmmoProjectile.Create(projectileId, this, sourceItemId, damage,
            knockback, velocity, critChance, armorPenetration);
        _main!.AddChild(projectile);
        projectile.GlobalPosition = origin;
        SpecialAmmoProjectilesSpawned++;
        return projectile;
    }

    /// <summary>
    /// Returns true exactly once per target per cooldown window; mirrors vanilla
    /// Projectile perIDStaticNPCImmunity[idStaticNPCHitCooldown].
    /// </summary>
    internal bool TryRegisterSpecialAmmoStaticHit(int projectileId, ulong entityInstanceId,
        float cooldownSeconds)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        string key = $"{projectileId}:{entityInstanceId}";
        if (_specialAmmoStaticHitUntil.TryGetValue(key, out double until) && until > now)
            return false;
        _specialAmmoStaticHitUntil[key] = now + cooldownSeconds;
        return true;
    }

    public void ClearSpecialAmmoStaticHitsForTest() => _specialAmmoStaticHitUntil.Clear();

    /// <summary>Rendered showcase helper: spawn a special bullet directly in 3D.</summary>
    public SpecialAmmoProjectile SpawnSpecialAmmoProjectileForShowcase(int projectileId,
        Vector3 origin, Vector3 velocity, int damage = 50) =>
        SpawnSpecialAmmoProjectile(projectileId, "Handgun", damage, 0, 0f, velocity, origin);
}
