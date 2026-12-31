using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 61 Vulture and NPC 301 Raven (NPC.cs SetDefaults aiStyle 17,
/// AI block 20337-20435).
/// Grounded ai[0]==0 with gravity until the player enters the 100 px expanded
/// trigger box or the vulture is damaged, then it takes off with velocity.Y -= 6
/// (Terraria Y-down handled here in Godot Y-up coordinates). Airborne flight uses
/// noGravity, accelerates horizontally toward the player up to 3 px/tick, hovers
/// above the player when farther than 50 px, bounces off terrain, and floats in water.
/// </summary>
public partial class Enemy
{
    public const float VulturePixel = 0.03125f;
    public const float VultureMaxHorizontalSpeed = 3f;
    public const float VultureMaxVerticalSpeed = 3f;
    public const float VultureTakeoffSpeed = 6f;
    public const float VultureFarDistancePx = 50f;
    public const float VultureFarHoverPx = 100f;
    public const float VulturePlayerTopHalfHeightPx = 21f;
    public const float VultureTriggerHalfWidthPx = 128f;  // 18 (w/2) + 100 + 10 (player w/2)
    public const float VultureTriggerHalfHeightPx = 139f; // 18 (h/2) + 100 + 21 (player h/2)
    public const float RavenTriggerHalfHeightPx = 134f;   // 13 (h/2) + 100 + 21 (player h/2)
    public const float VultureHorizontalStepPxPerTick = 0.1f;
    public const float VultureVerticalStepPxPerTick = 0.05f;
    public const float VultureVerticalDampingPxPerTick = 0.01f;
    public const float VultureWaterLiftPxPerTick = 0.5f;
    public const float VultureWaterMaxUpSpeed = 4f;
    public const float VultureDefaultGravityPxPerTickSq = 0.0871f;

    public struct VultureState
    {
        public bool Airborne;               // vanilla ai[0] >= 1
        public Vector3 VelocityPxPerTick;   // Godot axes (X/Z horizontal, Y up), vanilla pixels/tick
    }

    private bool _vultureActive;
    private VultureState _vultureState;
    private float _vultureTickAccumulator;
    private float _vultureTriggerHalfHeightPx = VultureTriggerHalfHeightPx;
    private bool _vultureDamaged;

    public bool IsVulture => _vultureActive;
    public bool VultureAirborne => _vultureState.Airborne;
    public Vector3 VultureVelocityPxPerTick => _vultureState.VelocityPxPerTick;
    public float VultureTriggerHalfHeight => _vultureTriggerHalfHeightPx;

    public static float ResolveVultureTriggerHalfHeightPx(string? typeId) =>
        typeId == "Raven" ? RavenTriggerHalfHeightPx : VultureTriggerHalfHeightPx;

    public static bool IsVulturePlayerInTriggerBoxPx(Vector3 deltaPx,
        float halfHeightPx, float halfWidthPx = VultureTriggerHalfWidthPx) =>
        Mathf.Abs(deltaPx.X) <= halfWidthPx &&
        Mathf.Abs(deltaPx.Z) <= halfWidthPx &&
        Mathf.Abs(deltaPx.Y) <= halfHeightPx;

    private void ConfigureVulture()
    {
        _vultureActive = true;
        _vultureTriggerHalfHeightPx = ResolveVultureTriggerHalfHeightPx(TypeId);
        _vultureState = default;
        _vultureTickAccumulator = 0f;
        _vultureDamaged = false;
        // Registry IsFlying stays true (vanilla vulture flies); grounded ai[0]==0 is
        // handled inside the custom AI rather than by Entity gravity.
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float AccelerateVultureHorizontal(float value, float target, float step)
    {
        if (value < target)
        {
            value += step;
            if (value < 0f && target > 0f)
                value += step * 0.5f;
        }
        else if (value > target)
        {
            value -= step;
            if (value > 0f && target < 0f)
                value -= step * 0.5f;
        }
        return value;
    }

    private static void ApplyVultureWater(ref VultureState state)
    {
        // Terraria Y-down velocity.Y > 0 is downward; Godot downward is Y < 0.
        if (state.VelocityPxPerTick.Y < 0f)
            state.VelocityPxPerTick.Y *= 0.95f;
        state.VelocityPxPerTick.Y += VultureWaterLiftPxPerTick;
        if (state.VelocityPxPerTick.Y > VultureWaterMaxUpSpeed)
            state.VelocityPxPerTick.Y = VultureWaterMaxUpSpeed;
    }

    /// <summary>One fixed 60 Hz vanilla AI_017 tick in Godot Y-up pixel coordinates.</summary>
    internal static VultureState StepVultureState(VultureState state, Vector3 toTargetPx,
        bool playerInTriggerBox, bool damaged, bool wet, float gravityPxPerTickSq)
    {
        bool runFlight = state.Airborne;
        if (!state.Airborne)
        {
            bool launch = Mathf.Abs(state.VelocityPxPerTick.X) > 0.0001f ||
                Mathf.Abs(state.VelocityPxPerTick.Z) > 0.0001f ||
                state.VelocityPxPerTick.Y > 0f || state.VelocityPxPerTick.Y < -0.3f;
            if (launch)
            {
                state.Airborne = true;
                runFlight = false;
            }
            else if (playerInTriggerBox || damaged)
            {
                state.Airborne = true;
                state.VelocityPxPerTick.Y += VultureTakeoffSpeed;
                runFlight = false;
            }
            else
            {
                state.VelocityPxPerTick.Y -= gravityPxPerTickSq;
            }
        }

        if (runFlight)
        {
            Vector3 horizontalDelta = new(toTargetPx.X, 0f, toTargetPx.Z);
            float horizontalDistance = horizontalDelta.Length();
            Vector3 targetHVel = horizontalDistance > 0.0001f
                ? horizontalDelta / horizontalDistance * VultureMaxHorizontalSpeed
                : Vector3.Zero;
            state.VelocityPxPerTick.X = AccelerateVultureHorizontal(
                state.VelocityPxPerTick.X, targetHVel.X, VultureHorizontalStepPxPerTick);
            state.VelocityPxPerTick.Z = AccelerateVultureHorizontal(
                state.VelocityPxPerTick.Z, targetHVel.Z, VultureHorizontalStepPxPerTick);
            Vector3 horizontal = new(state.VelocityPxPerTick.X, 0f, state.VelocityPxPerTick.Z);
            if (horizontal.Length() > VultureMaxHorizontalSpeed)
            {
                horizontal = horizontal.Normalized() * VultureMaxHorizontalSpeed;
                state.VelocityPxPerTick.X = horizontal.X;
                state.VelocityPxPerTick.Z = horizontal.Z;
            }

            float hoverOffsetY = toTargetPx.Y + VulturePlayerTopHalfHeightPx;
            if (horizontalDistance > VultureFarDistancePx)
                hoverOffsetY += VultureFarHoverPx;

            if (hoverOffsetY < 0f)
            {
                // Vanilla position.Y < targetY (self is above target): push down.
                state.VelocityPxPerTick.Y -= VultureVerticalStepPxPerTick;
                if (state.VelocityPxPerTick.Y > 0f)
                    state.VelocityPxPerTick.Y -= VultureVerticalDampingPxPerTick;
            }
            else
            {
                state.VelocityPxPerTick.Y += VultureVerticalStepPxPerTick;
                if (state.VelocityPxPerTick.Y < 0f)
                    state.VelocityPxPerTick.Y += VultureVerticalDampingPxPerTick;
            }
            state.VelocityPxPerTick.Y = Mathf.Clamp(state.VelocityPxPerTick.Y,
                -VultureMaxVerticalSpeed, VultureMaxVerticalSpeed);
        }

        if (wet)
            ApplyVultureWater(ref state);
        return state;
    }

    private static float BounceVultureAxis(float value, float minSpeed)
    {
        float bounced = -value * 0.5f;
        if (bounced > 0f && bounced < minSpeed)
            bounced = minSpeed;
        else if (bounced < 0f && bounced > -minSpeed)
            bounced = -minSpeed;
        return bounced;
    }

    internal static VultureState BounceVultureState(VultureState state, Vector3 normal)
    {
        if (Mathf.Abs(normal.X) > 0.5f)
            state.VelocityPxPerTick.X = BounceVultureAxis(state.VelocityPxPerTick.X, 2f);
        if (Mathf.Abs(normal.Z) > 0.5f)
            state.VelocityPxPerTick.Z = BounceVultureAxis(state.VelocityPxPerTick.Z, 2f);
        if (Mathf.Abs(normal.Y) > 0.5f)
            state.VelocityPxPerTick.Y = BounceVultureAxis(state.VelocityPxPerTick.Y, 1f);
        return state;
    }

    private bool VultureInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    private bool VulturePlayerInTriggerBox(Player target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 playerCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 deltaPx = (playerCenter - selfCenter) / VulturePixel;
        return IsVulturePlayerInTriggerBoxPx(deltaPx,
            _vultureTriggerHalfHeightPx);
    }

    private void TickVulture(float dt)
    {
        if (!_vultureActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        _vultureTickAccumulator += dt * 60f;
        int steps = (int)_vultureTickAccumulator;
        if (steps <= 0) return;
        _vultureTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepVultureTick(target);
        }
    }

    private void StepVultureTick(Player target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 playerCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (playerCenter - selfCenter) / VulturePixel;
        bool inBox = VulturePlayerInTriggerBox(target);
        bool damaged = _vultureDamaged ||
            (Health != null && Health.CurrentHealth < Health.MaxHealth);
        bool wet = VultureInWater();
        float gravity = GetGravity().Y != 0f
            ? Mathf.Abs(GetGravity().Y) / (60f * 60f) / VulturePixel
            : VultureDefaultGravityPxPerTickSq;

        _vultureState = StepVultureState(_vultureState, toTargetPx, inBox, damaged, wet, gravity);
        if (_vultureState.Airborne)
            _vultureDamaged = false;

        Vector3 motion = _vultureState.VelocityPxPerTick * VulturePixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (_vultureState.Airborne)
            {
                _vultureState = BounceVultureState(_vultureState, normal);
            }
            else
            {
                if (Mathf.Abs(normal.X) > 0.5f) _vultureState.VelocityPxPerTick.X = 0f;
                if (Mathf.Abs(normal.Z) > 0.5f) _vultureState.VelocityPxPerTick.Z = 0f;
                if (Mathf.Abs(normal.Y) > 0.5f) _vultureState.VelocityPxPerTick.Y = 0f;
            }
        }
    }

    public void ResetVultureStateForTest()
    {
        _vultureState = default;
        _vultureTickAccumulator = 0f;
        _vultureDamaged = false;
    }

    public void SetVultureAirborneForTest(bool airborne)
    {
        _vultureState.Airborne = airborne;
        _vultureTickAccumulator = 0f;
    }

    public void SetVultureVelocityForTest(Vector3 velocityPxPerTick) =>
        _vultureState.VelocityPxPerTick = velocityPxPerTick;

    public void AdvanceVultureForTest(int ticks)
    {
        if (!_vultureActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepVultureTick(target);
        }
    }
}
