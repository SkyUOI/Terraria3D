using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// The corner window follows an east–west vertical slice at the player's Z.
/// Overlay and full map keep the third dimension navigable with a north-up X/Z view.
/// </summary>
public partial class MinimapWidget : Control
{
    private const string Skin = "UI/Minimap/Default/Minimap";
    private const int Window = 240;
    private const int AtlasSize = 320;
    private readonly MapSurvey _survey = new();
    private readonly TextureButton[] _modes = new TextureButton[4];
    private readonly Dictionary<string, TextureButton> _frameButtons = new();
    private readonly Dictionary<Vector2I, Color> _land = [];
    private Control _corner = null!;
    private TextureRect _frame = null!;
    private ColorRect _mapBackdrop = null!;
    private Control _modeBar = null!;
    private TextureRect _terrain = null!;
    private int _modeHovered = -1;
    private Control _full = null!;
    private Label _coordinates = null!;
    private TextureRect _overhead = null!;
    private TextureRect _overlay = null!;
    private Image _slice = null!;
    private Image _map = null!;
    private readonly byte[] _sliceBytes = new byte[Window * Window * 4];
    private readonly byte[] _sliceMaxLight = new byte[Window * Window];
    private readonly byte[] _mapBytes = new byte[AtlasSize * AtlasSize * 4];
    private readonly byte[] _overheadMask = new byte[AtlasSize * AtlasSize];
    private readonly List<Vector3I> _nearbyPlaces = new(64);
    private BiomeInfo?[] _colBiomes = Array.Empty<BiomeInfo?>();
    private int[] _colGrounds = Array.Empty<int>();
    private static readonly string[] MarkerGroups = ["placed_chest", "placed_torch", "npc", "boss"];
    private ImageTexture _sliceTexture = null!;
    private ImageTexture _mapTexture = null!;
    private VoxelBuffer _voxels = null!;
    private Vector3I _center;
    private Vector2I _pan;
    private Vector2 _drag;
    private bool _dragging;
    private int _zoom = 1;
    private int _topZoom;
    private float _timer;
    private int _style = 1;
    private bool _valid;
    private bool _dirty = true;
    private string? _helmet;
    private ImageTexture? _face;
    private static readonly float[] Scales = [0.6f, 1.05f, 1.5f, 2f, 3f];
    public Player Player { get; set; } = null!;
    public bool FullscreenOpen => _full.Visible;
    public bool CornerVisible => _style == 1 && !FullscreenOpen;
    public int MapStyle => _style;
    public float MapZoom => Scales[_zoom];
    public int VisitedCells => _survey.Count;
    public Action? ModeChanged { get; set; }
    public Action<PlacedPylon>? PylonSelected { get; set; }
    public int FullscreenZoomFactor => 1 << _topZoom;
    public Vector2I MapPan => _pan;
    public string CoordinatesText => _coordinates?.Text ?? string.Empty;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _slice = Image.CreateEmpty(Window, Window, false, Image.Format.Rgba8);
        _slice.Fill(Colors.Black);
        _sliceTexture = ImageTexture.CreateFromImage(_slice);
        _map = Image.CreateEmpty(AtlasSize, AtlasSize, false, Image.Format.Rgba8);
        _map.Fill(Colors.Black);
        _mapTexture = ImageTexture.CreateFromImage(_map);
        _voxels = new VoxelBuffer();
        _voxels.Create(105, 50, 1);

        _corner = Layer(this, "CornerMap");
        _corner.Size = new Vector2(256, 264);
        // MinimapFrame.DrawBackground: black 244x244 at MinimapPosition - 6, where
        // DrawTo receives miniMapX/Y + 4 and FramePosition = MinimapPosition + (-8,-15).
        _mapBackdrop = new ColorRect
        {
            Name = "MinimapBackdrop",
            Color = Colors.Black,
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(2f, 9f),
            Size = new Vector2(244f, 244f),
        };
        _corner.AddChild(_mapBackdrop);
        // Terrain stays at vanilla miniMapX/Y = (screenWidth - 292, 90): local (+4,+11).
        _terrain = Picture(_corner, "MinimapPixels", _sliceTexture, 4, 11);
        _terrain.ClipContents = true;
        _frame = Picture(_corner, "DefaultFrame", LocalAssets.Image(Skin + "Frame"));
        // Default MinimapFrameTemplate positions relative FramePosition top-left.
        MapButton("Reset", new Vector2(150f, 240f), () => SetZoom(1));
        MapButton("ZoomOut", new Vector2(176f, 240f), () => SetZoom(_zoom - 1));
        MapButton("ZoomIn", new Vector2(202f, 240f), () => SetZoom(_zoom + 1));

