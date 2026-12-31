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
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 2f;
    public float LifeSeconds { get; set; } = 2.5f;
    public bool HasDetonated { get; private set; }
    public string SpriteName => "Projectile_442";

    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new() { Radius = 0.4f };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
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
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
            {
                GlobalPosition = ray["position"].AsVector3();
                Detonate();
                return;
            }
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, next);
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (collider is entities.npcs.Npc)
                    continue;
                GlobalPosition = next;
                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int before = target is Entity body ? body.Health?.CurrentHealth ?? 0 : 0;
                target.TakeDamage(Damage, kb, Knockback, DamageType.Ranged, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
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
            Crit = Crit,
            CritChance = CritChance,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            Knockback = Knockback,
        };
        parent.AddChild(orb);
        orb.GlobalPosition = GlobalPosition;
        SoundManager.PlayLegacyNamedCue("Item_94");
        QueueFree();
    }
}
