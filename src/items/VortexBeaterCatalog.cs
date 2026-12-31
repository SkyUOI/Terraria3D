using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Vortex Beater (Item 3475) constants from Item.cs and
/// Projectile.cs SetDefaults / AI_075 (held 615, homing burst 616).
/// </summary>
public static class VortexBeaterCatalog
{
    public const string ItemId = "VortexBeater";
    public const int ItemNumericId = 3475;

    public const int HeldProjectileId = 615;
    public const int ShotProjectileId = 616;

    public const int BaseDamage = 50;
    public const float BaseKnockback = 2f;
    public const int UseTimeTicks = 20;
    public const int UseAnimationTicks = 20;
    public const float BaseShootSpeedPxPerUpdate = 14f;
    public const float WeaponAmmoSaveChance = 2f / 3f;

    // Projectile 615: fires every 5 updates; every 7th volley also fires 616.
    public const int VolleyIntervalTicks = 5;
    public const int SpecialVolleyStride = 7;
    public const int InitialAi0Step = 5;
    public const int InitialAi0Count = 20; // Main.rand.Next(0, 20) -> 0..19
    public const float MainSpreadHalfRadians = 0.09817477f; // ±0.1963495/2
    public const int ChannelLeaseTicks = 21; // covers the 20-tick item use repeat
    public const string HeldSpriteName = "Projectile_615";
    public const int HeldSpriteFrames = 7;
    public const float HeldSpritePixelWorldSize = 0.035f;
    public const float HeldForwardOffset = 0.85f;
    public const float HeldUpOffset = 1.55f;
    public const string HeldVolleySound = "Item_36";

    // Projectile 616 extra homing explosive shot.
    public const float SpecialShootSpeedPxPerUpdate = 8f;
    public const float SpecialSpreadHalfRadians = 0.19634955f; // ±0.392699/2
    public const int SpecialDamageBonus = 20;
    public const float SpecialKnockbackMultiplier = 1.25f;
    public const int SpecialExtraUpdates = 2;
    public const int SpecialMaxUpdates = SpecialExtraUpdates + 1;
    public const int SpecialTimeLeftUpdates = 90 * SpecialMaxUpdates; // 270
    public const float SpecialExplosionWidthPx = 80f;
    public const int SpecialHomingDelayUpdates = 20;
    public const float SpecialHomingRangePx = 800f;
    public const float SpecialHomingHoldRangePx = 1000f;
    public const int SpecialHomingBlend = 8;
    public const string SpecialSpriteName = "Projectile_616";
    public const float SpecialSpritePixelWorldSize = 0.03125f;
    public const float SpecialCollisionRadius = 0.3f;

    public const float WorldUnitsPerPixel = 0.5f / 16f; // 0.03125
    public const float TicksPerSecond = 60f;

    public static float PxPerUpdateToWorldPerSec(float pxPerUpdate, int extraUpdates = 0) =>
        pxPerUpdate * WorldUnitsPerPixel * TicksPerSecond * (extraUpdates + 1);

    public static float SpecialExplosionRadiusWorld =>
        SpecialExplosionWidthPx * 0.5f * WorldUnitsPerPixel;

    public static float SpecialLifeSeconds =>
        SpecialTimeLeftUpdates / (SpecialMaxUpdates * TicksPerSecond);

    public static Color SpecialColor => new(0.55f, 0.95f, 1f);
    public static Color SpecialExplosionColor => new(0.6f, 0.95f, 1f);
}
