using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Deerclops (NPC 668) hostile projectiles matching vanilla 1.4.6.2:
/// - IceSpike: Projectile 961 / AI_157 ground ice eruption (13 base damage, 20-tick life,
///   applies Frozen buff 47 for 20 ticks; frame 0..4 of the 200x48 sheet rotated upright).
/// - IceChunk: Projectile 962 rubble chunk thrown from the ground with gravity
///   (18 base damage, 220-tick life, 34x34 frames 6..11 of the 3x4 sheet).
/// - ShadowHand: Projectile 965 / AI_187 Insanity Shadow that waits, then dashes through
///   the player (10 base damage), drawn as a black hand with four orbiting violet afterimages.
/// Derives from BossHazardProjectile so the existing host projectile tracking/removal works.
/// </summary>
public partial class DeerclopsBossProjectile : BossHazardProjectile
{
    public string Kind { get; set; } = "IceSpike";
    public float WaitSeconds { get; set; } = 0.55f;
    public Vector3 TelegraphDirection { get; set; } = Vector3.Forward;
    public float DashSpeed { get; set; } = 18f;
    public float Gravity { get; set; } = 16.875f; // vanilla 0.15 px/tick^2
    public bool IsDashing { get; private set; }
    public float AgeSeconds => _age;
    public bool HasHitPlayer { get; private set; }
    public int IceVariant { get; private set; }

