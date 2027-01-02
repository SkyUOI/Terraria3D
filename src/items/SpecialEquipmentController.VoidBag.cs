using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Void Bag (Item 4131) / Closed Void Bag (Item 5325) use:
/// Projectile 734 Void Lens (aiStyle 154):
/// - shootSpeed 4 px/tick, velocity *= 0.94 each tick (no gravity, 10800 ticks)
/// - Projectile_734 is an 8-frame vertical sheet; frameCounter >= 5 advances frame
/// - opacity ramps +0.03/tick (rendered visible immediately in 3D)
/// - purple point light (VoidLensHelper Lighting.AddLight(0.4, 0.2, 0.9))
/// - a newer Void Lens replaces the old one; right-clicking the active lens toggles
///   the Void Vault bank container (-5) via ChestUI; closing/expiry closes it.
/// </summary>
public partial class SpecialEquipmentController
{
    public const string VoidBagItemId = "VoidLens";
    public const string ClosedVoidBagItemId = "ClosedVoidBag";
    public const int VoidLensProjectileId = 734;
    public const string VoidLensSpriteName = "Projectile_734";
    public const int VoidLensTotalFrames = 8;
    public const int VoidLensTimeLeftTicks = 10800;
    public const float VoidLensShootSpeedPx = 4f;
    public const float VoidLensPxWorld = 0.5f / 16f;
    private const float VoidLensVelocityDecay = 0.94f;
    private const int VoidLensTicksPerFrame = 5;

    private Hd2dSprite? _voidLensSprite;
    private OmniLight3D? _voidLensLight;
    private Vector3 _voidLensVelocityPx;
    private int _voidLensTicksLeft;
    private int _voidLensFrameCounter;
    private int _voidLensFrame;
    private double _voidLensTickAccumulator;

    public Hd2dSprite? VoidLensSpriteNode => _voidLensSprite;
    public bool VoidLensVisible => _voidLensSprite != null && _voidLensSprite.Visible;
    public string VoidLensSpriteNameForTest => _voidLensSprite?.SpriteName ?? string.Empty;
    public int VoidLensFrameCount => _voidLensSprite?.TotalFrames ?? VoidLensTotalFrames;
    public int VoidLensFrame => _voidLensFrame;
    public int VoidLensTicksLeft => _voidLensTicksLeft;
    public Vector3 VoidLensWorldCenter => _voidLensSprite?.GlobalPosition ?? Vector3.Zero;
    public Vector3 VoidLensVelocityPx => _voidLensVelocityPx;
    public bool VoidLensLightVisible => _voidLensLight != null && _voidLensLight.Visible;

    private void SetupVoidLens()
    {
        _voidLensSprite = new Hd2dSprite
        {
            Name = "VoidLensProjectile734",
            SpriteName = VoidLensSpriteName,
            TotalFrames = VoidLensTotalFrames,
            SheetColumns = 1,
            SheetRows = VoidLensTotalFrames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 12f,
            PixelWorldSize = VoidLensPxWorld,
            // Projectile_734 frames are 34x48 px; center the sprite on the node.
            BottomOffsetY = -24f * VoidLensPxWorld,
            AlwaysAnimate = false,
            Visible = false,
        };
        _voidLensLight = new OmniLight3D
        {
            Name = "VoidLensLight",
            LightColor = new Color(0.55f, 0.22f, 1.0f),
            LightEnergy = 2.0f,
            OmniRange = 9.0f,
            ShadowEnabled = false,
            Visible = false,
        };
        _voidLensSprite.AddChild(_voidLensLight);
        AddChild(_voidLensSprite);
        _voidLensSprite.TopLevel = true;
        _voidLensSprite.SetProcess(false);
    }

