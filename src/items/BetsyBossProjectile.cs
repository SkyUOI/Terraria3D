using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Betsy (NPC 551, AI_110) hostile projectiles:
/// - Fireball: Projectile 686 (35 base damage), spawned in six-fireball volleys.
/// - FlameBreath: Projectile 687 (35 base damage, 78-tick lifetime), attached to Betsy's
///   mouth with a 400 px line; 15 billboarded Projectile_687 frames follow vanilla
///   DrawProjectiles case 687 (white -> red -> dark ramp, growing then receding band).
/// Derives from BossHazardProjectile so host projectile tracking/removal works.
/// </summary>
public partial class BetsyBossProjectile : BossHazardProjectile
{
    public string Kind { get; set; } = "Fireball";
    public Boss? OwnerBoss { get; set; }
    public Vector3 FixedOrigin { get; set; }
    public Vector3 FixedDirection { get; set; } = Vector3.Forward;
    public float AgeSeconds => _age;
    public float FlameLength { get; private set; }
    public bool DamageActive { get; private set; }
    /// <summary>Vanilla Projectile 686 Kill_Inner tracked DD2_BetsyFireballImpact.</summary>
    public bool ImpactCuePlayed { get; private set; }
    public Vector3 ImpactCuePosition { get; private set; }

    public float FlameStart { get; private set; }

    private const int FlameCount = 15;
    private const float FlamePixel = 0.03125f;

