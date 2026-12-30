using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 405 StardustCellBig (Star Cell), 421 NebulaHeadcrab (Brain
/// Suckler) and 467 DeadlySphere use AI_085 (Terraria 1.4.6.2 NPC.cs 31195-31430).
/// noGravity, normally tile-colliding six-state machine:
/// 0: if line of sight to player center -> state 1; else if adjusted target
///    distance (player center raised height/4) > 800 px -> state 2; else try
///    an L-shaped waypoint path (horizontal-aligned or vertical-aligned point)
///    to state 3; fallback localAI[0]=0, velocity += adjusted dir * 0.5, state 4.
/// 1: face spin += direction * 0.3; target vector uses player center (or player
///    top for NebulaHeadcrab); speed 5.5 (8 Star Cell) + dist/100; velocity
///    lerp /50 toward it; lose LOS -> state 0. NebulaHeadcrab within 40 px and
///    no other attached same-type NPC -> state 5 attach.
/// 2: rotation = velocity.X * 0.1; noTileCollide; speed 3 (6 Star Cell) lerp
///    /3; within 600 px and not inside solid -> state 0.
/// 3: rotation = velocity.X * 0.1; waypoint pursuit speed 2 (3 Star Cell) lerp
///    /3; collision -> state 4; within speed / >800 px / LOS -> state 0.
/// 4: rotation = velocity.X * 0.1; collision bounce * -0.8 on collided axis;
///    zero velocity -> adjusted target dir * 0.1; speed 2 (3 Star Cell) lerp
///    /20; ai[1]++ >180 -> state 0; LOS -> state 0; localAI[0]>=5 and expanded
///    box not solid -> reset localAI[0] and try horizontal/vertical waypoint
///    path checks from self and player -> state 3.
/// 5: attach to player top + facing*4px, velocity zero; invalid/dead player
///    -> state 0.
/// Type 405/421 same-type separation within 44 px adds +-0.05 on axes per
/// other NPC; 405 rotation = 0; 421 rotation = velocity.X*0.1 and hide when
/// state 5. DeadlySphere has no separation/hide branch.
/// 2D X maps to the 3D X/Z horizontal plane, Y maps to Godot Y-up.
/// </summary>
public partial class Enemy
{
    public enum Ai085Kind
    {
        None,
        StardustCellBig,
        NebulaHeadcrab,
        DeadlySphere,
    }

    public struct Ai085State
    {
        public float Ai0;
        public float Ai1;
        public float LocalAi0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 WaypointPx;
        public int Direction;
        public float Rotation;
        public bool Hide;
        public bool Attached;
        public bool NoTileCollide;
    }

    public struct Ai085StepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 TargetCenterPx;
        public Vector3 TargetTopPx;
        public bool TargetAvailable;
        public bool TargetDead;
        public bool CanHitTarget;
        public bool CanHitAlignHorizontal;
        public bool CanHitAlignVertical;
        public bool CanHitVerticalToTarget;
        public bool CanHitPlayerToAlignHorizontal;
        public bool CanHitPlayerToAlignVertical;
        public bool SolidAtSelf;
        public bool SolidExpanded;
        public bool CollidedX;
        public bool CollidedY;
        public bool CollidedZ;
        public bool OtherHeadcrabAttached;
        public int PlayerFacingSign;
        public Vector3 SeparationPushPx;
    }

    public const float Ai085Pixel = 0.03125f;
    public const float Ai085PlayerQuarterHeightPx = 10.5f; // vanilla player height 42 / 4
    public const float Ai085FallbackBoostPx = 0.5f;
    public const float Ai085TurnRateDenominator = 50f;
    public const float Ai085BaseChaseSpeedPx = 5.5f;
    public const float Ai085StardustChaseSpeedPx = 8f;
    public const float Ai085State2SpeedBasePx = 3f;
    public const float Ai085State2SpeedStardustPx = 6f;
    public const float Ai085State3SpeedBasePx = 2f;
    public const float Ai085State3SpeedStardustPx = 3f;
    public const float Ai085State4SpeedBasePx = 2f;
    public const float Ai085State4SpeedStardustPx = 3f;
    public const float Ai085State4LerpDenominator = 20f;
    public const float Ai085State4TimeoutTicks = 180f;
    public const float Ai085State4WaypointProbeInterval = 5f;
    public const float Ai085CollisionBounce = -0.8f;
    public const float Ai085State2ReturnDistancePx = 600f;
    public const float Ai085FarDistancePx = 800f;
    public const float Ai085AttachRangePx = 40f;
    public const float Ai085AttachOffsetPx = 4f;
    public const float Ai085MinWaypointDistancePx = 8f;
    public const float Ai085SeparationRangePx = 44f;
    public const float Ai085SeparationPushPx = 0.05f;
    public const float Ai085StardustWidthPx = 44f;
    public const float Ai085StardustHeightPx = 44f;
    public const float Ai085HeadcrabWidthPx = 44f;
    public const float Ai085HeadcrabHeightPx = 44f;
    public const float Ai085DeadlySphereWidthPx = 22f;
    public const float Ai085DeadlySphereHeightPx = 22f;

    private bool _ai085Active;
    private Ai085Kind _ai085Kind;
    private Ai085State _ai085State;
    private float _ai085TickAccumulator;
    private bool _ai085CollidedX;
    private bool _ai085CollidedY;
    private bool _ai085CollidedZ;

    public bool IsAi085 => _ai085Active;
    public bool IsAi085DeadlySphere => _ai085Kind == Ai085Kind.DeadlySphere;
    public Ai085Kind Ai085KindValue => _ai085Kind;
    public Ai085State Ai085Snapshot => _ai085State;
    public float Ai085Ai0 => _ai085State.Ai0;
    public float Ai085Ai1 => _ai085State.Ai1;
    public float Ai085LocalAi0 => _ai085State.LocalAi0;
    public Vector3 Ai085VelocityPx => _ai085State.VelocityPx;
    public float Ai085RotationRadians => _ai085State.Rotation;
    public bool Ai085Hide => _ai085State.Hide;
    public bool Ai085Attached => _ai085State.Attached;
    public int Ai085Steps { get; private set; }

    private void ConfigureAi085()
    {
        _ai085Kind = TypeId == "DeadlySphere" ? Ai085Kind.DeadlySphere : Ai085Kind.None;
        _ai085Active = _ai085Kind != Ai085Kind.None;
        if (!_ai085Active) return;
        _ai085State = new Ai085State { Direction = 1 };
        _ai085TickAccumulator = 0f;
        _ai085CollidedX = false;
        _ai085CollidedY = false;
        _ai085CollidedZ = false;
        Ai085Steps = 0;
        IsFlying = true;
        CollisionMask = 1;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float Ai085ChaseSpeed(Ai085Kind kind) =>
        kind == Ai085Kind.StardustCellBig ? Ai085StardustChaseSpeedPx : Ai085BaseChaseSpeedPx;

    private static float Ai085State2Speed(Ai085Kind kind) =>
        kind == Ai085Kind.StardustCellBig ? Ai085State2SpeedStardustPx : Ai085State2SpeedBasePx;

    private static float Ai085State3Speed(Ai085Kind kind) =>
        kind == Ai085Kind.StardustCellBig ? Ai085State3SpeedStardustPx : Ai085State3SpeedBasePx;

    private static float Ai085State4Speed(Ai085Kind kind) =>
        kind == Ai085Kind.StardustCellBig ? Ai085State4SpeedStardustPx : Ai085State4SpeedBasePx;

    /// <summary>One fixed 60 Hz AI_085 tick shared by Star Cell/NebulaHeadcrab/DeadlySphere (pure).</summary>
    public static Ai085State StepAi085State(Ai085State state, Ai085Kind kind,
        Ai085StepContext ctx)
    {
        state.NoTileCollide = false;
        state.Attached = false;
        if (kind == Ai085Kind.None) return state;
        if (state.Direction == 0) state.Direction = 1;
        if (ctx.TargetAvailable && !ctx.TargetDead)
            state.Direction = ctx.TargetCenterPx.X < ctx.SelfCenterPx.X ? -1 : 1;

        if (state.Ai0 == 0f)
        {
            if (ctx.CanHitTarget)
            {
                state.Ai0 = 1f;
            }
            else if (ctx.TargetAvailable && !ctx.TargetDead)
            {
                Vector3 adjusted = ctx.TargetCenterPx - ctx.SelfCenterPx;
                adjusted.Y += Ai085PlayerQuarterHeightPx;
                float distance = adjusted.Length();
                if (distance > Ai085FarDistancePx)
                {
                    state.Ai0 = 2f;
                }
                else
                {
                    Vector3 horizontalCandidate = new(ctx.TargetCenterPx.X,
                        ctx.SelfCenterPx.Y, ctx.TargetCenterPx.Z);
                    Vector3 verticalCandidate = new(ctx.SelfCenterPx.X,
                        ctx.TargetCenterPx.Y, ctx.SelfCenterPx.Z);
                    float horizontalDistance = (horizontalCandidate - ctx.SelfCenterPx).Length();
                    if (horizontalDistance > Ai085MinWaypointDistancePx &&
                        ctx.CanHitAlignHorizontal)
                    {
                        state.Ai0 = 3f;
                        state.WaypointPx = horizontalCandidate;
                        if (horizontalDistance > Ai085MinWaypointDistancePx &&
                            ctx.CanHitAlignVertical && ctx.CanHitVerticalToTarget)
                        {
                            state.Ai0 = 3f;
                            state.WaypointPx = verticalCandidate;
                        }
                    }
                    else
                    {
                        float verticalDistance = (verticalCandidate - ctx.SelfCenterPx).Length();
                        if (verticalDistance > Ai085MinWaypointDistancePx &&
                            ctx.CanHitAlignVertical)
                        {
                            state.Ai0 = 3f;
                            state.WaypointPx = verticalCandidate;
                        }
                    }
                    if (state.Ai0 == 0f)
                    {
                        state.LocalAi0 = 0f;
                        if (adjusted.LengthSquared() > 0.0001f)
                            state.VelocityPx += adjusted.Normalized() * Ai085FallbackBoostPx;
                        state.Ai0 = 4f;
                        state.Ai1 = 0f;
                    }
                }
            }
        }
        else if (state.Ai0 == 1f)
        {
            state.Rotation += state.Direction * 0.3f;
            Vector3 targetVector = kind == Ai085Kind.NebulaHeadcrab
                ? ctx.TargetTopPx - ctx.SelfCenterPx
                : ctx.TargetCenterPx - ctx.SelfCenterPx;
            float targetDistance = targetVector.Length();
            float speed = Ai085ChaseSpeed(kind) + targetDistance / 100f;
            Vector3 desired = targetDistance > 0.0001f
                ? targetVector / targetDistance * speed
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * (Ai085TurnRateDenominator - 1f) +
                desired) / Ai085TurnRateDenominator;
            if (!ctx.CanHitTarget)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
            }
            if (kind == Ai085Kind.NebulaHeadcrab &&
                targetDistance < Ai085AttachRangePx &&
                ctx.TargetAvailable && !ctx.TargetDead && !ctx.OtherHeadcrabAttached)
            {
                state.VelocityPx = Vector3.Zero;
                state.Ai0 = 5f;
                state.Ai1 = 0f;
                state.WaypointPx = ctx.TargetTopPx;
                state.Attached = true;
            }
        }
        else if (state.Ai0 == 2f)
        {
            state.Rotation = state.VelocityPx.X * 0.1f;
            state.NoTileCollide = true;
            Vector3 targetVector = ctx.TargetCenterPx - ctx.SelfCenterPx;
            float targetDistance = targetVector.Length();
            float speed = Ai085State2Speed(kind);
            Vector3 desired = targetDistance > 0.0001f
                ? targetVector / targetDistance * speed
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * 2f + desired) / 3f;
            if (targetDistance < Ai085State2ReturnDistancePx && !ctx.SolidAtSelf)
                state.Ai0 = 0f;
        }
        else if (state.Ai0 == 3f)
        {
            state.Rotation = state.VelocityPx.X * 0.1f;
            Vector3 waypointVector = state.WaypointPx - ctx.SelfCenterPx;
            float waypointDistance = waypointVector.Length();
            float speed = Ai085State3Speed(kind);
            Vector3 desired = waypointDistance > 0.0001f
                ? waypointVector / waypointDistance * speed
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * 2f + desired) / 3f;
            if (ctx.CollidedX || ctx.CollidedY || ctx.CollidedZ)
            {
                state.Ai0 = 4f;
                state.Ai1 = 0f;
            }
            if (waypointDistance < speed || waypointDistance > Ai085FarDistancePx ||
                ctx.CanHitTarget)
                state.Ai0 = 0f;
        }
        else if (state.Ai0 == 4f)
        {
            state.Rotation = state.VelocityPx.X * 0.1f;
            if (ctx.CollidedX) state.VelocityPx.X *= Ai085CollisionBounce;
            if (ctx.CollidedY) state.VelocityPx.Y *= Ai085CollisionBounce;
            if (ctx.CollidedZ) state.VelocityPx.Z *= Ai085CollisionBounce;
            if (Mathf.Abs(state.VelocityPx.X) < 0.000001f &&
                Mathf.Abs(state.VelocityPx.Y) < 0.000001f &&
                Mathf.Abs(state.VelocityPx.Z) < 0.000001f)
            {
                Vector3 fallback = ctx.TargetCenterPx - ctx.SelfCenterPx;
                fallback.Y += Ai085PlayerQuarterHeightPx;
                state.VelocityPx = fallback.LengthSquared() > 0.0001f
                    ? fallback.Normalized() * 0.1f
                    : Vector3.Zero;
            }
            float speed = Ai085State4Speed(kind);
            Vector3 steer = state.VelocityPx.LengthSquared() > 0.0001f
                ? state.VelocityPx.Normalized() * speed
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * (Ai085State4LerpDenominator - 1f) +
                steer) / Ai085State4LerpDenominator;
            state.Ai1 += 1f;
            if (state.Ai1 > Ai085State4TimeoutTicks)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
            }
            if (ctx.CanHitTarget)
                state.Ai0 = 0f;
            state.LocalAi0 += 1f;
            if (state.LocalAi0 >= Ai085State4WaypointProbeInterval && !ctx.SolidExpanded)
            {
                state.LocalAi0 = 0f;
                Vector3 horizontalCandidate = new(ctx.TargetCenterPx.X,
                    ctx.SelfCenterPx.Y, ctx.TargetCenterPx.Z);
                Vector3 verticalCandidate = new(ctx.SelfCenterPx.X,
                    ctx.TargetCenterPx.Y, ctx.SelfCenterPx.Z);
                if (ctx.CanHitAlignHorizontal && ctx.CanHitPlayerToAlignHorizontal)
                {
                    state.Ai0 = 3f;
                    state.WaypointPx = horizontalCandidate;
                }
                else if (ctx.CanHitAlignVertical && ctx.CanHitPlayerToAlignVertical)
                {
                    state.Ai0 = 3f;
                    state.WaypointPx = verticalCandidate;
                }
            }
        }
        else if (state.Ai0 == 5f)
        {
            if (!ctx.TargetAvailable || ctx.TargetDead)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
                state.VelocityPx = Vector3.Zero;
            }
            else
            {
                state.VelocityPx = Vector3.Zero;
                state.WaypointPx = ctx.TargetTopPx +
                    new Vector3(ctx.PlayerFacingSign * Ai085AttachOffsetPx, 0f, 0f);
                state.Attached = true;
            }
        }

        if (kind == Ai085Kind.StardustCellBig)
        {
            state.Rotation = 0f;
            state.Hide = false;
            state.VelocityPx += ctx.SeparationPushPx;
        }
        else if (kind == Ai085Kind.NebulaHeadcrab)
        {
            state.Hide = state.Ai0 == 5f;
            state.Rotation = state.VelocityPx.X * 0.1f;
            state.VelocityPx += ctx.SeparationPushPx;
        }
        else if (kind == Ai085Kind.DeadlySphere)
        {
            state.Hide = false;
        }
        return state;
    }

    private bool Ai085SolidAt(Vector3 worldPos, float widthPx, float heightPx,
        bool expanded)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool IsSolidWorld(Vector3 p)
        {
            Vector3I cell = FluidSystem.WorldToCell(p);
            return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        }
        if (IsSolidWorld(worldPos)) return true;
        if (!expanded) return false;
        float halfW = widthPx * 0.5f * Ai085Pixel + 10f * Ai085Pixel;
        float halfH = heightPx * 0.5f * Ai085Pixel + 10f * Ai085Pixel;
        return IsSolidWorld(worldPos + Vector3.Right * halfW) ||
            IsSolidWorld(worldPos - Vector3.Right * halfW) ||
            IsSolidWorld(worldPos + Vector3.Up * halfH) ||
            IsSolidWorld(worldPos - Vector3.Up * halfH) ||
            IsSolidWorld(worldPos + Vector3.Back * halfW) ||
            IsSolidWorld(worldPos - Vector3.Back * halfW);
    }

    private bool Ai085WorldCanHit(Vector3 fromWorld, Vector3 toWorld)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = toWorld - fromWorld;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(fromWorld, delta / dist, castDist);
        return hit == null;
    }

    private void TickAi085(float dt)
    {
        if (!_ai085Active || IsDead || dt <= 0f) return;
        _ai085TickAccumulator += dt * 60f;
        int steps = (int)_ai085TickAccumulator;
        if (steps <= 0) return;
        _ai085TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi085RuntimeTick();
            Ai085Steps++;
        }
    }

    private void StepAi085RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 targetCenter = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        Vector3 targetTop = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 1.525f
            : GlobalPosition;
        Vector3 self = GlobalPosition;
        Vector3 targetCenterPx = targetCenter / Ai085Pixel;
        Vector3 targetTopPx = targetTop / Ai085Pixel;
        Vector3 selfPx = self / Ai085Pixel;
        Vector3 horizontalPx = new(targetCenterPx.X, selfPx.Y, targetCenterPx.Z);
        Vector3 verticalPx = new(selfPx.X, targetCenterPx.Y, selfPx.Z);
        Vector3 horizontalWorld = horizontalPx * Ai085Pixel;
        Vector3 verticalWorld = verticalPx * Ai085Pixel;
        bool canHitTarget = targetValid && Ai085WorldCanHit(self, targetCenter);
        bool canHitH = targetValid && Ai085WorldCanHit(self, horizontalWorld);
        bool canHitV = targetValid && Ai085WorldCanHit(self, verticalWorld);
        bool canHitVToTarget = targetValid && Ai085WorldCanHit(verticalWorld, targetCenter);
        bool canHitPlayerH = targetValid && Ai085WorldCanHit(targetCenter, horizontalWorld);
        bool canHitPlayerV = targetValid && Ai085WorldCanHit(targetCenter, verticalWorld);
        var ctx = new Ai085StepContext
        {
            SelfCenterPx = selfPx,
            TargetCenterPx = targetCenterPx,
            TargetTopPx = targetTopPx,
            TargetAvailable = target != null && GodotObject.IsInstanceValid(target),
            TargetDead = !targetValid,
            CanHitTarget = canHitTarget,
            CanHitAlignHorizontal = canHitH,
            CanHitAlignVertical = canHitV,
            CanHitVerticalToTarget = canHitVToTarget,
            CanHitPlayerToAlignHorizontal = canHitPlayerH,
            CanHitPlayerToAlignVertical = canHitPlayerV,
            SolidAtSelf = Ai085SolidAt(self, Ai085DeadlySphereWidthPx,
                Ai085DeadlySphereHeightPx, false),
            SolidExpanded = Ai085SolidAt(self, Ai085DeadlySphereWidthPx,
                Ai085DeadlySphereHeightPx, true),
            CollidedX = _ai085CollidedX,
            CollidedY = _ai085CollidedY,
            CollidedZ = _ai085CollidedZ,
            OtherHeadcrabAttached = false,
            PlayerFacingSign = 1,
            SeparationPushPx = Vector3.Zero,
        };
        _ai085State = StepAi085State(_ai085State, _ai085Kind, ctx);
        _ai085CollidedX = false;
        _ai085CollidedY = false;
        _ai085CollidedZ = false;
        if (_ai085State.NoTileCollide)
        {
            GlobalPosition += _ai085State.VelocityPx * Ai085Pixel;
            return;
        }
        Vector3 motion = _ai085State.VelocityPx * Ai085Pixel;
        if (motion.LengthSquared() <= 0.0000000001f) return;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            _ai085CollidedX = Mathf.Abs(normal.X) > 0.5f;
            _ai085CollidedY = Mathf.Abs(normal.Y) > 0.5f;
            _ai085CollidedZ = Mathf.Abs(normal.Z) > 0.5f;
        }
    }

    public void ResetAi085StateForTest()
    {
        _ai085State = new Ai085State { Direction = 1 };
        _ai085TickAccumulator = 0f;
        _ai085CollidedX = false;
        _ai085CollidedY = false;
        _ai085CollidedZ = false;
        Ai085Steps = 0;
    }

    public void SetAi085StateForTest(float ai0, float ai1, float localAi0,
        Vector3 velocityPx, Vector3 waypointPx, int direction)
    {
        _ai085State = new Ai085State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi0 = localAi0,
            VelocityPx = velocityPx,
            WaypointPx = waypointPx,
            Direction = direction == 0 ? 1 : direction,
        };
        _ai085TickAccumulator = 0f;
        _ai085CollidedX = false;
        _ai085CollidedY = false;
        _ai085CollidedZ = false;
    }

    public void AdvanceAi085ForTest(int ticks)
    {
        if (!_ai085Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi085RuntimeTick();
            Ai085Steps++;
        }
    }
}
