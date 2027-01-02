using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D;

internal static partial class BlockPalette
{
    private const float CubeDropScale = 0.30f;
    private const float PlatformDropScale = 0.36f;

    private static readonly string[] DropCopiedParams =
    [
        "atlas", "atlas_size", "atlas_variants",
        "light_volume", "light_volume_enabled", "light_origin", "light_size",
        "far_sun_exposure", "far_sun_min_y", "sun_light", "ambient_light",
        "sun_direction", "tile_color_tint", "horizon_fog_color",
        "horizon_fog_start", "horizon_fog_end", "horizon_fog_strength",
    ];

    private static readonly string[] VoxelDropCopiedParams =
    [
        "light_volume", "light_volume_enabled", "light_origin", "light_size",
        "far_sun_exposure", "far_sun_min_y", "sun_light", "ambient_light",
        "sun_direction", "tile_color_tint", "horizon_fog_color",
        "horizon_fog_start", "horizon_fog_end", "horizon_fog_strength",
    ];

    private static ShaderMaterial? _blockDropMaterial;
    private static ShaderMaterial? _voxelDropMaterial;
    private static readonly Dictionary<(string ItemId, string BlockId), (ArrayMesh Mesh, float Scale)> BlockDropCache = new();

    private static ShaderMaterial? FindBlockAtlasSourceMaterial()
    {
        foreach (var material in LightingMaterials)
        {
            if (material.Shader?.ResourcePath.EndsWith("block_atlas.gdshader", StringComparison.Ordinal) == true &&
                material.GetShaderParameter("atlas").VariantType != Variant.Type.Nil)
            {
                return material;
            }
        }
        int dirtModel = Blocks.Model("Dirt");
        if (dirtModel > 0 &&
            Blocks.Library.GetModel((uint)dirtModel)?.GetMaterialOverride(0) is ShaderMaterial fallback &&
            fallback.GetShaderParameter("atlas").VariantType != Variant.Type.Nil)
        {
            return fallback;
        }
        return null;
    }

