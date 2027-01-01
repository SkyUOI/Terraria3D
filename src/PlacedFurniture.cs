using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// A placeable 3D Terraria crafting station (WorkBench, Furnace, IronAnvil) rendered
/// with authentic vanilla pixel art and optional furnace light glow.
/// </summary>
public partial class PlacedStation : Node3D
{
    public string StationId { get; set; } = "WorkBench";
    public Vector3I VoxelPos { get; set; }
    public bool IsNetworkProxy { get; set; }
    private readonly List<ImageTexture> _warTableFrames = new();
    private StandardMaterial3D? _warTableMaterial;
    private float _warTableFrameTimer;
    private int _warTableFrameIndex;

    public string ModelKey => StationId switch
    {
        "Furnace" => "station_furnace",
        "IronAnvil" => "station_ironanvil",
        "DemonAltar" => "station_demonaltar",
        "CrimsonAltar" => "station_crimsonaltar",
        "MythrilAnvil" => "station_mythrilanvil",
        "OrichalcumAnvil" => "station_orichalcumanvil",
        "LunarCraftingStation" => "station_lunarcraftingstation",
        "AdamantiteForge" => "station_adamantiteforge",
        "TitaniumForge" => "station_titaniumforge",
        "Hellforge" => "station_hellforge",
        "LihzahrdAltar" => "station_lihzahrdaltar",
        _ => "station_workbench",
    };

    /// <summary>Vanilla TileObjectData width/height for station tiles (in 16px tiles).</summary>
    internal static Vector2I FloorSize(string id) => id switch
    {
        "WorkBench" or "IronAnvil" or "MythrilAnvil" or "OrichalcumAnvil" => new(2, 1),
        "Furnace" or "DemonAltar" or "AdamantiteForge" or "TitaniumForge" or
            "Hellforge" or "LihzahrdAltar" or "CrimsonAltar" => new(3, 2),
        "LunarCraftingStation" => new(3, 3),
        "WarTable" => new(5, 4),
        "WarTableBanner" => new(1, 3),
        _ => Vector2I.One,
    };

    internal static bool IsFloorAnchoredStation(string id) => id != "WarTableBanner";

    /// <summary>Grid-aligned center for a station anchor; even widths straddle the block seam.</summary>
    internal static Vector3 CanonicalWorldPosition(Main main, string id, Vector3I voxelPos)
    {
        Vector3 pos = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
        if (IsFloorAnchoredStation(id) && FloorSize(id).X % 2 == 0)
            pos.X += Constants.BlockSize / 2f;
        return pos;
    }

    /// <summary>Vanilla grid footprint + support/overlap validation for a newly placed station.</summary>
    internal static bool CanPlaceAt(Main main, string id, Vector3I voxelPos) =>
        main?.Terrain != null && IsFloorAnchoredStation(id) &&
        PlacedHouseItem.FloorFits(main, voxelPos, FloorSize(id));

    /// <summary>True when cell falls inside any placed station's grid footprint.</summary>
    internal static bool OccupiesCell(Main main, Vector3I cell)
    {
        if (main?.GetTree() == null) return false;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main) continue;
            var delta = cell - station.VoxelPos;
            if (delta.Z != 0) continue;
            var size = FloorSize(station.StationId);
            int left = -(size.X - 1) / 2;
            if (delta.X >= left && delta.X < left + size.X && delta.Y >= 0 && delta.Y < size.Y)
                return true;
        }
        return false;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_station");
        if (GetParent() is Main stationMain)
        {
            stationMain.SpatialIndex.RegisterStation(this);
            if (stationMain.Terrain != null)
            {
                if (IsFloorAnchoredStation(StationId))
                    Position = CanonicalWorldPosition(stationMain, StationId, VoxelPos);
                // A fresh station at a previously mined coordinate starts with clean HitTile state.
                stationMain.MiningSystem?.ClearStationDamage(VoxelPos, StationId);
            }
        }

        if (StationId is "WarTable" or "WarTableBanner")
        {
            BuildWarTableVisual();
            return;
        }

        // Crimson Altar (tile 26) has an authentic baked pixel-art mesh shared with the
        // placed-furniture catalog; use it at the standard 8 px/tile station scale.
        if (StationId == "CrimsonAltar" && PlacedHouseItem.MeshFor("CrimsonAltar") is { } crimsonMesh)
        {
            AddChild(new MeshInstance3D
            {
                Name = "StationModel",
                Mesh = crimsonMesh,
                Scale = Vector3.One * (Constants.BlockSize / 8f),
            });
            AddChild(new OmniLight3D
            {
                Name = "AltarGlow",
                Position = new Vector3(0f, 0.65f, 0f),
                LightColor = new Color(0.90f, 0.24f, 0.30f),
                LightEnergy = 1.5f,
                OmniRange = 5.5f,
                ShadowEnabled = false,
            });
            return;
        }

        string modelPath = $"res://src/furniture/{ModelKey}.glb";
        var scene = LocalAssets.Scene(modelPath);
        if (scene != null)
        {
            var model = scene.Instantiate<Node3D>();
            model.Name = "StationModel";
            AddChild(model);
        }
        else
        {
            // Procedural 3D station for stations without a Blender model (Demon Altar,
            // Lunar Crafting Station, Mythril Anvil, ...).
            var model = new Node3D { Name = "StationModel" };
            AddChild(model);
            BuildProceduralStationModel(model);
        }

        if (StationId == "Furnace")
        {
            AddChild(new OmniLight3D
            {
                Name = "FurnaceGlow",
                Position = new Vector3(0f, 0.48f, 0f),
                LightColor = new Color(1f, 0.56f, 0.22f),
                LightEnergy = 1.9f,
                OmniRange = 6.5f,
                ShadowEnabled = false,
            });
        }
    }

    /// <summary>
    /// Old One's Army boss-drop furniture: War Table (vanilla tile 464, 5x4 tiles,
    /// 23-frame 90x72 sheet) and War Table Banner (tile 465, 2x3 tiles, 36x54).
    /// Rendered as authentic fixed-Y pixel billboards at 0.03125 m/px.
    /// </summary>
    public override void _ExitTree()
    {
        if (GetParent() is Main stationMain)
            stationMain.SpatialIndex.UnregisterStation(this);
        base._ExitTree();
    }

    private void BuildWarTableVisual()
    {
        const float pixel = 0.03125f;
        if (StationId == "WarTable")
        {
            var raw = LocalAssets.RawImage("Tiles_464");
            if (raw != null)
            {
                const int frameW = 90;
                const int frameH = 72;
                int frameCount = Mathf.Max(1, raw.GetHeight() / frameH);
                for (int i = 0; i < frameCount; i++)
                {
                    int y = i * frameH;
                    if (y + frameH > raw.GetHeight()) break;
                    _warTableFrames.Add(ImageTexture.CreateFromImage(raw.GetRegion(new Rect2I(0, y, frameW, frameH))));
                }
                if (_warTableFrames.Count > 0)
                {
                    _warTableMaterial = new StandardMaterial3D
                    {
                        AlbedoTexture = _warTableFrames[0],
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                        AlphaScissorThreshold = 0.5f,
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                        BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                        EmissionEnabled = true,
                        Emission = new Color(0.38f, 0.25f, 0.10f),
                        EmissionEnergyMultiplier = 0.25f,
                    };
                    float width = frameW * pixel;
                    float height = frameH * pixel;
                    AddChild(new MeshInstance3D
                    {
                        Name = "WarTableQuad",
                        Mesh = new QuadMesh { Size = new Vector2(width, height) },
                        Position = new Vector3(0f, height * 0.5f, 0f),
                        MaterialOverride = _warTableMaterial,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                }
            }
            AddChild(new OmniLight3D
            {
                Name = "WarTableGlow",
                Position = new Vector3(0f, 1.1f, 0f),
                LightColor = new Color(1f, 0.72f, 0.38f),
                LightEnergy = 0.9f,
                OmniRange = 3.5f,
                ShadowEnabled = false,
            });
            return;
        }
        var texture = LocalAssets.Image("Tiles_465");
        if (texture != null)
        {
            float width = 36f * pixel;
            float height = 54f * pixel;
            AddChild(new MeshInstance3D
            {
                Name = "WarTableBannerQuad",
                Mesh = new QuadMesh { Size = new Vector2(width, height) },
                Position = new Vector3(0f, height * 0.5f, 0f),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = texture,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.5f,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    public override void _Process(double delta)
    {
        if (_warTableFrames.Count <= 1 || _warTableMaterial == null) return;
        _warTableFrameTimer += (float)delta;
        if (_warTableFrameTimer < 0.16f) return;
        _warTableFrameTimer -= 0.16f;
        _warTableFrameIndex = (_warTableFrameIndex + 1) % _warTableFrames.Count;
        _warTableMaterial.AlbedoTexture = _warTableFrames[_warTableFrameIndex];
    }

    private void BuildProceduralStationModel(Node3D root)
    {
        static StandardMaterial3D Mat(Color albedo, float roughness = 0.72f, Color? emission = null)
        {
            var mat = new StandardMaterial3D { AlbedoColor = albedo, Roughness = roughness };
            if (emission is { } e)
            {
                mat.EmissionEnabled = true;
                mat.Emission = e;
                mat.EmissionEnergyMultiplier = 1.6f;
            }
            return mat;
        }
        static void Box(Node3D parent, string name, Vector3 size, Vector3 pos, Material mat)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = name,
                Position = pos,
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = mat,
            });
        }
        switch (StationId)
        {
            case "DemonAltar":
            case "CrimsonAltar":
                {
                    bool crimson = StationId == "CrimsonAltar";
                    var stone = Mat(crimson
                        ? new Color(0.24f, 0.15f, 0.16f)
                        : new Color(0.20f, 0.17f, 0.25f), 0.86f);
                    var trim = Mat(crimson
                        ? new Color(0.48f, 0.20f, 0.20f)
                        : new Color(0.34f, 0.25f, 0.42f), 0.75f);
                    var glow = Mat(crimson
                        ? new Color(0.86f, 0.20f, 0.30f)
                        : new Color(0.62f, 0.30f, 0.95f), 0.35f, crimson
                        ? new Color(0.85f, 0.18f, 0.28f)
                        : new Color(0.55f, 0.25f, 0.95f));
                    Box(root, "AltarBase", new Vector3(1.45f, 0.26f, 0.86f), new Vector3(0f, 0.13f, 0f), stone);
                    Box(root, "AltarWaist", new Vector3(0.88f, 0.34f, 0.58f), new Vector3(0f, 0.43f, 0f), trim);
                    Box(root, "AltarTop", new Vector3(1.20f, 0.14f, 0.70f), new Vector3(0f, 0.67f, 0f), stone);
                    foreach (float sx in new[] { -0.58f, 0.58f })
                        foreach (float sz in new[] { -0.30f, 0.30f })
                            Box(root, "AltarPillar", new Vector3(0.16f, 0.54f, 0.16f), new Vector3(sx, 0.50f, sz), trim);
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "AltarOrb",
                        Position = new Vector3(0f, 0.98f, 0f),
                        Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f },
                        MaterialOverride = glow,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                    root.AddChild(new OmniLight3D
                    {
                        Name = "AltarGlow",
                        Position = new Vector3(0f, 1.0f, 0f),
                        LightColor = crimson
                            ? new Color(0.90f, 0.24f, 0.30f)
                            : new Color(0.62f, 0.30f, 0.95f),
                        LightEnergy = 1.5f,
                        OmniRange = 5.5f,
                        ShadowEnabled = false,
                    });
                    break;
                }
            case "LunarCraftingStation":
                {
                    var baseMat = Mat(new Color(0.12f, 0.14f, 0.24f), 0.55f);
                    var gold = Mat(new Color(0.85f, 0.68f, 0.28f), 0.35f, new Color(0.55f, 0.40f, 0.10f));
                    var star = Mat(new Color(0.55f, 0.80f, 1.0f), 0.25f, new Color(0.40f, 0.70f, 1.0f));
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "LunarPedestal",
                        Position = new Vector3(0f, 0.26f, 0f),
                        Mesh = new CylinderMesh { TopRadius = 0.66f, BottomRadius = 0.78f, Height = 0.52f },
                        MaterialOverride = baseMat,
                    });
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "LunarRing",
                        Position = new Vector3(0f, 0.88f, 0f),
                        Rotation = new Vector3(0.3f, 0f, 0.25f),
                        Mesh = new TorusMesh { InnerRadius = 0.36f, OuterRadius = 0.50f },
                        MaterialOverride = gold,
                    });
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "LunarStar",
                        Position = new Vector3(0f, 0.95f, 0f),
                        Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f },
                        MaterialOverride = star,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                    break;
                }
            case "Hellforge":
                {
                    var obsidian = Mat(new Color(0.24f, 0.14f, 0.17f), 0.78f);
                    var brick = Mat(new Color(0.44f, 0.18f, 0.16f), 0.68f);
                    var magma = Mat(new Color(1.0f, 0.36f, 0.10f), 0.25f, new Color(1.0f, 0.28f, 0.06f));
                    Box(root, "HellforgeBase", new Vector3(0.96f, 0.18f, 0.70f), new Vector3(0f, 0.09f, 0f), obsidian);
                    Box(root, "HellforgeBody", new Vector3(0.84f, 0.44f, 0.58f), new Vector3(0f, 0.40f, 0f), brick);
                    Box(root, "HellforgeArch", new Vector3(0.90f, 0.12f, 0.62f), new Vector3(0f, 0.68f, 0f), obsidian);
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "HellforgeFire",
                        Position = new Vector3(0f, 0.38f, 0.26f),
                        Mesh = new BoxMesh { Size = new Vector3(0.46f, 0.28f, 0.12f) },
                        MaterialOverride = magma,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                    root.AddChild(new OmniLight3D
                    {
                        Name = "HellforgeLight",
                        Position = new Vector3(0f, 0.62f, 0.2f),
                        LightColor = new Color(1.0f, 0.38f, 0.12f),
                        LightEnergy = 1.9f,
                        OmniRange = 6.5f,
                        ShadowEnabled = false,
                    });
                    break;
                }
            case "LihzahrdAltar":
                {
                    var brick = Mat(new Color(0.48f, 0.26f, 0.12f), 0.80f);
                    var gold = Mat(new Color(0.86f, 0.66f, 0.22f), 0.40f);
                    var sun = Mat(new Color(1.0f, 0.82f, 0.24f), 0.20f, new Color(1.0f, 0.72f, 0.14f));
                    Box(root, "AltarStep", new Vector3(1.10f, 0.22f, 0.78f), new Vector3(0f, 0.11f, 0f), brick);
                    Box(root, "AltarPedestal", new Vector3(0.82f, 0.42f, 0.58f), new Vector3(0f, 0.43f, 0f), brick);
                    Box(root, "AltarTrim", new Vector3(0.92f, 0.10f, 0.66f), new Vector3(0f, 0.68f, 0f), gold);
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "SolarCrystal",
                        Position = new Vector3(0f, 0.94f, 0f),
                        Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f },
                        MaterialOverride = sun,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                    root.AddChild(new OmniLight3D
                    {
                        Name = "LihzahrdAltarLight",
                        Position = new Vector3(0f, 0.98f, 0f),
                        LightColor = new Color(1.0f, 0.78f, 0.26f),
                        LightEnergy = 1.8f,
                        OmniRange = 6.5f,
                        ShadowEnabled = false,
                    });
                    break;
                }
            case "AdamantiteForge":
            case "TitaniumForge":
                {
                    bool titanium = StationId == "TitaniumForge";
                    var shell = Mat(titanium ? new Color(0.55f, 0.58f, 0.65f) : new Color(0.33f, 0.16f, 0.16f), 0.72f);
                    var rim = Mat(titanium ? new Color(0.78f, 0.82f, 0.88f) : new Color(0.62f, 0.28f, 0.20f), 0.5f);
                    var core = Mat(titanium ? new Color(0.45f, 0.72f, 1.0f) : new Color(1.0f, 0.42f, 0.15f), 0.3f,
                        titanium ? new Color(0.30f, 0.62f, 1.0f) : new Color(1.0f, 0.30f, 0.08f));
                    Box(root, "ForgeBase", new Vector3(0.92f, 0.18f, 0.68f), new Vector3(0f, 0.09f, 0f), shell);
                    Box(root, "ForgeBody", new Vector3(0.68f, 0.42f, 0.50f), new Vector3(0f, 0.38f, 0f), shell);
                    Box(root, "ForgeRim", new Vector3(0.76f, 0.10f, 0.56f), new Vector3(0f, 0.64f, 0f), rim);
                    root.AddChild(new MeshInstance3D
                    {
                        Name = "ForgeGlow",
                        Position = new Vector3(0f, 0.70f, 0f),
                        Mesh = new BoxMesh { Size = new Vector3(0.44f, 0.08f, 0.30f) },
                        MaterialOverride = core,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                    root.AddChild(new OmniLight3D
                    {
                        Name = "ForgeLight",
                        Position = new Vector3(0f, 0.85f, 0f),
                        LightColor = titanium ? new Color(0.45f, 0.72f, 1.0f) : new Color(1.0f, 0.42f, 0.15f),
                        LightEnergy = 1.6f,
                        OmniRange = 5.0f,
                        ShadowEnabled = false,
                    });
                    break;
                }
            case "MythrilAnvil":
            case "OrichalcumAnvil":
                {
                    bool orichalcum = StationId == "OrichalcumAnvil";
                    var metal = Mat(orichalcum ? new Color(0.42f, 0.62f, 0.32f) : new Color(0.32f, 0.52f, 0.50f), 0.45f);
                    Box(root, "AnvilBase", new Vector3(0.80f, 0.16f, 0.46f), new Vector3(0f, 0.08f, 0f), metal);
                    Box(root, "AnvilWaist", new Vector3(0.40f, 0.34f, 0.30f), new Vector3(0f, 0.33f, 0f), metal);
                    Box(root, "AnvilTop", new Vector3(0.95f, 0.18f, 0.42f), new Vector3(0f, 0.59f, 0f), metal);
                    break;
                }
            default:
                {
                    var wood = Mat(new Color(0.48f, 0.33f, 0.20f), 0.82f);
                    Box(root, "StationTop", new Vector3(0.92f, 0.12f, 0.58f), new Vector3(0f, 0.52f, 0f), wood);
                    foreach (float sx in new[] { -0.36f, 0.36f })
                        foreach (float sz in new[] { -0.20f, 0.20f })
                            Box(root, "StationLeg", new Vector3(0.12f, 0.46f, 0.12f), new Vector3(sx, 0.23f, sz), wood);
                    break;
                }
        }
    }

}

