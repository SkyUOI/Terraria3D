using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 972 (True Night's Edge slash), 983 (True Excalibur slash) and
/// 984 (Terra Blade slash), aiStyle 190 spinning sword arc:
/// - Full turn over useTime ticks (32 for 972, 18 for 983), +-45 degree cone,
///   radius 94*scale px with vanilla scale ramp 1..1.2 (972) / 1.2..2.2 (983),
///   multiplied by adjusted item scale (1.0 or 1.1 with a melee scale glove).
/// - Local immunity -1 (one hit per target per swing); penetrate 2 (972) / 6 (983),
///   stopping damage after that many targets while the visual finishes.
/// - Vanilla collision tests the current cone and, during the first half of the
///   swing, a trailing cone offset by -spin * pi/4 * Remap(tick, 30%..50%).
/// 3D mapping: rendered as camera-space vanilla crescent quads using frame 0 and
/// frame 3 of Projectile_972/983 with vanilla palettes (Projectile 982's duplicate
/// True Excalibur visual is folded into the same multi-layer draw); collision runs
/// in the owner's horizontal plane around the player's center.
/// </summary>
public partial class TrueSwordSlashProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 72;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4.5f;
    public int ArmorPenetration { get; set; }
    public bool IsTrueExcalibur { get; set; }
    public bool IsTerraBlade { get; set; }
    public bool IsClassicExcalibur { get; set; }
    public int MaxTargets { get; set; } = 6;
    public float DurationSeconds { get; set; } = 18f / 60f;
    public int SpinDirection { get; set; } = 1;
    public float SpinTurns { get; set; } = 1f;
    public float StartAngleOffsetRadians { get; set; } = Mathf.Pi;
    public float ForwardOffsetPx { get; set; }
    public float ForwardOffsetScaleBonus { get; set; }
    public float CurrentForwardOffset { get; private set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public float ItemScale { get; set; } = 1f;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public int ProjectileId => IsClassicExcalibur ? 982 : IsTerraBlade ? 984 : IsTrueExcalibur ? 983 : 972;
    public int RemainingTargets => Math.Max(0, MaxTargets - HitsRegistered);
    public float CurrentScale { get; private set; } = 1f;
    public float CurrentAngle { get; private set; }
    public float CurrentOpacity { get; private set; }
    public float Progress { get; private set; }
    public float ElapsedTicks => Progress * DurationSeconds * 60f;
    public int VisualLayerCount => _layers.Count;

    private const float PxWorld = 0.5f / 16f;
    private const float ConeHalfAngle = Mathf.Pi / 4f;
    private const float VanillaVisualScale = 1.1f;
    private float _elapsed;
    private float _startAngle;
    private bool _finished;
    private readonly HashSet<ulong> _hitIds = new();
    private readonly List<SlashVisualLayer> _layers = new();

    private sealed class SlashVisualLayer
    {
        public MeshInstance3D Quad = null!;
        public StandardMaterial3D Material = null!;
        public float ScaleFactor;
        public bool UseMainSweepAngle;
        public float AngleOffset;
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
        AddToGroup("true_sword_slash");
        Vector3 flat = new(AimDirection.X, 0f, AimDirection.Z);
        if (flat.LengthSquared() < 0.0001f) flat = Vector3.Forward;
        flat = flat.Normalized();
        _startAngle = Mathf.Atan2(flat.X, flat.Z) + SpinDirection * StartAngleOffsetRadians;
        CurrentAngle = _startAngle;
        BuildVisuals();
        UpdateVisuals(0f);
    }

    private void BuildVisuals()
    {
        string spriteName = IsClassicExcalibur ? "Projectile_982" : IsTerraBlade ? "Projectile_984" : IsTrueExcalibur ? "Projectile_983" : "Projectile_972";
        Texture2D? frame0 = TrueSwordSpriteCache.Frame(spriteName, 0);
        Texture2D? frame3 = TrueSwordSpriteCache.Frame(spriteName, 3);
        if (frame0 == null || frame3 == null) return;
        if (IsClassicExcalibur)
        {
            // Vanilla DrawProj_Excalibur (Main.cs 23609): gold outer, pale/yellow
            // inner copies, and three frame-3 white sparkle arcs.
            AddLayer(frame0, 1f, true, 0f, 10, 1f);
            AddLayer(frame0, 1f, false, 0.01f, 11, 0.15f);
            AddLayer(frame0, 1f, false, 0f, 12, 0.3f);
            AddLayer(frame0, 0.975f, false, 0f, 11, 0.5f);
            AddLayer(frame3, 1f, false, 0.01f, 4, 0.6f);
            AddLayer(frame3, 0.8f, false, -0.05f, 4, 0.5f);
            AddLayer(frame3, 0.6f, false, -0.1f, 4, 0.4f);
        }
        else if (IsTerraBlade)
        {
            // Vanilla DrawProj_TerraBlade2 (Main.cs 23837): blue swept crescent,
            // green/chlorophyte core copies and three frame-3 white sparkle arcs.
            AddLayer(frame0, 0.95f, true, 0f, 7, 1f);
            AddLayer(frame0, 1f, false, 0.01f, 1, 0.15f);
            AddLayer(frame0, 1f, false, 0f, 8, 0.3f);
            AddLayer(frame0, 0.975f, false, 0f, 9, 0.5f);
            AddLayer(frame3, 1f, false, 0.01f, 4, 0.6f);
            AddLayer(frame3, 0.8f, false, -0.05f, 4, 0.5f);
            AddLayer(frame3, 0.6f, false, -0.1f, 4, 0.4f);
        }
        else if (IsTrueExcalibur)
        {
            // Vanilla DrawProj_TrueExcalibur (Main.cs 23742): main swept crescent,
            // pink/gold core copies, then three frame-3 white sparkle arcs.
            AddLayer(frame0, 1f, true, 0f, 0, 1f);
            AddLayer(frame0, 1f, false, 0.01f, 1, 0.15f);
            AddLayer(frame0, 1f, false, 0f, 2, 0.3f);
            AddLayer(frame0, 0.975f, false, 0f, 3, 0.5f);
            AddLayer(frame3, 1f, false, 0.01f, 4, 0.6f);
            AddLayer(frame3, 0.8f, false, -0.05f, 4, 0.5f);
            AddLayer(frame3, 0.6f, false, -0.1f, 4, 0.4f);
        }
        else
        {
            // Vanilla DrawProj_NightsEdge (Main.cs 23552): dark purple crescent,
            // inner highlight and a frame-3 white rim.
            AddLayer(frame0, 0.975f, true, 0f, 5, 1f);
            AddLayer(frame0, 1f, false, 0.01f, 1, 0.15f);
            AddLayer(frame0, 0.8f, false, 0f, 2, 0.3f);
            AddLayer(frame0, 0.975f, false, 0f, 6, 0.7f);
            AddLayer(frame3, 1f, false, 0.01f, 4, 0.3f);
        }
    }

    private void AddLayer(Texture2D texture, float scaleFactor, bool mainSweepAngle,
        float angleOffset, int colorMode, float alphaFactor)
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
            Name = $"SlashArc{_layers.Count}",
            Mesh = new QuadMesh { Size = new Vector2(170f * PxWorld, 170f * PxWorld) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        _layers.Add(new SlashVisualLayer
        {
            Quad = quad,
            Material = mat,
            ScaleFactor = scaleFactor,
            UseMainSweepAngle = mainSweepAngle,
            AngleOffset = angleOffset,
            ColorMode = colorMode,
            AlphaFactor = alphaFactor,
        });
    }

    private float TerraBladeScaleFor(float num) =>
        IsClassicExcalibur || IsTerraBlade ? 1f + num * 0.6f :
        IsTrueExcalibur ? 1.2f + num * 1.0f : 1f + num * 0.2f;

    private Vector3 ResolveCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition;
        Vector3 center = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        if (CurrentForwardOffset > 0.001f && AimDirection.LengthSquared() > 0.0001f)
            center += AimDirection.Normalized() * CurrentForwardOffset;
        return center;
    }

    private void ApplyProgress(float num)
    {
        float durationTicks = Mathf.Max(1f, DurationSeconds * 60f);
        float num7 = ForwardOffsetPx > 0f || ForwardOffsetScaleBonus > 0f
            ? RemapClamped(num * durationTicks, 10f, durationTicks - 5f, 0f, 1f)
            : 0f;
        CurrentForwardOffset = ForwardOffsetPx * PxWorld * num7;
        CurrentAngle = _startAngle + SpinDirection * Mathf.Tau * SpinTurns * num;
        CurrentScale = (TerraBladeScaleFor(num) + ForwardOffsetScaleBonus * num7) *
            Mathf.Max(0.01f, ItemScale);
        CurrentOpacity = RemapClamped(num, 0f, 0.6f, 0f, 1f) *
            RemapClamped(num, 0.6f, 1f, 1f, 0f);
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
        Progress = Mathf.Clamp(_elapsed / Mathf.Max(0.001f, DurationSeconds), 0f, 1f);
        float num = Progress;
        ApplyProgress(num);
        UpdateVisuals(num);
        HitTargets(num);
        if (_elapsed >= DurationSeconds)
        {
            _finished = true;
            QueueFree();
        }
    }

    private Color ResolveLayerColor(int colorMode, float num, float opacity)
    {
        Color color;
        switch (colorMode)
        {
            case 0: // True Excalibur outer
                color = new Color(180f / 255f, 50f / 255f, 90f / 255f)
                    .Lerp(new Color(180f / 255f, 30f / 255f, 60f / 255f), num);
                break;
            case 1: // lighting-independent pale core
                color = IsTrueExcalibur
                    ? new Color(1f, 0.86f, 0.95f)
                    : new Color(0.6f, 0.5f, 0.9f);
                break;
            case 2: // outer aura
                color = IsTrueExcalibur
                    ? new Color(1f, 1f, 80f / 255f).Lerp(new Color(1f, 60f / 255f, 190f / 255f), num)
                    : new Color(80f / 255f, 30f / 255f, 160f / 255f);
                break;
            case 3: // True Excalibur inner gold -> magenta
                color = new Color(1f, 240f / 255f, 150f / 255f)
                    .Lerp(new Color(1f, 60f / 255f, 170f / 255f), num);
                break;
            case 4: // white frame-3 sparkle arcs
                color = Colors.White;
                break;
            case 5: // True Night's Edge dark purple outer
                color = new Color(40f / 255f, 20f / 255f, 60f / 255f);
                break;
            case 7: // Terra Blade blue outer
                color = new Color(45f / 255f, 124f / 255f, 205f / 255f);
                break;
            case 8: // Terra Blade green aura
                color = new Color(34f / 255f, 177f / 255f, 76f / 255f);
                break;
            case 9: // Terra Blade light green core
                color = new Color(181f / 255f, 230f / 255f, 29f / 255f);
                break;
            case 10: // Excalibur gold-brown outer
                color = new Color(180f / 255f, 160f / 255f, 60f / 255f);
                break;
            case 11: // Excalibur pale gold inner
                color = new Color(1f, 240f / 255f, 150f / 255f);
                break;
            case 12: // Excalibur yellow aura
                color = new Color(1f, 1f, 80f / 255f);
                break;
            default: // True Night's Edge inner blue-purple
                color = new Color(80f / 255f, 40f / 255f, 180f / 255f);
                break;
        }
        color.A = opacity;
        return color;
    }

    private void UpdateVisuals(float num)
    {
        Vector3 center = ResolveCenter();
        GlobalPosition = center;
        float mainAngle = CurrentAngle - SpinDirection * (Mathf.Pi / 4f) * (1f - num);
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            if (layer.Quad == null || !GodotObject.IsInstanceValid(layer.Quad)) continue;
            float angle = layer.UseMainSweepAngle
                ? mainAngle
                : CurrentAngle + SpinDirection * layer.AngleOffset;
            float quadScale = CurrentScale * VanillaVisualScale * layer.ScaleFactor;
            Color layerColor = ResolveLayerColor(layer.ColorMode, num, 1f);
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
            layer.Quad.GlobalTransform = new Transform3D(basis, center);
            layer.Quad.Visible = CurrentOpacity > 0.02f;
        }
    }

    private void HitTargets(float num)
    {
        if (HitsRegistered >= MaxTargets) return;
        Vector3 center = ResolveCenter();
        float radius = 94f * PxWorld * CurrentScale;
        float durationTicks = DurationSeconds * 60f;
        float elapsedTicks = num * durationTicks;
        float num15 = RemapClamped(elapsedTicks, durationTicks * 0.3f, durationTicks * 0.5f, 1f, 0f);
        float trailingAngle = CurrentAngle - SpinDirection * (Mathf.Pi / 4f) * num15;
        Vector3 dir = new(Mathf.Sin(CurrentAngle), 0f, Mathf.Cos(CurrentAngle));
        Vector3 trailDir = new(Mathf.Sin(trailingAngle), 0f, Mathf.Cos(trailingAngle));
        float minDot = Mathf.Cos(ConeHalfAngle);
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            if (_hitIds.Contains(hostile.GetInstanceId())) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - center;
            Vector3 flat = new(delta.X, 0f, delta.Z);
            float dist = flat.Length();
            if (dist > radius + 0.35f || Mathf.Abs(delta.Y) > 2.2f) continue;
            bool inCone = dist <= 0.8f;
            if (!inCone)
            {
                Vector3 flatDir = flat / dist;
                inCone = flatDir.Dot(dir) >= minDot ||
                    (num15 > 0f && flatDir.Dot(trailDir) >= minDot);
            }
            if (!inCone) continue;
            _hitIds.Add(hostile.GetInstanceId());
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = dist > 0.001f ? flat / dist : dir;
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            if (HitsRegistered >= MaxTargets) break;
        }
    }

    public void SetProgressForShowcase(float progress)
    {
        progress = Mathf.Clamp(progress, 0f, 1f);
        _elapsed = progress * DurationSeconds;
        Progress = progress;
        float num = progress;
        ApplyProgress(num);
        UpdateVisuals(num);
    }
}

