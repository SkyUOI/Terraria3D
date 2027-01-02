using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 63 Blue Jellyfish, 64 Pink Jellyfish, 103 Green Jellyfish, 242
/// Blood Jelly, 221 Squid and 256 Fungo Fish (NPC.cs aiStyle 18 block
/// 20435-20639). noGravity tile-colliding swimmers: in water they drift along
/// facing direction with +0.02/tick, bob vertically via ai[0] +-0.01 capped 1
/// (over 1.2 damped 0.99), and when the player is also wet with line of sight
/// they damp velocity then charge at 7 px/tick (Green Jellyfish 9). Expert+
/// Jellyfish/Blood Jelly (63/64/103/242) arm a DamageImmune shock state when wet
/// for 420 ticks, lasting 120 ticks after arm. Out of water they fall at 0.2/tick
/// gravity capped 10, damp horizontal speed on ground by 0.98 and stop under
/// 0.01. Wall/floor collisions flip horizontal velocity/facing or vertical
/// velocity/bob direction.
/// </summary>
public partial class Enemy
{
    public enum JellyfishArchetype
    {
        None,
        BlueJellyfish,
        PinkJellyfish,
        GreenJellyfish,
        BloodJelly,
        Squid,
        FungoFish,
    }

    public readonly record struct JellyfishSpec(
        bool ExpertShockEligible,
        float ChargeSpeedPx,
        float ChargeDamp,
        float ChargeStopThresholdPx);

    public struct JellyfishState
    {
        public Vector3 VelocityPx;       // Godot X/Y-up/Z pixels per tick
        public int BobDirection;         // vanilla ai[0]
        public bool ShockArmed;          // vanilla ai[1] == 1
        public float ShockTimer;         // vanilla ai[2]
        public Vector3 FacingDirection;  // horizontal XZ unit drift direction
        public float RotationRadians;
        public bool ChasingPlayer;
        public bool ShockInvulnerable;
    }

    public const float JellyfishPixel = 0.03125f;
    public const float JellyfishDriftAccelPx = 0.02f;
    public const float JellyfishHorizontalCapPx = 1f;
    public const float JellyfishHorizontalOverCapDamp = 0.95f;
    public const float JellyfishBobAccelPx = 0.01f;
    public const float JellyfishBobFlipPx = 1f;
    public const float JellyfishBobOverDampThresholdPx = 1.2f;
    public const float JellyfishBobOverDamp = 0.99f;
    public const float JellyfishOutGravityPx = 0.2f;
    public const float JellyfishOutMaxFallPx = 10f;
    public const float JellyfishGroundDamp = 0.98f;
    public const float JellyfishGroundStopPx = 0.01f;
    public const float JellyfishShockArmTicks = 420f;
    public const float JellyfishShockDurationTicks = 120f;
    public const float JellyfishShockNearRangePx = 150f;

    private bool _jellyfishActive;
    private JellyfishArchetype _jellyfishKind;
    private JellyfishSpec _jellyfishSpec;
    private JellyfishState _jellyfishState;
    private float _jellyfishTickAccumulator;

    public bool IsJellyfish => _jellyfishActive;
    public JellyfishArchetype JellyfishKind => _jellyfishKind;
    public int JellyfishBobDirection => _jellyfishState.BobDirection;
    public bool JellyfishShockArmed => _jellyfishState.ShockArmed;
    public float JellyfishShockTimer => _jellyfishState.ShockTimer;
    public bool JellyfishChasingPlayer => _jellyfishState.ChasingPlayer;
    public bool JellyfishShockInvulnerable => _jellyfishState.ShockInvulnerable;
    public Vector3 JellyfishVelocityPx => _jellyfishState.VelocityPx;
    public float JellyfishRotationRadians => _jellyfishState.RotationRadians;

    public static JellyfishSpec GetJellyfishSpec(JellyfishArchetype kind) => kind switch
    {
        JellyfishArchetype.BlueJellyfish => new(true, 7f, 0.98f, 0.2f),
        JellyfishArchetype.PinkJellyfish => new(true, 7f, 0.98f, 0.2f),
        JellyfishArchetype.GreenJellyfish => new(true, 9f, 0.98f * 0.98f, 0.6f),
        JellyfishArchetype.BloodJelly => new(true, 7f, 0.98f * 0.995f, 3f),
        JellyfishArchetype.Squid => new(false, 7f, 0.98f * 0.99f, 1f),
        JellyfishArchetype.FungoFish => new(false, 7f, 0.98f, 0.2f),
        _ => default,
    };

