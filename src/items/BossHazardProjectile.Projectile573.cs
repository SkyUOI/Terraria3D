using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 573 (Nebula Predictor orb) AI_102 case 573
/// (Projectile.cs 5527-5534, 28541-28745): charge for 90 ticks with tiny
/// initial velocity, then aim at the owner NPC 424's target (or the closest
/// player if the owner is gone) with +-50 jitter / independent 0.8..1.2
/// axis scales and fly straight at 20 px/tick.
/// </summary>
public partial class BossHazardProjectile
{
    public const float Projectile573ChargeTicks = 90f;
    public const float Projectile573FireSpeedPx = 20f;

    public struct Projectile573State
    {
        public float Ai0;
        public bool Fired;
        public bool FireTriggered;
        public Vector3 VelocityPx;
    }

    public struct Projectile573Context
    {
        public bool OwnerValid;
        public bool OwnerTargetValid;
        public Vector3 OwnerTargetDeltaPx;
        public bool ClosestTargetValid;
        public Vector3 ClosestTargetDeltaPx;
        public float JitterXPx;
        public float JitterYScreenPx;
        public float ScaleX;
        public float ScaleY;
        public Vector3 FallbackHeading;
    }

    /// <summary>One fixed 60 Hz tick of vanilla Projectile.AI_102 case 573.</summary>
    public static Projectile573State StepProjectile573State(
        Projectile573State state, in Projectile573Context ctx)
    {
        state.FireTriggered = false;
        state.Ai0 += 1f;
        if (state.Ai0 < Projectile573ChargeTicks)
        {
            if (ctx.OwnerValid)
                return state;
            // Owner NPC 424 gone/dead: vanilla sets ai[0] = 90 and falls
            // through to the fire block on the same tick.
            state.Ai0 = Projectile573ChargeTicks;
        }

        if (state.Ai0 == Projectile573ChargeTicks)
        {
            bool hasTarget = false;
            Vector3 delta = Vector3.Zero;
            if (ctx.OwnerValid && ctx.OwnerTargetValid)
            {
                hasTarget = true;
                delta = ctx.OwnerTargetDeltaPx;
            }
            else if (ctx.ClosestTargetValid)
            {
                hasTarget = true;
                delta = ctx.ClosestTargetDeltaPx;
            }
            if (hasTarget)
            {
                Vector3 flat = new(delta.X, 0f, delta.Z);
                float flatLen = flat.Length();
                Vector3 flatDir;
                if (flatLen > 0.000001f)
                {
                    flatDir = flat / flatLen;
                }
                else
                {
                    Vector3 fallback = ctx.FallbackHeading;
                    fallback.Y = 0f;
                    flatDir = fallback.LengthSquared() > 0.000001f
                        ? fallback.Normalized()
                        : Vector3.Right;
                }
                float rawHorizontal =
                    (flatLen + ctx.JitterXPx) * ctx.ScaleX;
                float rawScreenDown =
                    (-delta.Y + ctx.JitterYScreenPx) * ctx.ScaleY;
                Vector3 raw3D = flatDir * rawHorizontal +
                    Vector3.Up * (-rawScreenDown);
                Vector3 direction = raw3D.LengthSquared() > 0.000001f
                    ? raw3D.Normalized()
                    : Vector3.Down;
                state.VelocityPx = direction * Projectile573FireSpeedPx;
                state.Fired = true;
                state.FireTriggered = true;
            }
        }
        return state;
    }

    public bool VanillaProjectile573 { get; set; }
    public Node3D? Vanilla573Owner { get; set; }
    public float Vanilla573Ai0 =>
        _projectile573Initialized ? _projectile573State.Ai0 : 0f;
    public bool Vanilla573Fired =>
        _projectile573Initialized && _projectile573State.Fired;
    public Vector3 Vanilla573VelocityPx =>
        _projectile573Initialized ? _projectile573State.VelocityPx : Vector3.Zero;

    private Projectile573State _projectile573State;
    private bool _projectile573Initialized;
    private float _projectile573Accumulator;

    /// <summary>
    /// Called by NebulaPredictor 424 immediately after spawning the hazard:
    /// initializes AI_102 state from the initial tiny fan velocity and hides
    /// the sprite while vanilla alpha == 255 during the 90-tick charge.
    /// </summary>
    public void ConfigureVanillaProjectile573(Node3D owner)
    {
        VanillaProjectile573 = true;
        Vanilla573Owner = owner;
        InitializeVanillaProjectile573();
    }

