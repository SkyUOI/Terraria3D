using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla projectile 949 (Torch God hostile flame) fired from an extinguished torch
/// toward the player. Vanilla uses aiStyle 184: speed 8 px/tick, no tile collision until
/// ai[1] travel distance is spent, then tile collision becomes active. Projectile_949's
/// texture is fully transparent; the authentic look is the TorchID.Dust trail, rendered
/// here as an emissive core/light with a fading trail of dust-like embers.
/// </summary>
public partial class TorchGodProjectile : Node3D
{
    public const float VanillaSpeedPixelsPerTick = 8f;
    public const float PixelsPerTile = 16f;
    /// <summary>8 px/tick converted through 16 px = 0.5 world units at 60 ticks/s (15 u/s).</summary>
    public static float SpeedUnitsPerSecond => VanillaSpeedPixelsPerTick / PixelsPerTile * Constants.BlockSize * 60f;
    public const int TrailNodeCount = 8;
    public const float HitRadius = 0.55f;

    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 40;
    public float TravelRemaining { get; set; }
    public bool TileCollide { get; set; }
    public Player? TargetPlayer { get; set; }
    public int TorchStyle { get; set; }
    public Color FlameColor { get; set; } = new Color(1f, 0.72f, 0.25f);
    public bool HasImpacted { get; private set; }
    public float AgeSeconds => _age;
    public int TrailSampleCount => _trailNodes.Count;

    private const float ImpactVisualSeconds = 0.16f;
    private const float MaxLifetimeSeconds = 15f;

    private readonly List<MeshInstance3D> _trailNodes = [];
    private readonly float[] _trailJitter = new float[TrailNodeCount];
    private MeshInstance3D? _core;
    private StandardMaterial3D? _coreMaterial;
    private OmniLight3D? _light;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;
    private float _impactTimer;
    private Vector3 _lastDirection = Vector3.Forward;

    public override void _Ready()
    {
        AddToGroup("torch_god_projectile");
        FlameColor = TorchGodCatalog.StyleFlameColor(TorchStyle);
        if (Velocity.LengthSquared() > 0.001f) _lastDirection = Velocity.Normalized();
        var rng = new RandomNumberGenerator { Seed = (ulong)(GetInstanceId() + 1) };
        for (int i = 0; i < TrailNodeCount; i++)
            _trailJitter[i] = rng.RandfRange(-0.7f, 0.7f);

        _coreMaterial = new StandardMaterial3D
        {
            AlbedoColor = FlameColor.Lightened(0.12f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = FlameColor,
            EmissionEnergyMultiplier = 2.1f,
        };
        _core = new MeshInstance3D
        {
            Name = "FlameCore",
            Mesh = new SphereMesh { Radius = 0.085f, Height = 0.17f },
            MaterialOverride = _coreMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_core);

        for (int i = 0; i < TrailNodeCount; i++)
        {
            float t = i / (float)Mathf.Max(1, TrailNodeCount - 1);
            var mat = new StandardMaterial3D
            {
                AlbedoColor = FlameColor.Lerp(new Color(1f, 0.88f, 0.52f), 0.18f * (1f - t)),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true,
                Emission = FlameColor,
                EmissionEnergyMultiplier = Mathf.Lerp(1.75f, 0.45f, t),
            };
            float radius = Mathf.Lerp(0.06f, 0.018f, t);
            var ember = new MeshInstance3D
            {
                Name = $"TrailEmber_{i}",
                Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(ember);
            _trailNodes.Add(ember);
        }

        _light = new OmniLight3D
        {
            Name = "FlameLight",
            LightColor = FlameColor,
            LightEnergy = 1.8f,
            OmniRange = 3.6f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (HasImpacted)
        {
            _impactTimer -= dt;
            float t = Mathf.Clamp(_impactTimer / ImpactVisualSeconds, 0f, 1f);
            if (_core != null) _core.Scale = Vector3.One * Mathf.Lerp(2.1f, 1f, t);
            if (_light != null) _light.LightEnergy = 2.8f * t;
            if (_impactTimer <= 0f) QueueFree();
            return;
        }

        _age += dt;
        if (_age >= MaxLifetimeSeconds)
        {
            Impact();
            return;
        }

        Vector3 oldPos = GlobalPosition;
        Vector3 step = Velocity * dt;
        Vector3 nextPos = oldPos + step;

        // AI_184_BadTorchLuck: tileCollide becomes true only once ai[1] (travel distance)
        // has been spent; before that the flame flies straight toward the original target.
        if (TileCollide)
        {
            var space = GetWorld3D()?.DirectSpaceState;
            if (space != null)
            {
                _excludeRids.Clear();
                if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer))
                    _excludeRids.Add(TargetPlayer.GetRid());
                _rayQuery.From = oldPos;
                _rayQuery.To = nextPos;
                _rayQuery.Exclude = _excludeRids;
                var hit = space.IntersectRay(_rayQuery);
                if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
                {
                    Impact();
                    return;
                }
            }
        }

        GlobalPosition = nextPos;
        _lastDirection = step.LengthSquared() > 0.000001f ? step.Normalized() : _lastDirection;
        UpdateTrail();

        if (TravelRemaining > 0f)
        {
            TravelRemaining -= step.Length();
            if (TravelRemaining <= 0f) TileCollide = true;
        }

        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.8f;
            if (center.DistanceTo(GlobalPosition) <= HitRadius)
            {
                if (Damage > 0)
                    TargetPlayer.TakeDamage(Damage, _lastDirection, 2f, DamageType.Contact,
                        VanillaDeathMessages.ForProjectileKey("TorchGod"));
                Impact();
                return;
            }
        }
    }

    private void UpdateTrail()
    {
        Vector3 dir = _lastDirection.LengthSquared() > 0.001f ? _lastDirection.Normalized() : Vector3.Forward;
        Vector3 side = dir.Cross(Vector3.Up);
        if (side.LengthSquared() < 0.001f) side = Vector3.Right;
        side = side.Normalized();
        for (int i = 0; i < _trailNodes.Count; i++)
        {
            var ember = _trailNodes[i];
            float t = (i + 1) / (float)_trailNodes.Count;
            ember.Visible = true;
            ember.GlobalPosition = GlobalPosition - dir * (0.16f + i * 0.17f) +
                side * _trailJitter[i] * 0.055f + Vector3.Up * (_trailJitter[(i + 3) % TrailNodeCount] * 0.045f);
        }
    }

    private void Impact()
    {
        if (HasImpacted) return;
        HasImpacted = true;
        _impactTimer = ImpactVisualSeconds;
        Velocity = Vector3.Zero;
        foreach (var ember in _trailNodes) ember.Visible = false;
        if (_coreMaterial != null)
        {
            _coreMaterial.AlbedoColor = FlameColor.Lightened(0.42f);
            _coreMaterial.EmissionEnergyMultiplier = 2.8f;
        }
        if (_light != null)
        {
            _light.LightEnergy = 2.8f;
            _light.OmniRange = 5.2f;
        }
    }
}