    private void ConfigureJellyfish()
    {
        _jellyfishKind = TypeId switch
        {
            "BlueJellyfish" => JellyfishArchetype.BlueJellyfish,
            "PinkJellyfish" => JellyfishArchetype.PinkJellyfish,
            "GreenJellyfish" => JellyfishArchetype.GreenJellyfish,
            "BloodJelly" => JellyfishArchetype.BloodJelly,
            "Squid" => JellyfishArchetype.Squid,
            "FungoFish" => JellyfishArchetype.FungoFish,
            _ => JellyfishArchetype.None,
        };
        _jellyfishActive = _jellyfishKind != JellyfishArchetype.None;
        if (!_jellyfishActive) return;
        _jellyfishSpec = GetJellyfishSpec(_jellyfishKind);
        _jellyfishState = default;
        _jellyfishTickAccumulator = 0f;
        IsFlying = true;
        DamageImmune = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_018 jellyfish tick (collisions/position handled by runtime).</summary>
    public static JellyfishState StepJellyfishState(JellyfishState state, Vector3 toTargetPx,
        JellyfishSpec spec, bool wet, bool playerWet, bool canHitPlayer, bool expertMode,
        bool grounded)
    {
        float distancePx = toTargetPx.Length();
        bool shockInvulnerable = wet && state.ShockArmed;
        state.ShockInvulnerable = shockInvulnerable;
        if (spec.ExpertShockEligible && expertMode)
        {
            if (wet)
            {
                if (playerWet && canHitPlayer && distancePx < JellyfishShockNearRangePx)
                {
                    if (!state.ShockArmed) state.ShockTimer += 2f;
                    else state.ShockTimer -= 0.25f;
                }
                if (shockInvulnerable)
                {
                    state.ShockTimer += 1f;
                    if (state.ShockTimer >= JellyfishShockDurationTicks)
                        state.ShockArmed = false;
                }
                else
                {
                    state.ShockTimer += 1f;
                    if (state.ShockTimer >= JellyfishShockArmTicks)
                    {
                        state.ShockArmed = true;
                        state.ShockTimer = 0f;
                    }
                }
            }
            else
            {
                state.ShockArmed = false;
                state.ShockTimer = 0f;
            }
        }
        else if (!wet)
        {
            state.ShockArmed = false;
            state.ShockTimer = 0f;
        }
        if (shockInvulnerable)
        {
            state.ChasingPlayer = false;
            return state;
        }

        if (wet)
        {
            Vector3 facingHorizontal = new(state.FacingDirection.X, 0f, state.FacingDirection.Z);
            if (facingHorizontal.LengthSquared() < 0.0001f)
            {
                Vector3 toward = new(toTargetPx.X, 0f, toTargetPx.Z);
                facingHorizontal = toward.LengthSquared() > 0.0001f
                    ? toward.Normalized()
                    : new Vector3(1f, 0f, 0f);
                state.FacingDirection = facingHorizontal;
            }
            if (playerWet && canHitPlayer)
            {
                state.ChasingPlayer = true;
                state.VelocityPx *= spec.ChargeDamp;
                float stop = spec.ChargeStopThresholdPx;
                if (Mathf.Abs(state.VelocityPx.X) < stop && Mathf.Abs(state.VelocityPx.Y) < stop &&
                    Mathf.Abs(state.VelocityPx.Z) < stop)
                {
                    state.VelocityPx = distancePx > 0.0001f
                        ? toTargetPx / distancePx * spec.ChargeSpeedPx
                        : Vector3.Zero;
                }
                state.RotationRadians = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X) +
                    Mathf.Pi / 2f;
                return state;
            }

            state.ChasingPlayer = false;
            state.VelocityPx += state.FacingDirection * JellyfishDriftAccelPx;
            state.RotationRadians = state.VelocityPx.X * 0.4f;
            Vector3 horizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            if (horizontal.Length() > JellyfishHorizontalCapPx)
            {
                horizontal *= JellyfishHorizontalOverCapDamp;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
            }
            if (state.BobDirection == -1)
            {
                state.VelocityPx.Y += JellyfishBobAccelPx;
                if (state.VelocityPx.Y > JellyfishBobFlipPx)
                    state.BobDirection = 1;
            }
            else
            {
                state.VelocityPx.Y -= JellyfishBobAccelPx;
                if (state.VelocityPx.Y < -JellyfishBobFlipPx)
                    state.BobDirection = -1;
            }
            if (Mathf.Abs(state.VelocityPx.Y) > JellyfishBobOverDampThresholdPx)
                state.VelocityPx.Y *= JellyfishBobOverDamp;
            return state;
        }

        // Out of water: flop/fall with 0.2 px/tick^2 gravity capped at 10.
        state.ChasingPlayer = false;
        state.ShockInvulnerable = false;
        state.RotationRadians += state.VelocityPx.X * 0.1f;
        if (grounded)
        {
            state.VelocityPx.Y = 0f;
            Vector3 horizontal = new(state.VelocityPx.X * JellyfishGroundDamp, 0f,
                state.VelocityPx.Z * JellyfishGroundDamp);
            if (horizontal.Length() < JellyfishGroundStopPx)
                horizontal = Vector3.Zero;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
        }
        state.VelocityPx.Y -= JellyfishOutGravityPx;
        if (state.VelocityPx.Y < -JellyfishOutMaxFallPx)
            state.VelocityPx.Y = -JellyfishOutMaxFallPx;
        state.BobDirection = 1;
        return state;
    }

