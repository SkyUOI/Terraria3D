using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 movement boots and ice skates:
/// - Hermes/Flurry/Sailfish/Spectre/Fairy/SandBoots/HellfireTreads: accRunSpeed = 6 px/tick.
/// - Lightning/Frostspark/Terraspark: accRunSpeed = 6.75 px/tick (+8% moveSpeed on items).
/// - RocketBoots (128): rocketBoots=1; Spectre/Lightning/Fairy=2; Frostspark=3; Terraspark=4;
///   HellfireTreads=5. Fuel 7 bursts, 10-tick burst delay, 30/15-tick particle delay,
///   Item_13 (RocketBoots/HellfireTreads) or Item_24 (other boots) sound.
/// - AmphibianBoots: accRunSpeed 6, autoJump, jumpSpeedBoost +1.6 px/tick, extraFall +10.
/// - FrogLeg (2423) / FrogFlipper (3994): autoJump, jumpSpeedBoost +1.6, extraFall +10;
///   FrogFlipper also grants accFlipper via Player.HasFlipperSwim.
/// - ShinyRedBalloon (159) / BalloonPufferfish (3225): jumpBoost (height max 20 ticks,
///   jumpSpeed max 6.51 px/tick in UpdateJumpHeight).
/// - IceSkates/FrostsparkBoots/TerrasparkBoots/ArcticDivingGear: iceSkate.
/// - SandBoots (Dunerider Boots): desertBoots; 1.75x sand max/acc/slowdown.
/// - Ice floor (TileID.Sets.IceSkateSlippery): 0.7 accel, 0.1 slowdown; iceSkate gives
///   0.7*3.5 accel and 1.25x maxRunSpeed. FrozenSlimeBlock: 0.6 accel, no slowdown;
///   iceSkate gives 0.6*3.5 accel and 1.25x maxRunSpeed.
/// </summary>
public partial class Player
{
    public enum BootRunVisual
    {
        None,
        Sail,
        Flurry,
        Sand,
        Fairy,
        Hellfire,
    }

    public readonly record struct BootLoadout(
        float AccRunSpeedPx,
        int RocketBootsType,
        bool AutoJump,
        float JumpSpeedBoostPx,
        int ExtraFallBlocks,
        bool IceSkate,
        bool DesertBoots,
        BootRunVisual Visual,
        bool JumpBoost);

    public const int RocketBootsMaxFuel = 7;
    public const int RocketBootsBurstDelayTicks = 10;
    public const float BootRunSpeedPxPerTick = 6f;
    public const float BootRunSpeedTier2PxPerTick = 6.75f;
    public const float AmphibianJumpSpeedBoostPx = 1.6f;
    public const int AmphibianExtraFallBlocks = 10;
    public const float SandBootsSpeedFactor = 1.75f;
    public const float IceSkateMaxSpeedFactor = 1.25f;

    private int _rocketTime;
    private int _rocketDelay;
    private int _rocketDelay2;
    private int _rocketSoundDelay;
    private bool _canRocket;
    private bool _rocketRelease;

    public int RocketTimeTicks => _rocketTime;
    public int RocketDelayTicks => _rocketDelay;
    public int RocketDelay2Ticks => _rocketDelay2;
    public int RocketSoundDelayTicks => _rocketSoundDelay;
    public bool CanRocketForTest => _canRocket;
    public bool RocketReleaseForTest => _rocketRelease;

