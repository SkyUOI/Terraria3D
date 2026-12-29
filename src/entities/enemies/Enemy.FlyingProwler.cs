using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 224 Flying Fish, 509 Giant Flying Antlion and 581 Flying Antlion
/// (NPC.cs SetDefaults and aiStyle 44 block 25984-26193). noGravity tile-colliding
/// flyers: ai[0] hover timer resets to 90 when the target is invalid/dead, the
/// player is wet, or line of sight exists, otherwise counts down to 0; at 0 it
/// retreats (maxX*0.8, accelX*0.7, horizontal direction follows velocity,
/// vertical target center + directionY*1000). Horizontal acceleration runs only
/// beyond the deadzone (30 px fish, 40 px antlions); vertical steering uses
/// double accel while moving opposite, clamped to maxY; distances beyond
/// maxDistance shift the vertical target upward; wet gives +0.5 up lift (damp
/// downward 0.95) capped 4; antlions rotate with vx*0.1 and push same-type
/// neighbors apart by 0.05; collisions bounce to 1 px/tick along the normal.
/// </summary>
public partial class Enemy
{
    public enum FlyingProwlerArchetype
    {
        None,
        FlyingFish,
        FlyingAntlion,
        GiantFlyingAntlion,
    }

    public readonly record struct FlyingProwlerSpec(
        float AccelX,
        float AccelY,
        float MaxX,
        float MaxY,
        float HorizontalDeadzonePx,
        float MaxDistancePx,
        float SeparationWidthPx,
        bool RotatesWithVx);

    public struct FlyingProwlerState
    {
        public Vector3 VelocityPx;      // Godot X/Y-up/Z pixels per tick
        public float Timer;             // vanilla ai[0] (0..90)
        public int DirectionX;          // vanilla direction (±1)
        public int DirectionY;          // vanilla directionY (-1 up, +1 down)
        public float RotationRadians;
    }

    public const float FlyingProwlerPixel = 0.03125f;
    public const float FlyingProwlerTimerMax = 90f;
    public const float FlyingProwlerHiddenMaxXScale = 0.8f;
    public const float FlyingProwlerHiddenAccelScale = 0.7f;
    public const float FlyingProwlerWetDamp = 0.95f;
    public const float FlyingProwlerWetLiftPx = 0.5f;
    public const float FlyingProwlerWetMaxRisePx = 4f;
    public const float FlyingProwlerSeparationPushPx = 0.05f;

    private bool _flyingProwlerActive;
    private FlyingProwlerArchetype _flyingProwlerKind;
    private FlyingProwlerSpec _flyingProwlerSpec;
    private FlyingProwlerState _flyingProwlerState;
    private float _flyingProwlerTickAccumulator;

    public bool IsFlyingProwler => _flyingProwlerActive;
    public FlyingProwlerArchetype FlyingProwlerKind => _flyingProwlerKind;
    public float FlyingProwlerTimer => _flyingProwlerState.Timer;
    public Vector3 FlyingProwlerVelocityPx => _flyingProwlerState.VelocityPx;
    public int FlyingProwlerDirectionX => _flyingProwlerState.DirectionX;
    public int FlyingProwlerDirectionY => _flyingProwlerState.DirectionY;
    public float FlyingProwlerRotationRadians => _flyingProwlerState.RotationRadians;

    public static FlyingProwlerSpec GetFlyingProwlerSpec(FlyingProwlerArchetype kind) => kind switch
    {
        FlyingProwlerArchetype.FlyingFish => new(0.05f, 0.01f, 3f, 1f, 30f, 100f, 0f, false),
        FlyingProwlerArchetype.FlyingAntlion => new(0.06f, 0.02f, 4f, 2f, 40f, 150f, 30f, true),
        FlyingProwlerArchetype.GiantFlyingAntlion => new(0.08f, 0.03f, 4.5f, 2f, 40f, 150f, 40f, true),
        _ => default,
    };

