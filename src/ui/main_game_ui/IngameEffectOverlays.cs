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

    public bool SunlightOverlayActiveForTest => _sunlightOverlay?.Visible == true;
    public bool HeatOverlayActiveForTest => _heatOverlay?.Visible == true;
    public Control? SunlightOverlayNodeForTest => _sunlightOverlay;
    public Control? HeatOverlayNodeForTest => _heatOverlay;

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
            var shader = new Shader
            {
                Code = """
                    shader_type canvas_item;
                    uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
                    uniform float heat_strength = 0.0;
                    void fragment() {
                        float t = TIME * 2.4;
                        vec2 offset = vec2(
                            sin(SCREEN_UV.y * 34.0 + t) * 0.0014,
                            cos(SCREEN_UV.x * 26.0 + t * 0.8) * 0.0010) * heat_strength;
                        COLOR = texture(screen_texture, SCREEN_UV + offset);
                    }
                    """,
            };
            _heatMaterial = new ShaderMaterial { Shader = shader };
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
        float heatIntensity = events?.HeatDistortionIntensity ?? 0f;
        _heatOverlay.Visible = heatIntensity > 0.0001f;
        if (_heatMaterial != null)
            _heatMaterial.SetShaderParameter("heat_strength",
                Mathf.Clamp(heatIntensity / 4f, 0f, 1f));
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
