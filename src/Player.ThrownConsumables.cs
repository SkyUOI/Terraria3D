using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 thrown Weapon-category consumables:
/// - Shuriken (42 / Projectile 3, aiStyle 2): damage 10, shootSpeed 9, useTime 15,
///   penetrate 4, timeLeft 3600; spin then gravity +0.4 px/tick^2 and 0.97 drag after 20 ticks.
/// - Throwing Knife (279 / Projectile 48, aiStyle 2): damage 12, KB 2, speed 10,
///   useTime 15, penetrate 2; faces velocity for 20 ticks then gravity/drag.
/// - Spiky Ball (161 / Projectile 24, aiStyle 14): damage 16, KB 1, speed 5,
///   useTime 15 autoReuse, penetrate 7, timeLeft 4800; gravity +0.2 after 5 ticks,
///   bounces off terrain at 0.5 damping with 0.97 ground drag.
/// - Grenade (168 / Projectile 30), Sticky Grenade (2586 / Projectile 397),
///   Bouncy Grenade (3116 / Projectile 517), aiStyle 16 bombs: fuse 180 ticks (3 s),
///   gravity +0.2 after 10 ticks, 0.4 terrain bounce (sticky halts on contact),
///   128x128 px explosion (2.0 world radius) at fuse end, Item_14 + dust 31 x20.
/// </summary>
public partial class Player
{
    private const float ThrownPxWorld = 0.5f / 16f;
    private const float ThrownPxPerTickToWorldPerSec = ThrownPxWorld * 60f;
    private const float ThrownMaxFallPx = 16f;

    public int ThrownConsumableShotsForTest { get; private set; }

    public void ResetThrownConsumablesForTest()
    {
        ThrownConsumableShotsForTest = 0;
    }

    private sealed class ThrownConsumableSpec
    {
        public string SpriteName = "";
        public int SpriteFrames = 1;
        public float PixelWorld = ThrownPxWorld;
        public float SpeedPxPerTick = 5f;
        public float UseTimeTicks = 15f;
        public int Pierce = 1;
        public float LifeSeconds = 60f;
        public float GravityPxPerTickSquared;
        public float GravityDelayTicks;
        public float AirDragPerTick = 1f;
        public float MaxFallSpeedPx = ThrownMaxFallPx;
        public bool DieOnTerrain = true;
        public bool BounceOnTerrain;
        public float TerrainBounceDamping = 0.4f;
        public float TerrainBounceMinSpeedPx = 1f;
        public bool StickOnTerrain;
        public float GroundFrictionPerTick = 1f;
        public bool Explosive;
        public float ExplosionRadius;
        public bool IgnoreEntityHits;
        public float CollisionRadius = 0.4f;
        public int FinishDustId = -1;
        public int FinishDustCount;
        public string FinishSoundName = "";
        public Color Color = new(0.92f, 0.88f, 0.78f);
    }