        _modeBar = Layer(this, "MapModes");
        for (int i = 0; i < _modes.Length; i++)
        {
            int index = i;
            _modes[i] = ImageAction(_modeBar, $"MapMode_{i}", LocalAssets.Image($"Map_{i}"), i * 32, 0,
                () => { if (index == 0) ToggleFullscreenMap(); else SetStyle(index - 1); },
                LocalAssets.Image($"Map_{i + 4}"));
            _modes[i].MouseEntered += () =>
            {
                _modeHovered = index;
                UpdateModeStyles();
            };
            _modes[i].MouseExited += () =>
            {
                if (_modeHovered == index)
                {
                    _modeHovered = -1;
                    UpdateModeStyles();
                }
            };
        }
        _overlay = Picture(this, "OverlayMap", _mapTexture);
        _overlay.Modulate = new Color(1, 1, 1, 0.47f);
        _overlay.ZIndex = -1;
        _full = Layer(this, "FullscreenMapOverlay");
        _full.ZIndex = 24;
        _full.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _full.MouseFilter = MouseFilterEnum.Stop;
        var backdrop = new ColorRect { Color = new Color("070b1af5"), MouseFilter = MouseFilterEnum.Ignore };
        _full.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _overhead = Picture(_full, "WorldMap", _mapTexture);
        _coordinates = Caption(_full, "Coordinates", "", 32, 25, 20);
        var close = ImageAction(_full, "CloseMap", LocalAssets.Image("Map_0"), 18, 18,
            ToggleFullscreenMap, LocalAssets.Image("Map_4"));
        close.SetAnchorsPreset(LayoutPreset.BottomLeft);
        close.Position = new Vector2(18, _full.Size.Y - 55);
        _full.GuiInput += OnMapInput;
        _full.Visible = false;
        SetStyle(1);
        ApplyMinimapFrame(GameSettings.MinimapFrame);
        UpdateCornerTransform();
    }

    private static readonly Dictionary<string, (Vector2 Offset, Vector2 Reset, Vector2 ZoomIn, Vector2 ZoomOut)> FrameTemplates = new()
    {
        ["Default"] = (new Vector2(-8, -15), new Vector2(150, 240), new Vector2(202, 240), new Vector2(176, 240)),
        ["Golden"] = (new Vector2(-10, -10), new Vector2(136, 248), new Vector2(96, 248), new Vector2(116, 248)),
        ["Remix"] = (new Vector2(-10, -10), new Vector2(200, 234), new Vector2(148, 234), new Vector2(174, 234)),
        ["Sticks"] = (new Vector2(-10, -10), new Vector2(148, 234), new Vector2(200, 234), new Vector2(174, 234)),
        ["StoneGold"] = (new Vector2(-15, -15), new Vector2(220, 244), new Vector2(244, 188), new Vector2(244, 216)),
        ["TwigLeaf"] = (new Vector2(-20, -20), new Vector2(206, 242), new Vector2(162, 242), new Vector2(184, 242)),
        ["Leaf"] = (new Vector2(-20, -20), new Vector2(212, 244), new Vector2(168, 246), new Vector2(190, 246)),
        ["Retro"] = (new Vector2(-10, -10), new Vector2(150, 236), new Vector2(202, 236), new Vector2(176, 236)),
        ["Valkyrie"] = (new Vector2(-10, -10), new Vector2(154, 242), new Vector2(206, 240), new Vector2(180, 244)),
    };

    public void ApplySettingsFromPreferences()
    {
        if (!IsNodeReady()) return;
        ApplyMinimapFrame(GameSettings.MinimapFrame);
        UpdateCornerTransform();
    }

    private void ApplyMinimapFrame(string key)
    {
        if (!FrameTemplates.ContainsKey(key)) key = "Default";
        _frame.Texture = LocalAssets.Image($"UI/Minimap/{key}/MinimapFrame");
        var template = FrameTemplates[key];
        var frameSize = _frame.Texture?.GetSize() ?? new Vector2(256, 264);
        _frame.Size = frameSize;
        _corner.Size = frameSize;
        _mapBackdrop.Position = new Vector2(-6f - template.Offset.X, -6f - template.Offset.Y);
        _terrain.Position = new Vector2(-4f - template.Offset.X, -4f - template.Offset.Y);
        _frameButtons["Reset"].Position = template.Reset;
        _frameButtons["ZoomIn"].Position = template.ZoomIn;
        _frameButtons["ZoomOut"].Position = template.ZoomOut;
        foreach (var (kind, button) in _frameButtons)
        {
            var hover = LocalAssets.Image($"UI/Minimap/{key}/MinimapButton_{kind}");
            button.TextureHover = hover;
            if (hover != null) button.Size = hover.GetSize();
        }
        if (_frameButtons.TryGetValue("Reset", out var reset)) reset.Position = template.Reset;
    }

    private void UpdateCornerTransform()
    {
        float scale = Mathf.Clamp(GameSettings.MapScale, 0.5f, 1f);
        string key = FrameTemplates.ContainsKey(GameSettings.MinimapFrame) ? GameSettings.MinimapFrame : "Default";
        var offset = FrameTemplates[key].Offset;
        // Main.UpdateMinimapAnchors + DrawMap transform: whole minimap scales by MapScale
        // while its top-right terrain edge stays fixed at screenWidth-52, y=90.
        _corner.Scale = new Vector2(scale, scale);
        _corner.Position = new Vector2(
            Size.X - 52f - 240f * scale + scale * (4f + offset.X),
            90f + scale * (4f + offset.Y));
    }

    public void LayoutMap(bool inventory)
    {
        UpdateCornerTransform();
        _modeBar.Position = new Vector2(Size.X - 440f, 40f);
        _modeBar.Visible = inventory && !FullscreenOpen;
        if (!_modeBar.Visible)
        {
            _modeHovered = -1;
            UpdateModeStyles();
        }
        _overhead.Size = Vector2.One * Math.Max(Size.X, Size.Y);
        _overhead.Position = ((Size - _overhead.Size) / 2).Round();
        _overlay.Size = Vector2.One * Size.Y;
        _overlay.Position = ((Size - _overlay.Size) / 2).Round();
    }

    private void MapButton(string kind, Vector2 topLeft, Action action)
    {
        // Normal buttons are baked into MinimapFrame.png; the standalone hover texture
        // is drawn only while hovered. Each MinimapFrame skin has its own button sizes.
        var hover = LocalAssets.Image(Skin + "Button_" + kind);
        var button = ImageAction(_corner, kind, null, topLeft.X, topLeft.Y, action, hover);
        button.Size = hover?.GetSize() ?? new Vector2(18f, 18f);
        button.TextureNormal = null;
        button.Modulate = Colors.White;
        _frameButtons[kind] = button;
    }

    private void UpdateModeStyles()
    {
        // Main.DrawInventory map mode icons: 120 alpha idle, 200 for active style,
        // hover frame Map_i+4 at 255. MapMode_0 is the fullscreen map toggle.
        for (int i = 0; i < _modes.Length; i++)
        {
            if (_modes[i] == null) continue;
            bool selected = i > 0 && _style == i - 1;
            float alpha = _modeHovered == i ? 1f : selected ? 200f / 255f : 120f / 255f;
            _modes[i].Modulate = new Color(1f, 1f, 1f, alpha);
        }
    }

    private void SetZoom(int zoom)
    {
        _zoom = Math.Clamp(zoom, 0, Scales.Length - 1);
        _dirty = true;
    }

    private void SetStyle(int style)
    {
        _style = style;
        _corner.Visible = style == 1;
        _overlay.Visible = style == 2;
        UpdateModeStyles();
        _dirty = true;
        if (IsNodeReady()) ModeChanged?.Invoke();
    }

    public void ToggleMinimapVisible() => SetStyle((_style + 1) % 3);

    public void ToggleFullscreenMap()
    {
        if (_full.Visible)
        {
            CloseFullscreenMap();
            return;
        }
        _full.Visible = true;
        _dragging = false;
        _pan = Vector2I.Zero;
        _dirty = true;
        ModeChanged?.Invoke();
    }

    public void CloseFullscreenMap()
    {
        if (!_full.Visible) return;
        _full.Visible = false;
        _dragging = false;
        _pan = Vector2I.Zero;
        _dirty = true;
        ModeChanged?.Invoke();
    }

    private void OnMapInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed && FullscreenOpen)
            {
                Vector2 globalClick = _full.GetGlobalTransformWithCanvas() * mouse.Position;
                for (int i = _teammateMarkers.Count - 1; i >= 0; i--)
                {
                    var marker = _teammateMarkers[i].Marker;
                    if (marker == null || !GodotObject.IsInstanceValid(marker) || !marker.Visible) continue;
                    if (!marker.GetGlobalRect().HasPoint(globalClick)) continue;
                    _dragging = false;
                    Player?.TryWormholeTeleportToPeer(_teammateMarkers[i].PeerId);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                for (int i = _pylonMarkers.Count - 1; i >= 0; i--)
                {
                    var marker = _pylonMarkers[i].Marker;
                    if (marker == null || !GodotObject.IsInstanceValid(marker) || !marker.Visible) continue;
                    if (!marker.GetGlobalRect().HasPoint(globalClick)) continue;
                    var pylon = _pylonMarkers[i].Pylon;
                    _dragging = false;
                    PylonSelected?.Invoke(pylon);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
            if (mouse.ButtonIndex == MouseButton.Left)
            {
                _dragging = mouse.Pressed;
                _drag = mouse.Position;
            }
            if (mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                _topZoom = Math.Clamp(_topZoom + (mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1), 0, 4);
                _dirty = true;
            }
            if (mouse.Pressed && mouse.ButtonIndex == MouseButton.Right) ToggleFullscreenMap();
        }
        else if (_dragging && ev is InputEventMouseMotion motion)
        {
            float factor = AtlasSize * (1 << _topZoom) / _overhead.Size.X;
            var scroll = (Vector2I)((_drag - motion.Position) * factor).Round();
            _pan += scroll;
            _drag -= (Vector2)scroll / factor;
            _dirty = true;
        }
        GetViewport().SetInputAsHandled();
    }

    public bool PointInMinimap(Vector2 point) => FullscreenOpen || (CornerVisible && _corner.GetGlobalRect().HasPoint(point));

    public override void _Process(double delta)
    {
        if (Player == null || !Player.Enable || Player.MainScene?.Terrain == null) return;
        _timer += (float)delta;
        if (!_dirty && _timer < 0.24f) return;
        _timer = 0;
        var center = (Vector3I)Player.MainScene.Terrain.ToLocal(Player.GlobalPosition).Floor();
        _survey.Load(Player.MainScene.WorldName, Player.PlayerName);
        _survey.Visit(center);
        bool changed = !_valid || center != _center || _dirty;
        _center = center;
        _valid = true;
        _dirty = false;
        if (CornerVisible && (changed || _editCount != Player.MainScene.Persistence.RecordedEditCount))
        {
            _editCount = Player.MainScene.Persistence.RecordedEditCount;
            RenderSection();
        }
        if ((FullscreenOpen || _style == 2) && changed) RenderOverhead();
        if (_style != 0 || FullscreenOpen) UpdateMarkers();
    }

    private int _editCount;

    private void RenderSection()
    {
        // Fill opaque black in pure C# memory (zero Godot Image.Fill / FillRect interop calls).
        for (int i = 0; i < Window * Window; i++)
        {
            int o = i * 4;
            _sliceBytes[o] = 0;
            _sliceBytes[o + 1] = 0;
            _sliceBytes[o + 2] = 0;
            _sliceBytes[o + 3] = 255;
            _sliceMaxLight[i] = 0;
        }
        float zoom = MapZoom;
        var main = Player.MainScene;
        var terrain = main.Terrain;
        using var tool = terrain.GetVoxelTool();
        var start = _center - new Vector3I(52, 24, 0);
        tool.Copy(start, _voxels, 1, withMetadata: false);
        var extent = Mathf.CeilToInt(120 / zoom);
        var sky = main.IsNight ? new Color("292c65") : new Color("88afff");

        _nearbyPlaces.Clear();
        foreach (var place in _survey.NearbySection(_center, extent))
            _nearbyPlaces.Add(place);
        if (_nearbyPlaces.Count == 0)
        {
            _slice.SetData(Window, Window, false, Image.Format.Rgba8, _sliceBytes);
            _sliceTexture.Update(_slice);
            return;
        }

        // Bulk-read the 105x50x1 voxel slice once instead of thousands of _voxels.GetVoxel interop calls.
        var voxSize = _voxels.GetSize();
        int voxCount = voxSize.X * voxSize.Y * voxSize.Z;
        byte[] rawVoxels = _voxels.GetChannelAsByteArray(VoxelBuffer.ChannelId.ChannelType);
        bool is16Bit = _voxels.GetChannelDepth((uint)VoxelBuffer.ChannelId.ChannelType) == VoxelBuffer.Depth.Depth16Bit;
        ReadOnlySpan<ushort> voxelModels16 = is16Bit && rawVoxels.Length >= voxCount * 2
            ? MemoryMarshal.Cast<byte, ushort>(rawVoxels.AsSpan(0, voxCount * 2))
            : ReadOnlySpan<ushort>.Empty;

        // Precompute (biome, ground) once per unique visible X column instead of per-place.
        int minVisibleX = _center.X - extent;
        int colSpan = extent * 2 + 1;
        if (_colBiomes.Length < colSpan)
        {
            _colBiomes = new BiomeInfo?[colSpan];
            _colGrounds = new int[colSpan];
        }
        else
        {
            Array.Clear(_colBiomes, 0, colSpan);
        }

        var skyTop = new Color("5554fa");
        var undergroundAir = new Color("493731");

        for (int pIdx = 0; pIdx < _nearbyPlaces.Count; pIdx++)
        {
            var place = _nearbyPlaces[pIdx];
            int from = Math.Max(place.X - 49, minVisibleX);
            int to = Math.Min(place.X + 49, _center.X + extent);
            int top = Math.Min(place.Y + 19, _center.Y + extent);
            int bottom = Math.Max(place.Y - 19, _center.Y - extent);
            for (int x = from; x <= to; x++)
            {
                int colIdx = x - minVisibleX;
                var biome = _colBiomes[colIdx];
                int ground;
                if (biome == null)
                {
                    biome = BiomeRegistry.Data[BiomeDetector.GetGenerationBiome(x, _center.Z)];
                    ground = BiomeDetector.GetPlayableSurfaceHeight(x, _center.Z);
                    _colBiomes[colIdx] = biome;
                    _colGrounds[colIdx] = ground;
                }
                else
                {
                    ground = _colGrounds[colIdx];
                }
                bool aboveGround = place.Y >= ground - 4;
                int depth = 0;
                int px = Math.Clamp(Mathf.FloorToInt(120 + (x - _center.X) * zoom), 0, Window);
                int right = Math.Clamp(Mathf.FloorToInt(120 + (x - _center.X + 1) * zoom), 0, Window);
                if (right <= px) continue;

                int dx = x - start.X;
                bool dxLive = dx >= 0 && dx < voxSize.X;
                int colVoxBase = dx * voxSize.Y;
                int dpx = place.X - x;
                int dpx2 = dpx * dpx;

                for (int y = top; y >= bottom; y--)
                {
                    int dy = y - start.Y;
                    bool live = dxLive && dy >= 0 && dy < voxSize.Y;
                    string block;
                    if (live)
                    {
                        int model = !voxelModels16.IsEmpty
                            ? voxelModels16[colVoxBase + dy]
                            : (rawVoxels.Length > colVoxBase + dy ? rawVoxels[colVoxBase + dy] : 0);
                        block = Blocks.Id(model);
                    }
                    else
                    {
                        block = (ground - y) switch
                        {
                            < 0 => "Air",
                            0 => biome.SurfaceBlock,
                            < 5 => biome.SubsurfaceBlock,
                            _ => biome.UndergroundBlock,
                        };
                    }
                    if (block is "TallGrass" or "YellowMarigold" or "SkyBlueFlower")
                        block = "Air";
                    bool air = block == "Air";
                    if (!air && block is not ("Trunk" or "Leaves" or "Leaf")) depth++;
                    int dpy = place.Y - y;
                    int d2 = dpx2 + dpy * dpy;
                    float light = Math.Max(1f - depth * 0.155f, 1f - d2 / 104f);
                    if (!aboveGround && y < ground) light = 1f - d2 / 132f;
                    if (light <= 0f) continue;

                    int py = Math.Clamp(Mathf.FloorToInt(120 - (y - _center.Y) * zoom), 0, Window);
                    int end = Math.Clamp(Mathf.FloorToInt(120 - (y - _center.Y - 1) * zoom), 0, Window);
                    if (end <= py) continue;

                    byte lightByte = (byte)Math.Clamp((int)(Math.Min(1f, light) * 255f), 1, 255);
                    if (_sliceMaxLight[py * Window + px] >= lightByte) continue;

                    var color = air
                        ? (y > ground ? sky.Lerp(skyTop, Math.Clamp((y - ground) / 45f, 0f, 1f)) : undergroundAir)
                        : BlockColor(block, biome, y == ground);
                    color = color.Darkened(1f - Math.Min(1f, light));
                    byte cr = (byte)Math.Clamp((int)(color.R * 255f), 0, 255);
                    byte cg = (byte)Math.Clamp((int)(color.G * 255f), 0, 255);
                    byte cb = (byte)Math.Clamp((int)(color.B * 255f), 0, 255);
                    for (int ry = py; ry < end; ry++)
                    {
                        int rowStart = ry * Window;
                        for (int rx = px; rx < right; rx++)
                        {
                            int pi = rowStart + rx;
                            if (_sliceMaxLight[pi] >= lightByte) continue;
                            _sliceMaxLight[pi] = lightByte;
                            int bo = pi * 4;
                            _sliceBytes[bo] = cr;
                            _sliceBytes[bo + 1] = cg;
                            _sliceBytes[bo + 2] = cb;
                            _sliceBytes[bo + 3] = 255;
                        }
                    }
                }
            }
        }
        _slice.SetData(Window, Window, false, Image.Format.Rgba8, _sliceBytes);
        _sliceTexture.Update(_slice);
    }

    // MapHelper tile colors. Generated biomes still share several voxel IDs.
    private static Color BlockColor(string block, BiomeInfo biome, bool surface) => block switch
    {
        "Stone" when biome.Name == "Corruption" => surface ? new Color("8d89df") : new Color("6d5a80"),
        "Stone" when biome.Name == "Crimson" => surface ? new Color("d05050") : new Color("802c2d"),
        "Mud" when surface && biome.Name == "Jungle" => new Color("8fd71d"),
        "Stone" => new Color("808080"),
        "Grass" => new Color("1cd85e"),
        "HallowedGrass" => new Color("4ec1e3"),
        "CorruptGrass" => new Color("8d89df"),
        "CrimsonGrass" => new Color("b74544"),
        "Pearlstone" => new Color("85758c"),
        "Pearlsand" => new Color("cec1c5"),
        "ShimmerBlock" => new Color("f1a7dc"),
        "Ebonstone" => new Color("6d5a80"),
        "Crimstone" => new Color("802c2d"),
        "FleshBlock" => new Color("8a333b"),
        "Dirt" => new Color("976b4b"),
        "Sand" => new Color("baa854"),
        "Sandstone" => new Color("c67c4e"),
        "Mud" => new Color("5c4449"),
        "Snow" => new Color("d3ecf1"),
        "Ice" => new Color("90c3e8"),
        "Wood" or "Trunk" => new Color("9c6943"),
        "WoodPlatform" => new Color("b18567"),
        "Leaves" or "Leaf" => new Color("2d913b"),
        "CopperOre" => new Color("d17b50"),
        "IronOre" => new Color("ba998c"),
        "SilverOre" => new Color("d0dbe0"),
        "GoldOre" => new Color("ffdb46"),
        "MythrilOre" => new Color("52c9c0"),
        "OrichalcumOre" => new Color("d65f9a"),
        "CobaltOre" => new Color("3f7fd6"),
        "PalladiumOre" => new Color("d7813b"),
        "AdamantiteOre" => new Color("c13f52"),
        "TitaniumOre" => new Color("cfd7e3"),
        _ => new Color("818188"),
    };

    private Vector2I OverheadCenter => new Vector2I(_center.X, _center.Z) + _pan;
    private int Step => FullscreenOpen ? 1 << _topZoom : 1;

    private void RenderOverhead()
    {
        int step = Step;
        var origin = OverheadCenter - Vector2I.One * (AtlasSize * step / 2);
        byte bgAlpha = FullscreenOpen ? (byte)255 : (byte)0;
        _survey.StampOverheadMask(_overheadMask, AtlasSize, origin, step);
        for (int row = 0; row < AtlasSize; row++)
        {
            int rowBase = row * AtlasSize;
            int wy = origin.Y + row * step;
            for (int col = 0; col < AtlasSize; col++)
            {
                int idx = rowBase + col;
                int bo = idx * 4;
                if (_overheadMask[idx] == 0)
                {
                    _mapBytes[bo] = 0;
                    _mapBytes[bo + 1] = 0;
                    _mapBytes[bo + 2] = 0;
                    _mapBytes[bo + 3] = bgAlpha;
                    continue;
                }
                var p = new Vector2I(origin.X + col * step, wy);
                if (!_land.TryGetValue(p, out var color))
                {
                    var biome = BiomeRegistry.Data[BiomeDetector.GetGenerationBiome(p.X, p.Y)];
                    int h = BiomeDetector.GetPlayableSurfaceHeight(p.X, p.Y);
                    color = BlockColor(biome.SurfaceBlock, biome, true).Darkened(Math.Clamp(0.27f - (h - 50) * 0.015f, 0f, 0.65f));
                    if (h % 5 == 0) color = color.Darkened(0.08f);
                    if (_land.Count >= 65536) _land.Clear();
                    _land[p] = color;
                }
                _mapBytes[bo] = (byte)Math.Clamp((int)(color.R * 255f), 0, 255);
                _mapBytes[bo + 1] = (byte)Math.Clamp((int)(color.G * 255f), 0, 255);
                _mapBytes[bo + 2] = (byte)Math.Clamp((int)(color.B * 255f), 0, 255);
                _mapBytes[bo + 3] = (byte)Math.Clamp((int)(color.A * 255f), 0, 255);
            }
        }
        _map.SetData(AtlasSize, AtlasSize, false, Image.Format.Rgba8, _mapBytes);
        _mapTexture.Update(_map);
        _coordinates.Text = $"X {OverheadCenter.X}    Y {_center.Y}    Z {OverheadCenter.Y}";
    }

    private readonly List<TextureRect> _markers = [];
    private readonly List<(PlacedPylon Pylon, TextureRect Marker)> _pylonMarkers = [];
    private readonly List<(long PeerId, TextureRect Marker, int Team)> _teammateMarkers = [];
    private readonly List<TextureRect> _bossProxyMarkers = [];
    private Texture2D? _teamFaceIcon;
    public int TeammateMarkerCount => _teammateMarkers.Count;
    public int BossProxyMarkerCount => _bossProxyMarkers.Count;
    public long TeammateMarkerPeerIdAt(int index) =>
        index >= 0 && index < _teammateMarkers.Count ? _teammateMarkers[index].PeerId : 0;
    public int TeammateMarkerTeamAt(int index) =>
        index >= 0 && index < _teammateMarkers.Count ? _teammateMarkers[index].Team : 0;
    public Rect2 TeammateMarkerGlobalRect(long peerId)
    {
        foreach (var entry in _teammateMarkers)
            if (entry.PeerId == peerId && GodotObject.IsInstanceValid(entry.Marker))
                return entry.Marker.GetGlobalRect();
        return default;
    }
    private readonly Texture2D?[] _pylonIcons = new Texture2D?[11];
    private int _usedMarkers;
    private readonly List<Rect2> _occupied = new();

    public int PylonMarkerCount => _pylonMarkers.Count;
    public string PylonMarkerTypeForTest(int index) =>
        index >= 0 && index < _pylonMarkers.Count ? _pylonMarkers[index].Pylon.PylonType : string.Empty;
    public Rect2 PylonMarkerGlobalRect(int index) =>
        index >= 0 && index < _pylonMarkers.Count && GodotObject.IsInstanceValid(_pylonMarkers[index].Marker)
            ? _pylonMarkers[index].Marker.GetGlobalRect() : default;
    public string PylonMarkerTexturePath(int index)
    {
        if (index < 0 || index >= _pylonMarkers.Count) return string.Empty;
        var texture = _pylonMarkers[index].Marker.Texture;
        return texture is AtlasTexture atlas
            ? atlas.Atlas?.ResourcePath ?? string.Empty
            : texture?.ResourcePath ?? string.Empty;
    }

    public Vector2 CornerFrameLocalPosition => _corner.Position;
    public Vector2 TerrainLocalPosition => _terrain.Position;
    public Vector2 MapBackdropLocalPosition => _mapBackdrop.Position;
    public Vector2 MapBackdropSize => _mapBackdrop.Size;
    public Rect2 CornerFrameGlobalRectForTest => _corner.GetGlobalRect();
    public Vector2 ModeBarLocalPosition => _modeBar.Position;
    public bool ModeBarVisibleForTest => _modeBar.Visible;

    public Rect2 FrameButtonLocalRectForTest(string kind) =>
        _frameButtons.TryGetValue(kind, out var button)
            ? new Rect2(button.Position, button.Size)
            : new Rect2();

    public bool FrameButtonHasNormalTextureForTest(string kind) =>
        _frameButtons.TryGetValue(kind, out var button) && button.TextureNormal != null;

    public bool FrameButtonHoverTextureLoadedForTest(string kind) =>
        _frameButtons.TryGetValue(kind, out var button) && button.TextureHover != null;

    public Rect2 ModeButtonLocalRectForTest(int index) =>
        index >= 0 && index < _modes.Length && _modes[index] != null
            ? new Rect2(_modeBar.Position + _modes[index].Position, _modes[index].Size)
            : new Rect2();

    public float ModeButtonAlphaForTest(int index) =>
        index >= 0 && index < _modes.Length && _modes[index] != null ? _modes[index].Modulate.A : -1f;

    private Texture2D? PylonIcon(int style)
    {
        if (style < 0 || style >= _pylonIcons.Length) return null;
        return _pylonIcons[style] ??= Frame("Extra_182", 11, 1, style);
    }

    /// <summary>Test/showcase hook: synchronously survey the player's column and redraw map markers.</summary>
    public void RefreshMapForTest()
    {
        if (Player?.MainScene?.Terrain == null) return;
        var center = (Vector3I)Player.MainScene.Terrain.ToLocal(Player.GlobalPosition).Floor();
        _survey.Load(Player.MainScene.WorldName, Player.PlayerName);
        _survey.Visit(center);
        _center = center;
        _valid = true;
        _dirty = true;
        if (FullscreenOpen || _style == 2) RenderOverhead();
        if (_style != 0 || FullscreenOpen) UpdateMarkers();
    }

    private void UpdateMarkers()
    {
        _usedMarkers = 0;
        _pylonMarkers.Clear();
        _teammateMarkers.Clear();
        _bossProxyMarkers.Clear();
        bool section = CornerVisible;
        var view = section ? _terrain : FullscreenOpen ? _overhead : _overlay;
        _occupied.Clear();
        var playerPoint = view.Size * 0.5f - (section ? Vector2.Zero : (Vector2)_pan * (view.Size.X / (AtlasSize * Step)));
        var faceSize = Vector2.One * (section ? 16 : 28);
        _occupied.Add(new Rect2(playerPoint - faceSize / 2, faceSize));
        var terrain = Player.MainScene.Terrain;
        var tree = GetTree();
        for (int gIdx = 0; gIdx < MarkerGroups.Length; gIdx++)
        {
            string group = MarkerGroups[gIdx];
            if (!tree.HasGroup(group)) continue;
            bool isPlaced = gIdx < 2;
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Node3D entity || !GodotObject.IsInstanceValid(entity)) continue;
                var voxel = terrain.ToLocal(entity.GlobalPosition);
                if (section && Math.Abs(voxel.Z - _center.Z) > 9) continue;
                if (isPlaced && !_survey.SeenFromAbove((int)voxel.X, (int)voxel.Z)) continue;
                string? sprite = entity switch
                {
                    Npc { TypeId: "Guide" } => "NPC_Head_1",
                    Npc { TypeId: "Merchant" } => "NPC_Head_2",
                    Npc { TypeId: "Nurse" } => "NPC_Head_3",
                    Npc { TypeId: "GoblinTinkerer" } => "NPC_Head_9",
                    Npc { TypeId: "Tavernkeep" } => "NPC_Head_24",
                    Npc { TypeId: "BartenderUnconscious" } => "NPC_579",
                    Boss { TypeId: "EaterOfWorlds" } => "NPC_Head_Boss_2",
                    Boss { TypeId: "MoonLord" } => "NPC_Head_Boss_8",
                    Boss { TypeId: "WallOfFlesh" } => "NPC_Head_Boss_22",
                    Boss { TypeId: "KingSlime" } => "NPC_Head_Boss_7",
                    Boss { TypeId: "Skeletron" } => "NPC_Head_Boss_19",
                    Boss { TypeId: "DungeonGuardian" } => "NPC_Head_Boss_19",
                    Boss { TypeId: "BrainOfCthulhu" } => "NPC_Head_Boss_23",
                    Boss { TypeId: "QueenBee" } => "NPC_Head_Boss_14",
                    Boss { TypeId: "Retinazer" } => "NPC_Head_Boss_15",
                    Boss { TypeId: "Spazmatism" } => "NPC_Head_Boss_20",
                    Boss { TypeId: "TheDestroyer" } => "NPC_Head_Boss_25",
                    Boss { TypeId: "SkeletronPrime" } => "NPC_Head_Boss_18",
                    Boss { TypeId: "Plantera" } => "NPC_Head_Boss_11",
                    Boss { TypeId: "Golem" } => "NPC_Head_Boss_5",
                    Boss { TypeId: "LunaticCultist" } => "NPC_Head_Boss_24",
                    Boss { TypeId: "MourningWood" } => "NPC_Head_Boss_10",
                    Boss { TypeId: "Pumpking" } => "NPC_Head_Boss_13",
                    Boss { TypeId: "Everscream" } => "NPC_Head_Boss_3",
                    Boss { TypeId: "IceQueen" } => "NPC_Head_Boss_6",
                    Boss { TypeId: "SantaNK1" } => "NPC_Head_Boss_17",
                    Boss { TypeId: "MartianSaucer" } => "NPC_Head_Boss_9",
                    Boss { TypeId: "PirateShip" } => "NPC_491",
                    Boss { TypeId: "EyeOfCthulhu" } boss => boss.CurrentPhaseIndex > 0 ? "NPC_Head_Boss_1" : "NPC_Head_Boss_0",
                    PlacedChest chest => chest.ChestKey == "Golden" ? "Item_3885" : "Item_48",
                    PlacedTorch => "Item_8",
                    _ => null,
                };
                if (sprite != null) Marker(view, voxel, LocalAssets.Image(sprite), section,
                    group.StartsWith("placed") ? 7 : section ? 14 : 23, entity is Npc);
            }
        }
        var helmet = Player.Equipment.VanityArmor[0].ItemId ?? Player.Equipment.HeadArmor.ItemId;
        if (_face == null || helmet != _helmet)
        {
            _helmet = helmet;
            using var doll = PlayerAppearance.BuildCompositeFrame0(helmet, null, null);
            if (doll != null)
            {
                using var crop = doll.GetRegion(new Rect2I(6, 0, 28, 26));
                _face = ImageTexture.CreateFromImage(crop);
            }
        }
        Marker(view, _center, _face, section, section ? 16 : 28);
        Color pylonTint = PylonNetwork.FindNearestPylon(Player) != null
            ? Colors.White : new Color(0.5f, 0.5f, 0.5f, 0.55f);
        foreach (var node in GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon)) continue;
            var voxel = terrain.ToLocal(pylon.GlobalPosition);
            if (section && Math.Abs(voxel.Z - _center.Z) > 9) continue;
            if (!_survey.SeenFromAbove((int)voxel.X, (int)voxel.Z)) continue;
            var icon = PylonIcon(PylonTypes.MapStyleIndex(pylon.PylonType));
            if (icon == null) continue;
            var marker = Marker(view, voxel, icon, section, section ? 16 : 28);
            if (marker == null) continue;
            marker.Modulate = pylonTint;
            _pylonMarkers.Add((pylon, marker));
        }
        // Multiplayer: teammate player heads colored by team + network boss proxy icons.
        var net = Player.MainScene?.Network;
        if (net != null && net.SessionActive)
        {
            _teamFaceIcon ??= BuildTeamFaceIcon();
            foreach (var teammate in net.GetRemotePlayerMarkers())
            {
                var voxel = terrain.ToLocal(teammate.Position);
                if (section && Math.Abs(voxel.Z - _center.Z) > 9) continue;
                var marker = Marker(view, voxel, _teamFaceIcon, section, section ? 15 : 24);
                if (marker == null) continue;
                marker.Modulate = teammate.Team > 0 ? PlayerAppearance.TeamColor(teammate.Team) : Colors.White;
                marker.TooltipText = teammate.Name;
                _teammateMarkers.Add((teammate.PeerId, marker, teammate.Team));
            }
        }
        if (tree.HasGroup("network_proxy"))
        {
            foreach (var node in tree.GetNodesInGroup("network_proxy"))
            {
                if (node is not net.NetworkEntityProxy proxy || !GodotObject.IsInstanceValid(proxy) ||
                    !proxy.IsBoss || proxy.IsDead) continue;
                var voxel = terrain.ToLocal(proxy.GlobalPosition);
                if (section && Math.Abs(voxel.Z - _center.Z) > 9) continue;
                var icon = LocalAssets.Image(NetworkBossIconSprite(proxy.TypeId));
                if (icon == null) continue;
                var marker = Marker(view, voxel, icon, section, section ? 15 : 24);
                if (marker != null) _bossProxyMarkers.Add(marker);
            }
        }
        for (int i = _usedMarkers; i < _markers.Count; i++) _markers[i].Visible = false;
    }

    private Texture2D? BuildTeamFaceIcon()
    {
        using var doll = PlayerAppearance.BuildCompositeFrame0(null, null, null);
        if (doll == null) return null;
        using var crop = doll.GetRegion(new Rect2I(6, 0, 28, 26));
        return ImageTexture.CreateFromImage(crop);
    }

    private static string NetworkBossIconSprite(string typeId) => typeId switch
    {
        "KingSlime" => "NPC_Head_Boss_7",
        "EyeOfCthulhu" => "NPC_Head_Boss_0",
        "EaterOfWorlds" => "NPC_Head_Boss_2",
        "BrainOfCthulhu" => "NPC_Head_Boss_23",
        "QueenBee" => "NPC_Head_Boss_14",
        "Skeletron" or "DungeonGuardian" => "NPC_Head_Boss_19",
        "WallOfFlesh" => "NPC_Head_Boss_22",
        "TheDestroyer" => "NPC_Head_Boss_25",
        "Retinazer" => "NPC_Head_Boss_15",
        "Spazmatism" => "NPC_Head_Boss_20",
        "SkeletronPrime" => "NPC_Head_Boss_18",
        "Plantera" => "NPC_Head_Boss_11",
        "Golem" => "NPC_Head_Boss_5",
        "DukeFishron" => "NPC_Head_Boss_4",
        "LunaticCultist" => "NPC_Head_Boss_24",
        "MoonLord" => "NPC_Head_Boss_8",
        "EmpressOfLight" => "NPC_Head_Boss_37",
        "QueenSlime" => "NPC_Head_Boss_38",
        "Deerclops" => "NPC_Head_Boss_39",
        "Betsy" => "NPC_Head_Boss_34",
        "MourningWood" => "NPC_Head_Boss_10",
        "Pumpking" => "NPC_Head_Boss_13",
        "Everscream" => "NPC_Head_Boss_3",
        "IceQueen" => "NPC_Head_Boss_6",
        "SantaNK1" => "NPC_Head_Boss_17",
        "MartianSaucer" => "NPC_Head_Boss_9",
        "SolarPillar" => "NPC_Head_Boss_27",
        "VortexPillar" => "NPC_Head_Boss_28",
        "NebulaPillar" => "NPC_Head_Boss_29",
        "StardustPillar" => "NPC_Head_Boss_30",
        "PirateShip" => "NPC_491",
        _ => "NPC_Head_Boss_2",
    };

    private TextureRect? Marker(TextureRect view, Vector3 voxel, Texture2D? texture, bool section, int size, bool townNpc = false)
    {
        if (texture == null) return null;
        Vector2 pos = view.Size * 0.5f;
        pos += section
            ? new Vector2(voxel.X - _center.X, _center.Y - voxel.Y) * MapZoom
            : new Vector2(voxel.X - OverheadCenter.X, voxel.Z - OverheadCenter.Y) * (view.Size.X / (AtlasSize * Step));
        if (pos.X < 0 || pos.Y < 0 || pos.X >= view.Size.X || pos.Y >= view.Size.Y) return null;
        if (_markers.Count <= _usedMarkers) _markers.Add(Picture(view, $"Marker_{_usedMarkers}", texture));
        var marker = _markers[_usedMarkers++];
        if (marker.GetParent() != view) marker.Reparent(view, false);
        marker.Visible = true;
        marker.Texture = texture;
        marker.Size = (texture.GetSize() * (size / (float)Math.Max(texture.GetWidth(), texture.GetHeight()))).Round();
        marker.Position = (pos - marker.Size * 0.5f).Round();
        marker.Modulate = Colors.White;
        if (!townNpc) return marker;

        // Only displace overlapping portraits. Keep the player and world objects anchored.
        var bounds = new Rect2(Vector2.Zero, view.Size);
        var best = marker.GetRect();
        float distance = float.PositiveInfinity;
        for (int row = -2; row <= 2; row++)
            for (int col = -2; col <= 2; col++)
            {
                float score = col * col + row * row;
                if (score >= distance) continue;
                var candidate = new Rect2(marker.Position + new Vector2(col, row) * (size + 2), marker.Size);
                if (!bounds.Encloses(candidate)) continue;
                bool free = true;
                foreach (var rect in _occupied)
                    if (rect.Intersects(candidate)) { free = false; break; }
                if (!free) continue;
                best = candidate;
                distance = score;
            }
        marker.Position = best.Position;
        _occupied.Add(best);
        return marker;
    }

    public override void _ExitTree() => _survey.Save();
}
