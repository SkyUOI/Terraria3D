using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 631: Phantasm's cascading echo arrow (aiStyle 122).
/// It waits ai[1] = 0/15/30 updates with zero velocity, then homes directly at
/// 12 px/update onto the NPC that triggered it. On contact it kills and calls
/// Damage() for 30% of the triggering arrow's damage with zero knockback. If the
/// target disappears it sets ai[0] = -1, enables tile collision, and fades
/// alpha +10/update (or dies immediately when velocity is zero).
/// </summary>
public partial class PhantasmEchoProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public Entity? Target { get; set; }
    public int ProjectileId => PhantasmCatalog.EchoProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public int ExtraUpdates => PhantasmCatalog.EchoExtraUpdates;
    public int MaxUpdates => ExtraUpdates + 1;
    public int TimeLeftUpdates { get; set; } = PhantasmCatalog.EchoTimeLeftUpdates;
    public int RemainingUpdates { get; set; } = PhantasmCatalog.EchoTimeLeftUpdates;
    public int UpdateAge { get; private set; }
    public bool TileCollide { get; set; }
    public bool IgnoreWater { get; set; } = true;
    public Vector3 Velocity { get; set; }
    public int Alpha { get; private set; } = PhantasmCatalog.EchoAlphaStart;
    /// <summary>Vanilla ai[0]: -1 once the tracked target becomes invalid.</summary>
    public int Ai0 { get; private set; }
    public int InitialDelayUpdates { get; set; }
    public int DelayUpdatesRemaining { get; private set; }
    public bool TargetLost { get; private set; }
    public bool Finished => _finished;
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * PhantasmCatalog.TicksPerSecond);
    public float RemainingLifeSeconds =>
        RemainingUpdates / (MaxUpdates * PhantasmCatalog.TicksPerSecond);
    public float CollisionRadius => PhantasmCatalog.EchoCollisionRadius;
    public string SpriteName => PhantasmCatalog.EchoSpriteName;
    public float SpritePixelWorldSize => PhantasmCatalog.EchoSpritePixelWorldSize;
    public bool HitTargetThisFrame { get; private set; }
    public int HitCount { get; private set; }
    public int LastDealtDamage { get; private set; }

    private const float NpcCenterHeight = 0.7f;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = 1 };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private Vector3 _displayDirection = Vector3.Forward;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("phantasm_echo_projectile");
        DelayUpdatesRemaining = Mathf.Max(0, InitialDelayUpdates);
        if (Target == null)
            Ai0 = -1;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? texture = null;
        string path = $"res://resources/images/{SpriteName}.png";
        if (ResourceLoader.Exists(path))
            texture = ResourceLoader.Load<Texture2D>(path);
        if (texture != null && texture.GetWidth() >= 2 && texture.GetHeight() >= 2)
        {
            _material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = new Color(1f, 1f, 1f, 0f),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _quad = new MeshInstance3D
            {
                Name = "PhantasmEchoQuad",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(
                        texture.GetWidth() * SpritePixelWorldSize,
                        texture.GetHeight() * SpritePixelWorldSize),
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = _material,
            };
            AddChild(_quad);
        }
        else
        {
            _material = new StandardMaterial3D
            {
                AlbedoColor = PhantasmCatalog.EchoLightColor,
                EmissionEnabled = true,
                Emission = PhantasmCatalog.EchoLightColor,
                EmissionEnergyMultiplier = 3f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
            _quad = new MeshInstance3D
            {
                Name = "PhantasmEchoFallback",
                Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = _material,
            };
            AddChild(_quad);
        }
        _light = new OmniLight3D
        {
            Name = "PhantasmEchoLight",
            LightColor = PhantasmCatalog.EchoLightColor,
            LightEnergy = 0f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private float VisualOpacity => Mathf.Clamp((255f - Alpha) / 255f, 0f, 1f);

    private bool HasValidTarget =>
        Target != null && GodotObject.IsInstanceValid(Target) &&
        !Target.IsDead && !Target.IsQueuedForDeletion();

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        int substeps = MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished; i++)
        {
            if (RemainingUpdates <= 0)
            {
                Finish();
                break;
            }
            TickUpdate();
            if (_finished) break;
            if (TileCollide && Velocity.LengthSquared() > 0.000001f)
            {
                StepWithTerrainCollision(subDt);
                if (_finished) break;
            }
            else
            {
                GlobalPosition += Velocity * subDt;
            }
            RemainingUpdates--;
            UpdateAge++;
            if (RemainingUpdates <= 0)
            {
                Finish();
                break;
            }
        }
        if (!_finished)
        {
            UpdateVisual();
            UpdateQuadOrientation();
        }
    }

    private void TickUpdate()
    {
        HitTargetThisFrame = false;
        bool valid = HasValidTarget;
        if (!valid)
        {
            if (Ai0 != -1)
                Ai0 = -1;
            TargetLost = true;
        }

        if (valid && IsTouchingTarget())
        {
            HitTarget();
            return;
        }

        if (DelayUpdatesRemaining > 0)
        {
            DelayUpdatesRemaining--;
            Velocity = Vector3.Zero;
            return;
        }

        if (!valid)
        {
            if (Velocity.LengthSquared() <= 0.000001f)
            {
                Finish();
                return;
            }
            TileCollide = true;
            Alpha += PhantasmCatalog.EchoAlphaFadeOutPerUpdate;
            if (Alpha > 255)
            {
                Finish();
                return;
            }
            return;
        }

        Vector3 targetCenter = Target!.GlobalPosition + Vector3.Up * NpcCenterHeight;
        Vector3 delta = targetCenter - GlobalPosition;
        if (delta.LengthSquared() < 0.000001f)
            delta = _displayDirection.LengthSquared() > 0.001f
                ? _displayDirection
                : Vector3.Forward;
        _displayDirection = delta.Normalized();
        Velocity = _displayDirection * PhantasmCatalog.EchoHomingSpeedWorldPerSec;
        Alpha = Math.Max(0, Alpha - PhantasmCatalog.EchoAlphaFadeInPerUpdate);
    }

    private bool IsTouchingTarget()
    {
        if (!HasValidTarget) return false;
        Vector3 center = Target!.GlobalPosition + Vector3.Up * NpcCenterHeight;
        return center.DistanceTo(GlobalPosition) <= PhantasmCatalog.EchoCollisionRadius + 0.62f;
    }

    private void HitTarget()
    {
        if (!HasValidTarget) return;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f
            ? Velocity.Normalized()
            : _displayDirection.LengthSquared() > 0.001f
                ? _displayDirection
                : Vector3.Forward;
        int before = Target!.Health?.CurrentHealth ?? 0;
        Target.ReceiveDamage(Damage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false,
            crit: DamageCalculator.RollHitCrit(false, CritChance),
            rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = Target.Health?.CurrentHealth ?? 0;
        HitCount++;
        HitTargetThisFrame = true;
        LastDealtDamage = before - after;
        OwnerPlayer?.NotifyPhantasmEchoHit();
        Finish();
    }

    private void StepWithTerrainCollision(float dt)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        Vector3 prev = GlobalPosition;
        Vector3 next = prev + Velocity * dt;
        if (space != null)
        {
            _excludeRids.Clear();
            if (OwnerPlayer != null) _excludeRids.Add(OwnerPlayer.GetRid());
            _rayQuery.From = prev;
            _rayQuery.To = next;
            _rayQuery.Exclude = _excludeRids;
            var ray = space.IntersectRay(_rayQuery);
            if (ray.Count > 0)
            {
                var collider = ray["collider"].AsGodotObject();
                if (collider is not Entity)
                {
                    GlobalPosition = ray["position"].AsVector3();
                    Finish();
                    return;
                }
            }
        }
        GlobalPosition = next;
    }

    private void UpdateVisual()
    {
        float opacity = VisualOpacity;
        if (_material != null)
            _material.AlbedoColor = new Color(1f, 1f, 1f, opacity);
        if (_light != null)
            _light.LightEnergy = opacity * 1.6f;
    }

    private void UpdateQuadOrientation()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 camPos = cam != null ? cam.GlobalPosition : GlobalPosition + Vector3.Back;
        Vector3 zAxis = camPos - GlobalPosition;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 forward = _displayDirection.LengthSquared() > 0.001f
            ? _displayDirection.Normalized()
            : Vector3.Back;
        Vector3 tip = forward - zAxis * forward.Dot(zAxis);
        if (tip.LengthSquared() < 0.04f)
        {
            Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
            Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
            tip = (camRight * 0.88f + camUp * 0.48f).Normalized();
        }
        else
        {
            tip = tip.Normalized();
        }
        Vector3 v = zAxis.Cross(tip);
        Vector3 xAxis = -(tip + v) / Mathf.Sqrt(2f);
        Vector3 yAxis = (tip - v) / Mathf.Sqrt(2f);
        _quad.GlobalTransform = new Transform3D(
            new Basis(xAxis, yAxis, zAxis), GlobalPosition);
    }

    /// <summary>Test/showcase helper: force alpha and visual opacity immediately.</summary>
    public void SetAlphaForShowcase(int alpha)
    {
        Alpha = Mathf.Clamp(alpha, 0, 255);
        UpdateVisual();
    }

    /// <summary>Showcase helper: set flight direction and visible opacity while frozen.</summary>
    public void ConfigureForShowcase(Vector3 velocity, int alpha)
    {
        Velocity = velocity;
        if (velocity.LengthSquared() > 0.001f)
            _displayDirection = velocity.Normalized();
        SetAlphaForShowcase(alpha);
        UpdateQuadOrientation();
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
