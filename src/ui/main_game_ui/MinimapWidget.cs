using System;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Authentic vanilla Terraria Golden-framed top-right Minimap (<c>UI/Minimap/Golden/MinimapFrame</c>)
/// plus toggleable Full-Screen Map (<c>M</c> key).
/// Renders live top-down biome/elevation terrain around the player, player arrow,
/// and NPC / Boss head markers directly inside the gilded vanilla frame.
/// </summary>
public partial class MinimapWidget : Control
{
    private const int MapRes = 96;
    private const float FrameW = 204f;
    private const float FrameH = 217f;

    public Player? Player { get; set; }
    public bool FullscreenOpen { get; private set; }

    private Image _mapImage = null!;
    private ImageTexture _mapTex = null!;
    private TextureRect _miniView = null!;
    private Control _miniRoot = null!;
    private Label _coordsLabel = null!;

    // Full-screen map overlay
    private Control _fullOverlay = null!;
    private TextureRect _fullView = null!;
    private Label _fullTitle = null!;

    private int _zoomStep = 2; // voxels per pixel: 1, 2, 4
    private float _refreshTimer;
    private Vector2I _lastCenter = new(int.MinValue, int.MinValue);
    private int _lastZoom = -1;

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _mapImage = Image.CreateEmpty(MapRes, MapRes, false, Image.Format.Rgba8);
        _mapImage.Fill(new Color(0.08f, 0.14f, 0.24f, 1f));
        _mapTex = ImageTexture.CreateFromImage(_mapImage);