/// <summary>
/// A placeable 3D Terraria Chest with 40 storage slots (4×10 vanilla layout),
/// supporting Loot All, Deposit All, Quick Stack, and world persistence.
/// </summary>
public partial class PlacedChest : Node3D
{
    public const int SlotCount = 40;
    public const int PiggyBankContainerIndex = -2;
    public const int SafeContainerIndex = -3;
    public const int DefendersForgeContainerIndex = -4;
    public const int VoidVaultContainerIndex = -5;
    private const int TrappedFrameTicks = 6;
    private static readonly int[] TrappedFrameData = [1, 2, 2, 2, 1];
    private MeshInstance3D? _visual;
    private ItemStack[] _slots = new ItemStack[SlotCount];
    public bool IsPlayerBankView { get; private set; }
    public int BankContainerIndex { get; private set; }
    public Node3D? BankAnchorNode { get; private set; }
    private ArrayMesh[]? _frames;
    private double _counter;
    private bool _trappedAnimating;
    private double _trappedTicks;
    private int _trappedStep;
    public int LidFrame { get; private set; }
    public int TrappedAnimationFrame { get; private set; }
    public int TrappedTriggerCount { get; private set; }
    public bool IsOpen { get; private set; }
    internal bool Animated => _frames != null;
    public bool IsDresser => IsDresserItem(ChestKey);
    public MeshInstance3D? Visual => _visual;
    public override void _ExitTree()
    {
        if (GetParent() is Main chestMain)
            chestMain.SpatialIndex.UnregisterChest(this);
        base._ExitTree();
    }

    public bool IsTrappedChest => IsTrappedChestItem(ChestKey);
    /// <summary>Vanilla chest key item id required to unlock this chest (empty when unlocked).</summary>
    public string LockedKeyItemId { get; private set; } = string.Empty;
    public bool IsLocked => !string.IsNullOrEmpty(LockedKeyItemId);
    public int UnlockCount { get; private set; }
    internal static bool IsDresserItem(string id) =>
        id.EndsWith("Dresser", StringComparison.Ordinal) && PlacedHouseItem.HasModel(id);

    internal static bool IsKnownLockKey(string keyItemId) => keyItemId is
        "GoldenKey" or "ShadowKey" or "JungleKey" or "CorruptionKey" or "CrimsonKey" or
        "HallowedKey" or "FrozenKey" or "DungeonDesertKey";

    // Vanilla Chest.Unlock NPC.downedPlantBoss gate for dungeon biome chests.
    internal static bool KeyRequiresPlantera(string keyItemId) => keyItemId is
        "JungleKey" or "CorruptionKey" or "CrimsonKey" or "HallowedKey" or
        "FrozenKey" or "DungeonDesertKey";

    // Vanilla Player.TileInteractionsUse flag16 = num78 != 329: ShadowKey is reusable.
    internal static bool KeyIsConsumedOnUnlock(string keyItemId) =>
        !string.Equals(keyItemId, "ShadowKey", StringComparison.Ordinal);

    /// <summary>Vanilla locked chest styles (Chest.cs IsLocked/Unlock + GetDungeonLootAndChestStyle).</summary>
    internal static string LockedKeyForStructureChest(string chestKey)
    {
        string style = ChestStyleKey(chestKey);
        return style switch
        {
            "JungleChest" => "JungleKey",
            "CorruptionChest" => "CorruptionKey",
            "CrimsonChest" => "CrimsonKey",
            "HallowedChest" => "HallowedKey",
            "FrozenChest" => "FrozenKey",
            "DungeonDesertChest" => "DungeonDesertKey",
            "ShadowHell" => "ShadowKey",
            "Dungeon" or "DungeonPink" or "DungeonGreen" or
                "DungeonStyle1" or "DungeonStyle2" or "DungeonStyle5" or "DungeonStyle7" => "GoldenKey",
            _ => string.Empty,
        };
    }

    internal void ApplyGeneratedStructureLock(string chestKey)
    {
        string key = LockedKeyForStructureChest(chestKey);
        if (key.Length > 0) LockedKeyItemId = key;
    }

    internal void ApplyLockedKey(string? keyItemId)
    {
        string key = keyItemId ?? string.Empty;
        if (key.Length > 0 && !IsKnownLockKey(key)) return;
        LockedKeyItemId = key;
        if (IsLocked && IsOpen) SetOpen(false);
    }

    public bool CanUnlock(Main? main, Inventory? inventory)
    {
        if (!IsLocked) return true;
        if (inventory == null) return false;
        if (KeyRequiresPlantera(LockedKeyItemId) && main?.IsBossDefeated("Plantera") != true)
            return false;
        return inventory.HasItem(LockedKeyItemId, 1);
    }

