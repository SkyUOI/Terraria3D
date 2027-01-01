using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC 252 Parrot AI_005_EaterOfSouls generic branch
/// (NPC.cs SetDefaults 10053-10066; AI_005 42553-43107). Parrot is not in
/// the Hornet/Bee/Corruptor special sets and not in the wobble or tile-bounce
/// type lists, so it follows the generic flight core:
/// - target center/self center snapped to an 8 px grid (42698-42721).
/// - speed/accel 6 px / 0.1 px when a target exists and Collision.CanHit,
///   otherwise 2 px / 0.01 px (42626-42635).
/// - desired velocity = toward target scaled to max speed (dead/missing target:
///   direction*max/2 horizontal and +max/2 Godot Y-up, adapted from screen -Y).
/// - flag5 steering adds a second accel step when crossing zero toward target
///   on every component (42725, 42805-42825).
/// - no wobble, no daytime despawn (type 252 excluded at 43100), no wet or
///   bounce/dust branches (42924/42936/42962), generic rotation
///   Atan2(vy, vx) - pi/2 (42890-42892, Godot Y-up sign adapted).
/// 2D X/Y map to 3D X/Z horizontal and Godot Y-up.
/// </summary>
public partial class PirateEnemy
{
    public const float Ai005ParrotPixel = 0.03125f;
    public const float Ai005ParrotFastSpeedPx = 6f;
    public const float Ai005ParrotFastAccelPx = 0.1f;
    public const float Ai005ParrotSlowSpeedPx = 2f;
    public const float Ai005ParrotSlowAccelPx = 0.01f;
    public const float Ai005ParrotGridPx = 8f;

    public struct Ai005ParrotState
    {
        public float Phase;       // vanilla ai[0] (stays 0: no wobble for 252)
        public Vector3 VelocityPx;
        public int FacingSign;
        public int SpriteDirection;
        public float RotationRadians;
    }

