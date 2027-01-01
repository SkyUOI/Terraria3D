using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

public enum MagicHazardKind
{
    None,
    NimbusCloud,
    ClingerWall,
    MagnetSphere,
    ShadowbeamBeam,
    RainbowGun,
}

/// <summary>
/// Vanilla Terraria 1.4.6.2 magic-weapon definitions sourced from
/// <c>Item.cs</c> SetDefaults and <c>Projectile.cs</c> SetDefaults/AI.
/// All distances use the project's 16 px = 0.5 world unit mapping
/// (1 px = 0.03125 world units, 60 physics ticks per second).
/// </summary>
public sealed class MagicWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ManaCost { get; init; }
    public int UseTimeTicks { get; init; } = 30;
    public int ProjectileId { get; init; }
    public Color Color { get; init; } = new(0.5f, 0.7f, 1.0f);

    public int Pierce { get; init; } = 1;
    /// <summary>Vanilla Item.shootSpeed in pixels per projectile update.</summary>
    public float ShootSpeedPxPerTick { get; init; }
    public int ExtraUpdates { get; init; }
    public float SpeedWorldPerSec => MagicWeaponCatalog.PxPerTickToWorld(this);

    public string SpriteName { get; init; } = "";
    public int SpriteFrames { get; init; } = 1;
    public int SpriteColumns { get; init; } = 1;
    public int SpriteRows { get; init; } = 1;
    public float SpritePixelWorldSize { get; init; } = 0.03125f;
    public float SpriteFps { get; init; } = 8f;

    public float LifeSeconds { get; init; } = 5f;
    public float CollisionRadius { get; init; } = 0.55f;
    public float InitialScale { get; init; } = 1f;
    public float DamageMultiplier { get; init; } = 1f;
    public int ProjectileCount { get; init; } = 1;
    public float SpreadRadians { get; init; }

    public float GravityPxPerTick2 { get; init; }
    public float GravityDelayTicks { get; init; }
    public float AirDragPerTick { get; init; } = 1f;
    public bool DieOnTerrain { get; init; } = true;
    public bool BounceOnTerrain { get; init; }
    public int MaxTerrainBounces { get; init; } = -1;
    public float TerrainBounceDamping { get; init; } = 0.75f;
    public bool TerrainBounceConsumesPierce { get; init; }

    public string HitBuffId { get; init; } = "";
    public float HitBuffSeconds { get; init; }
    public float HitBuffSecondsMax { get; init; }
    public float HitBuffChance { get; init; } = 1f;

    public bool ExplodeOnDeath { get; init; }
    public float ExplosionRadius { get; init; }
    public float ExplosionDamageScale { get; init; }
    public Color ExplosionColor { get; init; } = new(1f, 0.55f, 0.2f);
    public string ExplosionBuffId { get; init; } = "";
    public float ExplosionBuffSeconds { get; init; }
    public float ExplosionBuffSecondsMax { get; init; }

    public bool UsesLocalImmunity { get; init; }
    public float LocalHitCooldownSeconds { get; init; }
    public bool UsesStaticImmunity { get; init; }
    public float StaticHitCooldownSeconds { get; init; }
    public float ArmorPenetration { get; init; }

    public float HomingRange { get; init; }
    public float HomingSpeed { get; init; }
    public float HomingTurn { get; init; } = 0.08f;

    public float AccelerationStartTicks { get; init; }
    public float AccelerationEndTicks { get; init; }
    public float AccelerationPerTick { get; init; } = 1f;
    public float DecelerationStartTicks { get; init; }
    public float DecelerationPerTick { get; init; } = 1f;
    public float KillSpeedWorld { get; init; }
    public float SpinRadiansPerTick { get; init; }
    public float ShrinkAfterTicks { get; init; }
    public float ShrinkPerTick { get; init; }

    public float SwirlAmplitude { get; init; }
    public float SwirlPeriodTicks { get; init; } = 20f;
    public float SwirlPhaseStep { get; init; } = Mathf.Pi;

    public float RandomSpawnOffsetMinPx { get; init; }
    public float RandomSpawnOffsetMaxPx { get; init; }

    public float CurveAccelerationMinPx { get; init; }
    public float CurveAccelerationMaxPx { get; init; }
    public float CurveGrowthPerTick { get; init; } = 1.05f;
    public float CurveSpeedCapWorld { get; init; }

    /// <summary>Stationary/special magic hazard spawned instead of a plain projectile.</summary>
    public MagicHazardKind HazardKind { get; init; }
    public float Knockback { get; init; } = 4.5f;
}

public static class MagicWeaponCatalog
{
    /// <summary>16 vanilla pixels = 1 tile = 0.5 world units.</summary>
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const float StandardGravityWorldPerSecSquared = 9.8f;