    /// <summary>Vanilla Chest.Unlock + Player key lookup/consume with unlock sound cue type 22.</summary>
    public bool TryUnlock(Main? main, Inventory? inventory)
    {
        if (!IsLocked) return true;
        if (!CanUnlock(main, inventory)) return false;
        string key = LockedKeyItemId;
        if (KeyIsConsumedOnUnlock(key))
            inventory!.ConsumeItem(key, 1);
        LockedKeyItemId = string.Empty;
        if (IsOpen) SetOpen(false);
        SoundManager.PlayLegacyNamedCue("Unlock", GlobalPosition);
        UnlockCount++;
        return true;
    }

    internal static bool IsTrappedChestItem(string id) =>
        !string.IsNullOrEmpty(id) && PlacedHouseItem.MeshFor(id)?.HasMeta("trapped_chest") == true;

    // Tile 88: the selected voxel is the middle lower cell of the 3×2 front.
    internal Aabb Bounds => IsDresser
        ? new Aabb(GlobalPosition - new Vector3(1.5f, 0, 0.5f) * Constants.BlockSize,
            new Vector3(3, 2, 1) * Constants.BlockSize)
        : new(GlobalPosition - new Vector3(1, 0, 1) * Constants.BlockSize,
        Vector3.One * (2 * Constants.BlockSize));

    // World-generated structure chests store site/style keys (Surface1, Dungeon, Skyware2,
    // "JungleTemple:1,0:JungleTemple", ...) instead of item ids. They are real storage chests:
    // map each style key to the matching vanilla chest item so opening, animation, naming,
    // mining drops, persistence and multiplayer sync all resolve through the storage path.
    private static readonly Dictionary<string, string> StructureChestItemIds = new(StringComparer.Ordinal)
    {
        ["Skyware"] = "SkywareChest",
        ["Dungeon"] = "GoldChest",
        ["DungeonStyle1"] = "GoldChest",
        ["DungeonStyle2"] = "GoldChest",
        ["DungeonStyle5"] = "GoldChest",
        ["DungeonKeyChest"] = "GoldChest",
        ["DungeonStyle7"] = "GoldChest",
        ["DungeonPink"] = "PinkDungeonChest",
        ["DungeonGreen"] = "GreenDungeonChest",
        ["JungleTemple"] = "LihzahrdChest",
        ["LihzahrdAltar"] = "LihzahrdChest",
        ["Shadow"] = "ShadowChest",
        ["Crimson"] = "CrimsonChest",
        ["LivingTree"] = "LivingWoodChest",
        ["Pyramid"] = "GoldChest",
        ["UndergroundDesert"] = "DesertChest",
        ["UndergroundDesertDeep"] = "DesertChest",
        ["MushroomCave"] = "MushroomChest",
        ["JungleIvyChest1"] = "IvyChest",
        ["JungleIvyChest2"] = "IvyChest",
        ["JungleIvyChest3"] = "IvyChest",
        ["JungleIvyChest4"] = "IvyChest",
        ["JungleIvyChest5"] = "IvyChest",
        ["SpiderCave"] = "WebCoveredChest",
        ["OceanWest"] = "WaterChest",
        ["OceanEast"] = "WaterChest",
        ["ShadowHell"] = "ShadowChest",
    };

    internal static string ChestStyleKey(string chestKey)
    {
        int separator = chestKey.LastIndexOf(':');
        return separator >= 0 && separator + 1 < chestKey.Length ? chestKey[(separator + 1)..] : chestKey;
    }

    internal static bool TryGetStructureChestItemId(string chestKey, out string itemId)
    {
        itemId = string.Empty;
        if (string.IsNullOrEmpty(chestKey)) return false;
        string style = ChestStyleKey(chestKey);
        if (StructureChestItemIds.TryGetValue(style, out string? mapped))
        {
            itemId = mapped;
            return true;
        }
        if (style.StartsWith("Skyware", StringComparison.Ordinal) && style.Length > 7 && char.IsDigit(style[7]))
        {
            itemId = "SkywareChest";
            return true;
        }
        if (style.StartsWith("Surface", StringComparison.Ordinal) && style.Length > 7 && char.IsDigit(style[7]))
        {
            itemId = "Chest";
            return true;
        }
        return false;
    }

    internal static bool IsStructureChestKey(string chestKey) =>
        TryGetStructureChestItemId(chestKey, out _);

    // "Golden" is the saved/network key for the GoldenChest item (model GoldenChest.res);
    // structure style keys resolve to their vanilla chest item; other storage keys use the item id directly.
    internal static string StorageModelId(string chestKey)
    {
        if (chestKey == "Golden") return "GoldenChest";
        return TryGetStructureChestItemId(chestKey, out string itemId) ? itemId : chestKey;
    }

    internal static string DropItemId(string chestKey) => StorageModelId(chestKey);

    /// <summary>Whether an item id is a placeable storage chest/dresser/barrel/trash can.</summary>
    internal static bool IsStorage(string id) => IsStorageItemKey(id);

    private static bool IsStorageItemKey(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return id == "Golden"
            ? PlacedHouseItem.MeshFor("GoldenChest")?.HasMeta("chest_open") == true
            : IsDresserItem(id) || (id is "Barrel" or "TrashCan" || id.EndsWith("Chest", StringComparison.Ordinal)) &&
              PlacedHouseItem.MeshFor(id)?.HasMeta("chest_open") == true;
    }

    /// <summary>
    /// Whether a PlacedChest key (item id or generated world-structure style key) resolves
    /// to a storage chest. Item ids and structure keys must be checked separately because
    /// "LihzahrdAltar" is both a placeable station item and a temple chest style key.
    /// </summary>
    internal static bool IsStorageChestKey(string chestKey)
    {
        if (string.IsNullOrEmpty(chestKey)) return false;
        if (TryGetStructureChestItemId(chestKey, out string mapped))
            return PlacedHouseItem.MeshFor(mapped)?.HasMeta("chest_open") == true;
        return IsStorageItemKey(chestKey);
    }

    internal void SetOpen(bool open)
    {
        if (IsTrappedChest) return;
        if (open && IsLocked) return;
        IsOpen = open;
        SetPhysicsProcess(Animated);
    }

    /// <summary>
    /// Vanilla fake chest (tile 441/468) interaction: opening plays the temporary animation
    /// sequence 1,2,2,2,1 at six ticks per step and pulses all wires in its 2x2 footprint.
    /// </summary>
    public bool TriggerTrappedChest(Main main)
    {
        if (!IsTrappedChest || _frames == null || _visual == null || IsQueuedForDeletion()) return false;
        _trappedAnimating = true;
        _trappedStep = 0;
        _trappedTicks = 0;
        TrappedTriggerCount++;
        ApplyTrappedFrame(TrappedFrameData[0]);
        SetProcess(true);
        SoundManager.PlayLegacyNamedCue("Mech_0", GlobalPosition);
        main.Wiring.TriggerArea(TrappedFootprintCells());
        return true;
    }

    private Vector3I[] TrappedFootprintCells()
    {
        var cells = new Vector3I[8];
        int index = 0;
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                    cells[index++] = VoxelPos + new Vector3I(x, y, z);
        return cells;
    }

    private void ApplyTrappedFrame(int frame)
    {
        frame = Mathf.Clamp(frame, 0, 2);
        TrappedAnimationFrame = frame;
        LidFrame = frame;
        if (_visual != null && _frames != null) _visual.Mesh = _frames[frame];
    }

    private void AdvanceTrappedChestTicks(double ticks)
    {
        if (!_trappedAnimating) return;
        _trappedTicks += ticks;
        while (_trappedTicks >= TrappedFrameTicks)
        {
            _trappedTicks -= TrappedFrameTicks;
            _trappedStep++;
            if (_trappedStep >= TrappedFrameData.Length)
            {
                _trappedAnimating = false;
                ApplyTrappedFrame(0);
                SetProcess(false);
                return;
            }
            ApplyTrappedFrame(TrappedFrameData[_trappedStep]);
        }
    }

    public void AdvanceTrappedChestForTest(int ticks)
    {
        if (ticks < 0) ticks = 0;
        AdvanceTrappedChestTicks(ticks);
    }

    public override void _Process(double delta)
    {
        if (_trappedAnimating) AdvanceTrappedChestTicks(delta * 60.0);
    }

    // Chest.UpdateChestFrames: reverse in place, endpoints at 0 and 10 ticks.
    public override void _PhysicsProcess(double delta)
    {
        if (_frames == null || _visual == null) return;
        _counter = Math.Clamp(_counter + (IsOpen ? 60 : -60) * delta, 0, 10);
        int frame = _counter <= 0 ? 0 : _counter >= 10 ? 2 : 1;
        if (frame != LidFrame)
        {
            LidFrame = frame;
            _visual.Mesh = _frames[frame];
        }
        if (frame != 1) SetPhysicsProcess(false);
    }

    internal static PlacedChest? At(Main main, Vector3I cell)
    {
        foreach (string group in new[] { "storage_chests", "trapped_chests" })
            foreach (var node in main.GetTree().GetNodesInGroup(group))
            {
                if (node is not PlacedChest chest || chest.IsQueuedForDeletion() || chest.GetParent() != main) continue;
                var offset = cell - chest.VoxelPos;
                if ((uint)offset.Y >= 2) continue;
                if (chest.IsDresser ? offset.Z == 0 && Math.Abs(offset.X) <= 1 :
                    (uint)offset.X < 2 && (uint)offset.Z < 2) return chest;
            }
        return null;
    }

    private static bool HasSupport(Main main, PlacedChest chest)
    {
        if (chest.IsDresser || chest.ChestKey == "DefendersForge")
        {
            for (int x = -1; x <= 1; x++)
                if (!PlacedHouseItem.SupportsBanner(
                    main.GetVoxelModel(chest.VoxelPos + new Vector3I(x, -1, 0))))
                    return false;
            return true;
        }
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
                if (!PlacedHouseItem.SupportsBanner(
                    main.GetVoxelModel(chest.VoxelPos + new Vector3I(x, -1, z))))
                    return false;
        return true;
    }

    private static void BreakStorageChestFromSupport(Main main, PlacedChest chest)
    {
        var spawn = main.SpawnManager;
        if (spawn == null) return;
        if (chest.IsOpen) chest.SetOpen(false);
        var center = chest.Bounds.GetCenter();
        for (int i = 0; i < SlotCount; i++)
        {
            var slot = chest.Slots[i];
            if (slot.IsEmpty) continue;
            if (spawn.SpawnDroppedItem(slot.ItemId!, slot.Amount, center, slot.PrefixId) == null)
                return;
            chest.Slots[i] = ItemStack.Empty;
        }
        main.MiningSystem?.ClearFurnitureDamage(chest.VoxelPos, chest.ChestKey);
        chest.TryRemove(main);
    }

    /// <summary>
    /// Vanilla tile framing for chests/dressers: losing any supporting floor cell destroys
    /// the chest and drops its item. Fake/trapped chests (441/468) are grid mines; storage
    /// chests/dressers (21/467/88) also drop their stored contents when support is lost.
    /// </summary>
    internal static void SupportChanged(Main main, Vector3I cell)
    {
        if (main?.Terrain == null) return;
        var chest = At(main, cell + Vector3I.Up);
        if (chest == null || chest.IsQueuedForDeletion() || chest.ChestKey == "DefendersForge") return;
        if (HasSupport(main, chest)) return;
        main.MiningSystem?.ClearFurnitureDamage(chest.VoxelPos, chest.ChestKey);
        if (chest.IsTrappedChest)
            chest.TryRemove(main);
        else
            BreakStorageChestFromSupport(main, chest);
    }

    internal static bool CanPlaceDresser(Main main, Vector3I origin) =>
        PlacedHouseItem.FloorFits(main, origin, new Vector2I(3, 2));

