using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 973 (True Night's Edge secondary blade), aiStyle 191:
/// - Spawned with half the weapon damage (base 70 / 2 = 35), penetrate 3,
///   local immunity 10 ticks, tileCollide false, timeLeft 90 (kills at tick 90;
///   damage is zeroed at tick >= 80; opacity fades from tick 82 to 97).
/// - Each tick: localAI0 += 1, localAI1 += 1; center = MountedCenter - velocity +
///   velocity * Remap(localAI1, 12.8, 97, 0, 1)^2 * 77; rotation += spin * 2pi *
///   (4 + opacity * 4) / 90; scale = Remap(localAI0, 34, 97, 1.12, 1) * itemScale.
/// 3D mapping: same owner-relative path/rotation in 3D (aim velocity 14 px/tick),
/// rendered as framed vanilla crescent quads from Projectile_973 (frame 0 + frame 3
/// highlight + one ghost trail) oriented in camera space around its 3D center.
/// </summary>
public partial class TrueNightsEdgeBladeProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 35;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4.75f;
    public int ArmorPenetration { get; set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public int SpinDirection { get; set; } = 1;
    public float ItemScale { get; set; } = 1f;
    public float DurationSeconds { get; set; } = 90f / 60f;
    public float LocalHitCooldownSeconds { get; set; } = 10f / 60f;
    public int PierceRemaining { get; private set; } = 3;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public float ElapsedTicks => _tick;
    public bool DamageActive => _tick < 80f && PierceRemaining > 0;
    public float CurrentOpacity { get; private set; }
    public float CurrentScale { get; private set; } = 1f;
    public float VisualAngle { get; private set; }
    public int VisualLayerCount => _layers.Count;

    private const float PxWorld = 0.5f / 16f;
    private const float SpeedPxPerTick = 14f;
    private const float VanillaVisualScale = 1.1f;
    private const float BladeHitRadius = 1.0f;
    private float _tick;
    private bool _finished;
    private readonly List<BladeVisualLayer> _layers = new();

    private sealed class BladeVisualLayer
    {
        public MeshInstance3D Quad = null!;
        public StandardMaterial3D Material = null!;
        public int ColorMode;
        public float ScaleFactor;
        public float AlphaFactor;
        public float TrailSteps;
        public float AngleOffsetTurns;
    }

    private static float RemapClamped(float value, float fromMin, float fromMax, float toMin, float toMax)
    {
        if (Mathf.IsEqualApprox(fromMax, fromMin)) return toMin;
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    public override void _Ready()
    {
        AddToGroup("true_nights_edge_blade");
        BuildVisuals();
        UpdateVisuals();
    }

    private void BuildVisuals()
    {
        Texture2D? frame0 = TrueSwordSpriteCache.Frame("Projectile_973", 0);
        Texture2D? frame3 = TrueSwordSpriteCache.Frame("Projectile_973", 3);
        if (frame0 == null || frame3 == null) return;
        // Vanilla DrawProj_TrueNightsEdge: dark purple outer, blue/green inner core,
        // frame-3 white rim and a fading previous-position ghost (oldPos[1]).
        AddLayer(frame0, 0, 0.975f, 1f, 0f, 0f);
        AddLayer(frame0, 1, 0.975f, 0.5f, 0f, 0f);
        AddLayer(frame0, 2, 0.8f, 0.6f, 0f, 0f);
        AddLayer(frame3, 3, 1f, 0.4f, 0f, 0f);
        AddLayer(frame0, 0, 0.975f, 0.2125f, 1f, -0.1f);
    }

    private void AddLayer(Texture2D texture, int colorMode, float scaleFactor, float alphaFactor,
        float trailSteps, float angleOffsetTurns)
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
            Name = $"BladeLayer{_layers.Count}",
            Mesh = new QuadMesh { Size = new Vector2(170f * PxWorld, 170f * PxWorld) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        _layers.Add(new BladeVisualLayer
        {
            Quad = quad,
            Material = mat,
            ColorMode = colorMode,
            ScaleFactor = scaleFactor,
            AlphaFactor = alphaFactor,
            TrailSteps = trailSteps,
            AngleOffsetTurns = angleOffsetTurns,
        });
    }

    private Vector3 ResolveAim()
    {
        Vector3 aim = AimDirection;
        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
        return aim.Normalized();
    }

    private Vector3 ResolveCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition;
        Vector3 velocityPerTick = ResolveAim() * (SpeedPxPerTick * PxWorld);
        // Vanilla uses localAI[1] (incremented once per tick, first tick = 1) which
        // matches _tick after the per-tick increment in _PhysicsProcess.
        float t = RemapClamped(_tick, 12.8f, 97f, 0f, 1f);
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        return ownerCenter + velocityPerTick * (-1f + 77f * t * t);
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
        float ticks = dt * 60f;
        _tick += ticks;
        // Vanilla AI_191: localAI0 += 1; Opacity = Remap(localAI0, 0, ai1, 0, 1) *
        // Remap(localAI0, ai1 + 50, ai1 + 65, 1, 0). ai1 = 32.
        CurrentOpacity = RemapClamped(_tick, 0f, 32f, 0f, 1f) *
            RemapClamped(_tick, 82f, 97f, 1f, 0f);
        CurrentScale = RemapClamped(_tick, 34f, 97f, 1.12f, 1f) *
            Mathf.Max(0.01f, ItemScale);
        VisualAngle += SpinDirection * ticks * (Mathf.Tau * (4f + CurrentOpacity * 4f) / 90f);
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        UpdateVisuals();
        if (_tick < 80f && PierceRemaining > 0 && _tick < 90f)
        {
            HitTargets(center);
            if (_finished) return;
        }
        if (_tick >= DurationSeconds * 60f)
        {
            _finished = true;
            QueueFree();
        }
    }

    private Color ResolveLayerColor(int colorMode, float opacity)
    {
        float blend = opacity * opacity;
        Color color;
        switch (colorMode)
        {
            case 0:
                color = new Color(40f / 255f, 20f / 255f, 60f / 255f)
                    .Lerp(new Color(80f / 255f, 160f / 255f, 50f / 255f), blend);
                break;
            case 1:
                color = new Color(80f / 255f, 40f / 255f, 180f / 255f)
                    .Lerp(new Color(155f / 255f, 1f, 100f / 255f), blend);
                break;
            case 2:
                color = new Color(80f / 255f, 30f / 255f, 160f / 255f)
                    .Lerp(new Color(200f / 255f, 1f, 0f), blend);
                break;
            default:
                color = Colors.White;
                break;
        }
        color.A = opacity;
        return color;
    }

    private void UpdateVisuals()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 center = ResolveCenter();
        Vector3 aim = ResolveAim();
        Vector3 velocityPerTick = aim * (SpeedPxPerTick * PxWorld);
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            if (layer.Quad == null || !GodotObject.IsInstanceValid(layer.Quad)) continue;
            Vector3 layerCenter = center - velocityPerTick * (0.5f * layer.TrailSteps);
            float angle = VisualAngle + SpinDirection * (Mathf.Tau * layer.AngleOffsetTurns);
            float quadScale = CurrentScale * VanillaVisualScale * layer.ScaleFactor;
            Color layerColor = ResolveLayerColor(layer.ColorMode, CurrentOpacity);
            layerColor.A = CurrentOpacity * layer.AlphaFactor;
            layer.Material.AlbedoColor = layerColor;
            Basis basis;
            Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                Vector3 right = cam.GlobalBasis.X.Normalized();
                Vector3 up = cam.GlobalBasis.Y.Normalized();
                Vector3 forward = -cam.GlobalBasis.Z.Normalized();
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                Vector3 rx = (right * c + up * s) * quadScale;
                Vector3 ry = (-right * s + up * c) * quadScale;
                basis = new Basis(rx, ry, forward);
            }
            else
            {
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                basis = new Basis(
                    new Vector3(c * quadScale, s * quadScale, 0f),
                    new Vector3(-s * quadScale, c * quadScale, 0f),
                    Vector3.Forward);
            }
            layer.Quad.GlobalTransform = new Transform3D(basis, layerCenter);
            layer.Quad.Visible = CurrentOpacity > 0.02f;
        }
    }

    private void HitTargets(Vector3 center)
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            if (PierceRemaining <= 0) break;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - center;
            if (new Vector2(delta.X, delta.Z).Length() > BladeHitRadius ||
                Mathf.Abs(delta.Y) > 2.0f)
                continue;
            if (!WeaponHitImmunity.AllowLocal(hostile.GetInstanceId(), GetInstanceId(),
                    LocalHitCooldownSeconds))
                continue;
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 dir = new(delta.X, 0f, delta.Z);
            if (dir.LengthSquared() < 0.0001f) dir = ResolveAim();
            dir = dir.Normalized();
            hostile.ReceiveDamage(damage, dir, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                // Vanilla penetrate reaches 0 and the projectile is killed at the end
                // of the same update (stopsDealingDamageAfterPenetrateHits is false).
                _finished = true;
                QueueFree();
                return;
            }
        }
    }

    public void SetProgressForShowcase(float progress)
    {
        progress = Mathf.Clamp(progress, 0f, 1f);
        _tick = progress * DurationSeconds * 60f;
        CurrentOpacity = RemapClamped(_tick, 0f, 32f, 0f, 1f) *
            RemapClamped(_tick, 82f, 97f, 1f, 0f);
        CurrentScale = RemapClamped(_tick, 34f, 97f, 1.12f, 1f) *
            Mathf.Max(0.01f, ItemScale);
        VisualAngle = SpinDirection * progress * Mathf.Tau * 3.5f;
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        UpdateVisuals();
    }
}