    private float _age;
    private StandardMaterial3D? _material;
    private readonly System.Collections.Generic.List<MeshInstance3D> _flameQuads = [];
    private readonly System.Collections.Generic.List<StandardMaterial3D> _flameMaterials = [];
    private readonly AtlasTexture?[] _flameFrameAtlases = new AtlasTexture?[7];
    private readonly float[] _flameJitter = new float[FlameCount];
    private Texture2D? _flameAtlas;
    private Vector3 _lastDirection = Vector3.Forward;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        if (Kind == "FlameBreath")
            BuildFlameBreath();
        else
            BuildFireball();
    }

    private void BuildFireball()
    {
        var raw = LocalAssets.RawImage("Projectile_686");
        if (raw == null)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.45f, Height = 0.9f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1f, 0.72f, 0.25f),
                    EmissionEnabled = true,
                    Emission = new Color(1f, 0.55f, 0.15f),
                    EmissionEnergyMultiplier = 2.4f,
                },
            });
        }
        else
        {
            var texture = ImageTexture.CreateFromImage(raw);
            _material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = new Color(1f, 0.95f, 0.75f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                EmissionEnabled = true,
                Emission = new Color(1f, 0.62f, 0.2f),
                EmissionEnergyMultiplier = 1.2f,
            };
            AddChild(new MeshInstance3D
            {
                Name = "BetsyFireballVisual",
                Mesh = new QuadMesh { Size = new Vector2(34f * 0.03125f, 90f * 0.03125f) },
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "BetsyFireballLight",
            LightColor = new Color(1f, 0.62f, 0.22f),
            LightEnergy = 1.8f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        });
    }

    private void BuildFlameBreath()
    {
        _flameAtlas = LocalAssets.Image("Projectile_687");
        // 7 vertical 98x98 flame frames (vanilla Projectile 687 draw script).
        for (int f = 0; f < 7; f++)
        {
            if (_flameAtlas != null)
                _flameFrameAtlases[f] = new AtlasTexture { Atlas = _flameAtlas, Region = new Rect2(0, f * 98, 98, 98) };
        }
        var rng = new RandomNumberGenerator { Seed = 1 };
        for (int i = 0; i < FlameCount; i++)
            _flameJitter[i] = rng.RandfRange(-0.125f, 0.125f);
        Vector3 dir = FixedDirection.LengthSquared() > 0.001f ? FixedDirection.Normalized() : Vector3.Forward;
        _lastDirection = dir;
        for (int i = 0; i < FlameCount; i++)
        {
            var mat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                AlbedoTexture = _flameFrameAtlases[0],
                AlbedoColor = new Color(1f, 1f, 1f, 0f),
            };
            var quad = new MeshInstance3D
            {
                Name = $"BetsyFlame_{i}",
                Mesh = new QuadMesh { Size = new Vector2(98f, 98f) * FlamePixel },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(quad);
            _flameQuads.Add(quad);
            _flameMaterials.Add(mat);
        }
        AddChild(new OmniLight3D
        {
            Name = "BetsyBreathLight",
            LightColor = new Color(1f, 0.55f, 0.2f),
            LightEnergy = 2.2f,
            OmniRange = 12f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            PlayImpactCueOnce();
            QueueFree();
            return;
        }

        if (Kind == "FlameBreath")
        {
            Vector3 origin = FixedOrigin;
            Vector3 dir = FixedDirection;
            if (OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss) && !OwnerBoss.IsDead)
            {
                origin = OwnerBoss.BetsyBreathOrigin;
                dir = OwnerBoss.BetsyFacingDirection;
            }
            if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
            dir = dir.Normalized();
            _lastDirection = dir;
            GlobalPosition = origin;
            // Vanilla Projectile 687: 400 px line, damage band starts as a growing sweep
            // (0..25 ticks) and recedes from the mouth outward after tick 38.
            float tick = _age * 60f;
            float maxLength = 400f * FlamePixel;
            float endFrac = Mathf.Clamp(tick / 25f, 0f, 1f);
            float startFrac = Mathf.Clamp((tick - 38f) / 40f, 0f, 1f);
            FlameLength = maxLength * endFrac;
            FlameStart = maxLength * startFrac;
            DamageActive = tick < 78f;
            UpdateFlameVisuals(origin, dir, tick, maxLength);
            if (DamageActive && TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
                CheckFlameHit(origin, dir, maxLength);
            return;
        }

        // Fireball moves straight; display-only client proxies move from replicated velocity.
        GlobalPosition += Velocity * dt;
        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.85f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.95f)
            {
                if (Damage > 0)
                    TargetPlayer.TakeDamage(Damage, Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward, 4f,
                        DamageType.Contact, DeathSource);
                PlayImpactCueOnce();
                QueueFree();
            }
        }
    }

    private void PlayImpactCueOnce()
    {
        if (ImpactCuePlayed || Kind == "FlameBreath") return;
        ImpactCuePlayed = true;
        ImpactCuePosition = GlobalPosition;
        SoundManager.PlayTrackedSoundIdStyle("DD2_BetsyFireballImpact", ImpactCuePosition);
    }

    public static Color BetsyFlameTint(float t)
    {
        // Normal-alpha translation of vanilla's white -> red -> dark -> transparent ramp.
        if (t < 0.1f)
            return new Color(1f, 1f, 1f, Mathf.Clamp(t / 0.1f, 0f, 1f));
        if (t < 0.35f)
            return Colors.White;
        if (t < 0.7f)
            return Colors.White.Lerp(new Color(0.72f, 0.14f, 0.12f, 1f), (t - 0.35f) / 0.35f);
        if (t < 0.9f)
            return new Color(0.72f, 0.14f, 0.12f, 1f).Lerp(new Color(0.22f, 0.06f, 0.05f, 0.72f), (t - 0.7f) / 0.2f);
        return new Color(0.22f, 0.06f, 0.05f, 0.72f * Mathf.Clamp(1f - (t - 0.9f) / 0.1f, 0f, 1f));
    }

    private void UpdateFlameVisuals(Vector3 origin, Vector3 dir, float tick, float maxLength)
    {
        if (_flameQuads.Count == 0) return;
        Vector3 sideAxis = Vector3.Up.Cross(dir);
        if (sideAxis.LengthSquared() < 0.0001f) sideAxis = Vector3.Right;
        sideAxis = sideAxis.Normalized();
        float num242 = tick / 40f;
        float fracHead = num242 - Mathf.Floor(num242);
        for (int i = 0; i < _flameQuads.Count; i++)
        {
            // Vanilla DrawProjectiles case 687: 15 sprites cycle from mouth to tip every 40 ticks.
            float num245 = num242 + i / (float)_flameQuads.Count;
            num245 -= Mathf.Floor(num245);
            bool visible = tick < 40f ? num245 <= fracHead : num245 >= fracHead;
            if (_age < 1f / 60f) visible = false;
            _flameQuads[i].Visible = visible;
            if (!visible) continue;
            Vector3 rayDir = dir.Rotated(sideAxis, _flameJitter[i]);
            Vector3 tip = origin + rayDir * maxLength;
            Vector3 pos = origin.Lerp(tip, num245 * num245 * (3f - 2f * num245));
            float scale = 0.9f + num245 * 0.8f;
            scale *= scale;
            scale *= 0.8f;
            _flameQuads[i].GlobalPosition = pos;
            _flameQuads[i].Scale = new Vector3(scale, scale, scale);
            var mat = _flameMaterials[i];
            mat.AlbedoColor = BetsyFlameTint(num245);
            int frameIndex = Mathf.Clamp((int)(num245 * 7f), 0, 6);
            if (_flameFrameAtlases[frameIndex] != null)
                mat.AlbedoTexture = _flameFrameAtlases[frameIndex];
        }
    }

    private void CheckFlameHit(Vector3 origin, Vector3 dir, float maxLength)
    {
        Vector3 targetCenter = TargetPlayer!.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - origin;
        float along = to.Dot(dir);
        // Vanilla CheckAABBvLineCollision band: FlameStart..FlameLength, 40 px wide.
        if (along < FlameStart - 0.3f || along > FlameLength + 0.3f) return;
        if (FlameLength - FlameStart < 0.05f) return;
        Vector3 perpendicular = to - dir * along;
        perpendicular.Y *= 0.5f; // wider vertical tolerance for the 3D adaptation
        if (perpendicular.Length() > 1.0f) return;
        TargetPlayer.TakeDamage(Damage, dir, 4f, DamageType.Contact, DeathSource);
    }

    private PlayerDeathSource DeathSource => Kind == "FlameBreath"
        ? VanillaDeathMessages.ForProjectileKey("DD2BetsyFlameBreath")
        : VanillaDeathMessages.ForProjectileKey("DD2BetsyFireball");
}
