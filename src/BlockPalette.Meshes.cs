using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class BlockPalette
{
    private static Aabb FrameVariantBounds(TileFrameKind frameKind)
    {
        float side = Blocks.IsCactusArmFrame(frameKind) ? 0.55f : 0.62f;
        float centered = 0.5f - side / 2f;
        return frameKind switch
        {
            TileFrameKind.TreeBranchPosX or TileFrameKind.TreeRootPosX or
                TileFrameKind.CactusArmPosX => new Aabb(0f, 0f, centered, side, 1f, side),
            TileFrameKind.TreeBranchNegX or TileFrameKind.TreeRootNegX or
                TileFrameKind.CactusArmNegX => new Aabb(1f - side, 0f, centered, side, 1f, side),
            TileFrameKind.TreeBranchPosZ or TileFrameKind.TreeRootPosZ or
                TileFrameKind.CactusArmPosZ => new Aabb(centered, 0f, 0f, side, 1f, side),
            TileFrameKind.TreeBranchNegZ or TileFrameKind.TreeRootNegZ or
                TileFrameKind.CactusArmNegZ => new Aabb(centered, 0f, 1f - side, side, 1f, side),
            _ => new Aabb(centered, 0f, centered, side, 1f, side),
        };
    }

    private static ArrayMesh BuildFrameVariantMesh(TileFrameKind frameKind, int row, Vector2I atlasSize)
    {
        Aabb bounds = FrameVariantBounds(frameKind);
        float x0 = bounds.Position.X, x1 = bounds.End.X;
        float z0 = bounds.Position.Z, z1 = bounds.End.Z;
        const float y0 = 0f, y1 = 1f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int SideCol = 0, TopCol = 1, BottomCol = 2;

        void BoxFace(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            bool alongZ)
        {
            Func<Vector3, Vector2> uv = col == TopCol || col == BottomCol
                ? TopUv
                : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        BoxFace(TopCol, new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1),
            Vector3.Up, true);
        BoxFace(BottomCol, new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1),
            Vector3.Down, true);
        BoxFace(SideCol, new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1),
            Vector3.Left, true);
        BoxFace(SideCol, new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1),
            Vector3.Right, true);
        BoxFace(SideCol, new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0),
            new Vector3(0, 0, -1), false);
        BoxFace(SideCol, new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1),
            new Vector3(0, 0, 1), false);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTreeCactusFrameVariantModels(VoxelBlockyLibrary library) =>
        AppendFrameVariantModels(library, TreeCactusFrameAliases);

    private static void AppendDirectionalTreeCactusFrameVariantModels(VoxelBlockyLibrary library) =>
        AppendFrameVariantModels(library, DirectionalTreeCactusFrameAliases);

    private static void AppendFrameVariantModels(VoxelBlockyLibrary library,
        IEnumerable<(string ResourceName, string BlockId, TileFrameKind FrameKind)> aliases)
    {
        foreach (var (resourceName, blockId, frameKind) in aliases)
        {
            if (library.GetModelIndexFromResourceName(resourceName) >= 0) continue;
            int baseIndex = library.GetModelIndexFromResourceName(blockId.ToLowerInvariant());
            if (baseIndex < 0) continue;
            if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelCube baseCube) continue;
            Vector2I baseTile = baseCube.GetTile(VoxelBlockyModel.Side.PositiveY);
            var variant = new VoxelBlockyModelMesh
            {
                ResourceName = resourceName,
                Mesh = BuildFrameVariantMesh(frameKind, baseTile.Y, baseCube.AtlasSizeInTiles),
                CollisionAabbs = new Godot.Collections.Array<Aabb> { FrameVariantBounds(frameKind) },
                CollisionMask = 1,
                CullsNeighbors = false,
                LodSkirtsEnabled = false,
            };
            variant.SetMaterialOverride(0, baseCube.GetMaterialOverride(0));
            library.AddModel(variant);
        }
    }

    private static void AppendHallowedPlantFlowerModel(VoxelBlockyLibrary library,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial, Vector2I atlasSize, int row)
    {
        if (library.GetModelIndexFromResourceName(HallowedPlantFlowerAlias) >= 0) return;
        var mesh = LoadOrBuildPlantMesh(HallowedPlantFlowerAlias, row, atlasSize,
            propMaterial, cutoutMaterial, out var plantMat);
        var model = new VoxelBlockyModelMesh
        {
            ResourceName = HallowedPlantFlowerAlias,
            Mesh = mesh,
            CollisionAabbs = new Godot.Collections.Array<Aabb> { new Aabb(0, 0, 0, 1, 1, 1) },
            CollisionMask = 1,
            CullsNeighbors = false,
            TransparencyIndex = 1,
            LodSkirtsEnabled = false,
        };
        model.SetMeshCollisionEnabled(0, false);
        model.SetMaterialOverride(0, plantMat);
        library.AddModel(model);
    }

    private static void RegisterPropLodSpecs(VoxelBlockyLibrary library,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial,
        ShaderMaterial coatedPropMaterial, ShaderMaterial coatedCutoutMaterial)
    {
        _propLodByModelIndex.Clear();
        _propLodByName.Clear();
        foreach (var (name, pair) in StagedPropLods)
        {
            int idx = library.GetModelIndexFromResourceName(name);
            if (idx <= 0) continue;
            bool isHero = name == "larva";
            var spec = new PropLodSpec
            {
                ModelIndex = idx,
                ResourceName = name,
                Lod0Mesh = pair.Lod0,
                Lod1Mesh = pair.Lod1,
                Lod0Material = propMaterial,
                Lod1Material = cutoutMaterial,
                IsEchoCoated = false,
                IsHeroProp = isHero,
            };
            _propLodByModelIndex[idx] = spec;
            _propLodByName[name] = spec;

            if (EchoCoatedByBase.TryGetValue(idx, out int coatedIdx) && coatedIdx > 0)
            {
                string coatedName = name + "_echo_coated";
                var coatedSpec = new PropLodSpec
                {
                    ModelIndex = coatedIdx,
                    ResourceName = coatedName,
                    Lod0Mesh = pair.Lod0,
                    Lod1Mesh = pair.Lod1,
                    Lod0Material = coatedPropMaterial,
                    Lod1Material = coatedCutoutMaterial,
                    IsEchoCoated = true,
                    IsHeroProp = isHero,
                };
                _propLodByModelIndex[coatedIdx] = coatedSpec;
                _propLodByName[coatedName] = coatedSpec;
            }
        }
    }

    /// <summary>
    /// Duplicate every atlas-backed voxel model with a shader that discards the cell when
    /// Echo Sight is hidden and !show_echo_blocks. Blocking/collision/shape identity stays
    /// identical, and Blocks.Id maps coated variants back to their original block ID.
    /// </summary>
    private static void AppendEchoCoatedVariants(VoxelBlockyLibrary library, Material baseBlockMaterial,
        Material baseCutoutMaterial, Material basePropMaterial, Material coatedBlockMaterial,
        Material coatedCutoutMaterial, Material coatedPropMaterial)
    {
        EchoCoatedByBase.Clear();
        EchoBaseByCoated.Clear();
        var existing = library.Models;
        int baseCount = existing.Count;
        for (int index = 1; index < baseCount; index++)
        {
            var baseModel = existing[index];
            if (baseModel == null || baseModel is VoxelBlockyModelEmpty) continue;
            var baseMaterial = baseModel.GetMaterialOverride(0);
            Material coatedMaterial;
            if (baseMaterial == baseBlockMaterial) coatedMaterial = coatedBlockMaterial;
            else if (baseMaterial == baseCutoutMaterial) coatedMaterial = coatedCutoutMaterial;
            else if (baseMaterial == basePropMaterial) coatedMaterial = coatedPropMaterial;
            else continue; // Non-atlas helper models (Radio Thing placeholder) are not coatable.

            VoxelBlockyModel clone;
            if (baseModel is VoxelBlockyModelCube cube)
            {
                var copy = new VoxelBlockyModelCube
                {
                    ResourceName = cube.ResourceName + "_echo_coated",
                    MeshOrthoRotationIndex = cube.MeshOrthoRotationIndex,
                    AtlasSizeInTiles = cube.AtlasSizeInTiles,
                    Height = cube.Height,
                    Color = cube.Color,
                    TransparencyIndex = cube.TransparencyIndex,
                    CullsNeighbors = cube.CullsNeighbors,
                    LodSkirtsEnabled = cube.LodSkirtsEnabled,
                    CollisionAabbs = cube.CollisionAabbs,
                    CollisionMask = cube.CollisionMask,
                };
                for (int side = 0; side < 6; side++)
                    copy.SetTile((VoxelBlockyModel.Side)side, cube.GetTile((VoxelBlockyModel.Side)side));
                copy.SetMaterialOverride(0, coatedMaterial);
                clone = copy;
            }
            else if (baseModel is VoxelBlockyModelMesh meshModel && meshModel.Mesh != null)
            {
                var copy = new VoxelBlockyModelMesh
                {
                    ResourceName = meshModel.ResourceName + "_echo_coated",
                    Mesh = meshModel.Mesh,
                    MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                    SideVertexTolerance = meshModel.SideVertexTolerance,
                    SideCutoutEnabled = meshModel.SideCutoutEnabled,
                    Color = meshModel.Color,
                    TransparencyIndex = meshModel.TransparencyIndex,
                    CullsNeighbors = meshModel.CullsNeighbors,
                    LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                    CollisionAabbs = meshModel.CollisionAabbs,
                    CollisionMask = meshModel.CollisionMask,
                };
                for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                    copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                copy.SetMaterialOverride(0, coatedMaterial);
                clone = copy;
            }
            else
            {
                continue;
            }
            int coatedIndex = library.AddModel(clone);
            EchoCoatedByBase[index] = coatedIndex;
            EchoBaseByCoated[coatedIndex] = index;
        }
    }

    private static void AppendShapeVariants(VoxelBlockyLibrary library, ShaderMaterial material,
        Vector2I atlasSize, string id, int row)
    {
        if (!SupportsShaping(id)) return;
        string baseName = id.ToLowerInvariant();
        for (int shape = 1; shape <= 5; shape++)
        {
            string name = baseName + ShapeSuffix(shape);
            if (library.GetModelIndexFromResourceName(name) >= 0) continue;
            var model = new VoxelBlockyModelMesh
            {
                ResourceName = name,
                Mesh = BuildShapeMesh(shape, row, atlasSize),
                CollisionAabbs = BuildShapeCollisionAabbs(shape),
                CollisionMask = 1,
                CullsNeighbors = false,
            };
            model.SetMaterialOverride(0, material);
            library.AddModel(model);
        }
    }

    public static string TrackFrameResourceName(string id, bool alongZ, int frame) =>
        $"{id.ToLowerInvariant()}_{(alongZ ? "z" : "x")}{frame}";

    /// <summary>Append-only resource name for a paired FrontTrack/BackTrack voxel model.</summary>
    public static string TrackPairedFrameResourceName(string id, bool alongZ, int front, int back) =>
        $"{id.ToLowerInvariant()}_{(alongZ ? "z" : "x")}{front}_b{back}";

    /// <summary>Append-only resource name for a 3D dual-axis corner carrying a paired track state.</summary>
    public static string TrackCornerPairedResourceName(string id, bool alongZ, int cornerMask, int front, int back) =>
        $"{id.ToLowerInvariant()}_c{cornerMask}_{(alongZ ? "z" : "x")}{front}_b{back}";

    /// <summary>Paired back layers render slightly below the front rail to avoid coplanar z-fighting.</summary>
    public const float PairedBackLayerYOffset = -0.012f;

    private static void AppendTrackFrameModels(VoxelBlockyLibrary library, Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int row = trackRowStart + trackIndex;
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                for (int frame = 0; frame < MinecartTrackRules.FrameCount; frame++)
                {
                    string name = TrackFrameResourceName(id, alongZ, frame);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildTrackFrameMesh(id, alongZ, frame, row, atlasSize),
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = 0,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMeshCollisionEnabled(0, false);
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
        }
    }

    /// <summary>
    /// Append echo-coated clones of the 36-frame minecart track models after every
    /// existing model so legacy numeric model IDs stay fixed (the main echo coated
    /// pass ran before tracks were appended). Coated models share the frame mesh and
    /// decode back to the same track/frame through Blocks.BaseModel.
    /// </summary>
    private static void AppendEchoCoatedTrackFrameVariants(VoxelBlockyLibrary library, Material coatedMaterial)
    {
        foreach (var (id, _) in TrackRows)
        {
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 1;
                for (int frame = 0; frame < MinecartTrackRules.FrameCount; frame++)
                {
                    string name = TrackFrameResourceName(id, alongZ, frame);
                    int baseIndex = library.GetModelIndexFromResourceName(name);
                    if (baseIndex <= 0 || EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                    if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                        meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                    string coatedName = name + "_echo_coated";
                    int existingCoated = library.GetModelIndexFromResourceName(coatedName);
                    if (existingCoated > 0)
                    {
                        EchoCoatedByBase[baseIndex] = existingCoated;
                        EchoBaseByCoated[existingCoated] = baseIndex;
                        continue;
                    }
                    var copy = new VoxelBlockyModelMesh
                    {
                        ResourceName = coatedName,
                        Mesh = meshModel.Mesh,
                        MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                        SideVertexTolerance = meshModel.SideVertexTolerance,
                        SideCutoutEnabled = meshModel.SideCutoutEnabled,
                        Color = meshModel.Color,
                        TransparencyIndex = meshModel.TransparencyIndex,
                        CullsNeighbors = meshModel.CullsNeighbors,
                        LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = meshModel.CollisionMask,
                    };
                    for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                        copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                    copy.SetMaterialOverride(0, coatedMaterial);
                    int coatedIndex = library.AddModel(copy);
                    EchoCoatedByBase[baseIndex] = coatedIndex;
                    EchoBaseByCoated[coatedIndex] = baseIndex;
                }
            }
        }
    }

    private static void AppendPairedTrackFrameModels(VoxelBlockyLibrary library, Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            int row = trackRowStart + trackIndex;
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string name = TrackPairedFrameResourceName(id, alongZ, pair.FrontFrame, pair.BackFrame);
                    if (library.GetModelIndexFromResourceName(name) >= 0) continue;
                    var model = new VoxelBlockyModelMesh
                    {
                        ResourceName = name,
                        Mesh = BuildPairedTrackFrameMesh(alongZ, pair.FrontFrame, pair.BackFrame, row, atlasSize),
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = 0,
                        CullsNeighbors = false,
                        LodSkirtsEnabled = false,
                    };
                    model.SetMeshCollisionEnabled(0, false);
                    model.SetMaterialOverride(0, material);
                    library.AddModel(model);
                }
            }
        }
    }

    private static void AppendEchoCoatedPairedTrackFrameVariants(VoxelBlockyLibrary library, Material coatedMaterial)
    {
        foreach (var (id, _) in TrackRows)
        {
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string name = TrackPairedFrameResourceName(id, alongZ, pair.FrontFrame, pair.BackFrame);
                    int baseIndex = library.GetModelIndexFromResourceName(name);
                    if (baseIndex <= 0 || EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                    if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                        meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                    string coatedName = name + "_echo_coated";
                    int existingCoated = library.GetModelIndexFromResourceName(coatedName);
                    if (existingCoated > 0)
                    {
                        EchoCoatedByBase[baseIndex] = existingCoated;
                        EchoBaseByCoated[existingCoated] = baseIndex;
                        continue;
                    }
                    var copy = new VoxelBlockyModelMesh
                    {
                        ResourceName = coatedName,
                        Mesh = meshModel.Mesh,
                        MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                        SideVertexTolerance = meshModel.SideVertexTolerance,
                        SideCutoutEnabled = meshModel.SideCutoutEnabled,
                        Color = meshModel.Color,
                        TransparencyIndex = meshModel.TransparencyIndex,
                        CullsNeighbors = meshModel.CullsNeighbors,
                        LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                        CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                        CollisionMask = meshModel.CollisionMask,
                    };
                    for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                        copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                    copy.SetMaterialOverride(0, coatedMaterial);
                    int coatedIndex = library.AddModel(copy);
                    EchoCoatedByBase[baseIndex] = coatedIndex;
                    EchoBaseByCoated[coatedIndex] = baseIndex;
                }
            }
        }
    }

    private static Dictionary<string, int> BuildModelNameIndex(VoxelBlockyLibrary library)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var models = library.Models;
        for (int i = 0; i < models.Count; i++)
        {
            var model = models[i];
            if (model == null) continue;
            string name = model.ResourceName;
            if (!string.IsNullOrEmpty(name)) index[name] = i;
        }
        return index;
    }

    private static HashSet<string> BuildModelNameSet(VoxelBlockyLibrary library) =>
        new(BuildModelNameIndex(library).Keys, StringComparer.Ordinal);

    private static void AppendCornerPairedTrackFrameModels(VoxelBlockyLibrary library,
        Material material, Vector2I atlasSize)
    {
        int trackRowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int trackIndex = 0; trackIndex < TrackRows.Length; trackIndex++)
        {
            var (id, _) = TrackRows[trackIndex];
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            int row = trackRowStart + trackIndex;
            var meshCache = new Dictionary<(int Mask, bool AlongZ, int Front, int Back), ArrayMesh>();
            var existingNames = BuildModelNameSet(library);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                foreach (int cornerMask in MinecartTrackRules.CornerMasks)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        bool alongZ = axis == 1;
                        string name = TrackCornerPairedResourceName(
                            id, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        if (existingNames.Contains(name)) continue;
                        var meshKey = (cornerMask, alongZ, pair.FrontFrame, pair.BackFrame);
                        if (!meshCache.TryGetValue(meshKey, out var mesh))
                        {
                            mesh = BuildCornerPairedTrackFrameMesh(alongZ, cornerMask,
                                pair.FrontFrame, pair.BackFrame, row, atlasSize);
                            meshCache[meshKey] = mesh;
                        }
                        var model = new VoxelBlockyModelMesh
                        {
                            ResourceName = name,
                            Mesh = mesh,
                            CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                            CollisionMask = 0,
                            CullsNeighbors = false,
                            LodSkirtsEnabled = false,
                        };
                        model.SetMeshCollisionEnabled(0, false);
                        model.SetMaterialOverride(0, material);
                        library.AddModel(model);
                    }
                }
            }
        }
    }

    private static void AppendEchoCoatedCornerPairedTrackFrameVariants(VoxelBlockyLibrary library,
        Material coatedMaterial)
    {
        var modelNameIndex = BuildModelNameIndex(library);
        foreach (var (id, _) in TrackRows)
        {
            int trackType = MinecartTrackRules.TrackTypeForBlockId(id);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                foreach (int cornerMask in MinecartTrackRules.CornerMasks)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        bool alongZ = axis == 1;
                        string name = TrackCornerPairedResourceName(
                            id, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        if (!modelNameIndex.TryGetValue(name, out int baseIndex) || baseIndex <= 0 ||
                            EchoCoatedByBase.ContainsKey(baseIndex)) continue;
                        if (library.GetModel((uint)baseIndex) is not VoxelBlockyModelMesh meshModel ||
                            meshModel.Mesh == null || meshModel.Mesh.GetSurfaceCount() == 0) continue;
                        string coatedName = name + "_echo_coated";
                        if (modelNameIndex.TryGetValue(coatedName, out int existingCoated) && existingCoated > 0)
                        {
                            EchoCoatedByBase[baseIndex] = existingCoated;
                            EchoBaseByCoated[existingCoated] = baseIndex;
                            continue;
                        }
                        var copy = new VoxelBlockyModelMesh
                        {
                            ResourceName = coatedName,
                            Mesh = meshModel.Mesh,
                            MeshOrthoRotationIndex = meshModel.MeshOrthoRotationIndex,
                            SideVertexTolerance = meshModel.SideVertexTolerance,
                            SideCutoutEnabled = meshModel.SideCutoutEnabled,
                            Color = meshModel.Color,
                            TransparencyIndex = meshModel.TransparencyIndex,
                            CullsNeighbors = meshModel.CullsNeighbors,
                            LodSkirtsEnabled = meshModel.LodSkirtsEnabled,
                            CollisionAabbs = new Godot.Collections.Array<Aabb>(),
                            CollisionMask = meshModel.CollisionMask,
                        };
                        for (int surf = 0; surf < meshModel.Mesh.GetSurfaceCount(); surf++)
                            copy.SetMeshCollisionEnabled(surf, meshModel.IsMeshCollisionEnabled(surf));
                        copy.SetMaterialOverride(0, coatedMaterial);
                        int coatedIndex = library.AddModel(copy);
                        EchoCoatedByBase[baseIndex] = coatedIndex;
                        EchoBaseByCoated[coatedIndex] = baseIndex;
                    }
                }
            }
        }
    }

    public static bool IsCutoutPlant(string id) =>
        id.EndsWith("Sapling", StringComparison.Ordinal) ||
        TryGetHerbBlockVariant(id, out _, out _) ||
        id is "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "AbigailsFlower" or "JungleRose" or "Vines" or "JungleVines" or "HallowedPlants" or "MushroomPlants" or "AshPlants" or "LongMoss" or "CorruptPlants" or "CorruptThorns" or "CorruptVines" or "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" or "JungleThorns" or "PlanteraThorns" or "CobwebBlock";

    public static string ShapeSuffix(int shape) => shape switch
    {
        1 => "_half",
        2 => "_slope1",
        3 => "_slope2",
        4 => "_slope3",
        5 => "_slope4",
        _ => "",
    };

    private static Vector2 AtlasUv(int col, float u, float v, int row, Vector2I atlasSize)
    {
        const float margin = 0.004f;
        u = Mathf.Clamp(u, margin, 1f - margin);
        v = Mathf.Clamp(v, margin, 1f - margin);
        return new Vector2((col + u) / atlasSize.X, (row + v) / atlasSize.Y);
    }

    private static void AddVertex(SurfaceTool st, Vector3 pos, Vector3 normal, Vector2 uv)
    {
        st.SetNormal(normal);
        st.SetUV(uv);
        st.AddVertex(pos);
    }

    private static void AddTriangle(SurfaceTool st, int col, int row, Vector2I atlasSize,
        Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        // Voxel Tools expects the same clockwise front-face convention as its cube sides.
        if ((b - a).Cross(c - a).Dot(normal) > 0f)
        {
            (b, c) = (c, b);
            (ub, uc) = (uc, ub);
        }
        AddVertex(st, a, normal, AtlasUv(col, ua.X, ua.Y, row, atlasSize));
        AddVertex(st, b, normal, AtlasUv(col, ub.X, ub.Y, row, atlasSize));
        AddVertex(st, c, normal, AtlasUv(col, uc.X, uc.Y, row, atlasSize));
    }

    private static void AddQuad(SurfaceTool st, int col, int row, Vector2I atlasSize,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        AddTriangle(st, col, row, atlasSize, a, b, c, normal, ua, ub, uc);
        AddTriangle(st, col, row, atlasSize, a, c, d, normal, ua, uc, ud);
    }

    private static Vector2 SideUv(Vector3 p, bool alongZ) =>
        alongZ ? new Vector2(p.X, 1f - p.Y) : new Vector2(p.Z, 1f - p.Y);

    private static Vector2 TopUv(Vector3 p) => new Vector2(p.X, p.Z);

    private static ArrayMesh BuildShapeMesh(int shape, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int SideCol = 0, TopCol = 1, BottomCol = 2;

        void Quad(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n,
            bool alongZ = true, Func<Vector3, Vector2>? uv = null)
        {
            if (uv == null)
                uv = col == TopCol || col == BottomCol ? TopUv : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, n, uv(a), uv(b), uv(c), uv(d));
        }
        void TriEnd(int col, Vector3 a, Vector3 b, Vector3 c, float z, Vector3 n)
        {
            Vector3 pa = new(a.X, a.Y, z), pb = new(b.X, b.Y, z), pc = new(c.X, c.Y, z);
            Func<Vector3, Vector2> uv = p => new Vector2(p.X, 1f - p.Y);
            AddTriangle(st, col, row, atlasSize, pa, pb, pc, n, uv(pa), uv(pb), uv(pc));
        }

        Vector3 PosZ = new(0, 0, 1);
        Vector3 NegZ = new(0, 0, -1);
        if (shape == 1)
        {
            const float h = 0.5f;
            // Top / bottom
            Quad(TopCol, new(0, h, 0), new(1, h, 0), new(1, h, 1), new(0, h, 1), Vector3.Up, uv: TopUv);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            // Vertical sides
            Quad(SideCol, new(0, 0, 0), new(0, h, 0), new(0, h, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            Quad(SideCol, new(1, 0, 0), new(1, h, 0), new(1, h, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            Quad(SideCol, new(0, 0, 0), new(1, 0, 0), new(1, h, 0), new(0, h, 0), NegZ);
            Quad(SideCol, new(0, 0, 1), new(1, 0, 1), new(1, h, 1), new(0, h, 1), PosZ);
        }
        else if (shape == 2)
        {
            // Terraria slope 1: solid bottom-left wedge (top surface descends to +X).
            Vector3 A = new(0, 0, 0), B = new(1, 0, 0), C = new(0, 1, 0);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            Quad(SideCol, new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(1, 1, 0).Normalized();
            Quad(TopCol, new(1, 0, 0), new(1, 0, 1), new(0, 1, 1), new(0, 1, 0), n);
        }
        else if (shape == 3)
        {
            // Terraria slope 2: solid bottom-right wedge (top surface rises to +X).
            Vector3 A = new(1, 0, 0), B = new(1, 1, 0), C = new(0, 0, 0);
            Quad(BottomCol, new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1), Vector3.Down, uv: TopUv);
            Quad(SideCol, new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(-1, 1, 0).Normalized();
            Quad(TopCol, new(0, 0, 0), new(0, 0, 1), new(1, 1, 1), new(1, 1, 0), n);
        }
        else if (shape == 4)
        {
            // Terraria slope 3: solid top-left wedge (underside descends to -X).
            Vector3 A = new(0, 1, 0), B = new(1, 1, 0), C = new(0, 0, 0);
            Quad(TopCol, new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1), Vector3.Up, uv: TopUv);
            Quad(SideCol, new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1), Vector3.Left, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(1, -1, 0).Normalized();
            Quad(BottomCol, new(0, 0, 0), new(0, 0, 1), new(1, 1, 1), new(1, 1, 0), n);
        }
        else
        {
            // Terraria slope 4: solid top-right wedge (underside descends to +X).
            Vector3 A = new(0, 1, 0), B = new(1, 1, 0), C = new(1, 0, 0);
            Quad(TopCol, new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1), Vector3.Up, uv: TopUv);
            Quad(SideCol, new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1), Vector3.Right, alongZ: false);
            TriEnd(SideCol, A, B, C, 1f, PosZ);
            TriEnd(SideCol, A, B, C, 0f, NegZ);
            Vector3 n = new Vector3(-1, -1, 0).Normalized();
            Quad(BottomCol, new(0, 1, 0), new(0, 1, 1), new(1, 0, 1), new(1, 0, 0), n);
        }

        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildTrackMesh(int mask, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackMeshGeometry(st, mask, row, atlasSize);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildCornerPairedTrackFrameMesh(bool alongZ, int mask,
        int frontFrame, int backFrame, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // Stored-axis Front/Back layers use their real vanilla frame profiles.
        if (frontFrame >= 0)
            AppendTrackFrameMeshGeometry(st, alongZ, frontFrame, row, atlasSize, 0f);
        if (backFrame >= 0)
            AppendTrackFrameMeshGeometry(st, alongZ, backFrame, row, atlasSize, PairedBackLayerYOffset);
        // Draw only the perpendicular connectivity branch from the legacy mask; the
        // stored-axis mask bits are already represented by the Front/Back frames.
        int perpendicularMask = alongZ ? mask & 0x3 : mask & 0xC;
        if (perpendicularMask != 0)
            AppendTrackMeshGeometry(st, perpendicularMask, row, atlasSize);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTrackMeshGeometry(SurfaceTool st, int mask, int row, Vector2I atlasSize)
    {
        const int MetalCol = 0, WoodCol = 1, AccentCol = 2;
        const float RailBottom = 0.085f, RailTop = 0.14f;
        const float Gauge = 0.14f, RailHalf = 0.032f;
        const float TieTop = 0.045f;

        void Box(int col, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 a = new(x0, y1, z0), b = new(x1, y1, z0), c = new(x1, y1, z1), d = new(x0, y1, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Up, TopUv(a), TopUv(b), TopUv(c), TopUv(d));
            a = new(x0, y0, z0); b = new(x1, y0, z0); c = new(x1, y0, z1); d = new(x0, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Down, TopUv(a), TopUv(b), TopUv(c), TopUv(d));
            a = new(x0, y0, z0); b = new(x0, y1, z0); c = new(x0, y1, z1); d = new(x0, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Left,
                SideUv(a, true), SideUv(b, true), SideUv(c, true), SideUv(d, true));
            a = new(x1, y0, z0); b = new(x1, y1, z0); c = new(x1, y1, z1); d = new(x1, y0, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, Vector3.Right,
                SideUv(a, true), SideUv(b, true), SideUv(c, true), SideUv(d, true));
            a = new(x0, y0, z0); b = new(x1, y0, z0); c = new(x1, y1, z0); d = new(x0, y1, z0);
            AddQuad(st, col, row, atlasSize, a, b, c, d, new Vector3(0, 0, -1),
                SideUv(a, false), SideUv(b, false), SideUv(c, false), SideUv(d, false));
            a = new(x0, y0, z1); b = new(x1, y0, z1); c = new(x1, y1, z1); d = new(x0, y1, z1);
            AddQuad(st, col, row, atlasSize, a, b, c, d, new Vector3(0, 0, 1),
                SideUv(a, false), SideUv(b, false), SideUv(c, false), SideUv(d, false));
        }

        void XSegment(float x0, float x1)
        {
            Box(MetalCol, x0, x1, RailBottom, RailTop, 0.5f - Gauge - RailHalf, 0.5f - Gauge + RailHalf);
            Box(MetalCol, x0, x1, RailBottom, RailTop, 0.5f + Gauge - RailHalf, 0.5f + Gauge + RailHalf);
        }
        void ZSegment(float z0, float z1)
        {
            Box(MetalCol, 0.5f - Gauge - RailHalf, 0.5f - Gauge + RailHalf, RailBottom, RailTop, z0, z1);
            Box(MetalCol, 0.5f + Gauge - RailHalf, 0.5f + Gauge + RailHalf, RailBottom, RailTop, z0, z1);
        }
        void XTie(float x)
        {
            Box(WoodCol, x - 0.035f, x + 0.035f, 0f, TieTop, 0.5f - 0.33f, 0.5f + 0.33f);
        }
        void ZTie(float z)
        {
            Box(WoodCol, 0.5f - 0.33f, 0.5f + 0.33f, 0f, TieTop, z - 0.035f, z + 0.035f);
        }

        if (mask == 0)
        {
            XSegment(0.3f, 0.7f);
            XTie(0.36f);
            XTie(0.64f);
        }
        else
        {
            if ((mask & TrackConnectPosX) != 0) { XSegment(0.5f, 1.02f); XTie(0.75f); }
            if ((mask & TrackConnectNegX) != 0) { XSegment(-0.02f, 0.5f); XTie(0.25f); }
            if ((mask & TrackConnectPosZ) != 0) { ZSegment(0.5f, 1.02f); ZTie(0.75f); }
            if ((mask & TrackConnectNegZ) != 0) { ZSegment(-0.02f, 0.5f); ZTie(0.25f); }
        }
        // Accent plate between the rails: plain dark iron / gold pressure plate / booster pad.
        Box(AccentCol, 0.5f - 0.22f, 0.5f + 0.22f, 0.035f, 0.075f, 0.5f - 0.22f, 0.5f + 0.22f);
    }

    private static ArrayMesh BuildTrackFrameMesh(string trackId, bool alongZ, int frame, int row,
        Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackFrameMeshGeometry(st, alongZ, frame, row, atlasSize, 0f);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static float TrackFrameBoundaryHeight(int connection) => 0.14f + (6 - connection switch
    {
        0 => 0,
        1 => 6,
        2 => 16,
        _ => 6,
    }) / 16f;

    private static float TrackFrameHeightFromPixels(int pixels) => 0.14f + (6 - pixels) / 16f;

    private static ArrayMesh BuildPairedTrackFrameMesh(bool alongZ, int frontFrame, int backFrame,
        int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendTrackFrameMeshGeometry(st, alongZ, frontFrame, row, atlasSize, 0f);
        if (backFrame >= 0 && backFrame != frontFrame)
            AppendTrackFrameMeshGeometry(st, alongZ, backFrame, row, atlasSize, PairedBackLayerYOffset);
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static void AppendTrackFrameMeshGeometry(SurfaceTool st, bool alongZ, int frame,
        int row, Vector2I atlasSize, float yOffset)
    {
        const int MetalCol = 0, WoodCol = 1, AccentCol = 2;
        const float RailHalfWidth = 0.032f;
        const float RailThickness = 0.055f;
        const float Gauge = 0.14f;
        Vector3 latUnit = alongZ ? Vector3.Right : Vector3.Back;

        Vector3 P(float s, float y, float lateral = 0f) =>
            alongZ ? new Vector3(0.5f + lateral, y + yOffset, s) : new Vector3(s, y + yOffset, 0.5f + lateral);

        float HeightFromPixels(int h) => TrackFrameHeightFromPixels(h);
        float BoundaryHeight(int connection) => TrackFrameBoundaryHeight(connection);

        int[] heights = VanillaTrackFrames.TileHeight[frame];
        var pts = new List<(float S, float Y)>(10);
        int leftConn = VanillaTrackFrames.LeftConnection[frame];
        int rightConn = VanillaTrackFrames.RightConnection[frame];
        if (leftConn >= 0) pts.Add((0f, BoundaryHeight(leftConn)));
        for (int i = 0; i < 8; i++)
        {
            if (heights[i] < 0) continue;
            pts.Add(((i + 0.5f) / 8f, HeightFromPixels(heights[i])));
        }
        if (rightConn >= 0) pts.Add((1f, BoundaryHeight(rightConn)));
        if (pts.Count == 0) return;

        void Quad(int col, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, bool top)
        {
            Func<Vector3, Vector2> uv = top
                ? TopUv
                : p => SideUv(p, alongZ);
            AddQuad(st, col, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        void RailSegment(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            Vector3 topN = latUnit.Cross(d);
            if (topN.LengthSquared() < 1e-8f) topN = Vector3.Up;
            else
            {
                topN = topN.Normalized();
                if (topN.Y < 0f) topN = -topN;
            }
            Vector3 down = Vector3.Down * RailThickness;
            Vector3 aL = a - latUnit * RailHalfWidth, aR = a + latUnit * RailHalfWidth;
            Vector3 bL = b - latUnit * RailHalfWidth, bR = b + latUnit * RailHalfWidth;
            Quad(MetalCol, aL, bL, bR, aR, topN, true);
            Quad(MetalCol, aL + down, bL + down, aL, bL, -latUnit, false);
            Quad(MetalCol, aR + down, bR + down, aR, bR, latUnit, false);
            Quad(MetalCol, aL + down, bL + down, bR + down, aR + down, -topN, false);
        }

        void TieBox(float s, float y)
        {
            float halfAlong = 0.035f, halfLat = 0.33f, halfY = 0.0225f;
            Vector3 center = P(s, y - 0.085f);
            Vector3 alongUnit = alongZ ? Vector3.Back : Vector3.Right;
            // Eight corners of an axis-aligned wooden tie.
            Vector3 p000 = center - alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p100 = center + alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p010 = center - alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p110 = center + alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p001 = center - alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p101 = center + alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p011 = center - alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p111 = center + alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Quad(WoodCol, p001, p101, p111, p011, Vector3.Up, true);
            Quad(WoodCol, p000, p100, p101, p001, -latUnit, false);
            Quad(WoodCol, p010, p110, p111, p011, latUnit, false);
            Quad(WoodCol, p001, p011, p111, p101, alongUnit, false);
            Quad(WoodCol, p000, p010, p110, p100, -alongUnit, false);
        }

        float InterpolatedY(float s)
        {
            if (s <= pts[0].S) return pts[0].Y;
            for (int i = 1; i < pts.Count; i++)
            {
                if (s > pts[i].S) continue;
                float t = (s - pts[i - 1].S) / Mathf.Max(0.0001f, pts[i].S - pts[i - 1].S);
                return Mathf.Lerp(pts[i - 1].Y, pts[i].Y, t);
            }
            return pts[^1].Y;
        }

        // Steel rails follow every contiguous height-profile column and both boundary connections.
        for (int i = 1; i < pts.Count; i++)
        {
            if (pts[i].S <= pts[i - 1].S) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                float lateral = side * Gauge;
                Vector3 a = P(pts[i - 1].S, pts[i - 1].Y, lateral);
                Vector3 b = P(pts[i].S, pts[i].Y, lateral);
                RailSegment(a, b);
            }
        }

        // Wooden ties at quarter-cell intervals where the track profile exists.
        float sMin = pts[0].S, sMax = pts[^1].S;
        for (float s = 0.125f; s < 0.999f; s += 0.25f)
        {
            if (s < sMin - 0.001f || s > sMax + 0.001f) continue;
            bool hasTrack = false;
            for (int i = 1; i < pts.Count; i++)
                if (s >= pts[i - 1].S && s <= pts[i].S) { hasTrack = true; break; }
            if (!hasTrack) continue;
            TieBox(s, InterpolatedY(s));
        }

        // Accent bed: plain iron / gold pressure plate / orange booster strip between the rails.
        int trackType = MinecartTrackRules.TrackTypeOfFrame(frame);
        bool boostLeft = MinecartTrackRules.BoostLeftOfFrame(frame);
        for (int i = 1; i < pts.Count; i++)
        {
            float span = pts[i].S - pts[i - 1].S;
            if (span <= 0.001f) continue;
            float sMid = (pts[i - 1].S + pts[i].S) * 0.5f;
            float yMid = (pts[i - 1].Y + pts[i].Y) * 0.5f - 0.075f;
            float halfAlong = Mathf.Min(0.22f, span * 0.45f);
            float halfLat = trackType == MinecartTrackRules.PressureTrackType ? 0.22f : 0.17f;
            Vector3 alongUnit = alongZ ? Vector3.Back : Vector3.Right;
            Vector3 center = P(sMid, yMid);
            // Keep booster arrows directional by offsetting accent blocks slightly along boost direction.
            if (trackType == MinecartTrackRules.BoosterTrackType)
                center += alongUnit * (boostLeft ? -0.02f : 0.02f);
            const float halfY = 0.018f;
            Vector3 p000 = center - alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p100 = center + alongUnit * halfAlong - latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p010 = center - alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p110 = center + alongUnit * halfAlong + latUnit * halfLat - Vector3.Up * halfY;
            Vector3 p001 = center - alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p101 = center + alongUnit * halfAlong - latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p011 = center - alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Vector3 p111 = center + alongUnit * halfAlong + latUnit * halfLat + Vector3.Up * halfY;
            Quad(AccentCol, p001, p101, p111, p011, Vector3.Up, true);
            Quad(AccentCol, p000, p100, p101, p001, -latUnit, false);
            Quad(AccentCol, p010, p110, p111, p011, latUnit, false);
            Quad(AccentCol, p001, p011, p111, p101, alongUnit, false);
            Quad(AccentCol, p000, p010, p110, p100, -alongUnit, false);
        }
    }

    private static ArrayMesh BuildPlatformMesh(int shape, int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Func<Vector3, Vector2>? uv = null)
        {
            uv ??= TopUv;
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal, uv(a), uv(b), uv(c), uv(d));
        }

        void Slab(float bottom, float top)
        {
            Quad(new(0, top, 0), new(1, top, 0), new(1, top, 1), new(0, top, 1), Vector3.Up, TopUv);
            Quad(new(0, bottom, 0), new(1, bottom, 0), new(1, bottom, 1), new(0, bottom, 1), Vector3.Down, TopUv);
            Quad(new(0, bottom, 0), new(0, top, 0), new(0, top, 1), new(0, bottom, 1), Vector3.Left,
                p => SideUv(p, true));
            Quad(new(1, bottom, 0), new(1, top, 0), new(1, top, 1), new(1, bottom, 1), Vector3.Right,
                p => SideUv(p, true));
            Quad(new(0, bottom, 0), new(1, bottom, 0), new(1, top, 0), new(0, top, 0), new Vector3(0, 0, -1),
                p => SideUv(p, false));
            Quad(new(0, bottom, 1), new(1, bottom, 1), new(1, top, 1), new(0, top, 1), new Vector3(0, 0, 1),
                p => SideUv(p, false));
        }

        if (shape == 0)
        {
            Slab(0.75f, 1f);
        }
        else if (shape == 1)
        {
            Slab(0.25f, 0.5f);
        }
        else
        {
            bool mirror = shape == 3;
            Vector3 M(float x, float y, float z) => new(mirror ? 1f - x : x, y, z);
            Vector3 N(Vector3 n) => mirror ? new Vector3(-n.X, n.Y, n.Z) : n;
            const float thickness = 0.25f;
            const float breakX = 1f - thickness;

            Vector3 slopeNormal = N(new Vector3(1, 1, 0).Normalized());
            Quad(M(0, 1, 0), M(1, 0, 0), M(1, 0, 1), M(0, 1, 1), slopeNormal, TopUv);
            Vector3 undersideNormal = N(new Vector3(-1, -1, 0).Normalized());
            Quad(M(0, 1f - thickness, 0), M(breakX, 0, 0), M(breakX, 0, 1), M(0, 1f - thickness, 1),
                undersideNormal, TopUv);
            Quad(M(breakX, 0, 0), M(1, 0, 0), M(1, 0, 1), M(breakX, 0, 1), Vector3.Down, TopUv);
            Quad(M(0, 1f - thickness, 0), M(0, 1, 0), M(0, 1, 1), M(0, 1f - thickness, 1),
                N(Vector3.Left), p => SideUv(p, true));
            Quad(M(0, 1, 0), M(1, 0, 0), M(breakX, 0, 0), M(0, 1f - thickness, 0),
                new Vector3(0, 0, -1), p => SideUv(p, false));
            Quad(M(0, 1, 1), M(1, 0, 1), M(breakX, 0, 1), M(0, 1f - thickness, 1),
                new Vector3(0, 0, 1), p => SideUv(p, false));
        }

        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static Godot.Collections.Array<Aabb> BuildPlatformCollisionAabbs(int shape)
    {
        var aabbs = new Godot.Collections.Array<Aabb>();
        if (shape == 0)
        {
            aabbs.Add(new Aabb(0, 0.75f, 0, 1, 0.25f, 1));
            return aabbs;
        }
        if (shape == 1)
        {
            aabbs.Add(new Aabb(0, 0.25f, 0, 1, 0.25f, 1));
            return aabbs;
        }
        const int slices = 8;
        for (int i = 0; i < slices; i++)
        {
            float x0 = i / (float)slices;
            float width = 1f / slices;
            float mid = x0 + width * 0.5f;
            float top = shape == 2 ? 1f - mid : mid;
            float bottom = Mathf.Max(0f, top - 0.25f);
            if (top > bottom)
                aabbs.Add(new Aabb(x0, bottom, 0, width, top - bottom, 1));
        }
        return aabbs;
    }

    private static ArrayMesh BuildPlaceholderCubeMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float s = 0.004f;
        var c = new Vector3(0.5f, 0.5f, 0.5f);
        Vector3[] p =
        [
            c + new Vector3(-s, -s, -s), c + new Vector3(s, -s, -s),
            c + new Vector3(s, s, -s), c + new Vector3(-s, s, -s),
            c + new Vector3(-s, -s, s), c + new Vector3(s, -s, s),
            c + new Vector3(s, s, s), c + new Vector3(-s, s, s),
        ];
        int[] faces = [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5];
        foreach (int i in faces)
            AddVertex(st, p[i], Vector3.Up, Vector2.Zero);
        st.Index();
        return st.Commit();
    }

    private static Mesh LoadOrBuildPlantMesh(string resourceName, int row, Vector2I atlasSize,
        ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial, out ShaderMaterial chosenMaterial)
    {
        string path = $"res://resources/tiles/models/{resourceName}.res";
        if (ResourceLoader.Exists(path) && GD.Load<Mesh>(path) is { } bakedMesh && bakedMesh.GetSurfaceCount() > 0)
        {
            chosenMaterial = propMaterial;
            // High-poly 3D voxel props are rendered via chunked distance-LOD meshes in PropLodSystem
            // (LOD0 = full 3D .res mesh, LOD1 = crossed-quad cutout, LOD2 = horizon cull).
            // Return EmptyPropMesh here so VoxelMesherBlocky bakes 0 terrain triangles while preserving
            // voxel IDs, CollisionAabbs, raycasting, mining, lighting and echo-coated variants.
            StagedPropLods[resourceName] = (bakedMesh, BuildPlantMesh(row, atlasSize));
            return new ArrayMesh();
        }
        chosenMaterial = cutoutMaterial;
        return BuildPlantMesh(row, atlasSize);
    }

    private static Mesh LoadOrBuildLongMossPlantMesh(string resourceName, int row, int supportFace,
        Vector2I atlasSize, ShaderMaterial propMaterial, ShaderMaterial cutoutMaterial,
        out ShaderMaterial chosenMaterial)
    {
        string path = $"res://resources/tiles/models/{resourceName}.res";
        if (ResourceLoader.Exists(path) && GD.Load<Mesh>(path) is { } bakedMesh && bakedMesh.GetSurfaceCount() > 0)
        {
            chosenMaterial = propMaterial;
            return bakedMesh;
        }
        chosenMaterial = cutoutMaterial;
        return BuildLongMossPlantMesh(row, supportFace, atlasSize);
    }

    private static ArrayMesh BuildLongMossPlantMesh(int row, int supportFace, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        static Vector2 U(float u, float v) => new(u, v);

        void FaceUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal, ua, ub, uc, ud);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) =>
            FaceUv(a, b, c, d, normal, U(0, 1), U(1, 1), U(1, 0), U(0, 0));

        // supportFace 0 = support below (-Y), 1 = above (+Y), 2 = -X, 3 = +X,
        // 4 = -Z, 5 = +Z. Each LongMoss frond is rendered as two crossed cutout planes;
        // the transparent atlas padding hugs the supporting face at 1:1 tile pixel scale.
        if (supportFace is 0 or 1)
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0, 0, 0.5f), new(1, 0, 0.5f), new(1, 1, 0.5f), new(0, 1, 0.5f),
                    new Vector3(0, 0, sign));
                Face(new(0.5f, 0, 0), new(0.5f, 0, 1), new(0.5f, 1, 1), new(0.5f, 1, 0),
                    new Vector3(sign, 0, 0));
            }
        }
        else if (supportFace is 2 or 3)
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0, 0, 0.5f), new(1, 0, 0.5f), new(1, 1, 0.5f), new(0, 1, 0.5f),
                    new Vector3(0, 0, sign));
                Face(new(0, 0.5f, 0), new(1, 0.5f, 0), new(1, 0.5f, 1), new(0, 0.5f, 1),
                    new Vector3(0, sign, 0));
            }
        }
        else
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Face(new(0.5f, 0, 0), new(0.5f, 0, 1), new(0.5f, 1, 1), new(0.5f, 1, 0),
                    new Vector3(sign, 0, 0));
                // Rotate the horizontal plane so texture U follows +Z (anchored to -Z support).
                FaceUv(new(0, 0.5f, 0), new(0, 0.5f, 1), new(1, 0.5f, 1), new(1, 0.5f, 0),
                    new Vector3(0, sign, 0),
                    U(0, 1), U(1, 1), U(1, 0), U(0, 0));
            }
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildPlantMesh(int row, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float inset = 0.12f;
        const float far = 0.88f;
        Vector2 U(float u, float v) => new(u, v);

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal,
                U(0, 1), U(1, 1), U(1, 0), U(0, 0));
        }

        // Two crossed alpha-cutout planes, each doubled so lighting is correct from both sides.
        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 normalZ = new(0, 0, sign);
            Face(new(inset, 0, 0.5f), new(far, 0, 0.5f), new(far, 1, 0.5f), new(inset, 1, 0.5f), normalZ);
            Vector3 normalX = new(sign, 0, 0);
            Face(new(0.5f, 0, inset), new(0.5f, 0, far), new(0.5f, 1, far), new(0.5f, 1, inset), normalX);
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static ArrayMesh BuildTallPlantMesh(int lowerRow, int upperRow, Vector2I atlasSize)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float inset = 0.12f;
        const float far = 0.88f;
        Vector2 U(float u, float v) => new(u, v);

        void Face(int row, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            AddQuad(st, 0, row, atlasSize, a, b, c, d, normal,
                U(0, 1), U(1, 1), U(1, 0), U(0, 0));
        }

        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 normalZ = new(0, 0, sign);
            Vector3 normalX = new(sign, 0, 0);
            // Lower half occupies y 0..1 and upper half y 1..2 (vanilla 1x2 sapling sprite).
            Face(lowerRow, new(inset, 0, 0.5f), new(far, 0, 0.5f),
                new(far, 1, 0.5f), new(inset, 1, 0.5f), normalZ);
            Face(upperRow, new(inset, 1, 0.5f), new(far, 1, 0.5f),
                new(far, 2, 0.5f), new(inset, 2, 0.5f), normalZ);
            Face(lowerRow, new(0.5f, 0, inset), new(0.5f, 0, far),
                new(0.5f, 1, far), new(0.5f, 1, inset), normalX);
            Face(upperRow, new(0.5f, 1, inset), new(0.5f, 1, far),
                new(0.5f, 2, far), new(0.5f, 2, inset), normalX);
        }
        st.Index();
        st.GenerateTangents();
        return st.Commit();
    }

    private static Godot.Collections.Array<Aabb> BuildShapeCollisionAabbs(int shape)
    {
        var aabbs = new Godot.Collections.Array<Aabb>();
        if (shape == 1)
        {
            aabbs.Add(new Aabb(0, 0, 0, 1, 0.5f, 1));
            return aabbs;
        }
        // Approximate wedges for VoxelTool raycasts/box-mover; physics uses the true triangle mesh.
        const int slices = 8;
        for (int i = 0; i < slices; i++)
        {
            float x0 = i / (float)slices;
            float width = 1f / slices;
            float mid = x0 + width * 0.5f;
            switch (shape)
            {
                case 2: // height 1-x
                    aabbs.Add(new Aabb(x0, 0, 0, width, 1f - mid, 1));
                    break;
                case 3: // height x
                    aabbs.Add(new Aabb(x0, 0, 0, width, mid, 1));
                    break;
                case 4: // y >= x
                    aabbs.Add(new Aabb(x0, mid, 0, width, 1f - mid, 1));
                    break;
                case 5: // y >= 1-x
                    aabbs.Add(new Aabb(x0, 1f - mid, 0, width, mid, 1));
                    break;
            }
        }
        return aabbs;
    }

    private static Color Sample(Image image, int x, int y, Color fallback)
    {
        if (x >= image.GetWidth() || y >= image.GetHeight()) return fallback;
        var sample = image.GetPixel(x, y);
        return sample.A < 0.5f ? fallback : sample;
    }
}
