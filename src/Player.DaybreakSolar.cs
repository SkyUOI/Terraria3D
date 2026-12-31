using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Solar Eruption (Item 3473 / Projectile 611 + 612) and Daybreak
/// (Item 3543 / Projectile 636 + 953). Daybreak spears stick for 5s and deal 100 DPS
/// each (max 8 per target); their expiry/death/eviction spawns Projectile 953 solar
/// explosions. Solar Eruption sweeps a 30-tick solar chain with 6-tick local immunity,
/// applies Daybreak 5s and spawns Projectile 612 explosions on hit.
/// </summary>
public partial class Player
{
    public int DaybreakSpearsThrownForTest { get; private set; }
    public int SolarEruptionsCastForTest { get; private set; }
    public int DaybreakExplosionsSpawnedForTest { get; private set; }
    public int SolarExplosionsSpawnedForTest { get; private set; }
    public float SolarExplosionScaleOverrideForTest { get; set; } = -1f;
    public float DaybreakExplosionScaleOverrideForTest { get; set; } = -1f;

    public void ResetSolarDaybreakForTest()
    {
        DaybreakSpearsThrownForTest = 0;
        SolarEruptionsCastForTest = 0;
        DaybreakExplosionsSpawnedForTest = 0;
        SolarExplosionsSpawnedForTest = 0;
        SolarExplosionScaleOverrideForTest = -1f;
        DaybreakExplosionScaleOverrideForTest = -1f;
    }

    private bool TryUseDaybreak(int baseDamage, int weaponCritBonus)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null || _main == null || _camera3D == null)
            return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = Mathf.Max(_useCooldown, 16f / 60f * useSpeedMult);
        _swingDuration = 16f / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        const float pxWorld = 0.5f / 16f;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 5f);
        int damage = ComputeMeleeDamage(baseDamage);
        int crit = MeleeCritChance + SelectedItemCriticalBonus + weaponCritBonus;
        var spear = new MagicProjectile
        {
            Name = "DaybreakSpear",
            Position = origin,
            Velocity = forward * (10f * pxWorld * 60f),
            Damage = damage,
            CritChance = crit,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_636",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = 0.02f,
            SpriteFps = 8f,
            LifeSeconds = 30f,
            CollisionRadius = 0.4f,
            Knockback = knockback,
            BoltColor = new Color(1f, 0.78f, 0.25f),
            PierceRemaining = 9999,
            GravityScale = 0.15f * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = 45f / 60f,
            AirDragPerTick = 0.995f,
            MaxFallSpeed = 32f * pxWorld * 60f,
            DieOnTerrain = true,
            AttachOnHit = true,
            AttachDurationSeconds = 5f,
            AttachDamagePerSecond = 100f,
            AttachMaxPerTarget = 8,
            AttachDebuffId = "Daybreak",
            AttachDebuffSeconds = 5f,
            SourceItemId = "DayBreak",
            SkipLegacySpecDefaults = true,
        };
        _main.AddChild(spear);
        spear.GlobalPosition = origin;
        DaybreakSpearsThrownForTest++;
        return true;
    }

    private bool TryUseSolarEruption(int baseDamage, int weaponCritBonus)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null || _main == null || _camera3D == null)
            return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = Mathf.Max(_useCooldown, 20f / 60f * useSpeedMult);
        _swingDuration = 20f / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        var sweep = new SolarEruptionProjectile
        {
            Name = "SolarEruption",
            OwnerPlayer = this,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = MeleeCritChance + SelectedItemCriticalBonus + weaponCritBonus,
            Knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 2f),
            AimDirection = forward,
        };
        _main.AddChild(sweep);
        sweep.GlobalPosition = GlobalPosition + Vector3.Up * 0.9f;
        SolarEruptionsCastForTest++;
        return true;
    }

    internal MagicProjectile? SpawnDaybreakExplosion(Vector3 position, int damage,
        float knockback, int armorPenetration)
    {
        if (_main == null || _main.Network?.IsClient == true) return null;
        float scale = DaybreakExplosionScaleOverrideForTest >= 0f
            ? DaybreakExplosionScaleOverrideForTest
            : 0.85f + GD.Randf() * 1.15f;
        var blast = CreateSolarExplosion("DaybreakExplosion", "Projectile_953",
            position, damage, knockback, armorPenetration, scale, MeleeCritChance);
        if (blast != null)
            DaybreakExplosionsSpawnedForTest++;
        return blast;
    }

    internal MagicProjectile? SpawnSolarEruptionExplosion(Vector3 position, int damage)
    {
        if (_main == null || _main.Network?.IsClient == true) return null;
        float scale = SolarExplosionScaleOverrideForTest >= 0f
            ? SolarExplosionScaleOverrideForTest
            : 0.85f + GD.Randf() * 1.15f;
        var blast = CreateSolarExplosion("SolarEruptionExplosion", "Projectile_612",
            position, damage, 10f, 0, scale, 0);
        if (blast != null)
            SolarExplosionsSpawnedForTest++;
        return blast;
    }

    private MagicProjectile? CreateSolarExplosion(string name, string spriteName,
        Vector3 position, int damage, float knockback, int armorPenetration,
        float scale, int critChance)
    {
        if (_main == null) return null;
        const float pxWorld = 0.5f / 16f;
        // Vanilla AI_117 Projectiles 612/953: 5-frame expanding blast, Damage() at
        // ai[0]==1 with width=height=52*scale px, KB10, Daybreak 300 ticks.
        var blast = new MagicProjectile
        {
            Name = name,
            Position = position,
            Velocity = Vector3.Zero,
            Damage = 0,
            CritChance = critChance,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Melee,
            SpriteName = spriteName,
            SpriteFrames = 5,
            SpriteColumns = 1,
            SpriteRows = 5,
            SpritePixelWorldSize = pxWorld,
            SpriteFps = 20f,
            InitialScale = scale,
            LifeSeconds = 15f / 60f,
            CollisionRadius = 0.1f,
            IgnoreEntityHits = true,
            BoltColor = new Color(1f, 0.72f, 0.24f),
            ExplosionRadius = 26f * scale * pxWorld,
            ExplosionDamage = damage,
            ExplosionKnockback = knockback,
            ExplosionColor = new Color(1f, 0.68f, 0.22f),
            ExplosionBuffId = "Daybreak",
            ExplosionBuffSeconds = 5f,
            ArmorPenetration = armorPenetration,
            SourceItemId = name,
            SkipLegacySpecDefaults = true,
        };
        _main.AddChild(blast);
        blast.GlobalPosition = position;
        blast.TriggerExplosionNow();
        return blast;
    }
}
