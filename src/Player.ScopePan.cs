using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 scope flag, pan control values, Main.UpdateCameraPan smoothing
/// and NPC.GetSpawnArea expansion for Rifle/Sniper/Recon Scope and Binoculars.
/// 3D mapping: pan pixels are converted to a camera view-angle offset on the
/// un-panned camera basis; player-centered aim/projectile origins stay unchanged.
/// </summary>
public partial class Player
{
    private float _cameraBasePitchRadians;
    private float _cameraBaseYawRadians;
    private Vector2 _scopePanCurrentPixels;
    private Vector2 _scopePanTargetPixels;
    private Vector2 _scopePanAppliedPixels;
    private Vector2 _scopePanPointer;
    private bool _scopePanRightSuppressed;

    private bool _scopePanTestInputActive;
    private Vector2 _scopePanTestPointer;
    private bool _scopePanTestRightHeld;

    /// <summary>Vanilla Player.scope: scope accessory equipped AND held weapon uses Bullet/CandyCorn/Stake/Gel/Solution.</summary>
    public bool ScopeActive =>
        Equipment.HasScopeAccessory && VanillaScopeRules.HeldItemUsesScopeAmmo(Inventory.SelectedItem?.ItemId);

    public float ScopePanFactor
    {
        get
        {
            GetPanControlValues(out float panFactor, out _);
            return panFactor;
        }
    }

    public bool ScopePanNeedsMouseRight
    {
        get
        {
            GetPanControlValues(out _, out bool needsMouseRight);
            return needsMouseRight;
        }
    }

    public float ScopeSpawnAreaDivisor =>
        VanillaScopeRules.GetSpawnAreaDivisor(ScopeActive, Inventory.SelectedItem?.ItemId);

    public float ScopeSpawnHorizontalIncrease =>
        VanillaScopeRules.GetSpawnHorizontalIncrease(ScopeSpawnAreaDivisor);

    public float ScopeSpawnVerticalIncrease =>
        VanillaScopeRules.GetSpawnVerticalIncrease(ScopeSpawnAreaDivisor);

    public Vector2 ScopePanCurrentPixelsForTest => _scopePanCurrentPixels;
    public Vector2 ScopePanTargetPixelsForTest => _scopePanTargetPixels;
    public bool ScopePanInputActiveForTest => _scopePanInputActive;

    private bool _scopePanInputActive;

    /// <summary>Vanilla Player.GetPanControlValues.</summary>
    public void GetPanControlValues(out float panFactor, out bool needsMouseRight) =>
        VanillaScopeRules.GetPanControlValues(ScopeActive, Inventory.SelectedItem?.ItemId,
            out panFactor, out needsMouseRight);

    public float ScopePanYawRightRadiansForTest => ComputeScopePanAngles().X;
    public float ScopePanPitchDownRadiansForTest => ComputeScopePanAngles().Y;

    private void InitializeScopePanCamera()
    {
        if (_camera3D == null) return;
        _cameraBasePitchRadians = _camera3D.Rotation.X;
        _cameraBaseYawRadians = _camera3D.Rotation.Y;
        _scopePanCurrentPixels = Vector2.Zero;
        _scopePanTargetPixels = Vector2.Zero;
        _scopePanPointer = Vector2.Zero;
        _scopePanRightSuppressed = false;
        ApplyScopePanCameraPose();
    }

    private void SetCameraBasePitchDegrees(float degrees)
    {
        _cameraBasePitchRadians = Mathf.DegToRad(degrees);
        ApplyScopePanCameraPose();
    }

    private void RotateCameraBaseYawRadians(float yawDelta)
    {
        _cameraBaseYawRadians += yawDelta;
        ApplyScopePanCameraPose();
    }

    private void RotateCameraBasePitchRadians(float pitchDelta)
    {
        _cameraBasePitchRadians = Mathf.Clamp(
            _cameraBasePitchRadians + pitchDelta,
            Mathf.DegToRad(-89f),
            Mathf.DegToRad(89f));
        ApplyScopePanCameraPose();
    }

    private float CameraBaseYawRadians => _cameraBaseYawRadians;

    private void ResetCameraBaseYaw()
    {
        _cameraBaseYawRadians = 0f;
        ApplyScopePanCameraPose();
    }

    private Vector2 ComputeScopePanAngles()
    {
        if (_camera3D == null) return Vector2.Zero;
        Vector2 viewportSize = GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero;
        float aspect = viewportSize.X > 1f && viewportSize.Y > 1f
            ? viewportSize.X / viewportSize.Y
            : VanillaScopeRules.ReferenceScreenWidth / VanillaScopeRules.ReferenceScreenHeight;
        float fovY = Mathf.DegToRad(_camera3D.Fov);
        float fovX = 2f * Mathf.Atan(Mathf.Tan(fovY * 0.5f) * aspect);
        float panFractionX = _scopePanCurrentPixels.X / VanillaScopeRules.PanReferenceHalfWidth;
        float panFractionY = _scopePanCurrentPixels.Y / VanillaScopeRules.PanReferenceHalfHeight;
        float yawRight = Mathf.Atan(panFractionX * Mathf.Tan(fovX * 0.5f));
        float pitchDown = Mathf.Atan(panFractionY * Mathf.Tan(fovY * 0.5f));
        return new Vector2(yawRight, pitchDown);
    }

