using Godot;
using Terraria3D.items;

namespace Terraria3D.net;

/// <summary>Visual client-side mirror of a host-authoritative dropped item.</summary>
public partial class NetworkDropProxy : Node3D
{
    public long NetId { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public int Amount { get; set; } = 1;

    private float _clock;
    private MeshInstance3D? _mesh;

    public override void _Ready()
    {
        AddToGroup("network_drop_proxy");
        var tex = ItemArt.Icon(ItemId);
        _mesh = new MeshInstance3D
        {
            Name = "DropVisual",
            Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.45f) },
            Position = new Vector3(0, 0.2f, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
    }

    public void SetWorldPosition(Vector3 pos)
    {
        if (IsInsideTree()) GlobalPosition = pos;
        else Position = pos;
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        if (_mesh != null)
            _mesh.Position = new Vector3(0, 0.2f + Mathf.Sin(_clock * 4f) * 0.06f, 0);
    }
}
