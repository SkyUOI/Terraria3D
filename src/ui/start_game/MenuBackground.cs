using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

public partial class MenuBackground : Control
{
    [Export]
    public Godot.Collections.Array<Texture2D> FirstDayLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> SecondDayLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> ThirdDayLayers { get; set; }

    [Export]
    public Godot.Collections.Array<Texture2D> FirstNightLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> SecondNightLayers { get; set; }
    [Export]
    public Godot.Collections.Array<Texture2D> ThirdNightLayers { get; set; }

    private readonly List<(TextureRect Node, float Speed, float Height, float Scale, float Alpha)> _layers = new();
    private TextureRect? _skyRect;
    private MenuStarfield? _starfield;
    private StartGame? _startGame;
    private Vector2 _lastSize;
    private Color _skyTint = Colors.White;

    public Color CurrentSkyTintForTest => _skyTint;

    /// <summary>
    /// Vanilla Main.SetBackColor with gameMenu=true and no blood moon/eclipse:
    /// day dawn 0..13500 warms from dark to white, sunset 37800..54000 shifts pink
    /// to dusk, and the title menu night is forced to RGB(35,35,35).
    /// </summary>
    public static Color ComputeMenuSkyColor(bool dayTime, double time)
    {
        double num2;
        int r = 255, g = 255, b = 255;
        if (dayTime)
        {
            if (time < 13500.0)
            {
                num2 = time / 13500.0;
                r = (int)(num2 * 230.0 + 25.0);
                g = (int)(num2 * 220.0 + 35.0);
                b = (int)(num2 * 220.0 + 35.0);
            }
            else if (time > 45900.0)
            {
                num2 = 1.0 - (time / 54000.0 - 0.85) * 6.666666666666667;
                r = (int)(num2 * 200.0 + 35.0);
                g = (int)(num2 * 85.0 + 35.0);
                b = (int)(num2 * 135.0 + 35.0);
            }
            else if (time > 37800.0)
            {
                num2 = 1.0 - (time / 54000.0 - 0.7) * 6.666666666666667;
                r = (int)(num2 * 20.0 + 235.0);
                g = (int)(num2 * 135.0 + 120.0);
                b = (int)(num2 * 85.0 + 170.0);
            }
        }
        else
        {
            r = 35;
            g = 35;
            b = 35;
        }
        r = Math.Clamp(r, 0, 255);
        g = Math.Clamp(g, 0, 255);
        b = Math.Clamp(b, 0, 255);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    public Color MenuSkyColorForTest(bool dayTime, double time) =>
        ComputeMenuSkyColor(dayTime, time);

    public override void _Ready()
    {
        base._Ready();
        CallDeferred(nameof(BuildAuthenticSkyAndClouds));
    }

    private void BuildAuthenticSkyAndClouds()
    {
        var startRoot = GetParent<Control>();
        if (startRoot == null) return;
        _startGame = startRoot as StartGame;

        // 1. Authentic Terraria daytime sky gradient placed at index 0 (behind SunPath & Parallax trees)
        var grad = new Gradient();
        grad.Offsets = [0.0f, 0.52f, 1.0f];
        grad.Colors =
        [
            new Color(0.19f, 0.18f, 0.96f, 1f), // vibrant Terraria zenith blue
            new Color(0.42f, 0.59f, 0.98f, 1f), // mid sky
            new Color(0.68f, 0.84f, 1.00f, 1f), // bright horizon
        ];
        var skyTex = new GradientTexture2D
        {
            Gradient = grad,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f),
            Width = 8,
            Height = 256,
        };
        _skyRect = new TextureRect
        {
            Name = "TerrariaSkyGradient",
            Texture = skyTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _skyRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        startRoot.AddChild(_skyRect);
        startRoot.MoveChild(_skyRect, 0);

        // Vanilla DrawStarsInBackground: star field sits above the sky gradient,
        // behind the sun/moon and surface background layers.
        _starfield = new MenuStarfield
        {
            Name = "MenuStarfield",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _starfield.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        startRoot.AddChild(_starfield);
        startRoot.MoveChild(_starfield, 1);

        // Keep the scene's forest as a fallback if the local asset pack is absent.
        // Reference Menu.png uses the vanilla blue cliff/valley sky-island backdrop
        // (Background_93 + Background_94), without foreground pines or cloud bands.
        if (LocalAssets.Image("Background_93") is { } cliffs &&
            LocalAssets.Image("Background_94") is { } valley)
        {
            foreach (var child in GetChildren())
                if (child is Parallax2D trees) trees.Hide();

            AddBand("Cliffs", cliffs, 0.30f, 1.72f, 3);
            AddBand("Valley", valley, 0.55f, 1.55f, 6);
        }

        var mainButtons = GetParent<StartGame>().UIManager.MainButtons;
        if (mainButtons != null)
        {
            mainButtons.AnchorTop = 0.25f;
            mainButtons.AnchorBottom = 0.25f;
            mainButtons.OffsetTop = 0f;
            mainButtons.OffsetBottom = 360f;
            mainButtons.AddThemeConstantOverride("separation", 4);
            foreach (var child in mainButtons.GetChildren())
            {
                if (child is Button b)
                {
                    // Scene-local values take precedence over theme variations.
                    b.RemoveThemeFontSizeOverride("font_size");
                    b.RemoveThemeColorOverride("font_color");
                    b.RemoveThemeColorOverride("font_hover_color");
                    b.RemoveThemeConstantOverride("outline_size");
                    b.RemoveThemeStyleboxOverride("focus");
                    b.ThemeTypeVariation = "MenuAction";
                }
            }
        }
    }

    private void AddBand(string name, Texture2D? texture, float height, float scale, float speed)
    {
        if (texture == null) return;
        float alpha = name.EndsWith("Clouds") ? 0.78f : 1f;
        var band = new TextureRect
        {
            Name = name,
            Modulate = new Color(1, 1, 1, alpha),
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Tile,
            TextureRepeat = TextureRepeatEnum.Enabled,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(band);
        _layers.Add((band, speed, height, scale, alpha));
    }

    public override void _Process(double delta)
    {
        var view = GetViewportRect().Size;
        foreach (var (node, speed, height, baseScale, alpha) in _layers)
        {
            float width = node.Texture.GetWidth();
            if (_lastSize != view || node.Size.X == 0)
            {
                float scale = Mathf.Max(0.75f, view.Y / 900f);
                node.Scale = Vector2.One * (baseScale * scale);
                node.Size = new Vector2(Mathf.Ceil(view.X / node.Scale.X) + width, node.Texture.GetHeight());
            }
            float x = Mathf.PosMod(node.Position.X - speed * (float)delta, width * node.Scale.X);
            node.Position = new Vector2(x - width * node.Scale.X, Mathf.Round(view.Y * height));
            node.Modulate = new Color(_skyTint.R, _skyTint.G, _skyTint.B, alpha);
        }
        _lastSize = view;
        UpdateSkyState(delta);
    }

    private void UpdateSkyState(double delta)
    {
        if (_startGame == null) return;
        _skyTint = ComputeMenuSkyColor(_startGame.IsDayTime, _startGame.Time);
        if (_skyRect != null)
            _skyRect.Modulate = _skyTint;
        _starfield?.UpdateSky(delta, _skyTint);
    }
}
