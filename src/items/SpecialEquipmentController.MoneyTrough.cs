using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Money Trough (Item 3213 / Projectile 525, aiStyle 97):
/// - shootSpeed 4 px/tick, 30x24 hitbox, 10800-tick lifetime, Projectile_525 5-frame sheet
/// - frameCounter cycles 0,1,2,3,4,3,2,1 every 4 ticks (32-tick loop)
/// - ai0 == 0: velocity *= 0.94 until below 0.1 px/tick, then freezes and sets ai1 = 45
/// - ai0 == 1: ai1 += 1 and Y velocity -= 0.005 while ai1 > 0 (else += 0.005),
///   flipping ai1 at 90. Vanilla 2D X maps to world X and 2D Y to world Y.
/// Right-clicking the active projectile opens the player's Piggy Bank bank (-2).
/// </summary>
public partial class SpecialEquipmentController
{
    public const string MoneyTroughItemId = "MoneyTrough";
    public const int MoneyTroughProjectileId = 525;
    public const string MoneyTroughSpriteName = "Projectile_525";
    public const int MoneyTroughTotalFrames = 5;
    public const int MoneyTroughTimeLeftTicks = 10800;
    public const float MoneyTroughShootSpeedPx = 4f;
    public const float MoneyTroughWidthPx = 30f;
    public const float MoneyTroughHeightPx = 24f;
    public const float MoneyTroughPxWorld = 0.5f / 16f;
    private const float MoneyTroughVelocityThresholdPx = 0.1f;
    private const float MoneyTroughVelocityDecay = 0.94f;
    private const float MoneyTroughBobAccelerationPx = 0.005f;
    private const float MoneyTroughBobFlipTicks = 90f;

    private Hd2dSprite? _moneyTroughSprite;
    private Vector3 _moneyTroughVelocityPx;
    private int _moneyTroughTicksLeft;
    private int _moneyTroughFrameCounter;
    private int _moneyTroughFrame;
    private float _moneyTroughAi0;
    private float _moneyTroughAi1;
    private int _moneyTroughFacing = 1;
    private double _moneyTroughTickAccumulator;

    public Hd2dSprite? MoneyTroughSpriteNode => _moneyTroughSprite;
    public bool MoneyTroughVisible => _moneyTroughSprite != null && _moneyTroughSprite.Visible;
    public string MoneyTroughSpriteNameForTest => _moneyTroughSprite?.SpriteName ?? string.Empty;
    public int MoneyTroughFrameCount => _moneyTroughSprite?.TotalFrames ?? MoneyTroughTotalFrames;
    public int MoneyTroughFrame => _moneyTroughFrame;
    public int MoneyTroughTicksLeft => _moneyTroughTicksLeft;
    public Vector3 MoneyTroughWorldCenter => _moneyTroughSprite?.GlobalPosition ?? Vector3.Zero;
    public Vector3 MoneyTroughVelocityPx => _moneyTroughVelocityPx;
    public float MoneyTroughAi0 => _moneyTroughAi0;
    public float MoneyTroughAi1 => _moneyTroughAi1;
    public int MoneyTroughFacing => _moneyTroughFacing;

    private void SetupMoneyTrough()
    {
        _moneyTroughSprite = new Hd2dSprite
        {
            Name = "MoneyTroughProjectile525",
            SpriteName = MoneyTroughSpriteName,
            TotalFrames = MoneyTroughTotalFrames,
            SheetColumns = 1,
            SheetRows = MoneyTroughTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = MoneyTroughPxWorld,
            // Projectile_525 frames are 34x34 px; center the 30x24 hitbox/sprite on the node.
            BottomOffsetY = -17f * MoneyTroughPxWorld,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_moneyTroughSprite);
        _moneyTroughSprite.TopLevel = true;
        _moneyTroughSprite.SetProcess(false);
    }

    private void UpdateMoneyTrough(float dt)
    {
        if (!MoneyTroughVisible || dt <= 0f) return;
        _moneyTroughTickAccumulator = Mathf.Min(_moneyTroughTickAccumulator + dt * 60.0, 6.0);
        int ticks = (int)_moneyTroughTickAccumulator;
        _moneyTroughTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
            StepMoneyTroughTick();
    }

    /// <summary>Deterministic fixed-tick helper for regression tests.</summary>
    public void AdvanceMoneyTroughTicksForTest(int ticks)
    {
        if (ticks <= 0 || !MoneyTroughVisible) return;
        for (int i = 0; i < ticks; i++)
        {
            if (!MoneyTroughVisible) break;
            StepMoneyTroughTick();
        }
    }

