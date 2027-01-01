using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Shrimpy Truffle / MountID 12 Cute Fishron:
/// - Mount.Initialize: runSpeed 2, dashSpeed 1, acceleration 0.2, jumpSpeed 3,
///   flightTimeMax/fatigueMax 320, usesHover, fallDamage 0, blockExtraJumps,
///   23-frame Mount_CuteFishron1 sprite (82x78 per frame).
/// - Player.MountFishronSpecial: active when Health <= half, wet in water (lava/honey
///   do not count), raining in an exposed/wind place, or the special counter is > 0.
///   Mount.UpdateEffects case 12 refreshes the counter for 60 ticks at <= half life and
///   420 ticks when wet or in rain; Player.Update decays it by 1/tick.
/// - While special: +15% melee/ranged/magic/summon damage and full run/accel speed.
///   While not special: run speed and acceleration are halved, no damage bonus.
/// 3D mapping: BodyFluid Water/Shimmer maps to vanilla wet (Lava/Honey do not);
/// raining + SurfaceAtmospherics + OutsideWeatherEffectIntensity > 0 maps to
/// WorldGen.InAPlaceWithWind; hover uses the shared 3D hover/fuel system with half
/// vertical acceleration while not special.
/// </summary>
public partial class SpecialEquipmentController
{
    public const float CuteFishronSpecialDamageBonus = 0.15f;
    public const float CuteFishronLowHealthCounterTicks = 60f;
    public const float CuteFishronWetRainCounterTicks = 420f;
    public const int CuteFishronMountId = 12;

    private Hd2dSprite? _cuteFishronMountSprite;
    private OmniLight3D? _cuteFishronMountLight;

    public bool IsCuteFishronMount => IsMounted && ActiveMountKind == "CuteFishron";
    public bool CuteFishronMountVisible => _cuteFishronMountSprite != null && _cuteFishronMountSprite.Visible;
    public string CuteFishronMountSpriteName => _cuteFishronMountSprite?.SpriteName ?? string.Empty;
    public int CuteFishronMountFrameCount => _cuteFishronMountSprite?.TotalFrames ?? 23;
    public float CuteFishronSpecialCounter { get; private set; }
    public float CuteFishronMountLightEnergy => _cuteFishronMountLight?.LightEnergy ?? 0f;
    public bool IsCuteFishronSpecial
    {
        get
        {
            if (!IsCuteFishronMount || Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead)
                return false;
            if (Player.Health <= Player.EffectiveMaxHealth / 2)
                return true;
            if (CuteFishronWetForSpecial() || CuteFishronRainForSpecial())
                return true;
            return CuteFishronSpecialCounter > 0f;
        }
    }

    private void SetupCuteFishronMount()
    {
        _cuteFishronMountSprite = CreateMoonMountSprite("CuteFishronMount",
            "Mount_CuteFishron1", 23, 78f, 12f);
        _cuteFishronMountLight = new OmniLight3D
        {
            Name = "CuteFishronMountLight",
            LightColor = new Color(0.35f, 0.75f, 1f),
            LightEnergy = 0f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        _cuteFishronMountSprite.AddChild(_cuteFishronMountLight);
        AddChild(_cuteFishronMountSprite);
    }

    private bool CuteFishronWetForSpecial()
    {
        FluidType fluid = Player?.BodyFluid ?? FluidType.None;
        // Vanilla MountFishronSpecial ignores lava/honey wetness; water and shimmer count.
        return fluid is FluidType.Water or FluidType.Shimmer;
    }

    private bool CuteFishronRainForSpecial()
    {
        var events = Player?.MainScene?.WorldEvents;
        if (events == null || !events.IsRaining) return false;
        // Vanilla WorldGen.InAPlaceWithWind: exposed to the surface/weather, not sheltered.
        return events.SurfaceAtmospherics && events.OutsideWeatherEffectIntensity > 0.01f;
    }

    public void UpdateCuteFishronMount(float dt)
    {
        if (dt < 0f) return;
        float ticks = dt * 60f;
        if (CuteFishronSpecialCounter > 0f)
            CuteFishronSpecialCounter = Mathf.Max(0f, CuteFishronSpecialCounter - ticks);
        if (IsCuteFishronMount && Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
        {
            if (Player.Health <= Player.EffectiveMaxHealth / 2)
                CuteFishronSpecialCounter = CuteFishronLowHealthCounterTicks;
            if (CuteFishronWetForSpecial() || CuteFishronRainForSpecial())
                CuteFishronSpecialCounter = CuteFishronWetRainCounterTicks;
        }
        if (_cuteFishronMountLight != null && GodotObject.IsInstanceValid(_cuteFishronMountLight))
            _cuteFishronMountLight.LightEnergy = IsCuteFishronMount && IsCuteFishronSpecial ? 1.2f : 0f;
    }

    public void AdvanceCuteFishronMountTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            UpdateCuteFishronMount(1f / 60f);
    }

    public void ResetCuteFishronSpecialCounterForTest()
    {
        CuteFishronSpecialCounter = 0f;
        UpdateCuteFishronMount(0f);
    }
}