    private float JellyfishColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.4f;
    }

    private bool ProbeJellyfishGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = JellyfishColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.08f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private Vector2 JellyfishBodyHalfExtentsWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (HitCollider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(0.45f, 0.6f);
    }

    private bool JellyfishSelfInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla Collision.WetCollision sets wet for any liquid (water, honey,
        // lava, shimmer) across the NPC body rectangle.
        Vector2 half = JellyfishBodyHalfExtentsWorld();
        float hx = Mathf.Max(0.05f, half.X * 0.9f);
        float hy = Mathf.Max(0.05f, half.Y * 0.9f);
        Vector3 center = GlobalPosition;
        if (fluids.GetFluidAt(center) != FluidType.None) return true;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 probe = center + new Vector3(sx * hx, sy * hy, sz * hx);
                    if (fluids.GetFluidAt(probe) != FluidType.None) return true;
                }
            }
        }
        return false;
    }

    private bool JellyfishPlayerInWater(Player target)
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla player.wet covers the full player hitbox in any liquid.
        Vector3 feet = target.GlobalPosition;
        return fluids.GetFluidAt(feet + Vector3.Up * 0.1f) != FluidType.None ||
            fluids.GetFluidAt(feet + Vector3.Up * 0.5f) != FluidType.None ||
            fluids.GetFluidAt(feet + Vector3.Up * 0.8f) != FluidType.None;
    }

    private bool JellyfishCanHit(Player target, Vector3 from, Vector3 to)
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

    private void TickJellyfish(float dt)
    {
        if (!_jellyfishActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _jellyfishTickAccumulator += dt * 60f;
        int steps = (int)_jellyfishTickAccumulator;
        if (steps <= 0) return;
        _jellyfishTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepJellyfishTick(target);
        }
    }

    private void StepJellyfishTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / JellyfishPixel;
        bool wet = JellyfishSelfInWater();
        bool playerWet = JellyfishPlayerInWater(target);
        bool canHit = JellyfishCanHit(target, GlobalPosition, targetCenter);
        string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        bool grounded = ProbeJellyfishGrounded();
        _jellyfishState = StepJellyfishState(_jellyfishState, toTargetPx, _jellyfishSpec, wet,
            playerWet, canHit && target.IsDead == false, expert, grounded);
        DamageImmune = _jellyfishState.ShockInvulnerable;

        Vector3 motion = _jellyfishState.VelocityPx * JellyfishPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (wet)
        {
            if (normal.Y > 0.5f && _jellyfishState.VelocityPx.Y <= 0f)
            {
                _jellyfishState.VelocityPx.Y = Mathf.Abs(_jellyfishState.VelocityPx.Y);
                _jellyfishState.BobDirection = -1;
            }
            else if (normal.Y < -0.5f && _jellyfishState.VelocityPx.Y >= 0f)
            {
                _jellyfishState.VelocityPx.Y = -Mathf.Abs(_jellyfishState.VelocityPx.Y);
                _jellyfishState.BobDirection = 1;
            }
            Vector3 nXZ = new(normal.X, 0f, normal.Z);
            if (nXZ.LengthSquared() > 0.01f)
            {
                nXZ = nXZ.Normalized();
                Vector3 h = new(_jellyfishState.VelocityPx.X, 0f, _jellyfishState.VelocityPx.Z);
                float into = h.Dot(nXZ);
                if (into < 0f)
                    h -= 2f * into * nXZ;
                _jellyfishState.VelocityPx.X = h.X;
                _jellyfishState.VelocityPx.Z = h.Z;
                Vector3 facing = new(_jellyfishState.FacingDirection.X, 0f,
                    _jellyfishState.FacingDirection.Z);
                float facingInto = facing.Dot(nXZ);
                if (facingInto < 0f)
                    facing -= 2f * facingInto * nXZ;
                _jellyfishState.FacingDirection = facing.LengthSquared() > 0.0001f
                    ? facing.Normalized()
                    : -nXZ;
            }
        }
        else if (normal.Y > 0.5f && _jellyfishState.VelocityPx.Y <= 0f)
        {
            _jellyfishState.VelocityPx.Y = 0f;
        }
    }

    public void ResetJellyfishStateForTest()
    {
        _jellyfishState = default;
        _jellyfishTickAccumulator = 0f;
        DamageImmune = false;
    }

    public void SetJellyfishStateForTest(int bobDirection, Vector3 velocityPx, bool shockArmed,
        float shockTimer)
    {
        _jellyfishState.BobDirection = bobDirection;
        _jellyfishState.VelocityPx = velocityPx;
        _jellyfishState.ShockArmed = shockArmed;
        _jellyfishState.ShockTimer = shockTimer;
    }

    public void SetJellyfishFacingForTest(float x, float z)
    {
        Vector3 f = new(x, 0f, z);
        _jellyfishState.FacingDirection = f.LengthSquared() > 0.0001f ? f.Normalized() : new Vector3(1f, 0f, 0f);
    }

    public void AdvanceJellyfishForTest(int ticks)
    {
        if (!_jellyfishActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepJellyfishTick(target);
        }
    }
}
