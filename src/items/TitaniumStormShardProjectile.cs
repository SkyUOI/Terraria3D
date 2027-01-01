using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Titanium armor set bonus shard, Projectile 908
/// (Projectile.cs 7716-7726 defaults, 39017-39050 AI_175_TitaniumStormShards):
/// - SetDefaults: width/height 14, aiStyle 175, friendly, penetrate 1 (hits one
///   enemy then dies), timeLeft 3600 ticks, tileCollide false, ignoreWater true,
///   drawLayer 3; spawned at player.Center with damage 50 and knockback 15.
/// - AI_175: dies when owner is inactive/dead or !hasTitaniumStormBuff (buff 306).
///   On its first tick frameCounter == 0 -> frameCounter=1, frame=rand(0..11),
///   rotation=rand(0..2pi). Every tick rotation += PI/200.
///   Group index/total are computed among active owned 908 shards. With
///   f = (index/total + player.miscCounterNormalized * 6f) * 2pi and
///   num = 24 + total*6 px, the desired center is
///   player.Center + (cos f, sin f*0.05) * num; center follows player movement
///   delta then Lerp(center, desired, 0.3). localAI[0] = sin(f) and drawLayer is
///   3 when <= 0 else 4.
/// Projectile_908 is a 12-frame horizontal 24x28 sheet (Main.projFrames[908]=12).
/// 3D mapping: the flat 2D ellipse is mapped to a horizontal XZ orbit ring of
/// radius num px around the player center, with the 0.05 vertical compression
/// kept as a small world-Y bob (sin f * num * 0.05). The camera-facing quad is
/// rolled in the screen plane by the vanilla projectile rotation; frame is one
/// of the 12 authentic shard sprites chosen once. Hit radius is the 14x14 body
/// half-extent (7px) plus the 0.45 target body radius. Shards do not trigger
/// Player.OnHit type effects (vanilla TryDoingOnHitEffects excludes 908).
/// </summary>
public partial class TitaniumStormShardProjectile : Node3D
{
    public const int VanillaProjectileId = 908;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 14;
    public const int HeightPx = 14;
    public const int FrameCount = 12;
    public const int FrameWidthPx = 24;
    public const int FrameHeightPx = 28;
    public const int VanillaTimeLeftTicks = 3600;
    public const int UpdateEveryNpcTicks = 1;
    public const float OrbitBaseRadiusPx = 24f;
    public const float OrbitRadiusPerShardPx = 6f;
    public const float OrbitLerp = 0.3f;
    public const float OrbitVerticalCompression = 0.05f;
    public const float RotationPerTick = Mathf.Pi / 200f;
    public const int PenetrateHits = 1;
    public const float HitRadiusWorldBase = 7f * PxWorld;
    public const float TargetRadiusBonus = 0.45f;
    public const string GroupName = "hardmode_armor_titanium_shard";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 50;
    public float Knockback { get; set; } = 15f;
    public int CreationSerial { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int Frame { get; private set; } = -1;
    public float SpinRotation { get; private set; }
    public int GroupIndex { get; private set; }
    public int GroupTotal { get; private set; } = 1;
    public float RadiusPx { get; private set; } = OrbitBaseRadiusPx + OrbitRadiusPerShardPx;
    public float OrbitAngle { get; private set; }
    public int DrawLayer { get; private set; } = 3;
    public int PenetrateRemaining { get; private set; } = PenetrateHits;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public float HitRadius => HitRadiusWorldBase + TargetRadiusBonus;
    public bool Finished { get; private set; }

    private double _tickAccumulator;
    private bool _initialized;
    private Vector3 _lastPlayerCenter;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private Texture2D?[] _frameTextures = [];

    public override void _Ready()
    {
        base._Ready();
        AddToGroup(GroupName);
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            _lastPlayerCenter = OwnerPlayerCenter();
        BuildVisual();
        UpdateVisual();
    }

    private Vector3 OwnerPlayerCenter() =>
        OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition + Vector3.Up * 0.7f
            : GlobalPosition;

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_908", FrameCount, FrameCount, 1);
        _frameTextures = new Texture2D?[frames.Length];
        for (int i = 0; i < frames.Length; i++)
            _frameTextures[i] = frames[i].Albedo;
        _material = new StandardMaterial3D
        {
            AlbedoTexture = frames.Length > 0 ? frames[0].Albedo : null,
            AlbedoColor = new Color(0.95f, 0.97f, 1f, 1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.35f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.62f, 0.7f, 0.95f),
            EmissionEnergyMultiplier = 0.9f,
        };
        _quad = new MeshInstance3D
        {
            Name = "TitaniumStormShardQuad",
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
            Name = "TitaniumStormShardLight",
            LightColor = new Color(0.68f, 0.76f, 1f),
            LightEnergy = 0.8f,
            OmniRange = 2.6f,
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
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            OwnerPlayer.IsDead || !OwnerPlayer.HasBuff(Player.TitaniumStormBuffId))
        {
            Finish();
            return;
        }
        TicksProcessed++;
        Vector3 center = OwnerPlayerCenter();
        if (!_initialized)
        {
            _initialized = true;
            _lastPlayerCenter = center;
            Frame = GD.RandRange(0, FrameCount - 1);
            SpinRotation = GD.Randf() * Mathf.Tau;
            ApplyFrame();
        }
        SpinRotation += RotationPerTick;

        // AI_175: first follow owner position delta, then Lerp 0.3 to orbit point.
        Vector3 delta = center - _lastPlayerCenter;
        _lastPlayerCenter = center;
        GlobalPosition += delta;

        ComputeGroupIndexAndTotal(out int index, out int total);
        GroupIndex = index;
        GroupTotal = total;
        float f = ((float)index / total + OwnerPlayer.VanillaMiscCounterNormalized * 6f) * Mathf.Tau;
        float radiusPx = OrbitBaseRadiusPx + total * OrbitRadiusPerShardPx;
        RadiusPx = radiusPx;
        OrbitAngle = f;
        float verticalPx = Mathf.Sin(f) * radiusPx * OrbitVerticalCompression;
        Vector3 orbitPoint = center + new Vector3(
            Mathf.Cos(f) * radiusPx,
            verticalPx,
            Mathf.Sin(f) * radiusPx) * PxWorld;
        GlobalPosition = GlobalPosition.Lerp(orbitPoint, OrbitLerp);
        DrawLayer = Mathf.Sin(f) <= 0f ? 3 : 4;

        CheckHits();
        if (!Finished)
        {
            UpdateVisual();
            if (TicksProcessed >= VanillaTimeLeftTicks)
                Finish();
        }
    }