    private static readonly Dictionary<string, MagicWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, MagicWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, MagicWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out MagicWeaponDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool Exists(string? itemId) => !string.IsNullOrEmpty(itemId) && Definitions.ContainsKey(itemId!);

    public static bool TryGetUseTimeSeconds(string? itemId, out float seconds)
    {
        if (TryGet(itemId, out var def))
        {
            seconds = def.UseTimeTicks / TicksPerSecond;
            return true;
        }
        seconds = 0f;
        return false;
    }

    public static float PxToWorld(float pixels) => pixels * WorldUnitsPerPixel;

    /// <summary>Per-update pixel velocity to world units per second (extraUpdates runs multiple updates per tick).</summary>
    public static float PxPerTickToWorld(MagicWeaponDefinition def) =>
        def.ShootSpeedPxPerTick * (def.ExtraUpdates + 1) * WorldUnitsPerPixel * TicksPerSecond;

    /// <summary>
    /// Converts vanilla px/update^2 gravity to <see cref="MagicProjectile.GravityScale"/>
    /// (9.8 m/s^2 base), accounting for extraUpdates executing multiple updates per 60 Hz tick.
    /// </summary>
    public static float GravityScaleFor(MagicWeaponDefinition def)
    {
        if (def.GravityPxPerTick2 <= 0f) return 0f;
        float updates = def.ExtraUpdates + 1;
        float worldPerSecSquared = def.GravityPxPerTick2 * updates * updates *
            WorldUnitsPerPixel * TicksPerSecond * TicksPerSecond;
        return worldPerSecSquared / StandardGravityWorldPerSecSquared;
    }

