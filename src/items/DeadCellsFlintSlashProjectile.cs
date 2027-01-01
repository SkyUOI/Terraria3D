using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 1043 (Dead Cells Flint release slash, aiStyle 190):
/// - Defaults: width/height 16, aiStyle 190, friendly, melee, penetrate 2,
///   usesLocalNPCImmunity localNPCHitCooldown -1, tileCollide false, ignoreWater,
///   ownerHitCheck ownerHitCheckDistance 300, usesOwnerMeleeHitCD,
///   stopsDealingDamageAfterPenetrateHits.
/// - Spawned by AI_198 with ai0 = direction, ai1 = 6, ai2 = 1 and velocity
///   (direction, 0). AI_190: localAI0++ each update, num = localAI0 / ai1,
///   rotation = PI * ai0 * num + velocityAngle + ai0 * PI, scale = 1 + num * 0.2
///   (times ai2), full 360-degree cone collision radius 94 * scale with 45-degree
///   half-angle, trailing cone while localAI0 in [0.3*ai1, 0.5*ai1], 6 updates.
/// - Colliding (Projectile.cs 13463): cone center is rotation + PI*2/25*ai0; the
///   trailing cone subtracts PI/4*ai0*Lerp(localAI0, 0.3*ai1..0.5*ai1, 1..0).
/// - DrawProj_DeadCellsFlintSlash uses frame 0 with colors (227,177,140),
///   white/yellow glow copies and frame 3 sparkle overlay.
/// 3D mapping: collision cones live in the owner's horizontal plane; the slash
/// sprite renders as camera-space vanilla 170x170 frame quads matching the 2D
/// layered draw; ownerHitCheck 300 px is enforced as a distance check.
/// </summary>
public partial class DeadCellsFlintSlashProjectile : Node3D
{
    public const int VanillaProjectileId = 1043;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const int PenetrateTargets = 2;
    public const int DefaultDurationTicks = 6;
    public const float ConeHalfAngleRadians = Mathf.Pi / 4f;
    public const float ConeRadiusPx = 94f;
    public const float OwnerHitCheckDistancePx = 300f;
    public const float VisualScale = 1.1f;
    public const float ScaleBase = 1f;
    public const float ScalePerProgress = 0.2f;
    public const float TrailingConeOffset = Mathf.Pi / 4f;
    public const float ConeRotationOffset = Mathf.Tau / 25f;
    public const int FrameSizePx = 170;

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 124;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 5f;
    public int ArmorPenetration { get; set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public int DirectionSign { get; set; } = 1;
    public int DurationTicks { get; set; } = DefaultDurationTicks;
    public float ScaleMultiplier { get; set; } = 1f;
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int LocalAi0 => TicksProcessed;
    public float Progress => DurationTicks <= 0 ? 1f : Mathf.Clamp(TicksProcessed / (float)DurationTicks, 0f, 1f);
    public float CurrentAngle { get; private set; }
    public float CurrentScale { get; private set; }
    public float CurrentOpacity { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }
    public int VisualLayerCount => _layers.Count;

    private sealed class SlashLayer
    {
        public MeshInstance3D Quad = null!;
        public StandardMaterial3D Material = null!;
        public bool UseMainSweepAngle;
        public bool UseFrame3;
        public float AngleOffset;
        public float ScaleFactor;
        public Color BaseColor;
        public float AlphaFactor;
    }

    private readonly List<SlashLayer> _layers = new();
    private readonly HashSet<ulong> _hitIds = new();
    private double _tickAccumulator;
    private float _baseAngle;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("deadcells_flint_slash");
        AddToGroup("deadcells_flint_projectile");
        Vector3 flat = AimDirection;
        flat.Y = 0f;
        if (flat.LengthSquared() < 1e-5f) flat = Vector3.Forward;
        flat = flat.Normalized();
        _baseAngle = Mathf.Atan2(flat.X, flat.Z);
        if (DirectionSign < 0) { /* aim already includes direction sign in 3D */ }
        BuildVisual();
        ApplyProgress(0f);
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? frame0 = DeadCellsFlintSpriteCache.Frame("Projectile_1043", 0);
        Texture2D? frame3 = DeadCellsFlintSpriteCache.Frame("Projectile_1043", 3);
        if (frame0 == null) return;
        AddLayer(frame0, true, false, 0f, 0.975f,
            new Color(227f / 255f, 177f / 255f, 140f / 255f), 1f);
        AddLayer(frame0, false, false, 0f, 0.8f, Colors.White, 0.3f);
        AddLayer(frame0, false, false, 0f, 0.975f,
            new Color(1f, 230f / 255f, 120f / 255f), 0.7f);
        if (frame3 != null)
            AddLayer(frame3, false, true, 0.01f, 1f, Colors.White, 0.09f);
    }

