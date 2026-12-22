using Godot;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Shared world-drop art. The owner retains physics and pickup authority.</summary>
internal static class DropVisual
{
    private const string Directory = "res://src/items/models/";
    private static readonly HashSet<string> Models = new(System.StringComparer.Ordinal);

    public static void Register(content.TerrariaMod mod)
    {
        Models.Clear();
        foreach (string pickup in new[] { "Heart", "Star" })
            if (!mod.Registry.ItemsMutable.ContainsKey(pickup))
                mod.AddItem(pickup, new ItemType(pickup, ItemCategory.Material, 1));
        foreach (string file in ResourceLoader.ListDirectory(Directory))
        {
            if (!file.EndsWith(".res", System.StringComparison.Ordinal)) continue;
            string id = file[..^4];
            Models.Add(id);
            // ItemID.Deprecated includes 3978. Keep its art for display only.
            if (id == "ColorOnlyDye") continue;
            // Preserve all existing item behavior. New entries support carrying only.
            if (!mod.Registry.ItemsMutable.ContainsKey(id))
            {
                if (PlayerAppearance.IsDyeItem(id))
                    mod.AddItem(id, new ItemType(id, ItemCategory.Consumable, 99, IsConsumable: true,
                        Tooltip: "Applies a dye tint to equipped armor"));
                else
                    mod.AddItem(id, new ItemType(id, ItemCategory.Material, 9999)); // Item.CommonMaxStack
            }
        }
    }

    private static ArrayMesh? Model(string id) =>
        Models.Contains(id) ? GD.Load<ArrayMesh>($"{Directory}{id}.res") : null;

    internal static ArrayMesh? ModelFor(string id) => Model(id);

    public static Texture2D? Icon(string id) =>
        Model(id)?.GetMeta("inventory_icon").As<Texture2D>();

    public static MeshInstance3D Create(string id)
    {
        var visual = new MeshInstance3D { Name = "DropVisual" };
        if (Model(id) is { } mesh)
        {
            var bounds = mesh.GetAabb();
            // One logical voxel spans two vanilla pixels. Cap at the old pickup footprint.
            float scale = Mathf.Min(0.0625f, 0.45f / bounds.Size[(int)bounds.Size.MaxAxisIndex()]);
            visual.Mesh = mesh;
            visual.Scale = Vector3.One * scale;
            return visual;
        }
        if (ItemArt.Icon(id) is not { } icon)
        {
            visual.Mesh = new BoxMesh { Size = Vector3.One * 0.25f };
            return visual;
        }
        visual.Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.45f) };
        visual.MaterialOverride = new StandardMaterial3D
        {
            AlbedoTexture = icon,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        };
        return visual;
    }

    public static void Animate(MeshInstance3D visual, float time, float billboardHeight)
    {
        float height = billboardHeight;
        if (visual.Mesh is ArrayMesh mesh)
        {
            visual.Rotation = new Vector3(0, time, 0);
            height = 0.12f - mesh.GetAabb().GetCenter().Y * visual.Scale.Y;
        }
        visual.Position = Vector3.Up * (height + Mathf.Sin(time * 4f) * 0.06f);
    }
}
