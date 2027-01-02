using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 glowstick consumables:
/// - Glowstick (282) -> 50, Sticky Glowstick (286) -> 53, Spelunker Glowstick (3002) -> 473,
///   Bouncy Glowstick (3112) -> 515, Fairy Glowstick (4776) -> 870, Rainbow Glowstick (5643) -> 1089.
/// All use useStyle 1, shootSpeed 6, useTime/useAnimation 15, consumable, noMelee, holdStyle 1,
/// UseSound Item_1. Projectile default timeLeft 3600 is multiplied by 5 (18000) except
/// Spelunker Glowstick (*2 = 7200). Held glowsticks emit the vanilla hand light; Spelunker
/// also invokes SpelunkerProjectileHelper every 10 ticks.
/// </summary>
public partial class Player
{
    private sealed class GlowstickItemSpec
    {
        public int ProjectileType;
        public string SpriteName = string.Empty;
        public int SpriteFrames = 1;
        public int LifetimeTicks = 18000;
        public float SpeedPxPerTick = 6f;
        public float UseTimeTicks = 15f;
        public Color LightColor = new(1f, 1f, 1f);
        public bool Rainbow;
    }

    private static readonly Dictionary<string, GlowstickItemSpec> Glowsticks = new()
    {
        ["Glowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 50,
            SpriteName = "Projectile_50",
            SpriteFrames = 1,
            LifetimeTicks = 18000,
            LightColor = new Color(0.70f, 1.00f, 0.80f),
        },
        ["StickyGlowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 53,
            SpriteName = "Projectile_53",
            SpriteFrames = 1,
            LifetimeTicks = 18000,
            LightColor = new Color(0.70f, 0.80f, 1.00f),
        },
        ["SpelunkerGlowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 473,
            SpriteName = "Projectile_473",
            SpriteFrames = 1,
            LifetimeTicks = 7200,
            LightColor = new Color(1.05f, 0.95f, 0.55f),
        },
        ["BouncyGlowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 515,
            SpriteName = "Projectile_515",
            SpriteFrames = 1,
            LifetimeTicks = 18000,
            LightColor = new Color(1.00f, 0.60f, 0.85f),
        },
        ["FairyGlowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 870,
            SpriteName = "Projectile_870",
            SpriteFrames = 4,
            LifetimeTicks = 18000,
            LightColor = new Color(0.90f, 0.35f, 1.00f),
        },
        ["RainbowGlowstick"] = new GlowstickItemSpec
        {
            ProjectileType = 1089,
            SpriteName = "Projectile_1089",
            SpriteFrames = 1,
            LifetimeTicks = 18000,
            LightColor = new Color(1.00f, 1.00f, 1.00f),
            Rainbow = true,
        },
    };

    private OmniLight3D? _handGlowstickLight;
    private float _heldSpelunkerTimer;

    public int GlowstickThrowsForTest { get; private set; }
    public int HeldSpelunkerSparklesForTest { get; private set; }
    public bool GlowstickHeldLightVisible => _handGlowstickLight?.Visible == true;
    public Color GlowstickHeldLightColor => _handGlowstickLight?.LightColor ?? new Color(0, 0, 0, 0);

    public void ResetGlowsticksForTest()
    {
        GlowstickThrowsForTest = 0;
        HeldSpelunkerSparklesForTest = 0;
        _heldSpelunkerTimer = 0f;
    }

    public void SetSpelunkerRollOverrideForTest(int value) =>
        GlowstickProjectile.SpelunkerRollOverrideForTest = value;

    private void SetupHeldGlowstickLight()
    {
        _handGlowstickLight = new OmniLight3D
        {
            Name = "HandGlowstickLight",
            Position = new Vector3(0.18f, 0.55f, -0.12f),
            LightColor = new Color(0.7f, 1f, 0.8f),
            LightEnergy = 2.2f,
            OmniRange = 8.5f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_handGlowstickLight);
    }

    private void UpdateHeldGlowstickVisual(string itemId, float delta)
    {
        GlowstickItemSpec? spec = null;
        bool isGlowstick = !string.IsNullOrEmpty(itemId) &&
            Glowsticks.TryGetValue(itemId, out spec);
        if (_handGlowstickLight != null)
        {
            _handGlowstickLight.Visible = isGlowstick;
            if (isGlowstick && spec != null)
            {
                Color color = spec.Rainbow
                    ? ItemRarity.DiscoColor(Time.GetTicksMsec() / 1000.0)
                    : spec.LightColor;
                _handGlowstickLight.LightColor = ClampGlowstickLightColor(color);
            }
        }

        if (isGlowstick && spec != null && spec.ProjectileType == 473)
        {
            _heldSpelunkerTimer += Mathf.Max(0f, delta * 60f);
            int guard = 0;
            while (_heldSpelunkerTimer >= 9.99f && guard++ < 4)
            {
                _heldSpelunkerTimer -= 10f;
                HeldSpelunkerSparklesForTest += GlowstickProjectile.SpawnSpelunkerSparkles(
                    this, GlobalPosition + Vector3.Up * 0.75f);
            }
        }
        else
        {
            _heldSpelunkerTimer = 0f;
        }
    }

    private static Color ClampGlowstickLightColor(Color color) => new(
        Mathf.Clamp(color.R, 0f, 1f),
        Mathf.Clamp(color.G, 0f, 1f),
        Mathf.Clamp(color.B, 0f, 1f),
        color.A);

    private GlowstickProjectile? CreateGlowstickProjectile(string itemId, GlowstickItemSpec spec,
        Vector3 position, Vector3 velocityWorldPerSecond)
    {
        Main? main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        var projectile = new GlowstickProjectile
        {
            Name = itemId + "Projectile",
            SourceItemId = itemId,
            ProjectileType = spec.ProjectileType,
            SpriteName = spec.SpriteName,
            SpriteFrames = spec.SpriteFrames,
            LifetimeTicks = spec.LifetimeTicks,
            BaseLightColor = spec.LightColor,
            OwnerPlayer = this,
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = position;
        projectile.Launch(velocityWorldPerSecond);
        return projectile;
    }

    private bool TryUseGlowstick(string itemId)
    {
        if (!Glowsticks.TryGetValue(itemId, out GlowstickItemSpec? spec)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        float useSeconds = spec.UseTimeTicks / 60f * useSpeedMult;
        _useCooldown = Mathf.Max(_useCooldown, useSeconds);
        _swingDuration = useSeconds;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        _ = CreateGlowstickProjectile(itemId, spec, origin,
            forward * (spec.SpeedPxPerTick * GlowstickProjectile.VelocityScale));
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        GlowstickThrowsForTest++;
        PlayItemUseOrSound(itemId, "Item_1");
        return true;
    }

    /// <summary>Deterministic test/showcase hook: spawn a glowstick projectile without consuming an item.</summary>
    public GlowstickProjectile? SpawnGlowstickForTest(string itemId, Vector3 position, Vector3 velocityWorldPerSecond)
    {
        if (!Glowsticks.TryGetValue(itemId, out GlowstickItemSpec? spec)) return null;
        return CreateGlowstickProjectile(itemId, spec, position, velocityWorldPerSecond);
    }

    /// <summary>Deterministic held-light/spelunker timer tick for tests with paused player processing.</summary>
    public void AdvanceHeldGlowstickForTest(float delta)
    {
        var selected = Inventory.SelectedItem;
        UpdateHeldGlowstickVisual(selected?.ItemId ?? string.Empty, delta);
    }
}