    private void ApplyScopePanCameraPose()
    {
        if (_camera3D == null) return;
        var baseBasis = Basis.FromEuler(
            new Vector3(_cameraBasePitchRadians, _cameraBaseYawRadians, 0f));
        Vector2 angles = ComputeScopePanAngles();
        // Pointer right pans the view right (negative Godot Y rotation); pointer down
        // pans the view down (negative Godot X rotation).
        var panBasis = Basis.FromEuler(new Vector3(-angles.Y, -angles.X, 0f));
        _camera3D.Basis = baseBasis * panBasis;
        _scopePanAppliedPixels = _scopePanCurrentPixels;
    }

    private void UpdateScopePan(float delta)
    {
        GetPanControlValues(out float panFactor, out bool needsMouseRight);
        bool active = IsScopePanControlActive(panFactor, needsMouseRight, out bool usingTestInput);
        _scopePanInputActive = active;

        // Keep gameplay captured-mouse panning centered on every new right-hold;
        // Binoculars (needsMouseRight=false) retains its virtual pointer while held.
        if (panFactor <= 0f || (needsMouseRight && !active && !usingTestInput))
            _scopePanPointer = Vector2.Zero;

        Vector2 pointer = usingTestInput ? _scopePanTestPointer : _scopePanPointer;
        _scopePanTargetPixels = active
            ? pointer * new Vector2(VanillaScopeRules.PanReferenceHalfWidth,
                VanillaScopeRules.PanReferenceHalfHeight) * panFactor
            : Vector2.Zero;
        float maxStep = VanillaScopeRules.MaxPanSpeedPixelsPerSecond * Mathf.Max(0f, delta);
        _scopePanCurrentPixels = _scopePanCurrentPixels.MoveToward(_scopePanTargetPixels, maxStep);
        // With no pan applied, do not overwrite an externally posed camera (cutscenes,
        // tests calling camera.look_at, etc.): only touch the basis while panning in/out.
        if (_scopePanCurrentPixels != Vector2.Zero || _scopePanAppliedPixels != Vector2.Zero)
            ApplyScopePanCameraPose();
    }

    private bool IsScopePanControlActive(float panFactor, bool needsMouseRight, out bool usingTestInput)
    {
        usingTestInput = _scopePanTestInputActive;
        if (panFactor <= 0f || _camera3D == null) return false;
        if (!Enable || IsDead) return false;
        if (_mainGameUi != null && _mainGameUi.BlocksWorldInput) return false;
        if (usingTestInput)
            return !needsMouseRight || _scopePanTestRightHeld;
        if (needsMouseRight)
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Right) || _scopePanRightSuppressed)
                return false;
        }
        return true;
    }

    private bool IsScopePanCapturingMouse()
    {
        if (_scopePanTestInputActive) return false;
        if (_camera3D == null || !Enable || IsDead) return false;
        if (_mainGameUi != null && _mainGameUi.BlocksWorldInput) return false;
        GetPanControlValues(out float panFactor, out bool needsMouseRight);
        if (panFactor <= 0f) return false;
        if (needsMouseRight &&
            (!Input.IsMouseButtonPressed(MouseButton.Right) || _scopePanRightSuppressed))
            return false;
        return true;
    }

    private void AddScopePanPointerMotion(Vector2 relative)
    {
        var viewport = GetViewport();
        if (viewport == null) return;
        Vector2 size = viewport.GetVisibleRect().Size;
        if (size.X <= 1f || size.Y <= 1f) return;
        Vector2 half = size * 0.5f;
        _scopePanPointer += new Vector2(relative.X / half.X, relative.Y / half.Y);
        _scopePanPointer = new Vector2(
            Mathf.Clamp(_scopePanPointer.X, -1f, 1f),
            Mathf.Clamp(_scopePanPointer.Y, -1f, 1f));
    }

    /// <summary>Deterministic test hook: feed virtual pointer (-1..1 screen axes) and right-mouse state.</summary>
    public void SetScopePanTestInput(Vector2 pointer, bool rightHeld)
    {
        _scopePanTestInputActive = true;
        _scopePanTestPointer = new Vector2(
            Mathf.Clamp(pointer.X, -1f, 1f),
            Mathf.Clamp(pointer.Y, -1f, 1f));
        _scopePanTestRightHeld = rightHeld;
    }

    public void AdvanceScopePanForTest(Vector2 pointer, bool rightHeld, float seconds)
    {
        SetScopePanTestInput(pointer, rightHeld);
        UpdateScopePan(seconds);
    }

    public void ClearScopePanTestInput()
    {
        _scopePanTestInputActive = false;
        _scopePanTestPointer = Vector2.Zero;
        _scopePanTestRightHeld = false;
        _scopePanPointer = Vector2.Zero;
        _scopePanTargetPixels = Vector2.Zero;
        _scopePanCurrentPixels = Vector2.Zero;
        _scopePanRightSuppressed = false;
        _scopePanInputActive = false;
        ApplyScopePanCameraPose();
    }
}
