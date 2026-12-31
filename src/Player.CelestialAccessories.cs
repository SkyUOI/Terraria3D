using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 celestial/time-of-day accessories and transformations:
/// - Sun Stone (899), Moon Stone (900), Celestial Stone (1865), Celestial Shell (3110)
///   skyStoneEffects stat suite (Player.UpdateEquips).
/// - Moon Charm (485), Moon Shell (861), Celestial Shell (3110) wolfAcc / BuffID 28
///   Werewolf at night when not in merfolk form (Player.UpdateBuffs buff 28).
/// - Neptune's Shell (497), Moon Shell (861), Celestial Shell (3110) accMerman / BuffID 34
///   Merfolk while wet in non-lava liquid, granting underwater breathing, flipper water
///   jump and free water movement (Player.Update / CheckDrowning / JumpMovement).
/// </summary>
public partial class Player
{
    public const string WerewolfBuffId = "Werewolf";
    public const string MerfolkBuffId = "Merfolk";
    /// <summary>Vanilla AddBuff(28, 60) = 60 ticks.</summary>
    public const float WerewolfBuffDurationSeconds = 60f / 60f;
    /// <summary>Vanilla AddBuff(34, 2) = 2 ticks.</summary>
    public const float MerfolkBuffDurationSeconds = 2f / 60f;

    private FluidType _bodyFluid = FluidType.None;

    /// <summary>Body fluid sampled by the last Move tick (vanilla Collision.WetCollision body).</summary>
    public FluidType BodyFluid => _bodyFluid;
    public int BodyFluidType => (int)_bodyFluid;
    public bool MermanActive { get; private set; }
    public bool WerewolfActive => Buffs.HasBuff(WerewolfBuffId);
    public bool WerewolfTransformActive => Equipment.WerewolfTransform;
    public bool MermanTransformActive => Equipment.MermanTransform;
    public bool WerewolfVisualActive => Equipment.WerewolfVisual;
    public bool MermanVisualActive => Equipment.MermanVisual;
    public bool HasWolfAccessory => Equipment.HasWolfAccessory;
    public bool HasMermanAccessory => Equipment.HasMermanAccessory;
    public bool HasSkyStoneEffects => Equipment.SkyStoneActive;

    /// <summary>
    /// Vanilla Update flag10: wet && !lavaWet && (!mount.Active || !mount.IsConsideredASlimeMount).
    /// </summary>
    public bool IsMermanWetFluid(FluidType fluid) =>
        fluid != FluidType.None && fluid != FluidType.Lava && SpecialEquip?.IsSlimeMount != true;

    public bool MermanActiveForFluid(FluidType fluid) =>
        Equipment.HasMermanAccessory && IsMermanWetFluid(fluid);

    /// <summary>
    /// Recompute celestial accessory stats and transformation buffs. Called every _Process
    /// frame from TickAccessoryFollowupEffects and every physics Move tick after sampling
    /// the body fluid. Mirrors vanilla Player.UpdateEquips -> UpdateBuffs -> Update ordering.
    /// </summary>
    public void RefreshCelestialAccessoryState(FluidType? bodyFluidOverride = null)
    {
        if (bodyFluidOverride.HasValue)
            _bodyFluid = bodyFluidOverride.Value;

        var main = _main;
        bool dayTime = !(main?.IsNight ?? false);
        bool solarEclipse = main?.WorldEvents?.IsSolarEclipse == true;

        MermanActive = MermanActiveForFluid(_bodyFluid);
        bool wolfAcc = Equipment.HasWolfAccessory;
        bool wantWerewolf = wolfAcc && !MermanActive && !dayTime;

        if (wantWerewolf)
            Buffs.ApplyBuff(WerewolfBuffId, WerewolfBuffDurationSeconds, log: false);
        else if (Buffs.HasBuff(WerewolfBuffId))
            Buffs.RemoveBuff(WerewolfBuffId);

        if (MermanActive)
            Buffs.ApplyBuff(MerfolkBuffId, MerfolkBuffDurationSeconds, log: false);

        Equipment.SetWorldTime(dayTime, solarEclipse);
        Equipment.SetTransformState(WerewolfActive, MermanActive);
    }

    /// <summary>Deterministic test hook: refresh state from current world time/equipment/fluid.</summary>
    public void RefreshCelestialAccessoryStateForTest() => RefreshCelestialAccessoryState();

    /// <summary>Deterministic test hook: sample a body fluid without a physics Move tick.</summary>
    public void SetBodyFluidForTest(int fluidType)
    {
        _bodyFluid = (FluidType)fluidType;
        RefreshCelestialAccessoryState();
    }

    /// <summary>Test hook for vanilla hidden accessory slots (hideWolf/hideMerman).</summary>
    public void SetAccessoryHiddenForTest(int index, bool hidden)
    {
        if (index < 0 || index >= Equipment.HiddenAccessories.Length) return;
        Equipment.HiddenAccessories[index] = hidden;
        RefreshCelestialAccessoryState();
    }

    private void TickCelestialAccessoryEffects() => RefreshCelestialAccessoryState();
}
