using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Arc Surge (item 6173, vanilla Projectile 1122): instant jagged lightning arc from the
/// player's hand to the aimed point, hitting every hostile near the bolt path for
/// 180 base magic damage (AI_203 / GetArcSurgeWeaponGenerator in 3D form).
/// </summary>
public partial class ArcSurgeLightning : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Vector3 StartPoint { get; set; }
    public Vector3 EndPoint { get; set; }
    public int Damage { get; set; } = 180;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 4f;
    public float LifeSeconds { get; set; } = 0.35f;
    public int HitCount { get; private set; }
    public int SegmentCount { get; } = 8;

    private readonly List<Vector3> _localPath = new();
    private float _age;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("arc_surge_lightning");
        GlobalPosition = StartPoint;
        BuildPath();
        ApplyDamage();
        BuildVisuals();
    }

    private void BuildPath()
    {
        Vector3 delta = EndPoint - StartPoint;
        float length = delta.Length();
        Vector3 dir = length > 0.001f ? delta / length : Vector3.Forward;
        Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
        Vector3 side = dir.Cross(up).Normalized();
        Vector3 other = dir.Cross(side).Normalized();

        _localPath.Clear();
        _localPath.Add(Vector3.Zero);
        for (int i = 1; i < SegmentCount; i++)
        {
            float t = i / (float)SegmentCount;
            float jitter = Mathf.Sin(t * Mathf.Pi) * Mathf.Lerp(0.12f, 0.45f, length / 8f);
            Vector3 offset = (side * (GD.Randf() * 2f - 1f) + other * (GD.Randf() * 2f - 1f)) * jitter;
            _localPath.Add(delta * t + offset);
        }
        _localPath.Add(delta);
    }

    private void ApplyDamage()
    {
        var hitIds = new HashSet<ulong>();
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || entity.IsDead) continue;
            ulong id = entity.GetInstanceId();
            if (!hitIds.Add(id)) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            float distance = DistanceToPath(center);
            if (distance > 1.0f) continue;
            Vector3 kb = center - StartPoint;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            entity.TakeDamage(Damage, kb, Knockback, DamageType.Magic, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            HitCount++;
            OwnerPlayer?.TrySpawnManaCloakStarProc(center);
        }
    }

    private float DistanceToPath(Vector3 worldPoint)
    {
        Vector3 local = worldPoint - GlobalPosition;
        float best = float.MaxValue;
        for (int i = 0; i < _localPath.Count - 1; i++)
        {
            float d = DistanceToSegment(local, _localPath[i], _localPath[i + 1]);
            if (d < best) best = d;
        }
        return best;
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 0.0001f) return p.DistanceTo(a);
        float t = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    private void BuildVisuals()
    {
        var coreMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.72f, 0.94f, 1f),
            EmissionEnabled = true,
            Emission = new Color(0.3f, 0.78f, 1f),
            EmissionEnergyMultiplier = 3.8f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var glowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.48f, 1f, 0.25f),
            EmissionEnabled = true,
            Emission = new Color(0.12f, 0.45f, 1f),
            EmissionEnergyMultiplier = 2.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };
        for (int i = 0; i < _localPath.Count - 1; i++)
        {
            Vector3 a = _localPath[i];
            Vector3 b = _localPath[i + 1];
            AddBeam("ArcCore", a, b, 0.04f, coreMat);
            AddBeam("ArcGlow", a, b, 0.11f, glowMat);
        }
        AddChild(new MeshInstance3D
        {
            Name = "ArcTip",
            Position = _localPath[^1],
            Mesh = new SphereMesh { Radius = 0.13f, Height = 0.26f },
            MaterialOverride = coreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddChild(new OmniLight3D
        {
            Name = "ArcLight",
            Position = _localPath[_localPath.Count / 2],
            LightColor = new Color(0.55f, 0.85f, 1f),
            LightEnergy = 3.0f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
        });
    }

    private void AddBeam(string nodeName, Vector3 a, Vector3 b, float radius, Material material)
    {
        Vector3 delta = b - a;
        float length = delta.Length();
        if (length <= 0.001f) return;
        Vector3 dir = delta / length;
        Basis basis = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f
            ? Basis.Identity
            : new Basis(new Quaternion(Vector3.Up, dir));
        AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Transform = new Transform3D(basis, (a + b) * 0.5f),
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = length, RadialSegments = 6, Rings = 1 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= LifeSeconds)
            QueueFree();
    }
}
