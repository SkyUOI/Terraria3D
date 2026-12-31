using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Replaces the flat voxel cube used for naturally generated LifeCrystalBlock (TileID 12)
/// with the 2x2-block 3D voxel heart crystal sculpted from Tiles_12 style 0.
/// Vanilla TileObjectData Style2x2 occupies 4 solid voxel cells (2 columns x 2 rows x 1 deep):
/// the anchor model at the bottom-left cell draws the baked 2x2x1 prop mesh (and its
/// echo-coated variant), while the three companion cells use appended empty-mesh part models
/// with full-cell collision and the same block ID. Mining / sandfall logic removes all four.
/// </summary>
internal static class WildLifeCrystalVisual
{
    public const string ResourceName = "lifecrystalblock";
    public const string PartResourceName = "lifecrystalblock_part";
    public const string CoatedPartResourceName = "lifecrystalblock_part_echo_coated";
    public const string MeshPath = "res://resources/tiles/models/lifecrystalblock.res";

    private static readonly string[] SyncedShaderParams =
    [
        "prop_palette", "show_echo_blocks", "light_volume", "light_volume_enabled",
        "light_origin", "light_size", "far_sun_exposure", "far_sun_min_y",
        "sun_light", "ambient_light", "sun_direction", "wind_speed",
        "horizon_fog_color", "horizon_fog_start", "horizon_fog_end",
        "horizon_fog_strength",
    ];

    private static bool _installed;
    private static bool _meshLoaded;

    public static int BaseModelIndex { get; private set; }
    public static int CoatedModelIndex { get; private set; }
    public static int PartModelIndex { get; private set; }
    public static int CoatedPartModelIndex { get; private set; }
    public static ArrayMesh? Lod0Mesh { get; private set; }
    public static ShaderMaterial? Material { get; private set; }
    public static ShaderMaterial? CoatedMaterial { get; private set; }

    /// <summary>
    /// Swap the already-installed LifeCrystalBlock cube (and its echo-coated clone) for empty
    /// mesh models at the exact same indices, then re-bake the library. Idempotent.
    /// </summary>
    public static bool Install(VoxelBlockyLibrary library)
    {
        if (_installed) return true;
        if (!ResourceLoader.Exists(MeshPath)) return false;

        int baseIndex = library.GetModelIndexFromResourceName(ResourceName);
        if (baseIndex <= 0) return false;
        VoxelBlockyModel? original = library.GetModel((uint)baseIndex);
        if (original is null or VoxelBlockyModelEmpty) return false;

        int coatedIndex = BlockPalette.CoatedModel(baseIndex);
        string coatedName = ResourceName + "_echo_coated";
        var models = library.Models;
        if (coatedIndex > 0 && coatedIndex < models.Count && models[coatedIndex] is { } coatedOriginal)
            coatedName = coatedOriginal.ResourceName;

        models[baseIndex] = CreateHiddenFullCellModel(ResourceName, BlockPalette.PropLod0Material);
        if (coatedIndex > 0 && coatedIndex < models.Count)
            models[coatedIndex] = CreateHiddenFullCellModel(coatedName, BlockPalette.CoatedPropLod0Material);
        int partIndex = models.Count;
        models.Add(CreateHiddenFullCellModel(PartResourceName, BlockPalette.PropLod0Material));
        int coatedPartIndex = models.Count;
        models.Add(CreateHiddenFullCellModel(CoatedPartResourceName, BlockPalette.CoatedPropLod0Material));
        library.Models = models;
        library.Bake();

        BaseModelIndex = baseIndex;
        CoatedModelIndex = coatedIndex;
        PartModelIndex = partIndex;
        CoatedPartModelIndex = coatedPartIndex;
        _installed = true;
        return true;
    }

    public static bool IsCrystalModel(int model) =>
        model > 0 && (model == BaseModelIndex || model == CoatedModelIndex ||
            model == PartModelIndex || model == CoatedPartModelIndex);

    public static bool IsAnchorModel(int model) =>
        model > 0 && (model == BaseModelIndex || model == CoatedModelIndex);

    public static bool IsPartModel(int model) =>
        model > 0 && (model == PartModelIndex || model == CoatedPartModelIndex);

    private static VoxelBlockyModelMesh CreateHiddenFullCellModel(string resourceName, Material? material)
    {
        var model = new VoxelBlockyModelMesh
        {
            ResourceName = resourceName,
            Mesh = new ArrayMesh(),
            CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
            CollisionMask = 1,
            CullsNeighbors = false,
            TransparencyIndex = 1,
            LodSkirtsEnabled = false,
        };
        model.SetMeshCollisionEnabled(0, false);
        if (material != null)
            model.SetMaterialOverride(0, material);
        return model;
    }

    public static ArrayMesh? LoadLod0Mesh()
    {
        if (_meshLoaded) return Lod0Mesh;
        _meshLoaded = true;
        if (ResourceLoader.Exists(MeshPath))
            Lod0Mesh = GD.Load<ArrayMesh>(MeshPath);
        return Lod0Mesh;
    }

    /// <summary>
    /// Clone the shared tile-prop materials so the crystal keeps the same voxel lighting,
    /// fog and glow but never receives the flora wind sway. Echo-coated keeps its hide flag.
    /// </summary>
    public static void EnsureMaterials()
    {
        if (Material == null && BlockPalette.PropLod0Material is { } baseSource)
        {
            Material = (ShaderMaterial)baseSource.Duplicate();
            Material.SetShaderParameter("sway_strength", 0f);
            Material.SetShaderParameter("hide_when_echo_hidden", false);
        }
        if (CoatedMaterial == null && BlockPalette.CoatedPropLod0Material is { } coatedSource)
        {
            CoatedMaterial = (ShaderMaterial)coatedSource.Duplicate();
            CoatedMaterial.SetShaderParameter("sway_strength", 0f);
            CoatedMaterial.SetShaderParameter("hide_when_echo_hidden", true);
        }
        SyncMaterials();
    }

    /// <summary>Copy dynamic world lighting/sky/fog uniforms from the shared prop materials.</summary>
    public static void SyncMaterials()
    {
        if (Material != null && BlockPalette.PropLod0Material is { } baseSource)
            CopySyncedParams(baseSource, Material);
        if (CoatedMaterial != null && BlockPalette.CoatedPropLod0Material is { } coatedSource)
            CopySyncedParams(coatedSource, CoatedMaterial);
    }

    private static void CopySyncedParams(ShaderMaterial source, ShaderMaterial target)
    {
        foreach (string param in SyncedShaderParams)
            target.SetShaderParameter(param, source.GetShaderParameter(param));
    }
}
