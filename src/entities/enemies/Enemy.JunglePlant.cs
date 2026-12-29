using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 43 Man Eater and NPC 56 Snatcher (NPC.cs SetDefaults aiStyle 13,
/// AI block at NPC.cs 19253-19370). Anchored noGravity/noTileCollide plants pull
/// their head toward the player up to a clamped reach and spring back to the
/// anchor. 1 px = 0.03125 world units, fixed 60 Hz ticks, X/Y/Z componentwise.
/// </summary>
public partial class Enemy
{
    public const float JunglePlantPixel = 0.03125f;
    public const float JunglePlantAccelPxPerTick = 0.035f;
    public const float JunglePlantRangeExtendPhase = 300f;
    public const float JunglePlantRangeResetPhase = 450f;
    public const float ManEaterBaseRangePx = 250f;
    public const float ManEaterGoodWorldRangePx = 350f;
    public const float SnatcherRangePx = 150f;
    public const float ManEaterMaxSpeed = 3f;
    public const float ManEaterGoodWorldMaxSpeed = 3.5f;
    public const float SnatcherMaxSpeed = 2f;

    public struct JunglePlantState
    {
        public float Phase;                // vanilla ai[2]
        public Vector3 VelocityPxPerTick;  // vanilla velocity in pixels/tick
    }

    private bool _junglePlantActive;
    private bool _manEater;
    private Vector3 _junglePlantAnchor;
    private JunglePlantState _junglePlantState;
    private float _junglePlantTickAccumulator;

    public bool IsJunglePlant => _junglePlantActive;
    public bool IsManEater => _manEater;
    public float JunglePlantPhase => _junglePlantState.Phase;
    public Vector3 JunglePlantVelocityPxPerTick => _junglePlantState.VelocityPxPerTick;

    private void ConfigureJunglePlant()
    {
        _junglePlantActive = true;
        _manEater = TypeId == "ManEater";
        _junglePlantAnchor = GlobalPosition;
        _junglePlantState = default;
        _junglePlantTickAccumulator = 0f;
        // EntityRegistry keeps IsFlying=false for the plant's grounded registry classification
        // (asserted by existing tests); noGravity is emulated by gravity compensation in the
        // custom _PhysicsProcess hook and noTileCollide by CollisionMask=0.
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float ClampJunglePlantVelocity(float value, float maxSpeed) =>
        Mathf.Clamp(value, -maxSpeed, maxSpeed);

    /// <summary>
    /// One fixed 60 Hz vanilla AI_013 tick. Offsets are center offsets from the
    /// anchor in vanilla pixels (target offset clamped to range before springing).
    /// </summary>
    internal static JunglePlantState StepJunglePlantState(JunglePlantState state,
        Vector3 currentOffsetPx, Vector3 targetOffsetPx, float baseRangePx, float maxSpeed)
    {
        float range = baseRangePx;
        state.Phase += 1f;
        if (state.Phase > JunglePlantRangeExtendPhase)
        {
            range *= 1.3f;
            if (state.Phase > JunglePlantRangeResetPhase)
                state.Phase = 0f;
        }

        Vector3 desired = targetOffsetPx;
        float distance = desired.Length();
        if (distance > range && distance > 0.0001f)
            desired *= range / distance;

        const float accel = JunglePlantAccelPxPerTick;
        if (currentOffsetPx.X < desired.X)
        {
            state.VelocityPxPerTick.X += accel;
            if (state.VelocityPxPerTick.X < 0f && desired.X > 0f)
                state.VelocityPxPerTick.X += accel * 1.5f;
        }
        else if (currentOffsetPx.X > desired.X)
        {
            state.VelocityPxPerTick.X -= accel;
            if (state.VelocityPxPerTick.X > 0f && desired.X < 0f)
                state.VelocityPxPerTick.X -= accel * 1.5f;
        }

        if (currentOffsetPx.Y < desired.Y)
        {
            state.VelocityPxPerTick.Y += accel;
            if (state.VelocityPxPerTick.Y < 0f && desired.Y > 0f)
                state.VelocityPxPerTick.Y += accel * 1.5f;
        }
        else if (currentOffsetPx.Y > desired.Y)
        {
            state.VelocityPxPerTick.Y -= accel;
            if (state.VelocityPxPerTick.Y > 0f && desired.Y < 0f)
                state.VelocityPxPerTick.Y -= accel * 1.5f;
        }

        if (currentOffsetPx.Z < desired.Z)
        {
            state.VelocityPxPerTick.Z += accel;
            if (state.VelocityPxPerTick.Z < 0f && desired.Z > 0f)
                state.VelocityPxPerTick.Z += accel * 1.5f;
        }
        else if (currentOffsetPx.Z > desired.Z)
        {
            state.VelocityPxPerTick.Z -= accel;
            if (state.VelocityPxPerTick.Z > 0f && desired.Z < 0f)
                state.VelocityPxPerTick.Z -= accel * 1.5f;
        }

        state.VelocityPxPerTick = new Vector3(
            ClampJunglePlantVelocity(state.VelocityPxPerTick.X, maxSpeed),
            ClampJunglePlantVelocity(state.VelocityPxPerTick.Y, maxSpeed),
            ClampJunglePlantVelocity(state.VelocityPxPerTick.Z, maxSpeed));
        return state;
    }

    private float JunglePlantBaseRange()
    {
        if (!_manEater) return SnatcherRangePx;
        return WorldPlan.GetGoodWorld ? ManEaterGoodWorldRangePx : ManEaterBaseRangePx;
    }

    private float JunglePlantMaxSpeed()
    {
        if (!_manEater) return SnatcherMaxSpeed;
        return WorldPlan.GetGoodWorld ? ManEaterGoodWorldMaxSpeed : ManEaterMaxSpeed;
    }

    private void TickJunglePlant(float dt)
    {
        if (!_junglePlantActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        _junglePlantTickAccumulator += dt * 60f;
        int steps = (int)_junglePlantTickAccumulator;
        if (steps <= 0) return;
        _junglePlantTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
            StepJunglePlantTick(target);
    }

    private void StepJunglePlantTick(Player target)
    {
        Vector3 anchorCenter = _junglePlantAnchor + Vector3.Up * 0.6f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 currentOffsetPx = (center - anchorCenter) / JunglePlantPixel;
        Vector3 targetOffsetPx = (targetCenter - anchorCenter) / JunglePlantPixel;
        _junglePlantState = StepJunglePlantState(_junglePlantState, currentOffsetPx, targetOffsetPx,
            JunglePlantBaseRange(), JunglePlantMaxSpeed());
        GlobalPosition += _junglePlantState.VelocityPxPerTick * JunglePlantPixel;
    }

    public void ResetJunglePlantForTest()
    {
        _junglePlantState = default;
        _junglePlantTickAccumulator = 0f;
    }

    public void SetJunglePlantPhaseForTest(float phase)
    {
        _junglePlantState.Phase = phase;
        _junglePlantTickAccumulator = 0f;
    }

    public void AdvanceJunglePlantForTest(int ticks)
    {
        if (!_junglePlantActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepJunglePlantTick(target);
        }
    }
}
