using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 metal shortswords (Item.cs SetDefaults1(6) and per-item overrides):
/// useStyle 13, noMelee, single-use (autoReuse false), shoot Projectile 938-945,
/// shootSpeed 2.1 px/update, melee true (meleeSpeed divides shootSpeed and scales
/// useTime/useAnimation). Copper 3507 / Tin 3501 / Iron 6 / Lead 3495 / Silver 3513 /
/// Tungsten 3489 / Gold 3519 / Platinum 3483.
/// </summary>
public partial class Player
{
    public sealed record ShortswordDefinition(
        string ItemId,
        int ItemIdNumber,
        int ProjectileId,
        int Damage,
        float Knockback,
        int UseTicks,
        float ShootSpeedPxPerUpdate,
        float ItemScale,
        bool AutoReuse);

    private static readonly ShortswordDefinition[] Shortswords =
    {
        // Item.cs 26129-26139 (3507, SetDefaults1(6) + overrides).
        new("CopperShortsword", 3507, 938, 5, 4f, 13, 2.1f, 0.8f, false),
        // Item.cs 26195-26205 (3501).
        new("TinShortsword", 3501, 939, 7, 4f, 12, 2.1f, 0.85f, false),
        // Item.cs 1179-1193 (6, SetDefaults1(6)).
        new("IronShortsword", 6, 940, 8, 4f, 12, 2.1f, 1f, false),
        // Item.cs 26253-26263 (3495).
        new("LeadShortsword", 3495, 941, 9, 4f, 12, 2.1f, 0.925f, false),
        // Item.cs 26078-26088 (3513).
        new("SilverShortsword", 3513, 942, 9, 4f, 12, 2.1f, 0.95f, false),
        // Item.cs 26312-26322 (3489).
        new("TungstenShortsword", 3489, 943, 10, 4f, 11, 2.1f, 0.95f, false),
        // Item.cs 26020-26031 (3519).
        new("GoldShortsword", 3519, 944, 12, 5f, 11, 2.1f, 0.95f, false),
        // Item.cs 26371-26381 (3483).
        new("PlatinumShortsword", 3483, 945, 13, 5f, 10, 2.1f, 0.975f, false),
    };

    public int ShortswordStabsSpawnedForTest { get; private set; }

    public void ResetShortswordWeaponsForTest()
    {
        ShortswordStabsSpawnedForTest = 0;
    }

    public static bool TryGetShortsword(string? itemId, out ShortswordDefinition definition)
    {
        if (!string.IsNullOrEmpty(itemId))
        {
            foreach (ShortswordDefinition candidate in Shortswords)
            {
                if (candidate.ItemId == itemId)
                {
                    definition = candidate;
                    return true;
                }
            }
        }
        definition = null!;
        return false;
    }

    internal void FireShortswordStab(ShortswordDefinition definition, int baseDamage,
        int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 0.001f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        // Vanilla ItemCheck_Shoot: melee shootSpeed is divided by player.meleeSpeed
        // (prefix speed affects item useTime/useAnimation only).
        float meleeSpeed = Mathf.Max(0.25f, MeleeSpeedMultiplier);
        float velocityPxPerUpdate = definition.ShootSpeedPxPerUpdate / meleeSpeed;
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        float knockback = ApplySelectedPrefixKnockback(definition.Knockback);
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration;
        var stab = new ShortswordStabProjectile
        {
            Name = definition.ItemId + "Stab",
            OwnerPlayer = this,
            SourceItemId = definition.ItemId,
            ProjectileId = definition.ProjectileId,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            ItemScale = definition.ItemScale,
            AimDirection = forward,
            VelocityPxPerUpdate = velocityPxPerUpdate,
        };
        _main.AddChild(stab);
        stab.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        ShortswordStabsSpawnedForTest++;
    }
}
