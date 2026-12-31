using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

public enum FestiveLauncherKind
{
    SnowmanCannon,
    CelebrationMk2,
}

public enum FestiveProjectileKind
{
    SnowmanRocket,
    SnowmanFragment,
    CelebrationRocket,
}

public enum FestiveProjectileVariant
{
    Standard,
    Cluster,
    Wet,
    Lava,
    Honey,
    Dry,
    MiniNuke,
}

public sealed class FestiveProjectileSpec
{
    public int ProjectileId { get; init; }
    public FestiveProjectileKind Kind { get; init; }
    public FestiveProjectileVariant Variant { get; init; }
    public int TimeLeftUpdates { get; init; } = 3600;
    public int ExtraUpdates { get; init; }
    public float ExplosionWidthPx { get; init; } = 128f;
    public float ExplosionKnockback { get; init; } = 8f;
    public bool UseProjectileKnockback { get; init; }
    public int TileBreakRadius { get; init; }
    public int ClusterChildProjectileId { get; init; }
    public string SpriteName { get; init; } = "";
    public int SpriteFrames { get; init; } = 1;
    public float PixelWorldSize { get; init; } = 0.045f;
    public float CollisionRadius { get; init; } = 0.4f;
    public Color Color { get; init; } = new(0.65f, 0.9f, 1f);
    public Color ExplosionColor { get; init; } = new(0.7f, 0.92f, 1f);
    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * FestiveLauncherCatalog.TicksPerSecond);
    public float ExplosionRadiusWorld =>
        ExplosionWidthPx * 0.5f * FestiveLauncherCatalog.WorldUnitsPerPixel;
    public bool DestroysTiles => TileBreakRadius > 0;
}

public sealed class FestiveLauncherAmmoInfo
{
    public string ItemId { get; init; } = "";
    public int Damage { get; init; }
    public float Knockback { get; init; }
    public int SnowmanProjectileId { get; init; }
    public int CelebrationProjectileId { get; init; }
}

public sealed class FestiveLauncherWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    public FestiveLauncherKind Kind { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public bool AutoReuse { get; init; } = true;
    public bool Channel { get; init; }
    public float WeaponAmmoSaveChance { get; init; }
    public int DefaultProjectileId { get; init; }
}

