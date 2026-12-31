using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Psycho Knife (Item 3106) stealth mechanics (Player.cs 20896-20931):
/// - Only while selected: itemAnimation > 0 sets stealthTimer = 15 and raises stealth
///   +0.1/tick when stealth > 0; standing still with stealthTimer == 0 drains
///   -0.02/tick to 0; moving raises +0.1/tick while stealth > 0 (mount resets to 1);
///   stealth clamps at 1 and never rises again once it reaches 0.
/// - (1 - stealth) grants additive +300% melee damage, +30 melee crit (cap 100),
///   +100% melee knockback (Player.cs 36086-36087), -50% movement speed
///   (Player.cs 21612-21616) and -750 aggro.
/// - Landing a melee hit or taking damage resets stealth = 1.
/// </summary>
public partial class Player
{
    private float _psychoStealth = 1f;
    private int _psychoStealthTimer;

    public float PsychoStealth => _psychoStealth;
    public int PsychoStealthTimer => _psychoStealthTimer;
    public bool SelectedItemIsPsychoKnife => Inventory.SelectedItem?.ItemId == "PsychoKnife";
    public bool PsychoStealthDamageActive => SelectedItemIsPsychoKnife && _psychoStealth < 1f;
    /// <summary>Vanilla added term (1 - stealth) * 3 on Player.meleeDamage.</summary>
    public float PsychoStealthDamageBonus => (1f - _psychoStealth) * 3f;
    public float PsychoStealthDamageMultiplier => 1f + PsychoStealthDamageBonus;
    public int PsychoStealthBonusCrit => (int)((1f - _psychoStealth) * 30f);
    public float PsychoStealthKnockbackMultiplier => 1f + (1f - _psychoStealth);
    public float PsychoStealthMoveSpeedMultiplier => 1f - 0.5f * (1f - _psychoStealth);
    public int PsychoStealthAggroOffset => -(int)((1f - _psychoStealth) * 750f);

    public void SetPsychoStealthForTest(float value)
    {
        _psychoStealth = Mathf.Clamp(value, 0f, 1f);
        _psychoStealthTimer = 0;
    }

    public void SetPsychoStealthTimerForTest(int ticks) =>
        _psychoStealthTimer = Math.Max(0, ticks);

    public void ResetPsychoStealthOnHitOrHurt()
    {
        _psychoStealth = 1f;
        _psychoStealthTimer = 0;
    }

    public void AdvancePsychoKnifeStealthForTest(float deltaSeconds, bool usingItem, bool moving) =>
        StepPsychoKnifeStealth(deltaSeconds, usingItem, moving);

    internal void UpdatePsychoKnifeStealth(float deltaSeconds)
    {
        if (!SelectedItemIsPsychoKnife)
        {
            _psychoStealth = 1f;
            _psychoStealthTimer = 0;
            return;
        }
        bool usingItem = _swingTimer > 0f;
        bool moving = Mathf.Abs(Velocity.X) >= 0.1f || Mathf.Abs(Velocity.Y) >= 0.1f ||
            Mathf.Abs(Velocity.Z) >= 0.1f;
        StepPsychoKnifeStealth(deltaSeconds, usingItem, moving);
    }

    private void StepPsychoKnifeStealth(float deltaSeconds, bool usingItem, bool moving)
    {
        if (deltaSeconds <= 0f) return;
        // Physics runs at 60 ticks/s (vanilla per-tick state machine). Run whole ticks
        // so multi-tick test advances match vanilla exactly.
        int ticks = Mathf.Max(1, Mathf.RoundToInt(deltaSeconds * 60f));
        for (int i = 0; i < ticks; i++)
            StepPsychoKnifeStealthTick(usingItem, moving);
    }

    private void StepPsychoKnifeStealthTick(bool usingItem, bool moving)
    {
        if (usingItem)
        {
            _psychoStealthTimer = 15;
            if (_psychoStealth > 0f)
                _psychoStealth += 0.1f;
        }
        else if (!moving)
        {
            if (_psychoStealthTimer == 0 && _psychoStealth > 0f)
            {
                _psychoStealth -= 0.02f;
                if (_psychoStealth <= 0f)
                    _psychoStealth = 0f;
            }
        }
        else
        {
            if (_psychoStealth > 0f)
                _psychoStealth += 0.1f;
            if (SpecialEquip?.IsMounted == true)
                _psychoStealth = 1f;
        }
        if (_psychoStealth > 1f)
            _psychoStealth = 1f;
        if (_psychoStealthTimer > 0)
            _psychoStealthTimer--;
    }
}
