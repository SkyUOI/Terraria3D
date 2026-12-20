using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Dryad Stardew crossover animation state (NPC.cs
/// <c>HaveDryadDoStardewAnimation</c> + <c>ai[0] == 24f</c>):
///   * 480 ticks (8 s at 60 ticks/s), direction=1, AI/walking suppressed.
///   * Ticks 1..239 alternate NPC_20 frames 19/20 every 6 ticks (12-tick cycle).
///   * At tick 240 the sprite returns to idle frame 0 while the 480-tick state finishes.
///   * Tick 60 spawns EmoteBubble 87 for 60 ticks; tick 150 spawns EmoteBubble 3 for 90 ticks.
///     EmoteBubble uses vanilla Extra_48 (8x39 sheet), 8-tick frame flip, and blinks only the
///     bubble border during the first/last 6 ticks of its lifetime.
/// </summary>
public partial class DryadStardewAnimation : Node3D
{
    public const int DurationTicks = 480;
    public const int FrameSwapStopTick = 240;
    public const int DanceFrameA = 19;
    public const int DanceFrameB = 20;
    public const int IdleFrame = 0;
    public const int Emote87Tick = 60;
    public const int Emote87Duration = 60;
    public const int Emote3Tick = 150;
    public const int Emote3Duration = 90;

    // Compact 3D emote billboard scale: vanilla 34x28 bubble relative to the close third-person
    // camera would otherwise fill half the screen and clip above the 500px chat panel. Offset is
    // tuned so the bubble sits just above the Dryad's head below the dialogue panel in all
    // reference viewports (1536x900, 1280x720, 1024x768).
    private const float DryadPixelWorld = 0.022f;
    private const float BubbleOffsetY = 1.05f;
    private const float BubbleSideOffset = 0f;
    private const int EmoteSheetColumns = 8;
    private const int EmoteSheetRows = 39;
    private const int BubbleCellWidth = 34;
    private const int BubbleCellHeight = 28;

    private sealed class BubbleState
    {
        public int EmoteId;
        public int LifeTime;
        public int LifeTimeStart;
        public int FrameCounter;
        public int Frame;
        public string LastTextureKey = string.Empty;
        public Node3D Root = null!;
        public MeshInstance3D Quad = null!;
        public StandardMaterial3D Material = null!;
    }

    private static readonly Dictionary<string, ImageTexture> EmoteTextureCache = new();

    public Npc? OwnerNpc { get; private set; }
    public bool IsActive { get; private set; }
    public bool ManualAdvanceMode { get; set; }
    public int ElapsedTicks { get; private set; }
    public int CurrentFrame { get; private set; } = IdleFrame;
    public int SpawnedEmoteCount { get; private set; }
    public int ActiveBubbleCount => _bubbles.Count;
    public bool Emote87Active => FindBubble(87) != null;
    public bool Emote3Active => FindBubble(3) != null;
    public bool OwnerAiWasEnabledForTest => _aiWasEnabled;

    private readonly List<BubbleState> _bubbles = [];
    private Hd2dSprite? _sprite;
    private bool _aiWasEnabled;
    private double _pendingTicks;

    public static int DryadFrameAtTick(int tick)
    {
        if (tick >= FrameSwapStopTick) return IdleFrame;
        int safe = tick < 0 ? 0 : tick;
        return ((safe % 12) * 2 < 12) ? DanceFrameA : DanceFrameB;
    }

    public static DryadStardewAnimation? Begin(Npc? owner)
    {
        if (owner == null || owner.TypeId != "Dryad" || owner.IsDead || owner.IsQueuedForDeletion()) return null;
        var controller = owner.GetNodeOrNull<DryadStardewAnimation>("DryadStardewAnimation");
        if (controller == null)
        {
            controller = new DryadStardewAnimation { Name = "DryadStardewAnimation", OwnerNpc = owner };
            owner.AddChild(controller);
        }
        else
        {
            controller.OwnerNpc = owner;
        }
        controller.Restart();
        return controller;
    }

    public override void _Ready()
    {
        base._Ready();
        if (OwnerNpc == null && GetParent() is Npc parent) OwnerNpc = parent;
        AddToGroup("dryad_stardew_animation");
    }

    private void Restart()
    {
        if (!IsActive)
            _aiWasEnabled = OwnerNpc?.Ai?.IsPhysicsProcessing() == true;
        ClearBubbles();
        ElapsedTicks = 0;
        _pendingTicks = 0;
        SpawnedEmoteCount = 0;
        CurrentFrame = -1;
        IsActive = true;
        if (OwnerNpc != null)
        {
            _sprite = OwnerNpc.GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
            var v = OwnerNpc.Velocity;
            OwnerNpc.Velocity = new Vector3(0, v.Y, 0);
            if (OwnerNpc.Ai != null) OwnerNpc.Ai.SetPhysicsProcess(false);
        }
        ApplyFrame(DryadFrameAtTick(0));
    }

    private void ClearBubbles()
    {
        foreach (var bubble in _bubbles)
        {
            if (GodotObject.IsInstanceValid(bubble.Root))
                bubble.Root.QueueFree();
        }
        _bubbles.Clear();
    }

    private BubbleState? FindBubble(int emoteId)
    {
        foreach (var bubble in _bubbles)
            if (bubble.EmoteId == emoteId && bubble.LifeTime > 0)
                return bubble;
        return null;
    }

    private void ApplyFrame(int frame)
    {
        if (CurrentFrame == frame && _sprite != null) return;
        CurrentFrame = frame;
        if (_sprite == null || !GodotObject.IsInstanceValid(_sprite)) return;
        _sprite.IdleFrame = frame;
        _sprite.ShowFrame(frame);
    }

    private void Finish()
    {
        if (!IsActive) return;
        IsActive = false;
        ApplyFrame(IdleFrame);
        if (OwnerNpc != null && GodotObject.IsInstanceValid(OwnerNpc))
        {
            if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            {
                _sprite.IdleFrame = IdleFrame;
                _sprite.ShowFrame(IdleFrame);
            }
            OwnerNpc.Velocity = new Vector3(0, OwnerNpc.Velocity.Y, 0);
            if (OwnerNpc.Ai != null) OwnerNpc.Ai.SetPhysicsProcess(_aiWasEnabled);
        }
        CurrentFrame = IdleFrame;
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
        UpdateVisuals();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (!IsActive || OwnerNpc == null || !GodotObject.IsInstanceValid(OwnerNpc)) return;
        var v = OwnerNpc.Velocity;
        OwnerNpc.Velocity = new Vector3(0, v.Y, 0);
    }

    /// <summary>Advance a deterministic number of 60 Hz ticks (used by tests/showcases).</summary>
    public void AdvanceTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && IsActive; i++) StepTick();
        UpdateVisuals();
    }

    private void StepTick()
    {
        // EmoteBubble.UpdateAll: existing bubbles tick first (lifeTime--, frame every 8 ticks).
        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            var bubble = _bubbles[i];
            bubble.LifeTime--;
            if (bubble.LifeTime <= 0)
            {
                if (GodotObject.IsInstanceValid(bubble.Root)) bubble.Root.QueueFree();
                _bubbles.RemoveAt(i);
                continue;
            }
            bubble.FrameCounter++;
            if (bubble.FrameCounter >= 8)
            {
                bubble.FrameCounter = 0;
                bubble.Frame = (bubble.Frame + 1) % 2;
            }
        }

        ElapsedTicks++;
        if (ElapsedTicks == Emote87Tick) SpawnBubble(87, Emote87Duration);
        if (ElapsedTicks == Emote3Tick) SpawnBubble(3, Emote3Duration);

        ApplyFrame(DryadFrameAtTick(ElapsedTicks));
        if (ElapsedTicks >= DurationTicks) Finish();
    }

    private void SpawnBubble(int emoteId, int duration)
    {
        SpawnedEmoteCount++;
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            NoDepthTest = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RenderPriority = 20,
        };
        var quad = new MeshInstance3D
        {
            Name = $"Emote_{emoteId}",
            Mesh = new QuadMesh
            {
                Size = new Vector2(BubbleCellWidth * DryadPixelWorld, BubbleCellHeight * DryadPixelWorld),
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var root = new Node3D
        {
            Name = $"StardewEmoteBubble_{emoteId}",
            TopLevel = true,
        };
        root.AddChild(quad);
        AddChild(root);
        _bubbles.Add(new BubbleState
        {
            EmoteId = emoteId,
            LifeTime = duration,
            LifeTimeStart = duration,
            Root = root,
            Quad = quad,
            Material = material,
        });
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        Vector3 side = Vector3.Zero;
        if (OwnerNpc != null && GodotObject.IsInstanceValid(OwnerNpc))
        {
            var camera = GetViewport()?.GetCamera3D();
            side = camera != null ? camera.GlobalBasis.X : Vector3.Right;
            side.Y = 0f;
            side = side.LengthSquared() > 0.0001f ? side.Normalized() : Vector3.Right;
        }
        foreach (var bubble in _bubbles)
        {
            if (OwnerNpc != null && GodotObject.IsInstanceValid(OwnerNpc) && GodotObject.IsInstanceValid(bubble.Root))
            {
                bubble.Root.GlobalPosition = OwnerNpc.GlobalPosition +
                    Vector3.Up * BubbleOffsetY + side * BubbleSideOffset;
            }
            bool blinkOnly = bubble.LifeTime < 6 || bubble.LifeTimeStart - bubble.LifeTime < 6;
            string key = $"{bubble.EmoteId}:{bubble.Frame}:{(blinkOnly ? 1 : 0)}";
            if (bubble.LastTextureKey == key) continue;
            bubble.LastTextureKey = key;
            bubble.Material.AlbedoTexture = GetEmoteTexture(bubble.EmoteId, bubble.Frame, blinkOnly);
        }
    }

    public static Texture2D? GetEmoteTexture(int emoteId, int frame, bool blinkBorderOnly)
    {
        frame = ((frame % 2) + 2) % 2;
        string key = $"{emoteId}:{frame}:{(blinkBorderOnly ? 1 : 0)}";
        if (EmoteTextureCache.TryGetValue(key, out var cached)) return cached;
        var sheet = LocalAssets.RawImage("Extra_48");
        if (sheet == null) return null;

        int cellW = sheet.GetWidth() / EmoteSheetColumns;
        int cellH = sheet.GetHeight() / EmoteSheetRows;
        if (cellW <= 0 || cellH <= 0) return null;
        int outW = BubbleCellWidth;
        int outH = BubbleCellHeight;
        var img = Image.CreateEmpty(outW, outH, false, Image.Format.Rgba8);
        int borderCol = blinkBorderOnly ? 0 : 1;
        int emoteCol = (emoteId * 2) % 8 + frame;
        int emoteRow = 1 + emoteId / 4;
        int maxW = Mathf.Min(outW, cellW);
        int maxH = Mathf.Min(outH, cellH);
        int borderX = borderCol * cellW;
        int emoteX = emoteCol * cellW;
        int emoteY = emoteRow * cellH;
        for (int y = 0; y < maxH; y++)
        {
            for (int x = 0; x < maxW; x++)
            {
                Color under = sheet.GetPixel(borderX + x, y);
                Color result = under;
                if (!blinkBorderOnly && emoteY + y < sheet.GetHeight() && emoteX + x < sheet.GetWidth())
                {
                    Color over = sheet.GetPixel(emoteX + x, emoteY + y);
                    result = AlphaOver(over, under);
                }
                img.SetPixel(x, y, result);
            }
        }
        var texture = ImageTexture.CreateFromImage(img);
        EmoteTextureCache[key] = texture;
        return texture;
    }

    private static Color AlphaOver(Color over, Color under)
    {
        float outA = over.A + under.A * (1f - over.A);
        if (outA <= 0.0001f) return new Color(0, 0, 0, 0);
        float r = (over.R * over.A + under.R * under.A * (1f - over.A)) / outA;
        float g = (over.G * over.A + under.G * under.A * (1f - over.A)) / outA;
        float b = (over.B * over.A + under.B * under.A * (1f - over.A)) / outA;
        return new Color(r, g, b, outA);
    }
}
