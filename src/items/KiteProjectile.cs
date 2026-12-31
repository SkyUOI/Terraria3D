using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile AI_160_Kites / KiteLogic (Projectile.cs) adapted to 3D.
/// - Item.Kite* spawns a held projectile anchored to the player's hand; selecting away,
///   dying, or exceeding 2000 px (62.5 world units) removes it.
/// - Tension length (vanilla ai[0]) starts at 250 px (500/2), clamps to 4..500 px and
///   changes by +/-5 px per 60 Hz tick while letting out (left use) or reeling in (right).
/// - Whenever the length changes and soundDelay == 0, vanilla sets
///   kiteSoundPitch = (length - 4)/(500 - 4) * -0.12 + 0.06, arms soundDelay = 30 ticks,
///   and plays SoundID.Item192 at the player. This class writes SoundManager.KiteSoundPitch
///   before calling legacy (type 2, style 192).
/// - 3D mapping: wind travels along world X (Weather.WindSpeedCurrent), vanilla wind
///   vector/lift/tension formulas are simulated on the XY plane in pixel space and
///   converted back at 32 px per world unit; Z follows the line tension.
/// </summary>
public partial class KiteProjectile : Node3D
{
    public const float PixelsPerWorldUnit = 32f;
    public const float PixelWorldSize = 1f / PixelsPerWorldUnit;
    public const float MinLineLengthPx = 4f;
    public const float MaxLineLengthPx = 500f;
    public const float DefaultLineLengthPx = MaxLineLengthPx / 2f;
    public const float ReelStepPx = 5f;
    public const int SoundCooldownTicks = 30;
    public const float SoundPitchMin = 0.06f;
    public const float SoundPitchDelta = -0.12f;
    public const int VanillaLegacyItemStyle = 192;
    public const float MaxOwnerDistanceWorld = 2000f * PixelWorldSize;

    public Player? OwnerPlayer { get; set; }
    public KiteDefinition Definition { get; private set; }
    public string ItemId => Definition.ItemId;
    public int VanillaProjectileId => Definition.VanillaProjectileId;
    public int SpriteFrames => Definition.SpriteFrames;
    public string SpriteName => KiteCatalog.SpriteName(Definition);
    public float LineLengthPx { get; private set; } = DefaultLineLengthPx;
    public int SoundDelayTicks { get; private set; }
    public int SoundCount { get; private set; }
    public string LastSoundName { get; private set; } = string.Empty;
    public float LastSoundPitch { get; private set; }
    public int Ticks { get; private set; }
    public bool Despawned { get; private set; }
    /// <summary>Deterministic input override: -1 reel in, +1 let out, 0 none/real mouse.</summary>
    public int ReelInputForTest { get; set; }
    public Vector3 AnchorWorld => ComputeAnchorWorld();

    private Hd2dSprite? _sprite;
    private Vector3 _velocityPx;
    private float _previousLineLengthPx = DefaultLineLengthPx;
    private float _elapsedSeconds;

    public override void _Ready()
    {
        _sprite = new Hd2dSprite
        {
            Name = "KiteSprite",
            SpriteName = SpriteName,
            TotalFrames = Mathf.Max(1, SpriteFrames),
            SheetColumns = Mathf.Max(1, SpriteFrames),
            SheetRows = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = Mathf.Max(1, SpriteFrames),
            AnimationFps = 1f,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -FrameHeightPx() * PixelWorldSize * 0.5f,
            AlwaysAnimate = false,
            Visible = true,
        };
        AddChild(_sprite);
        _sprite.SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (Despawned) return;
        float remaining = (float)delta;
        while (remaining > 0.00001f && !Despawned)
        {
            float step = Mathf.Min(remaining, 1f / 60f);
            Step(step);
            remaining -= step;
        }
    }

