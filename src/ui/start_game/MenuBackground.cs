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

    private readonly List<(TextureRect Node, float Speed)> _clouds = new();
    private TextureRect? _skyRect;
    private Control? _cloudLayer;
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
            new Color(0.24f, 0.34f, 0.98f, 1f), // vibrant Terraria zenith blue
            new Color(0.46f, 0.62f, 1.00f, 1f), // mid sky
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

        // 2. Distant mountain silhouette parallax layer between sky/clouds and forest trees
        var mountainTex = LocalAssets.Image("Background_7");
        if (mountainTex != null)
        {
            var mountainParallax = new Parallax2D
            {
                Name = "MountainParallax",
                ScrollOffset = new Vector2(0, GetViewportRect().Size.Y - 620f),
                RepeatSize = new Vector2(2560f, 0f),
                Autoscroll = new Vector2(6f, 0f),
                RepeatTimes = 2,
            };
            var mSprite = new Sprite2D
            {
                Texture = mountainTex,
                Centered = false,
                Scale = new Vector2(1.25f, 1.25f),
                TextureRepeat = TextureRepeatEnum.Enabled,
                RegionEnabled = true,
                RegionRect = new Rect2(0, 0, 2048, mountainTex.GetHeight()),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Modulate = new Color(0.84f, 0.88f, 1.0f, 0.88f),
            };
            mountainParallax.AddChild(mSprite);
            AddChild(mountainParallax);
            MoveChild(mountainParallax, 0);
        }

        // 3. Drifting vanilla pixel clouds layer placed behind mountains & parallax trees
        _cloudLayer = new Control
        {
            Name = "TerrariaCloudLayer",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _cloudLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_cloudLayer);
        MoveChild(_cloudLayer, 0);

        (string Tex, float XFrac, float YFrac, float Scale, float Speed)[] cloudSpecs =
        [
            ("Cloud_0",  0.14f, 0.16f, 1.25f, 11f),
            ("Cloud_3",  0.64f, 0.05f, 1.35f, 14f),
            ("Cloud_7",  0.29f, 0.22f, 1.15f,  8f),
            ("Cloud_12", 0.82f, 0.34f, 1.25f, 13f),
            ("Cloud_16", 0.35f, 0.38f, 1.10f, 10f),
            ("Cloud_4",  0.07f, 0.08f, 0.95f,  7f),
        ];

        Vector2 view = GetViewportRect().Size;
        foreach (var spec in cloudSpecs)
        {
            var tex = LocalAssets.Image(spec.Tex);
            if (tex == null) continue;
            var tr = new TextureRect
            {
                Texture = tex,
                Position = new Vector2(view.X * spec.XFrac, view.Y * spec.YFrac),
                Size = tex.GetSize() * spec.Scale,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _cloudLayer.AddChild(tr);
            _clouds.Add((tr, spec.Speed));
        }

        // 3. Ensure MainButtons sit crisply centered below the Terraria logo like vanilla 1.4.6.2
        var mainButtons = startRoot.GetNodeOrNull<VBoxContainer>("MainButtons");
        if (mainButtons != null)
        {
            mainButtons.AnchorTop = 0.27f;
            mainButtons.AnchorBottom = 0.27f;
            mainButtons.OffsetTop = 0f;
            mainButtons.OffsetBottom = 360f;
            mainButtons.AddThemeConstantOverride("separation", 4);
            foreach (var child in mainButtons.GetChildren())
            {
                if (child is Button b)
                {
                    b.AddThemeFontOverride("font", TerrariaUiKit.GetFont());
                    b.AddThemeFontSizeOverride("font_size", 32);
                    b.AddThemeColorOverride("font_color", new Color(0.84f, 0.86f, 0.92f));
                    b.AddThemeColorOverride("font_hover_color", TerrariaUiKit.HoverGold);
                    b.AddThemeColorOverride("font_outline_color", Colors.Black);
                    b.AddThemeConstantOverride("outline_size", 4);
                }
            }
        }

        AlignParallaxToViewport(view);
    }

    private void AlignParallaxToViewport(Vector2 view)
    {
        _lastSize = view;
        var p3 = GetNodeOrNull<Parallax2D>("Parallax2D3");
        var p2 = GetNodeOrNull<Parallax2D>("Parallax2D2");
        var p1 = GetNodeOrNull<Parallax2D>("Parallax2D");
        if (p3 != null)
        {
            p3.ScrollOffset = new Vector2(p3.ScrollOffset.X, view.Y - 480f);
            p3.RepeatTimes = 2;
        }
        if (p2 != null)
        {
            p2.ScrollOffset = new Vector2(p2.ScrollOffset.X, view.Y - 460f);
            p2.RepeatTimes = 2;
        }
        if (p1 != null)
        {
            p1.ScrollOffset = new Vector2(p1.ScrollOffset.X, view.Y - 520f);
            p1.RepeatTimes = 2;
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        Vector2 view = GetViewportRect().Size;
        if (view != _lastSize && view.X > 0 && view.Y > 0)
            AlignParallaxToViewport(view);

        float dt = (float)delta;
        foreach (var (node, speed) in _clouds)
        {
            var pos = node.Position;
            pos.X += speed * dt;
            if (pos.X > view.X + 40f)
                pos.X = -node.Size.X - 40f;
            node.Position = pos;
        }
    }
}
