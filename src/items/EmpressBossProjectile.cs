using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Empress of Light hostile projectiles (vanilla 1.4.6.2 AI_120 HallowBoss):
/// - Bolt: Projectile 873 HallowBossRainbowStreak (drifts, then homes on the target).
/// - Aurora: Projectile 874 HallowBossDeathAurora (stationary sky aurora hazard).
/// - Rainbow: Projectile 872 HallowBossLastingRainbow (curving ring of lasting waves).
/// - Lance: Projectile 919 FairyQueenLance (telegraphed line dash).
/// - SunRay: Projectile 923 FairyQueenSunDance (boss-attached rotating ray).
/// Derives from BossHazardProjectile so host-authoritative spawning/removal works with the
/// existing boss-projectile networking pipeline (clients receive straight-line proxies).
/// </summary>
public partial class EmpressBossProjectile : BossHazardProjectile
{
    public string Kind { get; set; } = "Bolt";
    public float HomingDelay { get; set; } = 1.0f;
    public float HomingSpeed { get; set; } = 9.5f;
    public float HomingTurnRate { get; set; } = 3.2f;
    public float HomingDriftDrag { get; set; } = 0.45f;

    public float WaitSeconds { get; set; } = 0.55f;
    public Vector3 FiringDirection { get; set; } = Vector3.Forward;
    public float FiringSpeed { get; set; } = 17f;
    public float AngularVelocity { get; set; } = 0.52f;

    public bool AttachToOwner { get; set; }
    public Boss? OwnerBoss { get; set; }
    public float BaseAngle { get; set; }
    public float CurrentAngle { get; private set; }
    public float BeamLength { get; set; } = 20f;
    public float BeamWidth { get; set; } = 2.0f;
    public float HitCooldownSeconds { get; set; } = 0.55f;
    public float Hue { get; set; }
    public bool IsFiring { get; private set; }
    public float AgeSeconds => _empressAge;

