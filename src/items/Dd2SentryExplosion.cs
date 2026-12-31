using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Short-lived Old One's Army sentry explosion: vanilla Projectile 694/695/696
/// (4/4/5 frame vertical sheets played at 20 fps) or an expanding light flash for
/// Flameburst shots. Deals one area-damage pass on spawn.
/// </summary>
public partial class Dd2SentryExplosion : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public int Damage { get; set; } = 24;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public float Radius { get; set; } = 2.25f;
    public bool VisualOnly { get; set; }
    public string SpriteName { get; set; } = "";
    public int Frames { get; set; } = 4;
    public float PixelWorldSize { get; set; } = 0.03125f;
    public Color FlashColor { get; set; } = new(1f, 0.55f, 0.18f);
    public bool ApplyOiled { get; set; }
    public int HitCount { get; private set; }
    public int OiledApplications { get; private set; }

    private readonly List<Texture2D> _textures = [];
    private StandardMaterial3D? _material;
    private MeshInstance3D? _mesh;
    private MeshInstance3D? _flashMesh;
    private OmniLight3D? _light;
    private float _age;
    private float _duration = 0.2f;
    private bool _damageApplied;

    public override void _Ready()
    {
        AddToGroup("dd2_sentry_explosion");
        if (!string.IsNullOrEmpty(SpriteName) && BuildSpriteFrames())
            _duration = Frames / 20f;
        else
            BuildFlashVisual();

        _light = new OmniLight3D
        {
            Name = "ExplosionLight",
            Position = new Vector3(0f, 0.8f, 0f),
            LightColor = FlashColor,
            LightEnergy = 3.2f,
            OmniRange = Radius * 2.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private bool BuildSpriteFrames()
    {
        var raw = LocalAssets.RawImage(SpriteName);
        if (raw == null) return false;
        int frameH = raw.GetHeight() / Mathf.Max(1, Frames);
        int frameW = raw.GetWidth();
        if (frameH <= 0 || frameW <= 0) return false;
        for (int i = 0; i < Frames; i++)
        {
            var img = raw.GetRegion(new Rect2I(0, i * frameH, frameW, frameH));
            _textures.Add(ImageTexture.CreateFromImage(img));
        }
        _material = new StandardMaterial3D
        {
            AlbedoTexture = _textures[0],
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = FlashColor,
            EmissionEnergyMultiplier = 0.55f,
        };
        float width = frameW * PixelWorldSize;
        float height = frameH * PixelWorldSize;
        _mesh = new MeshInstance3D
        {
            Name = "ExplosionSprite",
            Mesh = new QuadMesh { Size = new Vector2(width, height) },
            Position = new Vector3(0f, height * 0.5f, 0f),
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
        return true;
    }

    private void BuildFlashVisual()
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(FlashColor.R, FlashColor.G, FlashColor.B, 0.7f),
            EmissionEnabled = true,
            Emission = FlashColor,
            EmissionEnergyMultiplier = 2.4f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _flashMesh = new MeshInstance3D
        {
            Name = "ExplosionFlash",
            Mesh = new SphereMesh { Radius = Radius * 0.35f, Height = Radius * 0.7f },
            Position = new Vector3(0f, 0.8f, 0f),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_flashMesh);
        _duration = 0.22f;
    }

    private void ApplyAreaDamage()
    {
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = center - (GlobalPosition + Vector3.Up * 0.9f);
            delta.Y *= 0.8f;
            if (delta.LengthSquared() > Radius * Radius) continue;
            Vector3 kb = new(delta.X, 0f, delta.Z);
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(Damage, kb, 3f, DamageType.Summon,
                DamageCalculator.RollHitCrit(false, CritChance), ApplyDamageVariance, ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
            {
                HitCount++;
                if (ApplyOiled && OwnerPlayer?.HasHuntressT2Set == true)
                {
                    // Vanilla Huntress T2 applies Oiled (buff 204) for 8-18 * 30 ticks (4-9 s).
                    float duration = GD.RandRange(8, 17) * 0.5f;
                    entity.SetMeta("dd2_oiled", true);
                    entity.SetMeta("dd2_oiled_duration", duration);
                    OiledApplications++;
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!_damageApplied)
        {
            _damageApplied = true;
            if (!VisualOnly)
                ApplyAreaDamage();
        }
        _age += (float)delta;
        float progress = Mathf.Clamp(_age / Mathf.Max(0.01f, _duration), 0f, 1f);
        if (_textures.Count > 0 && _material != null)
        {
            int frame = Mathf.Clamp((int)(progress * _textures.Count), 0, _textures.Count - 1);
            _material.AlbedoTexture = _textures[frame];
            _material.AlbedoColor = new Color(1f, 1f, 1f, 1f - progress * 0.25f);
        }
        if (_flashMesh != null)
        {
            float scale = Mathf.Lerp(0.5f, 2.1f, progress);
            _flashMesh.Scale = Vector3.One * scale;
            if (_flashMesh.MaterialOverride is StandardMaterial3D mat)
                mat.AlbedoColor = new Color(FlashColor.R, FlashColor.G, FlashColor.B, 0.7f * (1f - progress));
        }
        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(3.2f, 0f, progress);
        if (_age >= _duration)
            QueueFree();
    }
}