    public static KiteProjectile? Spawn(Main? main, Player owner, KiteDefinition definition)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree() ||
            !GodotObject.IsInstanceValid(owner))
            return null;
        var kite = new KiteProjectile
        {
            Name = $"Kite_{definition.VanillaProjectileId}",
            OwnerPlayer = owner,
            Definition = definition,
        };
        main.AddChild(kite);
        Vector3 anchor = kite.ComputeAnchorWorld();
        Vector3 right = owner.GlobalBasis.X;
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        kite.GlobalPosition = anchor + Vector3.Up * 0.35f + right.Normalized() * 0.35f;
        kite._velocityPx = new Vector3(0f, 1.5f, 0f);
        return kite;
    }

    /// <summary>Deterministic test hook: advance only this kite's 60 Hz logic.</summary>
    public void AdvanceTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Despawned; i++)
            Step(1f / 60f);
    }

    public static float ComputeKiteSoundPitch(float lineLengthPx)
    {
        float t = Mathf.Clamp(lineLengthPx, MinLineLengthPx, MaxLineLengthPx);
        return (t - MinLineLengthPx) / (MaxLineLengthPx - MinLineLengthPx) * SoundPitchDelta + SoundPitchMin;
    }

    public void Despawn()
    {
        if (Despawned) return;
        Despawned = true;
        Visible = false;
        SetProcess(false);
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.NotifyKiteDespawned(this);
        QueueFree();
    }

    private void Step(float dt)
    {
        if (Despawned) return;
        var owner = OwnerPlayer;
        if (owner == null || !GodotObject.IsInstanceValid(owner) || owner.IsDead ||
            owner.Inventory.SelectedItem?.ItemId != Definition.ItemId ||
            owner.GlobalPosition.DistanceTo(GlobalPosition) > MaxOwnerDistanceWorld)
        {
            Despawn();
            return;
        }

        Ticks++;
        _elapsedSeconds += dt;
        Vector3 anchor = ComputeAnchorWorld();
        int reel = ReelInputForTest;
        if (reel == 0 && DisplayServer.GetName() != "headless")
        {
            bool letOut = Input.IsMouseButtonPressed(MouseButton.Left);
            bool reelIn = Input.IsMouseButtonPressed(MouseButton.Right);
            if (letOut && !reelIn) reel = 1;
            else if (reelIn && !letOut) reel = -1;
        }
        if (reel != 0)
            ApplyLineChange(reel * ReelStepPx);
        if (Despawned) return;

        SimulateKiteLogic(owner, anchor);
        if (Despawned) return;

        UpdateSpriteFrame();
        if (SoundDelayTicks > 0) SoundDelayTicks--;
    }

    private void ApplyLineChange(float deltaPx)
    {
        float next = Mathf.Clamp(LineLengthPx + deltaPx, MinLineLengthPx, MaxLineLengthPx);
        if (Mathf.IsEqualApprox(next, LineLengthPx)) return;
        LineLengthPx = next;
        if (Mathf.IsEqualApprox(_previousLineLengthPx, LineLengthPx)) return;
        _previousLineLengthPx = LineLengthPx;
        if (SoundDelayTicks > 0) return;

        SoundDelayTicks = SoundCooldownTicks;
        float pitch = ComputeKiteSoundPitch(LineLengthPx);
        LastSoundPitch = pitch;
        LastSoundName = "Item_192";
        SoundCount++;
        var sm = SoundManager.Instance;
        if (sm != null && GodotObject.IsInstanceValid(sm))
        {
            sm.KiteSoundPitch = pitch;
            sm.PlayLegacy(2, VanillaLegacyItemStyle, OwnerPlayer?.GlobalPosition ?? GlobalPosition);
        }
    }

    private void SimulateKiteLogic(Player owner, Vector3 anchorWorld)
    {
        var main = owner.MainScene ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        float wind = events?.WindSpeedCurrent ?? 0f;
        float cloudAlpha = events?.CloudAlpha ?? 0f;
        float windAbs = Mathf.Abs(wind);
        float lift = Mathf.Clamp((windAbs - 0.2f) / 0.3f, 0f, 1f) * 0.5f;

        Vector3 anchorPx = anchorWorld * PixelsPerWorldUnit;
        Vector3 kitePx = GlobalPosition * PixelsPerWorldUnit;

        // KiteLogic: wind + bob target vector, cloud damping, horizontal lerp.
        float bob = Mathf.Sin(_elapsedSeconds * 2f) + cloudAlpha * 5f;
        Vector3 windVector = new(wind * 25f, bob * 25f, 0f);
        if (cloudAlpha > 0f && windAbs >= cloudAlpha * 0.5f && windVector.Y > 0f)
            windVector.Y *= 1f - windAbs * 2f;
        Vector3 center = kitePx + windVector;
        float centerDistance = center.DistanceTo(kitePx);
        Vector3 desired = centerDistance > 0.0001f
            ? (center - kitePx) / centerDistance * (3f + cloudAlpha * 7f)
            : Vector3.Zero;
        if (lift <= 0f) desired = Vector3.Zero;
        float lerpValue = Mathf.Clamp((centerDistance - 5f) / 5f, 0f, 1f);
        float oldVy = _velocityPx.Y;
        if (centerDistance > 10f)
            _velocityPx = _velocityPx.Lerp(desired, 0.075f * lerpValue);
        _velocityPx.Y = oldVy;
        // Vanilla KiteLogic is Y-down; these signs are mirrored for Godot Y-up.
        _velocityPx.Y += lift;
        _velocityPx.Y -= 0.02f + lift * 0.25f;
        _velocityPx.Y = Mathf.Clamp(_velocityPx.Y, -2f, 2f);
        if (kitePx.Y + _velocityPx.Y > center.Y)
            _velocityPx.Y = Mathf.Lerp(_velocityPx.Y, _velocityPx.Y - lift - 0.01f, 0.75f);
        if (Mathf.Abs(_velocityPx.X) > 0.02f) _velocityPx.X *= 0.98f;

        // Line tension: clamp to the current reel length and pull toward the hand.
        Vector3 toKite = kitePx - anchorPx;
        float distancePx = toKite.Length();
        if (distancePx > LineLengthPx && distancePx > 0.0001f)
        {
            Vector3 dirToKite = toKite / distancePx;
            kitePx = anchorPx + dirToKite * LineLengthPx;
            Vector3 dirToAnchor = -dirToKite;
            _velocityPx.Y += dirToAnchor.Y * 0.05f;
            if (dirToAnchor.Y < 0.8f || lift > 0f)
                _velocityPx.Y += 0.15f;
            _velocityPx.X += dirToAnchor.X * 0.2f;
            if (LineLengthPx <= MinLineLengthPx + 0.001f)
            {
                Despawn();
                return;
            }
        }

        kitePx += _velocityPx;
        GlobalPosition = kitePx * PixelWorldSize;
    }

    private void UpdateSpriteFrame()
    {
        if (_sprite == null || SpriteFrames <= 1) return;
        float speed = _velocityPx.Length();
        int frame;
        if (VanillaProjectileId is 828 or 829)
            frame = speed < 6f ? 1 : 0;
        else if (VanillaProjectileId is 766 or 767 or 768 or 769 or 770 or 771 or 822 or 823 or
                 827 or 830 or 838 or 843 or 844 or 845 or 846 or 850 or 852)
            frame = 0;
        else
            frame = speed < 3f ? 0 : speed < 5f ? 1 : speed < 7f ? 2 : 3;
        _sprite.ShowFrame(Mathf.Clamp(frame, 0, SpriteFrames - 1));
    }

    private Vector3 ComputeAnchorWorld()
    {
        var owner = OwnerPlayer;
        if (owner == null || !GodotObject.IsInstanceValid(owner)) return GlobalPosition;
        Vector3 right = owner.GlobalBasis.X;
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        return owner.GlobalPosition + Vector3.Up * 1.25f + right.Normalized() * 0.35f;
    }

    private float FrameHeightPx()
    {
        var raw = LocalAssets.RawImage(SpriteName);
        return raw != null ? raw.GetHeight() : 68f;
    }
}
