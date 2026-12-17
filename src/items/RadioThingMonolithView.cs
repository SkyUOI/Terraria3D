using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla TileID 733 Radio Thing monolith visual: 3x3 tile object whose 108x54 sheet holds
/// two 54x54 frame states (active left, inactive right). Placed as a voxel block and rendered
/// as a fixed-Y pixel billboard at the cell bottom (SpecialEquipmentController lifecycle).
/// </summary>
public partial class RadioThingMonolithView : Node3D
{
    public const string SheetName = "Tiles_733";
    public const float TilePixelWorldSize = 0.03125f; // 16 px = 0.5 m
    public const int FrameSize = 54;

    public Vector3I VoxelPos { get; set; }
    public bool IsOn { get; private set; } = true;
    public string SheetTextureName => SheetName;
    public string FrameState => IsOn ? "Active" : "Inactive";
    public bool HasVisual => _mesh != null && _material != null;

    private MeshInstance3D? _mesh;
    private StandardMaterial3D? _material;
    private ImageTexture? _activeTexture;
    private ImageTexture? _inactiveTexture;
    private OmniLight3D? _light;

    public void Configure(Vector3 worldBottom)
    {
        var raw = LocalAssets.RawImage(SheetName);
        if (raw != null && raw.GetWidth() >= FrameSize * 2 && raw.GetHeight() >= FrameSize)
        {
            _activeTexture = ImageTexture.CreateFromImage(raw.GetRegion(new Rect2I(0, 0, FrameSize, FrameSize)));
            _inactiveTexture = ImageTexture.CreateFromImage(raw.GetRegion(new Rect2I(FrameSize, 0, FrameSize, FrameSize)));
        }
        _material = new StandardMaterial3D
        {
            AlbedoTexture = _activeTexture,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.30f, 0.18f),
            EmissionEnergyMultiplier = 0.35f,
        };
        float width = FrameSize * TilePixelWorldSize;
        float height = FrameSize * TilePixelWorldSize;
        _mesh = new MeshInstance3D
        {
            Name = "RadioThingMonolithQuad",
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            MaterialOverride = _material,
            Position = new Vector3(0f, height * 0.5f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
        _light = new OmniLight3D
        {
            Name = "RadioThingMonolithGlow",
            Position = new Vector3(0f, height * 0.55f, 0f),
            LightColor = new Color(1f, 0.42f, 0.26f),
            LightEnergy = 0.7f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        GlobalPosition = worldBottom;
        ApplyState();
    }

    public void SetOn(bool on)
    {
        IsOn = on;
        ApplyState();
    }

    public void Toggle() => SetOn(!IsOn);

    private void ApplyState()
    {
        if (_material != null)
            _material.AlbedoTexture = IsOn ? _activeTexture : _inactiveTexture;
        if (_light != null)
            _light.Visible = IsOn;
    }
}
