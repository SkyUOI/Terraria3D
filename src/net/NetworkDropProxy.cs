using Godot;
using Terraria3D.items;

namespace Terraria3D.net;

/// <summary>Visual client-side mirror of a host-authoritative dropped item.</summary>
public partial class NetworkDropProxy : Node3D
{
    public long NetId { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public int Amount { get; set; } = 1;
    public MultiplayerManager? Network { get; set; }

    private float _clock;
    private float _age;
    private float _requestCooldown;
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
        float dt = (float)delta;
        _clock += dt;
        _age += dt;
        _requestCooldown = Mathf.Max(0f, _requestCooldown - dt);
        if (_mesh != null)
            _mesh.Position = new Vector3(0, 0.2f + Mathf.Sin(_clock * 4f) * 0.06f, 0);

        // Dropped items are claimed on the host. The client asks once it is standing
        // next to the replicated drop with inventory space; the host validates range
        // and removes the drop exactly once.
        if (_requestCooldown <= 0f && _age >= 0.85f && Network != null && Network.IsClient &&
            GetTree()?.CurrentScene is Main main && main.Player != null &&
            GodotObject.IsInstanceValid(main.Player))
        {
            if (main.Player.GlobalPosition.DistanceTo(GlobalPosition) <= 1.65f &&
                main.Player.Inventory.CanAdd(ItemId, Amount))
            {
                _requestCooldown = 0.35f;
                Network.RequestDropPickup(NetId);
            }
        }
    }
}
