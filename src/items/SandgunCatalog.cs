using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

public enum SandgunFirearmKind
{
    Sandgun,
    ConfettiGun,
}

public sealed class SandgunAmmoInfo
{
    public string ItemId { get; init; } = "";
    public string BlockId { get; init; } = "";
    public int ProjectileId { get; init; }
    /// <summary>Vanilla PickAmmo projToShoot==42 quirk: num += 5 with default item.damage -1 => +4 for evil/pearl sand.</summary>
    public int DamageBonus { get; init; }
    public int DustId { get; init; }
    public Color Color { get; init; } = Colors.White;
    public Color ExplosionColor { get; init; } = Colors.White;
}

public sealed class SandgunProjectileSpec
{
    public int ProjectileId { get; init; }
    public string SpriteName { get; init; } = "";
    public int Penetrate { get; init; } = 1;
    public int DustId { get; init; }
    public Color Color { get; init; } = Colors.White;
    public Color ExplosionColor { get; init; } = Colors.White;
    public int ClusterChildProjectileId { get; init; }
    public float ExplosionWidthPx { get; init; }
    public int TileBreakRadius { get; init; }
    public bool DestroysTiles => TileBreakRadius > 0;
    public float ExplosionRadiusWorld => ExplosionWidthPx * 0.5f * SandgunCatalog.WorldUnitsPerPixel;
}

public sealed class SandgunWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    public SandgunFirearmKind Kind { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public bool AutoReuse { get; init; }
    public bool Consumable { get; init; }
    public int ProjectileId { get; init; }
    public int ProjectileExtraUpdates { get; init; }
    public int ProjectileTimeLeftUpdates { get; init; } = 3600;
    public string AmmoKind { get; init; } = "";
}