public static class FestiveLauncherCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    // Snowman Cannon / Projectiles 338-341, 803-810, fragments 862-863.
    public const int SnowmanFirstProjectileId = 338;
    public const int SnowmanLastProjectileId = 341;
    public const int SnowmanClusterFragmentOneId = 862;
    public const int SnowmanClusterFragmentTwoId = 863;
    public const float SnowmanHomingSearchRangePx = 600f;
    public const float SnowmanHomingSpeedPxPerTick = 16f;
    public const float SnowmanHomingLerp = 1f / 12f;
    public const float SnowmanAi0TargetSearchThreshold = 30f;
    public const int SnowmanAi0IncrementsPerTick = 2; // AI_016_Bombs homing +1 and trailing +1.
    public const int ClusterFragmentCount = 6;
    public const float ClusterFragmentMinSpeedPxPerTick = 4f;
    public const float ClusterFragmentMaxSpeedPxPerTick = 6f;
    public const float ClusterFragmentUpBiasPxPerTick = 1f;
    public const int ClusterFragmentMinTimeLeftSubtract = 30;
    public const float BounceRestitution = 0.4f;
    public const float BounceMinNormalSpeedPxPerTick = 0.7f;
    public const float FragmentGravityDelayUpdates = 10f;
    public const float GravityPxPerUpdateSquared = 0.2f;
    public const float FragmentHorizontalDragWhenGroundedPerUpdate = 0.97f;

    // Snowman PrepareBombToBlow hitboxes / knockbacks.
    public const float SnowmanTierOneTwoExplosionWidthPx = 128f;
    public const float SnowmanTierThreeFourExplosionWidthPx = 200f;
    public const float SnowmanClusterExplosionWidthPx = 128f;
    public const float SnowmanFragmentExplosionWidthPx = 48f;
    public const float SnowmanFluidExplosionWidthPx = 48f;
    public const float SnowmanMiniNukeExplosionWidthPx = 250f;
    public const float SnowmanTierOneTwoExplosionKnockback = 8f;
    public const float SnowmanTierThreeFourExplosionKnockback = 10f;
    public const float SnowmanClusterExplosionKnockback = 12f;
    public const float SnowmanFragmentExplosionKnockback = 8f;
    public const float SnowmanFluidExplosionKnockback = 12f;
    public const float SnowmanMiniNukeExplosionKnockback = 12f;

    // Kill_ExplodeTiles radii: 339=3, 341=5, 804=3, 809=7, 863=3.
    public const int SnowmanTwoTileBreakRadius = 3;
    public const int SnowmanFourTileBreakRadius = 5;
    public const int SnowmanClusterTwoTileBreakRadius = 3;
    public const int SnowmanMiniNukeTwoTileBreakRadius = 7;

    // Celebration Mk2 (Item 3930), held Projectile 714 and rockets 715-718.
    public const int CelebrationHeldProjectileId = 714;
    public const int CelebrationFirstProjectileId = 715;
    public const int CelebrationLastProjectileId = 718;
    public const int CelebrationVolleyIntervalTicks = 8;
    public const int CelebrationExtraUpdates = 2;
    public const int CelebrationTimeLeftUpdates = 360 * 3; // 6s at extraUpdates 2.
    public const float CelebrationRocketSpeedPxPerTick = 8f;
    public const float CelebrationModeThreeBonusSpeedPxPerTick = 1f;
    public const float CelebrationRocketMaxDownSpeedPxPerTick = 16f;
    public const float CelebrationFirstSpreadHalfRad = 0.1308997f * 0.5f;
    public const float CelebrationSecondSpreadHalfRad = 0.19634954f * 0.5f;
    public const float CelebrationModeFiveFanAngleRad = Mathf.Tau / 80f;
    public const float CelebrationModeThreeHomingRangePx = 800f;
    public const float CelebrationModeThreeLockRangePx = 1000f;
    public const int CelebrationModeThreeSearchDelayUpdates = 20;
    public const int CelebrationModeThreeGravityDelayUpdates = 25;
    public const float CelebrationModeZeroGravityDelayUpdates = 20f;
    public const float CelebrationModeZeroGravityPx = 0.12f;
    public const float CelebrationModeOneJumpPx = 10f;
    public const int CelebrationModeOneJumpUpdate = 10;
    public const float CelebrationModeOneGravityPx = 0.25f;
    public const int CelebrationModeTwoGravityDelayUpdates = 60;
    public const float CelebrationModeTwoGravityPx = 0.15f;
    public const int CelebrationModeFourWobbleOffsetUpdates = 45;
    public const int CelebrationModeFourWobblePhasePeriod = 45;
    public const float CelebrationModeFourWobbleDisplacementPx = 3f;
    public const int CelebrationModeFourGravityDelayUpdates = 10;
    public const float CelebrationModeFourGravityPx = 0.04f;
    public const int CelebrationModeFiveGravityDelayUpdates = 40;
    public const float CelebrationModeFiveGravityPx = 0.08f;
    public const int CelebrationModeSixGravityDelayUpdates = 30;
    public const float CelebrationModeSixGravityPx = 0.10f;
    public const float CelebrationRocket128ExplosionWidthPx = 128f;
    public const float CelebrationRocket240ExplosionWidthPx = 240f;
    public const int CelebrationRocket716TileBreakRadius = 3;
    public const int CelebrationRocket718TileBreakRadius = 5;
    public const int CelebrationModeCount = 7;
    public const int CelebrationHeldProjectileSpriteFrames = 7;
    public const int CelebrationChannelLeaseTicks = 8;

    private static readonly Dictionary<int, FestiveProjectileSpec> ProjectileSpecs = BuildProjectileSpecs();
    private static readonly Dictionary<string, FestiveLauncherAmmoInfo> Ammo = BuildAmmo();
    private static readonly Dictionary<string, FestiveLauncherWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, FestiveLauncherWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, FestiveLauncherWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out FestiveLauncherWeaponDefinition definition)
    {
        definition = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool TryGetAmmo(string? itemId, out FestiveLauncherAmmoInfo info)
    {
        info = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        return Ammo.TryGetValue(itemId!, out info!);
    }

    public static int GetAmmoProjectile(FestiveLauncherKind kind, FestiveLauncherAmmoInfo ammo) =>
        kind == FestiveLauncherKind.SnowmanCannon
            ? ammo.SnowmanProjectileId
            : ammo.CelebrationProjectileId;

    public static FestiveProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec) ? spec : ProjectileSpecs[338];

    public static bool IsProjectileKnown(int projectileId) => ProjectileSpecs.ContainsKey(projectileId);

    public static Color GetCelebrationColor(int mode)
    {
        return (mode % CelebrationModeCount) switch
        {
            0 => new Color(1f, 0f, 0f),
            1 => new Color(1f, 0.55f, 0f),
            2 => new Color(1f, 0.84f, 0f),
            3 => new Color(0.5f, 1f, 0f),
            4 => new Color(0.25f, 0.4f, 1f),
            5 => new Color(80f / 255f, 20f / 255f, 180f / 255f),
            _ => new Color(1f, 0.41f, 0.71f),
        };
    }

    public static float PxPerUpdateToWorldPerSec(int extraUpdates = 0) =>
        WorldUnitsPerPixel * TicksPerSecond * (extraUpdates + 1);

    private static Dictionary<int, FestiveProjectileSpec> BuildProjectileSpecs()
    {
        var specs = new List<FestiveProjectileSpec>();
        var snowColor = new Color(0.68f, 0.9f, 1f);
        var snowExplosion = new Color(0.78f, 0.94f, 1f);

        // Snowman Cannon base tiers: RocketI->338, RocketII->339, RocketIII->340, RocketIV->341.
        // 338/339: 128x128 kb8; 340/341: 200x200 kb10. 339/341 break tiles radius 3/5.
        specs.Add(MakeSnowman(338, 128f, 8f, 0, 1, snowColor, snowExplosion));
        specs.Add(MakeSnowman(339, 128f, 8f, SnowmanTwoTileBreakRadius, 1, snowColor, snowExplosion));
        specs.Add(MakeSnowman(340, 200f, 10f, 0, 1, snowColor, snowExplosion));
        specs.Add(MakeSnowman(341, 200f, 10f, SnowmanFourTileBreakRadius, 1, snowColor, snowExplosion));

        // Cluster snowman rockets 803/804 -> fragments 862/863.
        specs.Add(MakeSnowman(803, 128f, 12f, 0, 1, snowColor, snowExplosion,
            FestiveProjectileVariant.Cluster, SnowmanClusterFragmentOneId));
        specs.Add(MakeSnowman(804, 128f, 12f, SnowmanClusterTwoTileBreakRadius, 1,
            snowColor, snowExplosion, FestiveProjectileVariant.Cluster,
            SnowmanClusterFragmentTwoId));
        specs.Add(MakeSnowman(862, 48f, 8f, 0, 4, snowColor, snowExplosion,
            FestiveProjectileVariant.Cluster, 0, FestiveProjectileKind.SnowmanFragment));
        specs.Add(MakeSnowman(863, 48f, 8f, SnowmanClusterTwoTileBreakRadius, 4,
            snowColor, snowExplosion, FestiveProjectileVariant.Cluster, 0,
            FestiveProjectileKind.SnowmanFragment));

        // Fluid snowman rockets: Wet 805, Lava 806, Honey 807, Dry 810.
        specs.Add(MakeSnowman(805, 48f, 12f, 0, 1, new Color(0.45f, 0.72f, 1f),
            new Color(0.3f, 0.62f, 1f), FestiveProjectileVariant.Wet));
        specs.Add(MakeSnowman(806, 48f, 12f, 0, 1, new Color(1f, 0.45f, 0.28f),
            new Color(1f, 0.34f, 0.16f), FestiveProjectileVariant.Lava));
        specs.Add(MakeSnowman(807, 48f, 12f, 0, 1, new Color(1f, 0.78f, 0.28f),
            new Color(1f, 0.68f, 0.14f), FestiveProjectileVariant.Honey));
        specs.Add(MakeSnowman(810, 48f, 12f, 0, 1, new Color(0.82f, 0.86f, 0.9f),
            new Color(0.9f, 0.92f, 0.95f), FestiveProjectileVariant.Dry));

        // MiniNuke snowman rockets 808/809: 250x250 kb12; 809 breaks radius 7.
        specs.Add(MakeSnowman(808, 250f, 12f, 0, 1, new Color(0.82f, 0.86f, 0.42f),
            new Color(0.95f, 0.8f, 0.32f), FestiveProjectileVariant.MiniNuke));
        specs.Add(MakeSnowman(809, 250f, 12f, SnowmanMiniNukeTwoTileBreakRadius, 1,
            new Color(1f, 0.55f, 0.32f), new Color(1f, 0.45f, 0.2f),
            FestiveProjectileVariant.MiniNuke));

        // Celebration Mk2 rockets 715-718: 6s, extraUpdates2, 128/240px explosions, kb unchanged.
        specs.Add(MakeCelebration(715, CelebrationRocket128ExplosionWidthPx, 0));
        specs.Add(MakeCelebration(716, CelebrationRocket128ExplosionWidthPx,
            CelebrationRocket716TileBreakRadius));
        specs.Add(MakeCelebration(717, CelebrationRocket240ExplosionWidthPx, 0));
        specs.Add(MakeCelebration(718, CelebrationRocket240ExplosionWidthPx,
            CelebrationRocket718TileBreakRadius));

        var map = new Dictionary<int, FestiveProjectileSpec>(specs.Count);
        foreach (var spec in specs) map[spec.ProjectileId] = spec;
        return map;
    }

    private static FestiveProjectileSpec MakeSnowman(int id, float explosionWidth,
        float explosionKb, int tileBreakRadius, int spriteFrames, Color color,
        Color explosionColor, FestiveProjectileVariant variant = FestiveProjectileVariant.Standard,
        int clusterChildId = 0,
        FestiveProjectileKind kind = FestiveProjectileKind.SnowmanRocket)
    {
        return new FestiveProjectileSpec
        {
            ProjectileId = id,
            Kind = kind,
            Variant = variant,
            TimeLeftUpdates = kind == FestiveProjectileKind.SnowmanFragment ? 60 : 3600,
            ExplosionWidthPx = explosionWidth,
            ExplosionKnockback = explosionKb,
            UseProjectileKnockback = false,
            TileBreakRadius = tileBreakRadius,
            ClusterChildProjectileId = clusterChildId,
            SpriteName = $"Projectile_{id}",
            SpriteFrames = spriteFrames,
            PixelWorldSize = 0.045f,
            CollisionRadius = 0.4f,
            Color = color,
            ExplosionColor = explosionColor,
        };
    }

    private static FestiveProjectileSpec MakeCelebration(int id, float explosionWidth,
        int tileBreakRadius)
    {
        return new FestiveProjectileSpec
        {
            ProjectileId = id,
            Kind = FestiveProjectileKind.CelebrationRocket,
            Variant = FestiveProjectileVariant.Standard,
            TimeLeftUpdates = CelebrationTimeLeftUpdates,
            ExtraUpdates = CelebrationExtraUpdates,
            ExplosionWidthPx = explosionWidth,
            ExplosionKnockback = 0f,
            UseProjectileKnockback = true,
            TileBreakRadius = tileBreakRadius,
            SpriteName = $"Projectile_{id}",
            SpriteFrames = 1,
            PixelWorldSize = 0.03f,
            CollisionRadius = 0.42f,
            Color = GetCelebrationColor(0),
            ExplosionColor = GetCelebrationColor(0),
        };
    }

    private static Dictionary<string, FestiveLauncherAmmoInfo> BuildAmmo()
    {
        var list = new FestiveLauncherAmmoInfo[]
        {
            new() { ItemId = "RocketI", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 338, CelebrationProjectileId = 715 },
            new() { ItemId = "RocketII", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 339, CelebrationProjectileId = 716 },
            new() { ItemId = "RocketIII", Damage = 65, Knockback = 6f,
                SnowmanProjectileId = 340, CelebrationProjectileId = 717 },
            new() { ItemId = "RocketIV", Damage = 65, Knockback = 6f,
                SnowmanProjectileId = 341, CelebrationProjectileId = 718 },
            new() { ItemId = "ClusterRocketI", Damage = 50, Knockback = 4f,
                SnowmanProjectileId = 803, CelebrationProjectileId = 717 },
            new() { ItemId = "ClusterRocketII", Damage = 50, Knockback = 4f,
                SnowmanProjectileId = 804, CelebrationProjectileId = 718 },
            new() { ItemId = "WetRocket", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 805, CelebrationProjectileId = 717 },
            new() { ItemId = "LavaRocket", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 806, CelebrationProjectileId = 717 },
            new() { ItemId = "HoneyRocket", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 807, CelebrationProjectileId = 717 },
            new() { ItemId = "DryRocket", Damage = 40, Knockback = 4f,
                SnowmanProjectileId = 810, CelebrationProjectileId = 717 },
            new() { ItemId = "MiniNukeI", Damage = 75, Knockback = 4f,
                SnowmanProjectileId = 808, CelebrationProjectileId = 717 },
            new() { ItemId = "MiniNukeII", Damage = 75, Knockback = 4f,
                SnowmanProjectileId = 809, CelebrationProjectileId = 718 },
        };
        var map = new Dictionary<string, FestiveLauncherAmmoInfo>(list.Length);
        foreach (var info in list) map[info.ItemId] = info;
        return map;
    }

    private static Dictionary<string, FestiveLauncherWeaponDefinition> Build()
    {
        var list = new FestiveLauncherWeaponDefinition[]
        {
            // Item 1946 SnowmanCannon: autoReuse, useTime/Animation15, useAmmo Rocket,
            // damage67, shootSpeed15, kb4, UseSound Item11; SpecificLauncherAmmoProjectileMatches.
            new()
            {
                ItemId = "SnowmanCannon", ItemNumericId = 1946,
                Kind = FestiveLauncherKind.SnowmanCannon,
                BaseDamage = 67, Knockback = 4f,
                UseTimeTicks = 15, UseAnimationTicks = 15,
                ShootSpeedPxPerTick = 15f,
                DefaultProjectileId = 338,
            },
            // Item 3930 Celeb2: channel, autoReuse, useTime/Animation6, shootSpeed17,
            // damage50, knockBack10, UseSound null, shoot714, useAmmo Rocket, 1/2 ammo save.
            new()
            {
                ItemId = "Celeb2", ItemNumericId = 3930,
                Kind = FestiveLauncherKind.CelebrationMk2,
                BaseDamage = 50, Knockback = 10f,
                UseTimeTicks = 6, UseAnimationTicks = 6,
                ShootSpeedPxPerTick = 17f,
                Channel = true,
                WeaponAmmoSaveChance = 0.5f,
                DefaultProjectileId = CelebrationHeldProjectileId,
            },
        };
        var map = new Dictionary<string, FestiveLauncherWeaponDefinition>(list.Length);
        foreach (var def in list) map[def.ItemId] = def;
        return map;
    }
}