    public void SetVanillaProjectile573Ai0ForTest(float ai0)
    {
        InitializeVanillaProjectile573();
        _projectile573State.Ai0 = ai0;
        _projectile573State.Fired = ai0 >= Projectile573ChargeTicks;
    }

    private void InitializeVanillaProjectile573()
    {
        if (_projectile573Initialized) return;
        _projectile573Initialized = true;
        float pixel = SpritePixelWorldSize > 0f
            ? SpritePixelWorldSize
            : 1f / 32f;
        _projectile573State = new Projectile573State
        {
            Ai0 = 0f,
            Fired = false,
            FireTriggered = false,
            VelocityPx = Velocity / (pixel * 60f),
        };
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 0f;
    }

    private Player? FindClosestPlayer573()
    {
        Player? best = null;
        float bestDistance = float.MaxValue;
        var players = GetTree()?.GetNodesInGroup("player");
        if (players == null) return null;
        foreach (Node node in players)
        {
            if (node is not Player player ||
                !GodotObject.IsInstanceValid(player) || player.IsDead)
                continue;
            float distance = player.GlobalPosition.DistanceSquaredTo(
                GlobalPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }
        return best;
    }

    private void StepVanillaProjectile573Runtime(float dt)
    {
        if (!_projectile573Initialized) InitializeVanillaProjectile573();
        _projectile573Accumulator += dt * 60f;
        int steps = Mathf.Min(10, (int)_projectile573Accumulator);
        if (steps <= 0) return;
        _projectile573Accumulator -= steps;
        float pixel = SpritePixelWorldSize > 0f
            ? SpritePixelWorldSize
            : 1f / 32f;

        for (int i = 0; i < steps; i++)
        {
            entities.enemies.LunarEnemy? owner = null;
            bool ownerValid = false;
            bool ownerTargetValid = false;
            Vector3 ownerDelta = Vector3.Zero;
            if (Vanilla573Owner is entities.enemies.LunarEnemy candidate &&
                GodotObject.IsInstanceValid(candidate) &&
                !candidate.IsDead && !candidate.IsQueuedForDeletion() &&
                candidate.IsLunarAi003Predictor)
            {
                owner = candidate;
                ownerValid = true;
                Player? ownerTarget =
                    owner.ResolveLunarAi003PredictorPlayerForProjectile();
                if (ownerTarget != null &&
                    GodotObject.IsInstanceValid(ownerTarget) &&
                    !ownerTarget.IsDead)
                {
                    ownerTargetValid = true;
                    ownerDelta = (ownerTarget.GlobalPosition -
                        GlobalPosition) / pixel;
                }
            }

            bool closestValid = false;
            Vector3 closestDelta = Vector3.Zero;
            Player? closest = FindClosestPlayer573();
            if (closest != null)
            {
                closestValid = true;
                closestDelta = (closest.GlobalPosition -
                    GlobalPosition) / pixel;
            }

            bool mayFire = (_projectile573State.Ai0 <
                    Projectile573ChargeTicks &&
                (!ownerValid ||
                    _projectile573State.Ai0 + 1f ==
                        Projectile573ChargeTicks));
            float jitterX = 0f;
            float jitterYScreen = 0f;
            float scaleX = 1f;
            float scaleY = 1f;
            if (mayFire)
            {
                jitterX = (float)GD.RandRange(-50, 50);
                jitterYScreen = (float)GD.RandRange(-50, 50);
                scaleX = GD.RandRange(80, 120) * 0.01f;
                scaleY = GD.RandRange(80, 120) * 0.01f;
            }

            Vector3 fallbackHeading = Vector3.Right;
            if (owner != null)
            {
                Vector3 h = owner.LunarAi003PredictorHeading;
                h.Y = 0f;
                if (h.LengthSquared() > 0.000001f)
                    fallbackHeading = h.Normalized();
            }

            var ctx = new Projectile573Context
            {
                OwnerValid = ownerValid,
                OwnerTargetValid = ownerTargetValid,
                OwnerTargetDeltaPx = ownerDelta,
                ClosestTargetValid = closestValid,
                ClosestTargetDeltaPx = closestDelta,
                JitterXPx = jitterX,
                JitterYScreenPx = jitterYScreen,
                ScaleX = scaleX,
                ScaleY = scaleY,
                FallbackHeading = fallbackHeading,
            };
            _projectile573State = StepProjectile573State(
                _projectile573State, in ctx);
            if (_projectile573State.FireTriggered &&
                _sprite != null && GodotObject.IsInstanceValid(_sprite))
                _sprite.Visible = true;
        }
        Velocity = _projectile573State.VelocityPx * (pixel * 60f);
    }
}
