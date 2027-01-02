using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Small missing vanilla 1.4.6.2 consumables, accessories and toy projectiles:
/// - Bottled Honey (Item 1134): healLife 80, Honey buff 48 for 900 ticks (15 s),
///   potion=true -> Potion Sickness 60 s, Item_3.
/// - Encumbering Stone (4346) / Uncumbering Stone (5391): holding 4346 anywhere in
///   the main inventory sets preventAllItemPickups (except vanilla
///   ItemID.Sets.IgnoresEncumberingStone items); right-click toggles 4346 &lt;-&gt; 5391.
/// - Paper Airplane / White Paper Airplane (4343/4344): Projectile 761/762 AI_159.
/// - Release Doves (4682): Projectile 851 AI_166.
/// - Football (4743): Projectile 861 bounce/roll.
/// </summary>
public partial class Player
{
    public const int BottledHoneyHealAmount = 80;
    public const float BottledHoneyHoneySeconds = 900f / 60f;
    public const float BottledHoneyPotionSicknessSeconds = 60f;
    public const int PaperAirplaneUseTimeTicks = 17;
    public const int ReleaseDovesUseTimeTicks = 25;
    public const int FootballUseTimeTicks = 15;

    public int BottledHoneyUsesForTest { get; private set; }
    public int ToyProjectileThrowsForTest { get; private set; }
    public int EncumberingStoneTogglesForTest { get; private set; }

    public bool PreventAllItemPickups => Inventory.HasItem("EncumberingStone", 1);

    public static bool IgnoresEncumberingStone(string? itemId) => itemId is
        "Heart" or "Star" or "CandyApple" or "SoulCake" or "CandyCane" or
        "SugarPlum" or "NebulaPickup1" or "NebulaPickup2" or "NebulaPickup3" or
        "ManaCloakStar";

    public bool CanAcceptItemFromWorld(string? itemId) =>
        !PreventAllItemPickups || IgnoresEncumberingStone(itemId);

    public bool ToggleEncumberingStoneSelected()
    {
        var stack = Inventory.SelectedItem;
        if (stack == null || stack.IsEmpty) return false;
        string next = stack.ItemId switch
        {
            "EncumberingStone" => "UncumberingStone",
            "UncumberingStone" => "EncumberingStone",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(next)) return false;
        stack.ItemId = next;
        EncumberingStoneTogglesForTest++;
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return true;
    }

    public void ApplyBottledHoneyEffect()
    {
        Health = Math.Min(EffectiveMaxHealth, Health + BottledHoneyHealAmount);
        ApplyBuff("Honey", BottledHoneyHoneySeconds);
        ApplyBuff("PotionSickness", BottledHoneyPotionSicknessSeconds);
    }

    private bool TryUseBottledHoney()
    {
        if (Buffs.HasBuff("PotionSickness")) return false;
        ApplyBottledHoneyEffect();
        PlayItemUseOrSound("BottledHoney", "Item_3");
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
        BottledHoneyUsesForTest++;
        return true;
    }

    private Vector3 ToyThrowForward()
    {
        Vector3 forward = _camera3D != null
            ? -_camera3D.GlobalBasis.Z.Normalized()
            : -GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
        return forward;
    }

    private bool TryThrowPaperAirplane(string itemId)
    {
        if (_main == null || !Inventory.HasItem(itemId, 1)) return false;
        Vector3 forward = ToyThrowForward();
        Vector3 origin = (_camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up) + forward * 0.8f;
        var plane = new PaperAirplaneProjectile
        {
            Name = itemId + "Projectile",
            OwnerPlayer = this,
            SpriteName = itemId == "PaperAirplaneB" ? "Projectile_762" : "Projectile_761",
            SourceItemId = itemId,
            Damage = 4,
            CritChance = RangedCritChance + SelectedItemPrefixCritBonus,
            Knockback = ApplySelectedPrefixKnockback(2f),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
        };
        plane.Configure(forward * (5f * PaperAirplaneProjectile.VelocityScale), forward);
        _main.AddChild(plane);
        plane.GlobalPosition = origin;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, PaperAirplaneUseTimeTicks / 60f);
        _swingDuration = PaperAirplaneUseTimeTicks / 60f;
        _swingTimer = _swingDuration;
        ToyProjectileThrowsForTest++;
        PlayItemUseOrSound(itemId, "Item_1");
        return true;
    }

    private bool TryThrowReleaseDoves()
    {
        if (_main == null || !Inventory.HasItem("ReleaseDoves", 1)) return false;
        Vector3 forward = ToyThrowForward();
        Vector3 origin = (_camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up) + forward * 0.8f;
        var doves = new ReleaseDovesProjectile
        {
            Name = "ReleaseDovesProjectile",
            OwnerPlayer = this,
            Velocity = forward * (4f * ReleaseDovesProjectile.VelocityScale),
        };
        _main.AddChild(doves);
        doves.GlobalPosition = origin;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, ReleaseDovesUseTimeTicks / 60f);
        _swingDuration = ReleaseDovesUseTimeTicks / 60f;
        _swingTimer = _swingDuration;
        ToyProjectileThrowsForTest++;
        PlayItemUseOrSound("ReleaseDoves", "Item_1");
        return true;
    }

    private bool TryThrowFootball()
    {
        if (_main == null || !Inventory.HasItem("Football", 1)) return false;
        Vector3 forward = ToyThrowForward();
        Vector3 origin = (_camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up) + forward * 0.8f;
        var football = new FootballProjectile
        {
            Name = "FootballProjectile",
            OwnerPlayer = this,
        };
        football.Configure(forward * (11f * FootballProjectile.VelocityScale));
        _main.AddChild(football);
        football.GlobalPosition = origin;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, FootballUseTimeTicks / 60f);
        _swingDuration = FootballUseTimeTicks / 60f;
        _swingTimer = _swingDuration;
        ToyProjectileThrowsForTest++;
        PlayItemUseOrSound("Football", "Item_1");
        return true;
    }
}
