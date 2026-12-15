using System;
using System.Collections.Generic;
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
    private readonly Dictionary<Vector2I, Color> _land = [];
    private Control _corner = null!;
    private Control _modeBar = null!;
    private TextureRect _terrain = null!;
    private Control _full = null!;
    private Label _coordinates = null!;
    private TextureRect _overhead = null!;
    private TextureRect _overlay = null!;
    private Image _slice = null!;
    private Image _map = null!;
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
        _terrain = Picture(_corner, "MinimapPixels", _sliceTexture, 8, 12);
        _terrain.ClipContents = true;
        Picture(_corner, "DefaultFrame", LocalAssets.Image(Skin + "Frame"));
        MapButton("Reset", 158, 252, () => SetZoom(1));
        MapButton("ZoomOut", 184, 252, () => SetZoom(_zoom - 1));
        MapButton("ZoomIn", 210, 252, () => SetZoom(_zoom + 1));

        _modeBar = Layer(this, "MapModes");
        for (int i = 0; i < _modes.Length; i++)
        {
            int index = i;
            _modes[i] = ImageAction(_modeBar, $"MapMode_{i}", LocalAssets.Image($"Map_{i}"), i * 32, 0,
                () => { if (index == 0) ToggleFullscreenMap(); else SetStyle(index - 1); },
                LocalAssets.Image($"Map_{i + 4}"));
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
    }

    public void LayoutMap(bool inventory)
    {
        _corner.Position = new Vector2(Size.X - 300, 78);
        _modeBar.Position = new Vector2(Size.X - 440, 40);
        _modeBar.Visible = inventory && !FullscreenOpen;
        _overhead.Size = Vector2.One * Math.Max(Size.X, Size.Y);
        _overhead.Position = ((Size - _overhead.Size) / 2).Round();
        _overlay.Size = Vector2.One * Size.Y;
        _overlay.Position = ((Size - _overlay.Size) / 2).Round();
    }

    private void MapButton(string kind, int x, int y, Action action)
    {
        var button = ImageAction(_corner, kind, LocalAssets.Image(Skin + "Button_" + kind), x - 9, y - 9, action);
        button.MouseEntered += () => button.Modulate = new Color(1.35f, 1.35f, 1.35f);
        button.MouseExited += () => button.Modulate = Colors.White;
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
        for (int i = 0; i < _modes.Length; i++)
            _modes[i].Modulate = new Color(1, 1, 1, i == style + 1 ? 0.86f : 0.54f);
        _dirty = true;
        if (IsNodeReady()) ModeChanged?.Invoke();
    }

    public void ToggleMinimapVisible() => SetStyle((_style + 1) % 3);

    public void ToggleFullscreenMap()
    {
        _full.Visible = !_full.Visible;
        _dragging = false;
        _pan = Vector2I.Zero;
        _dirty = true;
        ModeChanged?.Invoke();
    }

    private void OnMapInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mouse)
        {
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
        _slice.Fill(Colors.Black);
        float zoom = MapZoom;
        var main = Player.MainScene;
        var terrain = main.Terrain;
        using var tool = terrain.GetVoxelTool();
        var start = _center - new Vector3I(52, 24, 0);
        tool.Copy(start, _voxels, 1, withMetadata: false);
        var extent = Mathf.CeilToInt(120 / zoom);
        var sky = main.IsNight ? new Color("292c65") : new Color("88afff");
        foreach (var place in _survey.NearbySection(_center, extent))
        {
            int from = Math.Max(place.X - 49, _center.X - extent);
            int to = Math.Min(place.X + 49, _center.X + extent);
            for (int x = from; x <= to; x++)
            {
                int ground = BiomeDetector.GetSurfaceHeight(x, _center.Z);
                int top = Math.Min(place.Y + 19, _center.Y + extent);
                int bottom = Math.Max(place.Y - 19, _center.Y - extent);
                bool aboveGround = place.Y >= ground - 4;
                int depth = 0;
                for (int y = top; y >= bottom; y--)
                {
                    int dx = x - start.X, dy = y - start.Y;
                    bool live = dx is >= 0 and < 105 && dy is >= 0 and < 50;
                    string block = live ? Blocks.Id((int)_voxels.GetVoxel(dx, dy, 0, 0))
                        : y > ground ? "Air" : y == ground ? "Grass" : "Dirt";
                    bool air = block == "Air";
                    if (!air && block is not ("Trunk" or "Leaves" or "Leaf")) depth++;
                    int d2 = (place.X - x) * (place.X - x) + (place.Y - y) * (place.Y - y);
                    float light = Math.Max(1f - depth * 0.155f, 1 - d2 / 104f);
                    if (!aboveGround && y < ground) light = 1 - d2 / 132f;
                    if (light <= 0) continue;
                    var color = air
                        ? (y > ground ? sky.Lerp(new Color("5554fa"), Math.Clamp((y - ground) / 45f, 0, 1)) : new Color("493731"))
                        : BlockColor(block);
                    color = color.Darkened(1 - Math.Min(1, light));
                    int px = Mathf.FloorToInt(120 + (x - _center.X) * zoom);
                    int py = Mathf.FloorToInt(120 - (y - _center.Y) * zoom);
                    int right = Mathf.FloorToInt(120 + (x - _center.X + 1) * zoom);
                    int end = Mathf.FloorToInt(120 - (y - _center.Y - 1) * zoom);
                    var rect = new Rect2I(px, py, right - px, end - py).Intersection(new Rect2I(0, 0, Window, Window));
                    if (rect.HasArea()) _slice.FillRect(rect, color);
                }
            }
        }
        _sliceTexture.Update(_slice);
    }

    private static Color BlockColor(string block) => block switch
    {
        "Grass" => new Color("57cc2d"),
        "Dirt" => new Color("976242"),
        "Sand" or "Sandstone" => new Color("e6cf80"),
        "Mud" => new Color("755039"),
        "Snow" => new Color("e8f7ff"),
        "Ice" => new Color("85c9fd"),
        "Wood" or "Trunk" => new Color("9c6943"),
        "Leaves" or "Leaf" => new Color("2d913b"),
        "CopperOre" => new Color("d17b50"),
        "IronOre" => new Color("ba998c"),
        "SilverOre" => new Color("d0dbe0"),
        "GoldOre" => new Color("ffdb46"),
        _ => new Color("818188"),
    };

    private Vector2I OverheadCenter => new Vector2I(_center.X, _center.Z) + _pan;
    private int Step => FullscreenOpen ? 1 << _topZoom : 1;

    private void RenderOverhead()
    {
        int step = Step;
        var origin = OverheadCenter - Vector2I.One * (AtlasSize * step / 2);
        _map.Fill(FullscreenOpen ? Colors.Black : Colors.Transparent);
        _survey.StampOverhead(_map, origin, step);
        for (int row = 0; row < AtlasSize; row++)
        for (int col = 0; col < AtlasSize; col++)
        {
            if (_map.GetPixel(col, row).R == 0) continue;
            var p = origin + new Vector2I(col, row) * step;
            if (!_land.TryGetValue(p, out var color))
            {
                var biome = BiomeRegistry.Data[BiomeDetector.GetGenerationBiome(p.X, p.Y)];
                int h = BiomeDetector.GetSurfaceHeight(p.X, p.Y, biome);
                color = BlockColor(biome.SurfaceBlock).Darkened(Math.Clamp(0.27f - (h - 50) * 0.015f, 0f, 0.65f));
                if (h % 5 == 0) color = color.Darkened(0.08f);
                if (_land.Count >= 65536) _land.Clear();
                _land[p] = color;
            }
            _map.SetPixel(col, row, color);
        }
        _mapTexture.Update(_map);
        _coordinates.Text = $"X {OverheadCenter.X}    Y {_center.Y}    Z {OverheadCenter.Y}";
    }

    private readonly List<TextureRect> _markers = [];
    private int _usedMarkers;

    private void UpdateMarkers()
    {
        _usedMarkers = 0;
        bool section = CornerVisible;
        var view = section ? _terrain : FullscreenOpen ? _overhead : _overlay;
        var terrain = Player.MainScene.Terrain;
        foreach (var group in new[] { "placed_chest", "placed_torch", "npc", "boss" })
        {
            foreach (var node in GetTree().GetNodesInGroup(group))
            {
                if (node is not Node3D entity || !GodotObject.IsInstanceValid(entity)) continue;
                var voxel = terrain.ToLocal(entity.GlobalPosition);
                if (section && Math.Abs(voxel.Z - _center.Z) > 9) continue;
                if (group.StartsWith("placed") && !_survey.SeenFromAbove((int)voxel.X, (int)voxel.Z)) continue;
                string? sprite = entity switch
                {
                    Npc { TypeId: "Guide" } => "NPC_Head_1",
                    Npc { TypeId: "Merchant" } => "NPC_Head_2",
                    Npc { TypeId: "Nurse" } => "NPC_Head_3",
                    Boss { TypeId: "KingSlime" } => "NPC_Head_Boss_7",
                    Boss { TypeId: "Skeletron" } => "NPC_Head_Boss_19",
                    Boss boss => boss.CurrentPhaseIndex > 0 ? "NPC_Head_Boss_1" : "NPC_Head_Boss_0",
                    PlacedChest => "Item_48",
                    PlacedTorch => "Item_8",
                    _ => null,
                };
                if (sprite != null) Marker(view, voxel, LocalAssets.Image(sprite), section,
                    group.StartsWith("placed") ? 7 : section ? 14 : 23);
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
        for (int i = _usedMarkers; i < _markers.Count; i++) _markers[i].Visible = false;
    }

    private void Marker(TextureRect view, Vector3 voxel, Texture2D? texture, bool section, int size)
    {
        if (texture == null) return;
        Vector2 pos = view.Size * 0.5f;
        pos += section
            ? new Vector2(voxel.X - _center.X, _center.Y - voxel.Y) * MapZoom
            : new Vector2(voxel.X - OverheadCenter.X, voxel.Z - OverheadCenter.Y) * (view.Size.X / (AtlasSize * Step));
        if (pos.X < 0 || pos.Y < 0 || pos.X >= view.Size.X || pos.Y >= view.Size.Y) return;
        if (_markers.Count <= _usedMarkers) _markers.Add(Picture(view, $"Marker_{_usedMarkers}", texture));
        var marker = _markers[_usedMarkers++];
        if (marker.GetParent() != view) marker.Reparent(view, false);
        marker.Visible = true;
        marker.Texture = texture;
        marker.Size = (texture.GetSize() * (size / (float)Math.Max(texture.GetWidth(), texture.GetHeight()))).Round();
        marker.Position = (pos - marker.Size * 0.5f).Round();
    }

    public override void _ExitTree() => _survey.Save();
}