    private static ShaderMaterial? GetOrCreateBlockDropMaterial(VoxelBlockyModel model)
    {
        if (_blockDropMaterial != null) return _blockDropMaterial;
        var source = model.GetMaterialOverride(0) as ShaderMaterial;
        if (source == null || source.GetShaderParameter("atlas").VariantType == Variant.Type.Nil)
            source = FindBlockAtlasSourceMaterial();
        if (source == null || source.GetShaderParameter("atlas").VariantType == Variant.Type.Nil)
            return null;
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/block_drop.gdshader"),
        };
        foreach (string param in DropCopiedParams)
            material.SetShaderParameter(param, source.GetShaderParameter(param));
        material.SetShaderParameter("block_size", Constants.BlockSize);
        LightingMaterials.Add(material);
        _blockDropMaterial = material;
        return material;
    }

    private static ShaderMaterial? GetOrCreateVoxelDropMaterial()
    {
        if (_voxelDropMaterial != null) return _voxelDropMaterial;
        var source = FindBlockAtlasSourceMaterial();
        if (source == null) return null;
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/item_drop_voxel.gdshader"),
        };
        foreach (string param in VoxelDropCopiedParams)
            material.SetShaderParameter(param, source.GetShaderParameter(param));
        material.SetShaderParameter("block_size", Constants.BlockSize);
        LightingMaterials.Add(material);
        _voxelDropMaterial = material;
        return material;
    }

    internal static ArrayMesh? GetOrCreateBlockDropMesh(
        string blockId, string itemId, Texture2D? icon, out float dropScale)
    {
        dropScale = CubeDropScale;
        int modelIdx = Blocks.Model(blockId);
        if (modelIdx <= 0) return null;

        var cacheKey = (itemId, blockId);
        if (BlockDropCache.TryGetValue(cacheKey, out var cached))
        {
            if (icon != null && !cached.Mesh.HasMeta("inventory_icon"))
                cached.Mesh.SetMeta("inventory_icon", icon);
            dropScale = cached.Scale;
            return cached.Mesh;
        }

        var model = Blocks.Library.GetModel((uint)modelIdx);
        if (model is VoxelBlockyModelCube cube)
        {
            var dropMat = GetOrCreateBlockDropMaterial(cube);
            if (dropMat == null) return null;
            var mesh = BuildDropCubeMesh(cube, dropMat);
            mesh.ResourceName = itemId;
            if (icon != null)
                mesh.SetMeta("inventory_icon", icon);
            dropScale = CubeDropScale;
            BlockDropCache[cacheKey] = (mesh, dropScale);
            return mesh;
        }
        if (model is VoxelBlockyModelMesh meshModel &&
            Blocks.IsPlatformModel(modelIdx) &&
            meshModel.Mesh is ArrayMesh sourceMesh &&
            sourceMesh.GetSurfaceCount() > 0)
        {
            var dropMat = GetOrCreateBlockDropMaterial(meshModel);
            if (dropMat == null) return null;
            var mesh = BuildCenteredPlatformDropMesh(sourceMesh, dropMat);
            mesh.ResourceName = itemId;
            if (icon != null)
                mesh.SetMeta("inventory_icon", icon);
            dropScale = PlatformDropScale;
            BlockDropCache[cacheKey] = (mesh, dropScale);
            return mesh;
        }
        return null;
    }

    private static ArrayMesh BuildDropCubeMesh(VoxelBlockyModelCube cube, ShaderMaterial dropMat)
    {
        const float h = 0.5f;
        Vector2I atlasSize = cube.AtlasSizeInTiles;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void Face(VoxelBlockyModel.Side side, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Vector2I tile = cube.GetTile(side);
            AddQuad(st, tile.X, tile.Y, atlasSize, a, b, c, d, normal,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
        }

        Face(VoxelBlockyModel.Side.PositiveY,
            new(-h, h, -h), new(h, h, -h), new(h, h, h), new(-h, h, h), Vector3.Up);
        Face(VoxelBlockyModel.Side.NegativeY,
            new(-h, -h, h), new(h, -h, h), new(h, -h, -h), new(-h, -h, -h), Vector3.Down);
        Face(VoxelBlockyModel.Side.PositiveZ,
            new(-h, h, h), new(h, h, h), new(h, -h, h), new(-h, -h, h), new Vector3(0f, 0f, 1f));
        Face(VoxelBlockyModel.Side.NegativeZ,
            new(h, h, -h), new(-h, h, -h), new(-h, -h, -h), new(h, -h, -h), new Vector3(0f, 0f, -1f));
        Face(VoxelBlockyModel.Side.PositiveX,
            new(h, h, h), new(h, h, -h), new(h, -h, -h), new(h, -h, h), Vector3.Right);
        Face(VoxelBlockyModel.Side.NegativeX,
            new(-h, h, -h), new(-h, h, h), new(-h, -h, h), new(-h, -h, -h), Vector3.Left);

        st.Index();
        var mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, dropMat);
        return mesh;
    }

    private static ArrayMesh BuildCenteredPlatformDropMesh(ArrayMesh sourceMesh, ShaderMaterial dropMat)
    {
        var arrays = sourceMesh.SurfaceGetArrays(0);
        var sourceVerts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3 center = sourceMesh.GetAabb().GetCenter();
        var centeredVerts = new Vector3[sourceVerts.Length];
        for (int i = 0; i < sourceVerts.Length; i++)
            centeredVerts[i] = sourceVerts[i] - center;
        arrays[(int)Mesh.ArrayType.Vertex] = centeredVerts;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(sourceMesh.SurfaceGetPrimitiveType(0), arrays);
        mesh.SurfaceSetMaterial(0, dropMat);
        return mesh;
    }

    internal static void ApplyVoxelDropLighting(MeshInstance3D visual, ArrayMesh mesh)
    {
        var mat = GetOrCreateVoxelDropMaterial();
        if (mat == null) return;
        int surfaceCount = mesh.GetSurfaceCount();
        for (int i = 0; i < surfaceCount; i++)
        {
            if (mesh.SurfaceGetMaterial(i) is StandardMaterial3D std &&
                std.VertexColorUseAsAlbedo &&
                !std.VertexColorIsSrgb &&
                std.AlbedoTexture == null &&
                std.AlbedoColor == Colors.White &&
                std.Transparency == BaseMaterial3D.TransparencyEnum.Disabled &&
                !std.EmissionEnabled)
            {
                visual.SetSurfaceOverrideMaterial(i, mat);
            }
        }
    }
}
