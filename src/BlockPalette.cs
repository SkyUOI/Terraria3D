using System;
using Godot;

namespace Terraria3D;

/// <summary>One shared material. Column 0 is the side, 1 the top, 2 the bottom.</summary>
internal static class BlockPalette
{
    // Indices already in blocks_library.tres stay fixed. Append new entries to
    // keep the numeric model IDs of player edits stable across sessions.
    private static readonly (string Id, int Tile, string Color)[] Palette =
    [
        ("Dirt", 0, "96634c"),
        ("Grass", 2, "60af38"),
        ("Stone", 1, "81818b"),
        ("Sand", 53, "eacc83"),
        ("Sandstone", 396, "d38f59"),
        ("Snow", 147, "d5f0ff"),
        ("Ice", 161, "789deb"),
        ("Mud", 59, "644532"),
        ("Trunk", 191, "885234"),
        ("Leaves", 192, "368b3b"),
        ("Wood", 30, "c48852"),
        ("CopperOre", 7, "be7342"),
        ("IronOre", 6, "9c897b"),
        ("SilverOre", 9, "becace"),
        ("GoldOre", 8, "edbd46"),
        ("Obsidian", 56, "3c3157"),
        ("HoneyBlock", 229, "e6a52c"),
        ("CrispyHoneyBlock", 230, "c98732"),
        ("Ebonstone", 25, "4b3a5e"),
        ("Crimstone", 203, "7a2c38"),
        ("FleshBlock", 195, "8f3340"),
        ("BlueDungeonBrick", 41, "3b5a94"),
        ("PinkDungeonBrick", 44, "b35b86"),
        ("GreenDungeonBrick", 43, "4f8860"),
        ("LihzahrdBrick", 226, "a06c36")
    ];

    private static bool _installed;

    public static void Install(VoxelBlockyLibrary library)
    {
        if (_installed) return;
        const int pixels = 16;
        var size = new Vector2I(3, Palette.Length);
        using var atlas = Image.CreateEmpty(size.X * pixels, size.Y * pixels, false, Image.Format.Rgba8);
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_atlas.gdshader"),
        };
        material.SetShaderParameter("atlas_size", (Vector2)size);
        material.SetShaderParameter("grass_row", (float)Array.FindIndex(Palette, p => p.Id == "Grass"));
        material.SetShaderParameter("leaf_row", (float)Array.FindIndex(Palette, p => p.Id == "Leaves"));

        for (int row = 0; row < Palette.Length; row++)
        {
            var (id, tile, color) = Palette[row];
            string name = id.ToLowerInvariant();
            int index = library.GetModelIndexFromResourceName(name);
            var cube = index >= 0 ? (VoxelBlockyModelCube)library.GetModel((uint)index)
                : new VoxelBlockyModelCube { ResourceName = name };
            if (index < 0) library.AddModel(cube);
            cube.MeshOrthoRotationIndex = 0;
            cube.AtlasSizeInTiles = size;
            cube.SetMaterialOverride(0, material);
            for (int face = 0; face < 6; face++)
            {
                var side = (VoxelBlockyModel.Side)face;
                int col = side switch
                {
                    VoxelBlockyModel.Side.PositiveY => 1,
                    VoxelBlockyModel.Side.NegativeY => 2,
                    _ => 0
                };
                cube.SetTile(side, new Vector2I(col, row));
            }

            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            for (int y = 0; y < pixels; y++)
            for (int x = 0; x < pixels; x++)
            {
                var pixel = new Color(color);
                float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                pixel = new Color(pixel.R + variation, pixel.G + variation, pixel.B + variation);
                if (source != null)
                    pixel = Sample(source, x + 18, y + 18, pixel);
                if (id == "Leaves")
                    pixel = new Color("224a29").Lerp(new Color("73b840"), Mathf.Clamp(pixel.G, 0f, 1f));
                var side = pixel;
                var top = pixel;
                var bottom = pixel;
                if (id == "Grass")
                {
                    bottom = atlas.GetPixel(x, y);
                    top = new Color(color).Lightened((variation + 0.1f) * 0.6f);
                    side = y <= 3 + (x * 7 % 3) ? top : bottom;
                    if (source != null)
                    {
                        side = Sample(source, x + 18, y, side);
                        var sample = Sample(source, x + 144, y + 234, top);
                        top = GrassColor(sample, variation);
                        if (side.G > side.R * 1.2f) side = GrassColor(side, variation);
                    }
                }
                atlas.SetPixel(x, row * pixels + y, side);
                atlas.SetPixel(x + pixels, row * pixels + y, top);
                atlas.SetPixel(x + 2 * pixels, row * pixels + y, bottom);
            }
        }
        material.SetShaderParameter("atlas", ImageTexture.CreateFromImage(atlas));
        library.Bake();
        _installed = true;
    }

    private static Color GrassColor(Color sample, float variation)
    {
        // Map the 2D sprite's high-contrast greens into a sunlit 3D palette.
        float intensity = Mathf.Clamp(sample.G + variation * 0.8f, 0, 1);
        return new Color("386327").Lerp(new Color("8bcc49"), intensity);
    }

    private static Color Sample(Image image, int x, int y, Color fallback)
    {
        if (x >= image.GetWidth() || y >= image.GetHeight()) return fallback;
        var sample = image.GetPixel(x, y);
        return sample.A < 0.5f ? fallback : sample;
    }
}