    public bool SpawnMoneyTrough(Vector3 launchDirectionWorld)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        Vector3 direction = launchDirectionWorld.LengthSquared() > 0.0001f
            ? launchDirectionWorld.Normalized()
            : Vector3.Forward;
        Vector3 origin = Player.GlobalPosition + Vector3.Up * 1.1f + direction * 0.35f;
        return SpawnMoneyTroughAt(origin, direction * MoneyTroughShootSpeedPx, MoneyTroughTimeLeftTicks);
    }

    /// <summary>Test/showcase spawn with explicit world origin and vanilla px/tick velocity.</summary>
    public bool SpawnMoneyTroughForTest(Vector3 worldPosition, Vector3 initialVelocityPx,
        int timeLeftTicks = MoneyTroughTimeLeftTicks)
    {
        return SpawnMoneyTroughAt(worldPosition, initialVelocityPx, timeLeftTicks);
    }

    private bool SpawnMoneyTroughAt(Vector3 worldPosition, Vector3 initialVelocityPx, int timeLeftTicks)
    {
        if (_moneyTroughSprite == null) return false;
        // Vanilla AI97 kills an older projectile owned by the same player when the new
        // one has a greater (or equal) timeLeft. Every fresh Item 3213 use replaces it.
        _moneyTroughTickAccumulator = 0;
        _moneyTroughVelocityPx = initialVelocityPx;
        _moneyTroughTicksLeft = timeLeftTicks;
        _moneyTroughFrameCounter = 0;
        _moneyTroughFrame = 0;
        _moneyTroughAi0 = 0f;
        _moneyTroughAi1 = 0f;
        _moneyTroughFacing = initialVelocityPx.X < 0f ? -1 : 1;
        _moneyTroughSprite.TopLevel = true;
        _moneyTroughSprite.GlobalPosition = worldPosition;
        _moneyTroughSprite.Visible = true;
        _moneyTroughSprite.ShowFrame(0);
        return true;
    }

    private void StepMoneyTroughTick()
    {
        if (_moneyTroughSprite == null || !_moneyTroughSprite.Visible) return;
        if (_moneyTroughTicksLeft <= 0)
        {
            DespawnMoneyTrough();
            return;
        }

        int frameCounter = ++_moneyTroughFrameCounter;
        if (frameCounter >= 32)
        {
            _moneyTroughFrameCounter = 0;
            frameCounter = 0;
        }
        _moneyTroughFrame = frameCounter switch
        {
            < 4 => 0,
            < 8 => 1,
            < 12 => 2,
            < 16 => 3,
            < 20 => 4,
            < 24 => 3,
            < 28 => 2,
            _ => 1,
        };
        _moneyTroughSprite.ShowFrame(_moneyTroughFrame);

        if (_moneyTroughAi0 == 0f)
        {
            if (_moneyTroughVelocityPx.Length() < MoneyTroughVelocityThresholdPx)
            {
                _moneyTroughVelocityPx = Vector3.Zero;
                _moneyTroughAi0 = 1f;
                _moneyTroughAi1 = 45f;
            }
            else
            {
                _moneyTroughVelocityPx *= MoneyTroughVelocityDecay;
                if (_moneyTroughVelocityPx.X < 0f) _moneyTroughFacing = -1;
                else if (_moneyTroughVelocityPx.X > 0f) _moneyTroughFacing = 1;
            }
        }
        else
        {
            if (Player != null && GodotObject.IsInstanceValid(Player))
                _moneyTroughFacing = Player.GlobalPosition.X < _moneyTroughSprite.GlobalPosition.X ? -1 : 1;
            _moneyTroughAi1 += 1f;
            float y = _moneyTroughVelocityPx.Y;
            y += _moneyTroughAi1 > 0f ? -MoneyTroughBobAccelerationPx : MoneyTroughBobAccelerationPx;
            if (_moneyTroughAi1 >= MoneyTroughBobFlipTicks)
                _moneyTroughAi1 *= -1f;
            _moneyTroughVelocityPx = new Vector3(_moneyTroughVelocityPx.X, y, _moneyTroughVelocityPx.Z);
        }

        _moneyTroughSprite.GlobalPosition += _moneyTroughVelocityPx * MoneyTroughPxWorld;
        _moneyTroughTicksLeft--;
        if (_moneyTroughTicksLeft <= 0)
            DespawnMoneyTrough();
    }

    private void DespawnMoneyTrough()
    {
        if (_moneyTroughSprite != null)
        {
            _moneyTroughSprite.Visible = false;
            _moneyTroughSprite.ShowFrame(0);
        }
        _moneyTroughTicksLeft = 0;
        _moneyTroughVelocityPx = Vector3.Zero;
        _moneyTroughTickAccumulator = 0;
        _moneyTroughFrameCounter = 0;
        _moneyTroughFrame = 0;
        _moneyTroughAi0 = 0f;
        _moneyTroughAi1 = 0f;
    }
}
