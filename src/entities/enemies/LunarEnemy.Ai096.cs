using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 407 Flow Invader (StardustFlowInvader, NPC.cs SetDefaults
/// 12692-12704, AI_096 33318-33354). Hovers toward a point 250 px above the
/// player center: desired velocity is current velocity when the target point
/// is under 20 px away, normalized * 5 * 0.35 under 40 px, * 5 * 0.65 under
/// 80 px, and normalized * 5 otherwise. SimpleFlyMovement steers each axis by
/// 0.15 px/tick (double step when crossing zero). Rotation state equals
/// velocity.X * 0.1. ai[0] increments each tick; at 70 it resets to 0 and fires
/// Projectile 539 (damage 60, 4 frames, 10 s life, initial velocity generated
/// from the vanilla downward half-circle distribution |X| >= 1.5). Runtime
/// uses BossHazardProjectile with 3.5 s homing delay and 16 px/tick homing
/// speed as an approximation of AI_102's parent-follow then player snap.
/// </summary>
public partial class LunarEnemy
{
    public struct Ai096State
    {
        public float Ai0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public float Rotation;
        public bool SpawnProjectile;
        public Vector3 ProjectileVelocityPx;
    }

    public struct Ai096StepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool TargetAvailable;
        public Vector3 ProjectileVelocityPx;
    }

    public const float Ai096Pixel = 0.03125f;
    public const float Ai096MaxSpeedPx = 5f;
    public const float Ai096AccelPx = 0.15f;
    public const float Ai096FarDistancePx = 80f;
    public const float Ai096MidDistancePx = 40f;
    public const float Ai096NearDistancePx = 20f;
    public const float Ai096MidSpeedFactor = 0.65f;
    public const float Ai096NearSpeedFactor = 0.35f;
    public const float Ai096HoverOffsetPx = 250f;
    public const float Ai096FireCycleTicks = 70f;
    public const float Ai096RotationFactor = 0.1f;
    public const int Ai096ProjectileDamage = 60;
    public const float Ai096ProjectileLifeSeconds = 10f;
    public const float Ai096ProjectilePixelSize = 0.03f;
    public const int Ai096ProjectileFrames = 4;
    public const float Ai096ProjectileFps = 15f;
    public const float Ai096ProjectileHomingDelaySeconds = 3.5f;
    public const float Ai096ProjectileHomingSpeedPx = 16f;
    public const float Ai096ProjectileHomingTurnRate = 1000f;
    public const float Ai096ProjectileHorizontalMinPx = 1.5f;
    public const float Ai096ProjectileHorizontalMaxPx = 5f;
    public const float Ai096ProjectileVerticalMaxPx = 3f;
    public const float Ai096ProjectileInitialScaleMin = 0.8f;

    private bool _ai096Active;
    private Ai096State _ai096State;
    private float _ai096TickAccumulator;

    public bool IsAi096FlowInvader => _ai096Active;
    public float Ai096Ai0 => _ai096State.Ai0;
    public Vector3 Ai096VelocityPx => _ai096State.VelocityPx;
    public float Ai096RotationRadians => _ai096State.Rotation;
    public int Ai096ProjectilesFired { get; private set; }

    private void ConfigureLunarAi096()
    {
        _ai096Active = TypeId == "StardustFlowInvader";
        if (!_ai096Active) return;
        _ai096State = default;
        _ai096TickAccumulator = 0f;
        Ai096ProjectilesFired = 0;
        CollisionMask = 1;
    }

    private static void Ai096SteerAxis(ref float velocity, float desired, float accel)
    {
        if (velocity < desired)
        {
            velocity += accel;
            if (velocity < 0f && desired > 0f)
                velocity += accel;
        }
        else if (velocity > desired)
        {
            velocity -= accel;
            if (velocity > 0f && desired < 0f)
                velocity -= accel;
        }
    }

    /// <summary>One fixed 60 Hz AI_096 tick (pure).</summary>
    public static Ai096State StepAi096State(Ai096State state, Ai096StepContext ctx)
    {
        state.SpawnProjectile = false;
        state.ProjectileVelocityPx = Vector3.Zero;
        if (ctx.TargetAvailable)
        {
            Vector3 desired = ctx.PlayerCenterPx - ctx.SelfCenterPx +
                new Vector3(0f, Ai096HoverOffsetPx, 0f);
            float distance = desired.Length();
            if (distance < Ai096NearDistancePx)
            {
                desired = state.VelocityPx;
            }
            else if (distance < Ai096MidDistancePx)
            {
                desired = distance > 1e-6f
                    ? desired / distance * (Ai096MaxSpeedPx * Ai096NearSpeedFactor)
                    : Vector3.Zero;
            }
            else if (distance < Ai096FarDistancePx)
            {
                desired = distance > 1e-6f
                    ? desired / distance * (Ai096MaxSpeedPx * Ai096MidSpeedFactor)
                    : Vector3.Zero;
            }
            else
            {
                desired = desired / distance * Ai096MaxSpeedPx;
            }
            Ai096SteerAxis(ref state.VelocityPx.X, desired.X, Ai096AccelPx);
            Ai096SteerAxis(ref state.VelocityPx.Y, desired.Y, Ai096AccelPx);
            Ai096SteerAxis(ref state.VelocityPx.Z, desired.Z, Ai096AccelPx);
        }

        state.Rotation = state.VelocityPx.X * Ai096RotationFactor;
        state.Ai0 += 1f;
        if (state.Ai0 >= Ai096FireCycleTicks)
        {
            state.Ai0 = 0f;
            state.SpawnProjectile = true;
            state.ProjectileVelocityPx = ctx.ProjectileVelocityPx;
        }
        return state;
    }

    /// <summary>Vanilla downward half-circle Projectile 539 initial velocity,
    /// extended horizontally to a random XZ direction.</summary>
    public static Vector3 GenerateAi096ProjectileVelocityPx()
    {
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            float theta = (float)GD.RandRange(-Mathf.Pi / 2.0, Mathf.Pi / 2.0);
            float horizontalSpeed = Ai096ProjectileHorizontalMaxPx * Mathf.Abs(Mathf.Sin(theta));
            if (horizontalSpeed < Ai096ProjectileHorizontalMinPx) continue;
            float verticalDown = Ai096ProjectileVerticalMaxPx * Mathf.Cos(theta);
            float phi = (float)GD.RandRange(0.0, Mathf.Tau);
            Vector3 horizontal = new(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
            return horizontal * horizontalSpeed + Vector3.Down * verticalDown;
        }
        return new Vector3(Ai096ProjectileHorizontalMinPx, 0f, 0f);
    }

    private bool TryTickLunarAi096(float dt)
    {
        if (!_ai096Active || IsDead) return false;
        _ai096TickAccumulator += dt * 60f;
        int steps = (int)_ai096TickAccumulator;
        if (steps <= 0) return true;
        _ai096TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi096RuntimeTick();
        }
        return true;
    }

    private void StepLunarAi096RuntimeTick()
    {
        Player? target = Player;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        Vector3 projectileVelocity = _ai096State.Ai0 >= Ai096FireCycleTicks - 1f
            ? GenerateAi096ProjectileVelocityPx()
            : Vector3.Zero;
        var ctx = new Ai096StepContext
        {
            SelfCenterPx = GlobalPosition / Ai096Pixel,
            PlayerCenterPx = playerCenter / Ai096Pixel,
            TargetAvailable = targetAvailable,
            ProjectileVelocityPx = projectileVelocity,
        };
        _ai096State = StepAi096State(_ai096State, ctx);
        if (_ai096State.SpawnProjectile && target != null)
            SpawnAi096Projectile(target, _ai096State.ProjectileVelocityPx);
        Vector3 motion = _ai096State.VelocityPx * Ai096Pixel;
        if (CollisionMask != 0)
        {
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (Mathf.Abs(normal.X) > 0.01f)
                    _ai096State.VelocityPx.X *= -0.5f;
                if (Mathf.Abs(normal.Y) > 0.01f)
                    _ai096State.VelocityPx.Y *= -0.5f;
                if (Mathf.Abs(normal.Z) > 0.01f)
                    _ai096State.VelocityPx.Z *= -0.5f;
            }
        }
        else
        {
            GlobalPosition += motion;
        }
    }

    private void SpawnAi096Projectile(Player target, Vector3 velocityPx)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        if (velocityPx.LengthSquared() < 1e-8f)
            velocityPx = GenerateAi096ProjectileVelocityPx();
        Vector3 worldVelocity = velocityPx * Ai096Pixel * 60f;
        var projectile = spawner.SpawnHostileProjectile(
            GlobalPosition,
            worldVelocity,
            new Color(0.55f, 0.9f, 0.75f),
            Ai096ProjectileDamage,
            0.35f,
            Ai096ProjectileLifeSeconds,
            target,
            "Projectile_539",
            Ai096ProjectileFrames,
            Ai096ProjectilePixelSize,
            Ai096ProjectileFps,
            false,
            TypeId,
            this);
        if (projectile == null) return;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
        projectile.HomingDelaySeconds = 0f;
        projectile.HomingTargetSpeed = 0f;
        projectile.HomingTurnRatePerSecond = 0f;
        projectile.VanillaProjectile539 = true;
        projectile.ParentEntity = this;
        Ai096ProjectilesFired++;
    }

    public void ResetLunarAi096StateForTest()
    {
        _ai096State = default;
        _ai096TickAccumulator = 0f;
        Ai096ProjectilesFired = 0;
    }

    public void SetLunarAi096StateForTest(float ai0, Vector3 velocityPx)
    {
        _ai096State = new Ai096State
        {
            Ai0 = ai0,
            VelocityPx = velocityPx,
        };
    }

    public void AdvanceLunarAi096ForTest(int ticks)
    {
        if (!_ai096Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi096RuntimeTick();
        }
    }
}