    public BootLoadout ResolveBootLoadout()
    {
        float accRun = PlayerMovementRules.DefaultMaxRunSpeedPxPerTick;
        int rocketType = 0;
        bool autoJump = false;
        float jumpBoost = 0f;
        int extraFall = 0;
        bool iceSkate = false;
        bool desertBoots = false;
        bool jumpBoostFlag = false;
        BootRunVisual visual = BootRunVisual.None;
        foreach (var stack in Equipment.EnumerateActiveAccessories())
        {
            if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            switch (stack.ItemId)
            {
                case "HermesBoots":
                    accRun = BootRunSpeedPxPerTick;
                    visual = BootRunVisual.None;
                    break;
                case "FlurryBoots":
                    accRun = BootRunSpeedPxPerTick;
                    visual = BootRunVisual.Flurry;
                    break;
                case "SailfishBoots":
                    accRun = BootRunSpeedPxPerTick;
                    visual = BootRunVisual.Sail;
                    break;
                case "SpectreBoots":
                    accRun = BootRunSpeedPxPerTick;
                    rocketType = 2;
                    visual = BootRunVisual.None;
                    break;
                case "RocketBoots":
                    rocketType = 1;
                    visual = BootRunVisual.None;
                    break;
                case "LightningBoots":
                    accRun = BootRunSpeedTier2PxPerTick;
                    rocketType = 2;
                    visual = BootRunVisual.None;
                    break;
                case "FrostsparkBoots":
                    accRun = BootRunSpeedTier2PxPerTick;
                    rocketType = 3;
                    iceSkate = true;
                    visual = BootRunVisual.None;
                    break;
                case "TerrasparkBoots":
                    accRun = BootRunSpeedTier2PxPerTick;
                    rocketType = 4;
                    iceSkate = true;
                    visual = BootRunVisual.None;
                    break;
                case "HellfireTreads":
                    accRun = BootRunSpeedPxPerTick;
                    rocketType = 5;
                    visual = BootRunVisual.Hellfire;
                    break;
                case "FairyBoots":
                    accRun = BootRunSpeedPxPerTick;
                    rocketType = 2;
                    visual = BootRunVisual.Fairy;
                    break;
                case "AmphibianBoots":
                case "FrogLeg":
                case "FrogFlipper":
                    // Vanilla UpdateEquips case 3990/2423/3994: autoJump, +1.6 jumpSpeed,
                    // +10 extraFall. FrogFlipper's accFlipper is in Player.HasFlipperSwim.
                    if (stack.ItemId == "AmphibianBoots")
                    {
                        accRun = BootRunSpeedPxPerTick;
                        visual = BootRunVisual.Sail;
                    }
                    autoJump = true;
                    jumpBoost += AmphibianJumpSpeedBoostPx;
                    extraFall += AmphibianExtraFallBlocks;
                    break;
                case "ShinyRedBalloon":
                case "BalloonPufferfish":
                case "CloudinaBalloon":
                case "BlizzardinaBalloon":
                case "SandstorminaBalloon":
                case "FartInABalloon":
                case "BundleofBalloons":
                case "SharkronBalloon":
                case "HoneyBalloon":
                case "BlueHorseshoeBalloon":
                case "WhiteHorseshoeBalloon":
                case "YellowHorseshoeBalloon":
                case "BalloonHorseshoeFart":
                case "BalloonHorseshoeHoney":
                case "BalloonHorseshoeSharkron":
                case "HorseshoeBundle":
                    jumpBoostFlag = true;
                    break;
                case "SandBoots":
                    accRun = BootRunSpeedPxPerTick;
                    desertBoots = true;
                    visual = BootRunVisual.Sand;
                    break;
                case "IceSkates":
                case "ArcticDivingGear":
                    iceSkate = true;
                    break;
            }
        }
        return new BootLoadout(accRun, rocketType, autoJump, jumpBoost, extraFall,
            iceSkate, desertBoots, visual, jumpBoostFlag);
    }

    public float BootAccRunSpeedPx => ResolveBootLoadout().AccRunSpeedPx;
    public int RocketBootsType => ResolveBootLoadout().RocketBootsType;
    public bool BootAutoJumpActive => ResolveBootLoadout().AutoJump;
    public float BootJumpSpeedBoostPx => ResolveBootLoadout().JumpSpeedBoostPx;
    public int BootExtraFallBlocks => ResolveBootLoadout().ExtraFallBlocks;
    public bool IceSkateActive => ResolveBootLoadout().IceSkate;
    public bool DesertBootsActive => ResolveBootLoadout().DesertBoots;
    public int BootRunVisualKind => (int)ResolveBootLoadout().Visual;
    /// <summary>Vanilla jumpBoost (Shiny Red Balloon 159 / Balloon Pufferfish 3225).</summary>
    public bool BootJumpBoostActive => ResolveBootLoadout().JumpBoost;

    /// <summary>
    /// Vanilla accRunSpeed after strongestMoveSpeedDebuff, Vortex stealth 0.3x and
    /// Frozen cc; positive moveSpeed bonuses do not scale accRunSpeed.
    /// </summary>
    public float AccRunSpeedPixelsPerTick
    {
        get
        {
            if (HasBuff("Frozen")) return 0f;
            float speed = BootAccRunSpeedPx * StrongestMoveSpeedDebuff;
            if (Equipment.HasVortexSet && VortexStealthActive) speed *= 0.3f;
            return speed;
        }
    }

    /// <summary>Vanilla TileID.Sets.IceSkateSlippery {161,162,127,163,164,200,659}.</summary>
    public static bool IsIceSkateSlipperyTile(int tileId) =>
        tileId is 161 or 162 or 127 or 163 or 164 or 200 or 659;

    /// <summary>Vanilla TileID.Sets.Conversion Sand/Sandstone/HardenedSand.</summary>
    public static bool IsSandTileForBoots(int tileId) =>
        tileId is 53 or 112 or 116 or 234 or
            397 or 398 or 402 or 399 or
            396 or 400 or 403 or 401;

    private string GetStandingFloorBlockForBoots()
    {
        if (_main?.Terrain == null) return string.Empty;
        float gravitySign = GravityDirection;
        Vector3 probe = GlobalPosition -
            Vector3.Up * ((GetFeetOffsetY() + 0.06f) * gravitySign);
        Vector3 local = _main.Terrain.ToLocal(probe);
        var cell = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int model = _main.GetVoxelModel(cell);
        return model <= 0 ? string.Empty : Blocks.Id(model);
    }