    // Vanilla tile 463 DefendersForge uses Style3x4 (3 wide, 4 tall, Origin (1,3)).
    internal static bool CanPlaceDefendersForge(Main main, Vector3I origin) =>
        PlacedHouseItem.FloorFits(main, origin, new Vector2I(3, 4));

    internal static bool CanPlace(Main main, Vector3I origin, bool storage)
    {
        if (!PlacedHouseItem.CanPlaceCrate(main, origin)) return false;
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
            {
                var cell = origin + new Vector3I(x, 0, z);
                if (storage && !PlacedHouseItem.SupportsBanner(main.GetVoxelModel(cell + Vector3I.Down))) return false;
                if (At(main, cell) != null || At(main, cell + Vector3I.Up) != null ||
                    PlacedHouseItem.DoorAt(main, cell) != null || PlacedHouseItem.DoorAt(main, cell + Vector3I.Up) != null) return false;
            }
        return true;
    }

    internal bool TryRemove(Main main)
    {
        if ((!Animated && !IsDresser) || IsQueuedForDeletion() || IsOpen || Array.Exists(Slots, slot => !slot.IsEmpty)) return false;
        // Fake chests are local circuit switches (not part of chest-content replication).
        if (IsTrappedChest)
        {
            if (main.SpawnManager.SpawnDroppedItem(DropItemId(ChestKey), 1, Bounds.GetCenter()) == null) return false;
            QueueFree();
            return true;
        }
        var net = main.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
                return net.RequestChestRemove(net.ChestKeyFor(this));
            if (net.GetChestLockHolder(net.ChestKeyFor(this)) != 0)
                return false;
            if (main.SpawnManager.SpawnDroppedItem(DropItemId(ChestKey), 1, Bounds.GetCenter()) == null) return false;
            MarkStructureChestRemoved(main);
            net.NotifyHostChestRemoved(this);
            QueueFree();
            return true;
        }
        if (main.SpawnManager.SpawnDroppedItem(DropItemId(ChestKey), 1, Bounds.GetCenter()) == null) return false;
        MarkStructureChestRemoved(main);
        QueueFree();
        return true;
    }

    /// <summary>
    /// Persist a mined world-structure chest so idempotent structure generation does not
    /// respawn it (and its original loot) after reload.
    /// </summary>
    internal void MarkStructureChestRemoved(Main main)
    {
        if (IsStructureChestKey(ChestKey)) main?.Persistence?.MarkStructureChestRemoved(ChestKey);
    }

    /// <summary>Host-authoritative placement validation shared by Player and network requests.</summary>
    internal static bool CanPlaceStorage(Main main, string chestKey, Vector3I origin)
    {
        if (main?.Terrain == null || !IsStorageItemKey(chestKey) || IsStructureChestKey(chestKey)) return false;
        if (StorageChestAt(main, origin) != null) return false;
        if (main.GetVoxelModel(origin) != 0) return false;
        if (IsDresserItem(chestKey)) return CanPlaceDresser(main, origin);
        return CanPlace(main, origin, true);
    }

    internal static PlacedChest? StorageChestAt(Main main, Vector3I cell)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("storage_chests"))
        {
            if (node is PlacedChest chest && !chest.IsQueuedForDeletion() &&
                chest.GetParent() == main && chest.VoxelPos == cell)
                return chest;
        }
        return null;
    }

    /// <summary>Cardinal quarter-turns around +Y for chest front direction: 0=+Z, 1=+X, 2=-Z, 3=-X.</summary>
    public int Facing { get; set; }

    public static int NormalizeFacing(int facing) => ((facing % 4) + 4) % 4;

    public static int CardinalFacingToward(Vector3 worldDir)
    {
        float ax = MathF.Abs(worldDir.X);
        float az = MathF.Abs(worldDir.Z);
        if (ax < 1e-4f && az < 1e-4f) return 0;
        if (az >= ax) return worldDir.Z >= 0f ? 0 : 2;
        return worldDir.X >= 0f ? 1 : 3;
    }

    internal static int DefaultStructureFacing(string chestKey, Vector3I voxelPos)
    {
        string style = ChestStyleKey(chestKey);
        if (style == "OceanEast") return 3; // Face West (-X) toward shore/spawn
        if (style == "OceanWest") return 1; // Face East (+X) toward shore/spawn
        if (style.StartsWith("Surface", StringComparison.Ordinal) && voxelPos.Z > 0) return 2;
        return 0;
    }

    public void SetFacing(int facing)
    {
        Facing = IsDresser || ChestKey == "DefendersForge" ? 0 : NormalizeFacing(facing);
        ApplyFacing();
    }

    private void ApplyFacing()
    {
        if (IsDresser || ChestKey == "DefendersForge") return;
        float yaw = NormalizeFacing(Facing) * (Mathf.Pi * 0.5f);
        if (_visual != null)
            _visual.Rotation = new Vector3(0f, yaw, 0f);
        else if (GetNodeOrNull<Node3D>("ChestModel") is { } legacyModel)
            legacyModel.Rotation = new Vector3(0f, yaw, 0f);
    }

    /// <summary>Spawn a storage chest node at its canonical world position (used by host placement and client mirrors).</summary>
    internal static PlacedChest? SpawnStorage(Main main, string chestKey, string chestName, Vector3I voxelPos,
        bool isNetworkProxy, int facing = 0)
    {
        if (main?.Terrain == null || !IsStorageChestKey(chestKey)) return null;
        bool dresser = IsDresserItem(chestKey);
        float offset = !dresser ? 1f : 0.5f;
        var chest = new PlacedChest
        {
            ChestKey = chestKey,
            ChestName = chestName ?? string.Empty,
            VoxelPos = voxelPos,
            Position = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(offset, 0f, offset)),
            IsNetworkProxy = isNetworkProxy,
            Facing = dresser ? 0 : NormalizeFacing(facing),
        };
        main.AddChild(chest);
        return chest;
    }

    public bool IsNetworkProxy { get; set; }
    public string NetworkKey =>
        $"{(string.IsNullOrEmpty(ChestKey) ? "Chest" : ChestKey)}:{VoxelPos.X},{VoxelPos.Y},{VoxelPos.Z}";

    internal string LastNetworkSlotSignature { get; set; } = string.Empty;
    private bool _suppressNetworkNotify;

    internal string ComputeSlotSignature()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < SlotCount; i++)
        {
            var slot = Slots[i];
            if (slot.IsEmpty || string.IsNullOrEmpty(slot.ItemId)) continue;
            sb.Append(i).Append(':').Append(slot.ItemId).Append(':')
                .Append(slot.Amount).Append(':').Append(slot.PrefixId).Append(';');
        }
        return sb.ToString();
    }

    internal void MarkNetworkSlotsSynced() => LastNetworkSlotSignature = ComputeSlotSignature();

    /// <summary>Called after any local slot mutation; host broadcasts, clients submit to the host.</summary>
    public void NotifyNetworkChanged()
    {
        if (_suppressNetworkNotify || !IsInsideTree()) return;
        var net = (GetParent() as Main)?.Network;
        if (net == null || !net.SessionActive) return;
        string signature = ComputeSlotSignature();
        if (signature == LastNetworkSlotSignature) return;
        LastNetworkSlotSignature = signature;
        net.NotifyChestContentsChanged(this);
    }

    internal void BeginNetworkBatch() => _suppressNetworkNotify = true;
    internal void EndNetworkBatch()
    {
        _suppressNetworkNotify = false;
        NotifyNetworkChanged();
    }


    public Vector3I VoxelPos { get; set; }
    public string ChestName { get; set; } = string.Empty;
    public string ChestKey { get; set; } = string.Empty;
    /// <summary>Vanilla player banks share item slots by container index (chest -2..-5).</summary>
    public static bool TryGetBankContainerForChestKey(string? itemOrChestKey, out int containerIndex)
    {
        containerIndex = itemOrChestKey switch
        {
            "PiggyBank" or "MoneyTrough" => PiggyBankContainerIndex,
            "Safe" => SafeContainerIndex,
            "DefendersForge" => DefendersForgeContainerIndex,
            "VoidVault" => VoidVaultContainerIndex,
            _ => 0,
        };
        return containerIndex != 0;
    }

    public static string BankKeyForContainer(int containerIndex) => containerIndex switch
    {
        PiggyBankContainerIndex => "PiggyBank",
        SafeContainerIndex => "Safe",
        DefendersForgeContainerIndex => "DefendersForge",
        VoidVaultContainerIndex => "VoidVault",
        _ => string.Empty,
    };

    public static string BankDisplayName(int containerIndex) => containerIndex switch
    {
        PiggyBankContainerIndex => TranslationServer.Translate("Items.ItemName.PiggyBank").ToString(),
        SafeContainerIndex => TranslationServer.Translate("Items.ItemName.Safe").ToString(),
        DefendersForgeContainerIndex => TranslationServer.Translate("Items.ItemName.DefendersForge").ToString(),
        VoidVaultContainerIndex => TranslationServer.Translate("Items.ItemName.VoidVault").ToString(),
        _ => TranslationServer.Translate("Main.Terraria3D.Chest.Default").ToString(),
    };

    /// <summary>
    /// Detached UI view that binds a vanilla ChestUI panel directly to one of the
    /// player's shared bank slot arrays without adding world furniture or network chests.
    /// </summary>
    public static PlacedChest CreatePlayerBankView(int containerIndex, ItemStack[] slots, Node3D? anchor)
    {
        var view = new PlacedChest
        {
            IsPlayerBankView = true,
            BankContainerIndex = containerIndex,
            BankAnchorNode = anchor,
            ChestKey = BankKeyForContainer(containerIndex),
        };
        view._slots = slots;
        return view;
    }

    public string DisplayName
    {
        get
        {
            if (IsPlayerBankView) return BankDisplayName(BankContainerIndex);
            if (ChestKey == "Golden")
                return TranslationServer.Translate("Items.ItemName.GoldenChest").ToString();
            if (IsTrappedChest || IsStorageChestKey(ChestKey))
                return TranslationServer.Translate($"Items.ItemName.{StorageModelId(ChestKey)}").ToString();
            if (ChestKey == "DefendersForge")
                return TranslationServer.Translate("Items.ItemName.DefendersForge").ToString();
            if (!string.IsNullOrEmpty(ChestKey))
            {
                string key = $"Main.Terraria3D.Chest.{ChestKey}";
                string translated = TranslationServer.Translate(key).ToString();
                if (translated != key) return translated;
            }
            if (!string.IsNullOrEmpty(ChestName)) return ChestName;
            return TranslationServer.Translate("Main.Terraria3D.Chest.Default").ToString();
        }
    }
    public ItemStack[] Slots => _slots;

    public PlacedChest()
    {
        for (int i = 0; i < SlotCount; i++)
            _slots[i] = ItemStack.Empty;
    }

    /// <summary>Vanilla IsBlockedFromTransferIntoChest: favored Money Trough cannot enter bank 1.</summary>
    public bool CanAcceptFromInventory(ItemStack stack)
    {
        if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) return false;
        if (IsPlayerBankView && BankContainerIndex == PiggyBankContainerIndex &&
            stack.ItemId == "MoneyTrough" && stack.IsFavorite)
            return false;
        return true;
    }

    public string ModelKey => ChestKey == "Golden" ? "chest_golden" :
        IsTrappedChest ? ChestKey : IsStorageChestKey(ChestKey) ? ChestKey : ChestKey switch
        {
            "Adventure" or "" => "chest_wood",
            "Skyware" => "chest_skyware",
            "Dungeon" => "chest_gold",
            "JungleTemple" => "chest_lihzahrd",
            "Shadow" => "chest_shadow",
            "Crimson" => "chest_crimson",
            "Jungle" => "chest_jungle",
            "Corruption" => "chest_corruption",
            "DefendersForge" => "defenders_forge",
            _ => "chest_wood",
        };

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_chest");
        if (GetParent() is Main chestMain)
            chestMain.SpatialIndex.RegisterChest(this);
        SetPhysicsProcess(false);
        if (IsTrappedChest)
        {
            AddToGroup("trapped_chests");
            var trappedClosed = PlacedHouseItem.MeshFor(ChestKey)!;
            _frames =
            [
                trappedClosed,
                trappedClosed.GetMeta("trapped_ajar").As<ArrayMesh>(),
                trappedClosed.GetMeta("trapped_open").As<ArrayMesh>(),
            ];
            _visual = new MeshInstance3D
            {
                Name = "ChestModel",
                Mesh = trappedClosed,
                Scale = Vector3.One * (Constants.BlockSize / 8f),
                Position = Vector3.Down * (Constants.BlockSize / 8f),
            };
            AddChild(_visual);
            ApplyFacing();
            SetProcess(false);
            return;
        }
        if (IsStorageChestKey(ChestKey))
        {
            AddToGroup("storage_chests");
            if (IsDresser)
            {
                // Retain the placed_furniture group and housing table recognition.
                AddChild(new PlacedHouseItem { FurnitureId = ChestKey, VoxelPos = VoxelPos });
                return;
            }
            var closed = PlacedHouseItem.MeshFor(StorageModelId(ChestKey))!;
            _frames = [closed, closed.GetMeta("chest_ajar").As<ArrayMesh>(), closed.GetMeta("chest_open").As<ArrayMesh>()];
            _visual = new MeshInstance3D
            {
                Name = "ChestModel",
                Mesh = closed,
                Scale = Vector3.One * (Constants.BlockSize / 8f),
                Position = Vector3.Down * (Constants.BlockSize / 8f),
            };
            AddChild(_visual);
            ApplyFacing();
            return;
        }

        if (ChestKey == "DefendersForge")
        {
            BuildDefendersForgeVisual();
            return;
        }

        var scene = LocalAssets.Scene($"res://src/furniture/{ModelKey}.glb");
        if (scene != null)
        {
            var model = scene.Instantiate<Node3D>();
            model.Name = "ChestModel";
            AddChild(model);
            ApplyFacing();
        }
        else
        {
            // Fallback keeps old saves/worlds usable if an imported model is missing.
            var quad = new MeshInstance3D
            {
                Name = "ChestFallbackSprite",
                Position = new Vector3(0f, 0.42f, 0f),
                Mesh = new QuadMesh { Size = new Vector2(0.84f, 0.84f) },
            };
            var tex = ChestKey == "Golden" ? ItemArt.Icon("GoldenChest") ?? ItemArt.Icon("Chest") : ItemArt.Icon("Chest");
            if (tex != null)
            {
                quad.MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = tex,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.5f,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                };
            }
            AddChild(quad);
        }
    }

    private void BuildDefendersForgeVisual()
    {
        // Vanilla tile 463 sheet: 54x72 first frame (3x4 tiles at 18 px/tile), six frames tall.
        const float pixel = 0.03125f;
        var raw = LocalAssets.RawImage("Tiles_463");
        if (raw == null) return;
        int frameH = Mathf.Min(72, raw.GetHeight());
        var frame = raw.GetRegion(new Rect2I(0, 0, raw.GetWidth(), frameH));
        var texture = ImageTexture.CreateFromImage(frame);
        float width = frame.GetWidth() * pixel;
        float height = frameH * pixel;
        AddChild(new MeshInstance3D
        {
            Name = "DefendersForgeQuad",
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            Position = new Vector3(0f, height * 0.48f, 0f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                EmissionEnabled = true,
                Emission = new Color(0.35f, 0.22f, 0.08f),
                EmissionEnergyMultiplier = 0.25f,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddChild(new OmniLight3D
        {
            Name = "DefendersForgeLight",
            Position = new Vector3(0f, 1.1f, 0f),
            LightColor = new Color(1f, 0.65f, 0.3f),
            LightEnergy = 1.2f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        });
    }

    public bool HasItemWithPrefix(string itemId, int prefixId)
    {
        foreach (var s in Slots)
            if (!s.IsEmpty && s.ItemId == itemId && s.PrefixId == prefixId) return true;
        return false;
    }

    public int FilledSlotCount()
    {
        int count = 0;
        foreach (var s in Slots)
            if (!s.IsEmpty) count++;
        return count;
    }

    public bool AllFilledSlotsMatch(string itemId, int amount, int prefixId)
    {
        bool any = false;
        foreach (var s in Slots)
        {
            if (s.IsEmpty) continue;
            any = true;
            if (s.ItemId != itemId || s.Amount != amount || s.PrefixId != prefixId) return false;
        }
        return any;
    }

    public int CountItem(string itemId)
    {
        int total = 0;
        foreach (var s in Slots)
            if (!s.IsEmpty && s.ItemId == itemId) total += s.Amount;
        return total;
    }

    public int AddItem(string itemId, int amount, int prefixId = 0)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0) return amount;
        int maxStack = ItemRegistry.Get(itemId).MaxStack;
        int remaining = amount;

        // First merge into existing stacks (same item and same modifier)
        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (!Slots[i].IsEmpty && Slots[i].ItemId == itemId && Slots[i].PrefixId == prefixId && Slots[i].Amount < maxStack)
            {
                int add = Math.Min(remaining, maxStack - Slots[i].Amount);
                Slots[i].Amount += add;
                remaining -= add;
            }
        }
        // Then fill empty slots
        for (int i = 0; i < SlotCount && remaining > 0; i++)
        {
            if (Slots[i].IsEmpty)
            {
                int add = Math.Min(remaining, maxStack);
                Slots[i] = new ItemStack(itemId, add, prefixId);
                remaining -= add;
            }
        }
        if (!_suppressNetworkNotify) NotifyNetworkChanged();
        return remaining;
    }

    /// <summary>Vanilla "Loot All" — move all chest items into player inventory.</summary>
    public void LootAll(Inventory playerInv)
    {
        bool previous = _suppressNetworkNotify;
        _suppressNetworkNotify = true;
        for (int i = 0; i < SlotCount; i++)
        {
            var s = Slots[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId)) continue;
            int leftover = playerInv.AddItem(s.ItemId, s.Amount, s.PrefixId);
            Slots[i] = leftover > 0 ? new ItemStack(s.ItemId, leftover, s.PrefixId) : ItemStack.Empty;
        }
        _suppressNetworkNotify = previous;
        if (!previous) NotifyNetworkChanged();
    }

    /// <summary>Vanilla "Deposit All" — move non-hotbar (slots 10..49) items into this chest.</summary>
    public void DepositAll(Inventory playerInv)
    {
        bool previous = _suppressNetworkNotify;
        _suppressNetworkNotify = true;
        if (IsPlayerBankView)
            MoveCoins(playerInv);
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
        {
            var s = playerInv.Main[i];
            if (s.IsEmpty || string.IsNullOrEmpty(s.ItemId) || s.IsFavorite) continue;
            int leftover = AddItem(s.ItemId, s.Amount, s.PrefixId);
            playerInv.Main[i] = leftover > 0 ? new ItemStack(s.ItemId, leftover, s.PrefixId) : ItemStack.Empty;
        }
        _suppressNetworkNotify = previous;
        if (!previous) NotifyNetworkChanged();
    }

    /// <summary>Vanilla "Quick Stack" — deposit matching items from player inventory into chest.</summary>
    public int QuickStack(Inventory playerInv)
    {
        bool previous = _suppressNetworkNotify;
        _suppressNetworkNotify = true;
        if (IsPlayerBankView)
            MoveCoins(playerInv);
        var existingIds = new HashSet<string>();
        foreach (var s in Slots)
            if (!s.IsEmpty && !string.IsNullOrEmpty(s.ItemId))
                existingIds.Add(s.ItemId);

        int movedStacks = 0;
        void TryQuickStack(ItemStack[] array, int index)
        {
            var s = array[index];
            if (s.IsEmpty || s.IsFavorite || string.IsNullOrEmpty(s.ItemId) || !existingIds.Contains(s.ItemId)) return;
            int before = s.Amount;
            int leftover = AddItem(s.ItemId, s.Amount, s.PrefixId);
            if (leftover < before)
            {
                movedStacks++;
                array[index] = leftover > 0 ? new ItemStack(s.ItemId, leftover, s.PrefixId) : ItemStack.Empty;
            }
        }
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
            TryQuickStack(playerInv.Main, i);
        _suppressNetworkNotify = previous;
        if (!previous) NotifyNetworkChanged();
        return movedStacks;
    }

    private static int CoinDenomIndex(string? itemId) => itemId switch
    {
        "CopperCoin" => 0,
        "SilverCoin" => 1,
        "GoldCoin" => 2,
        "PlatinumCoin" => 3,
        _ => -1,
    };

    private static string CoinItemId(int denomination) => denomination switch
    {
        0 => "CopperCoin",
        1 => "SilverCoin",
        2 => "GoldCoin",
        3 => "PlatinumCoin",
        _ => string.Empty,
    };

    private static readonly long[] CoinCopperValues = [1L, 100L, 10_000L, 1_000_000L];

    /// <summary>
    /// Vanilla ChestUI.MoveCoins: consolidates existing coin items in the target
    /// container plus matching player coins only when the container already holds at
    /// least one coin stack. Empty containers return 0 and leave the player's purse
    /// untouched (vanilla behavior). Coin slots are max-stack 100 per denomination.
    /// </summary>
    private long MoveCoins(Inventory playerInv)
    {
        var counts = new long[4];
        var coinSlotDenom = new int[SlotCount];
        Array.Fill(coinSlotDenom, -1);
        bool hadContainerCoins = false;
        for (int i = 0; i < SlotCount; i++)
        {
            int denom = CoinDenomIndex(Slots[i].ItemId);
            if (denom < 0 || Slots[i].IsEmpty) continue;
            counts[denom] += Slots[i].Amount;
            Slots[i] = ItemStack.Empty;
            coinSlotDenom[i] = denom;
            hadContainerCoins = true;
        }
        if (!hadContainerCoins) return 0;

        long movedFromPlayer = 0;
        for (int c = 0; c < playerInv.Coins.Length; c++)
        {
            var coin = playerInv.Coins[c];
            int denom = CoinDenomIndex(coin.ItemId);
            if (denom < 0 || coin.IsEmpty || coin.IsFavorite) continue;
            counts[denom] += coin.Amount;
            movedFromPlayer += CoinCopperValues[denom] * coin.Amount;
            coin.Clear();
        }

        for (int d = 0; d < 3; d++)
        {
            while (counts[d] >= 100)
            {
                counts[d] -= 100;
                counts[d + 1]++;
            }
        }

        // First pass: reuse a slot that held coins for its original denomination.
        for (int i = 0; i < SlotCount; i++)
        {
            int d = coinSlotDenom[i];
            if (d < 0 || counts[d] <= 0) continue;
            int put = (int)Math.Min(100L, counts[d]);
            Slots[i] = new ItemStack(CoinItemId(d), put);
            counts[d] -= put;
        }
        // Second pass: fill any remaining empty slots with highest denominations first.
        for (int i = 0; i < SlotCount; i++)
        {
            if (!Slots[i].IsEmpty) continue;
            for (int d = 3; d >= 0; d--)
            {
                if (counts[d] <= 0) continue;
                int put = (int)Math.Min(100L, counts[d]);
                Slots[i] = new ItemStack(CoinItemId(d), put);
                counts[d] -= put;
                break;
            }
        }

        // Anything that did not fit returns to the player's coin purse as normalized coins.
        long leftoverValue = 0;
        for (int d = 0; d < counts.Length; d++) leftoverValue += counts[d] * CoinCopperValues[d];
        if (leftoverValue > 0)
            playerInv.SetTotalCopperValue(playerInv.GetTotalCopperValue() + leftoverValue);
        return movedFromPlayer;
    }
}