    private void UpdateVoidLens(float dt)
    {
        if (!VoidLensVisible)
        {
            Player?.UpdateVoidLensVaultTracking(_voidLensSprite, false);
            return;
        }
        _voidLensTickAccumulator = Mathf.Min(_voidLensTickAccumulator + Mathf.Max(0f, dt) * 60.0, 6.0);
        int ticks = (int)_voidLensTickAccumulator;
        _voidLensTickAccumulator -= ticks;
        for (int i = 0; i < ticks && VoidLensVisible; i++)
            StepVoidLensTick();
        Player?.UpdateVoidLensVaultTracking(_voidLensSprite, VoidLensVisible);
    }

    /// <summary>Deterministic fixed-tick helper for regression tests.</summary>
    public void AdvanceVoidLensTicksForTest(int ticks)
    {
        if (ticks <= 0) return;
        for (int i = 0; i < ticks && VoidLensVisible; i++)
            StepVoidLensTick();
        Player?.UpdateVoidLensVaultTracking(_voidLensSprite, VoidLensVisible);
    }

    public bool SpawnVoidLens(Vector3 launchDirectionWorld)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        Vector3 direction = launchDirectionWorld.LengthSquared() > 0.0001f
            ? launchDirectionWorld.Normalized()
            : Vector3.Forward;
        Vector3 origin = Player.GlobalPosition + Vector3.Up * 1.1f + direction * 0.35f;
        return SpawnVoidLensAt(origin, direction * VoidLensShootSpeedPx, VoidLensTimeLeftTicks);
    }

    public bool SpawnVoidLensForTest(Vector3 worldPosition, Vector3 initialVelocityPx,
        int timeLeftTicks = VoidLensTimeLeftTicks)
    {
        return SpawnVoidLensAt(worldPosition, initialVelocityPx, timeLeftTicks);
    }

    private bool SpawnVoidLensAt(Vector3 worldPosition, Vector3 initialVelocityPx, int timeLeftTicks)
    {
        if (_voidLensSprite == null) return false;
        Player?.OnVoidLensReplaced();
        _voidLensTickAccumulator = 0;
        _voidLensVelocityPx = initialVelocityPx;
        _voidLensTicksLeft = timeLeftTicks;
        _voidLensFrameCounter = 0;
        _voidLensFrame = 0;
        _voidLensSprite.TopLevel = true;
        _voidLensSprite.GlobalPosition = worldPosition;
        _voidLensSprite.Visible = true;
        _voidLensSprite.ShowFrame(0);
        if (_voidLensLight != null) _voidLensLight.Visible = true;
        return true;
    }

    private void StepVoidLensTick()
    {
        if (_voidLensSprite == null || !_voidLensSprite.Visible) return;
        if (_voidLensTicksLeft <= 0)
        {
            DespawnVoidLens();
            return;
        }
        _voidLensVelocityPx *= VoidLensVelocityDecay;
        if (++_voidLensFrameCounter >= VoidLensTicksPerFrame)
        {
            _voidLensFrameCounter = 0;
            _voidLensFrame = (_voidLensFrame + 1) % VoidLensTotalFrames;
            _voidLensSprite.ShowFrame(_voidLensFrame);
        }
        _voidLensSprite.GlobalPosition += _voidLensVelocityPx * VoidLensPxWorld;
        _voidLensTicksLeft--;
        if (_voidLensTicksLeft <= 0)
            DespawnVoidLens();
    }

    private void DespawnVoidLens()
    {
        if (_voidLensSprite != null)
        {
            _voidLensSprite.Visible = false;
            _voidLensSprite.ShowFrame(0);
        }
        if (_voidLensLight != null) _voidLensLight.Visible = false;
        _voidLensTicksLeft = 0;
        _voidLensVelocityPx = Vector3.Zero;
        _voidLensTickAccumulator = 0;
        _voidLensFrameCounter = 0;
        _voidLensFrame = 0;
        Player?.UpdateVoidLensVaultTracking(_voidLensSprite, false);
    }

    public void DespawnVoidLensForTest() => DespawnVoidLens();
}