    /// <summary>3D mapping: radial capsule-center probe one cell into the floor below the feet.</summary>
    public string StandingFloorBlockForBootsForTest =>
        GetStandingFloorBlockForBoots();

    private static int FloorTileIdForBoots(string blockId)
    {
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return -1;
        return Blocks.TileId(blockId);
    }

    /// <summary>
    /// Vanilla Player.Update rocketBoots block (Player.cs 21812-21876). Called after
    /// JumpMovement and before gravity, matching vanilla update order.
    /// </summary>
    private void UpdateRocketBoots(ref Vector3 velocity, bool jumpHeld, bool jumpStarted,
        float jumpSpeedWorld)
    {
        if (IsDead)
        {
            ResetRocketBootsState();
            return;
        }
        if (IsIncapacitated)
        {
            _rocketDelay = 0;
            _canRocket = false;
            return;
        }
        int rocketType = RocketBootsType;
        if (rocketType == 0)
        {
            ResetRocketBootsState();
            return;
        }
        if (Equipment.HasSoaringInsignia)
            _rocketTime = RocketBootsMaxFuel;

        if (jumpStarted)
        {
            _canRocket = false;
            _rocketRelease = false;
        }
        if (!jumpHeld)
            _rocketRelease = true;

        float gravitySign = GravityDirection;
        float vyUp = velocity.Y * gravitySign;
        if (Mathf.Abs(vyUp) > 0.0001f && vyUp < jumpSpeedWorld)
            _canRocket = true;

        if (Mathf.Abs(vyUp) <= 0.0001f)
            _rocketTime = RocketBootsMaxFuel;

        // Vanilla rocket boots burst is skipped while wings still have wingTime (the
        // remaining rocketTime is converted to wingTime by the wing update instead).
        bool wingsStillFlying = WingTimeMax > 0 && _wingTime > 0f;
        if (_rocketDelay == 0 && _canRocket && _rocketRelease && jumpHeld &&
            !wingsStillFlying)
        {
            if (_rocketTime > 0)
            {
                _rocketTime--;
                _rocketDelay = RocketBootsBurstDelayTicks;
                if (_rocketDelay2 <= 0)
                    _rocketDelay2 = rocketType == 1 ? 30 : 15;
                if (_rocketSoundDelay <= 0)
                {
                    _rocketSoundDelay = rocketType is 1 or 5 ? 30 : 15;
                    SoundManager.PlayLegacyNamedCue(
                        rocketType is 1 or 5 ? "Item_13" : "Item_24", GlobalPosition);
                }
            }
            else
            {
                _canRocket = false;
            }
        }

        if (_rocketSoundDelay > 0) _rocketSoundDelay--;
        if (_rocketDelay2 > 0) _rocketDelay2--;

        if (_rocketDelay > 0)
        {
            _rocketDelay--;
            // Vanilla thrust values are in px/tick (upward relative to gravity).
            float jumpSpeedPx = jumpSpeedWorld / PlayerMovementRules.PxPerTickToWorldPerSec;
            float vyUpPx = vyUp / PlayerMovementRules.PxPerTickToWorldPerSec;
            vyUpPx += 0.1f;
            if (vyUpPx < 0f)
                vyUpPx += 0.5f;
            else if (vyUpPx < jumpSpeedPx * 0.5f)
                vyUpPx += 0.1f;
            if (vyUpPx > jumpSpeedPx * 1.5f)
                vyUpPx = jumpSpeedPx * 1.5f;
            velocity.Y = vyUpPx * PlayerMovementRules.PxPerTickToWorldPerSec * gravitySign;
        }
    }

    private void ResetRocketBootsState()
    {
        _rocketTime = 0;
        _rocketDelay = 0;
        _rocketDelay2 = 0;
        _rocketSoundDelay = 0;
        _canRocket = false;
        _rocketRelease = false;
    }

    public void ResetBootsStateForTest() => ResetRocketBootsState();

    public void SetRocketBootsStateForTest(int rocketTime, int rocketDelay, bool canRocket, bool rocketRelease)
    {
        _rocketTime = Math.Clamp(rocketTime, 0, RocketBootsMaxFuel);
        _rocketDelay = Math.Max(0, rocketDelay);
        _canRocket = canRocket;
        _rocketRelease = rocketRelease;
    }

    /// <summary>Deterministic one-tick (60 Hz) rocket boots step for gdUnit tests.</summary>
    public Vector3 ApplyRocketBootsFlightForTest(Vector3 velocity, bool jumpHeld, bool jumpStarted,
        float jumpSpeedWorld)
    {
        UpdateRocketBoots(ref velocity, jumpHeld, jumpStarted, jumpSpeedWorld);
        return velocity;
    }
}
