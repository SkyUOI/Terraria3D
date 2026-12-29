using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 261 Fungi Spore and NPC 265 Spore (NPC.cs aiStyle 50, block 26643-26693).
/// Gravity +0.02 px/tick downward, upward damping when the player is >100 px below,
/// downward speed cap 1 px/tick, horizontal steering to the player with 0.1 px/tick
/// acceleration (+0.1 Expert/Master), 0.98 counter-steer damping, and >5 px/tick *0.97
/// speed cap. NPC 261 collides with tiles and dies on contact (noTileCollide=false);
/// NPC 265 ignores tiles. Terraria Y-down is mapped to Godot Y-up.
/// </summary>
public partial class Enemy
{
    public const float FungalSporePixel = 0.03125f;
    public const float FungalSporeGravityPxPerTick = 0.02f;
    public const float FungalSporeDampMultiplier = 0.95f;
    public const float FungalSporeMaxDownSpeedPxPerTick = 1f;
    public const float FungalSporeSteerAccelPxPerTick = 0.1f;
    public const float FungalSporeCounterDamp = 0.98f;
    public const float FungalSporeMaxSteerSpeedPxPerTick = 5f;
    public const float FungalSporeOverSpeedDamp = 0.97f;
    public const float FungiSporeTileHalfWidthPx = 16f; // 6 (w/2) + 10 (player w/2)
    public const float SporeTileHalfWidthPx = 19f;      // 9 (w/2) + 10 (player w/2)

    public struct FungalSporeState
    {
        public Vector3 VelocityPxPerTick; // Godot axes (X/Z horizontal, Y up), pixels/tick
    }

    private bool _fungalSporeActive;
    private bool _fungalSporeCollidesTiles;
    private FungalSporeState _fungalSporeState;
    private float _fungalSporeTickAccumulator;

    public bool IsFungalSpore => _fungalSporeActive;
    public bool FungalSporeCollidesTiles => _fungalSporeCollidesTiles;
    public Vector3 FungalSporeVelocityPxPerTick => _fungalSporeState.VelocityPxPerTick;
    public int FungalSporeTileHits { get; private set; }

    private void ConfigureFungalSpore()
    {
        _fungalSporeActive = true;
        _fungalSporeCollidesTiles = TypeId == "FungiSpore";
        _fungalSporeState = default;
        _fungalSporeTickAccumulator = 0f;
        FungalSporeTileHits = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SteerFungalSporeAxis(float velocity, float deltaPx, float thresholdPx, bool expert)
    {
        if (deltaPx > thresholdPx)
        {
            if (velocity < 0f) velocity *= FungalSporeCounterDamp;
            if (expert && velocity < 0f) velocity *= FungalSporeCounterDamp;
            velocity += FungalSporeSteerAccelPxPerTick;
            if (expert) velocity += FungalSporeSteerAccelPxPerTick;
        }
        else if (deltaPx < -thresholdPx)
        {
            if (velocity > 0f) velocity *= FungalSporeCounterDamp;
            if (expert && velocity > 0f) velocity *= FungalSporeCounterDamp;
            velocity -= FungalSporeSteerAccelPxPerTick;
            if (expert) velocity -= FungalSporeSteerAccelPxPerTick;
        }
        if (Mathf.Abs(velocity) > FungalSporeMaxSteerSpeedPxPerTick)
            velocity *= FungalSporeOverSpeedDamp;
        return velocity;
    }

    internal static FungalSporeState StepFungalSporeState(FungalSporeState state,
        Vector3 toTargetPx, bool expert, float steeringThresholdPx)
    {
        state.VelocityPxPerTick.Y -= FungalSporeGravityPxPerTick;
        // Vanilla velocity.Y < 0 is moving up in Terraria; Godot moving up is +Y.
        if (state.VelocityPxPerTick.Y > 0f && toTargetPx.Y < -100f)
            state.VelocityPxPerTick.Y *= FungalSporeDampMultiplier;
        if (state.VelocityPxPerTick.Y < -FungalSporeMaxDownSpeedPxPerTick)
            state.VelocityPxPerTick.Y = -FungalSporeMaxDownSpeedPxPerTick;

        state.VelocityPxPerTick.X = SteerFungalSporeAxis(
            state.VelocityPxPerTick.X, toTargetPx.X, steeringThresholdPx, expert);
        state.VelocityPxPerTick.Z = SteerFungalSporeAxis(
            state.VelocityPxPerTick.Z, toTargetPx.Z, steeringThresholdPx, expert);
        return state;
    }

    private void TickFungalSpore(float dt)
    {
        if (!_fungalSporeActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        _fungalSporeTickAccumulator += dt * 60f;
        int steps = (int)_fungalSporeTickAccumulator;
        if (steps <= 0) return;
        _fungalSporeTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFungalSporeTick(target);
        }
    }

    private void StepFungalSporeTick(Player target)
    {
        bool expert = Player?.MainScene?.IsExpertOrMaster == true;
        Vector3 selfCenter = GlobalPosition + Vector3.Up * 0.5f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - selfCenter) / FungalSporePixel;
        float threshold = _fungalSporeCollidesTiles ? FungiSporeTileHalfWidthPx : SporeTileHalfWidthPx;
        _fungalSporeState = StepFungalSporeState(_fungalSporeState, toTargetPx, expert, threshold);

        Vector3 motion = _fungalSporeState.VelocityPxPerTick * FungalSporePixel;
        if (_fungalSporeCollidesTiles)
        {
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                FungalSporeTileHits++;
                Health?.Kill();
            }
        }
        else
        {
            GlobalPosition += motion;
        }
    }

    public void ResetFungalSporeStateForTest()
    {
        _fungalSporeState = default;
        _fungalSporeTickAccumulator = 0f;
    }

    public void SetFungalSporeVelocityPxPerTick(Vector3 velocityPxPerTick) =>
        _fungalSporeState.VelocityPxPerTick = velocityPxPerTick;

    public void AdvanceFungalSporeForTest(int ticks)
    {
        if (!_fungalSporeActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepFungalSporeTick(target);
        }
    }
}
