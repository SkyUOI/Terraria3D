using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Player luck integration (Player.RecalculateLuck / Luck.RollLuck):
/// - Torch luck scans placed torches near the player and rewards the biome-correct
///   torch style while penalising mismatched biome torches (TorchID/TorchGodCatalog).
/// - Equipment based luck from Lucky Coin / Lucky Horseshoe / Lucky Clover (+),
///   Wilted Clover / Raven Feather (-).
/// - Luck potion buffs when present, with the vanilla -0.7..1.0 cap.
/// Moon event wave-gate rolls consume this value through Player.RollLuck, matching
/// Conditions.PumpkinMoonDropGatingChance / FrostMoonDropGatingChance.
/// </summary>
public partial class Player
{
    public const float LuckMaximumCap = 1f;
    public const float LuckMinimumCap = -0.7f;
    public const int TorchLuckScanRadiusTiles = 40;

    /// <summary>Test/showcase override; set to float.NaN to return to derived luck.</summary>
    public float LuckOverrideForTest { get; set; } = float.NaN;

    public float TorchLuck { get; private set; }
    public float EquipmentBasedLuckBonus { get; private set; }
    public float LuckPotionBonus { get; private set; }
    private float _coinLuckPoints;
    /// <summary>Vanilla Player.coinLuck points accumulated by Shimmering coins (capped at 1,000,000).</summary>
    public float CoinLuckPoints => _coinLuckPoints;
    public float CoinLuck => CalculateCoinLuckValue(_coinLuckPoints);
    public int NearbyTorchesScannedForLuck { get; private set; }

    // Vanilla NPC.ladyBugGoodLuckTime / ladyBugBadLuckTime and Player.ladyBugLuckTimeLeft.
    public const int LadyBugGoodLuckTime = 43200;
    public const int LadyBugBadLuckTime = -10800;
    public const int LadyBugBadLuckDuration = 10800;
    public int LadyBugLuckTimeLeft { get; private set; }

    /// <summary>Vanilla Player.GetLadyBugLuck: positive release luck or negative kill luck in -1..1.</summary>
    public float LadyBugLuck
    {
        get
        {
            if (LadyBugLuckTimeLeft > 0)
                return (float)LadyBugLuckTimeLeft / LadyBugGoodLuckTime;
            if (LadyBugLuckTimeLeft < 0)
                return (float)LadyBugLuckTimeLeft / LadyBugBadLuckDuration;
            return 0f;
        }
    }

    /// <summary>
    /// Vanilla NPC.LadyBugKilled luck portion: killing a LadyBug/GoldLadyBug within 400 px
    /// sets ladyBugLuckTimeLeft to a negative value proportional to closeness (gold doubles);
    /// within 100 px it is the full -10800 (-21600 gold).
    /// </summary>
    public void ApplyLadyBugKilledLuck(Vector3 worldPosition, bool goldLadyBug)
    {
        if (IsDead) return;
        float pxToWorld = Constants.BlockSize / 16f;
        float distance = GlobalPosition.DistanceTo(worldPosition);
        const float maxDistancePx = 400f;
        const float fullDistancePx = 100f;
        if (distance >= maxDistancePx * pxToWorld) return;
        float fraction = distance < fullDistancePx * pxToWorld
            ? 1f
            : 1f - distance / (maxDistancePx * pxToWorld);
        int ticks = (int)(LadyBugBadLuckTime * fraction);
        if (goldLadyBug) ticks *= 2;
        if (ticks < LadyBugLuckTimeLeft)
            LadyBugLuckTimeLeft = ticks;
    }

    /// <summary>Vanilla Player.UpdateLadyBugLuckTime: decay toward 0 by dayRate ticks.</summary>
    public void UpdateLadyBugLuckTime(int ticks)
    {
        if (ticks <= 0) return;
        if (LadyBugLuckTimeLeft > 0)
            LadyBugLuckTimeLeft = Math.Max(0, LadyBugLuckTimeLeft - ticks);
        else if (LadyBugLuckTimeLeft < 0)
            LadyBugLuckTimeLeft = Math.Min(0, LadyBugLuckTimeLeft + ticks);
    }

