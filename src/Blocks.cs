using System;
using System.Collections.Generic;
using System.Collections.Frozen;
using System.Linq;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>3D model equivalents of 2D tile frame exceptions used by WorldGen.CanKillTile.</summary>
public enum TileFrameKind
{
    Normal = 0,
    /// <summary>Legacy centered non-blocking tree branch alias (also used by upper palm trunks).</summary>
    TreeBranchOrRoot = 1,
    /// <summary>Legacy centered non-blocking cactus arm alias.</summary>
    CactusArm = 2,
    TreeBranchPosX = 3,
    TreeBranchNegX = 4,
    TreeBranchPosZ = 5,
    TreeBranchNegZ = 6,
    TreeRootPosX = 7,
    TreeRootNegX = 8,
    TreeRootPosZ = 9,
    TreeRootNegZ = 10,
    CactusArmPosX = 11,
    CactusArmNegX = 12,
    CactusArmPosZ = 13,
    CactusArmNegZ = 14,
}

/// <summary>Per-block gameplay properties, independent of the voxel model.</summary>
public record BlockInfo(
    string Name,
    float Hardness = 1f,
    bool IsSolid = true,
    bool CanPlace = true,
    string? BiomeAffiliation = null
);

/// <summary>
/// Single entry point for all block-related queries — model indices, gameplay
/// metadata, and registration. Model indices are resolved automatically from
/// blocks_library.tres by converting the block ID to lowercase.
/// </summary>
public static class Blocks
{
    /// <summary>The loaded VoxelBlockyLibrary resource.</summary>
    public static VoxelBlockyLibrary Library { get; }

    /// <summary>
    /// Backing registry. Initialized from <see cref="modding.ModLoader.Content"/>
    /// after mod loading completes.
    /// </summary>
    private static System.Collections.Generic.IReadOnlyDictionary<string, BlockInfo>? _registry;

    private static FrozenDictionary<string, int> _models = FrozenDictionary<string, int>.Empty;
    private static FrozenDictionary<(string Id, int Shape), int> _shapeModels = FrozenDictionary<(string, int), int>.Empty;
    private static FrozenDictionary<(string Id, int Mask), int> _trackModels = FrozenDictionary<(string, int), int>.Empty;
    private static FrozenDictionary<(string Id, bool AlongZ, int Frame), int> _trackFrameModels =
        FrozenDictionary<(string, bool, int), int>.Empty;
    private static FrozenDictionary<(string Id, bool AlongZ, int Front, int Back), int> _trackPairedFrameModels =
        FrozenDictionary<(string, bool, int, int), int>.Empty;
    private static FrozenDictionary<(string Id, bool AlongZ, int Mask, int Front, int Back), int> _trackCornerModels =
        FrozenDictionary<(string, bool, int, int, int), int>.Empty;
    private static FrozenDictionary<int, (string Id, bool AlongZ, int Frame, int BackFrame)> _trackFrameInfo =
        FrozenDictionary<int, (string, bool, int, int)>.Empty;
    private static FrozenDictionary<int, (string Id, bool AlongZ, int Mask, int Front, int Back)> _trackCornerInfo =
        FrozenDictionary<int, (string, bool, int, int, int)>.Empty;
    private static FrozenDictionary<int, string> _ids = FrozenDictionary<int, string>.Empty;
    private static FrozenDictionary<int, int> _modelShapes = FrozenDictionary<int, int>.Empty;
    private static FrozenDictionary<int, LongMossVariant> _longMossVariants = FrozenDictionary<int, LongMossVariant>.Empty;
    private static FrozenDictionary<int, (int Style, int Stage)> _herbVariants = FrozenDictionary<int, (int, int)>.Empty;
    private static FrozenDictionary<int, TileFrameKind> _modelFrameKinds = FrozenDictionary<int, TileFrameKind>.Empty;
    private static FrozenDictionary<(string Id, TileFrameKind Kind), int> _frameVariantModels =
        FrozenDictionary<(string, TileFrameKind), int>.Empty;

    /// <summary>Decoded TileID 184 LongMoss variant: moss color style, support face, frame variant.</summary>
    public readonly record struct LongMossVariant(int Style, int SupportFace, int FrameVariant);