/// <summary>
/// Placeable 3D Terraria housing furniture (WoodenTable, WoodenChair, WoodenDoor, WoodPlatform)
/// used for building homes and validating Town NPC housing suitability.
/// </summary>
public partial class PlacedHouseItem : Node3D
{
    public string FurnitureId { get; set; } = "WoodenTable";
    public Vector3I VoxelPos { get; set; }
    public bool IsOpen { get; private set; }
    /// <summary>Vanilla Sign text for editable sign furniture (Sign/TatteredWoodSign/etc.).</summary>
    public string SignText { get; set; } = string.Empty;
    /// <summary>WorldGen shadow orb / crimson heart furniture that broadcasts LegacyMisc.10/11.</summary>
    public bool IsWorldShadowOrb { get; set; }
    public string WorldOrbKey { get; set; } = string.Empty;
    public bool WorldOrbCrimson { get; set; }
    public static bool IsSignFurniture(string? id) =>
        id is "Sign" or "TatteredWoodSign" or "ArrowSign" or "PaintedArrowSign" or "NecromanticSign";
    private Node3D? _doorPivot;
    private Enemy? _trainingDummy;

    private const string ModelDirectory = "res://src/furniture/placed/";
    private const string ItemModelDirectory = "res://src/items/models/";
    /// <summary>Vanilla tile 50 frameX=90 (Books, style 5) Water Bolt book drops WaterBolt.</summary>
    internal const string WaterBoltBookFurnitureId = "WaterBoltBook";
    /// <summary>Vanilla tile 187 style 17 breakable Enchanted Sword Shrine sword pedestal.</summary>
    internal const string SwordShrinePedestalFurnitureId = "SwordShrinePedestal";
    private static readonly Dictionary<string, string> ItemModelAliases = new(StringComparer.Ordinal)
    {
        ["Book"] = "Book",
        [WaterBoltBookFurnitureId] = "WaterBolt",
    };
    private static readonly HashSet<string> Models = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ArrayMesh> MeshCache = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, int> EquippedCues = new(StringComparer.Ordinal);

