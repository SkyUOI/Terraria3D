using System;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 541 Sand Elemental AI_102 (Terraria 1.4.6.2 NPC.cs 33941-34262).
/// noGravity, normally tile-colliding float machine:
/// - Speeds scale with missing health: horizontal max 2 + 2*(1-hp/max)
///   and accel 0.1 + 0.02*(1-hp/max); below 50% HP knockBackResist becomes 0.
/// - ai[0] cycle: negative values count up to 0; 0 immediately becomes 1;
///   positive values channel (velocity *= 0.96, collision/tile probes skipped)
///   and increment to 135 then wrap to -300. At ai[0] == 54, if the player's
///   lead point (player center + horizontal velocity * 30 ticks) is under
///   900 px from the Elemental, it requests up to three Projectile 658
///   SandnadoHostileMark spawns around that point (spaced 10 tiles, open
///   vertical cavity check); otherwise ai[0] resets to -200.
/// - localAI[2] detects being within 16 px of its previous X/Y position:
///   30 ticks -> flag112 (forces airborne gravity), 60 ticks -> localAI[2] =
///   -180, flips direction/velocity; while negative it counts up and faces the
///   player. justHit resets it to 0.
/// - Tile probes: ahead column at direction*2 tiles down 4 rows (near rows 0-1
///   or self bottom column down 3 rows sets flag115); no blocked ground ->
///   gravity 0.1 down capped 2; blocked ground -> upward push 0.1 (when facing
///   up and moving down, or flag115) capped 4; flag112 clears flag115 and
///   forces gravity.
/// - Horizontal collision bounces old velocity * -0.4 with min 1 px/tick away
///   from facing; vertical collision bounces * -0.25 with min 1.
/// - Horizontal acceleration targets direction with max/accel health scaling;
///   vertical steering targets directionY with 0.04 accel and ±1 cap.
/// 2D X maps to the 3D X/Z horizontal plane (heading unit vector + sign for
/// sprite direction), Y maps to Godot Y-up; slight tolerances documented in
/// tracker deviations.
/// </summary>
public partial class Enemy
{
    public struct Ai102SandElementalState
    {
        public float Ai0;
        public float LocalAi2;
        public Vector3 LastPositionPx;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading; // horizontal facing/movement heading (unit XZ)
        public int Direction; // vanilla direction sign along X
        public int DirectionY; // Terraria sign: -1 up, +1 down
        public float Rotation;
        public bool SandnadoSpawnRequested;
    }