    /// <summary>
    /// Set by <see cref="modding.ModLoader"/> after mod loading.
    /// Returns the frozen ContentRegistry block dictionary.
    /// </summary>
    internal static void SetRegistry(
        System.Collections.Generic.IReadOnlyDictionary<string, BlockInfo> registry)
    {
        // Read Godot resources on the main thread, before the generator workers start.
        BlockPalette.Install(Library);
        WildLifeCrystalVisual.Install(Library);
        // Build a resource-name index once: VoxelBlockyLibrary.GetModelIndexFromResourceName is
        // a linear scan, which becomes expensive with thousands of appended track state models.
        var modelNameIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        var libraryModels = Library.Models;
        for (int modelIndex = 0; modelIndex < libraryModels.Count; modelIndex++)
        {
            var libraryModel = libraryModels[modelIndex];
            if (libraryModel == null) continue;
            string resourceName = libraryModel.ResourceName;
            if (!string.IsNullOrEmpty(resourceName))
                modelNameIndex[resourceName] = modelIndex;
        }
        int FindModel(string resourceName) =>
            modelNameIndex.TryGetValue(resourceName, out int index) ? index : -1;
        var models = new Dictionary<string, int>();
        var shapeModels = new Dictionary<(string Id, int Shape), int>();
        var trackModels = new Dictionary<(string Id, int Mask), int>();
        var trackFrameModels = new Dictionary<(string Id, bool AlongZ, int Frame), int>();
        var trackPairedFrameModels = new Dictionary<(string Id, bool AlongZ, int Front, int Back), int>();
        var trackCornerModels = new Dictionary<(string Id, bool AlongZ, int Mask, int Front, int Back), int>();
        var trackFrameInfo = new Dictionary<int, (string Id, bool AlongZ, int Frame, int BackFrame)>();
        var trackCornerInfo = new Dictionary<int, (string Id, bool AlongZ, int Mask, int Front, int Back)>();
        var ids = new Dictionary<int, string>();
        var modelShapes = new Dictionary<int, int>();
        var longMossVariants = new Dictionary<int, LongMossVariant>();
        var herbVariants = new Dictionary<int, (int Style, int Stage)>();
        var modelFrameKinds = new Dictionary<int, TileFrameKind>();
        var frameVariantModels = new Dictionary<(string, TileFrameKind), int>();
        foreach (var id in registry.Keys)
        {
            string resourceName = id.ToLowerInvariant();
            int model = FindModel(resourceName);
            if (model < 0) continue;
            models[id] = model;
            ids[model] = id;
            if (!BlockPalette.SupportsShaping(id)) continue;
            for (int shape = 1; shape <= 5; shape++)
            {
                int shaped = FindModel(resourceName + BlockPalette.ShapeSuffix(shape));
                if (shaped < 0) continue;
                shapeModels[(id, shape)] = shaped;
                ids[shaped] = id;
                modelShapes[shaped] = shape;
            }
        }
        foreach (string trackId in new[] { "MinecartTrack", "PressureTrack", "BoosterTrack" })
        {
            string baseName = trackId.ToLowerInvariant();
            for (int mask = 0; mask < 16; mask++)
            {
                string resourceName = mask == 0 ? baseName : baseName + "_m" + mask;
                int trackModel = FindModel(resourceName);
                if (trackModel < 0) continue;
                trackModels[(trackId, mask)] = trackModel;
                ids[trackModel] = trackId;
                modelShapes[trackModel] = 0;
            }
            // Appended 36-frame vanilla track states (X and rotated Z axis) after all legacy models.
            for (int frame = 0; frame < MinecartTrackRules.FrameCount; frame++)
            {
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string resourceName = BlockPalette.TrackFrameResourceName(trackId, alongZ, frame);
                    int frameModel = FindModel(resourceName);
                    if (frameModel < 0) continue;
                    trackFrameModels[(trackId, alongZ, frame)] = frameModel;
                    trackFrameInfo[frameModel] = (trackId, alongZ, frame, -1);
                    ids[frameModel] = trackId;
                    modelShapes[frameModel] = 0;
                }
            }
            int trackType = MinecartTrackRules.TrackTypeForBlockId(trackId);
            foreach (var pair in MinecartTrackRules.PairedBackFrames)
            {
                if (pair.TrackType != trackType) continue;
                for (int axis = 0; axis < 2; axis++)
                {
                    bool alongZ = axis == 1;
                    string resourceName = BlockPalette.TrackPairedFrameResourceName(
                        trackId, alongZ, pair.FrontFrame, pair.BackFrame);
                    int pairedModel = FindModel(resourceName);
                    if (pairedModel < 0) continue;
                    trackPairedFrameModels[(trackId, alongZ, pair.FrontFrame, pair.BackFrame)] = pairedModel;
                    trackFrameInfo[pairedModel] = (trackId, alongZ, pair.FrontFrame, pair.BackFrame);
                    ids[pairedModel] = trackId;
                    modelShapes[pairedModel] = 0;
                }
                foreach (int cornerMask in MinecartTrackRules.CornerMasks)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        bool alongZ = axis == 1;
                        string resourceName = BlockPalette.TrackCornerPairedResourceName(
                            trackId, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        int cornerModel = FindModel(resourceName);
                        if (cornerModel < 0) continue;
                        trackCornerModels[(trackId, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame)] = cornerModel;
                        trackCornerInfo[cornerModel] = (trackId, alongZ, cornerMask, pair.FrontFrame, pair.BackFrame);
                        ids[cornerModel] = trackId;
                        modelShapes[cornerModel] = 0;
                    }
                }
            }
        }
        foreach (var (coated, baseModel) in BlockPalette.CoatedModelAliases)
        {
            if (ids.TryGetValue(baseModel, out string? baseId))
                ids[coated] = baseId;
            modelShapes[coated] = modelShapes.GetValueOrDefault(baseModel, 0);
        }
        foreach (var (resourceName, blockId) in BlockPalette.PlantVariantModelAliases)
        {
            int variantModel = FindModel(resourceName);
            if (variantModel >= 0 && registry.ContainsKey(blockId))
            {
                models[resourceName] = variantModel;
                ids[variantModel] = blockId;
                modelShapes[variantModel] = 0;
            }
        }
        if (registry.ContainsKey("LongMoss"))
        {
            foreach (var (resourceName, style, supportFace, frameVariant) in BlockPalette.LongMossModelAliases)
            {
                int variantModel = FindModel(resourceName);
                if (variantModel >= 0)
                    longMossVariants[variantModel] = new LongMossVariant(style, supportFace, frameVariant);
            }
        }
        foreach (var (resourceName, blockId, frameKind) in
                 BlockPalette.TreeCactusFrameAliases.Concat(BlockPalette.DirectionalTreeCactusFrameAliases))
        {
            if (!registry.ContainsKey(blockId)) continue;
            int variantModel = FindModel(resourceName);
            if (variantModel < 0) continue;
            ids[variantModel] = blockId;
            modelShapes[variantModel] = 0;
            modelFrameKinds[variantModel] = frameKind;
            frameVariantModels[(blockId, frameKind)] = variantModel;
        }
        if (registry.ContainsKey("LifeCrystalBlock"))
        {
            if (WildLifeCrystalVisual.PartModelIndex > 0)
            {
                models["LifeCrystalBlockPart"] = WildLifeCrystalVisual.PartModelIndex;
                ids[WildLifeCrystalVisual.PartModelIndex] = "LifeCrystalBlock";
                modelShapes[WildLifeCrystalVisual.PartModelIndex] = 0;
            }
            if (WildLifeCrystalVisual.CoatedPartModelIndex > 0)
            {
                ids[WildLifeCrystalVisual.CoatedPartModelIndex] = "LifeCrystalBlock";
                modelShapes[WildLifeCrystalVisual.CoatedPartModelIndex] = 0;
            }
        }
        _registry = registry;
        _models = models.ToFrozenDictionary();
        _shapeModels = shapeModels.ToFrozenDictionary();
        _trackModels = trackModels.ToFrozenDictionary();
        _trackFrameModels = trackFrameModels.ToFrozenDictionary();
        _trackPairedFrameModels = trackPairedFrameModels.ToFrozenDictionary();
        _trackCornerModels = trackCornerModels.ToFrozenDictionary();
        _trackFrameInfo = trackFrameInfo.ToFrozenDictionary();
        _trackCornerInfo = trackCornerInfo.ToFrozenDictionary();
        _ids = ids.ToFrozenDictionary();
        _modelShapes = modelShapes.ToFrozenDictionary();
        _longMossVariants = longMossVariants.ToFrozenDictionary();
        foreach (var pair in models)
            if (BlockPalette.TryGetHerbBlockVariant(pair.Key, out int herbStyle, out int herbStage))
                herbVariants[pair.Value] = (herbStyle, herbStage);
        _herbVariants = herbVariants.ToFrozenDictionary();
        _modelFrameKinds = modelFrameKinds.ToFrozenDictionary();
        _frameVariantModels = frameVariantModels.ToFrozenDictionary();
    }

    static Blocks()
    {
        Library = GD.Load<VoxelBlockyLibrary>("res://src/blocks_library.tres");
    }

    /// <summary>Get the voxel model index for a block ID.</summary>
    public static int Model(string id) => _models.GetValueOrDefault(id, 0);

    /// <summary>Get the voxel model index for a block ID and hammer shape (0 = full cube).</summary>
    public static int Model(string id, int shape) =>
        shape <= 0 ? Model(id) : _shapeModels.GetValueOrDefault((id, shape), 0);

    /// <summary>Voxel model for a specific TileID 184 LongMoss style/support-face/frame variant.</summary>
    public static int LongMossModel(int style, int supportFace, int frameVariant)
    {
        string resourceName = BlockPalette.LongMossModelResourceName(style, supportFace, frameVariant);
        return resourceName == "longmoss" ? Model("LongMoss") : Model(resourceName);
    }

    public static bool IsLongMossModel(int model) =>
        model > 0 && _longMossVariants.ContainsKey(BaseModel(model));

    public static bool TryGetLongMossVariant(int model, out LongMossVariant variant) =>
        _longMossVariants.TryGetValue(BaseModel(model), out variant);

    /// <summary>Voxel model for alchemy herb style 0..6 and growth stage 0..2.</summary>
    public static int HerbModel(int style, int stage) => Model(BlockPalette.HerbBlockId(style, stage));

    public static bool IsHerbBlockId(string? blockId) =>
        BlockPalette.TryGetHerbBlockVariant(blockId, out _, out _);

    public static bool IsHerbModel(int model) =>
        model > 0 && _herbVariants.ContainsKey(BaseModel(model));

    public static bool TryGetHerbVariant(int model, out int style, out int stage)
    {
        if (_herbVariants.TryGetValue(BaseModel(model), out var variant))
        {
            style = variant.Style;
            stage = variant.Stage;
            return true;
        }
        style = -1;
        stage = -1;
        return false;
    }

    /// <summary>Echo-coated hidden-when-sight-hidden variant of a base voxel model (0 if uncoatable).</summary>
    public static int CoatedModel(int baseModel) =>
        baseModel == WildLifeCrystalVisual.PartModelIndex
            ? WildLifeCrystalVisual.CoatedPartModelIndex
            : BlockPalette.CoatedModel(baseModel);

    /// <summary>Echo-coated variant for a block ID and hammer shape.</summary>
    public static int CoatedModel(string id, int shape = 0) => CoatedModel(Model(id, shape));

    /// <summary>Restore the original uncoated model from a possibly echo-coated model.</summary>
    public static int BaseModel(int model) =>
        model == WildLifeCrystalVisual.CoatedPartModelIndex
            ? WildLifeCrystalVisual.PartModelIndex
            : BlockPalette.BaseModel(model);

    public static bool IsCoatedModel(int model) =>
        model == WildLifeCrystalVisual.CoatedPartModelIndex || BlockPalette.IsCoatedModel(model);

    /// <summary>Base block ID for a full or shaped voxel model.</summary>
    public static string Id(int model) => _ids.GetValueOrDefault(model, "Air");

    /// <summary>Vanilla TileID for a block ID (-1 for Air / unmapped pseudo blocks).</summary>
    public static int TileId(string id) => BlockPalette.TileIdOf(id);

    /// <summary>Hammer shape of a voxel model (0 = full cube, 1 = half, 2..5 = slopes 1..4).</summary>
    public static int ShapeOf(int model) => _modelShapes.GetValueOrDefault(model, 0);

    public static bool IsSolidModel(int model) =>
        model != 0 && _ids.TryGetValue(model, out string? id) && Info(id).IsSolid;

    /// <summary>Whether a voxel model is an unshaped solid cube (vanilla WorldGen.SolidTile).</summary>
    public static bool IsFullSolidModel(int model) =>
        model != 0 && _modelShapes.GetValueOrDefault(model, 0) == 0 && IsSolidModel(model);

    /// <summary>Voxel model for a minecart track block with the given cardinal connection mask.</summary>
    public static int TrackModel(string id, int mask) =>
        _trackModels.GetValueOrDefault((id, mask), 0);

    /// <summary>Voxel model for a vanilla 36-frame track frame along the X or Z axis.</summary>
    public static int TrackFrameModel(string id, bool alongZ, int frame) =>
        _trackFrameModels.GetValueOrDefault((id, alongZ, frame), 0);

    /// <summary>Voxel model for a paired vanilla FrontTrack/BackTrack state.</summary>
    public static int TrackPairedFrameModel(string id, bool alongZ, int frontFrame, int backFrame)
    {
        if (backFrame < 0) return TrackFrameModel(id, alongZ, frontFrame);
        return _trackPairedFrameModels.GetValueOrDefault((id, alongZ, frontFrame, backFrame), 0);
    }

    /// <summary>Voxel model for a 3D dual-axis corner carrying a paired track state.</summary>
    public static int TrackCornerPairedModel(string id, bool alongZ, int cornerMask,
        int frontFrame, int backFrame)
    {
        if (backFrame < 0) return 0;
        return _trackCornerModels.GetValueOrDefault((id, alongZ, cornerMask, frontFrame, backFrame), 0);
    }

    /// <summary>Decode a corner paired model into its block, stored pair axis, corner mask and frames.</summary>
    public static bool TryGetTrackCornerInfo(int model, out string blockId, out bool alongZ,
        out int cornerMask, out int frontFrame, out int backFrame)
    {
        if (_trackCornerInfo.TryGetValue(BaseModel(model), out var info))
        {
            blockId = info.Id;
            alongZ = info.AlongZ;
            cornerMask = info.Mask;
            frontFrame = info.Front;
            backFrame = info.Back;
            return true;
        }
        blockId = string.Empty;
        alongZ = false;
        cornerMask = 0;
        frontFrame = -1;
        backFrame = -1;
        return false;
    }

    public static bool IsTrackCornerPairedModel(int model) =>
        _trackCornerInfo.ContainsKey(BaseModel(model));

    public static int TrackCornerMaskOf(int model) =>
        TryGetTrackCornerInfo(model, out _, out _, out int mask, out _, out _) ? mask : 0;

    /// <summary>Decode a 36-frame track model into its block ID, axis and vanilla frame ID.</summary>
    public static bool TryGetTrackFrameInfo(int model, out string blockId, out bool alongZ, out int frame)
        => TryGetTrackFrameInfo(model, out blockId, out alongZ, out frame, out _);

    /// <summary>Decode a single or paired track model (BackFrame is -1 for single-layer tracks).</summary>
    public static bool TryGetTrackFrameInfo(int model, out string blockId, out bool alongZ,
        out int frame, out int backFrame)
    {
        if (_trackFrameInfo.TryGetValue(BaseModel(model), out var info))
        {
            blockId = info.Id;
            alongZ = info.AlongZ;
            frame = info.Frame;
            backFrame = info.BackFrame;
            return true;
        }
        blockId = string.Empty;
        alongZ = false;
        frame = -1;
        backFrame = -1;
        return false;
    }

    public static bool TryGetTrackFrame(int model, out bool alongZ, out int frame)
    {
        if (_trackFrameInfo.TryGetValue(BaseModel(model), out var info))
        {
            alongZ = info.AlongZ;
            frame = info.Frame;
            return true;
        }
        alongZ = false;
        frame = -1;
        return false;
    }

    public static int TrackFrameOf(int model)
    {
        if (TryGetTrackFrame(model, out _, out int frame)) return frame;
        return TryGetTrackCornerInfo(model, out _, out _, out _, out int cornerFront, out _)
            ? cornerFront : -1;
    }

    public static int TrackBackFrameOf(int model)
    {
        if (TryGetTrackFrameInfo(model, out _, out _, out _, out int back)) return back;
        return TryGetTrackCornerInfo(model, out _, out _, out _, out _, out int cornerBack)
            ? cornerBack : -1;
    }

    /// <summary>Whether a voxel model is any minecart track connection/frame variant.</summary>
    public static bool IsTrackModel(int model) => BlockPalette.IsTrackBlock(Id(model));

    /// <summary>Whether a voxel model is a hammerable Terraria platform.</summary>
    public static bool IsPlatformModel(int model) => Id(model) is "WoodPlatform" or "GoldenPlatform" or "EbonwoodPlatform" or "RichMahoganyPlatform" or "PearlwoodPlatform" or "BonePlatform" or "ShadewoodPlatform" or "BlueBrickPlatform" or "PinkBrickPlatform" or "GreenBrickPlatform" or "MetalShelf" or "BrassShelf" or "WoodShelf" or "DungeonShelf" or "ObsidianPlatform" or "GlassPlatform" or "PumpkinPlatform" or "SpookyPlatform" or "PalmWoodPlatform" or "MushroomPlatform" or "BorealWoodPlatform" or "SlimePlatform" or "SteampunkPlatform" or "SkywarePlatform" or "LivingWoodPlatform" or "HoneyPlatform" or "CactusPlatform" or "MartianPlatform" or "MeteoritePlatform" or "GranitePlatform" or "MarblePlatform" or "SpiderPlatform" or "LesionPlatform" or "CrystalPlatform" or "LihzahrdPlatform" or "FleshPlatform" or "FrozenPlatform" or "StonePlatform" or "AshWoodPlatform" or "CloudPlatform" or "DemonitePlatform" or "SnowPlatform" or "PinePlatform";

    /// <summary>Whether a voxel model is a decorative wild plant cut by tools/placement.</summary>
    public static bool IsCuttableModel(int model)
    {
        string id = Id(model);
        return BlockPalette.IsCutoutPlant(id);
    }

    /// <summary>Tree trunk block IDs generated by WorldFeatures.PlantTrees or sapling growth (chopped with an axe).</summary>
    public static bool IsTreeTrunk(string? blockId) => blockId is
        "Trunk" or "BorealTrunk" or "MahoganyTrunk" or "PalmTrunk" or
        "EbonwoodTrunk" or "ShadewoodTrunk" or "AshTrunk" or "PearlwoodTrunk" or
        "TopazGemTreeTrunk" or "AmethystGemTreeTrunk" or "SapphireGemTreeTrunk" or
        "EmeraldGemTreeTrunk" or "RubyGemTreeTrunk" or "DiamondGemTreeTrunk" or
        "AmberGemTreeTrunk" or "SakuraTrunk" or "WillowTrunk";

    /// <summary>Foliage block IDs removed with their tree when chopping any trunk.</summary>
    public static bool IsTreeFoliage(string? blockId) => blockId is
        "Leaves" or "PineTreeBlock" or
        "TopazGemTreeLeaves" or "AmethystGemTreeLeaves" or "SapphireGemTreeLeaves" or
        "EmeraldGemTreeLeaves" or "RubyGemTreeLeaves" or "DiamondGemTreeLeaves" or
        "AmberGemTreeLeaves" or "SakuraLeaves" or "WillowLeaves";

    /// <summary>Matching foliage block ID for a tree trunk (3D canopy block family).</summary>
    public static string? TreeFoliageForTrunk(string? trunkBlockId) => trunkBlockId switch
    {
        "BorealTrunk" => "PineTreeBlock",
        "AshTrunk" => "AshGrass",
        "TopazGemTreeTrunk" => "TopazGemTreeLeaves",
        "AmethystGemTreeTrunk" => "AmethystGemTreeLeaves",
        "SapphireGemTreeTrunk" => "SapphireGemTreeLeaves",
        "EmeraldGemTreeTrunk" => "EmeraldGemTreeLeaves",
        "RubyGemTreeTrunk" => "RubyGemTreeLeaves",
        "DiamondGemTreeTrunk" => "DiamondGemTreeLeaves",
        "AmberGemTreeTrunk" => "AmberGemTreeLeaves",
        "SakuraTrunk" => "SakuraLeaves",
        "WillowTrunk" => "WillowLeaves",
        _ when IsTreeTrunk(trunkBlockId) => "Leaves",
        _ => null,
    };

    /// <summary>True for a registered vanilla common sapling voxel model.</summary>
    public static bool IsSaplingModel(int model) =>
        SaplingRules.TryGetProfileForBlockId(Id(model), out _);

    public static bool IsSaplingBlockId(string? blockId) => SaplingRules.IsSaplingBlockId(blockId);

    /// <summary>Get gameplay metadata for a block ID.</summary>
    public static BlockInfo Info(string id)
    {
        if (_registry != null && _registry.TryGetValue(id, out var info))
            return info;
        // Fallback for pre-initialization: return Air
        return new BlockInfo("Air", Hardness: 0f, IsSolid: false, CanPlace: false);
    }

    /// <summary>Check whether a block ID is registered.</summary>
    public static bool Exists(string id) =>
        _registry?.ContainsKey(id) ?? false;

    public static IEnumerable<string> AllIds =>
        _registry?.Keys ?? Enumerable.Empty<string>();

    // ── Vanilla 1.4.6.2 mining support / pick-kill transform rules ─────

    /// <summary>
    /// Cutout plants/vines that require a valid supporting block below in the 3D mapping
    /// (vanilla PlantCheck/Vines SquareTileFrame support). Cobweb is cuttable but survives
    /// without support, so it is excluded.
    /// </summary>
    public static bool RequiresPlantSupport(string? blockId) => IsHerbBlockId(blockId) || blockId is
        "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "AbigailsFlower" or
        "JungleRose" or "Vines" or "JungleVines" or "HallowedPlants" or
        "MushroomPlants" or "AshPlants" or "CorruptPlants" or "CorruptThorns" or
        "CorruptVines" or "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" or
        "JungleThorns";

    /// <summary>
    /// 3D support validation for cutout plants. The 2D "tile below" cell maps to the 3D
    /// cell at -Y along world up, and the support must be a full unshaped cube (vanilla
    /// PlantCheck rejects halfBrick/sloped support). Biome-specific support types follow
    /// vanilla PlantCheck/CheckVines rules for the registered cutout plant set.
    /// </summary>
    public static bool IsValidPlantSupport(string? plantId, string? supportId, int supportModel)
    {
        if (string.IsNullOrEmpty(plantId) || !RequiresPlantSupport(plantId)) return false;
        if (BlockPalette.TryGetHerbBlockVariant(plantId, out int herbStyle, out _))
        {
            if (supportModel == 0 || !IsFullSolidModel(supportModel)) return false;
            return HerbRules.IsSupportGroundAllowed(herbStyle, supportId, false);
        }
        if (plantId is "Vines" or "JungleVines")
        {
            if (supportId == plantId) return true;
            if (supportModel == 0 || !IsFullSolidModel(supportModel)) return false;
        }
        else if (supportModel == 0 || !IsFullSolidModel(supportModel))
        {
            return false;
        }
        return plantId switch
        {
            "TallGrass" or "YellowMarigold" or "SkyBlueFlower" =>
                supportId is "Grass" or "CorruptGrass" or "CrimsonGrass" or "HallowedGrass" or "GolfGrass",
            "HallowedPlants" => supportId is "HallowedGrass" or "GolfGrassHallowed",
            "JungleRose" => supportId is "JungleGrass" or "LihzahrdBrick",
            "MushroomPlants" => supportId == "MushroomGrass",
            "AshPlants" => supportId == "AshGrass",
            "CorruptPlants" or "CorruptThorns" or "CorruptVines" =>
                supportId is "CorruptGrass" or "CorruptJungleGrass",
            "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" =>
                supportId is "CrimsonGrass" or "CrimsonJungleGrass",
            "JungleThorns" => supportId == "JungleGrass",
            "AbigailsFlower" => supportId is "Grass" or "CorruptGrass" or "CrimsonGrass" or
                "HallowedGrass" or "MushroomGrass" or "AshGrass" or "GolfGrass" or "GolfGrassHallowed",
            "Vines" => supportId is "Grass" or "CorruptGrass" or "CrimsonGrass" or
                "HallowedGrass" or "JungleGrass" or "Leaves" or "Vines" or "JungleVines",
            "JungleVines" => supportId is "JungleGrass" or "LihzahrdBrick" or "JungleVines",
            _ => false,
        };
    }

    public static bool IsCrackedDungeonBrick(string? blockId) => blockId is
        "CrackedBlueBrick" or "CrackedGreenBrick" or "CrackedPinkBrick";

    public static bool IsCactusBlock(string? blockId) => blockId == "CactusBlock";

    /// <summary>Appended HallowedPlants tile 73 frameX&gt;=108 flower-frame model.</summary>
    public static int HallowedPlantsFlowerModel => Model(BlockPalette.HallowedPlantFlowerAlias);

    public static bool IsHallowedPlantsFlowerModel(int model)
    {
        int flowerModel = HallowedPlantsFlowerModel;
        return flowerModel > 0 && model > 0 && BaseModel(model) == flowerModel;
    }

    /// <summary>Equivalent 2D tile frame exception kind carried by a 3D voxel model alias.</summary>
    public static TileFrameKind FrameKindOf(int model)
    {
        if (model <= 0) return TileFrameKind.Normal;
        if (_modelFrameKinds.TryGetValue(model, out var kind)) return kind;
        return _modelFrameKinds.TryGetValue(BaseModel(model), out kind) ? kind : TileFrameKind.Normal;
    }

    /// <summary>Model index for a tree branch/root or cactus arm frame alias (0 when unavailable).</summary>
    public static int FrameVariantModel(string id, TileFrameKind kind)
    {
        if (kind == TileFrameKind.Normal) return Model(id);
        return _frameVariantModels.TryGetValue((id, kind), out int model) ? model : 0;
    }

    /// <summary>Non-blocking 2D tree branch frames (including directional variants).</summary>
    public static bool IsTreeBranchFrame(TileFrameKind kind) => kind is
        TileFrameKind.TreeBranchOrRoot or TileFrameKind.TreeBranchPosX or
        TileFrameKind.TreeBranchNegX or TileFrameKind.TreeBranchPosZ or
        TileFrameKind.TreeBranchNegZ;

    /// <summary>Blocking 2D tree root frames (directionally shaped but still support-blocking).</summary>
    public static bool IsTreeRootFrame(TileFrameKind kind) => kind is
        TileFrameKind.TreeRootPosX or TileFrameKind.TreeRootNegX or
        TileFrameKind.TreeRootPosZ or TileFrameKind.TreeRootNegZ;

    /// <summary>Non-blocking 2D cactus arm frames (including directional variants).</summary>
    public static bool IsCactusArmFrame(TileFrameKind kind) => kind is
        TileFrameKind.CactusArm or TileFrameKind.CactusArmPosX or
        TileFrameKind.CactusArmNegX or TileFrameKind.CactusArmPosZ or
        TileFrameKind.CactusArmNegZ;

    public static TileFrameKind TreeBranchFrameForOffset(int dx, int dz) => (dx, dz) switch
    {
        ( > 0, _) => TileFrameKind.TreeBranchPosX,
        ( < 0, _) => TileFrameKind.TreeBranchNegX,
        (_, > 0) => TileFrameKind.TreeBranchPosZ,
        (_, < 0) => TileFrameKind.TreeBranchNegZ,
        _ => TileFrameKind.TreeBranchOrRoot,
    };

    public static TileFrameKind TreeRootFrameForOffset(int dx, int dz) => (dx, dz) switch
    {
        ( > 0, _) => TileFrameKind.TreeRootPosX,
        ( < 0, _) => TileFrameKind.TreeRootNegX,
        (_, > 0) => TileFrameKind.TreeRootPosZ,
        _ => TileFrameKind.TreeRootNegZ,
    };

    public static TileFrameKind CactusArmFrameForOffset(int dx, int dz) => (dx, dz) switch
    {
        ( > 0, _) => TileFrameKind.CactusArmPosX,
        ( < 0, _) => TileFrameKind.CactusArmNegX,
        (_, > 0) => TileFrameKind.CactusArmPosZ,
        (_, < 0) => TileFrameKind.CactusArmNegZ,
        _ => TileFrameKind.CactusArm,
    };

    /// <summary>
    /// Vanilla Player.DoesPickTargetTransformOnKill / WorldGen.KillTile(fail:true) block
    /// conversion: Grass/Corrupt/Hallowed/Crimson -> Dirt, Jungle/Mushroom grass -> Mud,
    /// AshGrass -> AshBlock, moss -> Stone, moss brick -> GrayBrick.
    /// </summary>
    public static string? PickKillTransformBlockId(string? blockId) => blockId switch
    {
        "Grass" or "CorruptGrass" or "HallowedGrass" or "CrimsonGrass" or
            "GolfGrass" or "GolfGrassHallowed" => "Dirt",
        "JungleGrass" or "MushroomGrass" or "CorruptJungleGrass" or
            "CrimsonJungleGrass" => "Mud",
        "AshGrass" => "AshBlock",
        "GreenMoss" or "BrownMoss" or "RedMoss" or "BlueMoss" or "PurpleMoss" or
            "LavaMoss" or "KryptonMoss" or "XenonMoss" or "ArgonMoss" or "VioletMoss" or
            "RainbowMoss" => "Stone",
        "GreenMossBrick" or "BrownMossBrick" or "RedMossBrick" or "BlueMossBrick" or
            "PurpleMossBrick" or "LavaMossBrick" or "KryptonMossBrick" or "XenonMossBrick" or
            "ArgonMossBrick" or "VioletMossBrick" or "RainbowMossBrick" => "GrayBrick",
        _ => null,
    };

    /// <summary>Map a broken block ID to the item ID it drops (null if no drop).</summary>
    public static string? DropItemId(string blockId) => blockId switch
    {
        "Dirt" or "Grass" => "DirtBlock",
        "Stone" => "StoneBlock",
        "Sand" => "SandBlock",
        "Sandstone" => "Sandstone",
        // WorldGen.KillTile_GetItemDrops case 147 Snow -> 593 (Snow Block),
        // case 161 Ice -> 664 (Ice Block).
        "Snow" => "SnowBlock",
        "Ice" => "IceBlock",
        "PurpleIceBlock" => "PurpleIceBlock",
        "PinkIceBlock" => "PinkIceBlock",
        "RedIceBlock" => "RedIceBlock",
        "Mud" => "MudBlock",
        // Vanilla Main.tileRope KillTile_GetItemDrops cases 213/214/353/365/366/449-451.
        "Rope" => "Rope",
        "Chain" => "Chain",
        "VineRope" => "VineRope",
        "SilkRope" => "SilkRope",
        "WebRope" => "WebRope",
        "SillyStreamerBlue" => "SillyStreamerBlue",
        "SillyStreamerGreen" => "SillyStreamerGreen",
        "SillyStreamerPink" => "SillyStreamerPink",
        "Trunk" or "Wood" => "Wood",
        // Vanilla WorldGen.KillTile_GetItemDrops case 191 LivingWood drops ItemID 9 Wood.
        "LivingWood" => "Wood",
        "CopperOre" => "CopperOre",
        "IronOre" => "IronOre",
        "SilverOre" => "SilverOre",
        "GoldOre" => "GoldOre",
        "MythrilOre" => "MythrilOre",
        "OrichalcumOre" => "OrichalcumOre",
        "CobaltOre" => "CobaltOre",
        "PalladiumOre" => "PalladiumOre",
        "AdamantiteOre" => "AdamantiteOre",
        "TitaniumOre" => "TitaniumOre",
        "Meteorite" => "Meteorite",
        "MeteoriteBrick" => "MeteoriteBrick",
        "Obsidian" => "Obsidian",
        "HoneyBlock" => "HoneyBlock",
        "CrispyHoneyBlock" => "CrispyHoneyBlock",
        "WoodPlatform" => "WoodPlatform",
        "GoldenPlatform" => "GoldenPlatform",
        "MinecartTrack" => "MinecartTrack",
        "PressureTrack" => "PressureTrack",
        "BoosterTrack" => "BoosterTrack",
        "RadioThingMonolith" => "DontStarveShaderItem",
        "Ebonstone" => "EbonstoneBlock",
        "Crimstone" => "CrimstoneBlock",
        "FleshBlock" => "FleshBlock",
        "Pearlstone" => "PearlstoneBlock",
        "Pearlsand" => "PearlsandBlock",
        "HallowedGrass" => "DirtBlock",
        "AbigailsFlower" => "AbigailsFlower",
        "CorruptGrass" => "DirtBlock",
        "CrimsonGrass" => "DirtBlock",
        "GolfGrass" or "GolfGrassHallowed" => "DirtBlock",
        "CorruptJungleGrass" or "CrimsonJungleGrass" => "MudBlock",
        "ShimmerBlock" => "ShimmerBlock",
        "EchoBlock" => "EchoBlock",
        "BlueDungeonBrick" => "BlueBrick",
        "GreenDungeonBrick" => "GreenBrick",
        "PinkDungeonBrick" => "PinkBrick",
        "CrackedBlueBrick" => "CrackedBlueBrick",
        "CrackedGreenBrick" => "CrackedGreenBrick",
        "CrackedPinkBrick" => "CrackedPinkBrick",
        "LihzahrdBrick" => "LihzahrdBrick",
        "GrayBrick" => "GrayBrick",
        "RedBrick" => "RedBrick",
        "CopperBrick" => "CopperBrick",
        "SilverBrick" => "SilverBrick",
        "GoldBrick" => "GoldBrick",
        "TinBrick" => "TinBrick",
        "TungstenBrick" => "TungstenBrick",
        "PlatinumBrick" => "PlatinumBrick",
        "IronBrick" => "IronBrick",
        "LeadBrick" => "LeadBrick",
        "ObsidianBrick" => "ObsidianBrick",
        "HellstoneBrick" => "HellstoneBrick",
        "SnowBrick" => "SnowBrick",
        "IceBrick" => "IceBrick",
        "SandstoneBrick" => "SandstoneBrick",
        "PearlstoneBrick" => "PearlstoneBrick",
        "EbonstoneBrick" => "EbonstoneBrick",
        "MudstoneBlock" => "MudstoneBlock",
        "CobaltBrick" => "CobaltBrick",
        "MythrilBrick" => "MythrilBrick",
        "AdamantiteBeam" => "AdamantiteBeam",
        "PalladiumColumn" => "PalladiumColumn",
        "BubblegumBlock" => "BubblegumBlock",
        "TitanstoneBlock" => "TitanstoneBlock",
        "LunarBrick" => "LunarBrick",
        "CrystalBlock" => "CrystalBlock",
        "AshBlock" => "AshBlock",
        "EbonsandBlock" => "EbonsandBlock",
        "IridescentBrick" => "IridescentBrick",
        "DemoniteBrick" => "DemoniteBrick",
        "CandyCaneBlock" => "CandyCaneBlock",
        "GreenCandyCaneBlock" => "GreenCandyCaneBlock",
        "RainbowBrick" => "RainbowBrick",
        "Cloud" => "Cloud",
        "SlimeBlock" => "SlimeBlock",
        "RainCloud" => "RainCloud",
        // WorldGen.KillTile_GetItemDrops case 194: Bone Block drops Bone (154).
        "BoneBlock" => "Bone",
        "FrozenSlimeBlock" => "FrozenSlimeBlock",
        "AsphaltBlock" => "AsphaltBlock",
        "SunplateBlock" => "SunplateBlock",
        "CrimsandBlock" => "CrimsandBlock",
        "AmethystGemsparkBlock" => "AmethystGemsparkBlock",
        "TopazGemsparkBlock" => "TopazGemsparkBlock",
        "SapphireGemsparkBlock" => "SapphireGemsparkBlock",
        "EmeraldGemsparkBlock" => "EmeraldGemsparkBlock",
        "RubyGemsparkBlock" => "RubyGemsparkBlock",
        "DiamondGemsparkBlock" => "DiamondGemsparkBlock",
        "AmberGemsparkBlock" => "AmberGemsparkBlock",
        "StoneSlab" => "StoneSlab",
        "SandstoneSlab" => "SandstoneSlab",
        "CopperPlating" => "CopperPlating",
        "CoralstoneBlock" => "CoralstoneBlock",
        "TinPlating" => "TinPlating",
        "WaterfallBlock" => "WaterfallBlock",
        "LavafallBlock" => "LavafallBlock",
        "ConfettiBlock" => "ConfettiBlock",
        "ConfettiBlockBlack" => "ConfettiBlockBlack",
        "HoneyfallBlock" => "HoneyfallBlock",
        "Marble" => "Marble",
        "Granite" => "Granite",
        "PinkSlimeBlock" => "PinkSlimeBlock",
        "SandFallBlock" => "SandFallBlock",
        "SnowFallBlock" => "SnowFallBlock",
        "SnowCloudBlock" => "SnowCloudBlock",
        "LavaCloud" => "LavaCloud",
        "StarCloud" => "StarCloud",
        "RainbowCloud" => "RainbowCloud",
        "SiltBlock" => "SiltBlock",
        "RedStucco" => "RedStucco",
        "YellowStucco" => "YellowStucco",
        "GreenStucco" => "GreenStucco",
        "GrayStucco" => "GrayStucco",
        "LivingFireBlock" => "LivingFireBlock",
        "LivingCursedFireBlock" => "LivingCursedFireBlock",
        "LivingDemonFireBlock" => "LivingDemonFireBlock",
        "LivingFrostFireBlock" => "LivingFrostFireBlock",
        "LivingIchorBlock" => "LivingIchorBlock",
        "LivingUltrabrightFireBlock" => "LivingUltrabrightFireBlock",
        "ActiveStoneBlock" => "ActiveStoneBlock",
        "InactiveStoneBlock" => "InactiveStoneBlock",
        "CorruptSandstone" => "CorruptSandstone",
        "CrimsonSandstone" => "CrimsonSandstone",
        "HallowSandstone" => "HallowSandstone",
        "LesionBlock" => "LesionBlock",
        "TeamBlockRed" => "TeamBlockRed",
        "TeamBlockPink" => "TeamBlockPink",
        "TeamBlockWhite" => "TeamBlockWhite",
        "PineTreeBlock" => "PineTreeBlock",
        "EbonwoodPlatform" => "EbonwoodPlatform",
        "RichMahoganyPlatform" => "RichMahoganyPlatform",
        "PearlwoodPlatform" => "PearlwoodPlatform",
        "BonePlatform" => "BonePlatform",
        "ShadewoodPlatform" => "ShadewoodPlatform",
        "BlueBrickPlatform" => "BlueBrickPlatform",
        "PinkBrickPlatform" => "PinkBrickPlatform",
        "GreenBrickPlatform" => "GreenBrickPlatform",
        "MetalShelf" => "MetalShelf",
        "BrassShelf" => "BrassShelf",
        "WoodShelf" => "WoodShelf",
        "DungeonShelf" => "DungeonShelf",
        "ObsidianPlatform" => "ObsidianPlatform",
        "GlassPlatform" => "GlassPlatform",
        "PumpkinPlatform" => "PumpkinPlatform",
        "SpookyPlatform" => "SpookyPlatform",
        "PalmWoodPlatform" => "PalmWoodPlatform",
        "MushroomPlatform" => "MushroomPlatform",
        "BorealWoodPlatform" => "BorealWoodPlatform",
        "SlimePlatform" => "SlimePlatform",
        "SteampunkPlatform" => "SteampunkPlatform",
        "SkywarePlatform" => "SkywarePlatform",
        "LivingWoodPlatform" => "LivingWoodPlatform",
        "HoneyPlatform" => "HoneyPlatform",
        "CactusPlatform" => "CactusPlatform",
        "MartianPlatform" => "MartianPlatform",
        "MeteoritePlatform" => "MeteoritePlatform",
        "GranitePlatform" => "GranitePlatform",
        "MarblePlatform" => "MarblePlatform",
        "SpiderPlatform" => "SpiderPlatform",
        "LesionPlatform" => "LesionPlatform",
        "MarbleBlock" => "MarbleBlock",
        "GraniteBlock" => "GraniteBlock",
        "SpiderBlock" => "SpiderBlock",
        "ChlorophyteBrick" => "ChlorophyteBrick",
        "CrimtaneBrick" => "CrimtaneBrick",
        "ShroomitePlating" => "ShroomitePlating",
        "CrimstoneBrick" => "CrimstoneBrick",
        "SmoothSandstone" => "SmoothSandstone",
        "SolarBrick" => "SolarBrick",
        "VortexBrick" => "VortexBrick",
        "NebulaBrick" => "NebulaBrick",
        "StardustBrick" => "StardustBrick",
        "GoldStarryGlassBlock" => "GoldStarryGlassBlock",
        "BlueStarryGlassBlock" => "BlueStarryGlassBlock",
        "AmethystStoneBlock" => "Amethyst",
        "TopazStoneBlock" => "Topaz",
        "SapphireStoneBlock" => "Sapphire",
        "EmeraldStoneBlock" => "Emerald",
        "RubyStoneBlock" => "Ruby",
        "DiamondStoneBlock" => "Diamond",
        "AmberStoneBlock" => "Amber",
        "ShimmerBrick" => "ShimmerBrick",
        "FallenStarBlock" => "FallenStarBlock",
        "HallowedBrick" => "HallowedBrick",
        "GothicBrick" => "GothicBrick",
        "OfficeBlock" => "OfficeBlock",
        "ForbiddenBlock" => "ForbiddenBlock",
        "WaterBlock" => "WaterBlock",
        "LunarBlockSolar" => "LunarBlockSolar",
        "LunarBlockVortex" => "LunarBlockVortex",
        "LunarBlockNebula" => "LunarBlockNebula",
        "LunarBlockStardust" => "LunarBlockStardust",
        "CrystalPlatform" => "CrystalPlatform",
        "LihzahrdPlatform" => "LihzahrdPlatform",
        "FleshPlatform" => "FleshPlatform",
        "FrozenPlatform" => "FrozenPlatform",
        "StonePlatform" => "StonePlatform",
        "AshWoodPlatform" => "AshWoodPlatform",
        "CloudPlatform" => "CloudPlatform",
        "DemonitePlatform" => "DemonitePlatform",
        "SnowPlatform" => "SnowPlatform",
        "PinePlatform" => "PinePlatform",
        "JungleGrass" => "MudBlock",
        "MushroomGrass" => "MudBlock",
        "MushroomPlants" => "GlowingMushroom",
        "AshGrass" => "AshBlock",
        "HellstoneOre" => "Hellstone",
        // WorldGen.KillTile_GetItemDrops case 40: ClayBlock drops ClayBlock (133).
        "ClayBlock" => "ClayBlock",
        "SlushBlock" => "SlushBlock",
        "HardenedSand" => "HardenedSand",
        "CorruptHardenedSand" => "CorruptHardenedSand",
        "CrimsonHardenedSand" => "CrimsonHardenedSand",
        "HallowHardenedSand" => "HallowHardenedSand",
        "HiveBlock" => "Hive",
        "TinOre" => "TinOre",
        "LeadOre" => "LeadOre",
        "TungstenOre" => "TungstenOre",
        "PlatinumOre" => "PlatinumOre",
        "DemoniteOre" => "DemoniteOre",
        "CrimtaneOre" => "CrimtaneOre",
        "CactusBlock" => "Cactus",
        "LifeCrystalBlock" => "LifeCrystal",
        "GlowingMushroomBlock" => "GlowingMushroom",
        "BorealTrunk" => "BorealWood",
        "MahoganyTrunk" => "RichMahogany",
        "PalmTrunk" => "PalmWood",
        "EbonwoodTrunk" => "Ebonwood",
        "ShadewoodTrunk" => "Shadewood",
        "AshTrunk" => "AshWood",
        "PearlwoodTrunk" => "Pearlwood",
        "TopazGemTreeTrunk" or "AmethystGemTreeTrunk" or "SapphireGemTreeTrunk" or
            "EmeraldGemTreeTrunk" or "RubyGemTreeTrunk" or "DiamondGemTreeTrunk" or
            "AmberGemTreeTrunk" => "StoneBlock",
        "SakuraTrunk" or "WillowTrunk" => "Wood",
        "CobwebBlock" => "Cobweb",
        // Vanilla KillTile_GetItemDrops: moss tiles drop StoneBlock (3), moss bricks drop
        // GrayBrick (129), crafted moss blocks drop themselves, Chlorophyte Ore drops 947.
        "GreenMoss" or "BrownMoss" or "RedMoss" or "BlueMoss" or "PurpleMoss" or
            "LavaMoss" or "KryptonMoss" or "XenonMoss" or "ArgonMoss" or "VioletMoss" or
            "RainbowMoss" => "StoneBlock",
        "GreenMossBrick" or "BrownMossBrick" or "RedMossBrick" or "BlueMossBrick" or
            "PurpleMossBrick" or "LavaMossBrick" or "KryptonMossBrick" or "XenonMossBrick" or
            "ArgonMossBrick" or "VioletMossBrick" or "RainbowMossBrick" => "GrayBrick",
        "LavaMossBlock" or "ArgonMossBlock" or "KryptonMossBlock" or "XenonMossBlock" or
            "VioletMossBlock" or "RainbowMossBlock" => blockId,
        "ChlorophyteOre" => "ChlorophyteOre",
        _ => null
    };

    /// <summary>Map a placeable item ID to its voxel block ID (null if not placeable).</summary>
    public static string? BlockIdFromItem(string itemId) => itemId switch
    {
        "DirtBlock" => "Dirt",
        "Rope" => "Rope",
        "Chain" => "Chain",
        "VineRope" => "VineRope",
        "SilkRope" => "SilkRope",
        "WebRope" => "WebRope",
        "SillyStreamerBlue" => "SillyStreamerBlue",
        "SillyStreamerGreen" => "SillyStreamerGreen",
        "SillyStreamerPink" => "SillyStreamerPink",
        "StoneBlock" => "Stone",
        "SandBlock" => "Sand",
        "Sandstone" => "Sandstone",
        "ClayBlock" => "ClayBlock",
        "SlushBlock" => "SlushBlock",
        "CorruptHardenedSand" => "CorruptHardenedSand",
        "CrimsonHardenedSand" => "CrimsonHardenedSand",
        "HallowHardenedSand" => "HallowHardenedSand",
        "SnowBlock" => "Snow",
        "PurpleIceBlock" => "PurpleIceBlock",
        "PinkIceBlock" => "PinkIceBlock",
        "RedIceBlock" => "RedIceBlock",
        "MudBlock" => "Mud",
        "EbonstoneBlock" => "Ebonstone",
        "CrimstoneBlock" => "Crimstone",
        "FleshBlock" => "FleshBlock",
        "PearlstoneBlock" => "Pearlstone",
        "PearlsandBlock" => "Pearlsand",
        "ShimmerBlock" => "ShimmerBlock",
        "EchoBlock" => "EchoBlock",
        "LihzahrdBrick" => "LihzahrdBrick",
        "BlueBrick" => "BlueDungeonBrick",
        "GreenBrick" => "GreenDungeonBrick",
        "PinkBrick" => "PinkDungeonBrick",
        "CrackedBlueBrick" => "CrackedBlueBrick",
        "CrackedGreenBrick" => "CrackedGreenBrick",
        "CrackedPinkBrick" => "CrackedPinkBrick",
        "Wood" => "Wood",
        "CopperOre" => "CopperOre",
        "IronOre" => "IronOre",
        "SilverOre" => "SilverOre",
        "GoldOre" => "GoldOre",
        "MythrilOre" => "MythrilOre",
        "OrichalcumOre" => "OrichalcumOre",
        "CobaltOre" => "CobaltOre",
        "PalladiumOre" => "PalladiumOre",
        "AdamantiteOre" => "AdamantiteOre",
        "TitaniumOre" => "TitaniumOre",
        "Meteorite" => "Meteorite",
        "MeteoriteBrick" => "MeteoriteBrick",
        "Obsidian" => "Obsidian",
        "HoneyBlock" => "HoneyBlock",
        "CrispyHoneyBlock" => "CrispyHoneyBlock",
        "WoodPlatform" => "WoodPlatform",
        "GoldenPlatform" => "GoldenPlatform",
        "MinecartTrack" => "MinecartTrack",
        "PressureTrack" => "PressureTrack",
        "BoosterTrack" => "BoosterTrack",
        "DontStarveShaderItem" => "RadioThingMonolith",
        "GrayBrick" => "GrayBrick",
        "RedBrick" => "RedBrick",
        "CopperBrick" => "CopperBrick",
        "SilverBrick" => "SilverBrick",
        "GoldBrick" => "GoldBrick",
        "TinBrick" => "TinBrick",
        "TungstenBrick" => "TungstenBrick",
        "PlatinumBrick" => "PlatinumBrick",
        "IronBrick" => "IronBrick",
        "LeadBrick" => "LeadBrick",
        "ObsidianBrick" => "ObsidianBrick",
        "HellstoneBrick" => "HellstoneBrick",
        "SnowBrick" => "SnowBrick",
        "IceBrick" => "IceBrick",
        "SandstoneBrick" => "SandstoneBrick",
        "PearlstoneBrick" => "PearlstoneBrick",
        "EbonstoneBrick" => "EbonstoneBrick",
        "MudstoneBlock" => "MudstoneBlock",
        "CobaltBrick" => "CobaltBrick",
        "MythrilBrick" => "MythrilBrick",
        "AdamantiteBeam" => "AdamantiteBeam",
        "PalladiumColumn" => "PalladiumColumn",
        "BubblegumBlock" => "BubblegumBlock",
        "TitanstoneBlock" => "TitanstoneBlock",
        "LunarBrick" => "LunarBrick",
        "CrystalBlock" => "CrystalBlock",
        "AshBlock" => "AshBlock",
        "EbonsandBlock" => "EbonsandBlock",
        "IridescentBrick" => "IridescentBrick",
        "DemoniteBrick" => "DemoniteBrick",
        "CandyCaneBlock" => "CandyCaneBlock",
        "GreenCandyCaneBlock" => "GreenCandyCaneBlock",
        "RainbowBrick" => "RainbowBrick",
        "Cloud" => "Cloud",
        "SlimeBlock" => "SlimeBlock",
        "RainCloud" => "RainCloud",
        "BoneBlock" => "BoneBlock",
        "FrozenSlimeBlock" => "FrozenSlimeBlock",
        "AsphaltBlock" => "AsphaltBlock",
        "SunplateBlock" => "SunplateBlock",
        "CrimsandBlock" => "CrimsandBlock",
        "AmethystGemsparkBlock" => "AmethystGemsparkBlock",
        "TopazGemsparkBlock" => "TopazGemsparkBlock",
        "SapphireGemsparkBlock" => "SapphireGemsparkBlock",
        "EmeraldGemsparkBlock" => "EmeraldGemsparkBlock",
        "RubyGemsparkBlock" => "RubyGemsparkBlock",
        "DiamondGemsparkBlock" => "DiamondGemsparkBlock",
        "AmberGemsparkBlock" => "AmberGemsparkBlock",
        "StoneSlab" => "StoneSlab",
        "SandstoneSlab" => "SandstoneSlab",
        "CopperPlating" => "CopperPlating",
        "CoralstoneBlock" => "CoralstoneBlock",
        "TinPlating" => "TinPlating",
        "WaterfallBlock" => "WaterfallBlock",
        "LavafallBlock" => "LavafallBlock",
        "ConfettiBlock" => "ConfettiBlock",
        "ConfettiBlockBlack" => "ConfettiBlockBlack",
        "HoneyfallBlock" => "HoneyfallBlock",
        "Marble" => "Marble",
        "Granite" => "Granite",
        "PinkSlimeBlock" => "PinkSlimeBlock",
        "SandFallBlock" => "SandFallBlock",
        "SnowFallBlock" => "SnowFallBlock",
        "SnowCloudBlock" => "SnowCloudBlock",
        "LavaCloud" => "LavaCloud",
        "StarCloud" => "StarCloud",
        "RainbowCloud" => "RainbowCloud",
        "SiltBlock" => "SiltBlock",
        "RedStucco" => "RedStucco",
        "YellowStucco" => "YellowStucco",
        "GreenStucco" => "GreenStucco",
        "GrayStucco" => "GrayStucco",
        "LivingFireBlock" => "LivingFireBlock",
        "LivingCursedFireBlock" => "LivingCursedFireBlock",
        "LivingDemonFireBlock" => "LivingDemonFireBlock",
        "LivingFrostFireBlock" => "LivingFrostFireBlock",
        "LivingIchorBlock" => "LivingIchorBlock",
        "LivingUltrabrightFireBlock" => "LivingUltrabrightFireBlock",
        "ActiveStoneBlock" => "ActiveStoneBlock",
        "InactiveStoneBlock" => "InactiveStoneBlock",
        "CorruptSandstone" => "CorruptSandstone",
        "CrimsonSandstone" => "CrimsonSandstone",
        "HallowSandstone" => "HallowSandstone",
        "LesionBlock" => "LesionBlock",
        "TeamBlockRed" => "TeamBlockRed",
        "TeamBlockPink" => "TeamBlockPink",
        "TeamBlockWhite" => "TeamBlockWhite",
        "PineTreeBlock" => "PineTreeBlock",
        "EbonwoodPlatform" => "EbonwoodPlatform",
        "RichMahoganyPlatform" => "RichMahoganyPlatform",
        "PearlwoodPlatform" => "PearlwoodPlatform",
        "BonePlatform" => "BonePlatform",
        "ShadewoodPlatform" => "ShadewoodPlatform",
        "BlueBrickPlatform" => "BlueBrickPlatform",
        "PinkBrickPlatform" => "PinkBrickPlatform",
        "GreenBrickPlatform" => "GreenBrickPlatform",
        "MetalShelf" => "MetalShelf",
        "BrassShelf" => "BrassShelf",
        "WoodShelf" => "WoodShelf",
        "DungeonShelf" => "DungeonShelf",
        "ObsidianPlatform" => "ObsidianPlatform",
        "GlassPlatform" => "GlassPlatform",
        "PumpkinPlatform" => "PumpkinPlatform",
        "SpookyPlatform" => "SpookyPlatform",
        "PalmWoodPlatform" => "PalmWoodPlatform",
        "MushroomPlatform" => "MushroomPlatform",
        "BorealWoodPlatform" => "BorealWoodPlatform",
        "SlimePlatform" => "SlimePlatform",
        "SteampunkPlatform" => "SteampunkPlatform",
        "SkywarePlatform" => "SkywarePlatform",
        "LivingWoodPlatform" => "LivingWoodPlatform",
        "HoneyPlatform" => "HoneyPlatform",
        "CactusPlatform" => "CactusPlatform",
        "MartianPlatform" => "MartianPlatform",
        "MeteoritePlatform" => "MeteoritePlatform",
        "GranitePlatform" => "GranitePlatform",
        "MarblePlatform" => "MarblePlatform",
        "SpiderPlatform" => "SpiderPlatform",
        "LesionPlatform" => "LesionPlatform",
        "MarbleBlock" => "MarbleBlock",
        "GraniteBlock" => "GraniteBlock",
        "SpiderBlock" => "SpiderBlock",
        "ChlorophyteBrick" => "ChlorophyteBrick",
        "CrimtaneBrick" => "CrimtaneBrick",
        "ShroomitePlating" => "ShroomitePlating",
        "CrimstoneBrick" => "CrimstoneBrick",
        "SmoothSandstone" => "SmoothSandstone",
        "SolarBrick" => "SolarBrick",
        "VortexBrick" => "VortexBrick",
        "NebulaBrick" => "NebulaBrick",
        "StardustBrick" => "StardustBrick",
        "GoldStarryGlassBlock" => "GoldStarryGlassBlock",
        "BlueStarryGlassBlock" => "BlueStarryGlassBlock",
        "AmethystStoneBlock" => "AmethystStoneBlock",
        "TopazStoneBlock" => "TopazStoneBlock",
        "SapphireStoneBlock" => "SapphireStoneBlock",
        "EmeraldStoneBlock" => "EmeraldStoneBlock",
        "RubyStoneBlock" => "RubyStoneBlock",
        "DiamondStoneBlock" => "DiamondStoneBlock",
        "AmberStoneBlock" => "AmberStoneBlock",
        "ShimmerBrick" => "ShimmerBrick",
        "FallenStarBlock" => "FallenStarBlock",
        "HallowedBrick" => "HallowedBrick",
        "GothicBrick" => "GothicBrick",
        "OfficeBlock" => "OfficeBlock",
        "ForbiddenBlock" => "ForbiddenBlock",
        "WaterBlock" => "WaterBlock",
        "LunarBlockSolar" => "LunarBlockSolar",
        "LunarBlockVortex" => "LunarBlockVortex",
        "LunarBlockNebula" => "LunarBlockNebula",
        "LunarBlockStardust" => "LunarBlockStardust",
        "CrystalPlatform" => "CrystalPlatform",
        "LihzahrdPlatform" => "LihzahrdPlatform",
        "FleshPlatform" => "FleshPlatform",
        "FrozenPlatform" => "FrozenPlatform",
        "StonePlatform" => "StonePlatform",
        "AshWoodPlatform" => "AshWoodPlatform",
        "CloudPlatform" => "CloudPlatform",
        "DemonitePlatform" => "DemonitePlatform",
        "SnowPlatform" => "SnowPlatform",
        "PinePlatform" => "PinePlatform",
        "Hellstone" => "HellstoneOre",
        "HardenedSand" => "HardenedSand",
        "Hive" => "HiveBlock",
        "TinOre" => "TinOre",
        "LeadOre" => "LeadOre",
        "TungstenOre" => "TungstenOre",
        "PlatinumOre" => "PlatinumOre",
        "DemoniteOre" => "DemoniteOre",
        "CrimtaneOre" => "CrimtaneOre",
        "Cactus" => "CactusBlock",
        "Cobweb" => "CobwebBlock",
        // Moss items are placement conversions (Stone/GrayBrick only) handled by
        // MossConversionSystem.TryGetMossPlacement, not generic air placement.
        "LavaMossBlock" => "LavaMossBlock",
        "ArgonMossBlock" => "ArgonMossBlock",
        "KryptonMossBlock" => "KryptonMossBlock",
        "XenonMossBlock" => "XenonMossBlock",
        "VioletMossBlock" => "VioletMossBlock",
        "RainbowMossBlock" => "RainbowMossBlock",
        "ChlorophyteOre" => "ChlorophyteOre",
        _ => null
    };
}