    internal static bool IsBookFurniture(string? id) => id is "Book" or WaterBoltBookFurnitureId;

    internal static bool IsMusicBox(string? id) =>
        id != null && id.StartsWith("MusicBox", StringComparison.Ordinal) && HasModel(id);

    internal static int AccessoryCue(string id)
    {
        if (!IsMusicBox(id)) return -1;
        if (!EquippedCues.TryGetValue(id, out int cue))
        {
            cue = MeshFor(id)!.GetMeta("music_cue").AsInt32();
            EquippedCues.Add(id, cue);
        }
        return cue;
    }

    internal static void RegisterModels(content.TerrariaMod mod)
    {
        Models.Clear();
        MeshCache.Clear();
        EquippedCues.Clear();
        foreach (string file in ResourceLoader.ListDirectory(ModelDirectory))
        {
            if (!file.EndsWith(".res", StringComparison.Ordinal)) continue;
            string id = file[..^4];
            // Preserve existing voxel-block and wiring-device definitions: their .res
            // assets remain in the offline model catalog, but generic placed-furniture
            // placement must not hijack those gameplay routes.
            bool existingDefinition = Blocks.BlockIdFromItem(id) != null ||
                world.WiringSystem.IsWiringDeviceItem(id) || id == "Wire";
            if (!existingDefinition) Models.Add(id);
            // Doors and storage items have explicit definitions, some registered later in TerrariaMod.Load.
            if (IsPanel(id) || (PlacedChest.IsDresserItem(id)
                ? MeshFor(id)!.HasMeta("explicit_item")
                : PlacedChest.IsStorage(id))) continue;
            // Pots are breakable world tiles (TileID.Pots), never inventory items.
            if (Array.IndexOf(PlacedHouseItem.PotModelIds, id) >= 0) continue;
            if (!mod.Registry.ItemsMutable.ContainsKey(id))
                mod.AddItem(id, IsMusicBox(id)
                    ? new ItemType(id, ItemCategory.Accessory, 1)
                    : new ItemType(id, ItemCategory.Block, 9999)); // Item.CommonMaxStack
        }
        // Vanilla tile 50 Books (style 5 WaterBolt) shares the authored item meshes; keep
        // them out of the .res directory scan so test_placed_models' file-based census and
        // item registration stay stable. Book already exists as an inventory item; the
        // WaterBoltBook variant is world-only and drops WaterBolt when broken.
        foreach (string id in ItemModelAliases.Keys)
            Models.Add(id);
        Models.Add(SwordShrinePedestalFurnitureId);
    }

    public static bool HasModel(string id) => Models.Contains(id);

    public static int CachedMeshCount => MeshCache.Count;

    internal static ArrayMesh? MeshFor(string id)
    {
        if (!HasModel(id)) return null;
        if (MeshCache.TryGetValue(id, out var cached)) return cached;
        string path = ItemModelAliases.TryGetValue(id, out string? alias)
            ? $"{ItemModelDirectory}{alias}.res"
            : $"{ModelDirectory}{id}.res";
        // Procedural multi-part models (e.g. SwordShrinePedestal) have no .res asset;
        // avoid logging a missing-resource error when probing their item metadata.
        if (!ResourceLoader.Exists(path)) return null;
        var mesh = GD.Load<ArrayMesh>(path);
        if (mesh != null) MeshCache[id] = mesh;
        return mesh;
    }

    public string ModelKey => HasModel(FurnitureId) ? FurnitureId : FurnitureId switch
    {
        "WoodenDoor" => "furniture_woodendoor",
        "WoodenChair" => "furniture_woodenchair",
        "WoodPlatform" => "furniture_woodplatform",
        _ => "furniture_woodentable",
    };

    public bool IsGoldenFurniture => FurnitureId.StartsWith("Golden", StringComparison.Ordinal);
    public static bool IsDoorFurniture(string id) => id is "WoodenDoor" or "GoldenDoor" || IsPanel(id);
    private static bool IsWorkbench(string id) => id.EndsWith("Workbench", StringComparison.OrdinalIgnoreCase);
    private static bool IsSideSeat(string id) => id == "BarStool" || id.EndsWith("Chair", StringComparison.Ordinal) ||
        id.StartsWith("Toilet", StringComparison.Ordinal) || id.EndsWith("Toilet", StringComparison.Ordinal);
    private static bool IsBench(string id) => id.EndsWith("Sofa", StringComparison.Ordinal) ||
        id is "Bench" or "PalmWoodBench" or "MushroomBench" or "CrystalSofaHowDoesThatEvenWork" or "ChippysCouch";
    public static bool IsTableSurfaceFurniture(string id) => id is "WoodenTable" or "GoldenTable" or "GoldenWorkbench" ||
        (HasModel(id) && (IsWorkbench(id) || id == "Bar" || id.EndsWith("Table", StringComparison.Ordinal) || id.EndsWith("Bookcase", StringComparison.OrdinalIgnoreCase) ||
            id.EndsWith("Piano", StringComparison.Ordinal) || id.EndsWith("Dresser", StringComparison.Ordinal) ||
            id.EndsWith("Bathtub", StringComparison.Ordinal)));
    public static bool IsChairFurniture(string id) => id is "WoodenChair" or "GoldenChair" ||
        (HasModel(id) && (IsSideSeat(id) || id.EndsWith("Bed", StringComparison.Ordinal) ||
            IsBench(id)));

    // RoomNeeds.CountsAsTorch tests the tile type, independent of the switch frame.
    public static bool IsLightSourceFurniture(string id) =>
        id is "GoldenChandelier" or "GoldenLantern" ||
        (HasModel(id) && (id.EndsWith("Lamp", StringComparison.Ordinal) ||
            id.EndsWith("Chandelier", StringComparison.Ordinal) || id.EndsWith("Lantern", StringComparison.Ordinal) ||
            id.EndsWith("Candelabra", StringComparison.Ordinal) || id.EndsWith("Candle", StringComparison.Ordinal) ||
            id.EndsWith("Campfire", StringComparison.Ordinal) ||
            id is "OilRagSconse" or "StarinaBottle" or "Jackelier" or "TikiTorch" or "MartianLamppost"));

    private MeshInstance3D? _fixture;
    private MeshInstance3D? _interactionVisual;
    private OmniLight3D? _glow;
    private OmniLight3D? _echoMonolithGlow;
    private ShaderMaterial? _echoMonolithGlowMaterial;
    private ArrayMesh? _echoMonolithOffMesh;
    private ArrayMesh? _onMesh;
    private Vector2I _tiles = Vector2I.One;
    public bool EchoMonolithActive { get; set; }
    public bool MonolithActive { get; private set; }
    public bool IsMonolith => IsMonolithFurnitureId(FurnitureId);

    /// <summary>Vanilla tiles 410/480/509/658/720/721/725/733/455: switchable monoliths
    /// other than EchoMonolith (which has its own active frames/glow state).</summary>
    public static bool IsMonolithFurnitureId(string id) => id is
        "VortexMonolith" or "NebulaMonolith" or "StardustMonolith" or "SolarMonolith" or
        "VoidMonolith" or "BloodMoonMonolith" or "ShimmerMonolith" or "CRTMonolith" or
        "RetroMonolith" or "NoirMonolith" or "RadioThingMonolith" or "PartyMonolith";

    /// <summary>WorldGen.SwitchMonolith active state. LightOff mirrors inactive so the
    /// existing fixture persistence/network payload stores monolith state without a
    /// save-format change (active = LightOff false).</summary>
    public void SetMonolithActive(bool active)
    {
        if (!IsMonolith) return;
        MonolithActive = active;
        LightOff = !active;
        SetMeta("monolith_active", active);
    }

    public int EchoMonolithFrameIndex { get; private set; } = -1;
    public bool EchoMonolithGlowVisibleForTest =>
        EchoMonolithActive && _fixture != null && GodotObject.IsInstanceValid(_fixture) &&
        _echoMonolithGlowMaterial != null && _fixture.MaterialOverride == _echoMonolithGlowMaterial;
    public ShaderMaterial? EchoMonolithSurfaceGlowMaterialForTest => _echoMonolithGlowMaterial;
    public string EchoMonolithBodyMeshNameForTest =>
        (_fixture?.Mesh as ArrayMesh)?.ResourceName ?? string.Empty;
    private static readonly ArrayMesh?[] EchoMonolithActiveFrames = new ArrayMesh?[8];
    private static bool _echoMonolithFramesLoaded;
    private bool Hanging => FurnitureId.EndsWith("Chandelier", StringComparison.Ordinal) ||
        FurnitureId.EndsWith("Lantern", StringComparison.Ordinal) ||
        FurnitureId is "DiablostLamp" or "OilRagSconse" or "StarinaBottle" or "Jackelier";
    private ArrayMesh? _closedBox;
    public int MusicCue { get; private set; } = -1;
    public bool MusicPlaying { get; private set; }

    public void SetMusicPlaying(bool playing)
    {
        if (_closedBox == null || _fixture == null || MusicPlaying == playing) return;
        MusicPlaying = playing;
        _fixture.Mesh = playing ? _closedBox.GetMeta("playing_mesh").As<ArrayMesh>() : _closedBox;
        if (playing) AddToGroup("playing_music_boxes");
        else RemoveFromGroup("playing_music_boxes");
    }

