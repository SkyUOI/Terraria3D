using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Orichalcum armor set bonus petal, Projectile 221
/// (Projectile.cs 2661-2672, 23755-23762 AI_041, 14460-14905 Update):
/// - SetDefaults: width/height 20, aiStyle 41, friendly, tileCollide false,
///   ignoreWater true, timeLeft 120 updates, penetrate -1, scale
///   1 + rand(0..29)*0.01, extraUpdates 2 (3 updates per 60 Hz tick); spawned
///   with damage 36 and knockback 0.
/// - AI_041: on first update localAI[0] becomes 1 and frame = rand(0..2);
///   every update rotation += velocity.X * 0.01.
/// - Movement: velocity is applied each update; timeout after 120 updates.
/// - Damage: penetrating (-1), each victim gets vanilla 10-tick NPC immunity.
/// - Draw: Projectile_221 is a vertical 3-frame 20x20 sheet; Vanilla draw
///   color multiplies R by 0.25, G by 1, B by 0.5.
/// 3D mapping: fixed-Y billboard is replaced by a camera-facing quad whose
/// screen-plane roll follows the vanilla rotation; frame is chosen once and
/// stays fixed (AI_041 never cycles it); per-victim 10-tick immunity is tracked
/// in ticks and decremented once per 60 Hz tick.
/// </summary>
public partial class OrichalcumPetalProjectile : Node3D
{
    public const int VanillaProjectileId = 221;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 20;
    public const int HeightPx = 20;
    public const int FrameCount = 3;
    public const int FrameWidthPx = 20;
    public const int FrameHeightPx = 20;
    public const int ExtraUpdates = 2;
    public const int MaxUpdatesPerTick = ExtraUpdates + 1;
    public const int VanillaTimeLeftUpdates = 120;
    public const float SpeedPxPerUpdate = 24f;
    public const int StaticImmunityTicks = 10;
    public const float HitRadiusWorldBase = 10f * PxWorld;
    public const float TargetRadiusBonus = 0.45f;
    public const string GroupName = "hardmode_armor_petal";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 36;
    public float Knockback { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TimeLeftUpdatesRemaining { get; private set; } = VanillaTimeLeftUpdates;
    public int Frame { get; private set; }
    public float SpinRotation { get; private set; }
    public float VisualScale { get; private set; } = 1f;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public float HitRadius => HitRadiusWorldBase + TargetRadiusBonus;
    public bool Finished { get; private set; }

    private double _tickAccumulator;
    private bool _initialized;
    private readonly Dictionary<ulong, int> _immunityTicks = new();
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private Texture2D?[] _frameTextures = [];

    public override void _Ready()
    {
        base._Ready();
        AddToGroup(GroupName);
        VisualScale = 1f + (float)GD.RandRange(0, 29) * 0.01f;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_221", FrameCount, 1, FrameCount);
        _frameTextures = new Texture2D?[frames.Length];
        for (int i = 0; i < frames.Length; i++)
            _frameTextures[i] = frames[i].Albedo;

        _material = new StandardMaterial3D
        {
            AlbedoTexture = frames.Length > 0 ? frames[0].Albedo : null,
            // Vanilla ProjLight for 221 multiplies RGB by (0.25, 1, 0.5); the HD2D
            // billboard keeps the authentic sprite palette and adds a pink glow.
            AlbedoColor = new Color(1f, 0.9f, 1f, 1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.35f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.45f, 0.95f),
            EmissionEnergyMultiplier = 1.15f,
        };
        _quad = new MeshInstance3D
        {
            Name = "OrichalcumPetalQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(FrameWidthPx * PxWorld, FrameHeightPx * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);

        _light = new OmniLight3D
        {
            Name = "OrichalcumPetalLight",
            LightColor = new Color(1f, 0.55f, 0.95f),
            LightEnergy = 1.1f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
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
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        for (int update = 0; update < MaxUpdatesPerTick && !Finished; update++)
            StepUpdate();
        if (!Finished)
            TickImmunities();
        if (!Finished)
            UpdateVisual();
    }

    private void StepUpdate()
    {
        if (TimeLeftUpdatesRemaining <= 0)
        {
            Finish();
            return;
        }
        if (!_initialized)
        {
            _initialized = true;
            Frame = GD.RandRange(0, FrameCount - 1);
            ApplyFrame();
        }
        UpdatesProcessed++;
        // AI_041: rotation += velocity.X * 0.01f each update.
        SpinRotation += VelocityPxPerUpdate.X * 0.01f;
        GlobalPosition += VelocityPxPerUpdate * PxWorld;
        CheckHits();
        TimeLeftUpdatesRemaining--;
        if (TimeLeftUpdatesRemaining <= 0)
            Finish();
    }

    private void TickImmunities()
    {
        if (_immunityTicks.Count == 0) return;
        ulong[] keys = new ulong[_immunityTicks.Count];
        _immunityTicks.Keys.CopyTo(keys, 0);
        foreach (ulong key in keys)
        {
            int remaining = _immunityTicks[key] - 1;
            if (remaining <= 0) _immunityTicks.Remove(key);
            else _immunityTicks[key] = remaining;
        }
    }

    private void CheckHits()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || !GodotObject.IsInstanceValid(hostile) ||
                hostile.IsDead || hostile.IsQueuedForDeletion() || hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (_immunityTicks.ContainsKey(id)) continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > HitRadius) continue;
            Vector3 dir = center - GlobalPosition;
            if (dir.LengthSquared() < 1e-6f)
                dir = VelocityPxPerUpdate.LengthSquared() > 1e-6f
                    ? VelocityPxPerUpdate
                    : Vector3.Forward;
            dir = dir.Normalized();
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: false, armorPenetration: 0, triggerOnHit: false);
            _immunityTicks[id] = StaticImmunityTicks;
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void ApplyFrame()
    {
        if (_material == null) return;
        if (Frame >= 0 && Frame < _frameTextures.Length &&
            _frameTextures[Frame] != null)
            _material.AlbedoTexture = _frameTextures[Frame];
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D()
            : GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        Basis cameraBasis = new(right, up, -forward);
        Basis rotated = cameraBasis.Rotated(cameraBasis.Z.Normalized(), -SpinRotation)
            .Scaled(Vector3.One * VisualScale);
        _quad.GlobalTransform = new Transform3D(rotated, GlobalPosition);
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = GlobalPosition;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
