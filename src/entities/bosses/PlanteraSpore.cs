using Godot;
using Terraria3D.entities;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Plantera phase-2 Spore (vanilla NPC 265, aiStyle 50): a 1 HP floating contact hazard
/// spawned every 350 scaled ticks that drifts toward the player at 8 px/tick.
/// </summary>
public partial class PlanteraSpore : Node3D
{
    public Boss? OwnerBoss { get; set; }
    public Player? TargetPlayer { get; set; }
    public int Damage { get; set; } = 70;
    public float LifeSeconds { get; set; } = 14f;
    public Vector3 Velocity { get; set; }

    private Vector3 _velPx;
    private float _age;
    private bool _hit;
    private Node3D? _model3d;

    public void OnTargetPlayerDied(Player deadPlayer)
    {
        if (TargetPlayer == deadPlayer)
            TargetPlayer = null;
    }

    public override void _Ready()
    {
        AddToGroup("hostile_projectile");
        _velPx = Velocity.LengthSquared() > 0.0001f
            ? Velocity / Boss.MidMetersPerPxTick
            : new Vector3(0f, 0f, -8f);
        AddToGroup("boss_minion");
        AddToGroup("plantera_spore");
        var frames = Hd2dSprite.GetOrBuildSheet("NPC_265", 1);
        if (frames.Length > 0)
        {
            const float pixel = 0.045f;
            var sporeSprite = new Hd2dSprite
            {
                Name = "SporeSprite",
                SpriteName = "NPC_265",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(sporeSprite);
            _model3d = enemies.EnemyModel3D.TryAttachCenteredModel(sporeSprite, "Spore");
        }
        else
        {
            _model3d = enemies.EnemyModel3D.TryAttachCenteredModel(this, "Spore");
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_hit || _age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (TargetPlayer == null || !GodotObject.IsInstanceValid(TargetPlayer) || TargetPlayer.IsDead)
            return;
        float td = Mathf.Min(dt * 60f, 4f);
        bool expert = (GetTree()?.CurrentScene as Main)?.WorldDifficulty is "Expert" or "Master" or "Legendary";

        Vector3 to = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
        Vector3 flatTo = new(to.X, 0f, to.Z);
        if (flatTo.LengthSquared() > 0.0001f)
        {
            Vector3 dir = flatTo.Normalized();
            Vector3 flatVel = new(_velPx.X, 0f, _velPx.Z);
            float along = flatVel.Dot(dir);
            if (along < 0f) flatVel *= Mathf.Pow(0.98f, td);
            float accel = 0.1f * (expert ? 2f : 1f) * td;
            flatVel += dir * accel;
            if (flatVel.Length() > 5f) flatVel *= Mathf.Pow(0.97f, td);
            if (flatVel.Length() > 5f) flatVel = flatVel.Normalized() * 5f;
            _velPx = new Vector3(flatVel.X, _velPx.Y, flatVel.Z);
        }

        // Vanilla AI_050 vertical behavior: light gravity, max 1 px/tick fall, damp rise
        // while the target is more than 100 px below.
        _velPx.Y -= 0.02f * td;
        if (_velPx.Y < -1f) _velPx.Y = -1f;
        if (_velPx.Y > 0f && to.Y < -100f * Boss.MidPixelMeters)
            _velPx.Y *= Mathf.Pow(0.95f, td);

        GlobalPosition += _velPx * Boss.MidMetersPerPxTick * dt;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            _model3d.RotateY(dt * 1.4f);

        Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f;
        if (GlobalPosition.DistanceTo(center) <= 1.15f)
        {
            _hit = true;
            Vector3 knock = _velPx.LengthSquared() > 0.001f
                ? _velPx.Normalized()
                : (center - GlobalPosition).Normalized();
            TargetPlayer.TakeDamage(TargetPlayer.BannerDamage("", Damage, incoming: true),
                knock, 3.0f, DamageType.Contact, VanillaDeathMessages.ForNpcType("Spore"));
        }
    }
}
