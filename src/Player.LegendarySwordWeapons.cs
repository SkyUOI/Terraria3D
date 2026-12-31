using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 legendary shoot-melee swords:
/// - Starfury (65): useTime 40 / useAnimation 20, no autoReuse, melee swing plus
///   Projectile 9 falling star spawned 600 px above the player near the cursor X
///   with 0..200 px scatter toward the player; speed 25 px/tick scaled by melee
///   speed; damage = weapon damage * 1.5; knockback 0; penetrate 2.
/// - Terra Blade (757): useTime/useAnimation 18, autoReuse, noMelee,
///   shootsEveryUse: Projectile 984 aiStyle190 spin slash (ai1 = itemAnimationMax,
///   scale 1..1.6, penetrate 3, local immunity -1) plus Projectile 985 aiStyle191
///   Terra Beam (initial 5 * 12 = 60 px/tick ignoring melee speed, ai1 = 18,
///   ai2 = adjusted item scale, penetrate -1, local immunity -1).
/// - Meowmere (3063): useTime/useAnimation 14, autoReuse, melee swing plus
///   Projectile 502 bouncing cat dealing 1.25x weapon damage, 12 px/tick scaled by
///   melee speed, penetrate 5, local immunity 10, gravity after 20 ticks.
/// - Star Wrath (3065): useTime/useAnimation 16, autoReuse, melee swing plus three
///   Projectile 503 falling stars spawned 600/700/800 px above the player with
///   0..400 px horizontal scatter opposite the aim side, speed 8 px/tick scaled by
///   melee speed, damage 170, knockback 6.5, penetrate 2, local immunity 15,
///   extraUpdates 1.
/// 2D screen-horizontal scatter maps to the camera's horizontal right axis in 3D.
/// </summary>
public partial class Player
{
    public int StarfuryStarsSpawnedForTest { get; private set; }
    public int TerraBladeSlashesSpawnedForTest { get; private set; }
    public int TerraBladeBeamsSpawnedForTest { get; private set; }
    public int MeowmereProjectilesSpawnedForTest { get; private set; }
    public int StarWrathStarsSpawnedForTest { get; private set; }
    private int _legendarySwordSpinCounter;

    public void ResetLegendarySwordWeaponsForTest()
    {
        StarfuryStarsSpawnedForTest = 0;
        TerraBladeSlashesSpawnedForTest = 0;
        TerraBladeBeamsSpawnedForTest = 0;
        MeowmereProjectilesSpawnedForTest = 0;
        StarWrathStarsSpawnedForTest = 0;
        _legendarySwordSpinCounter = 0;
    }

    private const float LegendarySwordPxWorld = 0.5f / 16f;

