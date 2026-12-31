using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Friendly Old One's Army sentry shot. Flameburst (vanilla Projectile 664/666/668)
/// flies toward the target and explodes on impact; Ballista (Projectile 680) is a fast
/// piercing bolt (4 penetrations). Rendered with the authentic projectile sprite.
/// </summary>
public partial class Dd2SentryProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string Kind { get; set; } = "Flameburst";
    public string SpriteName { get; set; } = "Projectile_664";
    public int Damage { get; set; } = 17;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public Vector3 Velocity { get; set; }
    public float Radius { get; set; } = 0.4f;
    public float LifeSeconds { get; set; } = 2.2f;
    public int Pierce { get; set; } = 1;
    public float ExplosionRadius { get; set; } = 1.8f;
    public float PixelWorldSize { get; set; } = 0.03125f;
    public bool VisualOnly { get; set; }
    public int HitCount { get; private set; }

    private readonly HashSet<ulong> _hit = [];
    private MeshInstance3D? _mesh;
    private float _age;

    public override void _Ready()
    {
        AddToGroup("dd2_sentry_projectile");
        var texture = LocalAssets.Image(SpriteName);
        if (texture != null)
        {
            var size = texture.GetSize() * PixelWorldSize;
            _mesh = new MeshInstance3D
            {
                Name = "ShotSprite",
                Mesh = new QuadMesh { Size = size },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = texture,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    EmissionEnabled = true,
                    Emission = Kind == "Flameburst" ? new Color(1f, 0.45f, 0.12f) : new Color(0.85f, 0.75f, 0.45f),
                    EmissionEnergyMultiplier = 0.5f,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_mesh);
        }
        AddChild(new OmniLight3D
        {
            Name = "ShotLight",
            LightColor = Kind == "Flameburst" ? new Color(1f, 0.45f, 0.15f) : new Color(1f, 0.82f, 0.45f),
            LightEnergy = 1.6f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
        OrientToVelocity();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            FinishAt(GlobalPosition);
            return;
        }

        float speed = Velocity.Length();
        Vector3 from = GlobalPosition;
        float travel = speed * dt;
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / 0.45f));
        Vector3 step = Velocity * (dt / steps);
        for (int i = 0; i < steps; i++)
        {
            Vector3 next = from + step;
            if (IsSolidAt(next))
            {
                FinishAt(next);
                return;
            }
            if (TryHitHostiles(next))
            {
                if (!IsInsideTree()) return;
                FinishAt(next);
                return;
            }
            from = next;
            GlobalPosition = from;
        }
        OrientToVelocity();
    }

    private bool IsSolidAt(Vector3 worldPos)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        var cell = new Vector3I(Mathf.FloorToInt(worldPos.X / Constants.BlockSize),
            Mathf.FloorToInt(worldPos.Y / Constants.BlockSize),
            Mathf.FloorToInt(worldPos.Z / Constants.BlockSize));
        return main.GetVoxelModel(cell) != 0;
    }

    private bool TryHitHostiles(Vector3 projectilePos)
    {
        if (VisualOnly) return false;
        var toRemove = new List<Entity>();
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            ulong id = entity.GetInstanceId();
            if (_hit.Contains(id)) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(projectilePos) > Radius + 0.75f) continue;
            _hit.Add(id);
            Vector3 kb = Velocity;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, Kind == "Ballista" ? 4.7f : 3f, DamageType.Summon,
                DamageCalculator.RollHitCrit(false, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
            if (Kind == "Flameburst") return true;
            Pierce--;
            if (Pierce <= 0) return true;
            toRemove.Add(entity);
        }
        foreach (var entity in toRemove) _ = entity;
        return false;
    }

    private void FinishAt(Vector3 position)
    {
        if (Kind == "Flameburst" && !VisualOnly)
        {
            var main = GetTree()?.CurrentScene as Main;
            if (main != null)
            {
                var explosion = new Dd2SentryExplosion
                {
                    Name = "FlameburstExplosion",
                    OwnerPlayer = OwnerPlayer,
                    Damage = Damage,
                    CritChance = CritChance,
                    ArmorPenetration = ArmorPenetration,
                    Radius = ExplosionRadius,
                    FlashColor = new Color(1f, 0.52f, 0.16f),
                };
                main.AddChild(explosion);
                explosion.GlobalPosition = position;
            }
        }
        QueueFree();
    }

    private void OrientToVelocity()
    {
        if (_mesh == null) return;
        Vector3 dir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        Camera3D? camera = GetViewport()?.GetCamera3D();
        if (camera == null) return;
        Vector3 toCam = camera.GlobalPosition - GlobalPosition;
        Vector3 xAxis = dir.Cross(toCam);
        if (xAxis.LengthSquared() < 0.0001f)
            xAxis = dir.Cross(Vector3.Up);
        if (xAxis.LengthSquared() < 0.0001f)
            xAxis = Vector3.Right;
        xAxis = xAxis.Normalized();
        Vector3 zAxis = xAxis.Cross(dir).Normalized();
        GlobalTransform = new Transform3D(new Basis(xAxis, dir, zAxis), GlobalPosition);
    }
}
