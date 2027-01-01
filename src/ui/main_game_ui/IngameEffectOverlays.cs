using System;
using System.Collections.Generic;
using System.Reflection;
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
    private float _lastWaterIntensity = 1f;
    private bool _lastWaterActive;

    private sealed class WaterWaveQuad
    {
        public Vector2 Center;
        public Vector2 HalfSize;
        public Color WaveColor;
        public float Rotation;
    }

    private sealed class WaterRipple
    {
        public Vector2 Center;
        public Vector2 Size;
        public Color WaveColor;
        public float Rotation;
        public int Shape; // 1=Square (1,1,62,62), 2=Circle (1,65,62,62)
    }

    private const uint WaterCoveragePostLayerMask = 1u << 18;

    private Shader? _waterDistortionShader;
    private Shader? _waterProcessorShader;
    private Shader? _waterDistortionObjectShader;
    private Shader? _waterFeedbackShader;
    private Shader? _waterCoverageCompositeShader;
    private SubViewport? _waterProxyViewport;
    private Camera3D? _waterProxyCamera;
    private SubViewport? _waterCoverageViewport;
    private Camera3D? _waterCoverageCamera;
    private MeshInstance3D? _waterCoveragePostQuad;
    private ShaderMaterial? _waterCoveragePostMaterial;
    private SubViewport? _waterDistortionSourceViewport;
    private SubViewport? _waterDistortionProcessedViewport;
    private ColorRect? _waterDistortionSourceBackground;
    private ShaderMaterial? _waterFeedbackMaterial;
    private Control? _waterDistortionSourceLayer;
    private ShaderMaterial? _waterDistortionObjectMaterial;
    private Control? _waterRippleLayer;
    private Texture2D? _waterRippleTexture;
    private ColorRect? _waterDistortionProcessedRect;
    private ShaderMaterial? _waterProcessorMaterial;
    private readonly List<WaterWaveQuad> _waterWaves = new();
    private readonly List<WaterRipple> _waterRippleQueue = new();
    private readonly List<WaterRipple> _waterDrawRipples = new();
    private readonly HashSet<ulong> _waterEntityWetStates = new();
    private readonly Dictionary<Type, PropertyInfo?> _projectileVelocityProperties = new();
    private Vector2 _lastDistortionDrawOffset;
    private Vector2 _waterFeedbackScroll;
    private bool _waterFeedbackUsePrev;
    private bool _waterFeedbackNeedsReset = true;
    private bool _waterFeedbackInitialized;
    private float _waterProgress;
    private float _waterFilterOpacity;
    private double _lastOverlayUpdateSeconds = -1.0;
    private bool _lastPlayerInWater;
    private int _waterRippleInjectionCount;

    public bool WaterPipelineReadyForTest =>
        _waterCoverageViewport != null && _waterCoverageCamera != null &&
        _waterProxyViewport != null && _waterProxyCamera != null &&
        _waterCoveragePostMaterial != null &&
        _waterDistortionSourceViewport != null && _waterDistortionProcessedViewport != null &&
        _waterProcessorMaterial != null && _waterDistortionObjectMaterial != null &&
        _waterFeedbackMaterial != null;
    public Vector2I WaterCoverageViewportSizeForTest =>
        _waterCoverageViewport?.Size ?? Vector2I.Zero;
    public Vector2I WaterProxyViewportSizeForTest =>
        _waterProxyViewport?.Size ?? Vector2I.Zero;
    public Vector2I WaterDistortionViewportSizeForTest =>
        _waterDistortionProcessedViewport?.Size ?? Vector2I.Zero;
    public Texture2D? WaterCoverageTextureForTest => _waterCoverageViewport?.GetTexture();
    public Texture2D? WaterCoverageProxyTextureForTest => _waterProxyViewport?.GetTexture();
    public Texture2D? WaterDistortionTextureForTest =>
        _waterDistortionProcessedViewport?.GetTexture();
    public Texture2D? WaterDistortionSourceTextureForTest =>
        _waterDistortionSourceViewport?.GetTexture();
    public Texture2D? WaterRippleTextureForTest => _waterRippleTexture;
    public string WaterProcessorShaderCodeForTest =>
        _waterProcessorMaterial?.Shader?.Code ?? string.Empty;
    public string WaterDistortionObjectShaderCodeForTest =>
        _waterDistortionObjectMaterial?.Shader?.Code ?? string.Empty;
    public string WaterFeedbackShaderCodeForTest =>
        _waterFeedbackMaterial?.Shader?.Code ?? string.Empty;
    public string WaterCoveragePostShaderCodeForTest =>
        _waterCoveragePostMaterial?.Shader?.Code ?? string.Empty;
    public float WaterProcessorUseViscosityForTest =>
        _waterProcessorMaterial != null &&
        _waterProcessorMaterial.GetShaderParameter("u_use_viscosity").VariantType != Variant.Type.Nil
            ? (float)_waterProcessorMaterial.GetShaderParameter("u_use_viscosity") : 0f;
    public float WaterProgressForTest => _waterProgress;
    public float WaterFilterOpacityForTest => _waterFilterOpacity;
    public Vector2 WaterFeedbackScrollForTest => _waterFeedbackScroll;
    public bool WaterFeedbackUsePrevForTest => _waterFeedbackUsePrev;
    public int WaterRippleQueueSizeForTest => _waterRippleQueue.Count;
    public int WaterRippleDrawCountForTest => _waterDrawRipples.Count;
    public int WaterWaveCountForTest => _waterWaves.Count;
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
    public float WaterOverlayOpacityUniformForTest =>
        _waterMaterial != null && _waterMaterial.GetShaderParameter("u_opacity").VariantType != Variant.Type.Nil
            ? (float)_waterMaterial.GetShaderParameter("u_opacity") : 0f;
    public float CombinedOverlayHeatEnabledForTest =>
        _combinedMaterial != null &&
        _combinedMaterial.GetShaderParameter("u_heat_enabled").VariantType != Variant.Type.Nil
            ? (float)_combinedMaterial.GetShaderParameter("u_heat_enabled") : 0f;
    public void InjectWaterRippleForTest(Vector2 screenPixel, float strength = 1f)
    {
        EnsureIngameEffectOverlays();
        Vector2 quarterScale = GetWaterDistortionScale();
        Vector2 center = screenPixel * quarterScale;
        float s = Math.Clamp(strength, -1f, 1f);
        float g = s * 0.5f + 0.5f;
        float a = Math.Min(Math.Abs(s), 1f);
        _waterRippleQueue.Add(new WaterRipple
        {
            Center = center,
            Size = new Vector2(24f, 24f) * Math.Max(Math.Abs(s), 1f),
            WaveColor = new Color(0.5f, g, 0f, 1f) * a,
            Rotation = 0f,
            Shape = 1,
        });
        _waterRippleInjectionCount++;
        InvalidateWaterRippleTargets();
    }
    public void ClearWaterRipplesForTest()
    {
        _waterRippleQueue.Clear();
        _waterDrawRipples.Clear();
    }
    public void ForceWaterProgressForTest(float progress)
    {
        EnsureIngameEffectOverlays();
        _waterProgress = ((progress % 86400f) + 86400f) % 86400f;
        UpdateIngameEffectOverlays(0f);
    }
    public void ForceWaterFilterOpacityForTest(float opacity)
    {
        EnsureIngameEffectOverlays();
        _waterFilterOpacity = Mathf.Clamp(opacity, 0f, 1f);
        UpdateIngameEffectOverlays(0f);
    }
    public void StepIngameEffectOverlaysForTest(float deltaSeconds)
    {
        EnsureIngameEffectOverlays();
        UpdateIngameEffectOverlays(Mathf.Clamp(deltaSeconds, 0f, 1f));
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
        _waterFilterOpacity > 0.0001f &&
        ((_waterOverlay?.Visible == true) || (_combinedOverlay?.Visible == true));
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
            _waterCoverageViewport != null && _waterProxyViewport != null &&
            _waterDistortionSourceViewport != null &&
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
        _waterRippleTexture ??= GD.Load<Texture2D>(
            "res://resources/images/weather/WaterRipples.png");
        _waterDistortionShader ??= GD.Load<Shader>(
            "res://src/world/water_distortion_filter.gdshader");
        _waterProcessorShader ??= GD.Load<Shader>(
            "res://src/ui/main_game_ui/water_processor.gdshader");
        _waterDistortionObjectShader ??= GD.Load<Shader>(
            "res://src/ui/main_game_ui/water_distortion_object.gdshader");
        _waterFeedbackShader ??= GD.Load<Shader>(
            "res://src/world/water_distortion_feedback.gdshader");
        _waterCoverageCompositeShader ??= GD.Load<Shader>(
            "res://src/ui/main_game_ui/water_coverage_composite.gdshader");
        var world = GetViewport()?.FindWorld3D();

        // 1) Proxy viewport: liquid coverage/viscosity + 16-bit view depth.
        // Added before the coverage composite viewport so it renders first.
        if (_waterProxyViewport == null || !GodotObject.IsInstanceValid(_waterProxyViewport))
        {
            _waterProxyViewport = new SubViewport
            {
                Name = "WaterCoverageProxyViewport",
                Size = new Vector2I(64, 64),
                TransparentBg = true,
                Disable3D = false,
                HandleInputLocally = false,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            };
            AddChild(_waterProxyViewport);
            if (world != null) _waterProxyViewport.World3D = world;
            _waterProxyCamera = new Camera3D
            {
                Name = "WaterCoverageProxyCamera",
                CullMask = FluidSystem.FluidCoverageLayerMask,
                Current = true,
            };
            _waterProxyViewport.AddChild(_waterProxyCamera);
            _waterProxyCamera.Current = true;
        }

        // 2) Full-scene depth viewport + fullscreen spatial post quad that outputs
        // the depth-occluded, viscosity-encoded water coverage target (uImage3).
        if (_waterCoverageViewport == null || !GodotObject.IsInstanceValid(_waterCoverageViewport))
        {
            _waterCoverageViewport = new SubViewport
            {
                Name = "WaterCoverageViewport",
                Size = new Vector2I(64, 64),
                TransparentBg = true,
                Disable3D = false,
                HandleInputLocally = false,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            };
            AddChild(_waterCoverageViewport);
            if (world != null) _waterCoverageViewport.World3D = world;
            _waterCoverageCamera = new Camera3D
            {
                Name = "WaterCoverageCamera",
                CullMask = 0xFFFFFu & ~FluidSystem.FluidCoverageLayerMask,
                Current = true,
            };
            _waterCoverageViewport.AddChild(_waterCoverageCamera);
            _waterCoverageCamera.Current = true;
            _waterCoveragePostMaterial = new ShaderMaterial
            {
                Shader = _waterCoverageCompositeShader,
                RenderPriority = 100,
            };
            _waterCoveragePostQuad = new MeshInstance3D
            {
                Name = "WaterCoveragePostQuad",
                Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
                MaterialOverride = _waterCoveragePostMaterial,
                Layers = WaterCoveragePostLayerMask,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                ExtraCullMargin = 100000f,
            };
            _waterCoverageViewport.AddChild(_waterCoveragePostQuad);
        }

        // 3) Preserved world-scrolled distortion source + WaterProcessor processed target.
        if (_waterDistortionSourceViewport == null ||
            !GodotObject.IsInstanceValid(_waterDistortionSourceViewport))
        {
            _waterFeedbackMaterial = new ShaderMaterial
            {
                Shader = _waterFeedbackShader,
            };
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
                Color = Colors.White,
                Material = _waterFeedbackMaterial,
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
            _waterRippleLayer = new Control
            {
                Name = "DistortionRippleLayer",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = Vector2.Zero,
                Size = new Vector2(64f, 64f),
            };
            _waterRippleLayer.Draw += DrawWaterRippleTextures;
            _waterDistortionSourceViewport.AddChild(_waterRippleLayer);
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

        if (_waterCoveragePostMaterial != null && _waterProxyViewport != null)
        {
            _waterCoveragePostMaterial.SetShaderParameter("proxy_tex",
                _waterProxyViewport.GetTexture());
            _waterCoveragePostMaterial.SetShaderParameter("u_inv_depth_range",
                1f / 1024f);
            _waterCoveragePostMaterial.SetShaderParameter("u_occlusion_bias", 0.05f);
        }
        if (_waterFeedbackMaterial != null && _waterDistortionProcessedViewport != null)
        {
            _waterFeedbackMaterial.SetShaderParameter("prev_tex",
                _waterDistortionProcessedViewport.GetTexture());
            _waterFeedbackMaterial.SetShaderParameter("u_target_size",
                new Vector2(64f, 64f));
            _waterFeedbackMaterial.SetShaderParameter("u_scroll", Vector2.Zero);
            _waterFeedbackMaterial.SetShaderParameter("u_use_feedback", 0f);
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
                SubViewport.UpdateMode.Once;
        if (_waterDistortionProcessedViewport != null)
            _waterDistortionProcessedViewport.RenderTargetUpdateMode =
                SubViewport.UpdateMode.Once;
        _waterDistortionSourceLayer?.QueueRedraw();
        _waterRippleLayer?.QueueRedraw();
    }

    private void DrawWaterDistortionWaves()
    {
        if (_waterDistortionSourceLayer == null) return;
        foreach (var wave in _waterWaves) DrawWaterWaveQuad(_waterDistortionSourceLayer, wave);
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

    private void DrawWaterRippleTextures()
    {
        if (_waterRippleLayer == null || _waterRippleTexture == null) return;
        foreach (var ripple in _waterDrawRipples)
        {
            Rect2 source = ripple.Shape == 2
                ? new Rect2(1f, 65f, 62f, 62f)
                : new Rect2(1f, 1f, 62f, 62f);
            Vector2 half = ripple.Size * 0.5f;
            _waterRippleLayer.DrawSetTransform(ripple.Center, ripple.Rotation,
                Vector2.One);
            _waterRippleLayer.DrawTextureRectRegion(_waterRippleTexture,
                new Rect2(-half, ripple.Size), source, ripple.WaveColor, false, false);
        }
        _waterRippleLayer.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private static bool IsFluidPoint(FluidSystem fluids, Vector3 world) =>
        fluids.GetFluidAt(world) != FluidType.None;

    private static bool IsEntityInFluid(FluidSystem fluids, Vector3 pos) =>
        IsFluidPoint(fluids, pos) ||
        IsFluidPoint(fluids, pos + Vector3.Up * 0.5f) ||
        IsFluidPoint(fluids, pos + Vector3.Up * 0.9f);

    private static bool TryProjectWaterPoint(Camera3D cam, Vector3 world,
        Vector2 viewport, Vector2 quarterScale, out Vector2 quarterPoint,
        out Vector2 pixel)
    {
        quarterPoint = default;
        pixel = default;
        if (cam.IsPositionBehind(world)) return false;
        pixel = cam.UnprojectPosition(world);
        if (!float.IsFinite(pixel.X) || !float.IsFinite(pixel.Y)) return false;
        if (pixel.X < -128f || pixel.Y < -128f ||
            pixel.X > viewport.X + 128f || pixel.Y > viewport.Y + 128f)
            return false;
        quarterPoint = pixel * quarterScale;
        return true;
    }

    private static Vector2 ProjectWaterDirection(Camera3D cam, Vector3 centerWorld,
        Vector3 velocity, Vector2 viewport, Vector2 quarterScale)
    {
        if (velocity.LengthSquared() < 1e-8f) return new Vector2(0f, -1f);
        if (!TryProjectWaterPoint(cam, centerWorld, viewport, quarterScale,
                out _, out Vector2 p0))
            return new Vector2(0f, -1f);
        if (!TryProjectWaterPoint(cam, centerWorld + velocity * 0.08f,
                viewport, quarterScale, out _, out Vector2 p1))
            return new Vector2(0f, -1f);
        Vector2 dir = p1 - p0;
        if (dir.LengthSquared() < 1e-8f) return new Vector2(0f, -1f);
        return dir.Normalized();
    }

    private static float ProjectWaterHalfExtent(Camera3D cam, Vector3 centerWorld,
        float worldRadius, Vector2 viewport, Vector2 quarterScale)
    {
        Vector2 p0 = cam.UnprojectPosition(centerWorld);
        Vector2 p1 = cam.UnprojectPosition(
            centerWorld + cam.GlobalBasis.X * worldRadius);
        float quarterPx = (p1 - p0).Length() * quarterScale.X;
        return Mathf.Clamp(quarterPx, 2.5f, 48f);
    }

    private Vector3 GetNodeVelocity(Node node)
    {
        if (node is CharacterBody3D body) return body.Velocity;
        if (node is RigidBody3D rigid) return rigid.LinearVelocity;
        Type type = node.GetType();
        if (!_projectileVelocityProperties.TryGetValue(type, out var prop))
        {
            prop = type.GetProperty("Velocity",
                BindingFlags.Public | BindingFlags.Instance);
            _projectileVelocityProperties[type] = prop;
        }
        if (prop == null || prop.PropertyType != typeof(Vector3) || !prop.CanRead)
            return Vector3.Zero;
        try
        {
            return (Vector3)(prop.GetValue(node) ?? Vector3.Zero);
        }
        catch
        {
            return Vector3.Zero;
        }
    }

    private void AddWaterWaveQuad(Vector2 center, Vector2 halfSize,
        Color color, float rotation = 0f)
    {
        _waterWaves.Add(new WaterWaveQuad
        {
            Center = center,
            HalfSize = halfSize,
            WaveColor = color,
            Rotation = rotation,
        });
    }

    private void AddWaterRipple(Vector2 center, Vector2 size, Color color,
        int shape, float rotation = 0f)
    {
        if (_waterDrawRipples.Count >= 200) return;
        _waterDrawRipples.Add(new WaterRipple
        {
            Center = center,
            Size = size,
            WaveColor = color,
            Rotation = rotation,
            Shape = shape,
        });
    }

    private void BuildWaterWaveSources(Vector2 viewport, Vector2I quarter,
        Camera3D? mainCam, float dt)
    {
        _waterWaves.Clear();
        int quality = GameSettings.WaveQuality;
        if (quality < 2) return;
        var main = Player?.MainScene;
        var fluids = main?.FluidSystem;
        if (main == null || fluids == null || mainCam == null ||
            !GodotObject.IsInstanceValid(mainCam))
            return;
        Vector2 quarterScale = new(quarter.X / Mathf.Max(1f, viewport.X),
            quarter.Y / Mathf.Max(1f, viewport.Y));
        float quarterRefX = quarter.X / Mathf.Max(1f, viewport.X * 0.25f);
        float quarterRefY = quarter.Y / Mathf.Max(1f, viewport.Y * 0.25f);

        // Player wave + ripple (vanilla _usePlayerWaves when WaveQuality >= 2).
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 pos = Player.GlobalPosition;
            bool inWater = IsEntityInFluid(fluids, pos);
            Vector3 centerWorld = pos + Vector3.Up * 0.9f;
            if (inWater && TryProjectWaterPoint(mainCam, centerWorld, viewport,
                    quarterScale, out Vector2 q, out Vector2 pixel))
            {
                Vector3 vel = Player.Velocity;
                Vector2 dir = ProjectWaterDirection(mainCam, centerWorld, vel,
                    viewport, quarterScale);
                float speedPxTick = vel.Length() /
                    PlayerMovementRules.PxPerTickToWorldPerSec;
                float num3 = 0.05f * MathF.Sqrt(speedPxTick);
                AddWaterWaveQuad(q,
                    new Vector2(5f * quarterRefX, 10.5f * quarterRefY),
                    new Color(dir.X * 0.5f + 0.5f, dir.Y * 0.5f + 0.5f,
                        0.5f * num3, 1f));
                float rippleStrength = num3 * 3f;
                float clamped = Math.Clamp(rippleStrength, -1f, 1f);
                float g = Math.Clamp(rippleStrength * 0.5f + 0.5f, 0f, 1f);
                float alphaScale = Math.Min(Math.Abs(rippleStrength), 1f);
                float sizeScale = Mathf.Clamp(num3 * 3f * 10f, 0f, 1f);
                Vector2 rippleSize = new Vector2(20f, 42f) * sizeScale *
                    quarterScale;
                if (rippleSize.X > 0.5f && rippleSize.Y > 0.5f)
                    AddWaterRipple(pixel * quarterScale + dir * 5f * quarterScale,
                        rippleSize, new Color(0.5f, g, 0f, 1f) * alphaScale,
                        2);
            }
            _lastPlayerInWater = inWater;
        }

        if (quality < 3) return;

        // NPC/enemy/boss waves + circle ripples (vanilla _useNPCWaves >= 3).
        var seen = new HashSet<ulong>();
        foreach (string group in new[] { "npc", "enemy", "boss" })
        {
            if (!IsInsideTree()) break;
            var tree = GetTree();
            if (tree == null) break;
            foreach (Node node in tree.GetNodesInGroup(group))
            {
                if (node is not Node3D node3d || !GodotObject.IsInstanceValid(node3d))
                    continue;
                if (!seen.Add(node.GetInstanceId())) continue;
                Vector3 pos = node3d.GlobalPosition;
                if (!IsEntityInFluid(fluids, pos)) continue;
                Vector3 centerWorld = pos + Vector3.Up * 0.6f;
                if (!TryProjectWaterPoint(mainCam, centerWorld, viewport,
                        quarterScale, out Vector2 q, out Vector2 pixel))
                    continue;
                Vector3 vel = GetNodeVelocity(node);
                Vector2 dir = ProjectWaterDirection(mainCam, centerWorld, vel,
                    viewport, quarterScale);
                float speedPxTick = vel.Length() /
                    PlayerMovementRules.PxPerTickToWorldPerSec;
                float num = MathF.Min(0.08f, speedPxTick * 0.008f);
                float half = ProjectWaterHalfExtent(mainCam, centerWorld, 0.5f,
                    viewport, quarterScale);
                AddWaterWaveQuad(q, new Vector2(half, half * 1.6f),
                    new Color(dir.X * 0.5f + 0.5f, dir.Y * 0.5f + 0.5f,
                        0.5f * num, 1f));
                float rippleStrength = 0.05f * MathF.Sqrt(speedPxTick) * 3f;
                float clamped = Math.Clamp(rippleStrength, -1f, 1f);
                float g = Math.Clamp(rippleStrength * 0.5f + 0.5f, 0f, 1f);
                float alphaScale = Math.Min(Math.Abs(rippleStrength), 1f);
                float sizeScale = Mathf.Clamp(rippleStrength * 10f, 0f, 1f);
                Vector2 rippleSize = new Vector2(24f, 46f) * sizeScale *
                    quarterScale;
                if (rippleSize.X > 0.5f && rippleSize.Y > 0.5f)
                    AddWaterRipple(pixel * quarterScale + dir * 5f * quarterScale,
                        rippleSize, new Color(0.5f, g, 0f, 1f) * alphaScale,
                        2);
            }
        }

        // Projectile waves (vanilla _useProjectileWaves >= 3). 3D projectiles live as
        // direct children of Main; cache reflected Velocity and map into screen space.
        foreach (Node child in main.GetChildren())
        {
            if (child is not Node3D node3d || !GodotObject.IsInstanceValid(node3d))
                continue;
            if (!node3d.IsInsideTree() || node3d.IsQueuedForDeletion()) continue;
            string typeName = child.GetType().Name;
            if (!typeName.Contains("Projectile", StringComparison.Ordinal))
                continue;
            Vector3 pos = node3d.GlobalPosition;
            if (!IsEntityInFluid(fluids, pos)) continue;
            if (!TryProjectWaterPoint(mainCam, pos, viewport, quarterScale,
                    out Vector2 q, out Vector2 pixel))
                continue;
            Vector3 vel = GetNodeVelocity(child);
            Vector2 dir = ProjectWaterDirection(mainCam, pos, vel, viewport,
                quarterScale);
            float speedPxTick = vel.Length() /
                PlayerMovementRules.PxPerTickToWorldPerSec;
            float num = 0.5f * (2f * MathF.Sqrt(0.05f * speedPxTick));
            float half = ProjectWaterHalfExtent(mainCam, pos, 0.4f, viewport,
                quarterScale);
            AddWaterWaveQuad(q, new Vector2(half, half),
                new Color(dir.X * 0.5f + 0.5f, dir.Y * 0.5f + 0.5f, num, 1f));
            // Approximate Projectile liquid-entry ripple with a one-shot Circle ripple.
            ulong id = child.GetInstanceId();
            bool wasWet = _waterEntityWetStates.Contains(id);
            if (!wasWet)
            {
                AddWaterRipple(q, new Vector2(20f, 20f) * quarterScale,
                    new Color(0.5f, 0.5f, 0f, 0.5f), 2);
            }
            _waterEntityWetStates.Add(id);
        }
    }

    private void UpdateWaterDistortionTargets(Vector2 viewport, bool waterOn,
        Vector2 screenPosition, float shaderTime, float heatIntensity, double dt)
    {
        if (_waterProxyViewport == null || _waterCoverageViewport == null ||
            _waterDistortionSourceViewport == null ||
            _waterDistortionProcessedViewport == null) return;
        Vector2I quarter = GetWaterQuarterSize(viewport);
        Vector2 quarterSize = new(quarter.X, quarter.Y);
        if (_waterProxyViewport.Size != quarter) _waterProxyViewport.Size = quarter;
        if (_waterCoverageViewport.Size != quarter)
            _waterCoverageViewport.Size = quarter;
        if (_waterDistortionSourceViewport.Size != quarter)
            _waterDistortionSourceViewport.Size = quarter;
        if (_waterDistortionProcessedViewport.Size != quarter)
            _waterDistortionProcessedViewport.Size = quarter;
        var mode = waterOn ? SubViewport.UpdateMode.Once : SubViewport.UpdateMode.Disabled;
        _waterProxyViewport.RenderTargetUpdateMode = mode;
        _waterCoverageViewport.RenderTargetUpdateMode = mode;
        _waterDistortionSourceViewport.RenderTargetUpdateMode = mode;
        _waterDistortionProcessedViewport.RenderTargetUpdateMode = mode;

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
        if (_waterRippleLayer != null)
        {
            _waterRippleLayer.Position = Vector2.Zero;
            _waterRippleLayer.Size = quarterSize;
        }
        if (_waterDistortionProcessedRect != null)
        {
            _waterDistortionProcessedRect.Position = Vector2.Zero;
            _waterDistortionProcessedRect.Size = quarterSize;
        }

        var mainCam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (mainCam != null && GodotObject.IsInstanceValid(mainCam))
        {
            mainCam.CullMask &= ~(FluidSystem.FluidCoverageLayerMask |
                WaterCoveragePostLayerMask);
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
            if (_waterProxyCamera != null)
            {
                _waterProxyCamera.GlobalTransform = mainCam.GlobalTransform;
                _waterProxyCamera.Fov = mainCam.Fov;
                _waterProxyCamera.Near = mainCam.Near;
                _waterProxyCamera.Far = mainCam.Far;
                _waterProxyCamera.KeepAspect = mainCam.KeepAspect;
                _waterProxyCamera.Size = mainCam.Size;
                _waterProxyCamera.Projection = mainCam.Projection;
            }
            float depthRange = Mathf.Clamp(mainCam.Far, 16f, 1024f);
            float invDepth = 1f / depthRange;
            Player?.MainScene?.FluidSystem?.SetCoverageDepthRange(depthRange);
            if (_waterCoveragePostMaterial != null)
            {
                _waterCoveragePostMaterial.SetShaderParameter("u_inv_depth_range",
                    invDepth);
                _waterCoveragePostMaterial.SetShaderParameter("u_occlusion_bias", 0.05f);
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

        if (!waterOn)
        {
            _waterFeedbackNeedsReset = true;
            _waterFeedbackInitialized = false;
            _waterWaves.Clear();
            _waterRippleQueue.Clear();
            _waterDrawRipples.Clear();
            _waterEntityWetStates.Clear();
            return;
        }

        // Vanilla StepLiquids world scroll: floor((offscreen - screenPosition) * 0.25)
        // equals floor(-uScreenPosition * 0.25), since uScreenPosition = raw - offscreen.
        Vector2 currentOffset = new(Mathf.Floor(-screenPosition.X * 0.25f),
            Mathf.Floor(-screenPosition.Y * 0.25f));
        if (_waterFeedbackNeedsReset || !_waterFeedbackInitialized)
        {
            _waterFeedbackUsePrev = false;
            _waterFeedbackScroll = Vector2.Zero;
            _lastDistortionDrawOffset = currentOffset;
            _waterFeedbackNeedsReset = false;
            _waterFeedbackInitialized = true;
        }
        else
        {
            _waterFeedbackUsePrev = true;
            _waterFeedbackScroll = currentOffset - _lastDistortionDrawOffset;
            _lastDistortionDrawOffset = currentOffset;
        }
        if (_waterFeedbackMaterial != null)
        {
            _waterFeedbackMaterial.SetShaderParameter("prev_tex",
                _waterDistortionProcessedViewport.GetTexture());
            _waterFeedbackMaterial.SetShaderParameter("u_target_size", quarterSize);
            _waterFeedbackMaterial.SetShaderParameter("u_scroll", _waterFeedbackScroll);
            _waterFeedbackMaterial.SetShaderParameter("u_use_feedback",
                _waterFeedbackUsePrev ? 1f : 0f);
        }

        _waterDrawRipples.Clear();
        foreach (var ripple in _waterRippleQueue)
            if (_waterDrawRipples.Count < 200) _waterDrawRipples.Add(ripple);
        _waterRippleQueue.Clear();
        BuildWaterWaveSources(viewport, quarter, mainCam, (float)dt);
        _waterDistortionSourceLayer?.QueueRedraw();
        _waterRippleLayer?.QueueRedraw();
    }

    private void UpdateIngameEffectOverlays(float? forcedDeltaSeconds = null)
    {
        if (_sunlightOverlay == null || _heatOverlay == null || _waterOverlay == null ||
            _combinedOverlay == null) return;
        float overlayDt;
        if (forcedDeltaSeconds.HasValue)
        {
            overlayDt = Mathf.Clamp(forcedDeltaSeconds.Value, 0f, 1f);
            _lastOverlayUpdateSeconds = Time.GetTicksMsec() / 1000.0;
        }
        else
        {
            double nowSeconds = Time.GetTicksMsec() / 1000.0;
            overlayDt = _lastOverlayUpdateSeconds < 0.0
                ? 0f
                : (float)Math.Min(nowSeconds - _lastOverlayUpdateSeconds, 0.25);
            _lastOverlayUpdateSeconds = nowSeconds;
        }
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
        // Vanilla FilterManager.Update: Filter.Opacity fades +-1/s; Filter.IsVisible
        // requires CombinedOpacity > 0. SceneState only updates UseIntensity while the
        // filter is active, so retain the last intensity while fading out.
        if (waterActive)
            _waterFilterOpacity = Mathf.Min(1f, _waterFilterOpacity + overlayDt);
        else
            _waterFilterOpacity = Mathf.Max(0f, _waterFilterOpacity - overlayDt);
        if (waterActive)
            _lastWaterIntensity = MathF.Max(0f,
                events?.SceneStateWaterDistortionIntensity ?? 1f);
        float waterIntensity = MathF.Max(0f, _lastWaterIntensity);
        float waterOpacity = _waterFilterOpacity;
        bool waterOn = waterOpacity > 0.0001f;
        bool combinedActive = heatActive && waterOn;
        _lastHeatIntensity = heatIntensity;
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
        if (waterOn)
            _waterProgress = (_waterProgress + overlayDt * waterIntensity * 0.75f) % 86400f;
        UpdateWaterDistortionTargets(viewport, waterOn, screenPosition, shaderTime,
            heatIntensity, overlayDt);
        if (_waterMaterial != null)
        {
            _waterMaterial.SetShaderParameter("u_intensity", waterIntensity);
            _waterMaterial.SetShaderParameter("u_screen_resolution", viewport);
            _waterMaterial.SetShaderParameter("u_screen_position", screenPosition);
            _waterMaterial.SetShaderParameter("u_target_position", Vector2.Zero);
            _waterMaterial.SetShaderParameter("u_image_offset", Vector2.Zero);
            _waterMaterial.SetShaderParameter("u_opacity", waterOpacity);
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
            _combinedMaterial.SetShaderParameter("u_opacity", waterOpacity);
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
