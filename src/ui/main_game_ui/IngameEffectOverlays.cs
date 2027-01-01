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
    private ColorRect? _waterOverlay;
    private ShaderMaterial? _waterMaterial;
    private Texture2D? _waterNoiseTexture;
    private ColorRect? _combinedOverlay;
    private ShaderMaterial? _combinedMaterial;
    private Texture2D? _combinedNoiseTexture;
    private float _lastHeatIntensity;
    private float _lastWaterIntensity;
    private bool _lastWaterActive;

    public bool SunlightOverlayActiveForTest => _sunlightOverlay?.Visible == true;
    public bool HeatOverlayActiveForTest =>
        _heatOverlay?.Visible == true ||
        (_combinedOverlay?.Visible == true && _lastHeatIntensity > 0f);
    public Control? SunlightOverlayNodeForTest => _sunlightOverlay;
    public Control? HeatOverlayNodeForTest => _heatOverlay;
    public float HeatOverlayStrengthForTest =>
        _heatMaterial != null && _heatMaterial.GetShaderParameter("heat_strength").VariantType != Variant.Type.Nil
            ? (float)_heatMaterial.GetShaderParameter("heat_strength") : 0f;
    public Texture2D? HeatOverlayNoiseForTest => _heatNoiseTexture;
    public Vector2 HeatOverlayImageSize1ForTest =>
        _heatMaterial != null && _heatMaterial.GetShaderParameter("u_image_size1").VariantType != Variant.Type.Nil
            ? (Vector2)_heatMaterial.GetShaderParameter("u_image_size1") : Vector2.Zero;
    public Vector2 HeatOverlayScreenPositionForTest =>
        _heatMaterial != null && _heatMaterial.GetShaderParameter("u_screen_position").VariantType != Variant.Type.Nil
            ? (Vector2)_heatMaterial.GetShaderParameter("u_screen_position") : Vector2.Zero;
    public string HeatOverlayShaderCodeForTest => _heatMaterial?.Shader?.Code ?? string.Empty;
    public bool WaterOverlayActiveForTest =>
        _waterOverlay?.Visible == true ||
        (_combinedOverlay?.Visible == true && _lastWaterActive && _lastWaterIntensity > 0.001f);
    public Control? WaterOverlayNodeForTest => _waterOverlay;
    public float WaterOverlayIntensityForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_intensity").VariantType != Variant.Type.Nil
            ? (float)_waterMaterial.GetShaderParameter("u_intensity") : 0f;
    public string WaterOverlayShaderCodeForTest => _waterMaterial?.Shader?.Code ?? string.Empty;
    public bool CombinedOverlayActiveForTest => _combinedOverlay?.Visible == true;
    public Control? CombinedOverlayNodeForTest => _combinedOverlay;
    public string CombinedOverlayShaderCodeForTest =>
        _combinedMaterial?.Shader?.Code ?? string.Empty;
    public void RefreshIngameEffectOverlaysForTest()
    {
        EnsureIngameEffectOverlays();
        UpdateIngameEffectOverlays();
    }

    private void EnsureIngameEffectOverlays()
    {
        if (_sunlightOverlay != null && GodotObject.IsInstanceValid(_sunlightOverlay) &&
            _heatOverlay != null && GodotObject.IsInstanceValid(_heatOverlay) &&
            _waterOverlay != null && GodotObject.IsInstanceValid(_waterOverlay) &&
            _combinedOverlay != null && GodotObject.IsInstanceValid(_combinedOverlay))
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
            // Exact port of vanilla ScreenShader.effect shader 10 (FilterHeatDistortion)
            // plus its PRES block (ScreenShader.effect shader 10 @ 0x3d70):
            //   c0 = 1/uImageSize1, c1.x = uTime*0.04, c2.x = -uTime*0.04,
            //   c3 = (uOpacity*uIntensity)/uScreenResolution.
            // ScreenEffectInitializer binds Images/Misc/noise to uImage1; SceneState
            // writes raw num8 (0..4) into uIntensity and hides the filter when <= 0.
            var shader = new Shader
            {
                Code = """
                    shader_type canvas_item;
                    uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
                    uniform sampler2D noise_tex : repeat_enable, filter_linear;
                    uniform vec2 u_screen_resolution = vec2(1920.0, 1080.0);
                    uniform vec2 u_screen_position = vec2(0.0);
                    uniform vec2 u_image_size1 = vec2(256.0, 256.0);
                    uniform float u_opacity = 1.0;
                    uniform float u_time = 0.0;
                    uniform float u_intensity = 0.0;
                    uniform float heat_strength = 0.0;
                    void fragment() {
                        vec2 t0 = SCREEN_UV;
                        vec2 noise_uv = (t0 * u_screen_resolution + u_screen_position) /
                            max(u_image_size1, vec2(1.0));
                        vec2 uv_r0 = vec2(noise_uv.x * 0.5, noise_uv.y * 0.5 - 0.04 * u_time);
                        vec2 uv_r1 = vec2(noise_uv.x * 0.5, noise_uv.y * 0.5 + 0.04 * u_time);
                        vec2 n_r0 = texture(noise_tex, uv_r0).rg;
                        vec2 n_r1 = texture(noise_tex, uv_r1).rg;
                        float strength = u_intensity > 0.0 ? u_intensity : heat_strength;
                        vec2 offset = (n_r1 - n_r0 - vec2(0.5)) *
                            (u_opacity * strength / max(u_screen_resolution, vec2(1.0)));
                        COLOR = texture(screen_texture,
                            clamp(t0 + offset, vec2(0.0), vec2(1.0)));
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

        if (_waterOverlay == null || !GodotObject.IsInstanceValid(_waterOverlay))
        {
            _waterOverlay = new ColorRect
            {
                Name = "WaterDistortionOverlay",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            // Vanilla SceneState WaterDistortion filter (FilterWaterDistortion with
            // Images/Misc/noise, UseIntensity formula from SceneState.Update, active
            // whenever Main.WaveQuality > 0). ScreenShader.effect shader 9 + PRES is
            // now decoded (distortionTarget uImage2 + Main.waterTarget uImage3); until
            // the WaterShaderData render-target pipeline is ported, retain this explicit
            // noise-refraction approximation with the ScreenShaderData uniform names.
            var waterShader = new Shader
            {
                Code = """
                    shader_type canvas_item;
                    uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
                    uniform sampler2D noise_tex : repeat_enable, filter_linear;
                    uniform vec2 u_screen_resolution = vec2(1920.0, 1200.0);
                    uniform vec2 u_image_size0 = vec2(512.0, 512.0);
                    uniform vec3 u_color = vec3(1.0);
                    uniform vec3 u_secondary_color = vec3(1.0);
                    uniform float u_opacity = 1.0;
                    uniform float u_time = 0.0;
                    uniform float u_intensity = 1.0;
                    uniform float u_wind = 0.0;
                    uniform float u_rain = 0.0;
                    void fragment() {
                        vec2 uv = SCREEN_UV;
                        vec2 scale = (u_screen_resolution / max(u_image_size0, vec2(1.0))) / vec2(3.75, 2.34);
                        vec2 base_uv = uv * max(vec2(2.5, 1.8) * scale, vec2(0.001));
                        vec2 drift = vec2(u_time * (0.022 + u_wind * 0.012), u_time * 0.016);
                        vec2 n1 = texture(noise_tex, base_uv + drift).rg * 2.0 - 1.0;
                        vec2 n2 = texture(noise_tex, base_uv * 1.7 - drift * 1.4).gr * 2.0 - 1.0;
                        float strength = u_intensity * (1.0 + 0.15 * clamp(u_rain, 0.0, 1.0) + 0.10 * abs(u_wind));
                        vec2 offset = (n1 * 0.65 + n2 * 0.35) * vec2(0.0018, 0.0012) * strength;
                        COLOR = texture(screen_texture,
                            clamp(uv + offset, vec2(0.0), vec2(1.0)));
                        COLOR.rgb *= u_color;
                        COLOR.a *= u_opacity;
                    }
                    """,
            };
            _waterMaterial = new ShaderMaterial { Shader = waterShader };
            _waterNoiseTexture = GD.Load<Texture2D>("res://resources/images/StormNoise.png");
            if (_waterNoiseTexture != null)
                _waterMaterial.SetShaderParameter("noise_tex", _waterNoiseTexture);
            _waterOverlay.Material = _waterMaterial;
            AddChild(_waterOverlay);
            MoveChild(_waterOverlay, 0);
        }

        if (_combinedOverlay == null || !GodotObject.IsInstanceValid(_combinedOverlay))
        {
            _combinedOverlay = new ColorRect
            {
                Name = "CombinedHeatWaterDistortionOverlay",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            // Single combined screen pass when HeatDistortion and WaterDistortion are
            // both active: exact vanilla FilterHeatDistortion offset (shader 10 + PRES)
            // plus the WaterDistortion overlay's explicit noise-refraction offset while
            // the WaterShaderData render-target pipeline is not yet ported.
            var combinedShader = new Shader
            {
                Code = """
                    shader_type canvas_item;
                    uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
                    uniform sampler2D noise_tex : repeat_enable, filter_linear;
                    uniform vec2 u_screen_resolution = vec2(1920.0, 1200.0);
                    uniform vec2 u_screen_position = vec2(0.0);
                    uniform vec2 u_image_size0 = vec2(512.0, 512.0);
                    uniform vec2 u_image_size1 = vec2(256.0, 256.0);
                    uniform float u_opacity = 1.0;
                    uniform float u_time = 0.0;
                    uniform float u_intensity = 0.0;
                    uniform float heat_strength = 0.0;
                    uniform float water_intensity = 1.0;
                    uniform float u_wind = 0.0;
                    uniform float u_rain = 0.0;
                    void fragment() {
                        vec2 heat_uv = (SCREEN_UV * u_screen_resolution + u_screen_position) /
                            max(u_image_size1, vec2(1.0));
                        vec2 hn0 = texture(noise_tex,
                            vec2(heat_uv.x * 0.5, heat_uv.y * 0.5 - 0.04 * u_time)).rg;
                        vec2 hn1 = texture(noise_tex,
                            vec2(heat_uv.x * 0.5, heat_uv.y * 0.5 + 0.04 * u_time)).rg;
                        float hstrength = u_intensity > 0.0 ? u_intensity : heat_strength;
                        vec2 heat_offset = (hn1 - hn0 - vec2(0.5)) *
                            (u_opacity * hstrength / max(u_screen_resolution, vec2(1.0)));
                        vec2 wscale = (u_screen_resolution / max(u_image_size0, vec2(1.0))) / vec2(3.75, 2.34);
                        vec2 wbase = SCREEN_UV * max(vec2(2.5, 1.8) * wscale, vec2(0.001));
                        vec2 wdrift = vec2(u_time * (0.022 + u_wind * 0.012), u_time * 0.016);
                        vec2 wn1 = texture(noise_tex, wbase + wdrift).rg * 2.0 - 1.0;
                        vec2 wn2 = texture(noise_tex, wbase * 1.7 - wdrift * 1.4).gr * 2.0 - 1.0;
                        float wstrength = water_intensity * (1.0 + 0.15 * clamp(u_rain, 0.0, 1.0) + 0.10 * abs(u_wind));
                        vec2 water_offset = (wn1 * 0.65 + wn2 * 0.35) * vec2(0.0018, 0.0012) * wstrength;
                        vec2 combined_offset = heat_offset + water_offset;
                        COLOR = texture(screen_texture,
                            clamp(SCREEN_UV + combined_offset, vec2(0.0), vec2(1.0)));
                    }
                    """,
            };
            _combinedMaterial = new ShaderMaterial { Shader = combinedShader };
            _combinedNoiseTexture = GD.Load<Texture2D>("res://resources/images/StormNoise.png");
            if (_combinedNoiseTexture != null)
                _combinedMaterial.SetShaderParameter("noise_tex", _combinedNoiseTexture);
            _combinedOverlay.Material = _combinedMaterial;
            AddChild(_combinedOverlay);
            MoveChild(_combinedOverlay, 0);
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
        if (_sunlightOverlay == null || _heatOverlay == null || _waterOverlay == null ||
            _combinedOverlay == null) return;
        Vector2 viewport = GetViewportRect().Size;
        _sunlightOverlay.Position = Vector2.Zero;
        _sunlightOverlay.Size = viewport;
        _heatOverlay.Position = Vector2.Zero;
        _heatOverlay.Size = viewport;
        _waterOverlay.Position = Vector2.Zero;
        _waterOverlay.Size = viewport;
        _combinedOverlay.Position = Vector2.Zero;
        _combinedOverlay.Size = viewport;

        var cycle = Player?.MainScene?.DayCycleNode;
        bool surfaceDay = cycle != null && cycle.CurrentDepth == DepthLayer.Surface && !cycle.IsNight;
        _sunlightOverlay.Visible = GameSettings.ForegroundSunlightEffects && surfaceDay;

        // Vanilla SceneState HeatDistortion: UseHeatDistortion gates intensity num8
        // (sunScorch, bottom 320-row ramp, or desert surface cloud/outside decay) and
        // Filter.IsHidden = num8 <= 0.
        var events = Player?.MainScene?.WorldEvents;
        float heatIntensity = MathF.Max(0f, events?.HeatDistortionIntensity ?? 0f);
        // Exact SceneState: filter.IsHidden = num8 <= 0.
        bool heatActive = heatIntensity > 0f;
        // Vanilla SceneState ManageSpecialBiomeVisuals("WaterDistortion",
        // Main.WaveQuality > 0) + UpdateWaterDistortion intensity formula.
        bool waterActive = events?.SceneStateWaterDistortionActive == true;
        float waterIntensity = MathF.Max(0f, events?.SceneStateWaterDistortionIntensity ?? 1f);
        bool waterOn = waterActive && waterIntensity > 0.001f;
        bool combinedActive = heatActive && waterOn;
        _lastHeatIntensity = heatIntensity;
        _lastWaterIntensity = waterIntensity;
        _lastWaterActive = waterActive;
        _heatOverlay.Visible = heatActive && !combinedActive;
        _waterOverlay.Visible = waterOn && !combinedActive;
        _combinedOverlay.Visible = combinedActive;
        Vector2 screenPosition = events?.ResolveVanillaScreenPositionForShader(viewport) ??
            new Vector2(-viewport.X * 0.5f - WeatherOverlay.VanillaOffScreenRange,
                -viewport.Y * 0.5f - WeatherOverlay.VanillaOffScreenRange);
        Vector2 heatImageSize1 = _heatNoiseTexture != null
            ? _heatNoiseTexture.GetSize() : new Vector2(256f, 256f);
        Vector2 waterImageSize0 = _waterNoiseTexture != null
            ? _waterNoiseTexture.GetSize() : new Vector2(256f, 256f);
        Vector2 combinedImageSize0 = _combinedNoiseTexture != null
            ? _combinedNoiseTexture.GetSize() : new Vector2(256f, 256f);
        float shaderTime = (float)(Time.GetTicksMsec() / 1000.0) % 3600f;
        if (_waterMaterial != null)
        {
            _waterMaterial.SetShaderParameter("u_intensity", waterIntensity);
            _waterMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _waterMaterial.SetShaderParameter("u_image_size0", waterImageSize0);
            _waterMaterial.SetShaderParameter("u_color", new Vector3(1f, 1f, 1f));
            _waterMaterial.SetShaderParameter("u_secondary_color", new Vector3(1f, 1f, 1f));
            _waterMaterial.SetShaderParameter("u_opacity", 1f);
            _waterMaterial.SetShaderParameter("u_time", shaderTime);
            _waterMaterial.SetShaderParameter("u_wind", events?.WindSpeedCurrent ?? 0f);
            _waterMaterial.SetShaderParameter("u_rain", Math.Clamp(events?.MaxRaining ?? 0f, 0f, 1f));
        }
        if (_heatMaterial != null)
        {
            // Exact FilterHeatDistortion ScreenShaderData uniforms (shader 10 PRES):
            // raw num8 intensity, opacity, screen resolution/position, uImageSize1
            // (Images/Misc/noise 256x256), and GlobalTimeWrappedHourly-equivalent time.
            _heatMaterial.SetShaderParameter("heat_strength", heatIntensity);
            _heatMaterial.SetShaderParameter("u_intensity", heatIntensity);
            _heatMaterial.SetShaderParameter("u_opacity", 1f);
            _heatMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _heatMaterial.SetShaderParameter("u_screen_position", screenPosition);
            _heatMaterial.SetShaderParameter("u_image_size1", heatImageSize1);
            _heatMaterial.SetShaderParameter("u_time", shaderTime);
        }
        if (_combinedMaterial != null)
        {
            _combinedMaterial.SetShaderParameter("u_intensity", heatIntensity);
            _combinedMaterial.SetShaderParameter("heat_strength", heatIntensity);
            _combinedMaterial.SetShaderParameter("water_intensity", waterIntensity);
            _combinedMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _combinedMaterial.SetShaderParameter("u_screen_position", screenPosition);
            _combinedMaterial.SetShaderParameter("u_image_size0", combinedImageSize0);
            _combinedMaterial.SetShaderParameter("u_image_size1", heatImageSize1);
            _combinedMaterial.SetShaderParameter("u_opacity", 1f);
            _combinedMaterial.SetShaderParameter("u_time", shaderTime);
            _combinedMaterial.SetShaderParameter("u_wind", events?.WindSpeedCurrent ?? 0f);
            _combinedMaterial.SetShaderParameter("u_rain", Math.Clamp(events?.MaxRaining ?? 0f, 0f, 1f));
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
