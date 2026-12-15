using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// A placed 3D Terraria Torch: renders the vanilla Item_8 pixel sprite as a billboard.
/// Its warm light is emitted into the voxel RGB light grid (see <see cref="world.LightingSystem"/>)
/// instead of a per-torch OmniLight3D, removing the engine's per-room light count limit.
/// </summary>
public partial class PlacedTorch : Node3D
{
    public override void _Ready()
    {
        base._Ready();

        var quad = new MeshInstance3D
        {
            Name = "TorchSprite",
            Position = new Vector3(0f, 0.28f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(0.42f, 0.56f) },
        };
        var tex = ItemArt.Icon("Torch");
        if (tex != null)
        {
            quad.MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(1f, 0.96f, 0.86f, 1f),
            };
        }
        AddChild(quad);
    }
}
