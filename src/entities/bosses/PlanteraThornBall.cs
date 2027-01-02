using Godot;
using Terraria3D.entities;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla projectile 277 ThornBall (Plantera phase 1): 31 damage bouncy thorn ball
/// with gravity after 15 ticks, 0.2 px/tick^2 gravity and Expert homing.
/// </summary>
public partial class PlanteraThornBall : Node3D
{
    public Boss? OwnerBoss { get; set; }
    public Player? TargetPlayer { get; set; }
    public int Damage { get; set; } = 31;
    public Vector3 Velocity { get; set; }
    public float LifeSeconds { get; set; } = 30f;

    private Vector3 _velPx;
    private float _ageTicks;
    private float _ageSeconds;
    private bool _hit;
    private bool _grounded;

    public void OnTargetPlayerDied(Player deadPlayer)
    {
        if (TargetPlayer == deadPlayer)
            TargetPlayer = null;
    }

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        AddToGroup("hostile_projectile");
        _velPx = Velocity / Boss.MidMetersPerPxTick;
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_277", 1);
        if (frames.Length > 0)
        {
            const float pixel = 0.03125f;
            AddChild(new Hd2dSprite
            {
                Name = "ThornBallSprite",
                SpriteName = "Projectile_277",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                AlwaysAnimate = false,
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _ageSeconds += dt;
        if (_hit || _ageSeconds >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        float td = Mathf.Min(dt * 60f, 4f);
        _ageTicks += td;
        bool expert = (GetTree()?.CurrentScene as Main)?.WorldDifficulty is "Expert" or "Master" or "Legendary";

        if (_grounded)
        {
            Vector3 flat = new(_velPx.X, 0f, _velPx.Z);
            flat *= Mathf.Pow(0.97f, td);
            _velPx = new Vector3(flat.X, 0f, flat.Z);
            if (flat.Length() < 0.05f && _ageTicks > 60f)
            {
                QueueFree();
                return;
            }
            CheckPlayerHit();
            return;
        }

        if (_ageTicks > 15f)
            _velPx.Y -= 0.2f * td;

        if (expert && TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 to = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
            Vector3 flat = new(to.X, 0f, to.Z);
            if (flat.LengthSquared() > 0.0001f)
            {
                Vector3 homing = flat.Normalized() * 12f;
                Vector3 flatVel = new(_velPx.X, 0f, _velPx.Z);
                flatVel = (flatVel * 199f + homing) / 200f;
                Vector3 newVel = new(flatVel.X, _velPx.Y, flatVel.Z);
                if (newVel.Length() > 16f) newVel = newVel.Normalized() * 16f;
                _velPx = newVel;
            }
        }

        Vector3 next = GlobalPosition + _velPx * Boss.MidMetersPerPxTick * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        bool collided = false;
        if (space != null)
        {
            var exclude = new Godot.Collections.Array<Rid>();
            if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer)) exclude.Add(TargetPlayer.GetRid());
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition, next, 1, exclude));
            if (hit.Count > 0 && hit["collider"].AsGodotObject() is VoxelTerrain)
            {
                collided = true;
                Vector3 pos = hit["position"].AsVector3();
                Vector3 normal = hit.ContainsKey("normal") ? hit["normal"].AsVector3() : Vector3.Up;
                normal = normal.LengthSquared() > 0.0001f ? normal.Normalized() : Vector3.Up;
                if (normal.Y > 0.6f)
                {
                    float incomingDown = Mathf.Max(0f, -_velPx.Y);
                    Vector3 flat = new(_velPx.X, 0f, _velPx.Z);
                    if (incomingDown > 1.5f)
                    {
                        _velPx = new Vector3(flat.X, incomingDown * 0.2f, flat.Z);
                        _grounded = false;
                    }
                    else
                    {
                        _grounded = true;
                        _velPx = flat;
                    }
                }
                else
                {
                    float vn = _velPx.Dot(normal);
                    _velPx = (_velPx - normal * (vn * 2f)) * 0.9f;
                }
                GlobalPosition = pos + normal * 0.55f;
            }
        }
        if (!collided)
            GlobalPosition = next;
        CheckPlayerHit();
    }

    private void CheckPlayerHit()
    {
        if (TargetPlayer == null || !GodotObject.IsInstanceValid(TargetPlayer) || TargetPlayer.IsDead) return;
        Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f;
        if (center.DistanceTo(GlobalPosition) <= 1.1f)
        {
            _hit = true;
            Vector3 knock = _velPx.LengthSquared() > 0.001f
                ? _velPx.Normalized()
                : (center - GlobalPosition).Normalized();
            TargetPlayer.TakeDamage(TargetPlayer.BannerDamage("", Damage, incoming: true),
                knock, 3.0f, DamageType.Contact,
                VanillaDeathMessages.ForProjectileKey("ThornBall"));
            QueueFree();
        }
    }
}
