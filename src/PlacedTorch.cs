using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// A placed 3D Terraria Torch: renders the vanilla Item_8 pixel sprite as a billboard
/// and casts a warm flickering 3D <see cref="OmniLight3D"/> to illuminate nights and caves.
/// </summary>
public partial class PlacedTorch : Node3D
{
    private OmniLight3D _light = null!;
    private float _phase;

    public override void _Ready()
    {
        base._Ready();
        _phase = (float)GD.RandRange(0.0, Mathf.Tau);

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
                EmissionEnabled = true,
                Emission = new Color(1f, 0.62f, 0.22f),
                EmissionEnergyMultiplier = 1.4f,
            };
        }
        AddChild(quad);

        _light = new OmniLight3D
        {
            Name = "TorchLight",
            Position = new Vector3(0f, 0.45f, 0f),
            LightColor = new Color(1f, 0.72f, 0.36f),
            LightEnergy = 2.6f,
            OmniRange = 9.5f,
            OmniAttenuation = 1.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        _phase += (float)delta * 9.5f;
        _light.LightEnergy = 2.45f + Mathf.Sin(_phase) * 0.22f + Mathf.Sin(_phase * 2.3f) * 0.10f;
    }
}