    private Vector3 ResolveLegendaryAimPoint(bool surfaceSnap, out float targetY,
        float maxBlocks = 40f, float fallbackDistance = 14f)
    {
        if (_camera3D == null)
        {
            targetY = GlobalPosition.Y;
            return GlobalPosition;
        }
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 fallback = _camera3D.GlobalPosition + forward * fallbackDistance;
        targetY = fallback.Y;
        if (_main?.Terrain != null)
        {
            var hit = RaycastTerrain(maxBlocks);
            if (hit != null)
            {
                Vector3 point = surfaceSnap
                    ? _main.Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1f, 0.5f))
                    : _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
                targetY = point.Y;
                return point;
            }
        }
        return fallback;
    }

    private Vector3 HorizontalCameraRight()
    {
        if (_camera3D == null) return Vector3.Right;
        Vector3 right = _camera3D.GlobalBasis.X;
        right.Y = 0f;
        if (right.LengthSquared() < 0.0001f) return Vector3.Right;
        return right.Normalized();
    }

    internal void FireStarfuryStar(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 aimPoint = ResolveLegendaryAimPoint(surfaceSnap: true, out float targetY);
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        Vector3 right = HorizontalCameraRight();
        float lateralOffset = (aimPoint - center).Dot(right);
        // Vanilla: if cursor left of player, num3 = +1 (spawn right of cursor, toward
        // player); if right of player, num3 = -1 (spawn left of cursor, toward player);
        // if overlapping the player, 50/50 either direction.
        Vector3 scatterDir;
        if (Mathf.Abs(lateralOffset) < 0.6f)
            scatterDir = right * (GD.Randf() < 0.5f ? 1f : -1f);
        else
            scatterDir = right * (lateralOffset < 0f ? 1f : -1f);
        float scatterPx = GD.RandRange(0, 200);
        Vector3 spawn = new(
            aimPoint.X + scatterDir.X * scatterPx * LegendarySwordPxWorld,
            center.Y + 600f * LegendarySwordPxWorld,
            aimPoint.Z + scatterDir.Z * scatterPx * LegendarySwordPxWorld);
        float speedPx = 25f * Mathf.Clamp(MeleeSpeedMultiplier, 0.25f, 3f);
        Vector3 dir = aimPoint - spawn;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Down;
        dir = dir.Normalized();
        int damage = Mathf.Max(1, (int)(ComputeMeleeDamage(baseDamage) * 1.5f));
        var star = new FallingStarProjectile
        {
            Name = "StarfuryStar",
            OwnerPlayer = this,
            ProjectileId = 9,
            Damage = damage,
            CritChance = SelectedWeaponCritChance(weaponCritBonus),
            Knockback = 0f,
            ArmorPenetration = SelectedItemPrefixArmorPenetration + Equipment.AccessoryArmorPenetration,
            VelocityPxPerTick = dir * speedPx,
            TargetY = targetY,
            ExtraUpdates = 0,
            LifeSeconds = 60f,
            PierceRemaining = 2,
            UsesLocalImmunity = false,
        };
        _main.AddChild(star);
        star.GlobalPosition = spawn;
        StarfuryStarsSpawnedForTest++;
    }

    internal void FireTerraBladeWeapon(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        float knockback = ApplySelectedPrefixKnockback(
            Inventory.SelectedItem?.Type?.KnockBack ?? 6.5f);
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration;
        float itemScale = MeleeScaleMultiplier;
        int spin = _legendarySwordSpinCounter++ % 2 == 0 ? 1 : -1;

        float slashDuration = Mathf.Max(1f / 60f, _swingDuration);
        var slash = new TrueSwordSlashProjectile
        {
            Name = "TerraBladeSlash",
            OwnerPlayer = this,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            IsTerraBlade = true,
            MaxTargets = 3,
            DurationSeconds = slashDuration,
            SpinDirection = spin,
            AimDirection = forward,
            ItemScale = itemScale,
        };
        _main.AddChild(slash);
        slash.GlobalPosition = center;
        TerraBladeSlashesSpawnedForTest++;

        var beam = new TerraBladeBeamProjectile
        {
            Name = "TerraBladeBeam",
            OwnerPlayer = this,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            VelocityPxPerTick = forward * 60f,
            AimDirection = forward,
            SpinDirection = spin,
            Ai1Ticks = 18f,
            ItemScale = itemScale,
        };
        _main.AddChild(beam);
        beam.GlobalPosition = center;
        TerraBladeBeamsSpawnedForTest++;
    }

    internal void FireMeowmereCat(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        float speedPx = 12f * Mathf.Clamp(MeleeSpeedMultiplier, 0.25f, 3f);
        int damage = Mathf.Max(1, (int)(ComputeMeleeDamage(baseDamage) * 1.25f));
        var cat = new MeowmereProjectile
        {
            Name = "MeowmereProjectile",
            OwnerPlayer = this,
            Damage = damage,
            CritChance = SelectedWeaponCritChance(weaponCritBonus),
            Knockback = ApplySelectedPrefixKnockback(
                Inventory.SelectedItem?.Type?.KnockBack ?? 6.5f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration +
                Equipment.AccessoryArmorPenetration,
            VelocityPxPerTick = forward * speedPx,
            PierceRemaining = 5,
            LifeSeconds = 60f,
            LocalHitCooldownTicks = 10,
            GravityStartTicks = 20,
            GravityPxPerTick = 0.2f,
            MaxFallSpeedPx = 16f,
        };
        _main.AddChild(cat);
        cat.GlobalPosition = center + forward * 0.35f;
        MeowmereProjectilesSpawnedForTest++;
    }

    internal void FireStarWrathStars(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return;
        Vector3 aimPoint = ResolveLegendaryAimPoint(surfaceSnap: false, out float aimY);
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        // Vanilla Player.cs 39581-39584: num43 = min(mouseY, centerY - 200px) in
        // Terraria down-positive Y, i.e. max(aimY, centerY + 200px) in Godot Y-up.
        float targetY = Mathf.Max(aimY, center.Y + 200f * LegendarySwordPxWorld);
        Vector3 right = HorizontalCameraRight();
        float lateralAim = (aimPoint - center).Dot(right);
        int direction = lateralAim < 0f ? -1 : 1;
        float speedPx = 8f * Mathf.Clamp(MeleeSpeedMultiplier, 0.25f, 3f);
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus);
        float knockback = ApplySelectedPrefixKnockback(
            Inventory.SelectedItem?.Type?.KnockBack ?? 6.5f);
        int armorPenetration = SelectedItemPrefixArmorPenetration +
            Equipment.AccessoryArmorPenetration;
        for (int i = 0; i < 3; i++)
        {
            float scatterPx = GD.RandRange(0, 400);
            float heightPx = 600f + 100f * i;
            Vector3 spawn = center
                + right * (-direction * scatterPx * LegendarySwordPxWorld)
                + Vector3.Up * (heightPx * LegendarySwordPxWorld);
            Vector3 toAim = aimPoint - spawn;
            float verticalDistance = Mathf.Abs(toAim.Y);
            Vector3 direction3D = new(toAim.X, -verticalDistance, toAim.Z);
            if (direction3D.LengthSquared() < 0.0001f) direction3D = Vector3.Down;
            direction3D = direction3D.Normalized();
            float jitter = GD.RandRange(-40, 41) * 0.02f;
            Vector3 velocityPx = direction3D * speedPx + Vector3.Up * jitter;
            var star = new FallingStarProjectile
            {
                Name = $"StarWrathStar{i}",
                OwnerPlayer = this,
                ProjectileId = 503,
                Damage = damage,
                CritChance = critChance,
                Knockback = knockback,
                ArmorPenetration = armorPenetration,
                VelocityPxPerTick = velocityPx,
                TargetY = targetY,
                ExtraUpdates = 1,
                LifeSeconds = 30f,
                PierceRemaining = 2,
                UsesLocalImmunity = true,
                LocalHitCooldownUpdates = 15,
            };
            _main.AddChild(star);
            star.GlobalPosition = spawn;
            StarWrathStarsSpawnedForTest++;
        }
    }
}
