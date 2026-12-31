using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 985 (Terra Blade beam), aiStyle 191 special type 985 branch:
/// - Spawned at 5 * shootSpeed = 60 px/tick (not scaled by melee speed).
/// - ai[1] = 18; ai[2] = adjusted item scale. Each tick localAI0 += 1; dies when
///   localAI0 >= ai[1] + 25 (43); damage disabled once
///   localAI0 >= Lerp(ai[1], ai[1] + 25, 0.65) (34.25), then localAI0 += 3 and
///   velocity *= 0.76; localAI0 < 10 with wall hit or damage off adds +1 and
///   velocity *= 0.85.
/// - While speed > 8 px/tick: velocity *= 0.94; tests five fan rays (rotation +
///   {-1,-0.5,0,0.5,1} * pi/16, 110 * scale px): if all blocked, localAI1 = 1 and
///   extra drag 0.8 (while >8) and 0.88 per tick applies.
/// - Penetrate -1, local immunity -1 (one hit per target), tileCollide true.
/// - Scale = Remap(1-(1-num6)^2, 0..1, 1.5..1) * ai[2]; opacity peaks around ticks
///   9..31 and fades to 0 at tick 43.
/// 3D mapping: swept segment hit test and voxel terrain raycast; camera-space
/// layered vanilla crescent frames Projectile_985 with DrawProj_TerraBlade2Shot
/// blue/green palette.
/// </summary>
public partial class TerraBladeBeamProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int ProjectileId => 985;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 6.5f;
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerTick { get; set; } = Vector3.Forward * 60f;
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public int SpinDirection { get; set; } = 1;
    public float Ai1Ticks { get; set; } = 18f;
    public float ItemScale { get; set; } = 1f;
    public float CurrentOpacity { get; private set; }
    public float CurrentScale { get; private set; } = 1.5f;
    public float ElapsedTicks => _localAi0;
    public float MaxDurationTicks => Ai1Ticks + 25f;
    public float DamageDisableTicks => Mathf.Lerp(Ai1Ticks, Ai1Ticks + 25f, 0.65f);
    public bool DamageActive => _damageActive && !_finished;
    public bool LocalAi1WallDampened => _localAi1 >= 1f;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public int VisualLayerCount => _layers.Count;
    public float HitRadius { get; set; } = 0.85f;

    private const float PxWorld = 0.5f / 16f;
    private const float InitialSpeedPxPerTick = 60f;
    private float _localAi0;
    private float _localAi1;
    private bool _damageActive = true;
    private bool _finished;
    private float _opacityOverride = -1f;
    private readonly HashSet<ulong> _hitIds = new();
    private readonly List<BeamVisualLayer> _layers = new();

    private sealed class BeamVisualLayer
    {
        public MeshInstance3D Quad = null!;
        public StandardMaterial3D Material = null!;
        public float ScaleFactor;
        public int AngleKind;
        public int ColorMode;
        public float AlphaFactor;
    }

    private static float RemapClamped(float value, float fromMin, float fromMax, float toMin, float toMax)
    {
        if (Mathf.IsEqualApprox(fromMax, fromMin)) return toMin;
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    public override void _Ready()
    {
        AddToGroup("terra_blade_beam");
        BuildVisuals();
        UpdateVisuals();
    }

    private void BuildVisuals()
    {
        Texture2D? frame0 = TrueSwordSpriteCache.Frame("Projectile_985", 0);
        Texture2D? frame3 = TrueSwordSpriteCache.Frame("Projectile_985", 3);
        if (frame0 == null || frame3 == null) return;
        // Vanilla DrawProj_TerraBlade2Shot (Main.cs 23877).
        AddLayer(frame0, 0.95f, 0, 0, 1f);
        AddLayer(frame0, 0.95f, 1, 0, 1f);
        AddLayer(frame0, 1f, 8, 3, 0.15f);
        AddLayer(frame0, 1f, 2, 1, 0.3f);
        AddLayer(frame0, 1f, 3, 1, 0.3f);
        AddLayer(frame0, 0.975f, 4, 2, 0.5f);
        AddLayer(frame3, 1f, 5, 4, 0.6f);
        AddLayer(frame3, 0.8f, 6, 4, 0.5f);
        AddLayer(frame3, 0.6f, 7, 4, 0.4f);
    }

    private void AddLayer(Texture2D texture, float scaleFactor, int angleKind, int colorMode,
        float alphaFactor)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(1f, 1f, 1f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var quad = new MeshInstance3D
        {
            Name = $"TerraBladeBeamArc{_layers.Count}",
            Mesh = new QuadMesh { Size = new Vector2(170f * PxWorld, 170f * PxWorld) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        _layers.Add(new BeamVisualLayer
        {
            Quad = quad,
            Material = mat,
            ScaleFactor = scaleFactor,
            AngleKind = angleKind,
            ColorMode = colorMode,
            AlphaFactor = alphaFactor,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        int ticks = Mathf.Max(1, Mathf.RoundToInt((float)delta * 60f));
        StepTicksForTest(ticks);
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_finished) break;
            StepTick();
        }
        UpdateVisuals();
    }

    private void StepTick()
    {
        float num3 = Ai1Ticks;
        float num4 = Ai1Ticks + 25f;
        _localAi0 += 1f;
        float num6 = RemapClamped(_localAi0, Ai1Ticks * 0.4f, num4, 0f, 1f);
        float fromValue2 = 1f - (1f - num6) * (1f - num6);
        CurrentScale = RemapClamped(fromValue2, 0f, 1f, 1.5f, 1f) * Mathf.Max(0.01f, ItemScale);
        CurrentOpacity = RemapClamped(_localAi0, 0f, Ai1Ticks * 0.5f, 0f, 1f) *
            RemapClamped(_localAi0, num4 - 12f, num4, 1f, 0f);
        if (_localAi0 >= num4)
        {
            Finish();
            return;
        }
        _damageActive = _localAi0 < Mathf.Lerp(num3, num4, 0.65f);
        if (VelocityPxPerTick.Length() > 8f)
        {
            VelocityPxPerTick *= 0.94f;
            if (_localAi1 == 0f)
            {
                Vector3 dir = VelocityPxPerTick.LengthSquared() > 0.0001f
                    ? VelocityPxPerTick.Normalized()
                    : AimDirection.Normalized();
                if (!CanHitFan(dir, 110f * CurrentScale * PxWorld))
                    _localAi1 = 1f;
            }
            if (_localAi1 == 1f && VelocityPxPerTick.Length() > 8f)
                VelocityPxPerTick *= 0.8f;
            if (_localAi1 == 1f)
                VelocityPxPerTick *= 0.88f;
        }
        if (!_damageActive)
        {
            _localAi0 += 3f;
            VelocityPxPerTick *= 0.76f;
        }
        if (_localAi0 < 10f && (_localAi1 == 1f || !_damageActive))
        {
            _localAi0 += 1f;
            VelocityPxPerTick *= 0.85f;
        }

        Vector3 oldPosition = GlobalPosition;
        Vector3 step = VelocityPxPerTick * PxWorld;
        float distance = step.Length();
        if (distance > 0.0001f)
        {
            Vector3 dir = step / distance;
            if (TryRaycastTerrain(GlobalPosition, dir, distance + 0.05f, out Vector3 hitPoint))
            {
                GlobalPosition = hitPoint;
                Finish();
                return;
            }
            GlobalPosition += step;
        }
        if (_damageActive && !_finished)
            TryHitHostiles(oldPosition, GlobalPosition);
    }

    private bool CanHitFan(Vector3 dir, float distanceWorld)
    {
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 axis = dir.Cross(Vector3.Up);
        if (axis.LengthSquared() < 0.0001f) axis = Vector3.Right;
        axis = axis.Normalized();
        float[] factors = [-1f, -0.5f, 0f, 0.5f, 1f];
        float maxAngle = Mathf.Pi / 4f * 0.25f;
        foreach (float factor in factors)
        {
            Vector3 fanDir = dir.Rotated(axis, maxAngle * factor).Normalized();
            var hit = tool.Raycast(GlobalPosition, fanDir, distanceWorld + 0.05f);
            if (hit == null) return true;
        }
        return false;
    }

    private bool TryRaycastTerrain(Vector3 from, Vector3 dir, float maxDistance, out Vector3 hitPoint)
    {
        hitPoint = from;
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(from, dir, maxDistance);
        if (hit == null) return false;
        hitPoint = from + dir * Mathf.Max(0f, hit.Distance - 0.02f);
        return true;
    }

    private void TryHitHostiles(Vector3 segmentStart, Vector3 segmentEnd)
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_hitIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (DistanceToSegment(targetCenter, segmentStart, segmentEnd) > HitRadius + 0.65f)
                continue;
            _hitIds.Add(id);
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = new(VelocityPxPerTick.X, 0f, VelocityPxPerTick.Z);
            if (kb.LengthSquared() < 0.0001f) kb = Vector3.Forward;
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float denom = ab.LengthSquared();
        if (denom < 0.0001f) return point.DistanceTo(a);
        float t = Mathf.Clamp((point - a).Dot(ab) / denom, 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        foreach (var layer in _layers)
            if (layer.Quad != null && GodotObject.IsInstanceValid(layer.Quad))
                layer.Quad.Visible = false;
        QueueFree();
    }

    public void SetShowcaseState(Vector3 position, Vector3 direction, float elapsedTicks,
        float opacityOverride = -1f)
    {
        GlobalPosition = position;
        Vector3 dir = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Forward;
        AimDirection = dir;
        VelocityPxPerTick = dir * InitialSpeedPxPerTick;
        _localAi0 = elapsedTicks;
        _opacityOverride = opacityOverride;
        float num4 = Ai1Ticks + 25f;
        float num6 = RemapClamped(_localAi0, Ai1Ticks * 0.4f, num4, 0f, 1f);
        float fromValue2 = 1f - (1f - num6) * (1f - num6);
        CurrentScale = RemapClamped(fromValue2, 0f, 1f, 1.5f, 1f) * Mathf.Max(0.01f, ItemScale);
        CurrentOpacity = RemapClamped(_localAi0, 0f, Ai1Ticks * 0.5f, 0f, 1f) *
            RemapClamped(_localAi0, num4 - 12f, num4, 1f, 0f);
        UpdateVisuals();
    }

    private Color ResolveColor(int mode, float opacity)
    {
        Color color;
        switch (mode)
        {
            case 0:
                color = new Color(45f / 255f, 124f / 255f, 205f / 255f);
                break;
            case 1:
                color = new Color(34f / 255f, 177f / 255f, 76f / 255f);
                break;
            case 2:
                color = new Color(181f / 255f, 230f / 255f, 29f / 255f);
                break;
            case 3:
                color = new Color(0.85f, 0.95f, 1f);
                break;
            default:
                color = Colors.White;
                break;
        }
        color.A = opacity;
        return color;
    }

    private float ResolveAngle(BeamVisualLayer layer, float rotation, float num)
    {
        float spin = SpinDirection;
        float oneMinus = 1f - num;
        return layer.AngleKind switch
        {
            0 => rotation + spin * (Mathf.Pi / 4f) * 0.5f * -1f * oneMinus,
            1 => rotation + spin * (Mathf.Pi / 4f) * 0.5f * oneMinus,
            2 => rotation + spin * 0.25f * oneMinus,
            3 => rotation - spin * 0.25f * oneMinus,
            4 => rotation + spin * 0.15f * oneMinus,
            5 => rotation + spin * 0.05f * oneMinus,
            6 => rotation - spin * 0.05f,
            7 => rotation - spin * 0.1f,
            _ => rotation + spin * 0.01f,
        };
    }

    private void UpdateVisuals()
    {
        if (_layers.Count == 0) return;
        Camera3D? cam = OwnerPlayer?.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        Vector3 dir = VelocityPxPerTick.LengthSquared() > 0.0001f
            ? VelocityPxPerTick.Normalized()
            : AimDirection.Normalized();
        Vector2 projected = new(dir.Dot(right), dir.Dot(up));
        float rotation = projected.LengthSquared() > 0.0001f
            ? Mathf.Atan2(projected.Y, projected.X)
            : 0f;
        float num = RemapClamped(_localAi0, 0f, Ai1Ticks + 30f, 0f, 1f);
        float opacity = _opacityOverride >= 0f ? _opacityOverride : CurrentOpacity;
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            if (layer.Quad == null || !GodotObject.IsInstanceValid(layer.Quad)) continue;
            float angle = ResolveAngle(layer, rotation, num);
            float quadScale = CurrentScale * layer.ScaleFactor;
            Color color = ResolveColor(layer.ColorMode, opacity * layer.AlphaFactor);
            layer.Material.AlbedoColor = color;
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            Vector3 rx = (right * c + up * s) * quadScale;
            Vector3 ry = (-right * s + up * c) * quadScale;
            Basis basis = new(rx, ry, forward);
            layer.Quad.GlobalTransform = new Transform3D(basis, GlobalPosition);
            layer.Quad.Visible = opacity > 0.02f;
        }
    }
}
