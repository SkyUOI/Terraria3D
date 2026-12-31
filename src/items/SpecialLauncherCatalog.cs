using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

public enum LauncherMovementKind
{
    Rocket,
    Grenade,
    Mine,
    Fragment,
}

public enum LauncherVariant
{
    Standard,
    Cluster,
    Wet,
    Lava,
    Honey,
    Dry,
    MiniNuke,
}

public sealed class SpecialLauncherProjectileSpec
{
    public int ProjectileId { get; init; }
    public LauncherMovementKind Movement { get; init; }
    public LauncherVariant Variant { get; init; }
    public int TimeLeftUpdates { get; init; } = 3600;
    public float ExplosionWidthPx { get; init; } = 128f;
    public float ExplosionKnockback { get; init; } = 8f;
    public int ClusterChildProjectileId { get; init; }
    public int TileBreakRadius { get; init; }
    public string SpriteName { get; init; } = "";
    public int SpriteFrames { get; init; } = 1;
    public float PixelWorldSize { get; init; } = 0.05f;
    public float CollisionRadius { get; init; } = 0.38f;
    public Color Color { get; init; } = new(1f, 0.55f, 0.25f);
    public Color ExplosionColor { get; init; } = new(1f, 0.6f, 0.22f);
    public float ExplosionRadiusWorld =>
        ExplosionWidthPx * 0.5f * SpecialLauncherCatalog.WorldUnitsPerPixel;
    public bool RocketDoubleDamage => Movement == LauncherMovementKind.Rocket;
    public bool MineTripleDamage => Movement == LauncherMovementKind.Mine;
    public bool IsProximityMine => Movement == LauncherMovementKind.Mine;
    public bool DestroysTiles => TileBreakRadius > 0;
}

public sealed class SpecialLauncherAmmoInfo
{
    public string ItemId { get; init; } = "";
    public int Damage { get; init; }
    public float Knockback { get; init; }
    public int GrenadeProjectileId { get; init; }
    public int RocketProjectileId { get; init; }
    public int MineProjectileId { get; init; }
}

public sealed class SpecialLauncherWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    public LauncherMovementKind Kind { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public bool AutoReuse { get; init; } = true;
    public int DefaultProjectileId { get; init; }
}

