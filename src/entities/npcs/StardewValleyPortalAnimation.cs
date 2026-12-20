using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Projectile 995 (<c>JuminoStardropAnimation</c>, AI style 192) and
/// <c>GameContent/Animations/StardewValleyAnimation</c>:
///   * Lifetime 650 ticks. At tick 128 (targetTime) the Stardew farmhouse (Extra_247, 240x104)
///     and the 8-frame blue star portal (Extra_249, 102x104 per frame) appear.
///   * Both use OutCircleScale grow 0..60, hold until local tick 360, shrink 360..420
///     (projectile ticks 128..548). Star frames loop every 4 ticks across the 8 frames.
///   * At tick 650 <c>Item.NewItem(..., 5276 JunimoPetItem/Stardrop)</c> drops at portal center
///     +12 px and the portal is removed.
/// The vanilla 8-frame Extra_248 masked-fade shader on the farmhouse is approximated by the
/// exact OutCircleScale timeline and unshaded billboard quads; blue dust rings are not emitted.
/// </summary>
public partial class StardewValleyPortalAnimation : Node3D
{
    // Compact 3D billboard mapping: vanilla 240x104 art would be 7.5x3.25 world at literal
    // 16 px/block, which swamps the close third-person camera; 0.01 gives 2.4x1.04 world
    // (~1.5x the Dryad frame width) while preserving the exact 240:104 and 102:104 ratios.
    public const float PixelWorldSize = 0.01f;
    public const int FarmhouseWidthPx = 240;
    public const int FarmhouseHeightPx = 104;
    public const int StarWidthPx = 102;
    public const int StarHeightPx = 104;
    public const int LifetimeTicks = 650;
    public const int AppearStartTick = 128;
    public const int GrowTicks = 60;
    public const int HoldTicks = 300;
    public const int ShrinkTicks = 60;
    public const int SegmentDurationTicks = 420; // grow 60 + hold 300 + shrink 60
    public const int DisappearTick = AppearStartTick + SegmentDurationTicks; // 548
    public const int ItemSpawnTick = 650;
    public const string RewardItemId = "JunimoPetItem";
    public const float RightOffsetPx = 100f;
    public const float CenterAboveFeetPx = 52f;

    public Main? OwnerMain { get; private set; }
    public Npc? SourceDryad { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool ManualAdvanceMode { get; set; }
    public int ElapsedTicks { get; private set; }
    public bool PortalVisible { get; private set; }
    public float CurrentScale { get; private set; }
    public int StarFrame { get; private set; }
    public bool SpawnedStardrop { get; private set; }
    public DroppedItem? SpawnedItem { get; private set; }
    public float FarmhouseWorldWidth => FarmhouseWidthPx * PixelWorldSize;
    public float FarmhouseWorldHeight => FarmhouseHeightPx * PixelWorldSize;

    private MeshInstance3D? _farmhouseNode;
    private MeshInstance3D? _starNode;
    private StandardMaterial3D? _starMaterial;
    private Texture2D[] _starFrames = [];
    private double _pendingTicks;

    public static StardewValleyPortalAnimation? Spawn(Main? main, Npc? dryad)
    {
        if (main == null || dryad == null || !GodotObject.IsInstanceValid(dryad) || dryad.IsQueuedForDeletion())
            return null;
        var portal = new StardewValleyPortalAnimation
        {
            Name = "StardewValleyPortal",
            OwnerMain = main,
            SourceDryad = dryad,
        };
        main.AddChild(portal);
        Vector3 right = ResolveScreenRight(dryad);
        // Hd2dSprite BottomOffsetY for town NPCs is -0.95; vanilla npc.Bottom maps to sprite feet.
        Vector3 feet = dryad.GlobalPosition + Vector3.Down * 0.95f;
        Vector3 bottom = feet + right * (RightOffsetPx * PixelWorldSize);
        portal.GlobalPosition = bottom + Vector3.Up * (FarmhouseHeightPx * PixelWorldSize * 0.5f);
        portal.AddToGroup("stardew_portal_animation");
        portal.SetupVisuals();
        return portal;
    }

    private static Vector3 ResolveScreenRight(Node3D dryad)
    {
        var camera = dryad.GetViewport()?.GetCamera3D();
        if (camera != null)
        {
            Vector3 right = camera.GlobalBasis.X;
            right.Y = 0f;
            if (right.LengthSquared() > 0.0001f) return right.Normalized();
        }
        return Vector3.Right;
    }

    public static float OutCircleProgress(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f) - 1f;
        return Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
    }

