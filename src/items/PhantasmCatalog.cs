using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Phantasm (Item 3540) constants from Item.SetDefaults,
/// Player.ItemCheck_Shoot/PickAmmo, Projectile 630 AI and Projectile 631 AI_122.
/// </summary>
public static class PhantasmCatalog
{
    public const string ItemId = "Phantasm";
    public const int ItemNumericId = 3540;

    public const int HeldProjectileId = 630;
    public const int EchoProjectileId = 631;

    public const int BaseDamage = 50;
    public const float BaseKnockback = 2f;
    public const int UseTimeTicks = 12;
    public const int UseAnimationTicks = 12;
    public const float ShootSpeedPxPerTick = 20f;
    public const float WeaponAmmoSaveChance = 2f / 3f;

    // Projectile 630: volley of four arrows, initial firing interval 24 updates.
    // ai[0] >= 40/80/120 raises the rank and shortens the interval by 2 updates.
    public const int VolleyArrowCount = 4;
    public const float BaseVolleySpeedPxPerUpdate = 14f;
    public const int InitialVolleyIntervalTicks = 24;
    public const int VolleyIntervalReductionPerRank = 2;
    public const int VolleyRankThreshold1 = 40;
    public const int VolleyRankThreshold2 = 80;
    public const int VolleyRankThreshold3 = 120;
    public const float VolleySpeedFactorMin = 0.6f;
    public const float VolleySpeedFactorMax = 1.4f;
    public const float VolleySpawnOffsetPx = 15f;
    /// <summary>Held Projectile 630 aim velocity is item.shootSpeed * scale * 0.55.</summary>
    public const float HeldVelocityScale = 0.55f;

    // Projectile 631: aiStyle 122, extraUpdates 1, timeLeft 1200, arrow=true.
    public const float EchoDamageFactor = 0.3f;
    public const float EchoLaunchSpeedPxPerUpdate = 6f;
    public static readonly int[] EchoDelaysUpdates = [0, 15, 30];
    public const float EchoHomingSpeedPxPerUpdate = 12f;
    public const int EchoExtraUpdates = 1;
    public const int EchoTimeLeftUpdates = 1200;
    public const int EchoAlphaStart = 255;
    public const int EchoAlphaFadeInPerUpdate = 15;
    public const int EchoAlphaFadeOutPerUpdate = 10;
    public const float EchoCollisionRadius = 0.22f;
    public const float EchoWidthPx = 10f;
    public const float EchoHeightPx = 10f;
    public const float EchoSpritePixelWorldSize = 0.03125f;
    public const string EchoSpriteName = "Projectile_631";

    // Held Projectile 630 visual / 3D channel lease.
    public const int ChannelLeaseTicks = 13; // covers the 12-tick item use repeat
    public const string HeldSpriteName = "Projectile_630";
    public const int HeldSpriteFrames = 1;
    public const float HeldSpritePixelWorldSize = 0.035f;
    public const float HeldForwardOffset = 0.7f;
    public const float HeldUpOffset = 0.45f;
    public const string UseSound = "Item_5";

    // World mapping constants used throughout the ranged batches.
    public const float WorldUnitsPerPixel = 0.5f / 16f; // 0.03125
    public const float TicksPerSecond = 60f;

    public static int VolleyRankForAi0(float ai0)
    {
        int rank = 0;
        if (ai0 >= VolleyRankThreshold1) rank++;
        if (ai0 >= VolleyRankThreshold2) rank++;
        if (ai0 >= VolleyRankThreshold3) rank++;
        return rank;
    }

    public static int VolleyIntervalForAi0(float ai0) =>
        InitialVolleyIntervalTicks - VolleyIntervalReductionPerRank * VolleyRankForAi0(ai0);

    public static float PxPerUpdateToWorldPerSec(float pxPerUpdate, int extraUpdates = 0) =>
        pxPerUpdate * WorldUnitsPerPixel * TicksPerSecond * (extraUpdates + 1);

    public static float EchoHomingSpeedWorldPerSec =>
        PxPerUpdateToWorldPerSec(EchoHomingSpeedPxPerUpdate, EchoExtraUpdates);

    public static float EchoLaunchSpeedWorldPerSec =>
        PxPerUpdateToWorldPerSec(EchoLaunchSpeedPxPerUpdate, EchoExtraUpdates);

    public static float EchoWorldLifetimeSeconds =>
        EchoTimeLeftUpdates / ((EchoExtraUpdates + 1) * TicksPerSecond);

    public static Color HeldLightColor => new(0.35f, 0.95f, 0.75f);
    public static Color EchoLightColor => new(0.35f, 0.95f, 0.72f);
}