public static class SpecialLauncherCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const int MaxActiveProximityMines = 20;

    // AI_016_Bombs: rocket family accelerates x1.1 until 15 px/tick;
    // grenade gravity starts after ai[0] > 15; mines drag/settle.
    public const float RocketAccelerationPerUpdate = 1.1f;
    public const float RocketMaxSpeedPxPerTick = 15f;
    public const int GrenadeGravityDelayUpdates = 15;
    public const float GravityPxPerUpdateSquared = 0.2f;
    public const float MineDragPerUpdate = 0.97f;
    public const float BounceRestitution = 0.4f;
    // Projectile.UpdateTileCollisions aiStyle16: vertical bounce only when lastVelocity.Y > 0.7.
    public const float BounceMinNormalSpeedPxPerTick = 0.7f;
    public const float StationarySpeedThresholdPxPerTick = 0.5f;
    public const float FragmentGravityDelayUpdates = 10;
    public const float FragmentHorizontalDragWhenGroundedPerUpdate = 0.97f;
    public const int ClusterFragmentCount = 6;
    public const float ClusterFragmentMinSpeedPxPerTick = 4f;
    public const float ClusterFragmentMaxSpeedPxPerTick = 6f;
    public const float ClusterFragmentUpBiasPxPerTick = 1f;
    public const int ClusterFragmentMinTimeLeftSubtract = 30;

    // PrepareBombToBlow explosion hitboxes (px) and knockbacks.
    public const float TierOneTwoExplosionWidthPx = 128f;
    public const float TierThreeFourExplosionWidthPx = 200f;
    public const float ClusterMainExplosionWidthPx = 128f;
    public const float ClusterFragmentExplosionWidthPx = 48f;
    public const float FluidExplosionWidthPx = 48f;
    public const float MiniNukeExplosionWidthPx = 250f;
    public const float TierOneTwoExplosionKnockback = 8f;
    public const float TierThreeFourExplosionKnockback = 10f;
    public const float ClusterExplosionKnockback = 12f;
    public const float ClusterFragmentExplosionKnockback = 8f;
    public const float FluidExplosionKnockback = 12f;
    public const float MiniNukeExplosionKnockback = 12f;

    // Kill_ExplodeTiles radii (tiles) for the subsets that destroy tiles.
    public const int TierTwoTileBreakRadius = 3;
    public const int TierFourTileBreakRadius = 5;
    public const int ClusterTwoFragmentTileBreakRadius = 3;
    public const int MiniNukeTwoTileBreakRadius = 7;

    // IsARocketThatDealsDoubleDamageToPrimaryEnemy only applies while timeLeft > 3.
    public const int DoubleDamageMinTimeLeftUpdates = 4;
    // IsAMineThatDealsTripleDamageWhenStationary applies when velocity < 0.5 px/tick.
    public const int StationaryMineDamageMultiplier = 3;

    private static readonly Dictionary<int, SpecialLauncherProjectileSpec> ProjectileSpecs =
        BuildProjectileSpecs();
    private static readonly Dictionary<string, SpecialLauncherAmmoInfo> Ammo = BuildAmmo();
    private static readonly Dictionary<string, SpecialLauncherWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SpecialLauncherWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SpecialLauncherWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out SpecialLauncherWeaponDefinition definition)
    {
        definition = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool TryGetAmmo(string? itemId, out SpecialLauncherAmmoInfo info)
    {
        info = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return Ammo.TryGetValue(itemId!, out info!);
    }

    public static bool TryGetAmmoProjectile(string? ammoItemId, LauncherMovementKind kind,
        out int projectileId)
    {
        projectileId = 0;
        if (!TryGetAmmo(ammoItemId, out var ammo)) return false;
        projectileId = kind switch
        {
            LauncherMovementKind.Grenade => ammo.GrenadeProjectileId,
            LauncherMovementKind.Rocket => ammo.RocketProjectileId,
            LauncherMovementKind.Mine => ammo.MineProjectileId,
            _ => 0,
        };
        return projectileId > 0;
    }

    public static SpecialLauncherProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec)
            ? spec
            : ProjectileSpecs[133];

    public static bool IsLauncherProjectile(int projectileId) =>
        ProjectileSpecs.ContainsKey(projectileId);

    public static bool IsProximityMineProjectile(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec) && spec.IsProximityMine;

    public static float PxPerTickToWorldPerSec(float pxPerTick) =>
        pxPerTick * WorldUnitsPerPixel * TicksPerSecond;

    private static Dictionary<int, SpecialLauncherProjectileSpec> BuildProjectileSpecs()
    {
        var specs = new List<SpecialLauncherProjectileSpec>();
        var tierColors = new[]
        {
            (new Color(1f, 0.5f, 0.28f), new Color(1f, 0.58f, 0.24f)),
            (new Color(0.5f, 0.95f, 0.45f), new Color(0.42f, 0.9f, 0.32f)),
            (new Color(0.45f, 0.65f, 1f), new Color(0.35f, 0.55f, 1f)),
            (new Color(1f, 0.85f, 0.3f), new Color(1f, 0.72f, 0.18f)),
        };
        // Base rocket tiers 133-144: per tier [Grenade, Rocket, Mine].
        for (int tier = 0; tier < 4; tier++)
        {
            int first = 133 + tier * 3;
            bool heavy = tier >= 2;
            float width = heavy ? TierThreeFourExplosionWidthPx : TierOneTwoExplosionWidthPx;
            float explosionKb = heavy
                ? TierThreeFourExplosionKnockback
                : TierOneTwoExplosionKnockback;
            int tileRadius = tier == 1 ? TierTwoTileBreakRadius
                : tier == 3 ? TierFourTileBreakRadius
                : 0;
            var (color, explosionColor) = tierColors[tier];
            var movements = new[]
            {
                LauncherMovementKind.Grenade,
                LauncherMovementKind.Rocket,
                LauncherMovementKind.Mine,
            };
            for (int i = 0; i < movements.Length; i++)
            {
                int id = first + i;
                specs.Add(MakeSpec(id, movements[i], LauncherVariant.Standard, width, explosionKb,
                    tileRadius, 0, 1, color, explosionColor));
            }
        }

        // Cluster Rocket I (776/777/778) + fragments 779; Cluster Rocket II (780/781/782) + 783.
        specs.Add(MakeSpec(776, LauncherMovementKind.Rocket, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, 0, 779, 1,
            new Color(1f, 0.72f, 0.35f), new Color(1f, 0.58f, 0.2f)));
        specs.Add(MakeSpec(777, LauncherMovementKind.Grenade, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, 0, 779, 1,
            new Color(1f, 0.72f, 0.35f), new Color(1f, 0.58f, 0.2f)));
        specs.Add(MakeSpec(778, LauncherMovementKind.Mine, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, 0, 779, 1,
            new Color(1f, 0.72f, 0.35f), new Color(1f, 0.58f, 0.2f)));
        specs.Add(MakeSpec(779, LauncherMovementKind.Fragment, LauncherVariant.Cluster,
            ClusterFragmentExplosionWidthPx, ClusterFragmentExplosionKnockback, 0, 0, 4,
            new Color(1f, 0.75f, 0.4f), new Color(1f, 0.56f, 0.18f)));

        specs.Add(MakeSpec(780, LauncherMovementKind.Rocket, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, ClusterTwoFragmentTileBreakRadius, 783, 1,
            new Color(1f, 0.62f, 0.3f), new Color(1f, 0.48f, 0.16f)));
        specs.Add(MakeSpec(781, LauncherMovementKind.Grenade, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, ClusterTwoFragmentTileBreakRadius, 783, 1,
            new Color(1f, 0.62f, 0.3f), new Color(1f, 0.48f, 0.16f)));
        specs.Add(MakeSpec(782, LauncherMovementKind.Mine, LauncherVariant.Cluster,
            ClusterMainExplosionWidthPx, ClusterExplosionKnockback, ClusterTwoFragmentTileBreakRadius, 783, 1,
            new Color(1f, 0.62f, 0.3f), new Color(1f, 0.48f, 0.16f)));
        specs.Add(MakeSpec(783, LauncherMovementKind.Fragment, LauncherVariant.Cluster,
            ClusterFragmentExplosionWidthPx, ClusterFragmentExplosionKnockback,
            ClusterTwoFragmentTileBreakRadius, 0, 4,
            new Color(1f, 0.65f, 0.32f), new Color(1f, 0.48f, 0.16f)));

        // Wet 784/785/786, Lava 787/788/789, Honey 790/791/792.
        AddFluidFamily(specs, 784, LauncherVariant.Wet,
            new Color(0.4f, 0.68f, 1f), new Color(0.25f, 0.58f, 1f));
        AddFluidFamily(specs, 787, LauncherVariant.Lava,
            new Color(1f, 0.42f, 0.25f), new Color(1f, 0.32f, 0.14f));
        AddFluidFamily(specs, 790, LauncherVariant.Honey,
            new Color(1f, 0.76f, 0.25f), new Color(1f, 0.66f, 0.12f));

        // MiniNuke I 793/794/795 and MiniNuke II 796/797/798.
        AddVariantFamily(specs, 793, LauncherVariant.MiniNuke,
            new Color(0.82f, 0.85f, 0.4f), new Color(0.95f, 0.78f, 0.3f),
            MiniNukeExplosionWidthPx, MiniNukeExplosionKnockback, 0);
        AddVariantFamily(specs, 796, LauncherVariant.MiniNuke,
            new Color(1f, 0.55f, 0.32f), new Color(1f, 0.45f, 0.2f),
            MiniNukeExplosionWidthPx, MiniNukeExplosionKnockback, MiniNukeTwoTileBreakRadius);

        // DryRocket 799/800/801.
        AddVariantFamily(specs, 799, LauncherVariant.Dry,
            new Color(0.82f, 0.85f, 0.88f), new Color(0.88f, 0.9f, 0.92f),
            FluidExplosionWidthPx, FluidExplosionKnockback, 0);

        var map = new Dictionary<int, SpecialLauncherProjectileSpec>(specs.Count);
        foreach (var spec in specs)
            map[spec.ProjectileId] = spec;
        return map;
    }

    private static void AddFluidFamily(List<SpecialLauncherProjectileSpec> specs, int rocketId,
        LauncherVariant variant, Color color, Color explosionColor)
    {
        // IDs are ordered Rocket, Grenade, Mine.
        specs.Add(MakeSpec(rocketId, LauncherMovementKind.Rocket, variant,
            FluidExplosionWidthPx, FluidExplosionKnockback, 0, 0, 1, color, explosionColor));
        specs.Add(MakeSpec(rocketId + 1, LauncherMovementKind.Grenade, variant,
            FluidExplosionWidthPx, FluidExplosionKnockback, 0, 0, 1, color, explosionColor));
        specs.Add(MakeSpec(rocketId + 2, LauncherMovementKind.Mine, variant,
            FluidExplosionWidthPx, FluidExplosionKnockback, 0, 0, 1, color, explosionColor));
    }

    private static void AddVariantFamily(List<SpecialLauncherProjectileSpec> specs, int firstId,
        LauncherVariant variant, Color color, Color explosionColor, float width,
        float explosionKb, int tileRadius)
    {
        // Matches 793/794/795, 796/797/798, 799/800/801 ordering Rocket/Grenade/Mine.
        specs.Add(MakeSpec(firstId, LauncherMovementKind.Rocket, variant,
            width, explosionKb, tileRadius, 0, 1, color, explosionColor));
        specs.Add(MakeSpec(firstId + 1, LauncherMovementKind.Grenade, variant,
            width, explosionKb, tileRadius, 0, 1, color, explosionColor));
        specs.Add(MakeSpec(firstId + 2, LauncherMovementKind.Mine, variant,
            width, explosionKb, tileRadius, 0, 1, color, explosionColor));
    }

    private static SpecialLauncherProjectileSpec MakeSpec(int id, LauncherMovementKind movement,
        LauncherVariant variant, float explosionWidth, float explosionKb, int tileBreakRadius,
        int clusterChildId, int spriteFrames, Color color, Color explosionColor)
    {
        int timeLeft = movement == LauncherMovementKind.Fragment ? 60
            : movement == LauncherMovementKind.Grenade ? 180
            : 3600;
        return new SpecialLauncherProjectileSpec
        {
            ProjectileId = id,
            Movement = movement,
            Variant = variant,
            TimeLeftUpdates = timeLeft,
            ExplosionWidthPx = explosionWidth,
            ExplosionKnockback = explosionKb,
            ClusterChildProjectileId = clusterChildId,
            TileBreakRadius = tileBreakRadius,
            SpriteName = $"Projectile_{id}",
            SpriteFrames = spriteFrames,
            PixelWorldSize = 0.05f,
            CollisionRadius = 0.38f,
            Color = color,
            ExplosionColor = explosionColor,
        };
    }

    private static Dictionary<string, SpecialLauncherAmmoInfo> BuildAmmo()
    {
        var list = new SpecialLauncherAmmoInfo[]
        {
            // Item.cs 771-774, 4445-4449, 4457-4459: damage / knockBack.
            // SpecificLauncherAmmoProjectileMatches: Grenade / Rocket / Mine projectile IDs.
            new() { ItemId = "RocketI", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 133, RocketProjectileId = 134, MineProjectileId = 135 },
            new() { ItemId = "RocketII", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 136, RocketProjectileId = 137, MineProjectileId = 138 },
            new() { ItemId = "RocketIII", Damage = 65, Knockback = 6f,
                GrenadeProjectileId = 139, RocketProjectileId = 140, MineProjectileId = 141 },
            new() { ItemId = "RocketIV", Damage = 65, Knockback = 6f,
                GrenadeProjectileId = 142, RocketProjectileId = 143, MineProjectileId = 144 },
            new() { ItemId = "ClusterRocketI", Damage = 50, Knockback = 4f,
                GrenadeProjectileId = 777, RocketProjectileId = 776, MineProjectileId = 778 },
            new() { ItemId = "ClusterRocketII", Damage = 50, Knockback = 4f,
                GrenadeProjectileId = 781, RocketProjectileId = 780, MineProjectileId = 782 },
            new() { ItemId = "WetRocket", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 785, RocketProjectileId = 784, MineProjectileId = 786 },
            new() { ItemId = "LavaRocket", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 788, RocketProjectileId = 787, MineProjectileId = 789 },
            new() { ItemId = "HoneyRocket", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 791, RocketProjectileId = 790, MineProjectileId = 792 },
            new() { ItemId = "DryRocket", Damage = 40, Knockback = 4f,
                GrenadeProjectileId = 800, RocketProjectileId = 799, MineProjectileId = 801 },
            new() { ItemId = "MiniNukeI", Damage = 75, Knockback = 4f,
                GrenadeProjectileId = 794, RocketProjectileId = 793, MineProjectileId = 795 },
            new() { ItemId = "MiniNukeII", Damage = 75, Knockback = 4f,
                GrenadeProjectileId = 797, RocketProjectileId = 796, MineProjectileId = 798 },
        };
        var map = new Dictionary<string, SpecialLauncherAmmoInfo>(list.Length);
        foreach (var info in list)
            map[info.ItemId] = info;
        return map;
    }

    private static Dictionary<string, SpecialLauncherWeaponDefinition> Build()
    {
        var list = new SpecialLauncherWeaponDefinition[]
        {
            // Item 758 GrenadeLauncher: autoReuse, useTime/Animation 20, useAmmo Rocket,
            // shoot 133 (overridden by specific ammo map), damage 60, shootSpeed 10, kb 4.
            new()
            {
                ItemId = "GrenadeLauncher", ItemNumericId = 758,
                Kind = LauncherMovementKind.Grenade, BaseDamage = 60, Knockback = 4f,
                UseTimeTicks = 20, UseAnimationTicks = 20, ShootSpeedPxPerTick = 10f,
                DefaultProjectileId = 133,
            },
            // Item 759 RocketLauncher: autoReuse, useTime/Animation 30, useAmmo Rocket,
            // shoot 134, damage 55, shootSpeed 5, kb 4.
            new()
            {
                ItemId = "RocketLauncher", ItemNumericId = 759,
                Kind = LauncherMovementKind.Rocket, BaseDamage = 55, Knockback = 4f,
                UseTimeTicks = 30, UseAnimationTicks = 30, ShootSpeedPxPerTick = 5f,
                DefaultProjectileId = 134,
            },
            // Item 760 ProximityMineLauncher: autoReuse, useTime/Animation 50,
            // useAmmo Rocket, shoot 135, damage 80, shootSpeed 12, kb 4; 20-mine cap.
            new()
            {
                ItemId = "ProximityMineLauncher", ItemNumericId = 760,
                Kind = LauncherMovementKind.Mine, BaseDamage = 80, Knockback = 4f,
                UseTimeTicks = 50, UseAnimationTicks = 50, ShootSpeedPxPerTick = 12f,
                DefaultProjectileId = 135,
            },
        };
        var map = new Dictionary<string, SpecialLauncherWeaponDefinition>(list.Length);
        foreach (var def in list)
            map[def.ItemId] = def;
        return map;
    }
}