    public struct Ai102SandElementalContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 TargetCenterPx;
        public Vector3 TargetVelocityPx; // per-tick pixels
        public bool TargetAvailable;
        public float HealthRatio;
        public bool JustHit;
        public bool AheadProbeBlocked;
        public bool AheadNearBlocked;
        public bool SelfBelowProbeBlocked;
        public bool CollidedX;
        public bool CollidedY;
        public bool CollidedZ;
        public Vector3 OldVelocityPx; // previous pre-collision velocity
    }

    public const float Ai102Pixel = 0.03125f; // 1 Terraria pixel in world units
    public const float Ai102WidthPx = 30f;
    public const float Ai102HeightPx = 76f;
    public const float Ai102CastWrapTicks = 135f;
    public const float Ai102CooldownTicks = -300f;
    public const float Ai102FarResetValue = -200f;
    public const float Ai102SpawnLeadTicks = 30f;
    public const float Ai102SpawnDistancePx = 900f;
    public const float Ai102MaxSandnadoMarkers = 3f;
    public const float Ai102MarkerSpacingTiles = 10f;
    public const float Ai102HorizontalMaxBase = 2f;
    public const float Ai102HorizontalMaxMissingScale = 2f;
    public const float Ai102HorizontalAccelBase = 0.1f;
    public const float Ai102HorizontalAccelMissingScale = 0.02f;
    public const float Ai102VerticalMax = 1f;
    public const float Ai102VerticalAccel = 0.04f;
    public const float Ai102VerticalFastScale = 1.25f;
    public const float Ai102VerticalSlowScale = 0.75f;
    public const float Ai102GravityUp = 0.1f;
    public const float Ai102GravityDown = -0.1f;
    public const float Ai102FallMaxPx = 2f;
    public const float Ai102RiseMaxPx = 4f;
    public const float Ai102HorizBounce = -0.4f;
    public const float Ai102VertBounce = -0.25f;
    public const float Ai102ChannelDamp = 0.96f;
    public const float Ai102StuckTolerancePx = 16f;
    public const float Ai102ReverseToleranceBonusPx = 24f;
    public const float Ai102StuckGravityTicks = 30f;
    public const float Ai102ReverseTicks = 60f;
    public const float Ai102ReverseTimerReset = -180f;
    public const float Ai102AheadProbeTiles = 2f;
    public const float Ai102AheadProbeRows = 4f;
    public const float Ai102SelfProbeRows = 3f;
    public const float Ai102ProbeNearRows = 2f;

    private bool _ai102SandElementalActive;
    private Ai102SandElementalState _ai102State;
    private float _ai102TickAccumulator;
    private float _ai102BaseKnockbackResistance;
    private bool _ai102Initialized;
    private bool _ai102CollidedX;
    private bool _ai102CollidedY;
    private bool _ai102CollidedZ;
    private Vector3 _ai102OldVelocityPx;

    public bool IsAi102SandElemental => _ai102SandElementalActive;
    public Ai102SandElementalState Ai102Snapshot => _ai102State;
    public float Ai102Ai0 => _ai102State.Ai0;
    public float Ai102LocalAi2 => _ai102State.LocalAi2;
    public Vector3 Ai102VelocityPx => _ai102State.VelocityPx;
    public Vector3 Ai102Heading => _ai102State.Heading;
    public int Ai102Direction => _ai102State.Direction;
    public int Ai102DirectionY => _ai102State.DirectionY;
    public float Ai102RotationRadians => _ai102State.Rotation;
    public int Ai102SandnadoSpawnRequests { get; private set; }
    public int Ai102SandnadoMarkersSpawned { get; private set; }
    public int Ai102SandnadoColumnSitesFound { get; private set; }

    private void ConfigureAi102SandElemental()
    {
        _ai102SandElementalActive = TypeId == "SandElemental";
        if (!_ai102SandElementalActive) return;
        _ai102State = new Ai102SandElementalState
        {
            Ai0 = 0f,
            LocalAi2 = 0f,
            Heading = Vector3.Right,
            Direction = 1,
            DirectionY = 1,
        };
        _ai102TickAccumulator = 0f;
        _ai102Initialized = false;
        _ai102CollidedX = false;
        _ai102CollidedY = false;
        _ai102CollidedZ = false;
        _ai102OldVelocityPx = Vector3.Zero;
        _ai102BaseKnockbackResistance = Health?.KnockbackResistance ?? 0.95f;
        Ai102SandnadoSpawnRequests = 0;
        Ai102SandnadoMarkersSpawned = 0;
        Ai102SandnadoColumnSitesFound = 0;
        IsFlying = true;
        CollisionMask = 0; // movement/collision uses voxel probes in AI_102
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void Ai102FaceTarget(ref Ai102SandElementalState state,
        Ai102SandElementalContext ctx, bool faceVertical)
    {
        if (!ctx.TargetAvailable) return;
        Vector3 to = ctx.TargetCenterPx - ctx.SelfCenterPx;
        state.Direction = to.X < 0f ? -1 : 1;
        if (faceVertical)
            state.DirectionY = to.Y > 0f ? -1 : 1;
        Vector3 flat = new(to.X, 0f, to.Z);
        if (flat.LengthSquared() > 0.0000001f)
            state.Heading = flat.Normalized();
    }

    private static float Ai102HorizontalMax(float healthRatio) =>
        Ai102HorizontalMaxBase +
        (1f - Mathf.Clamp(healthRatio, 0f, 1f)) * Ai102HorizontalMaxMissingScale;

    private static float Ai102HorizontalAccel(float healthRatio) =>
        Ai102HorizontalAccelBase +
        (1f - Mathf.Clamp(healthRatio, 0f, 1f)) * Ai102HorizontalAccelMissingScale;

    /// <summary>One fixed 60 Hz AI_102 Sand Elemental tick (pure).</summary>
    public static Ai102SandElementalState StepAi102SandElementalState(
        Ai102SandElementalState state, Ai102SandElementalContext ctx)
    {
        state.SandnadoSpawnRequested = false;
        if (state.Direction == 0) state.Direction = 1;
        if (state.DirectionY == 0) state.DirectionY = 1;
        if (state.Heading.LengthSquared() < 0.0000001f)
            state.Heading = Vector3.Right;
        else
            state.Heading = state.Heading.Normalized();

        state.Rotation = state.VelocityPx.X * 0.04f;

        bool flag117 = false;
        bool flag118 = true;
        bool flag112 = false;
        bool flag114 = true;
        bool flag115 = false;
        bool collideX = ctx.CollidedX;
        bool collideY = ctx.CollidedY;
        bool collideZ = ctx.CollidedZ;

        if (state.Ai0 < 0f)
            state.Ai0 = Mathf.Min(state.Ai0 + 1f, 0f);

        if (state.Ai0 > 0f)
        {
            flag118 = false;
            flag117 = true;
            state.Ai0++;
            if (state.Ai0 >= Ai102CastWrapTicks)
                state.Ai0 = Ai102CooldownTicks;

            if (state.Ai0 == 54f)
            {
                if (ctx.TargetAvailable)
                {
                    Vector3 lead = ctx.TargetCenterPx + new Vector3(
                        ctx.TargetVelocityPx.X * Ai102SpawnLeadTicks, 0f,
                        ctx.TargetVelocityPx.Z * Ai102SpawnLeadTicks);
                    if ((lead - ctx.SelfCenterPx).Length() < Ai102SpawnDistancePx)
                        state.SandnadoSpawnRequested = true;
                    else
                        state.Ai0 = Ai102FarResetValue;
                }
                else
                {
                    state.Ai0 = Ai102FarResetValue;
                }
            }
        }

        if (state.Ai0 == 0f)
        {
            state.Ai0 = 1f;
            flag117 = true;
        }

        if (ctx.JustHit)
            state.LocalAi2 = 0f;

        if (state.LocalAi2 >= 0f)
        {
            float tolerance = Ai102StuckTolerancePx;
            bool flag120 = false;
            bool flag121 = false;
            Vector3 last = state.LastPositionPx;
            Vector3 current = ctx.SelfCenterPx;
            Vector3 horizontalDelta = new(
                current.X - last.X, 0f, current.Z - last.Z);
            if (horizontalDelta.Length() < tolerance)
            {
                flag120 = true;
            }
            else
            {
                Vector3 horizontalVelocity = new(
                    state.VelocityPx.X, 0f, state.VelocityPx.Z);
                float signedSpeed = horizontalVelocity.Dot(state.Heading);
                if (signedSpeed < -0.0001f)
                {
                    flag120 = true;
                    tolerance += Ai102ReverseToleranceBonusPx;
                }
            }

            if (Mathf.Abs(current.Y - last.Y) < tolerance)
                flag121 = true;

            if (flag120 && flag121)
            {
                state.LocalAi2++;
                if (state.LocalAi2 >= Ai102StuckGravityTicks &&
                    Mathf.IsEqualApprox(tolerance, Ai102StuckTolerancePx))
                    flag112 = true;

                if (state.LocalAi2 >= Ai102ReverseTicks)
                {
                    state.LocalAi2 = Ai102ReverseTimerReset;
                    state.Direction *= -1;
                    state.Heading = -state.Heading;
                    state.VelocityPx.X *= -1f;
                    state.VelocityPx.Z *= -1f;
                    collideX = false;
                }
            }
            else
            {
                state.LastPositionPx = current;
                state.LocalAi2 = 0f;
            }

            if (flag118)
                Ai102FaceTarget(ref state, ctx, faceVertical: true);
        }
        else
        {
            state.LocalAi2++;
            if (ctx.TargetAvailable)
            {
                state.Direction = ctx.TargetCenterPx.X > ctx.SelfCenterPx.X ? 1 : -1;
                Vector3 flat = new(
                    ctx.TargetCenterPx.X - ctx.SelfCenterPx.X, 0f,
                    ctx.TargetCenterPx.Z - ctx.SelfCenterPx.Z);
                if (flat.LengthSquared() > 0.0000001f)
                    state.Heading = flat.Normalized();
            }
        }

        if (flag117)
        {
            state.VelocityPx *= Ai102ChannelDamp;
            return state;
        }

        if (ctx.AheadProbeBlocked)
        {
            if (ctx.AheadNearBlocked)
                flag115 = true;
            flag114 = false;
        }
        if (ctx.SelfBelowProbeBlocked)
        {
            flag115 = true;
            flag114 = false;
        }
        if (flag112)
        {
            flag115 = false;
            flag114 = true;
        }

        if (flag114)
        {
            state.VelocityPx.Y += Ai102GravityDown;
            if (state.VelocityPx.Y < -Ai102FallMaxPx)
                state.VelocityPx.Y = -Ai102FallMaxPx;
        }
        else
        {
            if ((state.DirectionY < 0 && state.VelocityPx.Y < 0f) || flag115)
                state.VelocityPx.Y += Ai102GravityUp;
            if (state.VelocityPx.Y > Ai102RiseMaxPx)
                state.VelocityPx.Y = Ai102RiseMaxPx;
        }

        if (collideX)
        {
            float newX = ctx.OldVelocityPx.X * Ai102HorizBounce;
            if (state.Direction == -1 && newX > 0f && newX < 1f)
                newX = 1f;
            if (state.Direction == 1 && newX < 0f && newX > -1f)
                newX = -1f;
            state.VelocityPx.X = newX;
        }
        if (collideZ)
        {
            float newZ = ctx.OldVelocityPx.Z * Ai102HorizBounce;
            if (state.Heading.Z < 0f && newZ > 0f && newZ < 1f)
                newZ = 1f;
            if (state.Heading.Z > 0f && newZ < 0f && newZ > -1f)
                newZ = -1f;
            state.VelocityPx.Z = newZ;
        }
        if (collideY)
        {
            float newY = ctx.OldVelocityPx.Y * Ai102VertBounce;
            if (newY > 0f && newY < 1f)
                newY = 1f;
            if (newY < 0f && newY > -1f)
                newY = -1f;
            state.VelocityPx.Y = newY;
        }

        float maxHorizontal = Ai102HorizontalMax(ctx.HealthRatio);
        float accelHorizontal = Ai102HorizontalAccel(ctx.HealthRatio);
        Vector3 horizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        float signed = horizontal.Dot(state.Heading);
        if (signed < maxHorizontal)
        {
            float nextSigned = signed + accelHorizontal;
            if (nextSigned < -maxHorizontal)
                nextSigned += accelHorizontal;
            else if (nextSigned < 0f)
                nextSigned -= accelHorizontal * 0.5f;
            if (nextSigned > maxHorizontal)
                nextSigned = maxHorizontal;
            horizontal += state.Heading * (nextSigned - signed);
        }
        state.VelocityPx.X = horizontal.X;
        state.VelocityPx.Z = horizontal.Z;

        if (state.DirectionY == -1 && state.VelocityPx.Y < Ai102VerticalMax)
        {
            state.VelocityPx.Y += Ai102VerticalAccel;
            if (state.VelocityPx.Y < -Ai102VerticalMax)
                state.VelocityPx.Y += Ai102VerticalAccel * Ai102VerticalFastScale;
            else if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y -= Ai102VerticalAccel * Ai102VerticalSlowScale;
            if (state.VelocityPx.Y > Ai102VerticalMax)
                state.VelocityPx.Y = maxHorizontal;
        }
        else if (state.DirectionY == 1 && state.VelocityPx.Y > -Ai102VerticalMax)
        {
            state.VelocityPx.Y -= Ai102VerticalAccel;
            if (state.VelocityPx.Y > Ai102VerticalMax)
                state.VelocityPx.Y -= Ai102VerticalAccel * Ai102VerticalFastScale;
            else if (state.VelocityPx.Y > 0f)
                state.VelocityPx.Y += Ai102VerticalAccel * Ai102VerticalSlowScale;
            if (state.VelocityPx.Y < -Ai102VerticalMax)
                state.VelocityPx.Y = -Ai102VerticalMax;
        }

        return state;
    }

    private bool Ai102CellBlockedForProbe(VoxelTool tool, int x, int row, int z)
    {
        int cellY = -row;
        int model = (int)tool.GetVoxel(new Vector3I(x, cellY, z));
        if (model > 0 && Blocks.IsSolidModel(model))
            return true;
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        Vector3 center = new(
            (x + 0.5f) * FluidSystem.CellSize,
            (cellY + 0.5f) * FluidSystem.CellSize,
            (z + 0.5f) * FluidSystem.CellSize);
        return fluids.GetFluidAt(center) != FluidType.None;
    }

    private bool Ai102CellSolidOnly(VoxelTool tool, int x, int row, int z)
    {
        int model = (int)tool.GetVoxel(new Vector3I(x, -row, z));
        return model > 0 && Blocks.IsSolidModel(model);
    }

    private bool Ai102BoxBlockedAt(Vector3 center)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = Ai102WidthPx * 0.5f * Ai102Pixel;
        float halfY = Ai102HeightPx * 0.5f * Ai102Pixel;
        float halfZ = Ai102WidthPx * 0.5f * Ai102Pixel;
        float[] offsets = [-0.85f, 0f, 0.85f];
        foreach (float ox in offsets)
        {
            foreach (float oy in offsets)
            {
                foreach (float oz in offsets)
                {
                    Vector3 sample = center + new Vector3(
                        ox * halfX, oy * halfY, oz * halfZ);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    int model = (int)tool.GetVoxel(cell);
                    if (model > 0 && Blocks.IsSolidModel(model)) return true;
                }
            }
        }
        return false;
    }

    private void StepAi102RuntimeTick(bool justHit = false)
    {
        Player? target = Player;
        bool targetAvailable = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        var main = Player?.MainScene;
        Vector3 self = GlobalPosition;
        float selfPxScale = Ai102Pixel;
        Vector3 selfPx = self / selfPxScale;
        Vector3 targetCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        Vector3 targetPx = targetCenter / selfPxScale;
        Vector3 targetVelocityPx = targetAvailable && target != null
            ? target.Velocity / (Ai102Pixel * 60f)
            : Vector3.Zero;

        float healthRatio = 1f;
        if (Health != null && Health.MaxHealth > 0)
            healthRatio = (float)Health.CurrentHealth / Health.MaxHealth;
        if (Health != null)
            Health.KnockbackResistance = healthRatio < 0.5f
                ? 1f
                : _ai102BaseKnockbackResistance;

        if (!_ai102Initialized)
        {
            _ai102Initialized = true;
            _ai102State.LastPositionPx = selfPx;
        }

        bool aheadBlocked = false;
        bool aheadNearBlocked = false;
        bool selfBelowBlocked = false;
        if (main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 heading = _ai102State.Heading.LengthSquared() > 0.0000001f
                    ? _ai102State.Heading.Normalized()
                    : Vector3.Right;
                Vector3 centerCellPos = self +
                    heading * (Ai102AheadProbeTiles * FluidSystem.CellSize);
                Vector3I aheadCell = FluidSystem.WorldToCell(centerCellPos);
                Vector3 bottomWorld = self +
                    Vector3.Down * (Ai102HeightPx * 0.5f * Ai102Pixel);
                Vector3I bottomCell = FluidSystem.WorldToCell(bottomWorld);
                int aheadBottomRow = -bottomCell.Y;
                for (int i = 0; i < (int)Ai102AheadProbeRows; i++)
                {
                    if (!Ai102CellBlockedForProbe(tool, aheadCell.X,
                        aheadBottomRow + i, aheadCell.Z)) continue;
                    aheadBlocked = true;
                    if (i < (int)Ai102ProbeNearRows)
                        aheadNearBlocked = true;
                    break;
                }
                int selfBottomRow = -bottomCell.Y;
                for (int i = 0; i < (int)Ai102SelfProbeRows; i++)
                {
                    if (!Ai102CellBlockedForProbe(tool, bottomCell.X,
                        selfBottomRow + i, bottomCell.Z)) continue;
                    selfBelowBlocked = true;
                    break;
                }
            }
        }

        var ctx = new Ai102SandElementalContext
        {
            SelfCenterPx = selfPx,
            TargetCenterPx = targetPx,
            TargetVelocityPx = targetVelocityPx,
            TargetAvailable = targetAvailable,
            HealthRatio = healthRatio,
            JustHit = justHit,
            AheadProbeBlocked = aheadBlocked,
            AheadNearBlocked = aheadNearBlocked,
            SelfBelowProbeBlocked = selfBelowBlocked,
            CollidedX = _ai102CollidedX,
            CollidedY = _ai102CollidedY,
            CollidedZ = _ai102CollidedZ,
            OldVelocityPx = _ai102OldVelocityPx,
        };
        _ai102CollidedX = false;
        _ai102CollidedY = false;
        _ai102CollidedZ = false;
        _ai102State = StepAi102SandElementalState(_ai102State, ctx);

        if (_ai102State.SandnadoSpawnRequested)
        {
            Ai102SandnadoSpawnRequests++;
            SpawnAi102SandnadoMarkers(target);
        }

        MoveAi102SandElementalTick(targetAvailable && target != null);
    }

    private void MoveAi102SandElementalTick(bool targetAvailable)
    {
        Vector3 preCollision = _ai102State.VelocityPx;
        _ai102OldVelocityPx = preCollision;
        Vector3 delta = preCollision * Ai102Pixel;
        Vector3 pos = GlobalPosition;
        if (Mathf.Abs(delta.X) > 0.0000001f)
        {
            Vector3 nextX = pos + new Vector3(delta.X, 0f, 0f);
            if (Ai102BoxBlockedAt(nextX))
            {
                _ai102CollidedX = true;
                _ai102State.VelocityPx.X = 0f;
            }
            else
            {
                pos.X = nextX.X;
            }
        }
        if (Mathf.Abs(delta.Z) > 0.0000001f)
        {
            Vector3 nextZ = pos + new Vector3(0f, 0f, delta.Z);
            if (Ai102BoxBlockedAt(nextZ))
            {
                _ai102CollidedZ = true;
                _ai102State.VelocityPx.Z = 0f;
            }
            else
            {
                pos.Z = nextZ.Z;
            }
        }
        if (Mathf.Abs(delta.Y) > 0.0000001f)
        {
            Vector3 nextY = pos + new Vector3(0f, delta.Y, 0f);
            if (Ai102BoxBlockedAt(nextY))
            {
                _ai102CollidedY = true;
                _ai102State.VelocityPx.Y = 0f;
            }
            else
            {
                pos.Y = nextY.Y;
            }
        }
        GlobalPosition = pos;
    }

    private void SpawnAi102SandnadoMarkers(Player? target)
    {
        var main = Player?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true ||
            target == null || !GodotObject.IsInstanceValid(target) ||
            main.Terrain == null)
            return;

        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 lead = targetCenter + new Vector3(
            target.Velocity.X * 0.5f, 0f, target.Velocity.Z * 0.5f);
        Vector3I leadCell = FluidSystem.WorldToCell(lead);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        var chosen = new System.Collections.Generic.List<Vector2I>();
        int found = 0;
        for (int attempt = 0; attempt < 1000 && chosen.Count < 3; attempt++)
        {
            int dx = GD.RandRange(-30, 30);
            int dz = GD.RandRange(-30, 30);
            int cellX = leadCell.X + dx;
            int cellZ = leadCell.Z + dz;
            bool tooClose = false;
            foreach (var prior in chosen)
            {
                if (new Vector2(prior.X - cellX, prior.Y - cellZ).Length() <
                    Ai102MarkerSpacingTiles)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            if (!TryFindAi102SandnadoMarkerCell(tool, leadCell, cellX, cellZ,
                out Vector3 markerCenter))
                continue;
            chosen.Add(new Vector2I(cellX, cellZ));
            found++;
            var marker = spawner.SpawnHostileProjectile(
                markerCenter, Vector3.Zero, new Color(0.96f, 0.82f, 0.43f),
                0, 1.0f, SandnadoProjectileState.MarkerDurationSeconds,
                target, "Projectile_658", 1,
                SandnadoProjectileState.SnapPixelSize, 1f, true,
                TypeId, this);
            if (marker != null)
                Ai102SandnadoMarkersSpawned++;
        }
        Ai102SandnadoColumnSitesFound += found;
    }

    private void Ai102ExpandVertically(VoxelTool tool, int cellX, int cellZ,
        int startRow, int maxExpandUp, int maxExpandDown,
        out int topRow, out int bottomRow)
    {
        topRow = startRow;
        bottomRow = startRow;
        for (int i = 0; i < maxExpandUp; i++)
        {
            if (Ai102CellSolidOnly(tool, cellX, topRow, cellZ))
                break;
            topRow--;
        }
        for (int i = 0; i < maxExpandDown; i++)
        {
            if (Ai102CellSolidOnly(tool, cellX, bottomRow, cellZ))
                break;
            bottomRow++;
        }
    }

    private bool TryFindAi102SandnadoMarkerCell(VoxelTool tool,
        Vector3I targetCell, int cellX, int cellZ, out Vector3 markerCenter)
    {
        markerCenter = Vector3.Zero;
        int targetRow = -targetCell.Y;
        int startRow = targetRow - 20;
        Ai102ExpandVertically(tool, cellX, cellZ, startRow, 1, 51,
            out _, out int bottomRow);
        int markerRow = bottomRow - 15;
        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oz = -1; oz <= 1; oz++)
            {
                Ai102ExpandVertically(tool, cellX + ox, cellZ + oz,
                    markerRow, 15, 15, out int topRow, out int bottomRow2);
                topRow++;
                bottomRow2--;
                if (bottomRow2 - topRow < 20)
                    return false;
            }
        }
        int cellY = -markerRow;
        markerCenter = new Vector3(
            (cellX + 0.5f) * FluidSystem.CellSize,
            (cellY + 0.5f) * FluidSystem.CellSize,
            (cellZ + 0.5f) * FluidSystem.CellSize);
        return true;
    }

    private void TickAi102SandElemental(float dt)
    {
        if (!_ai102SandElementalActive || IsDead || dt <= 0f) return;
        _ai102TickAccumulator += dt * 60f;
        int steps = (int)_ai102TickAccumulator;
        if (steps <= 0) return;
        _ai102TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            bool justHit = _ai102JustHit;
            _ai102JustHit = false;
            StepAi102RuntimeTick(justHit);
        }
    }

    private bool _ai102JustHit;

    public void ResetAi102SandElementalForTest()
    {
        _ai102State = new Ai102SandElementalState
        {
            Ai0 = 0f,
            LocalAi2 = 0f,
            Heading = Vector3.Right,
            Direction = 1,
            DirectionY = 1,
        };
        _ai102TickAccumulator = 0f;
        _ai102Initialized = false;
        _ai102CollidedX = false;
        _ai102CollidedY = false;
        _ai102CollidedZ = false;
        _ai102OldVelocityPx = Vector3.Zero;
        _ai102JustHit = false;
        Ai102SandnadoSpawnRequests = 0;
        Ai102SandnadoMarkersSpawned = 0;
        Ai102SandnadoColumnSitesFound = 0;
    }

    public void SetAi102SandElementalStateForTest(float ai0, float localAi2,
        Vector3 velocityPx, int direction = 1, int directionY = 1,
        Vector3 headingPx = default)
    {
        _ai102State.Ai0 = ai0;
        _ai102State.LocalAi2 = localAi2;
        _ai102State.VelocityPx = velocityPx;
        _ai102State.Direction = direction;
        _ai102State.DirectionY = directionY;
        _ai102State.Heading = headingPx.LengthSquared() > 0.0000001f
            ? headingPx.Normalized()
            : Vector3.Right;
        _ai102State.LastPositionPx = GlobalPosition / Ai102Pixel;
        _ai102Initialized = true;
        _ai102CollidedX = false;
        _ai102CollidedY = false;
        _ai102CollidedZ = false;
        _ai102OldVelocityPx = Vector3.Zero;
    }

    public void AdvanceAi102SandElementalForTest(int ticks)
    {
        if (!_ai102SandElementalActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _ai102JustHit;
            _ai102JustHit = false;
            StepAi102RuntimeTick(justHit);
        }
    }

    public void TriggerAi102SandElementalHitForTest() => _ai102JustHit = true;
}
