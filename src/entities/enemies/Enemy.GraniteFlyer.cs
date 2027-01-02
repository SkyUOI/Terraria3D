using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 483 Granite Elemental (NPC.cs SetDefaults 12202-12214, AI_091
/// 32609-32769). noGravity/noTileCollide=false flyer. On Expert+ hit, a 1/6 roll
/// starts ai[0]=-1: 120 ticks of dontTakeDamage, noGravity=false (0.3 px/tick^2
/// fall, 10 max) and horizontal velocity damped *0.98/tick. State 0 seeks line
/// of sight, tries axis-aligned intermediate path points, then falls back to a
/// 0.5 px/tick nudge toward the player and state 4. State 1 directly homes with
/// desired speed 2+dist/200 and /50 smoothing while line of sight holds. State
/// 2 (noTileCollide) homes at 2 with /4 smoothing until within 600 px and not
/// overlapping solid tiles. State 3 follows its stored axis point at 1 px/tick
/// with /3 smoothing, switching to state 4 on collision. State 4 rebounds from
/// collisions (*-0.8), nudges toward the player at 0.1 when stopped, smooths
/// toward 1.5 at /20, re-paths every 5 ticks outside expanded solid tiles, and
/// returns to 0 after 180 ticks or on regained line of sight. 2D X/Y axis
/// probing extends to 3D X/Z/Y axis probes.
/// </summary>
public partial class Enemy
{
    public const float GraniteFlyerPixel = 0.03125f;
    public const float GraniteFlyerGravityPx = 0.3f;
    public const float GraniteFlyerMaxFallPx = 10f;
    public const float GraniteFlyerInvulnerableTicks = 120f;
    public const float GraniteFlyerExpertHitDenominator = 6f;
    public const float GraniteFlyerAxisMinDeltaPx = 8f;
    public const float GraniteFlyerPathMinDistPx = 1f;
    public const float GraniteFlyerPathMaxDistPx = 800f;
    public const float GraniteFlyerChaseBaseSpeedPx = 2f;
    public const float GraniteFlyerChaseDistanceDivisor = 200f;
    public const float GraniteFlyerChaseSmoothDivisor = 50f;
    public const float GraniteFlyerNoCollideSpeedPx = 2f;
    public const float GraniteFlyerNoCollideSmoothDivisor = 4f;
    public const float GraniteFlyerNoCollideExitDistancePx = 600f;
    public const float GraniteFlyerPathSpeedPx = 1f;
    public const float GraniteFlyerPathSmoothDivisor = 3f;
    public const float GraniteFlyerReboundFactor = -0.8f;
    public const float GraniteFlyerIdleNudgePx = 0.1f;
    public const float GraniteFlyerReboundTargetSpeedPx = 1.5f;
    public const float GraniteFlyerReboundSmoothDivisor = 20f;
    public const float GraniteFlyerReboundTicks = 180f;
    public const float GraniteFlyerRepathInterval = 5f;
    public const float GraniteFlyerPlayerHeightPx = 42f;
    public const float GraniteFlyerPlayerAimOffsetPx = GraniteFlyerPlayerHeightPx / 4f;
    public const float GraniteFlyerWidthPx = 20f;
    public const float GraniteFlyerHeightPx = 30f;
    public const float GraniteFlyerSolidInflationPx = 10f;
    public const float GraniteFlyerNormalRotationScale = 0.1f;
    public const float GraniteFlyerInvulnerableRotationScale = 0.2f;

    public struct GraniteFlyerAi091State
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public bool NoTileCollideThisTick;
        public bool GravityThisTick;
        public bool InvulnerableThisTick;
        public bool SkipMovementThisTick;
        public float RotationRadians;
    }

    public struct GraniteFlyerAi091StepContext
    {
        public bool TargetAvailable;
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool CanHitPlayer;
        public bool CanHitXAxis;
        public bool CanHitYAxis;
        public bool CanHitZAxis;
        public bool CanHitXAxisFromPlayer;
        public bool CanHitYAxisFromPlayer;
        public bool CanHitZAxisFromPlayer;
        public bool SolidOverlap;
        public bool ExpandedSolidOverlap;
        public bool ExpertMode;
        public bool JustHit;
        public int JustHitRoll;
        public bool CollideX;
        public bool CollideY;
    }

    private bool _graniteFlyerActive;
    private GraniteFlyerAi091State _graniteFlyerState;
    private float _graniteFlyerTickAccumulator;
    private bool _graniteFlyerPrevCollideX;
    private bool _graniteFlyerPrevCollideY;
    private bool _graniteFlyerJustHit;

    public bool IsGraniteFlyer => _graniteFlyerActive;
    public GraniteFlyerAi091State GraniteFlyerSnapshot => _graniteFlyerState;
    public float GraniteFlyerAi0 => _graniteFlyerState.Ai0;
    public float GraniteFlyerAi1 => _graniteFlyerState.Ai1;
    public float GraniteFlyerAi2 => _graniteFlyerState.Ai2;
    public float GraniteFlyerAi3 => _graniteFlyerState.Ai3;
    public float GraniteFlyerLocalAi0 => _graniteFlyerState.LocalAi0;
    public Vector3 GraniteFlyerVelocityPx => _graniteFlyerState.VelocityPx;
    public float GraniteFlyerRotationRadians => _graniteFlyerState.RotationRadians;

    /// <summary>Test hook: -1 uses the vanilla random roll; 0..5 forces the Expert hit roll.</summary>
    public int GraniteFlyerExpertRollOverride { get; set; } = -1;

    private void ConfigureGraniteFlyer()
    {
        _graniteFlyerActive = TypeId == "GraniteFlyer";
        if (!_graniteFlyerActive) return;
        _graniteFlyerState = default;
        _graniteFlyerTickAccumulator = 0f;
        _graniteFlyerPrevCollideX = false;
        _graniteFlyerPrevCollideY = false;
        _graniteFlyerJustHit = false;
        GraniteFlyerExpertRollOverride = -1;
        IsFlying = true;
        DamageImmune = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>
    /// Vanilla FindFrame case 483 (NPC.cs 62714-62740): during Expert hit
    /// invulnerability (ai[0]==-1) rotation accumulates velocity.X*0.2 per
    /// tick; otherwise it is assigned velocity.X*0.1.
    /// </summary>
    public static float NextGraniteFlyerRotation(float ai0, float previousRotation,
        float velocityXPx) => ai0 == -1f
        ? previousRotation + velocityXPx * GraniteFlyerInvulnerableRotationScale
        : velocityXPx * GraniteFlyerNormalRotationScale;

    /// <summary>One fixed 60 Hz AI_091 tick (pure).</summary>
    public static GraniteFlyerAi091State StepGraniteFlyerAi091State(
        GraniteFlyerAi091State state, GraniteFlyerAi091StepContext ctx)
    {
        // Top of vanilla AI_091: noGravity=true, noTileCollide=false, dontTakeDamage=false.
        state.NoTileCollideThisTick = false;
        state.GravityThisTick = false;
        state.InvulnerableThisTick = false;
        state.SkipMovementThisTick = false;

        if (ctx.JustHit && ctx.ExpertMode && ctx.JustHitRoll == 0)
        {
            state.Ai0 = -1f;
            state.Ai1 = 0f;
        }

        if (state.Ai0 == -1f)
        {
            state.InvulnerableThisTick = true;
            state.GravityThisTick = true;
            state.VelocityPx.X *= 0.98f;
            state.VelocityPx.Z *= 0.98f;
            state.Ai1 += 1f;
            if (state.Ai1 >= GraniteFlyerInvulnerableTicks)
                state.Ai0 = state.Ai1 = state.Ai2 = state.Ai3 = 0f;
        }
        else if (state.Ai0 == 0f)
        {
            if (!ctx.TargetAvailable)
            {
                state.SkipMovementThisTick = true;
                return state;
            }
            if (ctx.CanHitPlayer)
            {
                state.Ai0 = 1f;
                state.SkipMovementThisTick = true; // vanilla return
                return state;
            }

            Vector3 pointX = new(ctx.PlayerCenterPx.X, ctx.SelfCenterPx.Y, ctx.SelfCenterPx.Z);
            Vector3 pointY = new(ctx.SelfCenterPx.X, ctx.PlayerCenterPx.Y, ctx.SelfCenterPx.Z);
            Vector3 pointZ = new(ctx.SelfCenterPx.X, ctx.SelfCenterPx.Y, ctx.PlayerCenterPx.Z);
            float dx = Mathf.Abs(ctx.PlayerCenterPx.X - ctx.SelfCenterPx.X);
            float dy = Mathf.Abs(ctx.PlayerCenterPx.Y - ctx.SelfCenterPx.Y);
            float dz = Mathf.Abs(ctx.PlayerCenterPx.Z - ctx.SelfCenterPx.Z);

            if (dx > GraniteFlyerAxisMinDeltaPx && ctx.CanHitXAxis)
            {
                state.Ai0 = 3f;
                state.Ai1 = pointX.X;
                state.Ai2 = pointX.Y;
                state.Ai3 = pointX.Z;
                if (dx > GraniteFlyerAxisMinDeltaPx && ctx.CanHitYAxis &&
                    ctx.CanHitYAxisFromPlayer)
                {
                    state.Ai0 = 3f;
                    state.Ai1 = pointY.X;
                    state.Ai2 = pointY.Y;
                    state.Ai3 = pointY.Z;
                }
            }
            else if (dz > GraniteFlyerAxisMinDeltaPx && ctx.CanHitZAxis)
            {
                // 3D axis probe extension: Z-aligned intermediate point mirrors X.
                state.Ai0 = 3f;
                state.Ai1 = pointZ.X;
                state.Ai2 = pointZ.Y;
                state.Ai3 = pointZ.Z;
                if (dz > GraniteFlyerAxisMinDeltaPx && ctx.CanHitYAxis &&
                    ctx.CanHitYAxisFromPlayer)
                {
                    state.Ai0 = 3f;
                    state.Ai1 = pointY.X;
                    state.Ai2 = pointY.Y;
                    state.Ai3 = pointY.Z;
                }
            }
            else if (dy > GraniteFlyerAxisMinDeltaPx && ctx.CanHitYAxis)
            {
                state.Ai0 = 3f;
                state.Ai1 = pointY.X;
                state.Ai2 = pointY.Y;
                state.Ai3 = pointY.Z;
            }

            if (state.Ai0 == 0f)
            {
                state.LocalAi0 = 0f;
                Vector3 toward = ctx.PlayerCenterPx +
                    new Vector3(0f, GraniteFlyerPlayerAimOffsetPx, 0f) - ctx.SelfCenterPx;
                if (toward.LengthSquared() > 1e-8f)
                    toward = toward.Normalized() * 0.5f;
                else
                    toward = Vector3.Zero;
                state.VelocityPx += toward;
                state.Ai0 = 4f;
                state.Ai1 = 0f;
            }
        }
        else if (state.Ai0 == 1f)
        {
            Vector3 vec = ctx.PlayerCenterPx - ctx.SelfCenterPx;
            float dist = vec.Length();
            float desiredSpeed = GraniteFlyerChaseBaseSpeedPx +
                dist / GraniteFlyerChaseDistanceDivisor;
            Vector3 dir = dist > 1e-6f ? vec / dist : Vector3.Zero;
            Vector3 desired = dir * desiredSpeed;
            state.VelocityPx = (state.VelocityPx * (GraniteFlyerChaseSmoothDivisor - 1f) + desired) /
                GraniteFlyerChaseSmoothDivisor;
            if (!ctx.CanHitPlayer)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
            }
        }
        else if (state.Ai0 == 2f)
        {
            state.NoTileCollideThisTick = true;
            Vector3 vec = ctx.PlayerCenterPx - ctx.SelfCenterPx;
            float dist = vec.Length();
            Vector3 dir = dist > 1e-6f ? vec / dist : Vector3.Zero;
            Vector3 desired = dir * GraniteFlyerNoCollideSpeedPx;
            state.VelocityPx = (state.VelocityPx * (GraniteFlyerNoCollideSmoothDivisor - 1f) +
                desired) / GraniteFlyerNoCollideSmoothDivisor;
            if (dist < GraniteFlyerNoCollideExitDistancePx && !ctx.SolidOverlap)
                state.Ai0 = 0f;
        }
        else if (state.Ai0 == 3f)
        {
            Vector3 targetPoint = new(state.Ai1, state.Ai2, state.Ai3);
            Vector3 vec = targetPoint - ctx.SelfCenterPx;
            float dist = vec.Length();
            Vector3 dir = dist > 1e-6f ? vec / dist : Vector3.Zero;
            Vector3 desired = dir * GraniteFlyerPathSpeedPx;
            state.VelocityPx = (state.VelocityPx * (GraniteFlyerPathSmoothDivisor - 1f) +
                desired) / GraniteFlyerPathSmoothDivisor;
            if (ctx.CollideX || ctx.CollideY)
            {
                state.Ai0 = 4f;
                state.Ai1 = 0f;
            }
            if (dist < GraniteFlyerPathMinDistPx || dist > GraniteFlyerPathMaxDistPx ||
                ctx.CanHitPlayer)
                state.Ai0 = 0f;
        }
        else if (state.Ai0 == 4f)
        {
            if (ctx.CollideX)
            {
                state.VelocityPx.X *= GraniteFlyerReboundFactor;
                state.VelocityPx.Z *= GraniteFlyerReboundFactor;
            }
            if (ctx.CollideY)
                state.VelocityPx.Y *= GraniteFlyerReboundFactor;
            if (state.VelocityPx.LengthSquared() < 1e-8f)
            {
                Vector3 toward = ctx.PlayerCenterPx +
                    new Vector3(0f, GraniteFlyerPlayerAimOffsetPx, 0f) - ctx.SelfCenterPx;
                if (toward.LengthSquared() > 1e-8f)
                    state.VelocityPx = toward.Normalized() * GraniteFlyerIdleNudgePx;
            }
            float speed = state.VelocityPx.Length();
            Vector3 desiredDir = speed > 1e-6f
                ? state.VelocityPx / speed * GraniteFlyerReboundTargetSpeedPx
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * (GraniteFlyerReboundSmoothDivisor - 1f) +
                desiredDir) / GraniteFlyerReboundSmoothDivisor;
            state.Ai1 += 1f;
            if (state.Ai1 > GraniteFlyerReboundTicks)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
            }
            if (ctx.CanHitPlayer)
                state.Ai0 = 0f;
            state.LocalAi0 += 1f;
            if (state.LocalAi0 < GraniteFlyerRepathInterval || ctx.ExpandedSolidOverlap)
            {
                state.SkipMovementThisTick = true; // vanilla return
                return state;
            }
            state.LocalAi0 = 0f;
            Vector3 pointX = new(ctx.PlayerCenterPx.X, ctx.SelfCenterPx.Y, ctx.SelfCenterPx.Z);
            Vector3 pointY = new(ctx.SelfCenterPx.X, ctx.PlayerCenterPx.Y, ctx.SelfCenterPx.Z);
            Vector3 pointZ = new(ctx.SelfCenterPx.X, ctx.SelfCenterPx.Y, ctx.PlayerCenterPx.Z);
            if (ctx.CanHitXAxis && ctx.CanHitXAxisFromPlayer)
            {
                state.Ai0 = 3f;
                state.Ai1 = pointX.X;
                state.Ai2 = pointX.Y;
                state.Ai3 = pointX.Z;
                state.SkipMovementThisTick = true; // vanilla return
                return state;
            }
            if (ctx.CanHitZAxis && ctx.CanHitZAxisFromPlayer)
            {
                state.Ai0 = 3f;
                state.Ai1 = pointZ.X;
                state.Ai2 = pointZ.Y;
                state.Ai3 = pointZ.Z;
                state.SkipMovementThisTick = true;
                return state;
            }
            if (ctx.CanHitYAxis && ctx.CanHitYAxisFromPlayer)
            {
                state.Ai0 = 3f;
                state.Ai1 = pointY.X;
                state.Ai2 = pointY.Y;
                state.Ai3 = pointY.Z;
                state.SkipMovementThisTick = true;
                return state;
            }
        }
        else
        {
            // Vanilla: if (ai[0] != 4f) return;
            state.SkipMovementThisTick = true;
            return state;
        }

        if (state.GravityThisTick)
        {
            state.VelocityPx.Y -= GraniteFlyerGravityPx;
            if (state.VelocityPx.Y < -GraniteFlyerMaxFallPx)
                state.VelocityPx.Y = -GraniteFlyerMaxFallPx;
        }
        // UpdateNPC always zeroes tiny horizontal velocity (<0.005) for every NPC.
        if (Mathf.Abs(state.VelocityPx.X) < 0.005f)
            state.VelocityPx.X = 0f;
        if (Mathf.Abs(state.VelocityPx.Z) < 0.005f)
            state.VelocityPx.Z = 0f;
        return state;
    }

    private bool GraniteFlyerCanHit(Vector3 from, Vector3 to)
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

    private bool GraniteFlyerOverlapsSolid(bool expanded)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = (GraniteFlyerWidthPx * 0.5f +
            (expanded ? GraniteFlyerSolidInflationPx : 0f)) * GraniteFlyerPixel;
        float halfY = (GraniteFlyerHeightPx * 0.5f +
            (expanded ? GraniteFlyerSolidInflationPx : 0f)) * GraniteFlyerPixel;
        float[] offsets = [-0.85f, 0f, 0.85f];
        foreach (float ox in offsets)
        {
            foreach (float oy in offsets)
            {
                foreach (float oz in offsets)
                {
                    Vector3 sample = GlobalPosition + new Vector3(
                        ox * halfX, oy * halfY, oz * halfX);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                        return true;
                }
            }
        }
        return false;
    }

    private GraniteFlyerAi091StepContext BuildGraniteFlyerContext(Player? target,
        bool targetAvailable, bool expert, bool justHit, int roll)
    {
        Vector3 self = GlobalPosition;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        Vector3 selfPx = self / GraniteFlyerPixel;
        Vector3 playerPx = playerCenter / GraniteFlyerPixel;
        Vector3 pointX = new(playerCenter.X, self.Y, self.Z);
        Vector3 pointY = new(self.X, playerCenter.Y, self.Z);
        Vector3 pointZ = new(self.X, self.Y, playerCenter.Z);
        return new GraniteFlyerAi091StepContext
        {
            TargetAvailable = targetAvailable,
            SelfCenterPx = selfPx,
            PlayerCenterPx = playerPx,
            CanHitPlayer = targetAvailable && GraniteFlyerCanHit(self, playerCenter),
            CanHitXAxis = targetAvailable && GraniteFlyerCanHit(self, pointX),
            CanHitYAxis = targetAvailable && GraniteFlyerCanHit(self, pointY),
            CanHitZAxis = targetAvailable && GraniteFlyerCanHit(self, pointZ),
            CanHitXAxisFromPlayer = targetAvailable && GraniteFlyerCanHit(playerCenter, pointX),
            CanHitYAxisFromPlayer = targetAvailable && GraniteFlyerCanHit(playerCenter, pointY),
            CanHitZAxisFromPlayer = targetAvailable && GraniteFlyerCanHit(playerCenter, pointZ),
            SolidOverlap = GraniteFlyerOverlapsSolid(expanded: false),
            ExpandedSolidOverlap = GraniteFlyerOverlapsSolid(expanded: true),
            ExpertMode = expert,
            JustHit = justHit,
            JustHitRoll = roll,
            CollideX = _graniteFlyerPrevCollideX,
            CollideY = _graniteFlyerPrevCollideY,
        };
    }

    private void TickGraniteFlyer(float dt)
    {
        if (!_graniteFlyerActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _graniteFlyerTickAccumulator += dt * 60f;
        int steps = (int)_graniteFlyerTickAccumulator;
        if (steps <= 0) return;
        _graniteFlyerTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepGraniteFlyerRuntimeTick(target);
        }
    }

    private void StepGraniteFlyerRuntimeTick(Player target)
    {
        bool targetAvailable = GodotObject.IsInstanceValid(target) && !target.IsDead;
        string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        bool justHit = _graniteFlyerJustHit;
        _graniteFlyerJustHit = false;
        int roll = -1;
        if (justHit && expert)
            roll = GraniteFlyerExpertRollOverride >= 0
                ? GraniteFlyerExpertRollOverride
                : GD.RandRange(0, 5);
        var ctx = BuildGraniteFlyerContext(target, targetAvailable, expert, justHit, roll);
        _graniteFlyerState = StepGraniteFlyerAi091State(_graniteFlyerState, ctx);
        DamageImmune = _graniteFlyerState.InvulnerableThisTick;
        // NPC.UpdateNPC zeroes tiny horizontal velocity after AI() even when
        // AI_091 returned early.
        if (Mathf.Abs(_graniteFlyerState.VelocityPx.X) < 0.005f)
            _graniteFlyerState.VelocityPx.X = 0f;
        if (Mathf.Abs(_graniteFlyerState.VelocityPx.Z) < 0.005f)
            _graniteFlyerState.VelocityPx.Z = 0f;
        if (_graniteFlyerState.NoTileCollideThisTick)
        {
            GlobalPosition += _graniteFlyerState.VelocityPx * GraniteFlyerPixel;
        }
        else
        {
            // Vanilla AI() return only exits AI(); UpdateNPC still runs
            // UpdateCollision/movement and clears collideX/collideY each tick.
            var collision = MoveAndCollide(_graniteFlyerState.VelocityPx * GraniteFlyerPixel);
            _graniteFlyerPrevCollideX = false;
            _graniteFlyerPrevCollideY = false;
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (Mathf.Abs(normal.Y) > 0.5f)
                {
                    if ((normal.Y > 0f && _graniteFlyerState.VelocityPx.Y < 0f) ||
                        (normal.Y < 0f && _graniteFlyerState.VelocityPx.Y > 0f))
                    {
                        _graniteFlyerState.VelocityPx.Y = 0f;
                        _graniteFlyerPrevCollideY = true;
                    }
                }
                else
                {
                    Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                    if (flatNormal.LengthSquared() > 0.01f)
                    {
                        flatNormal = flatNormal.Normalized();
                        float into = _graniteFlyerState.VelocityPx.X * flatNormal.X +
                            _graniteFlyerState.VelocityPx.Z * flatNormal.Z;
                        if (into < 0f)
                        {
                            _graniteFlyerState.VelocityPx.X -= into * flatNormal.X;
                            _graniteFlyerState.VelocityPx.Z -= into * flatNormal.Z;
                            _graniteFlyerPrevCollideX = true;
                        }
                    }
                }
            }
        }
        // Vanilla FindFrame case 483 (NPC.cs 62714-62740) runs every tick after
        // collision with the finalized velocity.
        _graniteFlyerState.RotationRadians = NextGraniteFlyerRotation(
            _graniteFlyerState.Ai0, _graniteFlyerState.RotationRadians,
            _graniteFlyerState.VelocityPx.X);
        _model3d?.SetRollRadians(-_graniteFlyerState.RotationRadians);
    }

    public void ResetGraniteFlyerStateForTest()
    {
        _graniteFlyerState = default;
        _graniteFlyerTickAccumulator = 0f;
        _graniteFlyerPrevCollideX = false;
        _graniteFlyerPrevCollideY = false;
        _graniteFlyerJustHit = false;
        GraniteFlyerExpertRollOverride = -1;
        DamageImmune = false;
        _model3d?.SetRollRadians(0f);
    }

    public void SetGraniteFlyerStateForTest(float ai0, Vector3 velocityPx, float ai1 = 0f,
        float ai2 = 0f, float ai3 = 0f, float localAi0 = 0f)
    {
        _graniteFlyerState = new GraniteFlyerAi091State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = localAi0,
            VelocityPx = velocityPx,
        };
    }

    public void TriggerGraniteFlyerHitForTest() => _graniteFlyerJustHit = true;

    public void AdvanceGraniteFlyerForTest(int ticks)
    {
        if (!_graniteFlyerActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepGraniteFlyerRuntimeTick(target);
        }
    }
}
