using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.world;

/// <summary>Metadata for a placeable Pumpkin/Frost Moon boss trophy or Master relic.</summary>
public readonly record struct MoonBossTrophyInfo(
    string ItemId,
    string BossType,
    bool IsRelic,
    int StyleIndex,
    string Kind);

/// <summary>
/// Vanilla 1.4.8.5 item placement mapping for the five Pumpkin/Frost Moon trophies
/// (TileID 240 placeStyles 36-40) and five Master relics (TileID 617 / Extra_198
/// frames 17-21). All names match the existing ItemRegistry IDs.
/// </summary>
public static class MoonBossTrophyCatalog
{
    public const int TrophyTileId = 240;
    public const int RelicTileId = 617;
    public const int TrophyFrameSize = 54;
    public const int TrophyColumns = 36;
    public const int RelicFrameWidth = 50;
    public const int RelicFrames = 28;

    public static readonly Dictionary<string, MoonBossTrophyInfo> All = new()
    {
        ["MourningWoodTrophy"] = new("MourningWoodTrophy", "MourningWood", false, 36, "Trophy"),
        ["PumpkingTrophy"] = new("PumpkingTrophy", "Pumpking", false, 37, "Trophy"),
        ["IceQueenTrophy"] = new("IceQueenTrophy", "IceQueen", false, 38, "Trophy"),
        ["SantaNK1Trophy"] = new("SantaNK1Trophy", "SantaNK1", false, 39, "Trophy"),
        ["EverscreamTrophy"] = new("EverscreamTrophy", "Everscream", false, 40, "Trophy"),
        ["MourningWoodMasterTrophy"] = new("MourningWoodMasterTrophy", "MourningWood", true, 17, "Relic"),
        ["PumpkingMasterTrophy"] = new("PumpkingMasterTrophy", "Pumpking", true, 18, "Relic"),
        ["IceQueenMasterTrophy"] = new("IceQueenMasterTrophy", "IceQueen", true, 19, "Relic"),
        ["EverscreamMasterTrophy"] = new("EverscreamMasterTrophy", "Everscream", true, 20, "Relic"),
        ["SantankMasterTrophy"] = new("SantankMasterTrophy", "SantaNK1", true, 21, "Relic"),
    };

    public static readonly string[] AllItemIds = [.. All.Keys];

    public static bool TryGet(string? itemId, out MoonBossTrophyInfo info)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            info = default;
            return false;
        }
        return All.TryGetValue(itemId, out info);
    }
}

/// <summary>
/// Placed 3D Pumpkin/Frost Moon boss trophy (authentic Tiles_240 54x54 placeStyle frame)
/// or Master relic (Tiles_617 pedestal + floating Extra_198 28-frame golden relic head).
/// </summary>
public partial class PlacedMoonBossTrophy : Node3D
{
    public string ItemId { get; set; } = "MourningWoodTrophy";
    public Vector3I VoxelPos { get; set; }

    public bool IsRelic => Info.IsRelic;
    public string BossType => Info.BossType;
    public string Kind => Info.Kind;
    public int StyleIndex => Info.StyleIndex;
    public string TextureName => IsRelic ? "Extra_198" : "Tiles_240";
    public string BaseTextureName => IsRelic ? "Tiles_617" : "Tiles_240";
    public int RelicFrameIndex => IsRelic ? Info.StyleIndex : -1;
    public int TrophyFrameColumn => IsRelic ? -1 : Info.StyleIndex % MoonBossTrophyCatalog.TrophyColumns;
    public int TrophyFrameRow => IsRelic ? -1 : Info.StyleIndex / MoonBossTrophyCatalog.TrophyColumns;
    public float LastBobOffset { get; private set; }
    public bool HasRelicBody => _relicBody != null && GodotObject.IsInstanceValid(_relicBody);
    public string RelicSpriteName => _relicBody?.SpriteName ?? string.Empty;
    public int RelicFrameCount => _relicBody?.TotalFrames ?? 2;

