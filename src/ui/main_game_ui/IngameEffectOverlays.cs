using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Screen-space 3D-world option effects (Foreground Sunlight and Heat Distortion).
/// Both controls live behind the HUD (child index 0) and are inert until enabled.
/// </summary>
public partial class MainGameUi
{
    private SunlightEffectsOverlay? _sunlightOverlay;
    private ColorRect? _heatOverlay;
    private ShaderMaterial? _heatMaterial;
    private Texture2D? _heatNoiseTexture;

    public bool SunlightOverlayActiveForTest => _sunlightOverlay?.Visible == true;
    public bool HeatOverlayActiveForTest => _heatOverlay?.Visible == true;
    public Control? SunlightOverlayNodeForTest => _sunlightOverlay;
    public Control? HeatOverlayNodeForTest => _heatOverlay;
    public float HeatOverlayStrengthForTest =>
        _heatMaterial != null && _heatMaterial.GetShaderParameter("heat_strength").VariantType != Variant.Type.Nil
            ? (float)_heatMaterial.GetShaderParameter("heat_strength") : 0f;
    public Texture2D? HeatOverlayNoiseForTest => _heatNoiseTexture;
    public string HeatOverlayShaderCodeForTest => _heatMaterial?.Shader?.Code ?? string.Empty;
    public void RefreshIngameEffectOverlaysForTest()
    {
        EnsureIngameEffectOverlays();
        UpdateIngameEffectOverlays();
    }