    private float _age;
    private StandardMaterial3D? _material;
    private Color _baseColor = Colors.White;
    private Node3D? _ghostPivot;
    private float _dashClock;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        switch (Kind)
        {
            case "IceChunk":
                BuildIceChunk();
                break;
            case "ShadowHand":
                BuildShadowHand();
                break;
            default:
                BuildIceSpike();
                break;
        }
    }

    private void AddHazardLight(Color color, float energy, float range)
    {
        AddChild(new OmniLight3D
        {
            Name = "DeerclopsHazardLight",
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            ShadowEnabled = false,
        });
    }

    private void BuildIceSpike()
    {
        IceVariant = GD.RandRange(0, 4);
        _baseColor = new Color(0.82f, 0.95f, 1f, 1f);
        var raw = LocalAssets.RawImage("Projectile_961");
        if (raw == null || IceVariant * 48 + 48 > raw.GetHeight()) return;
        // Sheet is 1 column x 5 rows of 200x48 horizontal spikes; rotate upright so the
        // tip points up like vanilla draws it rotated with mostly-upward velocity.
        var frameImage = raw.GetRegion(new Rect2I(0, IceVariant * 48, 200, 48));
        frameImage.Rotate90(ClockDirection.Counterclockwise);
        const float pixel = 0.025f;
        var texture = ImageTexture.CreateFromImage(frameImage);
        _material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(_baseColor.R, _baseColor.G, _baseColor.B, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.82f, 1f),
            EmissionEnergyMultiplier = 0.85f,
        };
        // 48px wide x 200px tall frame; vanilla origin is 16px from the base of the spike.
        float width = 48f * pixel;
        float height = 200f * pixel;
        float bottomBelowGround = 16f * pixel;
        AddChild(new MeshInstance3D
        {
            Name = "IceSpikeVisual",
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            MaterialOverride = _material,
            Position = new Vector3(0f, height * 0.5f - bottomBelowGround, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddHazardLight(new Color(0.62f, 0.86f, 1f), 1.5f, 5.2f);
    }

    private void BuildIceChunk()
    {
        int frame = 6 + GD.RandRange(0, 5);
        int col = frame % 3;
        int row = frame / 3;
        _baseColor = new Color(0.88f, 0.96f, 1f, 1f);
        var raw = LocalAssets.RawImage("Projectile_962");
        if (raw == null) return;
        int frameW = raw.GetWidth() / 3;
        int frameH = raw.GetHeight() / 4;
        if (col * frameW + frameW > raw.GetWidth() || row * frameH + frameH > raw.GetHeight()) return;
        var texture = ImageTexture.CreateFromImage(raw.GetRegion(new Rect2I(col * frameW, row * frameH, frameW, frameH)));
        _material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = _baseColor,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.82f, 1f),
            EmissionEnergyMultiplier = 0.75f,
        };
        const float pixel = 0.03125f;
        AddChild(new MeshInstance3D
        {
            Name = "IceChunkVisual",
            Mesh = new QuadMesh { Size = new Vector2(frameW * pixel, frameH * pixel) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddHazardLight(new Color(0.62f, 0.86f, 1f), 1.1f, 4.0f);
    }

    private void BuildShadowHand()
    {
        var raw = LocalAssets.RawImage("Projectile_965");
        if (raw == null) return;
        var texture = ImageTexture.CreateFromImage(raw);
        const float pixel = 0.03125f;
        Vector2 size = new Vector2(raw.GetWidth(), raw.GetHeight()) * pixel;
        _ghostPivot = new Node3D { Name = "ShadowHandGhosts" };
        AddChild(_ghostPivot);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi * 0.5f;
            var ghost = MakeHandQuad($"HazardGhost_{i}", texture, size, new Color(0.5f, 0.27f, 0.9f, 0.34f));
            ghost.Position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 6f * pixel;
            _ghostPivot.AddChild(ghost);
        }
        _material = MakeHandMaterial(texture, new Color(0.05f, 0.02f, 0.08f, 1f));
        _material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
        _material.AlphaScissorThreshold = 0.5f;
        AddChild(new MeshInstance3D
        {
            Name = "ShadowHandVisual",
            Mesh = new QuadMesh { Size = size },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddHazardLight(new Color(0.55f, 0.3f, 0.95f), 1.6f, 5.5f);
    }

    private static StandardMaterial3D MakeHandMaterial(Texture2D texture, Color tint)
    {
        return new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = tint,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        };
    }

    private static MeshInstance3D MakeHandQuad(string nodeName, Texture2D texture, Vector2 size, Color tint)
    {
        var material = MakeHandMaterial(texture, tint);
        material.EmissionEnabled = true;
        material.Emission = new Color(0.4f, 0.2f, 0.85f);
        material.EmissionEnergyMultiplier = 0.3f;
        return new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new QuadMesh { Size = size },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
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
        if (TargetPlayer == null || !GodotObject.IsInstanceValid(TargetPlayer) || TargetPlayer.IsDead)
        {
            // Display-only client proxy: animate/move from replicated state without hurting anyone.
            TickProxyMotion(dt);
            return;
        }

        Vector3 targetCenter = TargetPlayer.GlobalPosition + Vector3.Up * 0.85f;
        switch (Kind)
        {
            case "IceChunk":
                Velocity += Vector3.Down * Gravity * dt;
                GlobalPosition += Velocity * dt;
                if (!HasHitPlayer)
                    CheckTargetHit(targetCenter, Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Up);
                break;
            case "ShadowHand":
                _dashClock += dt;
                if (_ghostPivot != null)
                    _ghostPivot.RotateZ(dt * 7.5f);
                if (!IsDashing)
                {
                    if (_material != null)
                    {
                        float progress = Mathf.Clamp(_age / Mathf.Max(0.05f, WaitSeconds), 0f, 1f);
                        _material.AlbedoColor = new Color(0.04f, 0.015f, 0.08f, 0.35f + progress * 0.6f);
                    }
                    if (_age >= WaitSeconds)
                    {
                        IsDashing = true;
                        Vector3 dir = TelegraphDirection.LengthSquared() > 0.001f
                            ? TelegraphDirection.Normalized()
                            : Vector3.Forward;
                        Velocity = dir * DashSpeed;
                        if (_material != null)
                            _material.AlbedoColor = new Color(0.04f, 0.015f, 0.08f, 0.95f);
                        if (NetId > 0 && GetTree()?.CurrentScene is Main main)
                            main.Network?.NotifyHostBossProjectileMotion(this);
                    }
                }
                else
                {
                    GlobalPosition += Velocity * dt;
                    if (_dashClock >= WaitSeconds + 1.1f)
                    {
                        QueueFree();
                        return;
                    }
                    if (!HasHitPlayer)
                        CheckTargetHit(targetCenter, Velocity.LengthSquared() > 0.005f ? Velocity.Normalized() : Vector3.Forward);
                }
                break;
            default: // IceSpike (vanilla 20-tick life: grow ticks 0..9, fade 10..19)
                if (_ghostPivot != null)
                    _ghostPivot.RotateZ(dt * 7.5f);
                float grow = Mathf.Clamp(_age / (10f / 60f), 0f, 1f);
                float fade = 1f - Mathf.Clamp((_age - 10f / 60f) / (10f / 60f), 0f, 1f);
                if (_material != null)
                    _material.AlbedoColor = new Color(_baseColor.R, _baseColor.G, _baseColor.B, _baseColor.A * fade * (0.25f + 0.75f * grow));
                if (!HasHitPlayer && _age >= 0.02f)
                    CheckTargetHit(targetCenter, Vector3.Up);
                break;
        }
    }

    private void TickProxyMotion(float dt)
    {
        switch (Kind)
        {
            case "IceChunk":
                Velocity += Vector3.Down * Gravity * dt;
                GlobalPosition += Velocity * dt;
                break;
            case "ShadowHand":
                if (_ghostPivot != null)
                    _ghostPivot.RotateZ(dt * 7.5f);
                if (Velocity.LengthSquared() > 0.01f)
                    GlobalPosition += Velocity * dt;
                break;
            default:
                float grow = Mathf.Clamp(_age / (10f / 60f), 0f, 1f);
                float fade = 1f - Mathf.Clamp((_age - 10f / 60f) / (10f / 60f), 0f, 1f);
                if (_material != null)
                    _material.AlbedoColor = new Color(_baseColor.R, _baseColor.G, _baseColor.B, _baseColor.A * fade * (0.25f + 0.75f * grow));
                break;
        }
    }

    private void CheckTargetHit(Vector3 targetCenter, Vector3 knockDir)
    {
        if (Damage <= 0) return;
        if (Kind == "IceSpike")
        {
            // Projectile 961 erupts upright from terrain; its 32x32 collision extends up
            // the ice column, so test horizontal overlap plus the vertical column extent.
            Vector2 flat = new(targetCenter.X - GlobalPosition.X, targetCenter.Z - GlobalPosition.Z);
            float verticalDelta = targetCenter.Y - GlobalPosition.Y;
            if (flat.Length() > Radius + 0.55f || verticalDelta < -0.35f || verticalDelta > 2.5f)
                return;
            HasHitPlayer = true;
            TargetPlayer!.TakeDamage(Damage, knockDir, 4.5f, DamageType.Cold, DeathSource);
            // Vanilla Projectile 961 applies Frozen (buff 47) for 20 ticks.
            TargetPlayer.ApplyBuff("Frozen", 20f / 60f);
            return; // spikes stay visible for their 20-tick lifetime
        }
        if (targetCenter.DistanceTo(GlobalPosition) > Radius + 0.95f) return;
        HasHitPlayer = true;
        TargetPlayer!.TakeDamage(Damage, knockDir, 4.5f, DamageType.Cold, DeathSource);
        QueueFree();
    }

    private PlayerDeathSource DeathSource => Kind switch
    {
        "IceChunk" => VanillaDeathMessages.ForProjectileKey("DeerclopsRangedProjectile"),
        "ShadowHand" => VanillaDeathMessages.ForProjectileKey("InsanityShadowHostile"),
        _ => VanillaDeathMessages.ForProjectileKey("DeerclopsIceSpike"),
    };
}