    public void SetLadyBugLuckTimeForTest(int ticks) => LadyBugLuckTimeLeft = ticks;

    /// <summary>Vanilla Player.AddCoinLuck: adds points (cap 1,000,000).</summary>
    public void AddShimmerCoinLuck(long points)
    {
        if (points <= 0) return;
        _coinLuckPoints = Mathf.Min(1_000_000f, _coinLuckPoints + points);
    }

    /// <summary>Vanilla Player.CalculateCoinLuck thresholds (0.025 .. 0.2 luck).</summary>
    private static float CalculateCoinLuckValue(float points)
    {
        if (points <= 0f) return 0f;
        if (points > 249000f) return 0.2f;
        if (points > 24900f) return 0.175f;
        if (points > 2490f) return 0.15f;
        if (points > 249f) return 0.125f;
        if (points > 24.9f) return 0.1f;
        if (points > 2.49f) return 0.075f;
        if (points > 0.249f) return 0.05f;
        return 0.025f;
    }

    /// <summary>Vanilla Player.luck recalculated from current torches, equipment and buffs.</summary>
    public float Luck
    {
        get
        {
            if (!float.IsNaN(LuckOverrideForTest))
                return Mathf.Clamp(LuckOverrideForTest, LuckMinimumCap, LuckMaximumCap);
            return RecalculateLuck();
        }
    }

    public float NormalizedLuck
    {
        get
        {
            float luck = Luck;
            if (luck > 0f) return Mathf.Clamp(luck / LuckMaximumCap, 0f, 1f);
            if (luck < 0f) return -Mathf.Clamp(luck / Mathf.Abs(LuckMinimumCap), 0f, 1f);
            return 0f;
        }
    }

    /// <summary>Vanilla Player.RecalculateLuck: 20% torch luck + potion + equipment + coin luck.</summary>
    public float RecalculateLuck()
    {
        CalculateTorchLuck();
        float equipment = 0f;
        var eq = Equipment;
        if (eq != null)
        {
            if (eq.HasAccessory("LuckyCoin")) equipment += 5f / 100f;
            if (eq.HasAccessory("LuckyHorseshoe")) equipment += 5f / 100f;
            if (eq.HasAccessory("LuckyClover")) equipment += 3f / 100f;
            if (eq.HasAccessory("WiltedClover")) equipment -= 10f / 100f;
            if (eq.HasAccessory("RavenFeather")) equipment -= 10f / 100f;
        }
        EquipmentBasedLuckBonus = equipment;

        float potion = 0f;
        if (Buffs != null)
        {
            if (Buffs.HasBuff("GreaterLucky")) potion = 3f / 10f;
            else if (Buffs.HasBuff("Lucky")) potion = 2f / 10f;
            else if (Buffs.HasBuff("LesserLucky")) potion = 1f / 10f;
            if (Buffs.HasBuff("Unlucky")) potion -= 1f / 10f;
        }
        LuckPotionBonus = potion;

        bool lanternNight = (GetTree()?.CurrentScene as Main)?.WorldEvents?.LanternNightActive == true;
        float total = LadyBugLuck * 0.2f + TorchLuck * 0.2f + LuckPotionBonus +
            EquipmentBasedLuckBonus + CoinLuck + PermanentLuckBonus +
            (lanternNight ? 3f / 10f : 0f);
        return Mathf.Clamp(total, LuckMinimumCap, LuckMaximumCap);
    }

    /// <summary>
    /// Vanilla Luck.RollLuck(luck, range): positive luck occasionally halves the upper
    /// roll range, negative luck occasionally doubles it. Returns 0..range-1.
    /// </summary>
    public int RollLuck(int range, Func<int, int>? next = null)
    {
        range = Math.Max(1, range);
        if (range <= 1) return 0;
        float luck = Luck;
        Func<int, int> rng = next ?? (max => max <= 1 ? 0 : (int)GD.RandRange(0, max - 1));
        if (Mathf.Abs(luck) < 0.0001f)
            return rng(range);
        if (luck > 0f && NextFloat01(rng) < luck)
        {
            int low = range / 2;
            if (low <= 0) return 0;
            int reduced = low + rng(range - low);
            return reduced <= 1 ? 0 : rng(reduced);
        }
        if (luck < 0f && NextFloat01(rng) < -luck)
        {
            int expanded = range + rng(range);
            return expanded <= 1 ? 0 : rng(expanded);
        }
        return rng(range);
    }

