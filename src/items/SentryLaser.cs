using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Sweeping Lunar Portal sentry laser (vanilla projectile 642): a glowing beam that sweeps
/// across +-60 degrees over 0.8 s and damages each hostile at most once per 0.2 s.
/// </summary>
public partial class SentryLaser : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public int Damage { get; set; } = 100;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public bool VisualOnly { get; set; }
    public Vector3 StartDirection { get; set; } = Vector3.Forward;
    public float SweepRadians { get; set; } = Mathf.DegToRad(120f);
    public float Range { get; set; } = 19f;
    public float Lifetime { get; set; } = 0.8f;
    public float HitInterval { get; set; } = 0.2f;
    public float HitRadius { get; set; } = 0.9f;
    public Color BeamColor { get; set; } = new(0.35f, 1f, 0.78f);
    public int HitCount { get; private set; }

    private Node3D? _pivot;
    private OmniLight3D? _light;
    private float _age;
    private float _nextHitCheck;
    private Vector3 _currentDirection = Vector3.Forward;
    private readonly System.Collections.Generic.Dictionary<ulong, float> _nextHitByTarget = new();

    public Vector3 CurrentDirection => _currentDirection;

    public override void _Ready()
    {
        AddToGroup("sentry_laser");
        _pivot = new Node3D { Name = "BeamPivot" };
        AddChild(_pivot);
        // Outer glow + inner bright core aligned along local -Z (Basis.LookingAt forward).
        _pivot.AddChild(new MeshInstance3D
        {
            Name = "BeamGlow",
            Position = new Vector3(0f, 0f, -Range * 0.5f),
            Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.24f, Range) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(BeamColor.R, BeamColor.G, BeamColor.B, 0.26f),
                EmissionEnabled = true,
                Emission = BeamColor,
                EmissionEnergyMultiplier = 1.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _pivot.AddChild(new MeshInstance3D
        {
            Name = "BeamCore",
            Position = new Vector3(0f, 0f, -Range * 0.5f),
            Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.07f, Range) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.9f, 1f, 0.96f, 0.95f),
                EmissionEnabled = true,
                Emission = Colors.White,
                EmissionEnergyMultiplier = 2.5f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _light = new OmniLight3D
        {
            Name = "BeamLight",
            LightColor = BeamColor,
            LightEnergy = 1.5f,
            OmniRange = 6f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        UpdateBeamDirection();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= Lifetime)
        {
            QueueFree();
            return;
        }
        _currentDirection = StartDirection.Rotated(Vector3.Up,
            Mathf.Lerp(-SweepRadians * 0.5f, SweepRadians * 0.5f, Mathf.Clamp(_age / Lifetime, 0f, 1f)));
        UpdateBeamDirection();

        if (_pivot == null) return;
        if (VisualOnly) return; // host-broadcast visual mirror: no damage
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient == true) return;
        if (_age < _nextHitCheck) return;
        _nextHitCheck = _age + HitInterval;
        ApplyBeamDamage();
    }

    private void UpdateBeamDirection()
    {
        if (_pivot == null) return;
        Vector3 dir = _currentDirection.LengthSquared() > 0.001f ? _currentDirection.Normalized() : Vector3.Forward;
        Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        _pivot.Transform = new Transform3D(Basis.LookingAt(dir, up), Vector3.Zero);
        if (_light != null)
            _light.Position = _currentDirection * Mathf.Min(4f, Range * 0.4f);
    }

    private void ApplyBeamDamage()
    {
        Vector3 end = GlobalPosition + _currentDirection * Range;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            ulong id = entity.GetInstanceId();
            if (_nextHitByTarget.TryGetValue(id, out float nextHit) && _age < nextHit)
                continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (DistancePointToSegment(center, GlobalPosition, end) > HitRadius + 0.55f)
                continue;
            _nextHitByTarget[id] = _age + HitInterval;
            Vector3 kb = (center - GlobalPosition);
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : _currentDirection;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, 4.0f, DamageType.Summon,
                DamageCalculator.RollHitCrit(false, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
        }
    }

    internal static float DistancePointToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 0.000001f) return point.DistanceTo(a);
        float t = Mathf.Clamp((point - a).Dot(ab) / lenSq, 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }
}