    public struct Ai005ParrotContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 TargetCenterPx;
        public bool TargetAvailable;
        public bool TargetDead;
        public bool HasLineOfSight;
    }

    private bool _isParrotAi005;
    private Ai005ParrotState _parrotState;
    private float _parrotTickAccumulator;
    private Vector3 _parrotLastDisplayVelocity;

    public bool IsParrotAi005 => _isParrotAi005;
    public float ParrotAi005Phase => _parrotState.Phase;
    public Vector3 ParrotAi005VelocityPx => _parrotState.VelocityPx;
    public int ParrotAi005FacingSign => _parrotState.FacingSign;
    public int ParrotAi005SpriteDirection => _parrotState.SpriteDirection;
    public float ParrotAi005RotationRadians => _parrotState.RotationRadians;
    public int ParrotAi005Ticks { get; private set; }

    private static float Ai005ParrotRound8(float px) => (int)(px / Ai005ParrotGridPx) * Ai005ParrotGridPx;

    private static Vector3 Ai005ParrotRound8(Vector3 px) => new(
        Ai005ParrotRound8(px.X),
        Ai005ParrotRound8(px.Y),
        Ai005ParrotRound8(px.Z));

    private static float Ai005ParrotSteer(float current, float desired, float accel)
    {
        if (current < desired)
        {
            current += accel;
            if (current < 0f && desired > 0f)
                current += accel;
        }
        else if (current > desired)
        {
            current -= accel;
            if (current > 0f && desired < 0f)
                current -= accel;
        }
        return current;
    }

    /// <summary>One fixed 60 Hz AI_005 generic tick for Parrot 252.</summary>
    public static Ai005ParrotState StepAi005ParrotState(Ai005ParrotState state,
        in Ai005ParrotContext ctx)
    {
        if (state.FacingSign == 0) state.FacingSign = 1;
        if (state.SpriteDirection == 0) state.SpriteDirection = state.FacingSign;
        if (ctx.TargetAvailable && !ctx.TargetDead)
            state.FacingSign = ctx.TargetCenterPx.X < ctx.SelfCenterPx.X ? -1 : 1;

        bool fast = ctx.TargetAvailable && ctx.HasLineOfSight;
        float maxSpeed = fast ? Ai005ParrotFastSpeedPx : Ai005ParrotSlowSpeedPx;
        float accel = fast ? Ai005ParrotFastAccelPx : Ai005ParrotSlowAccelPx;

        Vector3 snappedSelf = Ai005ParrotRound8(ctx.SelfCenterPx);
        Vector3 snappedTarget = Ai005ParrotRound8(ctx.TargetCenterPx);
        Vector3 desired;
        if (!ctx.TargetAvailable || ctx.TargetDead)
        {
            // Vanilla flag path: direction*num/2, num5=-num/2 screen (up) ->
            // Godot Y-up +num/2.
            desired = new Vector3(state.FacingSign * maxSpeed * 0.5f,
                maxSpeed * 0.5f, 0f);
        }
        else
        {
            Vector3 delta = snappedTarget - snappedSelf;
            float distance = delta.Length();
            if (distance <= 0.0001f)
                desired = state.VelocityPx;
            else
                desired = delta / distance * maxSpeed;
        }

        // flag5=true for type 252: extra acceleration while crossing zero.
        state.VelocityPx.X = Ai005ParrotSteer(state.VelocityPx.X, desired.X, accel);
        state.VelocityPx.Y = Ai005ParrotSteer(state.VelocityPx.Y, desired.Y, accel);
        state.VelocityPx.Z = Ai005ParrotSteer(state.VelocityPx.Z, desired.Z, accel);

        // Generic rotation else branch 42890-42892; screen Y is -Godot Y.
        // Avoid negative zero so Atan2(0, -X) yields +pi like vanilla.
        float screenVy = state.VelocityPx.Y == 0f ? 0f : -state.VelocityPx.Y;
        state.RotationRadians = Mathf.Atan2(screenVy,
            state.VelocityPx.X) - Mathf.Pi * 0.5f;
        if (Mathf.Abs(state.VelocityPx.X) > 0.0001f)
            state.SpriteDirection = state.VelocityPx.X > 0f ? 1 : -1;
        return state;
    }

    private void InitializeParrotAi005Runtime()
    {
        _isParrotAi005 = NpcId == 252;
        if (!_isParrotAi005) return;
        _parrotState = new Ai005ParrotState
        {
            Phase = 0f,
            VelocityPx = Vector3.Zero,
            FacingSign = 1,
            SpriteDirection = 1,
            RotationRadians = 0f,
        };
        _parrotTickAccumulator = 0f;
        _parrotLastDisplayVelocity = Vector3.Zero;
        ParrotAi005Ticks = 0;
    }

    private void FoldParrotAi005Knockback()
    {
        float scale = Ai005ParrotPixel * 60f;
        Vector3 added = Velocity - _parrotLastDisplayVelocity;
        _parrotState.VelocityPx += added / scale;
        _parrotLastDisplayVelocity = Vector3.Zero;
        Velocity = Vector3.Zero;
    }

    private bool ParrotCanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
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

    private void TickParrotAi005(float dt)
    {
        if (!_isParrotAi005 || IsDead || dt <= 0f) return;
        _parrotTickAccumulator += dt * 60f;
        int steps = (int)_parrotTickAccumulator;
        if (steps <= 0) return;
        _parrotTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepParrotAi005RuntimeTick();
        }
    }

    private void StepParrotAi005RuntimeTick()
    {
        var target = _target as Node3D;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) &&
            target.IsInsideTree();
        bool targetDead = target is Player { IsDead: true };
        if (!targetAvailable) targetDead = true;
        Vector3 targetCenterWorld = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition + Vector3.Up * 0.85f;
        bool los = false;
        if (targetAvailable && !targetDead)
            los = ParrotCanHit(GlobalPosition, targetCenterWorld);
        var ctx = new Ai005ParrotContext
        {
            SelfCenterPx = GlobalPosition / Ai005ParrotPixel,
            TargetCenterPx = targetCenterWorld / Ai005ParrotPixel,
            TargetAvailable = targetAvailable,
            TargetDead = targetDead,
            HasLineOfSight = los,
        };
        _parrotState = StepAi005ParrotState(_parrotState, ctx);
        ParrotAi005Ticks++;
        Vector3 motion = _parrotState.VelocityPx * Ai005ParrotPixel;
        if (motion.LengthSquared() > 0.0000000001f)
        {
            if (CollisionMask != 0)
            {
                var collision = MoveAndCollide(motion);
                if (collision != null)
                {
                    Vector3 normal = collision.GetNormal();
                    if (normal.Y > 0.5f && _parrotState.VelocityPx.Y < 0f)
                        _parrotState.VelocityPx.Y = 0f;
                    else if (normal.Y < -0.5f && _parrotState.VelocityPx.Y > 0f)
                        _parrotState.VelocityPx.Y = 0f;
                    Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                    if (flatNormal.LengthSquared() > 0.01f)
                    {
                        flatNormal = flatNormal.Normalized();
                        float into = _parrotState.VelocityPx.Dot(flatNormal);
                        if (into < 0f)
                            _parrotState.VelocityPx -= flatNormal * into;
                    }
                }
            }
            else
            {
                GlobalPosition += motion;
            }
        }
        Velocity = _parrotState.VelocityPx * Ai005ParrotPixel * 60f;
        _parrotLastDisplayVelocity = Velocity;
    }

    public void RefreshParrotAi005TargetForTest()
    {
        _retargetTimer = 1f;
        RefreshTarget();
    }

    public void ResetParrotAi005StateForTest()
    {
        _parrotState = new Ai005ParrotState
        {
            Phase = 0f,
            VelocityPx = Vector3.Zero,
            FacingSign = 1,
            SpriteDirection = 1,
            RotationRadians = 0f,
        };
        _parrotTickAccumulator = 0f;
        _parrotLastDisplayVelocity = Vector3.Zero;
        ParrotAi005Ticks = 0;
        Velocity = Vector3.Zero;
    }

    public void SetParrotAi005VelocityForTest(Vector3 velocityPx) =>
        _parrotState.VelocityPx = velocityPx;

    public void SetParrotAi005FacingForTest(int facingSign)
    {
        _parrotState.FacingSign = facingSign < 0 ? -1 : 1;
        _parrotState.SpriteDirection = _parrotState.FacingSign;
    }

    public void SetParrotAi005TargetForTest(Node3D? target) => _target = target;

    public void AdvanceParrotAi005ForTest(int ticks)
    {
        if (!_isParrotAi005 || IsDead) return;
        for (int i = 0; i < ticks && !IsDead; i++)
            StepParrotAi005RuntimeTick();
    }
}
