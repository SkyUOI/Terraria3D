using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Elf Melter flame stream (vanilla item 1910 shoots Projectile 85 Flames with Gel ammo).
/// Renders the authentic 98x686 Projectile_85 texture as a velocity-aligned ribbon that
/// grows over its lifetime, pierces 4 targets, ignores 15 defense, and slows near expiry.
/// </summary>
public partial class ElfMelterFlame : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Vector3 Velocity { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 57;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public float Knockback { get; set; } = 0.425f;
    public float LifeSeconds { get; set; } = 1.2f;
    public int PierceRemaining { get; set; } = 4;
    public int ArmorPenetration { get; set; } = 15;
    public Color FlameColor { get; set; } = new Color(1.0f, 0.64f, 0.24f, 0.9f);
    public float CurrentRadius { get; private set; } = 0.35f;
    public int HitCount { get; private set; }

    private readonly System.Collections.Generic.HashSet<ulong> _hitIds = new();
    private MeshInstance3D? _quad;
    private OmniLight3D? _light;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        var tex = LocalAssets.Image("Projectile_85");
        _quad = new MeshInstance3D
        {
            Name = "FlameRibbon",
            Mesh = new QuadMesh { Size = new Vector2(1.15f, 6.0f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = tex,
                AlbedoColor = FlameColor,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "FlameLight",
            LightColor = new Color(1.0f, 0.55f, 0.2f),
            LightEnergy = 1.7f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        OrientToCamera();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (_age > 0.75f)
            Velocity *= Mathf.Pow(0.92f, dt * 60f);

        CurrentRadius = Mathf.Lerp(0.35f, 1.05f, Mathf.Clamp(_age / 0.4f, 0f, 1f));
        if (_quad != null)
        {
            float grow = Mathf.Lerp(0.65f, 1.15f, Mathf.Clamp(_age / 0.4f, 0f, 1f));
            _quad.Scale = new Vector3(grow, 1f, grow);
        }
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(1.7f, 0.5f, Mathf.Clamp(_age / LifeSeconds, 0f, 1f));

        Vector3 nextPos = GlobalPosition + Velocity * dt;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _sphereShape.Radius = CurrentRadius;
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, nextPos);
            _shapeQuery.Exclude = _excludeRids;
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (!_hitIds.Add(collider.GetInstanceId()))
                    continue;
                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int before = collider is Entity e ? e.Health?.CurrentHealth ?? 0 : 0;
                if (collider is Entity hitEntity)
                    hitEntity.ReceiveDamage(Damage, kb, Knockback, DamageType.Ranged, playerAttack: true,
                        respectInvincibility: true, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                        rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                else
                    target.TakeDamage(Damage, kb, Knockback, DamageType.Ranged, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                if (collider is not Entity afterEntity || (afterEntity.Health?.CurrentHealth ?? 0) < before)
                    HitCount++;
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    QueueFree();
                    return;
                }
            }
        }
        GlobalPosition = nextPos;
        OrientToCamera();
    }

    private void OrientToCamera()
    {
        if (_quad == null) return;
        Vector3 dir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 toCam = cam != null ? (cam.GlobalPosition - GlobalPosition) : Vector3.Back;
        if (toCam.LengthSquared() < 0.001f) toCam = Vector3.Back;
        toCam = toCam.Normalized();
        Vector3 right = dir.Cross(toCam);
        if (right.LengthSquared() < 0.001f)
            right = Vector3.Right;
        right = right.Normalized();
        Vector3 normal = right.Cross(dir).Normalized();
        var basis = new Basis(right, dir, normal);
        _quad.GlobalTransform = new Transform3D(basis, GlobalPosition);
    }
}