    private void ConfigureFlyingProwler()
    {
        _flyingProwlerKind = TypeId switch
        {
            "FlyingFish" => FlyingProwlerArchetype.FlyingFish,
            "FlyingAntlion" => FlyingProwlerArchetype.FlyingAntlion,
            "GiantFlyingAntlion" => FlyingProwlerArchetype.GiantFlyingAntlion,
            _ => FlyingProwlerArchetype.None,
        };
        _flyingProwlerActive = _flyingProwlerKind != FlyingProwlerArchetype.None;
        if (!_flyingProwlerActive) return;
        _flyingProwlerSpec = GetFlyingProwlerSpec(_flyingProwlerKind);
        _flyingProwlerState = new FlyingProwlerState { DirectionX = 1, DirectionY = 1 };
        _flyingProwlerTickAccumulator = 0f;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_044 flight tick for Flying Fish / Flying Antlions.</summary>
    public static FlyingProwlerState StepFlyingProwlerState(FlyingProwlerState state,
        Vector3 toTargetPx, FlyingProwlerSpec spec, bool wet, bool playerWet, bool canHit,
        bool targetDeadOrInvalid)
    {
        bool resetTimer = targetDeadOrInvalid || playerWet || canHit;
        bool targetCalled = resetTimer || state.Timer > 0f;
        if (resetTimer)
            state.Timer = FlyingProwlerTimerMax;
        else if (state.Timer > 0f)
            state.Timer -= 1f;
        if (targetCalled)
        {
            state.DirectionX = toTargetPx.X >= 0f ? 1 : -1;
            state.DirectionY = toTargetPx.Y > 0f ? -1 : 1;
        }
        bool hidden = state.Timer <= 0f;
        if (hidden)
        {
            if (state.VelocityPx.X < 0f) state.DirectionX = -1;
            else if (state.VelocityPx.X > 0f || state.DirectionX == 0) state.DirectionX = 1;
        }

        float accelX = spec.AccelX;
        float maxX = spec.MaxX;
        Vector3 targetHorizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        float horizontalDistance = targetHorizontal.Length();
        Vector3 desiredDir;
        if (hidden)
        {
            maxX *= FlyingProwlerHiddenMaxXScale;
            accelX *= FlyingProwlerHiddenAccelScale;
            Vector3 currentHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            desiredDir = currentHorizontal.LengthSquared() > 0.0001f
                ? currentHorizontal.Normalized()
                : new Vector3(state.DirectionX, 0f, 0f);
        }
        else
        {
            desiredDir = horizontalDistance > 0.0001f
                ? targetHorizontal / horizontalDistance
                : new Vector3(state.DirectionX, 0f, 0f);
            state.DirectionX = desiredDir.X >= 0f ? 1 : -1;
        }

        if (horizontalDistance > spec.HorizontalDeadzonePx)
        {
            float along = state.VelocityPx.X * desiredDir.X + state.VelocityPx.Z * desiredDir.Z;
            if (along < maxX)
            {
                along += accelX;
                if (along < -maxX)
                    along += accelX;
                else if (along < 0f)
                    along += accelX * 0.5f;
                if (along > maxX)
                    along = maxX;
            }
            state.VelocityPx.X = desiredDir.X * along;
            state.VelocityPx.Z = desiredDir.Z * along;
        }

        float targetDeltaY = hidden
            ? -state.DirectionY * 1000f
            : toTargetPx.Y;
        if (horizontalDistance > spec.MaxDistancePx)
            targetDeltaY += spec.MaxDistancePx * 0.5f;
        if (targetDeltaY < 0f)
        {
            state.VelocityPx.Y -= spec.AccelY;
            if (state.VelocityPx.Y > 0f)
                state.VelocityPx.Y -= spec.AccelY;
        }
        else
        {
            state.VelocityPx.Y += spec.AccelY;
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y += spec.AccelY;
        }
        if (state.VelocityPx.Y < -spec.MaxY) state.VelocityPx.Y = -spec.MaxY;
        if (state.VelocityPx.Y > spec.MaxY) state.VelocityPx.Y = spec.MaxY;

        if (wet)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= FlyingProwlerWetDamp;
            state.VelocityPx.Y += FlyingProwlerWetLiftPx;
            if (state.VelocityPx.Y > FlyingProwlerWetMaxRisePx)
                state.VelocityPx.Y = FlyingProwlerWetMaxRisePx;
        }
        if (spec.RotatesWithVx)
            state.RotationRadians = state.VelocityPx.X * 0.1f;
        return state;
    }

