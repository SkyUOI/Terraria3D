using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 horseshoes and double-jump balloon/bottle accessories:
/// - noFallDmg (Player.Update fall check line 20592): LuckyHorseshoe 158, ObsidianHorseshoe 396,
///   Blue/White/Yellow horseshoe balloons 1250-1252, BalloonHorseshoeFart/Honey/Sharkron 3250-3252,
///   HorseshoeBundle 5331. Stoned falls remain unaffected (vanilla stoned branch).
/// - hasLuck_LuckyHorseshoe: +0.05 equipment luck (one boolean, all horseshoe variants).
/// - Double jump options with vanilla JumpMovement priority Sandstorm > Blizzard > Fart >
///   Sail > Cloud and height factors 3.0 / 1.5 / 2.0 / 1.25 / 0.75.
/// - RefreshDoubleJumps resets all option flags while resting on the ground.
/// </summary>
public partial class Player
{
    public const float SandstormDoubleJumpHeightFactor = 3f;
    public const float BlizzardDoubleJumpHeightFactor = 1.5f;
    public const float FartDoubleJumpHeightFactor = 2f;
    public const float SailDoubleJumpHeightFactor = 1.25f;
    public const float CloudDoubleJumpHeightFactor = PlayerMovementRules.CloudDoubleJumpHeightFactor;

    private bool _canDoubleJumpSandstorm;
    private bool _canDoubleJumpBlizzard;
    private bool _canDoubleJumpFart;
    private bool _canDoubleJumpSail;

    public bool HasCloudDoubleJumpOption =>
        Equipment.HasAccessory("CloudInABottle") ||
        Equipment.HasAccessory("CloudinaBalloon") ||
        Equipment.HasAccessory("BlueHorseshoeBalloon") ||
        Equipment.HasAccessory("BundleofBalloons") ||
        Equipment.HasAccessory("HorseshoeBundle");

    public bool HasSandstormDoubleJumpOption =>
        Equipment.HasAccessory("SandstorminaBottle") ||
        Equipment.HasAccessory("SandstorminaBalloon") ||
        Equipment.HasAccessory("BundleofBalloons") ||
        Equipment.HasAccessory("YellowHorseshoeBalloon") ||
        Equipment.HasAccessory("HorseshoeBundle");

    public bool HasBlizzardDoubleJumpOption =>
        Equipment.HasAccessory("BlizzardinaBottle") ||
        Equipment.HasAccessory("BlizzardinaBalloon") ||
        Equipment.HasAccessory("BundleofBalloons") ||
        Equipment.HasAccessory("WhiteHorseshoeBalloon") ||
        Equipment.HasAccessory("HorseshoeBundle");

    public bool HasFartDoubleJumpOption =>
        Equipment.HasAccessory("FartinaJar") ||
        Equipment.HasAccessory("FartInABalloon") ||
        Equipment.HasAccessory("BalloonHorseshoeFart");

    public bool HasSailDoubleJumpOption =>
        Equipment.HasAccessory("TsunamiInABottle") ||
        Equipment.HasAccessory("SharkronBalloon") ||
        Equipment.HasAccessory("BalloonHorseshoeSharkron");

    public bool NoFallDamageActive =>
        Equipment.HasWingAccessory ||
        Equipment.HasAccessory("LuckyHorseshoe") ||
        Equipment.HasAccessory("ObsidianHorseshoe") ||
        Equipment.HasAccessory("BlueHorseshoeBalloon") ||
        Equipment.HasAccessory("WhiteHorseshoeBalloon") ||
        Equipment.HasAccessory("YellowHorseshoeBalloon") ||
        Equipment.HasAccessory("BalloonHorseshoeFart") ||
        Equipment.HasAccessory("BalloonHorseshoeHoney") ||
        Equipment.HasAccessory("BalloonHorseshoeSharkron") ||
        Equipment.HasAccessory("HorseshoeBundle");

