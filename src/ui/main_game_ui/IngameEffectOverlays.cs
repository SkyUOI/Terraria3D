using System;
using System.Collections.Generic;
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
    private float _lastHeatIntensity;
    private float _lastWaterIntensity;
    private bool _lastWaterActive;

    private sealed class WaterWaveQuad
    {
        public Vector2 Center;
        public Vector2 HalfSize;
        public Color WaveColor;
        public float Rotation;
        public float RemainingSeconds;
    }

    private Shader? _waterDistortionShader;
    private Shader? _waterProcessorShader;
    private Shader? _waterDistortionObjectShader;
    private SubViewport? _waterCoverageViewport;
    private Camera3D? _waterCoverageCamera;
    private SubViewport? _waterDistortionSourceViewport;
    private SubViewport? _waterDistortionProcessedViewport;
    private ColorRect? _waterDistortionSourceBackground;
    private Control? _waterDistortionSourceLayer;
    private ShaderMaterial? _waterDistortionObjectMaterial;
    private ColorRect? _waterDistortionProcessedRect;
    private ShaderMaterial? _waterProcessorMaterial;
    private readonly List<WaterWaveQuad> _waterWaves = new();
    private readonly List<WaterWaveQuad> _waterRipples = new();
    private float _waterProgress;
    private double _lastWaterProgressTimeSeconds = -1.0;
    private bool _lastPlayerInWater;
    private int _waterRippleInjectionCount;

    public bool WaterPipelineReadyForTest =>
        _waterCoverageViewport != null && _waterCoverageCamera != null &&
        _waterDistortionSourceViewport != null && _waterDistortionProcessedViewport != null &&
        _waterProcessorMaterial != null && _waterDistortionObjectMaterial != null;
    public Vector2I WaterCoverageViewportSizeForTest =>
        _waterCoverageViewport?.Size ?? Vector2I.Zero;
    public Vector2I WaterDistortionViewportSizeForTest =>
        _waterDistortionProcessedViewport?.Size ?? Vector2I.Zero;
    public Texture2D? WaterCoverageTextureForTest => _waterCoverageViewport?.GetTexture();
    public Texture2D? WaterDistortionTextureForTest =>
        _waterDistortionProcessedViewport?.GetTexture();
    public Texture2D? WaterDistortionSourceTextureForTest =>
        _waterDistortionSourceViewport?.GetTexture();
    public string WaterProcessorShaderCodeForTest =>
        _waterProcessorMaterial?.Shader?.Code ?? string.Empty;
    public string WaterDistortionObjectShaderCodeForTest =>
        _waterDistortionObjectMaterial?.Shader?.Code ?? string.Empty;
    public float WaterProcessorUseViscosityForTest =>
        _waterProcessorMaterial != null &&
        _waterProcessorMaterial.GetShaderParameter("u_use_viscosity").VariantType != Variant.Type.Nil
            ? (float)_waterProcessorMaterial.GetShaderParameter("u_use_viscosity") : 0f;
    public float WaterProgressForTest => _waterProgress;
    public int WaterRippleInjectionCountForTest => _waterRippleInjectionCount;
    public Vector2 WaterOverlayImageSize2ForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_image_size2").VariantType != Variant.Type.Nil
            ? (Vector2)_waterMaterial.GetShaderParameter("u_image_size2") : Vector2.Zero;
    public Vector2 WaterOverlayImageSize3ForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_image_size3").VariantType != Variant.Type.Nil
            ? (Vector2)_waterMaterial.GetShaderParameter("u_image_size3") : Vector2.Zero;
    public Vector2 WaterOverlayTargetPositionForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_target_position").VariantType != Variant.Type.Nil
            ? (Vector2)_waterMaterial.GetShaderParameter("u_target_position") : Vector2.Zero;
    public Vector2 WaterOverlayImageOffsetForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_image_offset").VariantType != Variant.Type.Nil
            ? (Vector2)_waterMaterial.GetShaderParameter("u_image_offset") : Vector2.Zero;
    public Vector2 WaterOverlayScreenResolutionForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_screen_resolution").VariantType != Variant.Type.Nil
            ? (Vector2)_waterMaterial.GetShaderParameter("u_screen_resolution") : Vector2.Zero;
    public float CombinedOverlayHeatEnabledForTest =>
        _combinedMaterial != null &&
        _combinedMaterial.GetShaderParameter("u_heat_enabled").VariantType != Variant.Type.Nil
            ? (float)_combinedMaterial.GetShaderParameter("u_heat_enabled") : 0f;
    public void InjectWaterRippleForTest(Vector2 screenPixel, float strength = 1f)
    {
        EnsureIngameEffectOverlays();
        InvalidateWaterRippleTargets();
        Vector2 quarterScale = GetWaterDistortionScale();
        Vector2 center = screenPixel * quarterScale;
        float s = Math.Clamp(strength, -1f, 1f);
        float g = s * 0.5f + 0.5f;
        float a = Math.Min(Math.Abs(s), 1f);
        _waterRipples.Add(new WaterWaveQuad
        {
            Center = center,
            HalfSize = new Vector2(8f * Math.Max(Math.Abs(s), 1f), 8f * Math.Max(Math.Abs(s), 1f)),
            WaveColor = new Color(0.5f, g, a, 1f),
            Rotation = 0f,
            RemainingSeconds = 1.0f,
        });
        _waterRippleInjectionCount++;
        _lastWaterProgressTimeSeconds = -1.0;
        if (_waterDistortionSourceLayer != null) _waterDistortionSourceLayer.QueueRedraw();
    }
    public void ClearWaterRipplesForTest() => _waterRipples.Clear();
    public void ForceWaterProgressForTest(float progress)
    {
        EnsureIngameEffectOverlays();
        _waterProgress = ((progress % 86400f) + 86400f) % 86400f;
        _lastWaterProgressTimeSeconds = -1.0;
        UpdateIngameEffectOverlays();
    }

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
            _combinedOverlay != null && GodotObject.IsInstanceValid(_combinedOverlay) &&
            _waterCoverageViewport != null && _waterDistortionSourceViewport != null &&
            _waterDistortionProcessedViewport != null)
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
            // Exact port of vanilla ScreenShader.effect shader 9 (FilterWaterDistortion)
            // + PRES, fed by the 3D-mapped WaterShaderData coverage/distortion pipeline.
            _waterDistortionShader ??= GD.Load<Shader>(
                "res://src/world/water_distortion_filter.gdshader");
            _waterMaterial = new ShaderMaterial { Shader = _waterDistortionShader };
            ConfigureWaterShaderMaterial(_waterMaterial, heatEnabled: false);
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
            // FilterManager order is WaterDistortion (VeryHigh) then HeatDistortion (Low);
            // the shared shader evaluates Water(t0 + heatOffset(t0)) in one screen pass.
            _combinedMaterial = new ShaderMaterial { Shader = _waterDistortionShader };
            ConfigureWaterShaderMaterial(_combinedMaterial, heatEnabled: true);
            _combinedOverlay.Material = _combinedMaterial;
            AddChild(_combinedOverlay);
            MoveChild(_combinedOverlay, 0);
        }

        EnsureWaterDistortionPipeline();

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

    private void ConfigureWaterShaderMaterial(ShaderMaterial material, bool heatEnabled)
    {
        _waterNoiseTexture ??= GD.Load<Texture2D>("res://resources/images/StormNoise.png");
        Vector2 noiseSize = _waterNoiseTexture != null
            ? _waterNoiseTexture.GetSize() : new Vector2(256f, 256f);
        if (_waterNoiseTexture != null)
            material.SetShaderParameter("noise_tex", _waterNoiseTexture);
        material.SetShaderParameter("u_screen_resolution", new Vector2(1920f, 1200f));
        material.SetShaderParameter("u_screen_position", Vector2.Zero);
        material.SetShaderParameter("u_target_position", Vector2.Zero);
        material.SetShaderParameter("u_image_offset", Vector2.Zero);
        material.SetShaderParameter("u_intensity", 1f);
        material.SetShaderParameter("u_opacity", 1f);
        material.SetShaderParameter("u_progress", 0f);
        material.SetShaderParameter("u_image_size1", noiseSize);
        material.SetShaderParameter("u_image_size2", new Vector2(480f, 300f));
        material.SetShaderParameter("u_image_size3", new Vector2(1920f, 1200f));
        material.SetShaderParameter("u_heat_enabled", heatEnabled ? 1f : 0f);
        material.SetShaderParameter("u_time", 0f);
        material.SetShaderParameter("u_heat_intensity", 0f);
        material.SetShaderParameter("u_heat_opacity", 1f);
        material.SetShaderParameter("u_heat_screen_position", Vector2.Zero);
        material.SetShaderParameter("u_heat_image_size1", noiseSize);
    }

    private void EnsureWaterDistortionPipeline()
    {
        _waterNoiseTexture ??= GD.Load<Texture2D>("res://resources/images/StormNoise.png");
        _waterDistortionShader ??= GD.Load<Shader>(
            "res://src/world/water_distortion_filter.gdshader");
        _waterProcessorShader ??= GD.Load<Shader>(
            "res://src/ui/main_game_ui/water_processor.gdshader");
        _waterDistortionObjectShader ??= GD.Load<Shader>(
            "res://src/ui/main_game_ui/water_distortion_object.gdshader");

        if (_waterCoverageViewport == null || !GodotObject.IsInstanceValid(_waterCoverageViewport))
        {
            _waterCoverageViewport = new SubViewport
            {
                Name = "WaterCoverageViewport",
                Size = new Vector2I(128, 72),
                TransparentBg = true,
                Disable3D = false,
                HandleInputLocally = false,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            };
            AddChild(_waterCoverageViewport);
            var world = GetViewport()?.FindWorld3D();
            if (world != null) _waterCoverageViewport.World3D = world;
            _waterCoverageCamera = new Camera3D
            {
                Name = "WaterCoverageCamera",
                CullMask = FluidSystem.FluidCoverageLayerMask,
                Current = true,
            };
            _waterCoverageViewport.AddChild(_waterCoverageCamera);
            _waterCoverageCamera.Current = true;
        }

        if (_waterDistortionSourceViewport == null ||
            !GodotObject.IsInstanceValid(_waterDistortionSourceViewport))
        {
            _waterDistortionSourceViewport = new SubViewport
            {
                Name = "WaterDistortionSourceViewport",
                Size = new Vector2I(64, 64),
                Disable3D = true,
                TransparentBg = false,
                HandleInputLocally = false,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            };
            AddChild(_waterDistortionSourceViewport);
            _waterDistortionSourceBackground = new ColorRect
            {
                Name = "DistortionSourceBackground",
                Color = new Color(0.5f, 0.5f, 0f, 1f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = Vector2.Zero,
                Size = new Vector2(64f, 64f),
            };
            _waterDistortionSourceViewport.AddChild(_waterDistortionSourceBackground);
            _waterDistortionSourceLayer = new Control
            {
                Name = "DistortionWaveLayer",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = Vector2.Zero,
                Size = new Vector2(64f, 64f),
            };
            _waterDistortionObjectMaterial = new ShaderMaterial
            {
                Shader = _waterDistortionObjectShader,
            };
            _waterDistortionSourceLayer.Material = _waterDistortionObjectMaterial;
            _waterDistortionSourceLayer.Draw += DrawWaterDistortionWaves;
            _waterDistortionSourceViewport.AddChild(_waterDistortionSourceLayer);
        }

        if (_waterDistortionProcessedViewport == null ||
            !GodotObject.IsInstanceValid(_waterDistortionProcessedViewport))
        {
            _waterDistortionProcessedViewport = new SubViewport
            {
                Name = "WaterDistortionProcessedViewport",
                Size = new Vector2I(64, 64),
                Disable3D = true,
                TransparentBg = false,
                HandleInputLocally = false,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            };
            AddChild(_waterDistortionProcessedViewport);
            _waterDistortionProcessedRect = new ColorRect
            {
                Name = "DistortionProcessedRect",
                Color = Colors.White,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = Vector2.Zero,
                Size = new Vector2(64f, 64f),
            };
            _waterProcessorMaterial = new ShaderMaterial
            {
                Shader = _waterProcessorShader,
            };
            _waterDistortionProcessedRect.Material = _waterProcessorMaterial;
            _waterDistortionProcessedViewport.AddChild(_waterDistortionProcessedRect);
        }

        if (_waterProcessorMaterial != null &&
            _waterDistortionSourceViewport != null && _waterCoverageViewport != null)
        {
            _waterProcessorMaterial.SetShaderParameter("source_tex",
                _waterDistortionSourceViewport.GetTexture());
            _waterProcessorMaterial.SetShaderParameter("viscosity_tex",
                _waterCoverageViewport.GetTexture());
        }
        if (_waterMaterial != null)
        {
            if (_waterNoiseTexture != null)
                _waterMaterial.SetShaderParameter("noise_tex", _waterNoiseTexture);
            if (_waterDistortionProcessedViewport != null)
                _waterMaterial.SetShaderParameter("distortion_tex",
                    _waterDistortionProcessedViewport.GetTexture());
            if (_waterCoverageViewport != null)
                _waterMaterial.SetShaderParameter("water_tex",
                    _waterCoverageViewport.GetTexture());
        }
        if (_combinedMaterial != null)
        {
            if (_waterNoiseTexture != null)
                _combinedMaterial.SetShaderParameter("noise_tex", _waterNoiseTexture);
            if (_waterDistortionProcessedViewport != null)
                _combinedMaterial.SetShaderParameter("distortion_tex",
                    _waterDistortionProcessedViewport.GetTexture());
            if (_waterCoverageViewport != null)
                _combinedMaterial.SetShaderParameter("water_tex",
                    _waterCoverageViewport.GetTexture());
        }
    }

    private Vector2I GetWaterQuarterSize(Vector2 viewport) => new(
        Mathf.Max(1, (int)(viewport.X * 0.25f)),
        Mathf.Max(1, (int)(viewport.Y * 0.25f)));

    private Vector2 GetWaterDistortionScale()
    {
        Vector2 viewport = GetViewportRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return new Vector2(0.25f, 0.25f);
        Vector2I quarter = GetWaterQuarterSize(viewport);
        return new Vector2(quarter.X / viewport.X, quarter.Y / viewport.Y);
    }

    private void InvalidateWaterRippleTargets()
    {
        if (_waterDistortionSourceViewport != null)
            _waterDistortionSourceViewport.RenderTargetUpdateMode =
                SubViewport.UpdateMode.Always;
        if (_waterDistortionProcessedViewport != null)
            _waterDistortionProcessedViewport.RenderTargetUpdateMode =
                SubViewport.UpdateMode.Always;
        _waterDistortionSourceLayer?.QueueRedraw();
    }

    private void DrawWaterDistortionWaves()
    {
        if (_waterDistortionSourceLayer == null) return;
        foreach (var wave in _waterWaves) DrawWaterWaveQuad(_waterDistortionSourceLayer, wave);
        foreach (var ripple in _waterRipples) DrawWaterWaveQuad(_waterDistortionSourceLayer, ripple);
    }

    private static void DrawWaterWaveQuad(Control layer, WaterWaveQuad wave)
    {
        float c = Mathf.Cos(wave.Rotation);
        float s = Mathf.Sin(wave.Rotation);
        Vector2 ex = new Vector2(c, s) * wave.HalfSize.X;
        Vector2 ey = new Vector2(-s, c) * wave.HalfSize.Y;
        Vector2[] points =
        {
            wave.Center - ex - ey,
            wave.Center + ex - ey,
            wave.Center + ex + ey,
            wave.Center - ex + ey,
        };
        Color[] colors =
        {
            wave.WaveColor, wave.WaveColor, wave.WaveColor, wave.WaveColor,
        };
        Vector2[] uvs =
        {
            new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f),
        };
        layer.DrawPolygon(points, colors, uvs, null);
    }

    private void UpdateWaterDistortionTargets(Vector2 viewport, bool waterOn,
        Vector2 screenPosition, float shaderTime, float heatIntensity, double dt)
    {
        if (_waterCoverageViewport == null || _waterDistortionSourceViewport == null ||
            _waterDistortionProcessedViewport == null) return;
        Vector2I quarter = GetWaterQuarterSize(viewport);
        Vector2I coverage = new(
            Mathf.Max(1, Mathf.RoundToInt(viewport.X * 0.5f)),
            Mathf.Max(1, Mathf.RoundToInt(viewport.Y * 0.5f)));
        if (_waterCoverageViewport.Size != coverage) _waterCoverageViewport.Size = coverage;
        if (_waterDistortionSourceViewport.Size != quarter)
            _waterDistortionSourceViewport.Size = quarter;
        if (_waterDistortionProcessedViewport.Size != quarter)
            _waterDistortionProcessedViewport.Size = quarter;
        var mode = waterOn ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _waterCoverageViewport.RenderTargetUpdateMode = mode;
        _waterDistortionSourceViewport.RenderTargetUpdateMode = mode;
        _waterDistortionProcessedViewport.RenderTargetUpdateMode = mode;

        Vector2 quarterSize = new(quarter.X, quarter.Y);
        if (_waterDistortionSourceBackground != null)
        {
            _waterDistortionSourceBackground.Position = Vector2.Zero;
            _waterDistortionSourceBackground.Size = quarterSize;
        }
        if (_waterDistortionSourceLayer != null)
        {
            _waterDistortionSourceLayer.Position = Vector2.Zero;
            _waterDistortionSourceLayer.Size = quarterSize;
        }
        if (_waterDistortionProcessedRect != null)
        {
            _waterDistortionProcessedRect.Position = Vector2.Zero;
            _waterDistortionProcessedRect.Size = quarterSize;
        }

        var mainCam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (mainCam != null && GodotObject.IsInstanceValid(mainCam))
        {
            // Coverage proxy meshes live on FluidCoverageLayerMask and are only seen by
            // the dedicated coverage camera; keep them out of the main 3D view.
            mainCam.CullMask &= ~FluidSystem.FluidCoverageLayerMask;
            if (_waterCoverageCamera != null)
            {
                _waterCoverageCamera.GlobalTransform = mainCam.GlobalTransform;
                _waterCoverageCamera.Fov = mainCam.Fov;
                _waterCoverageCamera.Near = mainCam.Near;
                _waterCoverageCamera.Far = mainCam.Far;
                _waterCoverageCamera.KeepAspect = mainCam.KeepAspect;
                _waterCoverageCamera.Size = mainCam.Size;
                _waterCoverageCamera.Projection = mainCam.Projection;
            }
        }

        if (_waterProcessorMaterial != null)
        {
            _waterProcessorMaterial.SetShaderParameter("source_tex",
                _waterDistortionSourceViewport.GetTexture());
            _waterProcessorMaterial.SetShaderParameter("viscosity_tex",
                _waterCoverageViewport.GetTexture());
            _waterProcessorMaterial.SetShaderParameter("u_image_size0", quarterSize);
            _waterProcessorMaterial.SetShaderParameter("u_use_viscosity",
                GameSettings.WaveQuality >= 3 ? 1f : 0f);
        }

        for (int i = _waterRipples.Count - 1; i >= 0; i--)
        {
            _waterRipples[i].RemainingSeconds -= (float)dt;
            if (_waterRipples[i].RemainingSeconds <= 0f) _waterRipples.RemoveAt(i);
        }
        _waterWaves.Clear();
        if (waterOn && GameSettings.WaveQuality >= 2)
        {
            var main = Player?.MainScene;
            var fluids = main?.FluidSystem;
            if (fluids != null && mainCam != null && GodotObject.IsInstanceValid(mainCam) &&
                Player != null && GodotObject.IsInstanceValid(Player))
            {
                Vector3 pos = Player.GlobalPosition;
                bool inWater = fluids.GetFluidAt(pos) != FluidType.None ||
                    fluids.GetFluidAt(pos + Vector3.Up * 0.5f) != FluidType.None;
                if (inWater)
                {
                    Vector3 centerWorld = pos + Vector3.Up * 0.9f;
                    Vector2 pixel = mainCam.UnprojectPosition(centerWorld);
                    if (pixel.X >= 0f && pixel.Y >= 0f &&
                        pixel.X <= viewport.X && pixel.Y <= viewport.Y)
                    {
                        Vector2 q = pixel * new Vector2(quarter.X / viewport.X,
                            quarter.Y / viewport.Y);
                        Vector3 worldVel = Player.Velocity * 0.2f;
                        Vector2 pixel2 = mainCam.UnprojectPosition(centerWorld + worldVel);
                        Vector2 dir = pixel2 - pixel;
                        if (dir.LengthSquared() > 1e-8f) dir = dir.Normalized();
                        else dir = new Vector2(0f, -1f);
                        float speed = Player.Velocity.Length();
                        float amount = 0.05f * MathF.Sqrt(speed);
                        float quarterFactorX = quarter.X / Mathf.Max(1f, viewport.X * 0.25f);
                        float quarterFactorY = quarter.Y / Mathf.Max(1f, viewport.Y * 0.25f);
                        _waterWaves.Add(new WaterWaveQuad
                        {
                            Center = q,
                            HalfSize = new Vector2(5f * quarterFactorX, 10.5f * quarterFactorY),
                            WaveColor = new Color(dir.X * 0.5f + 0.5f,
                                dir.Y * 0.5f + 0.5f, 0.5f * amount, 1f),
                            RemainingSeconds = 0f,
                        });
                    }
                    if (!_lastPlayerInWater)
                    {
                        float speed = Player.Velocity.Length();
                        float strength = 0.05f * MathF.Sqrt(speed) * 3f;
                        float clamped = Math.Clamp(strength, -1f, 1f);
                        float g = clamped * 0.5f + 0.5f;
                        _waterRipples.Add(new WaterWaveQuad
                        {
                            Center = new Vector2(quarter.X * 0.5f, quarter.Y * 0.5f),
                            HalfSize = new Vector2(4f, 4f),
                            WaveColor = new Color(0.5f, g,
                                Math.Min(Math.Abs(clamped), 1f), 1f),
                            RemainingSeconds = 0.25f,
                        });
                    }
                }
                _lastPlayerInWater = inWater;
            }
        }
        else
        {
            _lastPlayerInWater = false;
        }
        _waterDistortionSourceLayer?.QueueRedraw();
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
        Vector2 waterNoiseSize = _waterNoiseTexture != null
            ? _waterNoiseTexture.GetSize() : new Vector2(256f, 256f);
        Vector2I quarter = GetWaterQuarterSize(viewport);
        Vector2 quarterSize = new Vector2(quarter.X, quarter.Y);
        float shaderTime = (float)(Time.GetTicksMsec() / 1000.0) % 3600f;
        double nowSeconds = Time.GetTicksMsec() / 1000.0;
        double dt = _lastWaterProgressTimeSeconds < 0.0
            ? 0.0
            : Math.Min(nowSeconds - _lastWaterProgressTimeSeconds, 0.25);
        _lastWaterProgressTimeSeconds = nowSeconds;
        if (waterOn)
            _waterProgress = (_waterProgress + (float)dt * waterIntensity * 0.75f) % 86400f;
        UpdateWaterDistortionTargets(viewport, waterOn, screenPosition, shaderTime,
            heatIntensity, dt);
        if (_waterMaterial != null)
        {
            _waterMaterial.SetShaderParameter("u_intensity", waterIntensity);
            _waterMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _waterMaterial.SetShaderParameter("u_screen_position", screenPosition);
            _waterMaterial.SetShaderParameter("u_target_position", Vector2.Zero);
            _waterMaterial.SetShaderParameter("u_image_offset", Vector2.Zero);
            _waterMaterial.SetShaderParameter("u_opacity", 1f);
            _waterMaterial.SetShaderParameter("u_progress", _waterProgress);
            _waterMaterial.SetShaderParameter("u_image_size1", waterNoiseSize);
            _waterMaterial.SetShaderParameter("u_image_size2", quarterSize);
            _waterMaterial.SetShaderParameter("u_image_size3", viewport);
            _waterMaterial.SetShaderParameter("u_heat_enabled", 0f);
            _waterMaterial.SetShaderParameter("u_time", shaderTime);
            _waterMaterial.SetShaderParameter("u_heat_intensity", 0f);
            _waterMaterial.SetShaderParameter("u_heat_opacity", 1f);
            _waterMaterial.SetShaderParameter("u_heat_screen_position", screenPosition);
            _waterMaterial.SetShaderParameter("u_heat_image_size1", waterNoiseSize);
            if (_waterNoiseTexture != null)
                _waterMaterial.SetShaderParameter("noise_tex", _waterNoiseTexture);
            if (_waterDistortionProcessedViewport != null)
                _waterMaterial.SetShaderParameter("distortion_tex",
                    _waterDistortionProcessedViewport.GetTexture());
            if (_waterCoverageViewport != null)
                _waterMaterial.SetShaderParameter("water_tex",
                    _waterCoverageViewport.GetTexture());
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
            _combinedMaterial.SetShaderParameter("u_intensity", waterIntensity);
            _combinedMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _combinedMaterial.SetShaderParameter("u_screen_position", screenPosition);
            _combinedMaterial.SetShaderParameter("u_target_position", Vector2.Zero);
            _combinedMaterial.SetShaderParameter("u_image_offset", Vector2.Zero);
            _combinedMaterial.SetShaderParameter("u_opacity", 1f);
            _combinedMaterial.SetShaderParameter("u_progress", _waterProgress);
            _combinedMaterial.SetShaderParameter("u_image_size1", waterNoiseSize);
            _combinedMaterial.SetShaderParameter("u_image_size2", quarterSize);
            _combinedMaterial.SetShaderParameter("u_image_size3", viewport);
            _combinedMaterial.SetShaderParameter("u_heat_enabled", 1f);
            _combinedMaterial.SetShaderParameter("u_time", shaderTime);
            _combinedMaterial.SetShaderParameter("u_heat_intensity", heatIntensity);
            _combinedMaterial.SetShaderParameter("u_heat_opacity", 1f);
            _combinedMaterial.SetShaderParameter("u_heat_screen_position", screenPosition);
            _combinedMaterial.SetShaderParameter("u_heat_image_size1", heatImageSize1);
            if (_waterNoiseTexture != null)
                _combinedMaterial.SetShaderParameter("noise_tex", _waterNoiseTexture);
            if (_waterDistortionProcessedViewport != null)
                _combinedMaterial.SetShaderParameter("distortion_tex",
                    _waterDistortionProcessedViewport.GetTexture());
            if (_waterCoverageViewport != null)
                _combinedMaterial.SetShaderParameter("water_tex",
                    _waterCoverageViewport.GetTexture());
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