    private bool FlyingProwlerInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    private bool FlyingProwlerPlayerInWater(Player target)
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(target.GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(target.GlobalPosition + Vector3.Up * 0.8f) == FluidType.Water;
    }

    private bool FlyingProwlerCanHit(Player target, Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void ApplyFlyingProwlerSeparation()
    {
        float widthPx = _flyingProwlerSpec.SeparationWidthPx;
        if (widthPx <= 0f) return;
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node == this || node is not Enemy other || !GodotObject.IsInstanceValid(other) ||
                other.IsDead || other.TypeId != TypeId)
                continue;
            Vector3 delta = GlobalPosition - other.GlobalPosition;
            float manhattanPx = (Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) + Mathf.Abs(delta.Z)) /
                FlyingProwlerPixel;
            if (manhattanPx >= widthPx) continue;
            const float push = FlyingProwlerSeparationPushPx;
            _flyingProwlerState.VelocityPx.X += delta.X < 0f ? -push : push;
            _flyingProwlerState.VelocityPx.Y += delta.Y > 0f ? push : -push;
            _flyingProwlerState.VelocityPx.Z += delta.Z < 0f ? -push : push;
        }
    }

    private void TickFlyingProwler(float dt)
    {
        if (!_flyingProwlerActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _flyingProwlerTickAccumulator += dt * 60f;
        int steps = (int)_flyingProwlerTickAccumulator;
        if (steps <= 0) return;
        _flyingProwlerTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFlyingProwlerTick(target);
        }
    }

    private void StepFlyingProwlerTick(Player target)
    {
        ApplyFlyingProwlerSeparation();
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / FlyingProwlerPixel;
        bool wet = FlyingProwlerInWater();
        bool playerWet = FlyingProwlerPlayerInWater(target);
        bool canHit = FlyingProwlerCanHit(target, GlobalPosition, targetCenter);
        _flyingProwlerState = StepFlyingProwlerState(_flyingProwlerState, toTargetPx,
            _flyingProwlerSpec, wet, playerWet, canHit, target.IsDead);

        Vector3 motion = _flyingProwlerState.VelocityPx * FlyingProwlerPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bouncedY = normal.Y > 0f ? 1f : -1f;
            _flyingProwlerState.VelocityPx.Y = bouncedY;
            _flyingProwlerState.DirectionY = bouncedY > 0f ? -1 : 1;
        }
        Vector3 normalXZ = new(normal.X, 0f, normal.Z);
        if (normalXZ.LengthSquared() > 0.01f)
        {
            normalXZ = normalXZ.Normalized();
            _flyingProwlerState.VelocityPx.X = normalXZ.X;
            _flyingProwlerState.VelocityPx.Z = normalXZ.Z;
            if (Mathf.Abs(normalXZ.X) > 0.1f)
                _flyingProwlerState.DirectionX = normalXZ.X >= 0f ? 1 : -1;
        }
    }

    public void ResetFlyingProwlerStateForTest()
    {
        _flyingProwlerState = new FlyingProwlerState { DirectionX = 1, DirectionY = 1 };
        _flyingProwlerTickAccumulator = 0f;
    }

    public void SetFlyingProwlerStateForTest(float timer, Vector3 velocityPx, int directionX,
        int directionY)
    {
        _flyingProwlerState.Timer = timer;
        _flyingProwlerState.VelocityPx = velocityPx;
        _flyingProwlerState.DirectionX = directionX;
        _flyingProwlerState.DirectionY = directionY;
    }

    public void AdvanceFlyingProwlerForTest(int ticks)
    {
        if (!_flyingProwlerActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepFlyingProwlerTick(target);
        }
    }
}