    private static Dictionary<string, MagicWeaponDefinition> Build()
    {
        var list = new List<MagicWeaponDefinition>
        {
            // Item 127 Space Gun: mana 6, shoot 20 (GreenLaser), shootSpeed 10, useTime 17,
            // Projectile 20: penetrate 3, timeLeft 600, extraUpdates 2, gravity none.
            new()
            {
                ItemId = "SpaceGun", Knockback = 0.75f, ManaCost = 6, UseTimeTicks = 17, ProjectileId = 20,
                Color = new Color(0.35f, 0.9f, 1.0f), Pierce = 3, ShootSpeedPxPerTick = 10f,
                ExtraUpdates = 2, LifeSeconds = 600f / (3f * 60f), CollisionRadius = 0.55f,
                SpriteName = "Projectile_20", SpritePixelWorldSize = 0.032f, SpriteFps = 30f,
                DieOnTerrain = true,
            },

            // Item 272 Demon Scythe: mana 14, shoot 45, shootSpeed 0.2, useTime 20.
            // Projectile 45 aiStyle 18: spins 0.8 rad/tick, accelerates x1.06 per tick after 30
            // ticks up to tick 100, penetrate 5, tileCollide.
            new()
            {
                ItemId = "DemonScythe", Knockback = 5f, ManaCost = 14, UseTimeTicks = 20, ProjectileId = 45,
                Color = new Color(0.68f, 0.28f, 0.92f), Pierce = 5, ShootSpeedPxPerTick = 0.2f,
                LifeSeconds = 60f, CollisionRadius = 0.85f,
                AccelerationStartTicks = 30f, AccelerationEndTicks = 100f, AccelerationPerTick = 1.06f,
                SpinRadiansPerTick = 0.8f, DieOnTerrain = true,
                SpriteName = "Projectile_45", SpritePixelWorldSize = 0.028f, SpriteFps = 8f,
            },

            // Item 517 Magic Dagger: mana 6, shoot 93, shootSpeed 12, useTime 8.
            // Projectile 93: penetrate 3, usesLocalNPCImmunity cooldown 20 ticks.
            new()
            {
                ItemId = "MagicDagger", Knockback = 3.75f, ManaCost = 6, UseTimeTicks = 8, ProjectileId = 93,
                Color = new Color(0.78f, 0.45f, 1.0f), Pierce = 3, ShootSpeedPxPerTick = 12f,
                LifeSeconds = 60f, CollisionRadius = 0.4f,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 20f / 60f,
                SpriteName = "Projectile_93", SpritePixelWorldSize = 0.035f, SpriteFps = 8f,
                DieOnTerrain = true,
            },

            // Item 518 Crystal Storm: mana 5, shoot 94, shootSpeed 16, useTime 7.
            // Projectile 94 aiStyle 24: timeLeft 600, drag 0.985/tick, shrinks 0.05/tick after
            // 130 ticks from scale 1.2 to 0.2 and dies, penetrate 1.
            new()
            {
                ItemId = "CrystalStorm", Knockback = 5f, ManaCost = 5, UseTimeTicks = 7, ProjectileId = 94,
                Color = new Color(0.86f, 0.4f, 1.0f), Pierce = 1, ShootSpeedPxPerTick = 16f,
                LifeSeconds = 10f, CollisionRadius = 0.35f, InitialScale = 1.2f,
                AirDragPerTick = 0.985f, ShrinkAfterTicks = 130f, ShrinkPerTick = 0.05f,
                SpreadRadians = 0.10f,
                SpriteName = "Projectile_94", SpritePixelWorldSize = 0.035f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 519 Cursed Flames: mana 9, shoot 95, shootSpeed 10, useTime 15.
            // Projectile 95 aiStyle 8: gravity 0.2 after 20 ticks, bounces 5 times, penetrate 2,
            // applies Cursed Inferno (buff 39) for 420 ticks.
            new()
            {
                ItemId = "CursedFlames", Knockback = 6.5f, ManaCost = 9, UseTimeTicks = 15, ProjectileId = 95,
                Color = new Color(0.45f, 1.0f, 0.25f), Pierce = 2, ShootSpeedPxPerTick = 10f,
                LifeSeconds = 60f, CollisionRadius = 0.45f,
                GravityPxPerTick2 = 0.2f, GravityDelayTicks = 20f,
                BounceOnTerrain = true, MaxTerrainBounces = 5, TerrainBounceDamping = 1.0f,
                DieOnTerrain = true, HitBuffId = "CursedInferno", HitBuffSeconds = 7f,
                SpriteName = "Projectile_95", SpritePixelWorldSize = 0.04f, SpriteFps = 12f,
            },

            // Item 683 Unholy Trident: mana 19, shoot 114, shootSpeed 13, useTime 27.
            // Projectile 114 aiStyle 27: extraUpdates 2, timeLeft 180; after 20 updates speed
            // decays x0.98/update and dies below 1 px/tick.
            new()
            {
                ItemId = "UnholyTrident", Knockback = 6.66f, ManaCost = 19, UseTimeTicks = 27, ProjectileId = 114,
                Color = new Color(1.0f, 0.32f, 0.22f), Pierce = 1, ShootSpeedPxPerTick = 13f,
                ExtraUpdates = 2, LifeSeconds = 180f / (3f * 60f), CollisionRadius = 0.55f,
                DecelerationStartTicks = 20f / 3f,
                DecelerationPerTick = Mathf.Pow(0.98f, 3f),
                KillSpeedWorld = 1f * 3f * WorldUnitsPerPixel * TicksPerSecond,
                DieOnTerrain = true,
                SpriteName = "Projectile_114", SpritePixelWorldSize = 0.025f, SpriteFps = 8f,
            },

            // Item 726 Frost Staff: mana 12, shoot 359, shootSpeed 16, useTime 12.
            // Projectile 359: penetrate 2, applies Frostburn (buff 324) 420 ticks.
            new()
            {
                ItemId = "FrostStaff", Knockback = 5f, ManaCost = 12, UseTimeTicks = 12, ProjectileId = 359,
                Color = new Color(0.55f, 0.9f, 1.0f), Pierce = 2, ShootSpeedPxPerTick = 16f,
                LifeSeconds = 60f, CollisionRadius = 0.45f,
                HitBuffId = "Frostburn", HitBuffSeconds = 7f,
                SpriteName = "Projectile_359", SpritePixelWorldSize = 0.036f, SpriteFps = 10f,
                DieOnTerrain = true,
            },

            // Items 739-744, 3377 gem staves. PackGemStaffFeatures (Player.cs 41278) grants:
            // 121 Amethyst homing, 122 Topaz AoE explosion, 123 Sapphire swirl twins,
            // 124 Emerald fast-then-slow, 597 Amber bounce, 125 Ruby armor-pen spread,
            // 126 Diamond bigger hitbox.
            new()
            {
                ItemId = "AmethystStaff", Knockback = 3.25f, ManaCost = 7, UseTimeTicks = 37, ProjectileId = 121,
                Color = new Color(0.78f, 0.38f, 1.0f), ShootSpeedPxPerTick = 6f,
                LifeSeconds = 60f, CollisionRadius = 0.5f,
                HomingRange = 500f * WorldUnitsPerPixel, HomingSpeed = 8f * WorldUnitsPerPixel * 60f,
                HomingTurn = 0.18f,
                SpriteName = "Projectile_121", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },
            new()
            {
                ItemId = "TopazStaff", Knockback = 3.5f, ManaCost = 7, UseTimeTicks = 36, ProjectileId = 122,
                Color = new Color(1.0f, 0.74f, 0.2f), ShootSpeedPxPerTick = 6.5f,
                LifeSeconds = 60f, CollisionRadius = 0.5f,
                ExplodeOnDeath = true, ExplosionRadius = 160f * 0.5f * WorldUnitsPerPixel,
                ExplosionDamageScale = 0.35f, ExplosionColor = new Color(1.0f, 0.72f, 0.2f),
                SpriteName = "Projectile_122", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },
            new()
            {
                ItemId = "SapphireStaff", Knockback = 4f, ManaCost = 8, UseTimeTicks = 34, ProjectileId = 123,
                Color = new Color(0.28f, 0.58f, 1.0f), ShootSpeedPxPerTick = 7.5f,
                LifeSeconds = 60f, CollisionRadius = 0.45f, DamageMultiplier = 0.6f,
                ProjectileCount = 2, SwirlAmplitude = 6f * WorldUnitsPerPixel,
                SwirlPeriodTicks = 20f, SwirlPhaseStep = Mathf.Pi,
                SpriteName = "Projectile_123", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },
            new()
            {
                ItemId = "EmeraldStaff", Knockback = 4.25f, ManaCost = 8, UseTimeTicks = 32, ProjectileId = 124,
                Color = new Color(0.25f, 0.95f, 0.55f), Pierce = 2,
                ShootSpeedPxPerTick = 8f * 5f, // Player.Shoot multiplies FastThenSlow by 5.
                LifeSeconds = 10f, CollisionRadius = 0.85f,
                DecelerationStartTicks = 0f, DecelerationPerTick = 0.97f,
                KillSpeedWorld = 0.1f * WorldUnitsPerPixel * 60f,
                SpriteName = "Projectile_124", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },
            new()
            {
                ItemId = "AmberStaff", Knockback = 4.75f, ManaCost = 9, UseTimeTicks = 28, ProjectileId = 597,
                Color = new Color(1.0f, 0.62f, 0.15f), Pierce = 3, ShootSpeedPxPerTick = 9f * 1.25f,
                LifeSeconds = 60f, CollisionRadius = 0.5f, DamageMultiplier = 0.8f,
                BounceOnTerrain = true, MaxTerrainBounces = 2, TerrainBounceDamping = 0.8f,
                TerrainBounceConsumesPierce = true, DieOnTerrain = true,
                SpriteName = "Projectile_597", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
            },
            new()
            {
                ItemId = "RubyStaff", Knockback = 4.75f, ManaCost = 9, UseTimeTicks = 28, ProjectileId = 125,
                Color = new Color(1.0f, 0.25f, 0.28f), ShootSpeedPxPerTick = 9f,
                LifeSeconds = 60f, CollisionRadius = 0.5f, DamageMultiplier = 0.5f,
                ArmorPenetration = 4f, RandomSpawnOffsetMinPx = 12f, RandomSpawnOffsetMaxPx = 12f,
                SpriteName = "Projectile_125", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },
            new()
            {
                ItemId = "DiamondStaff", Knockback = 5.5f, ManaCost = 9, UseTimeTicks = 26, ProjectileId = 126,
                Color = new Color(0.84f, 0.95f, 1.0f), ShootSpeedPxPerTick = 9.5f,
                LifeSeconds = 60f, CollisionRadius = 30f * WorldUnitsPerPixel + 0.55f,
                SpriteName = "Projectile_126", SpritePixelWorldSize = 0.022f, SpriteFps = 10f,
                DieOnTerrain = true,
            },

            // Item 1264 Flower of Frost: mana 11, shoot 253, shootSpeed 9, useTime 12.
            // Projectile 253 aiStyle 8: gravity after 20 ticks, 8 bounces, Frostburn for 480 ticks.
            new()
            {
                ItemId = "FlowerofFrost", Knockback = 6.5f, ManaCost = 11, UseTimeTicks = 12, ProjectileId = 253,
                Color = new Color(0.6f, 0.9f, 1.0f), ShootSpeedPxPerTick = 9f,
                LifeSeconds = 60f, CollisionRadius = 0.45f,
                GravityPxPerTick2 = 0.2f, GravityDelayTicks = 20f,
                BounceOnTerrain = true, MaxTerrainBounces = 8, TerrainBounceDamping = 1.0f,
                DieOnTerrain = true, HitBuffId = "Frostburn", HitBuffSeconds = 8f,
                SpriteName = "Projectile_253", SpritePixelWorldSize = 0.04f, SpriteFps = 12f,
            },

            // Item 1308 Poison Staff: mana 22, shoot 265, shootSpeed 13.5, useTime 36.
            // Projectile 265: penetrate 3, local immunity 10 ticks, timeLeft 37, Poisoned 1800 ticks.
            new()
            {
                ItemId = "PoisonStaff", Knockback = 5.6f, ManaCost = 22, UseTimeTicks = 36, ProjectileId = 265,
                Color = new Color(0.45f, 0.92f, 0.25f), Pierce = 3, ShootSpeedPxPerTick = 13.5f,
                LifeSeconds = 37f / 60f, CollisionRadius = 0.45f,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 10f / 60f,
                HitBuffId = "Poisoned", HitBuffSeconds = 30f,
                SpriteName = "Projectile_265", SpritePixelWorldSize = 0.035f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 1336 Golden Shower: mana 7, shoot 280, shootSpeed 10, useTime 6.
            // Projectile 280 aiStyle 12: extraUpdates 2, penetrate 5, scale shrinks 0.002/update
            // (500 updates), gravity 0.075/update^2 after 3 updates, Ichor (buff 69) 600 ticks.
            new()
            {
                ItemId = "GoldenShower", Knockback = 4f, ManaCost = 7, UseTimeTicks = 6, ProjectileId = 280,
                Color = new Color(1.0f, 0.82f, 0.2f), Pierce = 5, ShootSpeedPxPerTick = 10f,
                ExtraUpdates = 2, LifeSeconds = 500f / (3f * 60f), CollisionRadius = 0.55f,
                GravityPxPerTick2 = 0.075f, GravityDelayTicks = 3f / 3f,
                HitBuffId = "Ichor", HitBuffSeconds = 10f,
                SpriteName = "Projectile_280", SpritePixelWorldSize = 0.038f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 1445 Inferno Fork: mana 18, shoot 295, shootSpeed 8, useTime 30.
            // Projectile 295 aiStyle 50: OnFire3 (buff 323) for 8-16s; Kill spawns the
            // lingering InfernoForkField Projectile 296 (150x150 px, 75% damage, 136
            // ticks, Dust174 ring, repeat hits respecting i-frames).
            new()
            {
                ItemId = "InfernoFork", Knockback = 5f, ManaCost = 18, UseTimeTicks = 30, ProjectileId = 295,
                Color = new Color(1.0f, 0.38f, 0.1f), Pierce = 1, ShootSpeedPxPerTick = 8f,
                LifeSeconds = 60f, CollisionRadius = 0.5f,
                HitBuffId = "OnFire3", HitBuffSeconds = 8f, HitBuffSecondsMax = 16f,
                ExplodeOnDeath = true, ExplosionRadius = 150f * 0.5f * WorldUnitsPerPixel,
                ExplosionDamageScale = 0.75f, ExplosionColor = new Color(1.0f, 0.34f, 0.08f),
                ExplosionBuffId = "OnFire3", ExplosionBuffSeconds = 8f, ExplosionBuffSecondsMax = 16f,
                DieOnTerrain = true,
            },

            // Item 1446 Spectre Staff: mana 15, shoot 297, shootSpeed 6, useTime 24.
            // Projectile 297 aiStyle 51: extraUpdates 1, penetrate 3, static immunity 10,
            // homing (400 px, 6 px/tick, 20/21 velocity blend).
            new()
            {
                ItemId = "SpectreStaff", Knockback = 6f, ManaCost = 15, UseTimeTicks = 24, ProjectileId = 297,
                Color = new Color(0.55f, 0.85f, 1.0f), Pierce = 3, ShootSpeedPxPerTick = 6f,
                ExtraUpdates = 1, LifeSeconds = 60f, CollisionRadius = 0.55f,
                HomingRange = 400f * WorldUnitsPerPixel,
                HomingSpeed = 6f * 2f * WorldUnitsPerPixel * 60f,
                HomingTurn = 0.22f,
                UsesStaticImmunity = true, StaticHitCooldownSeconds = 10f / 60f,
                DieOnTerrain = true,
            },

            // Item 2188 Venom Staff: mana 25, shoot 355, shootSpeed 14, useTime 30.
            // Projectile 355: penetrate 5, local immunity 10 ticks, timeLeft 58, Venom 1800 ticks.
            new()
            {
                ItemId = "VenomStaff", Knockback = 7f, ManaCost = 25, UseTimeTicks = 30, ProjectileId = 355,
                Color = new Color(0.66f, 0.36f, 0.96f), Pierce = 5, ShootSpeedPxPerTick = 14f,
                LifeSeconds = 58f / 60f, CollisionRadius = 0.45f,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 10f / 60f,
                HitBuffId = "Venom", HitBuffSeconds = 30f,
                SpriteName = "Projectile_355", SpritePixelWorldSize = 0.035f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 1244 Nimbus Rod: mana 30, shoot 237, shootSpeed 16, useTime 22.
            // Projectile 237 RainCloudMoving travels to the aim point and Kill spawns
            // Projectile 238 stationary rain cloud (18000 ticks, max 2 per owner) which
            // drops Projectile 239 raindrops every 9 ticks at random x +-14 px, y speed 5 px/tick.
            new()
            {
                ItemId = "NimbusRod", Knockback = 0f, ManaCost = 30, UseTimeTicks = 22, ProjectileId = 237,
                Color = new Color(0.35f, 0.75f, 1.0f), ShootSpeedPxPerTick = 16f,
                LifeSeconds = 300f, HazardKind = MagicHazardKind.NimbusCloud,
                SpriteName = "Projectile_238", SpriteFrames = 6, SpriteColumns = 1, SpriteRows = 6,
                SpritePixelWorldSize = 0.03f, SpriteFps = 8f,
            },

            // Item 1266 Magnet Sphere: mana 14, shoot 254, shootSpeed 1.2, useTime 20.
            // Projectile 254 aiStyle 47: slow bouncing orb (timeLeft 900 = 15s, max 1 per owner;
            // older orb timeLeft becomes 30 ticks), every 9 ticks fires Projectile 255 bolt at
            // a random enemy within 300 px (9.375 units) for the same damage.
            new()
            {
                ItemId = "MagnetSphere", Knockback = 6f, ManaCost = 14, UseTimeTicks = 20, ProjectileId = 254,
                Color = new Color(0.72f, 0.55f, 1.0f), ShootSpeedPxPerTick = 1.2f,
                LifeSeconds = 15f, HazardKind = MagicHazardKind.MagnetSphere,
                SpriteName = "Projectile_254", SpriteFrames = 5, SpriteColumns = 1, SpriteRows = 5,
                SpritePixelWorldSize = 0.027f, SpriteFps = 10f,
            },

            // Item 3014 Clinger Staff: mana 40, shoot 482, shootSpeed 15, useTime 24.
            // Projectile 482 aiStyle 87: stationary 16x200 px flame wall (18000 ticks, one per
            // owner, newer replaces older), usesIDStaticNPCImmunity idStaticNPCHitCooldown 10.
            new()
            {
                ItemId = "ClingerStaff", Knockback = 8f, ManaCost = 40, UseTimeTicks = 24, ProjectileId = 482,
                Color = new Color(1.0f, 0.45f, 0.12f), LifeSeconds = 300f,
                HazardKind = MagicHazardKind.ClingerWall,
                SpriteName = "", SpritePixelWorldSize = 0.03f, SpriteFps = 8f,
            },

            // Item 788 Nettle Burst: mana 12, useTime/Animation 25, shoot 150, shootSpeed 32,
            // damage 35, knockBack 1, autoReuse. Projectile chain 150-152 aiStyle 4 is
            // handled by ChainMagicProjectile (alternating 150/151, final 152, 4-update
            // segment growth, 75/3 alpha phase rates, root +10 armor penetration).
            new()
            {
                ItemId = "NettleBurst", Knockback = 1f, ManaCost = 12, UseTimeTicks = 25, ProjectileId = 150,
                Color = new Color(0.45f, 0.9f, 0.3f), Pierce = int.MaxValue,
                ShootSpeedPxPerTick = 32f, LifeSeconds = 133f / 60f, CollisionRadius = 0.4375f,
                ArmorPenetration = 10f, DieOnTerrain = false,
                SpriteName = "Projectile_150", SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 12f,
            },

            // Item 3051 Crystal Vile Shard: mana 13, shoot 494, shootSpeed 32, useTime 33.
            // Projectile chain 494->493 aiStyle 4 is handled by ChainMagicProjectile
            // (3-update segment growth, 8-9 segments, final 493 1.25x damage/knockback,
            // root +10 armor penetration, 100/4 alpha phase rates).
            new()
            {
                ItemId = "CrystalVileShard", Knockback = 3f, ManaCost = 13, UseTimeTicks = 33, ProjectileId = 494,
                Color = new Color(0.78f, 0.45f, 1.0f), Pierce = int.MaxValue,
                ShootSpeedPxPerTick = 32f, LifeSeconds = 90f / 60f, CollisionRadius = 0.5f,
                ArmorPenetration = 10f, DieOnTerrain = false,
                SpriteName = "Projectile_494", SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 12f,
            },

            // Item 3053 Shadowflame Hex Doll: mana 6, shoot 496, shootSpeed 9, useTime 7.
            // Projectile 496 aiStyle 91: penetrate 3, random curving accel grows x1.05/tick,
            // speed capped at 16 px/tick, lifetime ~44 ticks, ShadowFlame 240-480 ticks.
            new()
            {
                ItemId = "ShadowFlameHexDoll", Knockback = 3.75f, ManaCost = 6, UseTimeTicks = 7, ProjectileId = 496,
                Color = new Color(0.62f, 0.22f, 0.95f), Pierce = 3, ShootSpeedPxPerTick = 9f,
                LifeSeconds = 44f / 60f, CollisionRadius = 0.65f,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 60f,
                HitBuffId = "ShadowFlame", HitBuffSeconds = 4f, HitBuffSecondsMax = 8f,
                CurveAccelerationMinPx = 0.015f, CurveAccelerationMaxPx = 0.12f,
                CurveGrowthPerTick = 1.05f,
                CurveSpeedCapWorld = 16f * WorldUnitsPerPixel * 60f,
                SpriteName = "Projectile_496", SpritePixelWorldSize = 0.027f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 3377 Amber Staff listed above with gem staves.

            // Item 3787 Sky Fracture: mana 17, shoot 660, shootSpeed 8.75, useTime 4.
            // Player.Shoot spawns Projectile 660 20-60 px around the player aiming at
            // the cursor with up to 50 terrain-LOS retries and a 25% firing-direction
            // blend; extraUpdates 1, timeLeft 600, penetrate 1. First update plays
            // Item9, emits 16 Dust180 puffs, sets scale 1.1 and picks a static 0..13 frame.
            new()
            {
                ItemId = "SkyFracture", Knockback = 6f, ManaCost = 17, UseTimeTicks = 4, ProjectileId = 660,
                Color = new Color(1.0f, 0.88f, 0.42f), Pierce = 1, ShootSpeedPxPerTick = 8.75f,
                ExtraUpdates = 1, LifeSeconds = 600f / (2f * 60f), CollisionRadius = 0.5f,
                RandomSpawnOffsetMinPx = 20f, RandomSpawnOffsetMaxPx = 60f,
                SpriteName = "Projectile_660", SpriteFrames = 14, SpriteColumns = 14, SpriteRows = 1,
                SpritePixelWorldSize = 0.03125f, SpriteFps = 12f,
                DieOnTerrain = true,
            },

            // Item 494 Magical Harp: mana 5, shoot 76/77/78, shootSpeed 4.5, useTime 12.
            // Projectile aiStyle 21: timeLeft 180, penetrate 5, local immunity 30 ticks,
            // cursor-distance scaled initial speed/linear decel/pitch and unlimited tile bounce.
            new()
            {
                ItemId = "MagicalHarp", Knockback = 1.5f, ManaCost = 5, UseTimeTicks = 12, ProjectileId = 76,
                Color = new Color(1.0f, 0.45f, 0.9f), Pierce = 5, ShootSpeedPxPerTick = 4.5f,
                LifeSeconds = 3f, CollisionRadius = 0.5f,
                BounceOnTerrain = true, MaxTerrainBounces = -1, TerrainBounceDamping = 1f,
                DieOnTerrain = true,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 30f / 60f,
                SpriteName = "Projectile_76", SpritePixelWorldSize = 0.04f, SpriteFps = 10f,
            },

            // Item 1444 Shadowbeam Staff: mana 7, shoot 294, shootSpeed 6, useTime 15.
            // Projectile 294 aiStyle 48: extraUpdates 100, timeLeft 300, penetrate -1,
            // 56.25-unit ricocheting hitscan beam; applied to enemies along the path once.
            new()
            {
                ItemId = "ShadowbeamStaff", Knockback = 6f, ManaCost = 7, UseTimeTicks = 15, ProjectileId = 294,
                Color = new Color(0.72f, 0.35f, 1.0f), Pierce = int.MaxValue,
                ShootSpeedPxPerTick = 6f, ExtraUpdates = 100,
                LifeSeconds = 0.2f, HazardKind = MagicHazardKind.ShadowbeamBeam,
                DieOnTerrain = false,
            },

            // Item 3006 Soul Drain: mana 10, shoot 476, shootSpeed 10, useTime 12.
            // Projectile 476 aiStyle 185: 200x200px field at the farthest reachable aim
            // point, timeLeft 3, applies SoulDrain debuff (30 ticks) and fuels regen stacks.
            new()
            {
                ItemId = "SoulDrain", Knockback = 2.5f, ManaCost = 10, UseTimeTicks = 12, ProjectileId = 476,
                Color = new Color(0.68f, 0.32f, 1.0f), Pierce = int.MaxValue,
                ShootSpeedPxPerTick = 10f, LifeSeconds = 3f / 60f, CollisionRadius = 100f * WorldUnitsPerPixel,
                HitBuffId = "SoulDrain", HitBuffSeconds = 0.5f, DieOnTerrain = false,
                InitialScale = 5f, SpritePixelWorldSize = 0.04f, SpriteFps = 8f,
            },

            // Item 1296 Staff of Earth: mana 18, shoot 261, shootSpeed 12, useTime 24,
            // Projectile 261 aiStyle 14: extraUpdates 1, 26x26 collision core, penetrate 6,
            // bounces at -0.5x, gravity 0.2 px/update after 15 updates, 0.97 ground friction.
            new()
            {
                ItemId = "StaffofEarth", Knockback = 7.5f, ManaCost = 18, UseTimeTicks = 24,
                ProjectileId = 261, Color = new Color(0.75f, 0.55f, 0.30f), Pierce = 6,
                ShootSpeedPxPerTick = 12f, ExtraUpdates = 1,
                LifeSeconds = 3600f / (2f * 60f), CollisionRadius = 13f * WorldUnitsPerPixel,
                DieOnTerrain = false,
                SpriteName = "Projectile_261", SpriteFrames = 1, SpriteColumns = 1, SpriteRows = 1,
                SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 8f,
            },

            // Item 1313 Book of Skulls: mana 18, shoot 837, shootSpeed 4.5, useTime 32.
            // Projectile 837 aiStyle 1: timeLeft 480, penetrate 3, 300px acquire / 1000px
            // homing, gravity after 15 updates, 33-tick solid-tile time drain.
            new()
            {
                ItemId = "BookofSkulls", Knockback = 3.5f, ManaCost = 18, UseTimeTicks = 32,
                ProjectileId = 837, Color = new Color(0.78f, 0.68f, 1.0f), Pierce = 3,
                ShootSpeedPxPerTick = 4.5f, LifeSeconds = 480f / 60f,
                CollisionRadius = 5f * WorldUnitsPerPixel, DieOnTerrain = false,
                SpriteName = "Projectile_837", SpriteFrames = 3, SpriteColumns = 1, SpriteRows = 3,
                SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 20f,
            },

            // Item 1260 Rainbow Gun: mana 20, useTime/useAnimation 40, shoot 250,
            // shootSpeed 16, damage 45, knockBack 2.5, UseSound Item67. Projectile 250
            // (aiStyle 46) is the controller that spawns Projectile 251 trail segments;
            // handled by Player.BiomeChestWeapons + RainbowGunProjectile.
            new()
            {
                ItemId = "RainbowGun", Knockback = 2.5f, ManaCost = 20, UseTimeTicks = 40,
                ProjectileId = 250, Color = new Color(1f, 1f, 1f), Pierce = -1,
                ShootSpeedPxPerTick = 16f, ExtraUpdates = 0, LifeSeconds = 2400f / 60f,
                CollisionRadius = 0.55f, DieOnTerrain = false,
                HazardKind = MagicHazardKind.RainbowGun,
                SpriteName = "Projectile_251", SpriteFrames = 1,
                SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 8f,
            },

            // Item 3105 Toxic Flask: mana 30, shoot 510, shootSpeed 14, useTime 45.
            // Projectile 510 aiStyle 2: gravity 0.4 px/tick^2 and drag 0.97 after 20 ticks;
            // on Kill shatters into 20-30 gas clouds (Projectiles 511-513, aiStyle 92).
            new()
            {
                ItemId = "ToxicFlask", Knockback = 4f, ManaCost = 30, UseTimeTicks = 45, ProjectileId = 510,
                Color = new Color(0.55f, 0.95f, 0.3f), Pierce = 1, ShootSpeedPxPerTick = 14f,
                LifeSeconds = 60f, CollisionRadius = 0.5f,
                GravityPxPerTick2 = 0.4f, GravityDelayTicks = 20f, AirDragPerTick = 0.97f,
                SpriteName = "Projectile_510", SpritePixelWorldSize = 0.04f, SpriteFps = 8f,
                DieOnTerrain = true,
            },
            // Item 4270 Sharp Tears: mana 20, useStyle 4, useAnimation 33, useTime 11,
            // shoot 756, shootSpeed 32, damage 40, knockBack 1, autoReuse. Projectile 756
            // aiStyle 157 is a stationary 35-tick 200*scale x 22*scale blade line with
            // penetrate 4 and 25-tick local immunity; see SharpTearsProjectile.
            new()
            {
                ItemId = "SharpTears", Knockback = 1f, ManaCost = 20, UseTimeTicks = 11,
                ProjectileId = 756, Color = new Color(0.86f, 0.20f, 0.20f), Pierce = 4,
                ShootSpeedPxPerTick = 32f, LifeSeconds = 35f / 60f, CollisionRadius = 0.55f,
                UsesLocalImmunity = true, LocalHitCooldownSeconds = 25f / 60f,
                SpriteName = "Projectile_756", SpriteFrames = 6, SpriteColumns = 1,
                SpriteRows = 6, SpritePixelWorldSize = WorldUnitsPerPixel, SpriteFps = 12f,
                DieOnTerrain = false,
            },
        };

        var result = new Dictionary<string, MagicWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