    private void ComputeGroupIndexAndTotal(out int index, out int total)
    {
        index = 0;
        total = 0;
        var shards = new List<TitaniumStormShardProjectile>();
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup(GroupName))
            {
                if (node is not TitaniumStormShardProjectile shard ||
                    shard.OwnerPlayer != OwnerPlayer || shard.Finished ||
                    shard.IsQueuedForDeletion())
                    continue;
                shards.Add(shard);
            }
        }
        shards.Sort((a, b) => a.CreationSerial.CompareTo(b.CreationSerial));
        total = shards.Count;
        for (int i = 0; i < shards.Count; i++)
        {
            if (ReferenceEquals(shards[i], this))
            {
                index = i;
                break;
            }
        }
        if (total == 0)
        {
            total = 1;
            index = 0;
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
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > HitRadius) continue;
            Vector3 dir = center - GlobalPosition;
            if (dir.LengthSquared() < 1e-6f) dir = Vector3.Forward;
            dir = dir.Normalized();
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: false, armorPenetration: 0, triggerOnHit: false);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            PenetrateRemaining--;
            if (PenetrateRemaining <= 0)
            {
                Finish();
                return;
            }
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
        Basis rotated = cameraBasis.Rotated(cameraBasis.Z.Normalized(), -SpinRotation);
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