    private void AddLayer(Texture2D texture, bool mainSweepAngle, bool frame3,
        float angleOffset, float scaleFactor, Color color, float alphaFactor)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(color.R, color.G, color.B, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.55f, 0.18f),
            EmissionEnergyMultiplier = 0.55f,
        };
        var quad = new MeshInstance3D
        {
            Name = $"DeadCellsFlintSlashLayer{_layers.Count}",
            Mesh = new QuadMesh
            {
                Size = new Vector2(FrameSizePx * PxWorld, FrameSizePx * PxWorld),
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        _layers.Add(new SlashLayer
        {
            Quad = quad,
            Material = material,
            UseMainSweepAngle = mainSweepAngle,
            UseFrame3 = frame3,
            AngleOffset = angleOffset,
            ScaleFactor = scaleFactor,
            BaseColor = color,
            AlphaFactor = alphaFactor,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 4) ticks = 4;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        TicksProcessed++;
        float num = DurationTicks > 0
            ? Mathf.Clamp(TicksProcessed / (float)DurationTicks, 0f, 1f)
            : 1f;
        ApplyProgress(num);
        HitTargets(num);
        UpdateVisual();
        if (num >= 1f)
            Finish();
    }

    private void ApplyProgress(float num)
    {
        CurrentAngle = _baseAngle + DirectionSign * Mathf.Pi * (1f + num);
        CurrentScale = (ScaleBase + num * ScalePerProgress) * Mathf.Max(0.01f, ScaleMultiplier);
        CurrentOpacity = Remap(num, 0f, 0.6f, 0f, 1f) * Remap(num, 0.6f, 1f, 1f, 0f);
    }

    private static float Remap(float value, float fromMin, float fromMax,
        float toMin, float toMax)
    {
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    private Vector3 OwnerCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition;
        return OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
    }

    private void HitTargets(float num)
    {
        if (HitsRegistered >= PenetrateTargets) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 center = OwnerCenter();
        float durationTicks = Mathf.Max(1f, DurationTicks);
        float tickValue = TicksProcessed;
        float num15 = Remap(tickValue, durationTicks * 0.3f, durationTicks * 0.5f, 1f, 0f);
        float coneCenter = CurrentAngle + DirectionSign * ConeRotationOffset;
        float trailingAngle = coneCenter - DirectionSign * TrailingConeOffset * num15;
        float radius = ConeRadiusPx * CurrentScale * PxWorld;
        float minDot = Mathf.Cos(ConeHalfAngleRadians);
        Vector3 dir = new(Mathf.Sin(coneCenter), 0f, Mathf.Cos(coneCenter));
        Vector3 trailDir = new(Mathf.Sin(trailingAngle), 0f, Mathf.Cos(trailingAngle));
        float ownerHitRange = OwnerHitCheckDistancePx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_hitIds.Contains(id)) continue;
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
            if (center.DistanceTo(targetCenter) > ownerHitRange + 0.55f) continue;
            _hitIds.Add(id);
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = dist > 0.001f ? flat / dist : dir;
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            if (HitsRegistered >= PenetrateTargets) break;
        }
    }

    private void UpdateVisual()
    {
        Vector3 center = OwnerCenter();
        GlobalPosition = center;
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            if (layer.Quad == null || !GodotObject.IsInstanceValid(layer.Quad)) continue;
            float angle = layer.UseMainSweepAngle
                ? CurrentAngle - DirectionSign * (Mathf.Pi / 4f) * (1f - Progress)
                : CurrentAngle + layer.AngleOffset;
            if (layer.UseFrame3)
                angle = CurrentAngle + DirectionSign * layer.AngleOffset;
            float quadScale = CurrentScale * VisualScale * layer.ScaleFactor;
            Color color = layer.BaseColor;
            color.A = CurrentOpacity * layer.AlphaFactor;
            layer.Material.AlbedoColor = color;
            Basis basis;
            Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                Vector3 right = cam.GlobalBasis.X.Normalized();
                Vector3 up = cam.GlobalBasis.Y.Normalized();
                Vector3 forward = -cam.GlobalBasis.Z.Normalized();
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                basis = new Basis(
                    (right * c + up * s) * quadScale,
                    (-right * s + up * c) * quadScale,
                    forward);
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

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        foreach (var layer in _layers)
            if (layer.Quad != null && GodotObject.IsInstanceValid(layer.Quad))
                layer.Quad.Visible = false;
        QueueFree();
    }
}

/// <summary>Crops vertical projectile sheets (Projectile_1043 / Projectile_1041) into cached frame textures.</summary>
internal static class DeadCellsFlintSpriteCache
{
    private static readonly Dictionary<(string Sprite, int Frame), Texture2D?> Cache = new();

    private static int FrameHeightFor(string spriteName) => spriteName switch
    {
        "Projectile_1043" => 170,
        "Projectile_1041" => 48,
        _ => 0,
    };

    public static Texture2D? Frame(string spriteName, int frameIndex)
    {
        var key = (spriteName, frameIndex);
        if (Cache.TryGetValue(key, out Texture2D? cached))
            return cached;
        Texture2D? result = null;
        Texture2D? sheet = LocalAssets.Image(spriteName);
        int frameHeight = FrameHeightFor(spriteName);
        if (sheet != null && frameHeight > 0)
        {
            Image? img = sheet.GetImage();
            if (img != null && !img.IsEmpty())
            {
                if (img.IsCompressed()) img.Decompress();
                img.Convert(Image.Format.Rgba8);
                int width = img.GetWidth();
                int frames = img.GetHeight() / frameHeight;
                if (width > 0 && frames > 0)
                {
                    int clamped = Mathf.Clamp(frameIndex, 0, frames - 1);
                    Image crop = img.GetRegion(new Rect2I(0, clamped * frameHeight, width, frameHeight));
                    result = ImageTexture.CreateFromImage(crop);
                }
            }
        }
        Cache[key] = result;
        return result;
    }
}