    private static readonly Dictionary<string, ThrownConsumableSpec> ThrownConsumables = new()
    {
        ["Shuriken"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_3",
            SpeedPxPerTick = 9f,
            UseTimeTicks = 15f,
            Pierce = 4,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.38f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.82f, 0.86f, 0.92f),
        },
        ["ThrowingKnife"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_48",
            SpeedPxPerTick = 10f,
            UseTimeTicks = 15f,
            Pierce = 2,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.36f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.86f, 0.88f, 0.92f),
        },
        ["SpikyBall"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_24",
            SpeedPxPerTick = 5f,
            UseTimeTicks = 15f,
            Pierce = 7,
            LifeSeconds = 80f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 5f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.5f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            CollisionRadius = 0.4f,
            Color = new Color(0.86f, 0.78f, 0.6f),
        },
        ["Grenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_30",
            SpeedPxPerTick = 5.5f,
            UseTimeTicks = 45f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.4f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
        ["StickyGrenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_397",
            SpeedPxPerTick = 5.5f,
            UseTimeTicks = 45f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            StickOnTerrain = true,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
        ["BouncyGrenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_517",
            SpeedPxPerTick = 6.5f,
            UseTimeTicks = 40f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.4f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
    };

    private bool TryUseThrownConsumableWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!ThrownConsumables.TryGetValue(itemId, out var spec)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = Mathf.Max(_useCooldown, spec.UseTimeTicks / 60f * useSpeedMult);
        _swingDuration = spec.UseTimeTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        int damage = ComputeRangedDamage(baseDamage);
        int crit = RangedCritChance + SelectedItemCriticalBonus + weaponCritBonus;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 0f);
        _ = CreateThrownConsumableProjectile(itemId, spec, origin, forward, damage, crit, knockback);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        ThrownConsumableShotsForTest++;
        PlayItemUseOrSound(itemId, "Item_1", -4f, 0.06f);
        return true;
    }

    private MagicProjectile CreateThrownConsumableProjectile(string itemId,
        ThrownConsumableSpec spec, Vector3 origin, Vector3 direction, int damage,
        int critChance, float knockback)
    {
        const float pxWorld = ThrownPxWorld;
        var projectile = new MagicProjectile
        {
            Name = itemId + "Projectile",
            Position = origin,
            Velocity = direction.Normalized() * (spec.SpeedPxPerTick * ThrownPxPerTickToWorldPerSec),
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            SpriteName = spec.SpriteName,
            SpriteFrames = spec.SpriteFrames,
            SpriteColumns = 1,
            SpriteRows = spec.SpriteFrames,
            SpritePixelWorldSize = spec.PixelWorld,
            SpriteFps = 8f,
            LifeSeconds = spec.LifeSeconds,
            CollisionRadius = spec.CollisionRadius,
            Knockback = knockback,
            BoltColor = spec.Color,
            PierceRemaining = spec.Pierce,
            GravityScale = spec.GravityPxPerTickSquared * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = spec.GravityDelayTicks / 60f,
            AirDragPerTick = spec.AirDragPerTick,
            MaxFallSpeed = spec.MaxFallSpeedPx * pxWorld * 60f,
            DieOnTerrain = spec.DieOnTerrain,
            BounceOnTerrain = spec.BounceOnTerrain,
            MaxTerrainBounces = spec.BounceOnTerrain ? -1 : 1,
            TerrainBounceDamping = spec.TerrainBounceDamping,
            TerrainBounceMinSpeedPx = spec.TerrainBounceMinSpeedPx,
            StickOnTerrain = spec.StickOnTerrain,
            TerrainGroundFrictionPerTick = spec.GroundFrictionPerTick,
            IgnoreEntityHits = spec.IgnoreEntityHits,
            ExplodeOnDeath = spec.Explosive,
            ExplosionRadius = spec.ExplosionRadius,
            ExplosionDamage = spec.Explosive ? damage : 0,
            ExplosionKnockback = knockback,
            ExplosionColor = new Color(1f, 0.62f, 0.28f),
            FinishDustId = spec.FinishDustId,
            FinishDustCount = spec.FinishDustCount,
            FinishSoundName = spec.FinishSoundName,
            SourceItemId = itemId,
            SkipLegacySpecDefaults = true,
        };
        _main!.AddChild(projectile);
        projectile.GlobalPosition = origin;
        return projectile;
    }

    /// <summary>Deterministic test/showcase hook: spawn a configured thrown consumable projectile.</summary>
    public MagicProjectile? ThrowThrownConsumableForTest(string itemId, Vector3 origin,
        Vector3 direction, int baseDamage, int critChance)
    {
        if (_main == null || !ThrownConsumables.TryGetValue(itemId, out var spec)) return null;
        Vector3 dir = direction.LengthSquared() > 0.0001f
            ? direction.Normalized() : Vector3.Forward;
        float knockback = ItemRegistry.Exists(itemId)
            ? ItemRegistry.Get(itemId).KnockBack ?? 0f : 0f;
        return CreateThrownConsumableProjectile(itemId, spec, origin, dir,
            ComputeRangedDamage(baseDamage), critChance, knockback);
    }
}