    private float _empressAge;
    private float _hitCooldown;
    private readonly List<StandardMaterial3D> _tintMaterials = [];
    private readonly List<MeshInstance3D> _beamQuads = [];
    private Node3D? _visualRoot;
    private Color _baseTint = Colors.White;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        AddToGroup("hostile_projectile");
        switch (Kind)
        {
            case "Aurora":
                _baseTint = new Color(1f, 0.88f, 1f);
                BuildBillboardVisual("Projectile_874", new Vector2(8.4f, 2.0f), _baseTint, new Rect2(0, 0, 800, 184));
                AddLight(new Color(1f, 0.82f, 1f), 1.8f, 8f);
                break;
            case "Rainbow":
                _baseTint = Color.FromHsv(0.78f, 0.62f, 1f);
                BuildBillboardVisual("Projectile_872", new Vector2(1.9f, 1.45f), _baseTint, new Rect2(0, 164, 144, 104));
                break;
            case "Lance":
                _baseTint = new Color(1f, 0.86f, 1f, 0.62f);
                BuildBeamVisual("Projectile_919", 3.6f, 0.62f, _baseTint);
                break;
            case "SunRay":
                _baseTint = new Color(1f, 0.92f, 1f, 0.92f);
                BuildBeamVisual("Projectile_923", BeamLength, BeamWidth, _baseTint, new Rect2(0, 0, 802, 102));
                break;
            default: // Bolt (Projectile 873)
                _baseTint = Color.FromHsv(0.78f, 0.6f, 1f);
                BuildBillboardVisual("Projectile_873", new Vector2(1.25f, 1.25f), _baseTint, new Rect2(0, 0, 72, 72));
                break;
        }
        UpdateVisualTint();
    }

    private Texture2D? LoadVisualTexture(string spriteName, Rect2 region)
    {
        var texture = LocalAssets.Image(spriteName);
        if (texture == null) return null;
        if (region.Size.X <= 0f || region.Size.Y <= 0f) return texture;
        return new AtlasTexture { Atlas = texture, Region = region };
    }

    private StandardMaterial3D MakeUnshadedMaterial(Texture2D? texture, Color tint)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = tint,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = tint,
            EmissionEnergyMultiplier = 1.35f,
            NoDepthTest = false,
        };
        _tintMaterials.Add(material);
        return material;
    }

    private void BuildBillboardVisual(string spriteName, Vector2 size, Color tint, Rect2 region)
    {
        _visualRoot = new Node3D { Name = "EmpressVisual" };
        AddChild(_visualRoot);
        var material = MakeUnshadedMaterial(LoadVisualTexture(spriteName, region), tint);
        material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        _visualRoot.AddChild(new MeshInstance3D
        {
            Name = "Billboard",
            Mesh = new QuadMesh { Size = size },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private void BuildBeamVisual(string spriteName, float length, float width, Color tint, Rect2 region = default)
    {
        _visualRoot = new Node3D { Name = "EmpressBeam" };
        AddChild(_visualRoot);
        var texture = LoadVisualTexture(spriteName, region);
        Vector3 dir = FiringDirection.LengthSquared() > 0.001f ? FiringDirection.Normalized() : Vector3.Forward;
        for (int i = 0; i < 2; i++)
        {
            var material = MakeUnshadedMaterial(texture, tint);
            // Texture 919 is a horizontal lance (120x24); keep it aligned along the quad's long axis.
            var quad = new MeshInstance3D
            {
                Name = $"BeamQuad_{i}",
                Mesh = new QuadMesh { Size = new Vector2(width, length) },
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _visualRoot.AddChild(quad);
            _beamQuads.Add(quad);
        }
        ApplyBeamDirection(dir);
    }

    private void ApplyBeamDirection(Vector3 direction)
    {
        if (_beamQuads.Count == 0 || _visualRoot == null) return;
        if (direction.LengthSquared() < 0.0001f) direction = Vector3.Forward;
        direction = direction.Normalized();
        Vector3 referenceUp = Mathf.Abs(direction.Dot(Vector3.Up)) > 0.94f ? Vector3.Right : Vector3.Up;
        Vector3 widthA = referenceUp.Cross(direction).Normalized();
        if (widthA.LengthSquared() < 0.001f) widthA = Vector3.Right;
        Vector3 widthB = direction.Cross(widthA).Normalized();
        for (int i = 0; i < _beamQuads.Count; i++)
        {
            Vector3 yAxis = i == 0 ? widthA : widthB;
            // Local X follows the beam direction so horizontal vanilla textures align with it.
            Basis basis = new(direction, yAxis, direction.Cross(yAxis).Normalized());
            _beamQuads[i].Transform = new Transform3D(basis, Vector3.Zero);
        }
    }

    private void AddLight(Color color, float energy, float range)
    {
        AddChild(new OmniLight3D
        {
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            ShadowEnabled = false,
        });
    }

    private void UpdateVisualTint()
    {
        Color tint = _baseTint;
        if (Kind == "Bolt" || Kind == "Rainbow")
            tint = Color.FromHsv((Hue + 0.78f) % 1f, 0.62f, 1f);
        else if (Kind == "SunRay")
        {
            float angleHue = (CurrentAngle / Mathf.Tau + _empressAge / 3f) % 1f;
            tint = Color.FromHsv((angleHue + 1f) % 1f, 0.72f, 1f, 0.86f);
        }
        else if (Kind == "Lance" && IsFiring)
            tint = Color.FromHsv((_empressAge * 0.9f) % 1f, 0.55f, 1f, 0.95f);
        foreach (var material in _tintMaterials)
        {
            material.AlbedoColor = tint;
            material.Emission = tint;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _empressAge += dt;
        if (_empressAge >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (_hitCooldown > 0f) _hitCooldown -= dt;

        switch (Kind)
        {
            case "Lance":
                TickLance(dt);
                break;
            case "SunRay":
                TickSunRay(dt);
                break;
            case "Rainbow":
                TickRainbow(dt);
                break;
            case "Aurora":
                TickAurora(dt);
                break;
            default:
                TickBolt(dt);
                break;
        }
        UpdateVisualTint();
    }

    private bool TargetValid() =>
        TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead;

    private void DamageTargetIfClose(float extraRadius, bool destroyOnHit)
    {
        if (!TargetValid()) return;
        Vector3 center = TargetPlayer!.GlobalPosition + Vector3.Up * 0.75f;
        if (center.DistanceTo(GlobalPosition) > Radius + 0.75f + extraRadius) return;
        if (_hitCooldown > 0f) return;
        Vector3 dir = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : FiringDirection.Normalized();
        if (Damage > 0)
            TargetPlayer.TakeDamage(Damage, dir, 4.5f, DamageType.Contact, DeathSource);
        _hitCooldown = HitCooldownSeconds;
        if (destroyOnHit) QueueFree();
    }

    private void TickBolt(float dt)
    {
        if (_empressAge >= HomingDelay && TargetValid())
        {
            Vector3 target = TargetPlayer!.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 to = target - GlobalPosition;
            if (to.LengthSquared() > 0.0001f)
            {
                Vector3 desired = to.Normalized() * HomingSpeed;
                float amount = 1f - Mathf.Exp(-HomingTurnRate * dt);
                Velocity = Velocity.LengthSquared() < 0.01f
                    ? desired
                    : Velocity.Lerp(desired, amount).Normalized() * Mathf.Lerp(Velocity.Length(), HomingSpeed, amount);
            }
        }
        else
        {
            Velocity *= Mathf.Exp(-HomingDriftDrag * dt);
        }
        GlobalPosition += Velocity * dt;
        DamageTargetIfClose(0f, true);
    }

    private void TickAurora(float dt)
    {
        if (_visualRoot != null)
            _visualRoot.Scale = Vector3.One * (1f + Mathf.Sin(_empressAge * 3.2f) * 0.06f);
        DamageTargetIfClose(0.5f, false);
    }

    private void TickRainbow(float dt)
    {
        float ramp = Mathf.Clamp(_empressAge / 0.5f, 0f, 1f);
        if (Velocity.LengthSquared() > 0.0001f)
            Velocity = Velocity.Rotated(Vector3.Up, AngularVelocity * ramp * dt);
        GlobalPosition += Velocity * dt;
        if (_visualRoot != null)
            _visualRoot.RotateZ(AngularVelocity * 1.6f * dt);
        DamageTargetIfClose(0f, false);
    }

    private void TickLance(float dt)
    {
        if (!IsFiring)
        {
            if (_empressAge < WaitSeconds) return;
            IsFiring = true;
            Vector3 dir = FiringDirection.LengthSquared() > 0.001f ? FiringDirection.Normalized() : Vector3.Forward;
            Velocity = dir * FiringSpeed;
            ApplyBeamDirection(dir);
        }
        GlobalPosition += Velocity * dt;
        DamageTargetIfClose(0.15f, true);
    }

    private void TickSunRay(float dt)
    {
        if (OwnerBoss == null || !GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead)
        {
            QueueFree();
            return;
        }
        GlobalPosition = OwnerBoss.GlobalPosition + Vector3.Up * 0.45f;
        float startSweep = 50f / 60f;
        float sweepTicks = 130f / 60f;
        float progress = Mathf.Clamp((_empressAge - startSweep) / sweepTicks, 0f, 1f);
        CurrentAngle = BaseAngle + progress * (Mathf.Pi / 9f);
        Vector3 dir = new(Mathf.Cos(CurrentAngle), 0f, Mathf.Sin(CurrentAngle));
        ApplyBeamDirection(dir);

        if (!TargetValid() || _hitCooldown > 0f) return;
        Vector3 playerCenter = TargetPlayer!.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 origin = GlobalPosition;
        Vector3 toPlayer = playerCenter - origin;
        float projected = Mathf.Clamp(toPlayer.Dot(dir), 0f, BeamLength);
        Vector3 closest = origin + dir * projected;
        if (playerCenter.DistanceTo(closest) <= 0.78f + 0.45f)
        {
            TargetPlayer.TakeDamage(Damage, dir, 6f, DamageType.Contact, DeathSource);
            _hitCooldown = HitCooldownSeconds;
        }
    }

    private PlayerDeathSource DeathSource => Kind switch
    {
        "Aurora" => VanillaDeathMessages.ForProjectileKey("HallowBossDeathAurora"),
        "Rainbow" => VanillaDeathMessages.ForProjectileKey("HallowBossLastingRainbow"),
        "Lance" => VanillaDeathMessages.ForProjectileKey("FairyQueenLance"),
        "SunRay" => VanillaDeathMessages.ForProjectileKey("FairyQueenSunDance"),
        _ => VanillaDeathMessages.ForProjectileKey("HallowBossRainbowStreak"),
    };
}