    public void ToggleFixture()
    {
        if (FurnitureId == "EchoMonolith")
        {
            bool target = !EchoMonolithActive;
            SetEchoMonolithActive(target);
            var net = (GetParent() as Main)?.Network;
            if (net is { SessionActive: true })
            {
                if (net.IsHosting) net.NotifyHostEchoMonolithChanged(this);
                else if (net.IsClient) net.RequestEchoMonolithState(this, target);
            }
            return;
        }
        bool nextMusic = MusicCue >= 0 ? !MusicPlaying : MusicPlaying;
        bool nextLightOff = MusicCue >= 0 ? LightOff : !LightOff;
        var network = (GetParent() as Main)?.Network;
        if (network is { SessionActive: true })
        {
            if (network.IsHosting)
            {
                ApplyFixtureState(nextLightOff, nextMusic);
                network.NotifyHostFixtureStateChanged(this);
            }
            else if (network.IsClient)
            {
                network.RequestFixtureState(this, nextLightOff, nextMusic);
            }
            return;
        }
        ApplyFixtureState(nextLightOff, nextMusic);
    }

    /// <summary>Apply authoritative light/music-box state without triggering network callbacks.</summary>
    public void ApplyFixtureState(bool lightOff, bool musicPlaying)
    {
        if (FurnitureId == "EchoMonolith") return;
        if (IsMonolith)
        {
            SetMonolithActive(!lightOff);
            return;
        }
        if (MusicCue >= 0)
        {
            SetMusicPlaying(musicPlaying);
            return;
        }
        if (_glow == null && _onMesh == null)
        {
            LightOff = lightOff;
            return;
        }
        SetLight(!lightOff);
    }

