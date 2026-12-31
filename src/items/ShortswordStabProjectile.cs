using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 shortsword stab Projectile 938-945 (Projectile.DefaultToShortsword,
/// aiStyle 161 / AI_161_RapierStabs):
/// - Spawned by useStyle 13 / noMelee shortsword items with shootSpeed 2.1 px/update,
///   width/height 18, penetrate -1, tileCollide false, ownerHitCheck, melee, extraUpdates 1,
///   timeLeft 360.
/// - Each update: ai[0] += 1; opacity = lerp(0..7, ai[0]) * lerp(16..12, ai[0]);
///   center = MountedCenter + velocity * (ai[0] - 1); dies when ai[0] >= 16.
///   extraUpdates 1 means two updates per 60 Hz tick, so the stab lasts 8 ticks.
/// - Hit test is vanilla Colliding's line from center to center + velocity * 6 with
///   width 10 * scale px.
/// 3D mapping: center advances from the owner's chest along the 3D aim direction with
/// velocity = shootSpeed / player meleeSpeed, and the hit line maps to a 3D capsule
/// segment tested against hostile entity centers. The vanilla 32x32 diagonal sprite is
/// shown as a camera-projected billboard aligned to the aim direction (no 2D spriteDirection
/// mirroring / tile cutting / ownerHitCheck terrain occlusion).
/// </summary>
public partial class ShortswordStabProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = string.Empty;
    public int ProjectileId { get; set; } = 938;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4f;
    public int ArmorPenetration { get; set; }
    public float ItemScale { get; set; } = 1f;
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    /// <summary>Item.shootSpeed divided by player meleeSpeed, in pixels per update.</summary>
    public float VelocityPxPerUpdate { get; set; } = 2.1f;

    // C# consts are not visible to GDScript tests; expose them as properties.
    public int WidthPx => 18;
    public int HeightPx => 18;
    public int DeathUpdate => 16;
    public int ExtraUpdates => 1;
    public int DurationTicks => DeathUpdate / (ExtraUpdates + 1);
    public const float DefaultShootSpeedPxPerUpdate = 2.1f;
    public float HitLineUpdates => 6f;
    public float HitLineWidthPx => 10f;

    public int ElapsedUpdates { get; private set; }
    public int ElapsedTicks => ElapsedUpdates / (ExtraUpdates + 1);
    public float CurrentOpacity { get; private set; }
    public Vector3 CurrentCenter { get; private set; }
    public Vector3 CurrentLineEnd => CurrentCenter + ResolveAim() *
        (VelocityPxPerUpdate * PxWorld * HitLineUpdates);
    public bool Finished => _finished;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public float VelocityWorldPerUpdate => VelocityPxPerUpdate * PxWorld;

    private const float PxWorld = 0.5f / 16f;
    private const float SpriteWorldSize = 32f * PxWorld;
    private const float TargetHitRadiusWorld = 0.45f;
    private bool _finished;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private readonly HashSet<ulong> _hitIds = new();
    private static readonly Dictionary<int, Texture2D?> TextureCache = new();

    public override void _Ready()
    {
        AddToGroup("shortsword_stab");
        AimDirection = AimDirection.LengthSquared() > 0.0001f
            ? AimDirection.Normalized()
            : Vector3.Forward;
        if (VelocityPxPerUpdate <= 0f) VelocityPxPerUpdate = DefaultShootSpeedPxPerUpdate;
        CurrentCenter = ResolveOwnerCenter();
        GlobalPosition = CurrentCenter;
        BuildVisual();
        UpdateVisuals();
    }

    private static Texture2D? GetSprite(int projectileId)
    {
        if (TextureCache.TryGetValue(projectileId, out Texture2D? cached)) return cached;
        Texture2D? result = LocalAssets.Image($"Projectile_{projectileId}");
        if (result != null)
        {
            Image? img = result.GetImage();
            if (img != null && !img.IsEmpty())
            {
                if (img.IsCompressed()) img.Decompress();
                img.Convert(Image.Format.Rgba8);
                result = ImageTexture.CreateFromImage(img);
            }
        }
        TextureCache[projectileId] = result;
        return result;
    }

    private void BuildVisual()
    {
        Texture2D? texture = GetSprite(ProjectileId);
        _material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.85f, 0.85f, 0.85f),
            EmissionEnergyMultiplier = 1.4f,
        };
        _quad = new MeshInstance3D
        {
            Name = "ShortswordStabQuad",
            Mesh = new QuadMesh { Size = new Vector2(SpriteWorldSize, SpriteWorldSize) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "ShortswordStabLight",
            LightColor = new Color(0.9f, 0.82f, 0.68f),
            LightEnergy = 0.8f,
            OmniRange = 2.6f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private Vector3 ResolveAim()
    {
        Vector3 aim = AimDirection;
        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
        return aim.Normalized();
    }

    private Vector3 ResolveOwnerCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return CurrentCenter != Vector3.Zero ? CurrentCenter : GlobalPosition;
        return OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
    }

    private Vector3 CenterForAiUpdate(float ai0)
    {
        // Vanilla AI_161: Center = player.MountedCenter + velocity * (ai[0] - 1).
        // ai[0] is 1-based (incremented before the center calculation).
        return ResolveOwnerCenter() + ResolveAim() * (VelocityWorldPerUpdate * (ai0 - 1f));
    }

    public float OpacityForAiUpdate(float ai0)
    {
        float fadeIn = Mathf.Clamp(ai0 / 7f, 0f, 1f);
        float fadeOut = Mathf.Clamp((DeathUpdate - ai0) / (DeathUpdate - 12f), 0f, 1f);
        return fadeIn * fadeOut;
    }

    public Vector3 GetCenterForAiUpdateForTest(int ai0) => CenterForAiUpdate(ai0);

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
            for (int update = 0; update < ExtraUpdates + 1; update++)
            {
                if (_finished) break;
                StepUpdate();
            }
        }
        UpdateVisuals();
    }

    private void StepUpdate()
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        ElapsedUpdates++;
        float ai0 = ElapsedUpdates;
        CurrentOpacity = OpacityForAiUpdate(ai0);
        CurrentCenter = CenterForAiUpdate(ai0);
        GlobalPosition = CurrentCenter;
        if (ai0 >= DeathUpdate)
        {
            Finish();
            return;
        }
        TryHitHostiles();
    }

    private void TryHitHostiles()
    {
        if (OwnerPlayer == null) return;
        Vector3 aim = ResolveAim();
        Vector3 lineStart = CurrentCenter;
        Vector3 lineEnd = CurrentLineEnd;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float lineRadius = HitLineWidthPx * 0.5f * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (!_hitIds.Add(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 0.000001f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > lineRadius + TargetHitRadiusWorld)
            {
                _hitIds.Remove(id);
                continue;
            }
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = new(targetCenter.X - lineStart.X, 0f, targetCenter.Z - lineStart.Z);
            if (kb.LengthSquared() < 0.0001f)
            {
                kb = new Vector3(aim.X, 0f, aim.Z);
                if (kb.LengthSquared() < 0.0001f) kb = Vector3.Forward;
            }
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: true, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void UpdateVisuals()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        _quad.GlobalPosition = CurrentCenter;
        if (_material != null)
            _material.AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity);
        Camera3D? cam = GetViewport()?.GetCamera3D();
        Vector3 zAxis = cam != null ? cam.GlobalPosition - CurrentCenter : Vector3.Back;
        if (zAxis.LengthSquared() < 0.0001f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 aim = ResolveAim();
        Vector3 tip = aim - zAxis * aim.Dot(zAxis);
        if (tip.LengthSquared() < 0.04f)
        {
            // 3D aim aligned with first-person view: keep the classic diagonal stab
            // silhouette readable in the camera plane (same convention as SpearProjectile).
            Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
            Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
            tip = (camRight * 0.82f + camUp * 0.57f).Normalized();
        }
        else
        {
            tip = tip.Normalized();
        }
        // The vanilla 32x32 sprite's blade points diagonally up-right; map that diagonal
        // onto the projected aim tip so the blade reads as pointing along the thrust.
        Vector3 v = zAxis.Cross(tip);
        Vector3 xAxis = (tip + v) / Mathf.Sqrt(2f);
        Vector3 yAxis = (tip - v) / Mathf.Sqrt(2f);
        _quad.GlobalTransform = new Transform3D(new Basis(xAxis, yAxis, zAxis), CurrentCenter);
        _quad.Visible = CurrentOpacity > 0.01f;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = CurrentCenter;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