/// <summary>
/// Builds cached 170x170 frame textures from the vanilla 170x680 four-row sheet.
/// Using a cropped ImageTexture keeps the exact region sampling in the 3D unshaded
/// StandardMaterial3D path.
/// </summary>
internal static class TrueSwordSpriteCache
{
    private static readonly Dictionary<(string Sprite, int Frame), Texture2D?> Cache = new();

    public static Texture2D? Frame(string spriteName, int frameIndex)
    {
        var key = (spriteName, frameIndex);
        if (Cache.TryGetValue(key, out Texture2D? cached))
            return cached;
        Texture2D? result = null;
        Texture2D? sheet = LocalAssets.Image(spriteName);
        if (sheet != null)
        {
            Image? img = sheet.GetImage();
            if (img != null && !img.IsEmpty())
            {
                if (img.IsCompressed()) img.Decompress();
                img.Convert(Image.Format.Rgba8);
                int width = img.GetWidth();
                int frameHeight = img.GetHeight() / 4;
                if (width > 0 && frameHeight > 0)
                {
                    int clamped = Mathf.Clamp(frameIndex, 0, 3);
                    Image crop = img.GetRegion(new Rect2I(0, clamped * frameHeight, width, frameHeight));
                    result = ImageTexture.CreateFromImage(crop);
                }
            }
        }
        Cache[key] = result;
        return result;
    }
}
