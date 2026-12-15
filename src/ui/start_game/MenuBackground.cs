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

    private readonly List<(TextureRect Node, float Speed, float Height, float Scale)> _layers = new();
    private TextureRect? _skyRect;
    private Vector2 _lastSize;

    public override void _Ready()
    {
        base._Ready();
        CallDeferred(nameof(BuildAuthenticSkyAndClouds));
    }

    private void BuildAuthenticSkyAndClouds()
    {
        var startRoot = GetParent<Control>();
        if (startRoot == null) return;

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

        // Keep the scene's forest as a fallback if the local asset pack is absent.
        if (LocalAssets.Image("Background_93") is { } cliffs &&
            LocalAssets.Image("Background_11") is { } pines)
        {
            foreach (var child in GetChildren())
                if (child is Parallax2D trees) trees.Hide();

            AddBand("HighClouds", LocalAssets.Image("Background_112"), 0.015f, 0.78f, 10);
            AddBand("Cliffs", cliffs, 0.245f, 2f, 3);
            AddBand("Valley", LocalAssets.Image("Background_94"), 0.51f, 1.65f, 6);
            AddBand("LowClouds", LocalAssets.Image("Background_112"), 0.39f, 0.62f, 16);
            AddBand("Pines", pines, 0.55f, 2.7f, 14);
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
        var band = new TextureRect
        {
            Name = name,
            Modulate = new Color(1, 1, 1, name.EndsWith("Clouds") ? 0.78f : 1f),
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Tile,
            TextureRepeat = TextureRepeatEnum.Enabled,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(band);
        _layers.Add((band, speed, height, scale));
    }

    public override void _Process(double delta)
    {
        var view = GetViewportRect().Size;
        foreach (var (node, speed, height, baseScale) in _layers)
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
        }
        _lastSize = view;
    }
}