    public bool HasLuckyHorseshoeEffect =>
        Equipment.HasAccessory("LuckyHorseshoe") ||
        Equipment.HasAccessory("ObsidianHorseshoe") ||
        Equipment.HasAccessory("BlueHorseshoeBalloon") ||
        Equipment.HasAccessory("WhiteHorseshoeBalloon") ||
        Equipment.HasAccessory("YellowHorseshoeBalloon") ||
        Equipment.HasAccessory("BalloonHorseshoeFart") ||
        Equipment.HasAccessory("BalloonHorseshoeHoney") ||
        Equipment.HasAccessory("BalloonHorseshoeSharkron") ||
        Equipment.HasAccessory("HorseshoeBundle");

    public bool CanDoubleJumpCloudForTest => _canDoubleJump;
    public bool CanDoubleJumpSandstormForTest => _canDoubleJumpSandstorm;
    public bool CanDoubleJumpBlizzardForTest => _canDoubleJumpBlizzard;
    public bool CanDoubleJumpFartForTest => _canDoubleJumpFart;
    public bool CanDoubleJumpSailForTest => _canDoubleJumpSail;

    /// <summary>Vanilla RefreshDoubleJumps: refill every available option while grounded.</summary>
    private void RefreshDoubleJumpOptions()
    {
        bool blocked = SpecialEquip?.MountBlocksExtraJumps == true;
        _canDoubleJump = !blocked && HasCloudDoubleJumpOption;
        _canDoubleJumpSandstorm = !blocked && HasSandstormDoubleJumpOption;
        _canDoubleJumpBlizzard = !blocked && HasBlizzardDoubleJumpOption;
        _canDoubleJumpFart = !blocked && HasFartDoubleJumpOption;
        _canDoubleJumpSail = !blocked && HasSailDoubleJumpOption;
    }

    /// <summary>
    /// Consume the highest-priority available vanilla double jump option
    /// (Sandstorm > Blizzard > Fart > Sail > Cloud) and return its height factor.
    /// </summary>
    private bool TryConsumeDoubleJumpOption(out float heightFactor)
    {
        heightFactor = 0f;
        if (SpecialEquip?.MountBlocksExtraJumps == true) return false;
        if (_canDoubleJumpSandstorm)
        {
            _canDoubleJumpSandstorm = false;
            heightFactor = SandstormDoubleJumpHeightFactor;
            return true;
        }
        if (_canDoubleJumpBlizzard)
        {
            _canDoubleJumpBlizzard = false;
            heightFactor = BlizzardDoubleJumpHeightFactor;
            return true;
        }
        if (_canDoubleJumpFart)
        {
            _canDoubleJumpFart = false;
            heightFactor = FartDoubleJumpHeightFactor;
            return true;
        }
        if (_canDoubleJumpSail)
        {
            _canDoubleJumpSail = false;
            heightFactor = SailDoubleJumpHeightFactor;
            return true;
        }
        if (_canDoubleJump)
        {
            _canDoubleJump = false;
            heightFactor = CloudDoubleJumpHeightFactor;
            return true;
        }
        return false;
    }

    public int RemainingDoubleJumpOptionsForTest =>
        (_canDoubleJump ? 1 : 0) + (_canDoubleJumpSandstorm ? 1 : 0) +
        (_canDoubleJumpBlizzard ? 1 : 0) + (_canDoubleJumpFart ? 1 : 0) +
        (_canDoubleJumpSail ? 1 : 0);

    public void RefreshDoubleJumpOptionsForTest() => RefreshDoubleJumpOptions();

    /// <summary>Returns the chosen vanilla height factor or 0 when no option remains.</summary>
    public float ConsumeDoubleJumpOptionForTest() =>
        TryConsumeDoubleJumpOption(out float factor) ? factor : 0f;

    public void ClearDoubleJumpOptionsForTest()
    {
        _canDoubleJump = false;
        _canDoubleJumpSandstorm = false;
        _canDoubleJumpBlizzard = false;
        _canDoubleJumpFart = false;
        _canDoubleJumpSail = false;
    }
}