    /// <summary>Host/client mirror factory for switchable furniture (lights, music boxes, fountains).</summary>
    internal static PlacedHouseItem? SpawnSwitchableFixture(Main main, string furnitureId, Vector3I voxelPos,
        bool isNetworkProxy)
    {
        if (main?.Terrain == null || string.IsNullOrEmpty(furnitureId) || !HasModel(furnitureId)) return null;
        var mesh = MeshFor(furnitureId);
        bool switchable = IsMusicBox(furnitureId) || IsLightSourceFurniture(furnitureId) ||
            mesh?.HasMeta("off_mesh") == true;
        if (!switchable) return null;
        Vector3 worldPos = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
        var cells = FloorSize(furnitureId);
        if (cells.X % 2 == 0)
            worldPos.X += Constants.BlockSize / 2f;
        var fixture = new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = voxelPos,
            Position = worldPos,
            IsNetworkProxy = isNetworkProxy,
        };
        main.AddChild(fixture);
        return fixture;
    }

    /// <summary>Generic placed furniture covered by host-authoritative multiplayer sync.
    /// Doors, storage/trapped chests, fishing crates and the Echo Monolith keep their
    /// dedicated sync protocols so their existing state machines stay unchanged.</summary>
    internal static bool IsSyncedFurniture(string id) =>
        HasModel(id) && !IsPanel(id) && !IsFishingCrate(id) && id != "EchoMonolith" &&
        !PlacedChest.IsStorage(id) && !PlacedChest.IsTrappedChestItem(id);

    internal static PlacedHouseItem? SyncedFurnitureAt(Main main, Vector3I voxelPos)
    {
        if (main?.GetTree() == null) return null;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem item && GodotObject.IsInstanceValid(item) &&
                !item.IsQueuedForDeletion() && item.GetParent() == main &&
                IsSyncedFurniture(item.FurnitureId) && item.VoxelPos == voxelPos)
                return item;
        return null;
    }

    internal static Vector3 SyncedFurnitureWorldPosition(Main main, string furnitureId, Vector3I voxelPos)
    {
        Vector3 worldPos = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
        var cells = FloorSize(furnitureId);
        if (cells != Vector2I.Zero && cells.X % 2 == 0)
            worldPos.X += Constants.BlockSize / 2f;
        if (MeshFor(furnitureId)?.HasMeta("hanging_banner") == true)
            worldPos = Attachment(main, voxelPos, main.GetVoxelModel(voxelPos + Vector3I.Up));
        return worldPos;
    }

    internal static bool CanSpawnSyncedFurniture(Main main, string furnitureId, Vector3I voxelPos)
    {
        if (main?.Terrain == null || string.IsNullOrEmpty(furnitureId) || furnitureId.Length > 128 ||
            !IsSyncedFurniture(furnitureId)) return false;
        if (SyncedFurnitureAt(main, voxelPos) != null) return false;
        if (main.GetVoxelModel(voxelPos) != 0) return false;
        if (DoorAt(main, voxelPos) != null || FloorAt(main, voxelPos) != null ||
            SmallDecorAt(main, voxelPos) != null || BannerAt(main, voxelPos) != null ||
            PlacedChest.At(main, voxelPos) != null || CrateAt(main, voxelPos) != null ||
            main.Walls?.MountedAt(voxelPos) != null) return false;
        var cells = FloorSize(furnitureId);
        if (cells != Vector2I.Zero && !FloorFits(main, voxelPos, cells)) return false;
        if (MeshFor(furnitureId)?.HasMeta("hanging_banner") == true && !CanHang(main, voxelPos))
            return false;
        return true;
    }

    internal static PlacedHouseItem? SpawnSyncedFurniture(Main main, string furnitureId, Vector3I voxelPos,
        bool isNetworkProxy)
    {
        if (main?.Terrain == null || string.IsNullOrEmpty(furnitureId) ||
            !IsSyncedFurniture(furnitureId)) return null;
        var furn = new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = voxelPos,
            Position = SyncedFurnitureWorldPosition(main, furnitureId, voxelPos),
            IsNetworkProxy = isNetworkProxy,
        };
        main.AddChild(furn);
        return furn;
    }

    /// <summary>Vanilla WorldGen.SwitchMonolith for tile 657: active frame enables echo sight.</summary>
    public void SetEchoMonolithActive(bool active)
    {
        if (FurnitureId != "EchoMonolith") return;
        EchoMonolithActive = active;
        ApplyEchoMonolithState();
        EchoVisibility.Refresh(GetParent() as Main);
    }

    public bool LightOff { get; private set; }

    public void SetLight(bool on)
    {
        if (IsMonolith)
        {
            SetMonolithActive(on);
            return;
        }
        if (_glow == null && _onMesh == null) return;
        LightOff = !on;
        if (_glow != null) _glow.Visible = on;
        if (_fixture != null && _onMesh != null)
            _fixture.Mesh = on ? _onMesh : _onMesh.GetMeta("off_mesh").As<ArrayMesh>();
    }

    public void ToggleLight() => SetLight(LightOff);

    // The placement cell is the bottom center, or the ceiling cell for suspended lights.
    internal bool TouchesWire(HashSet<Vector3I> cells)
    {
        for (int x = 0; x < _tiles.X; x++)
            for (int y = 0; y < _tiles.Y; y++)
            {
                var offset = GlobalBasis.X * (x - (_tiles.X - 1) / 2);
                var cell = VoxelPos + (Vector3I)offset.Round() + Vector3I.Up * (Hanging ? -y : y);
                if (cells.Contains(cell)) return true;
            }
        return false;
    }

    public override void _ExitTree()
    {
        if (GetParent() is Main furnMain)
            furnMain.SpatialIndex.UnregisterFurniture(this);
        base._ExitTree();
    }

    internal MeshInstance3D? Fixture => _fixture;
    public MeshInstance3D? InteractionVisual => _fixture ?? _interactionVisual;

    public override void _Process(double delta)
    {
        if (FurnitureId == "EchoMonolith")
        {
            if (EchoMonolithActive) UpdateEchoMonolithAnimation();
            return;
        }
        if (IsBanner)
        {
            UpdateBanner((Main)GetParent());
            return;
        }
        if (_glow == null || LightOff) return;
        // Main.demonTorch oscillates by 0.01 per vanilla tick.
        float phase = Mathf.Abs(1f - Mathf.PosMod((float)(Time.GetTicksMsec() % 10000) * 0.0006f, 2f));
        _glow.LightColor = new Color(1f - phase * 0.5f, 0.3f, 0.5f + phase * 0.5f);
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_furniture");
        if (GetParent() is Main furnMain)
            furnMain.SpatialIndex.RegisterFurniture(this);
        if (IsWorkbench(FurnitureId)) AddToGroup("placed_workbench");
        SetProcess(FurnitureId is "ObsidianChandelier" or "ObsidianLantern" or "ObsidianLamp" or "ObsidianCandle" or "ObsidianCandelabra" or "DemonCampfire" or "EchoMonolith");
        SetPhysicsProcess(false);

        bool wooden = FurnitureId is "WoodenTable" or "WoodenChair" or "WoodenDoor" or "WoodPlatform";
        var scene = wooden ? LocalAssets.Scene($"res://src/furniture/{ModelKey}.glb") : null;
        if (FurnitureId == SwordShrinePedestalFurnitureId)
        {
            BuildSwordShrinePedestalVisual();
            return;
        }
        if (MeshFor(FurnitureId) is { } mesh)
        {
            // Eight logical pixels per tile. Chairs and toilets are authored in left profile.
            // Item-model book meshes are held-item scale; shrink to a 16px vanilla tile.
            float modelScale = Constants.BlockSize / 8f;
            if (IsBookFurniture(FurnitureId)) modelScale *= 0.45f;
            var visual = new MeshInstance3D
            {
                Name = "FurnitureModel",
                Mesh = mesh,
                Scale = Vector3.One * modelScale,
                Rotation = IsSideSeat(FurnitureId)
                    ? Vector3.Up * (Mathf.Pi / 2f) : Vector3.Zero,
            };
            if (IsPanel(FurnitureId))
            {
                SetupDoor(visual);
                return; // Swing around a fixed hinge, never face the player on reload.
            }
            AddChild(visual);
            _interactionVisual = visual;
            if (FurnitureId == "TargetDummy") visual.Visible = false;
            if (PlacedChest.IsDresserItem(FurnitureId)) return;
            var cells = FloorSize(FurnitureId);
            if (cells != Vector2I.Zero)
            {
                SetupFloorModel(cells);
                // Snap every multi-cell floor model to its canonical grid slot. This
                // also repairs old saves/worldgen statues that were stored at a cell center.
                if (GetParent() is Main floorMain && floorMain.Terrain != null)
                {
                    Vector3 aligned = floorMain.Terrain.ToGlobal((Vector3)VoxelPos + new Vector3(0.5f, 0f, 0.5f));
                    if (cells.X % 2 == 0) aligned.X += Constants.BlockSize / 2f;
                    Position = aligned;
                }
                if (IsDisplayFurniture || IsMultiSlotDisplayFurniture)
                    RefreshDisplayVisual();
                if (FurnitureId == "TargetDummy")
                {
                    SpawnTrainingDummy();
                    return;
                }
                if (FurnitureId == "EchoMonolith")
                {
                    SetupEchoMonolith(visual, mesh);
                    return;
                }
                if (IsMonolithFurnitureId(FurnitureId))
                {
                    _fixture = visual;
                    _tiles = cells != Vector2I.Zero ? cells : new Vector2I(2, 3);
                    AddToGroup("switchable_furniture");
                    SetMonolithActive(false);
                    return;
                }
                // Statues are 2x3 floor models but still participate in the wiring
                // matrix (wired_statues group + 2x3 TouchesWire footprint).
                if (world.StatueMechanisms.IsWired(FurnitureId))
                {
                    _tiles = new Vector2I(2, 3);
                    AddToGroup("wired_statues");
                }
                if (!mesh.HasMeta("off_mesh")) return;
            }
            if (mesh.HasMeta("hanging_banner")) HangBanner(visual);
            if (mesh.HasMeta("ceiling_hang"))
                visual.Position = Vector3.Up * (Constants.BlockSize - mesh.GetAabb().End.Y * visual.Scale.Y);
            if (mesh.HasMeta("fishing_crate")) SetupCrate(visual);
            if (world.StatueMechanisms.IsWired(FurnitureId))
            {
                _tiles = new Vector2I(2, 3);
                AddToGroup("wired_statues");
            }
            if (mesh.HasMeta("music_cue"))
            {
                _closedBox = mesh;
                _fixture = visual;
                _tiles = new Vector2I(2, 2);
                MusicCue = mesh.GetMeta("music_cue").AsInt32();
                AddToGroup("switchable_furniture");
            }
            if (mesh.HasMeta("off_mesh"))
            {
                _fixture = visual;
                _onMesh = mesh;
                _tiles = mesh.GetMeta("tile_size").AsVector2I();
                if (mesh.HasMeta("water_fountain"))
                    AddToGroup("switchable_furniture");
                if (Hanging)
                    visual.Position = Vector3.Up * (Constants.BlockSize - mesh.GetAabb().End.Y * visual.Scale.Y);
            }
        }
        else if (scene != null)
        {
            var model = scene.Instantiate<Node3D>();
            model.Name = "FurnitureModel";
            if (FurnitureId == "WoodenDoor")
            {
                _doorPivot = new Node3D { Name = "DoorHinge", Position = new Vector3(-0.34f, 0f, 0f) };
                AddChild(_doorPivot);
                model.Position = new Vector3(0.34f, 0f, 0f);
                _doorPivot.AddChild(model);
            }
            else
            {
                AddChild(model);
            }
        }
        else
        {
            BuildFallbackSprite(IsGoldenFurniture);
        }
        if (IsLightSourceFurniture(FurnitureId))
        {
            AddToGroup("placed_lights");
            AddToGroup("switchable_furniture");
            _glow = new OmniLight3D
            {
                Name = IsGoldenFurniture ? "GoldenFurnitureGlow" : "FurnitureGlow",
                Position = _onMesh != null && _fixture != null
                    ? _fixture.Position + _onMesh.GetMeta("light_anchor").AsVector3() * _fixture.Scale
                    : new Vector3(0f, 0.72f, 0f),
                LightColor = _onMesh?.GetMeta("light_color").AsColor() ?? new Color(1f, 0.78f, 0.38f),
                LightEnergy = 1.1f,
                OmniRange = 4.0f,
                ShadowEnabled = false,
            };
            AddChild(_glow);
        }
    }

    /// <summary>
    /// Vanilla tile 378 / TETrainingDummy: the placed 2x3 tile anchors an NPC 488
    /// Training Dummy entity (immortal, 1000 HP, recoil/DPS target). The static furniture
    /// mesh remains as the hidden first child so existing footprint/mining/drop and
    /// model-registry tests continue to address the tile.
    /// </summary>
    private void SpawnTrainingDummy()
    {
        if (_trainingDummy != null && GodotObject.IsInstanceValid(_trainingDummy)) return;
        if (GetParent() is not Main main) return;
        var scene = LocalAssets.Scene("res://src/entities/enemies/goblin.tscn");
        if (scene?.Instantiate<Enemy>() is not { } dummy) return;
        dummy.Name = "TrainingDummyEnemy";
        dummy.TypeId = "TargetDummy";
        dummy.SkipRegistryDefaults = false;
        dummy.Position = new Vector3(0f, 0.95f, 0f);
        dummy.Player = main.Player;
        AddChild(dummy);
        _trainingDummy = dummy;
    }

    private void SetupEchoMonolith(MeshInstance3D visual, ArrayMesh mesh)
    {
        // Vanilla tile 657 is a 2x3 wired monolith toggled by WorldGen.SwitchMonolith.
        _fixture = visual;
        _echoMonolithOffMesh = mesh;
        _tiles = mesh.HasMeta("tile_size") ? mesh.GetMeta("tile_size").AsVector2I() : new Vector2I(2, 3);
        AddToGroup("switchable_furniture");
        _echoMonolithGlow = new OmniLight3D
        {
            Name = "EchoMonolithGlow",
            Position = Vector3.Up * 1.05f,
            LightColor = new Color(0.72f, 0.86f, 1f),
            LightEnergy = 1.6f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_echoMonolithGlow);
        _echoMonolithGlowMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://src/furniture/echo_monolith/echo_monolith_glow.gdshader"),
        };
        _echoMonolithGlowMaterial.SetShaderParameter("glow_tex", LocalAssets.Image("EchoMonolithGlow"));
        _echoMonolithGlowMaterial.SetShaderParameter("frame_index", 0.0f);
        ApplyEchoMonolithState();
    }

    private static ArrayMesh?[] EchoMonolithFrames()
    {
        if (_echoMonolithFramesLoaded) return EchoMonolithActiveFrames;
        _echoMonolithFramesLoaded = true;
        for (int i = 0; i < 8; i++)
            EchoMonolithActiveFrames[i] = ResourceLoader.Load<ArrayMesh>(
                $"res://src/furniture/echo_monolith/EchoMonolithActive{i + 1}.res");
        return EchoMonolithActiveFrames;
    }

    private void SetEchoMonolithFrame(int frame)
    {
        frame = Math.Clamp(frame, 0, 7);
        var frames = EchoMonolithFrames();
        if (_fixture != null && frames[frame] != null)
            _fixture.Mesh = frames[frame];
        if (_fixture != null && EchoMonolithActive && _echoMonolithGlowMaterial != null)
            _fixture.MaterialOverride = _echoMonolithGlowMaterial;
        EchoMonolithFrameIndex = frame;
        if (_echoMonolithGlowMaterial != null)
            _echoMonolithGlowMaterial.SetShaderParameter("frame_index", (float)frame);
    }

    private void UpdateEchoMonolithAnimation()
    {
        // Terraria Main.AnimateTiles: tileFrame[657] advances every 8 ticks (60 ticks/s).
        int frame = (int)(Time.GetTicksMsec() / (8000.0 / 60.0)) & 7;
        SetEchoMonolithFrame(frame);
    }

    private void ApplyEchoMonolithState()
    {
        if (_echoMonolithGlow != null && GodotObject.IsInstanceValid(_echoMonolithGlow))
            _echoMonolithGlow.Visible = EchoMonolithActive;
        if (EchoMonolithActive)
        {
            if (_fixture != null)
                _fixture.MaterialOverride = _echoMonolithGlowMaterial;
            UpdateEchoMonolithAnimation();
        }
        else
        {
            EchoMonolithFrameIndex = -1;
            if (_fixture != null)
            {
                _fixture.MaterialOverride = null;
                if (_echoMonolithOffMesh != null)
                    _fixture.Mesh = _echoMonolithOffMesh;
            }
        }
    }

    internal static Vector3 EchoMonolithWorldPosition(Main main, Vector3I voxelPos)
    {
        Vector3 worldPos = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
        if (FloorSize("EchoMonolith").X % 2 == 0)
            worldPos.X += Constants.BlockSize / 2f;
        return worldPos;
    }

    /// <summary>Host placement and client mirror factory using the canonical 2x3 Echo Monolith anchor.</summary>
    internal static PlacedHouseItem? SpawnEchoMonolith(Main main, Vector3I voxelPos, bool active, bool isNetworkProxy)
    {
        if (main?.Terrain == null) return null;
        var monolith = new PlacedHouseItem
        {
            FurnitureId = "EchoMonolith",
            VoxelPos = voxelPos,
            Position = EchoMonolithWorldPosition(main, voxelPos),
            IsNetworkProxy = isNetworkProxy,
        };
        main.AddChild(monolith);
        monolith.SetEchoMonolithActive(active);
        return monolith;
    }

    /// <summary>
    /// Vanilla Enchanted Sword Shrine tile 187 style 17: a damaged sword stuck in a stone
    /// pedestal. Built from the authored EnchantedSword item mesh plus a small layered
    /// stone base so it reads at the same 8px-per-tile furniture scale as other props.
    /// </summary>
    private void BuildSwordShrinePedestalVisual()
    {
        var stone = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.43f, 0.44f, 0.47f),
            Roughness = 0.9f,
        };
        var darkStone = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.26f, 0.29f),
            Roughness = 0.94f,
        };
        AddChild(new MeshInstance3D
        {
            Name = "PedestalFoot",
            Mesh = new BoxMesh { Size = new Vector3(0.46f, 0.10f, 0.38f) },
            Position = new Vector3(0f, 0.05f, 0f),
            MaterialOverride = darkStone,
        });
        AddChild(new MeshInstance3D
        {
            Name = "PedestalStone",
            Mesh = new BoxMesh { Size = new Vector3(0.34f, 0.18f, 0.28f) },
            Position = new Vector3(0f, 0.19f, 0f),
            MaterialOverride = stone,
        });
        AddChild(new MeshInstance3D
        {
            Name = "PedestalChipLeft",
            Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.08f, 0.10f) },
            Position = new Vector3(-0.17f, 0.04f, 0.10f),
            MaterialOverride = stone,
        });
        AddChild(new MeshInstance3D
        {
            Name = "PedestalChipRight",
            Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.06f, 0.08f) },
            Position = new Vector3(0.18f, 0.03f, -0.09f),
            MaterialOverride = stone,
        });
        var swordMesh = GD.Load<ArrayMesh>($"{ItemModelDirectory}EnchantedSword.res");
        if (swordMesh == null) return;
        AddChild(new MeshInstance3D
        {
            Name = "PedestalSword",
            Mesh = swordMesh,
            Position = new Vector3(0f, 0.19f, 0f),
            Rotation = new Vector3(0f, Mathf.DegToRad(-30f), Mathf.DegToRad(72f)),
            Scale = Vector3.One * 0.030f,
        });
    }

    /// <summary>
    /// Item-icon billboard fallback used by the 18 golden furniture drops (and as a safety
    /// fallback for wooden pieces). Golden items use the authentic Item_* pixel icon.
    /// </summary>
    private void BuildFallbackSprite(bool golden)
    {
        (float w, float h) = FurnitureId switch
        {
            "WoodenDoor" or "GoldenDoor" => (0.72f, 1.48f),
            "WoodenChair" or "GoldenChair" or "GoldenToilet" => (0.58f, 0.85f),
            "WoodPlatform" or "GoldenPlatform" => (0.85f, 0.28f),
            "GoldenTable" or "GoldenWorkbench" => (1.02f, 0.74f),
            "GoldenBed" or "GoldenSofa" or "GoldenDresser" or "GoldenPiano" or "GoldenBathtub" or
                "GoldenSink" or "GoldenBookcase" or "GoldenClock" => (1.14f, 0.86f),
            "GoldenLamp" or "GoldenCandelabra" => (0.65f, 0.95f),
            "GoldenLantern" or "GoldenCandle" => (0.50f, 0.72f),
            "GoldenChandelier" => (0.85f, 0.95f),
            _ => (0.96f, 0.72f),
        };
        var quad = new MeshInstance3D
        {
            Name = "FurnitureFallbackSprite",
            Position = new Vector3(0f, h * 0.5f, 0f),
            Mesh = new QuadMesh { Size = new Vector2(w, h) },
        };
        var tex = ItemArt.Icon(FurnitureId);
        if (tex != null)
        {
            quad.MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                ShadingMode = golden ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
                BillboardMode = IsDoorFurniture(FurnitureId)
                    ? BaseMaterial3D.BillboardModeEnum.Disabled
                    : BaseMaterial3D.BillboardModeEnum.FixedY,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
        AddChild(quad);
    }

    public void ToggleDoor()
    {
        if (!IsDoorFurniture(FurnitureId)) return;
        if (IsOpen) ApplyDoorState(false, OpenDirection, false);
        else ApplyDoorState(true, OpenDirection, false);
    }
}