        BuildMiniCorner();
        BuildFullscreenMap();
    }

    private void BuildMiniCorner()
    {
        // Positioned top-right right beneath Hearts and left of the vertical Mana Stars bar
        _miniRoot = new Control
        {
            Name = "GoldenMinimap",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -(FrameW + 52f),
            OffsetRight = -52f,
            OffsetTop = 86f,
            OffsetBottom = 86f + FrameH,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_miniRoot);

        // Inner viewport aligned pixel-precisely to MinimapFrame.png interior (8..243 of 252x268)
        float sx = FrameW / 252f;
        float sy = FrameH / 268f;
        _miniView = new TextureRect
        {
            Name = "MinimapPixels",
            Position = new Vector2(8f * sx, 8f * sy),
            Size = new Vector2(236f * sx, 236f * sy),
            Texture = _mapTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _miniRoot.AddChild(_miniView);

        // Vanilla Golden Frame overlay
        var frame = new TextureRect
        {
            Name = "GoldenFrame",
            Texture = LocalAssets.Image("UI/Minimap/Golden/MinimapFrame"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _miniRoot.AddChild(frame);

        // Three authentic Golden minimap buttons (Zoom Out, Reset/FullMap, Zoom In)
        AddMiniButton("ZoomOut", "UI/Minimap/Golden/MinimapButton_ZoomOut", new Vector2(FrameW - 76f, FrameH - 22f), () => AdjustZoom(1));
        AddMiniButton("MapMode", "UI/Minimap/Golden/MinimapButton_Reset", new Vector2(FrameW - 50f, FrameH - 22f), ToggleFullscreenMap);
        AddMiniButton("ZoomIn", "UI/Minimap/Golden/MinimapButton_ZoomIn", new Vector2(FrameW - 24f, FrameH - 22f), () => AdjustZoom(-1));

        _coordsLabel = new Label
        {
            Position = new Vector2(8f, FrameH - 20f),
            Size = new Vector2(FrameW - 86f, 18f),
            Text = "森林",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_coordsLabel, 12, TerrariaUiKit.HoverGold, outline: 2);
        _miniRoot.AddChild(_coordsLabel);
    }

    private void AddMiniButton(string name, string texPath, Vector2 pos, Action onClick)
    {
        var btn = new TextureButton
        {
            Name = name,
            Position = pos,
            Size = new Vector2(20f, 16f),
            TextureNormal = LocalAssets.Image(texPath),
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            IgnoreTextureSize = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        btn.Pressed += onClick;
        _miniRoot.AddChild(btn);
    }

    private void BuildFullscreenMap()
    {
        _fullOverlay = new Control
        {
            Name = "FullscreenMapOverlay",
            Visible = false,
            ZIndex = 15,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _fullOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _fullOverlay.AddChild(new ColorRect { Color = new Color(0.03f, 0.05f, 0.11f, 0.86f) });
        ((ColorRect)_fullOverlay.GetChild(0)).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.HoverGold, padding: 14, name: "FullMapPanel");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -280f;
        panel.OffsetRight = 280f;
        panel.OffsetTop = -295f;
        panel.OffsetBottom = 295f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var header = new HBoxContainer();
        _fullTitle = new Label { Text = "世界地图 (按 M 关闭)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerrariaUiKit.StyleLabel(_fullTitle, 20, TerrariaUiKit.HoverGold, outline: 3);
        header.AddChild(_fullTitle);

        var closeBtn = TerrariaUiKit.CreateOptionButton("CloseMap", "关闭", null);
        closeBtn.Pressed += ToggleFullscreenMap;
        header.AddChild(closeBtn);
        vbox.AddChild(header);

        _fullView = new TextureRect
        {
            Texture = _mapTex,
            CustomMinimumSize = new Vector2(520f, 510f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        vbox.AddChild(_fullView);

        panel.GetNode<MarginContainer>("Content").AddChild(vbox);
        _fullOverlay.AddChild(panel);
        AddChild(_fullOverlay);
    }

    public void AdjustZoom(int delta)
    {
        _zoomStep = delta > 0 ? Math.Min(4, _zoomStep * 2) : Math.Max(1, _zoomStep / 2);
        _lastZoom = -1;
        RedrawMap();
    }

    public void ToggleMinimapVisible()
    {
        _miniRoot.Visible = !_miniRoot.Visible;
    }

    public void ToggleFullscreenMap()
    {
        FullscreenOpen = !FullscreenOpen;
        _fullOverlay.Visible = FullscreenOpen;
        if (FullscreenOpen)
            RedrawMap();
    }

    public bool PointInMinimap(Vector2 point) =>
        FullscreenOpen || (_miniRoot.Visible && _miniRoot.GetGlobalRect().HasPoint(point));

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Player == null) return;

        _refreshTimer += (float)delta;
        if (_refreshTimer < 0.25f) return;
        _refreshTimer = 0f;

        int vx = Mathf.FloorToInt(Player.GlobalPosition.X / Constants.BlockSize);
        int vz = Mathf.FloorToInt(Player.GlobalPosition.Z / Constants.BlockSize);
        var center = new Vector2I(vx, vz);
        if (center != _lastCenter || _zoomStep != _lastZoom)
        {
            _lastCenter = center;
            _lastZoom = _zoomStep;
            RedrawMap();
        }
    }

    private void RedrawMap()
    {
        if (Player == null) return;

        int centerX = Mathf.FloorToInt(Player.GlobalPosition.X / Constants.BlockSize);
        int centerZ = Mathf.FloorToInt(Player.GlobalPosition.Z / Constants.BlockSize);
        int half = MapRes / 2;
        int step = _zoomStep;

        for (int py = 0; py < MapRes; py++)
        {
            int wz = centerZ + (py - half) * step;
            for (int px = 0; px < MapRes; px++)
            {
                int wx = centerX + (px - half) * step;
                string biome = BiomeDetector.GetGenerationBiome(wx, wz);
                int h = BiomeDetector.GetSurfaceHeight(wx, wz);
                float shade = Mathf.Clamp(0.76f + (h - 46) * 0.012f, 0.52f, 1.18f);

                Color baseCol = biome switch
                {
                    "Desert" => new Color(0.86f, 0.78f, 0.44f),
                    "Snow" => new Color(0.82f, 0.90f, 0.96f),
                    "Jungle" => new Color(0.24f, 0.56f, 0.18f),
                    "Corruption" => new Color(0.45f, 0.34f, 0.62f),
                    "Crimson" => new Color(0.72f, 0.22f, 0.24f),
                    _ => new Color(0.32f, 0.68f, 0.26f),
                };

                // Contour lines every 5 blocks of height for readability
                if (Math.Abs(h) % 5 == 0) shade *= 0.92f;
                _mapImage.SetPixel(px, py, new Color(
                    Mathf.Clamp(baseCol.R * shade, 0f, 1f),
                    Mathf.Clamp(baseCol.G * shade, 0f, 1f),
                    Mathf.Clamp(baseCol.B * shade, 0f, 1f),
                    1f));
            }
        }

        // Draw placed torches & chests as warm gold/amber dots
        var tree = GetTree();
        if (tree != null)
        {
            DrawGroupMarkers(tree, "placed_torch", centerX, centerZ, step, new Color(1f, 0.78f, 0.25f), 1);
            DrawGroupMarkers(tree, "placed_chest", centerX, centerZ, step, new Color(0.95f, 0.68f, 0.12f), 2);
            DrawGroupMarkers(tree, "npc", centerX, centerZ, step, new Color(0.35f, 0.85f, 1f), 2);
            DrawGroupMarkers(tree, "boss", centerX, centerZ, step, new Color(1f, 0.18f, 0.22f), 3);
        }

        // Draw Player bright white/gold diamond marker at center
        DrawMarker(half, half, Colors.White, 2);
        DrawMarker(half, half, TerrariaUiKit.HoverGold, 1);

        _mapTex.Update(_mapImage);

        string curBiome = BiomeDetector.GetGenerationBiome(centerX, centerZ);
        string biomeCn = curBiome switch
        {
            "Desert" => "沙漠",
            "Snow" => "雪原",
            "Jungle" => "丛林",
            "Corruption" => "腐化之地",
            "Crimson" => "猩红之地",
            _ => "森林",
        };
        int curY = Mathf.FloorToInt(Player.GlobalPosition.Y / Constants.BlockSize);
        int surfY = BiomeDetector.GetSurfaceHeight(centerX, centerZ);
        string depthCn = BiomeDetector.GetDepthLayer(curY, surfY) switch
        {
            DepthLayer.Surface => "地表",
            DepthLayer.Underground => "地下",
            DepthLayer.Cavern => "洞穴",
            _ => "地狱",
        };
        _coordsLabel.Text = $"{biomeCn}·{depthCn}";
        _fullTitle.Text = $"世界地图 — {biomeCn} ({centerX}, {curY}, {centerZ})  [M 关闭]";
    }

    private void DrawGroupMarkers(SceneTree tree, string group, int centerX, int centerZ, int step, Color color, int radius)
    {
        int half = MapRes / 2;
        foreach (var node in tree.GetNodesInGroup(group))
        {
            if (node is not Node3D n || !GodotObject.IsInstanceValid(n)) continue;
            int vx = Mathf.FloorToInt(n.GlobalPosition.X / Constants.BlockSize);
            int vz = Mathf.FloorToInt(n.GlobalPosition.Z / Constants.BlockSize);
            int px = half + (vx - centerX) / step;
            int py = half + (vz - centerZ) / step;
            DrawMarker(px, py, color, radius);
        }
    }

    private void DrawMarker(int cx, int cy, Color color, int radius)
    {
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (Math.Abs(dx) + Math.Abs(dy) > radius) continue;
            int x = cx + dx;
            int y = cy + dy;
            if (x >= 0 && x < MapRes && y >= 0 && y < MapRes)
                _mapImage.SetPixel(x, y, color);
        }
    }
}
