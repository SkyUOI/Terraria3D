using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Electrosphere Launcher rocket (vanilla Projectile 442, item 2796): travels forward at
/// 12 px/tick (22.5 units/s), deals its ranged damage on impact, then detonates into a
/// stationary Projectile 443 electrosphere (Projectile.cs OnKill case 442).
/// </summary>
public partial class ElectrosphereRocket : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 40;
    public float Knockback { get; set; } = 2f;
    public float LifeSeconds { get; set; } = 2.5f;
    public bool HasDetonated { get; private set; }
    public string SpriteName => "Projectile_442";

    private float _age;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("electrosphere_rocket");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "ElectrosphereRocketSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.032f,
                BottomOffsetY = -frames[0].Height * 0.032f * 0.5f,
                AlwaysAnimate = false,
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "ElectrosphereRocketLight",
            LightColor = new Color(0.3f, 0.55f, 1f),
            LightEnergy = 1.8f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (HasDetonated) return;
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            Detonate();
            return;
        }
        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;

        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var exclude = OwnerPlayer != null
                ? new Godot.Collections.Array<Rid> { OwnerPlayer.GetRid() }
                : new Godot.Collections.Array<Rid>();
            var ray = space.IntersectRay(PhysicsRayQueryParameters3D.Create(prev, next, uint.MaxValue, exclude));
            if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
            {
                GlobalPosition = ray["position"].AsVector3();
                Detonate();
                return;
            }
            var sphere = new SphereShape3D { Radius = 0.4f };
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = sphere,
                Transform = new Transform3D(Basis.Identity, next),
                CollisionMask = 1,
            };
            foreach (var hit in space.IntersectShape(query))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (collider is entities.npcs.Npc)
                    continue;
                GlobalPosition = next;
                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int before = target is Entity body ? body.Health?.CurrentHealth ?? 0 : 0;
                target.TakeDamage(Damage, kb, Knockback, DamageType.Ranged);
                HitEntity = target is not Entity hitBody || (hitBody.Health?.CurrentHealth ?? 0) < before;
                Detonate();
                return;
            }
        }
        GlobalPosition = next;
    }

    public bool HitEntity { get; private set; }

    public void DetonateAt(Vector3 position)
    {
        GlobalPosition = position;
        Detonate();
    }

    public void Detonate()
    {
        if (HasDetonated) return;
        HasDetonated = true;
        Node? parent = GetParent();
        if (parent == null)
        {
            QueueFree();
            return;
        }
        var orb = new ElectrosphereOrb
        {
            Name = "ElectrosphereOrb",
            Position = GlobalPosition,
            OwnerPlayer = OwnerPlayer,
            Damage = Damage,
            Knockback = Knockback,
        };
        parent.AddChild(orb);
        orb.GlobalPosition = GlobalPosition;
        SoundManager.Play("Item_94", -4f, 0.06f);
        QueueFree();
    }
}
