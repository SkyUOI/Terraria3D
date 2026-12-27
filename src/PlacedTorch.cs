using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// A placed 3D Terraria Torch: renders the vanilla Item_8 (or biome torch) pixel sprite as a billboard.
/// Its warm light is emitted into the voxel RGB light grid (see <see cref="world.LightingSystem"/>)
/// instead of a per-torch OmniLight3D, removing the engine's per-room light count limit.
/// Torch God minigame torches are temporarily extinguished via <see cref="SetLit"/>.
/// </summary>
public partial class PlacedTorch : Node3D
{
    /// <summary>Vanilla TorchID style index: 0 Torch, 7 Demon, 9 Ice, 13 Bone, 16 Desert, 18 Corrupt, 19 Crimson, 20 Hallowed, 21 Jungle, 22 Mushroom, 23 Shimmer.</summary>
    [Export]
    public int TorchStyle { get; set; }
    public bool IsNetworkProxy { get; set; }
    public bool IsLit { get; private set; } = true;
    public Color LightColor => TorchGodCatalog.StyleLightColor(TorchStyle);
    public string IconItemId => TorchGodCatalog.StyleItemId(TorchStyle);

    private StandardMaterial3D? _material;

    private static long _revision;
    /// <summary>Monotonic change counter used by LightingSystem to avoid scanning the whole
    /// placed_torch group every lighting check frame.</summary>
    public static long Revision => _revision;
    private static void MarkChanged() => _revision++;

    public override void _Ready()
    {
        base._Ready();
        MarkChanged();

        var quad = new MeshInstance3D
        {
            Name = "TorchSprite",
            Position = new Vector3(0f, 0.28f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(0.42f, 0.56f) },
        };
        var tex = ItemIcons.Icon(IconItemId) ?? ItemIcons.Icon("Torch");
        _material = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1f, 0.96f, 0.86f, 1f),
        };
        quad.MaterialOverride = _material;
        AddChild(quad);
        ApplyLitVisual();
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        MarkChanged();
    }

    /// <summary>Extinguish or relight this torch (vanilla Torch God frameX += 66 / -= 66).</summary>
    public void SetLit(bool lit)
    {
        if (IsLit != lit)
        {
            IsLit = lit;
            MarkChanged();
        }
        ApplyLitVisual();
    }

    public void SetTorchStyle(int style)
    {
        if (TorchStyle != style)
        {
            TorchStyle = style;
            MarkChanged();
        }
        if (_material != null)
        {
            var tex = ItemIcons.Icon(IconItemId) ?? ItemIcons.Icon("Torch");
            if (tex != null) _material.AlbedoTexture = tex;
        }
    }

    private void ApplyLitVisual()
    {
        if (_material == null) return;
        _material.AlbedoColor = IsLit
            ? new Color(1f, 0.96f, 0.86f, 1f)
            : new Color(0.22f, 0.23f, 0.28f, 0.72f);
        _material.Transparency = IsLit
            ? BaseMaterial3D.TransparencyEnum.AlphaScissor
            : BaseMaterial3D.TransparencyEnum.Alpha;
        _material.AlphaScissorThreshold = 0.5f;
    }
}