    /// <summary>Exact OutCircleScale value at a projectile tick, or -1 when not drawn.</summary>
    public static float PortalScaleAtTick(int elapsedTicks)
    {
        int local = elapsedTicks - AppearStartTick;
        if (local < 0 || local > SegmentDurationTicks) return -1f;
        if (local <= GrowTicks) return OutCircleProgress(local / (float)GrowTicks);
        if (local < GrowTicks + HoldTicks) return 1f;
        return 1f - OutCircleProgress((local - GrowTicks - HoldTicks) / (float)ShrinkTicks);
    }

    public static int StarFrameAtTick(int elapsedTicks)
    {
        int local = elapsedTicks - AppearStartTick;
        if (local < 0) return 0;
        return (int)(local % 32) / 4;
    }

    private void SetupVisuals()
    {
        if (_farmhouseNode != null) return;
        _farmhouseNode = CreateBillboard(
            "Farmhouse",
            LocalAssets.Image("Extra_247"),
            FarmhouseWorldWidth,
            FarmhouseWorldHeight,
            10);
        _starNode = CreateBillboard(
            "StarPortal",
            null,
             StarWidthPx * PixelWorldSize,
            StarHeightPx * PixelWorldSize,
            12);
        _starMaterial = _starNode.MaterialOverride as StandardMaterial3D;
        var starSheet = LocalAssets.RawImage("Extra_249");
        if (starSheet != null)
        {
            _starFrames = new Texture2D[8];
            int frameW = starSheet.GetWidth();
            int frameH = starSheet.GetHeight() / 8;
            for (int i = 0; i < 8; i++)
            {
                var frameImg = starSheet.GetRegion(new Rect2I(0, i * frameH, frameW, frameH));
                _starFrames[i] = ImageTexture.CreateFromImage(frameImg);
            }
            if (_starMaterial != null) _starMaterial.AlbedoTexture = _starFrames[0];
        }
        PortalVisible = false;
        CurrentScale = 0f;
        _farmhouseNode.Visible = false;
        _starNode.Visible = false;
    }

    private MeshInstance3D CreateBillboard(string name, Texture2D? texture, float width, float height, int priority)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            NoDepthTest = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RenderPriority = priority,
        };
        var node = new MeshInstance3D
        {
            Name = name,
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(node);
        return node;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!IsActive || ManualAdvanceMode) return;
        _pendingTicks += delta * 60.0;
        int steps = (int)_pendingTicks;
        if (steps <= 0) return;
        _pendingTicks -= steps;
        for (int i = 0; i < steps && IsActive; i++) StepTick();
    }

    /// <summary>Advance a deterministic number of 60 Hz ticks (used by tests/showcases).</summary>
    public void AdvanceTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && IsActive; i++) StepTick();
    }

    private void StepTick()
    {
        ElapsedTicks++;
        UpdateVisualState();
        if (ElapsedTicks >= ItemSpawnTick)
        {
            SpawnStardrop();
            Finish();
        }
    }

    private void UpdateVisualState()
    {
        if (!IsActive) return;
        float scale = PortalScaleAtTick(ElapsedTicks);
        bool visible = scale >= 0f;
        PortalVisible = visible;
        CurrentScale = Mathf.Max(0f, scale);
        if (_farmhouseNode != null)
        {
            _farmhouseNode.Visible = visible;
            _farmhouseNode.Scale = Vector3.One * CurrentScale;
        }
        if (_starNode != null)
        {
            _starNode.Visible = visible;
            _starNode.Scale = Vector3.One * CurrentScale;
        }
        if (!visible) return;
        int frame = StarFrameAtTick(ElapsedTicks);
        if (frame != StarFrame || _starMaterial?.AlbedoTexture == null)
        {
            StarFrame = frame;
            if (_starMaterial != null && frame < _starFrames.Length)
                _starMaterial.AlbedoTexture = _starFrames[frame];
        }
    }

    private void SpawnStardrop()
    {
        if (SpawnedStardrop) return;
        SpawnedStardrop = true;
        Vector3 dropPos = GlobalPosition + Vector3.Down * (12f * PixelWorldSize);
        SpawnedItem = OwnerMain?.SpawnManager?.SpawnDroppedItem(RewardItemId, 1, dropPos);
    }

    private void Finish()
    {
        IsActive = false;
        PortalVisible = false;
        if (_farmhouseNode != null) _farmhouseNode.Visible = false;
        if (_starNode != null) _starNode.Visible = false;
        QueueFree();
    }
}
