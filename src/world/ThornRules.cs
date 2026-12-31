using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 thorn tile rules shared by the 3D hazard runtime and tests.
/// TileIDs 32 (CorruptThorns), 352 (CrimsonThorns), 69 (JungleThorns) and 655
/// (PlanteraThorns) are all in Main.tileLavaDeath and TileID.Sets.TouchDamageDestroyTile;
/// their TouchDamageImmediate values are 10, 10, 17 and 100 respectively.
/// </summary>
public static class ThornRules
{
    public const int CorruptThornsTileId = 32;
    public const int JungleThornsTileId = 69;
    public const int CrimsonThornsTileId = 352;
    public const int PlanteraThornsTileId = 655;

    public const int CorruptTouchDamage = 10;
    public const int JungleTouchDamage = 17;
    public const int CrimsonTouchDamage = 10;
    public const int PlanteraTouchDamage = 100;

    // WorldGen.SpawnPlanteraThorns: Next(3, 6) lines and Next(15, 31) steps.
    public const int PlanteraThornMinLines = 3;
    public const int PlanteraThornMaxLinesExclusive = 6;
    public const int PlanteraThornMinLength = 15;
    public const int PlanteraThornMaxLengthExclusive = 31;
    public const int PlanteraThornDirectionChangeDenominator = 5;

    public static bool IsThornTile(int tileId) => tileId is
        CorruptThornsTileId or JungleThornsTileId or CrimsonThornsTileId or PlanteraThornsTileId;

    /// <summary>Vanilla TileID.Sets.TouchDamageImmediate for the four thorn tiles.</summary>
    public static int TouchDamage(int tileId) => tileId switch
    {
        CorruptThornsTileId => CorruptTouchDamage,
        JungleThornsTileId => JungleTouchDamage,
        CrimsonThornsTileId => CrimsonTouchDamage,
        PlanteraThornsTileId => PlanteraTouchDamage,
        _ => 0,
    };

    /// <summary>Vanilla TileID.Sets.TouchDamageDestroyTile = { 32, 69, 352, 655 }.</summary>
    public static bool DestroysTileOnTouch(int tileId) => IsThornTile(tileId);

    /// <summary>Vanilla Main.tileLavaDeath is true for all four thorn TileIDs.</summary>
    public static bool HasLavaDeath(int tileId) => IsThornTile(tileId);

    public static string? BlockIdForTile(int tileId) => tileId switch
    {
        CorruptThornsTileId => "CorruptThorns",
        JungleThornsTileId => "JungleThorns",
        CrimsonThornsTileId => "CrimsonThorns",
        PlanteraThornsTileId => "PlanteraThorns",
        _ => null,
    };

    public readonly record struct GridStep(int X, int Y, int Z);

    /// <summary>
    /// 2D WorldGen.SpawnPlanteraThorns direction mapped to a vertical 3D plane containing Y.
    /// Vanilla's horizontal +X maps either to voxel +X (XY plane) or voxel +Z (YZ plane) for
    /// the entire line; vanilla vertical +Y always maps to voxel +Y (the gravity axis).
    /// </summary>
    public static GridStep InitialPlanteraThornDirection(bool vertical, int sign, bool useZAxis)
    {
        int s = sign < 0 ? -1 : 1;
        if (vertical) return new GridStep(0, s, 0);
        return useZAxis ? new GridStep(0, 0, s) : new GridStep(s, 0, 0);
    }

    /// <summary>
    /// Vanilla direction switch at 1/5 steps always flips between horizontal and vertical.
    /// In 3D the line stays in its chosen vertical plane (horizontal axis is fixed).
    /// </summary>
    public static GridStep PerpendicularPlanteraThornDirection(GridStep current, int sign, bool useZAxis)
    {
        int s = sign < 0 ? -1 : 1;
        if (current.Y != 0)
            return useZAxis ? new GridStep(0, 0, s) : new GridStep(s, 0, 0);
        return new GridStep(0, s, 0);
    }
}

/// <summary>
/// Vanilla Main.DamageVar(dmg, luck = 0) applied to tile-contact damage:
/// dmg * (1 + Next(-15, 16) * 0.01f), optionally rolled a second time when the
/// luck proc fires (positive luck keeps the higher roll, negative luck the lower),
/// then Math.Round to int (banker's rounding, matching .NET/Terraria).
/// </summary>
public static class DamageVariance
{
    public const int SpreadPercent = 15;

    /// <summary>Vanilla roll pattern: Main.rand.Next(1, 101) &lt;= chance.</summary>
    public static bool RollCritical(int chance) =>
        chance > 0 && GD.RandRange(1, 100) <= chance;

    public static int Roll(float damage, float luck,
        Func<int, int, int>? nextInt = null, Func<float>? nextFloat = null)
    {
        Func<int, int, int> rollInt = nextInt ?? ((min, maxExclusive) =>
            maxExclusive <= min ? min : GD.RandRange(min, maxExclusive - 1));
        Func<float> rollFloat = nextFloat ?? (() => GD.Randf());

        float num = damage * (1f + rollInt(-SpreadPercent, SpreadPercent + 1) * 0.01f);
        if (luck > 0f)
        {
            if (rollFloat() < luck)
            {
                float alt = damage * (1f + rollInt(-SpreadPercent, SpreadPercent + 1) * 0.01f);
                if (alt > num) num = alt;
            }
        }
        else if (luck < 0f && rollFloat() < 0f - luck)
        {
            float alt = damage * (1f + rollInt(-SpreadPercent, SpreadPercent + 1) * 0.01f);
            if (alt < num) num = alt;
        }
        return (int)Math.Round((double)num);
    }
}