    private void EnsureIngameEffectOverlays()
    {
        if (_sunlightOverlay != null && GodotObject.IsInstanceValid(_sunlightOverlay) &&
            _heatOverlay != null && GodotObject.IsInstanceValid(_heatOverlay))
            return;

        if (_heatOverlay == null || !GodotObject.IsInstanceValid(_heatOverlay))
        {
            _heatOverlay = new ColorRect
            {
                Name = "HeatDistortionOverlay",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            // Vanilla ScreenEffectInitializer registers FilterHeatDistortion with
            // Images/Misc/noise and UseIntensity(4f); SceneState writes raw num8
            // (0..4) into uIntensity and hides the filter when num8 <= 0. The original
            // compiled effect is not in the decompiled source, so this shader samples
            // the shipped vanilla Misc/noise texture (StormNoise.png) to distort the
            // screen UVs with two scrolling noise taps scaled by raw intensity.
            var shader = new Shader
            {
                Code = """
                    shader_type canvas_item;
                    uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
                    uniform sampler2D noise_tex : repeat_enable, filter_linear;
                    uniform vec2 u_screen_resolution = vec2(1920.0, 1080.0);
                    uniform vec2 u_image_size0 = vec2(512.0, 512.0);
                    uniform vec3 u_color = vec3(1.0);
                    uniform vec3 u_secondary_color = vec3(1.0);
                    uniform float u_opacity = 1.0;
                    uniform float u_time = 0.0;
                    uniform float u_intensity = 0.0;
                    uniform float heat_strength = 0.0;
                    void fragment() {
                        vec2 t = u_time * vec2(0.055, 0.04);
                        vec2 noise_scale = vec2(2.1, 1.45) * (u_screen_resolution / max(u_image_size0, vec2(1.0))) / vec2(3.75, 2.1);
                        vec2 n1 = texture(noise_tex, SCREEN_UV * max(noise_scale, vec2(0.001)) + t).rg * 2.0 - 1.0;
                        vec2 n2 = texture(noise_tex, SCREEN_UV * vec2(1.35, 1.75) - t * 1.7).rg * 2.0 - 1.0;
                        float strength = u_intensity > 0.0 ? u_intensity : heat_strength;
                        vec2 offset = (n1 + n2) * 0.5 * vec2(0.0042, 0.0060) * strength;
                        COLOR = texture(screen_texture,
                            clamp(SCREEN_UV + offset, vec2(0.0), vec2(1.0)));
                        COLOR.rgb *= u_color;
                        COLOR.a *= u_opacity;
                    }
                    """,
            };
            _heatMaterial = new ShaderMaterial { Shader = shader };
            _heatNoiseTexture = GD.Load<Texture2D>("res://resources/images/StormNoise.png");
            if (_heatNoiseTexture != null)
                _heatMaterial.SetShaderParameter("noise_tex", _heatNoiseTexture);
            _heatOverlay.Material = _heatMaterial;
            AddChild(_heatOverlay);
            MoveChild(_heatOverlay, 0);
        }

        if (_sunlightOverlay == null || !GodotObject.IsInstanceValid(_sunlightOverlay))
        {
            _sunlightOverlay = new SunlightEffectsOverlay
            {
                Name = "ForegroundSunlightOverlay",
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            AddChild(_sunlightOverlay);
            MoveChild(_sunlightOverlay, 0);
        }
    }

    private void UpdateIngameEffectOverlays()
    {
        if (_sunlightOverlay == null || _heatOverlay == null) return;
        Vector2 viewport = GetViewportRect().Size;
        _sunlightOverlay.Position = Vector2.Zero;
        _sunlightOverlay.Size = viewport;
        _heatOverlay.Position = Vector2.Zero;
        _heatOverlay.Size = viewport;

        var cycle = Player?.MainScene?.DayCycleNode;
        bool surfaceDay = cycle != null && cycle.CurrentDepth == DepthLayer.Surface && !cycle.IsNight;
        _sunlightOverlay.Visible = GameSettings.ForegroundSunlightEffects && surfaceDay;

        // Vanilla SceneState HeatDistortion: UseHeatDistortion gates intensity num8
        // (sunScorch, bottom 320-row ramp, or desert surface cloud/outside decay) and
        // Filter.IsHidden = num8 <= 0.
        var events = Player?.MainScene?.WorldEvents;
        float heatIntensity = MathF.Max(0f, events?.HeatDistortionIntensity ?? 0f);
        // Exact SceneState: filter.IsHidden = num8 <= 0.
        _heatOverlay.Visible = heatIntensity > 0f;
        if (_heatMaterial != null)
        {
            _heatMaterial.SetShaderParameter("heat_strength", heatIntensity);
            // Vanilla ScreenShaderData.Apply uniforms: raw num8 intensity, screen
            // resolution, image0 size, and GlobalTimeWrappedHourly-equivalent time.
            _heatMaterial.SetShaderParameter("u_intensity", heatIntensity);
            _heatMaterial.SetShaderParameter("u_color", new Vector3(1f, 1f, 1f));
            _heatMaterial.SetShaderParameter("u_secondary_color", new Vector3(1f, 1f, 1f));
            _heatMaterial.SetShaderParameter("u_opacity", 1f);
            _heatMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _heatMaterial.SetShaderParameter("u_image_size0",
                _heatNoiseTexture != null ? _heatNoiseTexture.GetSize() : new Vector2(512f, 512f));
            _heatMaterial.SetShaderParameter("u_time",
                (float)(Time.GetTicksMsec() / 1000.0) % 3600f);
        }
    }
}

/// <summary>Subtle additive sun shafts drawn behind the HUD during daytime on the surface.</summary>
public partial class SunlightEffectsOverlay : Control
{
    private float _time;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X <= 0f || Size.Y <= 0f) return;
        float sway = Mathf.Sin(_time * 0.35f) * 18f;
        Color ray = new(1f, 0.86f, 0.55f, 0.055f);
        for (int i = 0; i < 5; i++)
        {
            float x = Size.X * (0.12f + i * 0.19f) + sway * (i % 2 == 0 ? 1f : -0.7f);
            float width = Size.X * (0.055f + 0.012f * (i % 3));
            var points = new Vector2[]
            {
                new(x, 0f),
                new(x + width, 0f),
                new(x + width - Size.Y * 0.38f, Size.Y),
                new(x - Size.Y * 0.38f, Size.Y),
            };
            DrawColoredPolygon(points, ray);
        }
    }
}
