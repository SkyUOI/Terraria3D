using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 85 Mimic and NPC 629 Ice Mimic (NPC.cs SetDefaults 7869-7884 /
/// 14554-14570, aiStyle 25 block 21572-21649). Dormant chest mimic (ai[0]==0)
/// with ai[3] depth band (1 surface, 2 underground, 3 underworld) wakes when
/// moved, falling faster than 0.3 px/tick, when the player enters the 100 px
/// expanded trigger box, or when damaged. On the ground it counts ai[2] for
/// 12 ticks (ai[1]==0) or 20 ticks (ai[1]==1), then sits facing the player,
/// increments ai[1] and alternates a dir*2.5 / up 8 px/tick high jump
/// (ai[1]==2 -> reset 0) with a dir*3.5 / up 4 px/tick low jump. Airborne it
/// accelerates horizontally toward the player up to 1 px/tick by 0.1/tick;
/// gravity is 0.3 px/tick^2.
/// </summary>
public partial class Enemy
{
    public const float MimicPixel = 0.03125f;
    public const float MimicHalfSizePx = 12f;
    public const float MimicTriggerBoxPx = 100f;
    public const float MimicPlayerHalfWidthPx = 10f;
    public const float MimicPlayerHalfHeightPx = 21f;
    public const float MimicGravityPxPerTickSq = 0.3f;
    public const float MimicMaxFallSpeedPx = 10f;
    public const float MimicAirAccelPx = 0.1f;
    public const float MimicAirTargetSpeedPx = 1f;
    public const int MimicLowJumpDelayTicks = 12;
    public const int MimicHighJumpDelayTicks = 20;
    public const float MimicGroundDamp = 0.9f;
    public const float MimicInitialXOffsetPx = 8f;

    /// <summary>Vanilla AI_025 21579-21594: type 341/629 force ai[3] = 1.</summary>
    public static int ResolveMimicDepthBand(string? typeId, int detectedBand) =>
        typeId is "PresentMimic" or "IceMimic" ? 1 : detectedBand;

    /// <summary>Initial ai[3]==0 setup moves position.X += 8px before band detection.</summary>
    public static float MimicInitialXOffsetWorld => MimicInitialXOffsetPx * MimicPixel;

    public struct MimicState
    {
        public float Awake;          // vanilla ai[0] (0 dormant, 1 awake)
        public int JumpCycle;        // vanilla ai[1] (0/1 alternating jump)
        public float GroundTimer;    // vanilla ai[2]
        public int DepthBand;        // vanilla ai[3] (1 surface, 2 underground, 3 underworld)
        public Vector3 VelocityPx;   // Godot axes, pixels per tick (Y up)
        public int FacingSign;       // vanilla direction (1 right, -1 left)
        public bool Grounded;
        public bool JumpedThisTick;  // vanilla velocity assignment this tick
    }

    private bool _mimicActive;
    private MimicState _mimicState;
    private float _mimicTickAccumulator;

    public bool IsMimic => _mimicActive;
    public float MimicAwake => _mimicState.Awake;
    public int MimicJumpCycle => _mimicState.JumpCycle;
    public float MimicGroundTimer => _mimicState.GroundTimer;
    public int MimicDepthBand => _mimicState.DepthBand;
    public Vector3 MimicVelocityPx => _mimicState.VelocityPx;
    public int MimicFacingSign => _mimicState.FacingSign;
    public bool MimicGrounded => _mimicState.Grounded;

    private void ConfigureMimic()
    {
        _mimicActive = TypeId is "Mimic" or "IceMimic";
        if (!_mimicActive) return;
        _mimicState = default;
        _mimicTickAccumulator = 0f;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_025 state tick (gravity/collision handled by runtime).</summary>
    public static MimicState StepMimicState(MimicState state, Vector3 toTargetPx, bool grounded,
        bool damaged, bool playerInTriggerBox, bool noTargetAcquire = false)
    {
        state.JumpedThisTick = false;
        Vector3 towardDir;
        if (noTargetAcquire)
        {
            if (state.FacingSign == 0)
                state.FacingSign = -1;
            towardDir = new Vector3(state.FacingSign, 0f, 0f);
        }
        else
        {
            Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
            float horizontalLength = horizontal.Length();
            if (horizontalLength > 0.0001f)
                towardDir = horizontal / horizontalLength;
            else
                towardDir = new Vector3(state.FacingSign == 0 ? -1f : state.FacingSign, 0f, 0f);
            state.FacingSign = toTargetPx.X >= 0f ? 1 : -1;
        }
        state.Grounded = grounded;

        if (state.Awake == 0f)
        {
            // Vanilla: velocity.X != 0, velocity.Y < 0 (rising), or velocity.Y > 0.3 (falling)
            if (Mathf.Abs(state.VelocityPx.X) > 0.0001f || Mathf.Abs(state.VelocityPx.Z) > 0.0001f ||
                state.VelocityPx.Y > 0f || state.VelocityPx.Y < -0.3f)
            {
                state.Awake = 1f;
                return state;
            }
            if (playerInTriggerBox || damaged)
                state.Awake = 1f;
            return state;
        }

        if (grounded)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y = 0f;
            state.GroundTimer += 1f;
            int delay = state.JumpCycle == 0 ? MimicLowJumpDelayTicks : MimicHighJumpDelayTicks;
            if (state.GroundTimer < delay)
            {
                state.VelocityPx.X *= MimicGroundDamp;
                state.VelocityPx.Z *= MimicGroundDamp;
                return state;
            }
            state.GroundTimer = 0f;
            state.JumpCycle += 1;
            state.JumpedThisTick = true;
            if (state.JumpCycle == 2)
            {
                state.VelocityPx = new Vector3(towardDir.X * 2.5f, 8f, towardDir.Z * 2.5f);
                state.JumpCycle = 0;
            }
            else
            {
                state.VelocityPx = new Vector3(towardDir.X * 3.5f, 4f, towardDir.Z * 3.5f);
            }
            state.Grounded = false;
            return state;
        }

        float along = state.VelocityPx.X * towardDir.X + state.VelocityPx.Z * towardDir.Z;
        if (along < MimicAirTargetSpeedPx)
        {
            state.VelocityPx.X += towardDir.X * MimicAirAccelPx;
            state.VelocityPx.Z += towardDir.Z * MimicAirAccelPx;
        }
        return state;
    }

    private int DetectMimicDepthBand()
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return 1;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        var voxel = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        DepthLayer layer = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
        return layer switch
        {
            DepthLayer.Underworld => 3,
            DepthLayer.Surface => 1,
            _ => 2,
        };
    }

    private float MimicColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.4f;
    }

    private bool ProbeMimicGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = MimicColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.08f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool MimicPlayerInTriggerBox(Vector3 toTargetPx)
    {
        float maxX = MimicHalfSizePx + MimicTriggerBoxPx + MimicPlayerHalfWidthPx;
        float maxY = MimicHalfSizePx + MimicTriggerBoxPx + MimicPlayerHalfHeightPx;
        return Mathf.Abs(toTargetPx.X) <= maxX && Mathf.Abs(toTargetPx.Z) <= maxX &&
            Mathf.Abs(toTargetPx.Y) <= maxY;
    }

    private void TickMimic(float dt)
    {
        if (!_mimicActive || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found) return;
        _mimicTickAccumulator += dt * 60f;
        int steps = (int)_mimicTickAccumulator;
        if (steps <= 0) return;
        _mimicTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepMimicTick(aggroTarget.Position);
        }
    }

    private void StepMimicTick(Player target) => StepMimicTick(target.GlobalPosition);

    private void StepMimicTick(Vector3 targetPos)
    {
        if (_mimicState.DepthBand == 0)
        {
            // Vanilla AI_025: ai[3]==0 initialization moves X +8px, then resolves
            // depth band; Present Mimic/Ice Mimic force ai[3]=1.
            GlobalPosition += Vector3.Right * MimicInitialXOffsetWorld;
            int detectedBand = TypeId == "IceMimic" ? 1 : DetectMimicDepthBand();
            _mimicState.DepthBand = ResolveMimicDepthBand(TypeId, detectedBand);
        }
        bool grounded = ProbeMimicGrounded();
        Vector3 selfCenter = GlobalPosition;
        Vector3 playerCenter = targetPos + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (playerCenter - selfCenter) / MimicPixel;
        bool inTriggerBox = MimicPlayerInTriggerBox(toTargetPx);
        bool damaged = Health != null && Health.CurrentHealth < Health.MaxHealth;

        if (!grounded)
        {
            _mimicState.VelocityPx.Y -= MimicGravityPxPerTickSq;
            if (_mimicState.VelocityPx.Y < -MimicMaxFallSpeedPx)
                _mimicState.VelocityPx.Y = -MimicMaxFallSpeedPx;
        }
        _mimicState = StepMimicState(_mimicState, toTargetPx, grounded, damaged, inTriggerBox);
        if (grounded && _mimicState.VelocityPx.Y < 0f)
            _mimicState.VelocityPx.Y = 0f;

        Vector3 motion = _mimicState.VelocityPx * MimicPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _mimicState.VelocityPx.Y <= 0f)
        {
            _mimicState.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _mimicState.VelocityPx.Y > 0f)
        {
            _mimicState.VelocityPx.Y = 0f;
        }
        else if (Mathf.Abs(normal.Y) < 0.5f)
        {
            Vector3 n = new(normal.X, 0f, normal.Z);
            if (n.LengthSquared() > 0.01f)
            {
                n = n.Normalized();
                float into = _mimicState.VelocityPx.X * n.X + _mimicState.VelocityPx.Z * n.Z;
                if (into < 0f)
                {
                    _mimicState.VelocityPx.X -= into * n.X;
                    _mimicState.VelocityPx.Z -= into * n.Z;
                }
            }
        }
    }

    public void ResetMimicStateForTest()
    {
        _mimicState = default;
        _mimicTickAccumulator = 0f;
    }

    public void SetMimicStateForTest(float awake, int jumpCycle, float groundTimer, bool grounded)
    {
        _mimicState.Awake = awake;
        _mimicState.JumpCycle = jumpCycle;
        _mimicState.GroundTimer = groundTimer;
        _mimicState.Grounded = grounded;
    }

    public void SetMimicVelocityForTest(Vector3 velocityPx) =>
        _mimicState.VelocityPx = velocityPx;

    public void AdvanceMimicForTest(int ticks)
    {
        if (!_mimicActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepMimicTick(target);
        }
    }
}