public static class SandgunCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    // Sandgun (266) / SandBlock ammo -> Projectiles 42/65/68/354.
    public const int SandProjectileId = 42;
    public const int EbonsandProjectileId = 65;
    public const int PearlsandProjectileId = 68;
    public const int CrimsandProjectileId = 354;
    public const int SandgunExtraUpdates = 1;
    public const int SandgunMaxUpdates = SandgunExtraUpdates + 1;
    public const int SandgunTimeLeftUpdates = 3600;
    public const int SandgunGravityDelayUpdates = 60;
    public const float SandgunGravityPxPerUpdateSquared = 0.2f;
    public const float SandgunMaxDownSpeedPxPerTick = 10f;
    public const float SandgunExtraDamageOnVariant = 4f; // -1 ammo damage + 5 num quirk
    public const int SandgunTileWidthPx = 10;
    public const int SandgunTileHeightPx = 10;
    public const float SandgunSpritePixelWorldSize = 0.045f;
    public const float SandgunCollisionRadius = 0.35f;

    // Confetti Gun (1000) / Projectile 178.
    public const int ConfettiProjectileId = 178;
    public const int ConfettiTimeLeftUpdates = 2;
    public const int ConfettiBurstDustCount = 85;
    public const int ConfettiBurstGoreCount = 40;
    public const int ConfettiDustFirst = 139;
    public const int ConfettiDustLast = 142;
    public const float ConfettiShootSpeedPxPerTick = 10f;
    public const float ConfettiLifeSeconds = 2f / 60f;
    public const float ConfettiBurstRadius = 0.55f;

    private static readonly Dictionary<string, SandgunAmmoInfo> SandAmmo = BuildSandAmmo();
    private static readonly Dictionary<int, SandgunProjectileSpec> SandProjectiles = BuildSandProjectiles();
    private static readonly Dictionary<string, SandgunWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SandgunWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SandgunWeaponDefinition>(Definitions);

    public static bool TryGetWeapon(string? itemId, out SandgunWeaponDefinition definition)
    {
        definition = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool TryGetSandAmmo(string? itemId, out SandgunAmmoInfo info)
    {
        info = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return SandAmmo.TryGetValue(itemId!, out info!);
    }

    public static SandgunProjectileSpec GetSandProjectileSpec(int projectileId) =>
        SandProjectiles.TryGetValue(projectileId, out var spec) ? spec : SandProjectiles[SandProjectileId];

    public static float PxPerUpdateToWorldPerSec(int extraUpdates = 0) =>
        WorldUnitsPerPixel * TicksPerSecond * (extraUpdates + 1);

    private static Dictionary<string, SandgunAmmoInfo> BuildSandAmmo()
    {
        var list = new SandgunAmmoInfo[]
        {
            // PickAmmo 44695: projToShoot 42 is replaced by 65/68/354 for evil/Pearl/Crimson sand.
            new() { ItemId = "SandBlock", BlockId = "Sand", ProjectileId = 42,
                DamageBonus = 0, DustId = 32,
                Color = new Color(0.9f, 0.8f, 0.5f), ExplosionColor = new Color(0.85f, 0.72f, 0.42f) },
            new() { ItemId = "EbonsandBlock", BlockId = "EbonsandBlock", ProjectileId = 65,
                DamageBonus = 4, DustId = 14,
                Color = new Color(0.62f, 0.52f, 0.78f), ExplosionColor = new Color(0.55f, 0.42f, 0.72f) },
            new() { ItemId = "PearlsandBlock", BlockId = "Pearlsand", ProjectileId = 68,
                DamageBonus = 4, DustId = 51,
                Color = new Color(0.86f, 0.84f, 0.95f), ExplosionColor = new Color(0.82f, 0.8f, 0.95f) },
            new() { ItemId = "CrimsandBlock", BlockId = "CrimsandBlock", ProjectileId = 354,
                DamageBonus = 4, DustId = 36,
                Color = new Color(0.75f, 0.38f, 0.42f), ExplosionColor = new Color(0.72f, 0.3f, 0.34f) },
        };
        var map = new Dictionary<string, SandgunAmmoInfo>(list.Length);
        foreach (var info in list) map[info.ItemId] = info;
        return map;
    }

    private static Dictionary<int, SandgunProjectileSpec> BuildSandProjectiles()
    {
        var specs = new SandgunProjectileSpec[]
        {
            // 42 SandBallGun: penetrate default 1, width10 height10, aiStyle10, extraUpdates1.
            new() { ProjectileId = 42, SpriteName = "Projectile_42", Penetrate = 1, DustId = 32,
                Color = new Color(0.9f, 0.8f, 0.5f), ExplosionColor = new Color(0.85f, 0.72f, 0.42f) },
            // 65/68/354: penetrate -1.
            new() { ProjectileId = 65, SpriteName = "Projectile_65", Penetrate = -1, DustId = 14,
                Color = new Color(0.62f, 0.52f, 0.78f), ExplosionColor = new Color(0.55f, 0.42f, 0.72f) },
            new() { ProjectileId = 68, SpriteName = "Projectile_68", Penetrate = -1, DustId = 51,
                Color = new Color(0.86f, 0.84f, 0.95f), ExplosionColor = new Color(0.82f, 0.8f, 0.95f) },
            new() { ProjectileId = 354, SpriteName = "Projectile_354", Penetrate = -1, DustId = 36,
                Color = new Color(0.75f, 0.38f, 0.42f), ExplosionColor = new Color(0.72f, 0.3f, 0.34f) },
        };
        var map = new Dictionary<int, SandgunProjectileSpec>(specs.Length);
        foreach (var spec in specs) map[spec.ProjectileId] = spec;
        return map;
    }

    private static Dictionary<string, SandgunWeaponDefinition> Build()
    {
        var list = new SandgunWeaponDefinition[]
        {
            // Item 266 Sandgun: useStyle5, useAnimation/useTime16, autoReuse, shoot42,
            // useAmmo Sand, UseSound Item11, damage30, shootSpeed12, noMelee, knockBack5, ranged.
            new()
            {
                ItemId = "Sandgun", ItemNumericId = 266,
                Kind = SandgunFirearmKind.Sandgun,
                BaseDamage = 30, Knockback = 5f,
                UseTimeTicks = 16, UseAnimationTicks = 16,
                ShootSpeedPxPerTick = 12f, AutoReuse = true,
                AmmoKind = "sand", ProjectileId = SandProjectileId,
                ProjectileExtraUpdates = SandgunExtraUpdates,
                ProjectileTimeLeftUpdates = SandgunTimeLeftUpdates,
            },
            // Item 1000 ConfettiGun: useStyle5, shootSpeed10, shoot178, damage0,
            // consumable true, useAnimation/useTime15, noMelee, ranged.
            new()
            {
                ItemId = "ConfettiGun", ItemNumericId = 1000,
                Kind = SandgunFirearmKind.ConfettiGun,
                BaseDamage = 0, Knockback = 0f,
                UseTimeTicks = 15, UseAnimationTicks = 15,
                ShootSpeedPxPerTick = ConfettiShootSpeedPxPerTick,
                Consumable = true,
                ProjectileId = ConfettiProjectileId,
                ProjectileExtraUpdates = 0,
                ProjectileTimeLeftUpdates = ConfettiTimeLeftUpdates,
            },
        };
        var map = new Dictionary<string, SandgunWeaponDefinition>(list.Length);
        foreach (var def in list) map[def.ItemId] = def;
        return map;
    }
}