    public int RollBadLuck(int range, Func<int, int>? next = null)
    {
        range = Math.Max(1, range);
        if (range <= 1) return 0;
        float luck = Luck;
        Func<int, int> rng = next ?? (max => max <= 1 ? 0 : (int)GD.RandRange(0, max - 1));
        if (Mathf.Abs(luck) < 0.0001f)
            return rng(range);
        if (luck > 0f && NextFloat01(rng) < luck)
        {
            int expanded = range + rng(range);
            return expanded <= 1 ? 0 : rng(expanded);
        }
        if (luck < 0f && NextFloat01(rng) < -luck)
        {
            int low = range / 2;
            if (low <= 0) return 0;
            int reduced = low + rng(range - low);
            return reduced <= 1 ? 0 : rng(reduced);
        }
        return rng(range);
    }

    private static float NextFloat01(Func<int, int> next) =>
        Mathf.Clamp(next(10000) / 10000f, 0f, 0.9999f);

    /// <summary>
    /// Simplified Vanilla Player.UpdateTorchLuck_ConsumeCountersAndCalculate:
    /// counts placed torches in a 40-tile box. The biome-correct torch style grants +1
    /// torch luck; wrong biome torches subtract 0.5/1/1.5 and clamp at 0 (vanilla floor).
    /// </summary>
    private void CalculateTorchLuck()
    {
        TorchLuck = 0f;
        NearbyTorchesScannedForLuck = 0;
        var main = _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);
        if (main?.Terrain == null || !IsInsideTree())
            return;
        var tree = GetTree();
        if (tree == null) return;

        int expectedStyle = TorchGodCatalog.ResolveBiomeStyle(main, GlobalPosition);
        Vector3 localPlayer = main.Terrain.ToLocal(GlobalPosition);
        int goodTorchCount = 0;
        int badScoreHalfUnits = 0; // 0.5 units per mismatch: 0.5, 1, 1.5

        foreach (Node node in tree.GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || !GodotObject.IsInstanceValid(torch) || !torch.IsLit)
                continue;
            Vector3 local = main.Terrain.ToLocal(torch.GlobalPosition);
            if (Mathf.Abs(local.X - localPlayer.X) > TorchLuckScanRadiusTiles ||
                Mathf.Abs(local.Z - localPlayer.Z) > TorchLuckScanRadiusTiles ||
                Mathf.Abs(local.Y - localPlayer.Y) > TorchLuckScanRadiusTiles)
                continue;
            NearbyTorchesScannedForLuck++;
            int style = torch.TorchStyle;
            if (expectedStyle == TorchGodCatalog.StyleTorch)
            {
                // Forest: standard torches are neutral; biome torches are mismatched.
                if (style != TorchGodCatalog.StyleTorch)
                    badScoreHalfUnits += 2; // 1.0
            }
            else if (style == expectedStyle)
            {
                goodTorchCount++;
            }
            else if (style == TorchGodCatalog.StyleTorch)
            {
                // Standard torch in Snow is -2, in other non-forest biomes -0.5.
                badScoreHalfUnits += expectedStyle == TorchGodCatalog.StyleIce ? 4 : 1;
            }
            else
            {
                badScoreHalfUnits += 2; // wrong biome torch: -1
            }
        }

        float luckValue = goodTorchCount > 0 ? 1f : 0f;
        if (badScoreHalfUnits >= 4) luckValue -= 1.5f;
        else if (badScoreHalfUnits >= 2) luckValue -= 1f;
        else if (badScoreHalfUnits >= 1) luckValue -= 0.5f;
        TorchLuck = Mathf.Max(0f, luckValue);
    }
}
