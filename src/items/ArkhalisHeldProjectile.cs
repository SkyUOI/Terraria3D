using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 595 (Arkhalis) and 735 (Terragrim), aiStyle 75 held flurry:
/// - Spawned by useStyle 5 / channel melee items centered on the player; while the
///   item remains selected and use is held, velocity tracks the aim at
///   shootSpeed 15 px/tick and the 28-frame 68x64 sheet advances one frame per tick.
/// - Plays SoundID.Item1 every 12 ticks. Damage is weapon melee damage (Arkhalis
///   has +20 armor penetration, Terragrim +0), knockback 4 / 3, penetrate -1,
///   ownerHitCheck, 68x64 hitbox centered on player and 5-tick per-target immunity.
/// - Dies immediately when the item is released, deselected, or the player is CCed.
/// 3D mapping: camera-facing 28-frame quad centered on the player with the vanilla
/// translucent tint; hit area is the 68x64 px rectangle mapped to a 3D volume around
/// the player, checked every tick with 5-tick per-target cooldown.
/// </summary>
public partial class ArkhalisHeldProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "Arkhalis";
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4f;
    public int ArmorPenetration { get; set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public bool ChannelActive { get; private set; }
    public int ElapsedTicks => _tick;
    public int CurrentFrame => _frame;
    public int ProjectileId => SourceItemId == "Terragrim" ? 735 : 595;
    public int VisualFrameCount => FrameCount;
    public int FrameCountConst => FrameCount;
    public const int FrameCount = 28;
    public const int FrameWidthPx = 68;
    public const int FrameHeightPx = 64;
    public const float ShootSpeedPxPerTick = 15f;
    public const int PerTargetImmunityTicks = 5;

    private const float PxWorld = 0.5f / 16f;
    private int _tick;
    private int _frame;
    private int _soundDelay;
    private bool _finished;
    private readonly Dictionary<ulong, int> _cooldowns = new();
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private static readonly Dictionary<(string Sprite, int Frame), Texture2D?> FrameCache = new();

    public override void _Ready()
    {
        AddToGroup("arkhalis_held");
        BuildVisual();
        ChannelActive = ResolveChannelActive();
        UpdateVisuals();
    }

    private static Texture2D? GetFrameTexture(string spriteName, int frame)
    {
        var key = (spriteName, frame);
        if (FrameCache.TryGetValue(key, out Texture2D? cached)) return cached;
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
                int frameHeight = img.GetHeight() / FrameCount;
                if (width > 0 && frameHeight > 0)
                {
                    int idx = Mathf.Clamp(frame, 0, FrameCount - 1);
                    Image crop = img.GetRegion(new Rect2I(0, idx * frameHeight, width, frameHeight));
                    result = ImageTexture.CreateFromImage(crop);
                }
            }
        }
        FrameCache[key] = result;
        return result;
    }

    private void BuildVisual()
    {
        _material = new StandardMaterial3D
        {
            AlbedoTexture = GetFrameTexture(
                SourceItemId == "Terragrim" ? "Projectile_735" : "Projectile_595", 0),
            AlbedoColor = new Color(1f, 1f, 1f, 1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = SourceItemId == "Terragrim"
                ? new Color(0.45f, 0.95f, 0.7f)
                : new Color(0.5f, 0.72f, 1f),
            EmissionEnergyMultiplier = 2.5f,
        };
        _quad = new MeshInstance3D
        {
            Name = "ArkhalisFlurryQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(
                    FrameWidthPx * PxWorld,
                    FrameHeightPx * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "ArkhalisFlurryLight",
            LightColor = SourceItemId == "Terragrim"
                ? new Color(0.55f, 0.95f, 0.72f)
                : new Color(0.68f, 0.82f, 1f),
            LightEnergy = 1.2f,
            OmniRange = 4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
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

    private bool ResolveChannelActive()
    {
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            !OwnerPlayer.IsDead && OwnerPlayer.UseInputHeld &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId &&
            !OwnerPlayer.HasBuff("Stoned");
    }

    public void RefreshAim()
    {
        ChannelActive = ResolveChannelActive();
        UpdateVisuals();
    }

    private void StepTick()
    {
        if (_finished) return;
        ChannelActive = ResolveChannelActive();
        if (!ChannelActive)
        {
            Finish();
            return;
        }
        _tick++;
        _frame = (_frame + 1) % FrameCount;
        _soundDelay--;
        if (_soundDelay <= 0)
        {
            SoundManager.PlayLegacyNamedCue("Item_1", GlobalPosition);
            _soundDelay = 12;
        }
        DecrementCooldowns();
        TryHitHostiles();
    }

    private void DecrementCooldowns()
    {
        if (_cooldowns.Count == 0) return;
        var keys = new List<ulong>(_cooldowns.Keys);
        foreach (ulong key in keys)
        {
            int next = _cooldowns[key] - 1;
            if (next <= 0) _cooldowns.Remove(key);
            else _cooldowns[key] = next;
        }
    }

    private void TryHitHostiles()
    {
        if (OwnerPlayer == null) return;
        Vector3 center = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        // Vanilla hitbox: width 68px, height 64px centered on player; 3D maps the
        // horizontal extent to radius (half width + target half width) and vertical
        // extent to |dy| <= half height + target half height.
        float maxHorizontal = FrameWidthPx * 0.5f * PxWorld + 0.55f;
        float maxVertical = FrameHeightPx * 0.5f * PxWorld + 0.9f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_cooldowns.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - center;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            if (horizontal > maxHorizontal || Mathf.Abs(delta.Y) > maxVertical) continue;
            _cooldowns[id] = PerTargetImmunityTicks;
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = new(delta.X, 0f, delta.Z);
            if (kb.LengthSquared() < 0.0001f) kb = Vector3.Forward;
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }

    private void UpdateVisuals()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 center = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        GlobalPosition = center;
        Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        Basis basis = new(right, up, forward);
        _quad.GlobalTransform = new Transform3D(basis, center);
        if (_material != null)
        {
            _material.AlbedoTexture = GetFrameTexture(
                SourceItemId == "Terragrim" ? "Projectile_735" : "Projectile_595", _frame);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = center;
    }
}
