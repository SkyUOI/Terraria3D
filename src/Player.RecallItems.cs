using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 recall/travel item use animation (Player.cs ItemCheck):
/// - 50 MagicMirror / 3124 CellPhone / 3199 IceMirror / 5358 Shellphone (Home) /
///   5437 ShellphoneDummy: useTime and useAnimation 90 ticks; Item6 at use start;
///   every other tick Dust 15 around the player; at itemTime == 45 (45 elapsed ticks)
///   70 Dust 15 at the old position, RemoveAllGrapplingHooks, Spawn(RecallFromItem)
///   (bed spawn when valid, otherwise world spawn), then 70 Dust 15 at the destination.
/// - 5359 Shellphone (Spawn): 90-tick use, 50% Dust 267 sparkle (green/green/yellow/white),
///   at 45 ticks Shellphone_Spawn() to the world spawn ignoring any bed.
/// - 4263 MagicConch / 5360 Shellphone (Ocean): 90-tick use, rotating water Dust
///   (Dust.dustWater -> WorldEventManager.DustWaterTypeForStyle), at 45 ticks ocean
///   teleport (style 5 fallback stays in place when no spot is found).
/// - 4819 DemonConch / 5361 Shellphone (Hell): 90-tick use, rotating Dust 35, at 45
///   ticks Underworld teleport (style 7 fallback stays in place).
/// Vanilla per-tick Main.rand probabilities are mapped to deterministic tick cadences
/// (1/2 -> every other tick, 2/3 -> two of three ticks) as used by the wing dust work.
/// </summary>
public partial class Player
{
    public const int RecallItemUseTimeTicks = 90;
    public const int RecallItemTeleportTicks = 45;
    private const float RecallPxPerTickPerSec = 1.875f;
    private const float RecallTickSeconds = 1f / 60f;

    private string _pendingRecallItemId = string.Empty;
    private int _pendingRecallItemSlot = -1;
    private int _pendingRecallItemTickedTicks;
    private double _pendingRecallItemElapsedSeconds;
    private bool _recallTeleportInProgress;
    private WingDustTrail? _recallDustTrail;

    public bool PendingRecallItemUse => _pendingRecallItemId.Length > 0;
    public string PendingRecallItemId => _pendingRecallItemId;
    public int PendingRecallItemElapsedTicks => _pendingRecallItemTickedTicks;
    public int RecallItemAnimationsStarted { get; private set; }
    public int RecallItemTeleports { get; private set; }
    public int RecallItemDustParticlesSpawned { get; private set; }
    public int RecallItemDustBurstsSpawned { get; private set; }
    public int RecallItemBurstParticlesSpawned { get; private set; }
    public int LastRecallItemDustId { get; private set; } = -1;
    public Color LastRecallItemDustTint { get; private set; } = Colors.White;
    public int MagicMirrorUses { get; private set; }
    public int IceMirrorUses { get; private set; }

    public static bool IsRecallItemId(string? itemId) => itemId is
        "MagicMirror" or "IceMirror" or "CellPhone" or
        "Shellphone" or "ShellphoneSpawn" or "ShellphoneOcean" or
        "ShellphoneHell" or "ShellphoneDummy" or
        "MagicConch" or "DemonConch";

    private static bool IsMirrorRecallItem(string itemId) => itemId is
        "MagicMirror" or "IceMirror" or "CellPhone" or "Shellphone" or "ShellphoneDummy";

    private static bool IsWaterConchItem(string itemId) => itemId is "MagicConch" or "ShellphoneOcean";

    private static bool IsDemonConchItem(string itemId) => itemId is "DemonConch" or "ShellphoneHell";

    public bool TryBeginRecallItemUse(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !IsRecallItemId(itemId)) return false;
        if (_pendingRecallItemId.Length > 0)
        {
            if (_pendingRecallItemSlot != Inventory.SelectedIndex ||
                _pendingRecallItemSlot < 0 || _pendingRecallItemSlot >= Inventory.MainSlots ||
                Inventory.Main[_pendingRecallItemSlot].ItemId != _pendingRecallItemId ||
                _pendingRecallItemTickedTicks >= RecallItemUseTimeTicks)
                CancelPendingRecallItemUse();
            else
                return false;
        }
        if (_pendingPotionUseItemId.Length > 0) return false;
        int slot = Inventory.SelectedIndex;
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var stack = Inventory.Main[slot];
        if (stack.IsEmpty || stack.ItemId != itemId) return false;

