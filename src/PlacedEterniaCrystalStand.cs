using Godot;

namespace Terraria3D;

/// <summary>
/// Placeable Eternia Crystal Stand (vanilla tile 466 / item 3816). Rendered with the
/// authentic 5x4-tile Tiles_466 sprite at vanilla pixel scale; holds the Eternia Crystal
/// and persists in world_state.json.
/// </summary>
public partial class PlacedEterniaCrystalStand : Node3D
{
    public const float PixelWorldSize = 0.03125f;
    public const float SpriteWidthPx = 90f;
    public const float SpriteHeightPx = 72f;
    public const float CrystalAnchorHeight = 1.55f;

    public Vector3I VoxelPos { get; set; }
    public Vector3 CrystalAnchor => GlobalPosition + Vector3.Up * CrystalAnchorHeight;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_eternia_stand");
        if (GetParent() is Main standMain)
            standMain.SpatialIndex.RegisterEterniaStand(this);
        BuildVisual();
    }

    public override void _ExitTree()
    {
        if (GetParent() is Main standMain)
            standMain.SpatialIndex.UnregisterEterniaStand(this);
        base._ExitTree();
    }

    private void BuildVisual()
    {
        var texture = LocalAssets.Image("Tiles_466");
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        AddChild(new MeshInstance3D
        {
            Name = "StandQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(SpriteWidthPx, SpriteHeightPx) * PixelWorldSize,
            },
            Position = new Vector3(0f, SpriteHeightPx * PixelWorldSize * 0.5f, 0f),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
