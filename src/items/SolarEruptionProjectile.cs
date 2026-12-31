using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Solar Eruption Projectile 611 (Item 3473): held aiStyle75 solar chain
/// that sweeps around the player for 30 ticks, hits along a line with 6-tick local
/// NPC immunity, applies Daybreak (buff 189) for 5s and spawns Projectile 612 solar
/// explosions on hit (at most one every 4 ticks).
/// 3D mapping: the 2D spiral velocity chain is represented as a 3D solar beam rotating
/// a full turn around the player over 30 ticks with vanilla texture regions from
/// Projectile_611 (head, chain links, tip flare).
/// </summary>
public partial class SolarEruptionProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 105;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 2f;
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public float DurationSeconds { get; set; } = 30f / 60f;
    public float BeamLength { get; set; } = 10f;
    public float BeamHitRadius { get; set; } = 0.9f;
    public float LocalHitCooldownSeconds { get; set; } = 6f / 60f;
    public int HitsRegistered { get; private set; }
    public int ExplosionsSpawned { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public float SweepAngle { get; private set; }
    public bool Finished => _finished;
    public float RemainingSeconds => Mathf.Max(0f, DurationSeconds - _elapsed);

    private const float VisualPixelWorld = 0.03125f;
    private const int ChainLinkCount = 12;
    private float _elapsed;
    private float _startAngle;
    private float _explosionCooldown;
    private bool _finished;
    private Node3D? _visualRoot;
    private MeshInstance3D? _head;
    private MeshInstance3D? _tip;
    private readonly List<MeshInstance3D> _links = new();
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("solar_eruption");
        Vector3 flatAim = new(AimDirection.X, 0f, AimDirection.Z);
        if (flatAim.LengthSquared() < 0.0001f) flatAim = Vector3.Forward;
        flatAim = flatAim.Normalized();
        _startAngle = Mathf.Atan2(flatAim.X, flatAim.Z);
        SweepAngle = _startAngle;
        BuildVisuals();
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        UpdateBeamVisual(center, DirectionForAngle(SweepAngle), BeamLength);
    }

    private Vector3 ResolveCenter() =>
        OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition + Vector3.Up * 0.9f
            : GlobalPosition;

    private static Vector3 DirectionForAngle(float angle) =>
        new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

    private void BuildVisuals()
    {
        _visualRoot = new Node3D { Name = "SolarChainVisual" };
        AddChild(_visualRoot);
        Texture2D? sheet = LocalAssets.Image("Projectile_611");
        if (sheet != null)
        {
            _head = CreateRegionQuad("SolarChainHead", sheet, new Rect2(0f, 2f, 30f, 40f));
            _tip = CreateRegionQuad("SolarChainTip", sheet, new Rect2(0f, 90f, 30f, 48f));
            var linkRegions = new[]
            {
                new Rect2(0f, 68f, 30f, 18f),
                new Rect2(0f, 46f, 30f, 18f),
            };
            for (int i = 0; i < ChainLinkCount; i++)
            {
                var link = CreateRegionQuad($"SolarChainLink{i}", sheet,
                    linkRegions[i % linkRegions.Length]);
                _links.Add(link);
            }
        }
        _light = new OmniLight3D
        {
            Name = "SolarEruptionLight",
            LightColor = new Color(1f, 0.55f, 0.18f),
            LightEnergy = 2.4f,
            OmniRange = 9f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private MeshInstance3D CreateRegionQuad(string name, Texture2D sheet, Rect2 region)
    {
        Color tint = new(1f, 0.86f, 0.52f);
        var material = new StandardMaterial3D
        {
            AlbedoTexture = new AtlasTexture { Atlas = sheet, Region = region },
            AlbedoColor = tint,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.2f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.48f, 0.12f),
            EmissionEnergyMultiplier = 1.4f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        };
        var quad = new MeshInstance3D
        {
            Name = name,
            Mesh = new QuadMesh
            {
                Size = new Vector2(region.Size.X * VisualPixelWorld, region.Size.Y * VisualPixelWorld),
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _visualRoot!.AddChild(quad);
        return quad;
    }

    private void UpdateBeamVisual(Vector3 center, Vector3 dir, float length)
    {
        if (_head != null && GodotObject.IsInstanceValid(_head))
            _head.GlobalPosition = center + dir * 0.25f + Vector3.Up * 0.15f;
        if (_tip != null && GodotObject.IsInstanceValid(_tip))
            _tip.GlobalPosition = center + dir * length + Vector3.Up * 0.15f;
        float innerStart = 0.7f;
        float innerEnd = Mathf.Max(innerStart + 0.5f, length - 0.7f);
        for (int i = 0; i < _links.Count; i++)
        {
            var link = _links[i];
            if (link == null || !GodotObject.IsInstanceValid(link)) continue;
            float t = _links.Count <= 1 ? 0f : (float)i / (_links.Count - 1);
            link.GlobalPosition = center + dir * Mathf.Lerp(innerStart, innerEnd, t);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = center + Vector3.Up * 0.4f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            _finished = true;
            QueueFree();
            return;
        }
        float dt = (float)delta;
        _elapsed += dt;
        if (_explosionCooldown > 0f)
            _explosionCooldown = Mathf.Max(0f, _explosionCooldown - dt);
        float progress = Mathf.Clamp(_elapsed / Mathf.Max(0.001f, DurationSeconds), 0f, 1f);
        SweepAngle = _startAngle + progress * Mathf.Tau;
        Vector3 dir = DirectionForAngle(SweepAngle);
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        UpdateBeamVisual(center, dir, BeamLength);
        HitEnemies(center, dir);
        if (_elapsed >= DurationSeconds)
        {
            _finished = true;
            QueueFree();
        }
    }

    private void HitEnemies(Vector3 center, Vector3 dir)
    {
        var tree = GetTree();
        if (tree == null) return;
        Vector3 lineStart = center + dir * 0.3f;
        float lineLength = Mathf.Max(0.1f, BeamLength - 0.3f);
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 rel = targetCenter - lineStart;
            float along = Mathf.Clamp(rel.Dot(dir), 0f, lineLength);
            Vector3 closest = lineStart + dir * along;
            if (targetCenter.DistanceTo(closest) > BeamHitRadius) continue;
            if (!WeaponHitImmunity.AllowLocal(hostile.GetInstanceId(), GetInstanceId(),
                    LocalHitCooldownSeconds))
                continue;
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true);
            hostile.ApplyEntityDebuff("Daybreak", 5f);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            if (_explosionCooldown <= 0f && OwnerPlayer != null &&
                GodotObject.IsInstanceValid(OwnerPlayer))
            {
                OwnerPlayer.SpawnSolarEruptionExplosion(targetCenter, Damage);
                ExplosionsSpawned++;
                _explosionCooldown = 4f / 60f;
            }
        }
    }

    public void SetSweepProgressForShowcase(float progress)
    {
        progress = Mathf.Clamp(progress, 0f, 1f);
        _elapsed = progress * DurationSeconds;
        SetSweepAngleForShowcase(_startAngle + progress * Mathf.Tau);
    }

    public void SetSweepAngleForShowcase(float angle)
    {
        SweepAngle = angle;
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        UpdateBeamVisual(center, DirectionForAngle(SweepAngle), BeamLength);
    }
}