        _pendingRecallItemId = itemId;
        _pendingRecallItemSlot = slot;
        _pendingRecallItemTickedTicks = 0;
        _pendingRecallItemElapsedSeconds = 0d;
        _useCooldown = Mathf.Max(_useCooldown, RecallItemUseTimeTicks / 60f);
        RecallItemAnimationsStarted++;
        EnsureRecallDustTrail();
        // Vanilla item UseSound = SoundID.Item6 (played by Player.ItemCheck on use start).
        PlayItemUseOrSound(itemId, "Item_6");
        return true;
    }

    public void CancelPendingRecallItemUse()
    {
        _pendingRecallItemId = string.Empty;
        _pendingRecallItemSlot = -1;
        _pendingRecallItemTickedTicks = 0;
        _pendingRecallItemElapsedSeconds = 0d;
    }

    /// <summary>Deterministic test/showcase hook: advance the 60 Hz recall use animation.</summary>
    public void AdvanceRecallItemUseForTest(float seconds) => AdvancePendingRecallItemUse(seconds);

    public void ResetRecallItemDustForTest()
    {
        _recallDustTrail?.ClearPuffs();
        _recallDustTrail?.ResetStatsForTest();
        RecallItemDustParticlesSpawned = 0;
        RecallItemDustBurstsSpawned = 0;
        RecallItemBurstParticlesSpawned = 0;
        LastRecallItemDustId = -1;
        LastRecallItemDustTint = Colors.White;
    }

    private void AdvancePendingRecallItemUse(float delta)
    {
        if (_pendingRecallItemId.Length == 0) return;
        _pendingRecallItemElapsedSeconds += Math.Max(0d, delta);
        int targetTicks = Math.Min(RecallItemUseTimeTicks,
            (int)Math.Floor((_pendingRecallItemElapsedSeconds + 1e-4d) / RecallTickSeconds));
        while (_pendingRecallItemId.Length > 0 && _pendingRecallItemTickedTicks < targetTicks)
            StepRecallItemTick();
    }

    private void StepRecallItemTick()
    {
        if (_pendingRecallItemId.Length == 0) return;
        if (_pendingRecallItemSlot != Inventory.SelectedIndex ||
            _pendingRecallItemSlot < 0 || _pendingRecallItemSlot >= Inventory.MainSlots ||
            Inventory.Main[_pendingRecallItemSlot].IsEmpty ||
            Inventory.Main[_pendingRecallItemSlot].ItemId != _pendingRecallItemId)
        {
            CancelPendingRecallItemUse();
            return;
        }
        _pendingRecallItemTickedTicks++;
        int tick = _pendingRecallItemTickedTicks;
        int animation = RecallItemUseTimeTicks - tick;
        SpawnRecallUseIdleDust(_pendingRecallItemId, tick, animation);
        if (tick == RecallItemTeleportTicks)
            ExecuteRecallItemTeleport(_pendingRecallItemId);
        if (tick >= RecallItemUseTimeTicks)
            CancelPendingRecallItemUse();
    }

    private void TeleportRecallSpawn(bool allowBed)
    {
        _recallTeleportInProgress = true;
        try
        {
            PrepareSpawn();
            if (allowBed) TryApplyBedSpawnPoint();
            Enable = true;
        }
        finally
        {
            _recallTeleportInProgress = false;
        }
        LastTeleportDestination = GlobalPosition;
    }

    private void ExecuteRecallItemTeleport(string itemId)
    {
        SpecialEquip?.ReleaseHook();
        if (IsMirrorRecallItem(itemId))
        {
            Vector3 oldCenter = GlobalPosition + Vector3.Up * 0.85f;
            SpawnRecallBurst(oldCenter, 15, 70, 1.5f, "recall_mirror_dust_pre");
            TeleportRecallSpawn(allowBed: true);
            Vector3 newCenter = GlobalPosition + Vector3.Up * 0.85f;
            SpawnRecallBurst(newCenter, 15, 70, 1.5f, "recall_mirror_dust_post");
            switch (itemId)
            {
                case "MagicMirror": MagicMirrorUses++; break;
                case "IceMirror": IceMirrorUses++; break;
                case "CellPhone": CellPhoneUses++; break;
                default: ShellphoneUses++; break;
            }
        }
        else if (itemId == "ShellphoneSpawn")
        {
            TeleportRecallSpawn(allowBed: false);
            ShellphoneUses++;
        }
        else if (IsWaterConchItem(itemId))
        {
            Vector3 destination = GlobalPosition;
            if (_main?.Terrain != null && TryFindOceanTeleportDestination(out var ocean))
                destination = ocean;
            TeleportToPosition(destination, waitForTerrain: true);
            LastTeleportDestination = GlobalPosition;
            if (itemId == "MagicConch") MagicConchUses++;
            else ShellphoneUses++;
        }
        else if (IsDemonConchItem(itemId))
        {
            Vector3 destination = GlobalPosition;
            if (_main?.Terrain != null && TryFindUnderworldTeleportDestination(out var hell))
                destination = hell;
            TeleportToPosition(destination, waitForTerrain: true);
            LastTeleportDestination = GlobalPosition;
            if (itemId == "DemonConch") DemonConchUses++;
            else ShellphoneUses++;
        }
        RecallItemTeleports++;
    }

    private WingDustTrail EnsureRecallDustTrail()
    {
        if (_recallDustTrail != null && GodotObject.IsInstanceValid(_recallDustTrail))
            return _recallDustTrail;
        _recallDustTrail = new WingDustTrail { Name = "RecallItemDustTrail", TopLevel = true };
        AddChild(_recallDustTrail);
        _recallDustTrail.Transform = Transform3D.Identity;
        return _recallDustTrail;
    }

    private void SpawnRecallDust(int dustId, Vector3 position, Vector3 velocity, float scale,
        float duration, bool noGravity, Color tint, bool fadeIn)
    {
        var trail = EnsureRecallDustTrail();
        if (!trail.Spawn(dustId, position, velocity, scale, duration, noGravity, tint, fadeIn))
            return;
        RecallItemDustParticlesSpawned++;
        LastRecallItemDustId = dustId;
        LastRecallItemDustTint = tint;
    }

    private void SpawnRecallBurst(Vector3 center, int dustId, int count, float scale, string group)
    {
        if (_main == null) return;
        VanillaDustBurst.Spawn(_main, center, dustId, count, 2.4f, 0.7f, 0.55f, scale, group);
        RecallItemDustBurstsSpawned++;
        RecallItemBurstParticlesSpawned += count;
        LastRecallItemDustId = dustId;
        LastRecallItemDustTint = Colors.White;
    }

    private static float RecallDeterministicSigned(int tick, int salt)
    {
        uint x = (uint)((tick * 73856093) ^ (salt * 19349663) ^ 0x9E3779B9);
        x ^= x >> 13;
        x *= 1274126177u;
        x ^= x >> 16;
        return (x & 0xFFFF) / 65535f * 2f - 1f;
    }

    private void SpawnRecallUseIdleDust(string itemId, int tick, int animation)
    {
        Vector3 right = _camera3D != null ? _camera3D.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = Vector3.Up * GravityDirection;
        Vector3 back = _camera3D != null ? _camera3D.GlobalBasis.Z.Normalized() : Vector3.Back;
        if (IsMirrorRecallItem(itemId))
        {
            // Vanilla Main.rand.Next(2) == 0 Dust.NewDust(..., 15, ..., scale 1.1).
            if ((tick & 1) != 0) return;
            float x = RecallDeterministicSigned(tick, 1) * 0.32f;
            float y = 0.15f + (RecallDeterministicSigned(tick, 2) * 0.5f + 0.5f) * 1.1f;
            float z = RecallDeterministicSigned(tick, 3) * 0.22f;
            Vector3 position = GlobalPosition + right * x + up * y + back * z;
            Vector3 velocity = (right * RecallDeterministicSigned(tick, 4) + back * RecallDeterministicSigned(tick, 5)) * 0.35f;
            SpawnRecallDust(15, position, velocity, 1.1f, 0.5f, false,
                new Color(0.86f, 0.94f, 1f), false);
            return;
        }
        if (itemId == "ShellphoneSpawn")
        {
            // Vanilla Main.rand.Next(2) == 0 Dust 267 inside the player rect, noGravity,
            // velocity * 2, scale 0.8..1.4, colors green/green/yellow/white.
            if ((tick & 1) == 0) return;
            int pick = (tick >> 1) & 3;
            Color tint = pick switch
            {
                0 or 1 => new Color(100f / 255f, 1f, 100f / 255f),
                2 => Colors.Yellow,
                _ => Colors.White,
            };
            float x = RecallDeterministicSigned(tick, 11) * 0.30f;
            float y = 0.1f + (RecallDeterministicSigned(tick, 12) * 0.5f + 0.5f) * 1.2f;
            float z = RecallDeterministicSigned(tick, 13) * 0.28f;
            Vector3 position = GlobalPosition + right * x + up * y + back * z;
            Vector3 velocity = (right * RecallDeterministicSigned(tick, 14) * 2f +
                up * RecallDeterministicSigned(tick, 15) * 2f +
                back * RecallDeterministicSigned(tick, 16) * 2f) * RecallPxPerTickPerSec;
            float scale = 0.8f + (RecallDeterministicSigned(tick, 17) * 0.5f + 0.5f) * 0.6f;
            SpawnRecallDust(267, position, velocity, scale, 0.5f, true, tint, false);
            return;
        }
        bool water = IsWaterConchItem(itemId);
        bool demon = IsDemonConchItem(itemId);
        if (!water && !demon) return;
        // Vanilla two independent 1/3 rolls -> 2/3 expected per tick.
        if (tick % 3 == 0) return;
        float angle = animation * Mathf.Tau / 30f;
        const float ringPx = 15f;
        Vector3 ring = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (ringPx * 0.03125f);
        Vector3 ringPosition = GlobalPosition + ring;
        Vector3 ringVelocity = up * (4.5f * RecallPxPerTickPerSec) +
            right * (RecallDeterministicSigned(tick, 21) * 0.6f) +
            back * (RecallDeterministicSigned(tick, 22) * 0.6f);
        int ringDustId = 35;
        Color ringTint = new(1f, 0.52f, 0.34f);
        if (water)
        {
            int waterStyle = _main?.WorldEvents?.CurrentWaterStyle ?? 0;
            ringDustId = WorldEventManager.DustWaterTypeForStyle(waterStyle);
            ringTint = new Color(0.62f, 0.86f, 1f);
        }
        SpawnRecallDust(ringDustId, ringPosition, ringVelocity, 0.8f, 0.45f, true, ringTint, true);
    }
}