    private MoonBossTrophyInfo Info => MoonBossTrophyCatalog.TryGet(ItemId, out var info)
        ? info
        : new MoonBossTrophyInfo("MourningWoodTrophy", "MourningWood", false, 36, "Trophy");
    private Hd2dSprite? _relicBody;
    private float _animClock;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_moon_boss_trophy");
        BuildVisual();
    }

    private void BuildVisual()
    {
        if (Info.IsRelic)
            BuildRelicVisual();
        else
            BuildTrophyVisual();
    }

    private static StandardMaterial3D CreatePixelBillboardMaterial(Texture2D texture, Color? emission = null)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.35f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        if (emission is { } e)
        {
            material.EmissionEnabled = true;
            material.Emission = e;
            material.EmissionEnergyMultiplier = 0.35f;
        }
        return material;
    }

    private void BuildTrophyVisual()
    {
        var raw = LocalAssets.RawImage("Tiles_240");
        if (raw == null) return;
        const int frame = MoonBossTrophyCatalog.TrophyFrameSize;
        int col = Info.StyleIndex % MoonBossTrophyCatalog.TrophyColumns;
        int row = Info.StyleIndex / MoonBossTrophyCatalog.TrophyColumns;
        int x = col * frame;
        int y = row * frame;
        if (x + frame > raw.GetWidth() || y + frame > raw.GetHeight()) return;
        var image = raw.GetRegion(new Rect2I(x, y, frame, frame));
        var texture = ImageTexture.CreateFromImage(image);
        const float pixel = 0.03125f;
        float width = frame * pixel;
        float height = frame * pixel;
        AddChild(new MeshInstance3D
        {
            Name = "MoonTrophyQuad",
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            Position = new Vector3(0f, height * 0.5f, 0f),
            MaterialOverride = CreatePixelBillboardMaterial(texture, new Color(0.45f, 0.28f, 0.10f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private void BuildRelicVisual()
    {
        var baseRaw = LocalAssets.RawImage("Tiles_617");
        if (baseRaw != null)
        {
            int baseY = Mathf.Clamp(52, 0, Mathf.Max(0, baseRaw.GetHeight() - 20));
            var crop = baseRaw.GetRegion(new Rect2I(0, baseY, Mathf.Min(54, baseRaw.GetWidth()), 20));
            var baseTexture = ImageTexture.CreateFromImage(crop);
            const float pixel = 0.03125f;
            float width = crop.GetWidth() * pixel;
            float height = crop.GetHeight() * pixel;
            AddChild(new MeshInstance3D
            {
                Name = "MasterTrophyBaseQuad",
                Mesh = new QuadMesh { Size = new Vector2(width, height) },
                Position = new Vector3(0f, height * 0.5f, 0f),
                MaterialOverride = CreatePixelBillboardMaterial(baseTexture, new Color(0.45f, 0.35f, 0.10f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        _relicBody = new Hd2dSprite
        {
            Name = "MasterTrophyRelicSprite",
            SpriteName = "Extra_198",
            TotalFrames = MoonBossTrophyCatalog.RelicFrames,
            SheetColumns = 1,
            SheetRows = MoonBossTrophyCatalog.RelicFrames,
            IdleFrame = Mathf.Clamp(Info.StyleIndex, 0, MoonBossTrophyCatalog.RelicFrames - 1),
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AlwaysAnimate = false,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -25f * 0.03125f,
            Position = new Vector3(0f, 1.25f, 0f),
            Visible = true,
        };
        AddChild(_relicBody);
        _relicBody.ShowFrame(Mathf.Clamp(Info.StyleIndex, 0, MoonBossTrophyCatalog.RelicFrames - 1));

        AddChild(new OmniLight3D
        {
            Name = "MasterTrophyRelicGlow",
            Position = new Vector3(0f, 1.9f, 0f),
            LightColor = new Color(1f, 0.82f, 0.36f),
            LightEnergy = 1.15f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
    }

    public override void _Process(double delta)
    {
        if (!Info.IsRelic || _relicBody == null || !GodotObject.IsInstanceValid(_relicBody)) return;
        _animClock += (float)delta;
        LastBobOffset = Mathf.Sin(_animClock * Mathf.Tau / 2.5f) * 0.12f;
        _relicBody.Position = new Vector3(0f, 1.25f + LastBobOffset, 0f);
    }
}
