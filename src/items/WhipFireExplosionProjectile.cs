using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Firecracker (FireWhip 4912) tag proc explosion, Projectile 918
/// (aiStyle 178 FireExplosion):
/// - SetDefaults: width/height 96, aiStyle 178, friendly, tileCollide false,
///   penetrate -1, usesLocalNPCImmunity localNPCHitCooldown -1, alpha 255.
/// - Spawned by WhipTagEffect_Firecracker.OnProcHit at the tagged NPC center with
///   damage = (int)(calcDamage * 2.75f), 0 knockback; the original victim is given
///   localNPCImmunity = -1 so the explosion hits only OTHER enemies inside 96x96.
/// - AI_178: first update plays Sound Item14 and emits 4 Dust31 + 30 Dust6 (two
///   rings) + 10 Dust6 + 10 Dust31 directional bursts + 2 gore; localAI0++ each
///   update and kills at >= 10 updates (10 ticks).
/// 3D mapping: the 96x96 2D rect maps to a 48 px half-extent sphere (plus enemy
/// body radius); visual uses the authentic single-frame 120x24 Projectile_918
/// texture (Main.projFrames[918] == 1) at 16 px = 0.5 world units (3.75x0.75
/// world horizontal flash), tinted warm orange with Dust31/6 bursts and an
/// orange light. Original victim exclusion is by instance id.
/// </summary>
public partial class WhipFireExplosionProjectile : Node3D
{
    public const int VanillaProjectileId = 918;
    public const int WidthPx = 96;
    public const int HeightPx = 96;
    public const int LifetimeTicks = 10;
    public const float PxWorld = 0.5f / 16f;
    public const float SpritePixelWorldSize = PxWorld;
    public const float HitRadiusWorldBase = WidthPx * 0.5f * PxWorld;
    public const float TargetRadiusBonus = 0.45f;
    public const string SoundSpawnName = "Item_14";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public Entity? ExcludedTarget { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed => TicksProcessed;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int DustBurstsSpawned { get; private set; }
    public int SoundCount { get; private set; }
    public float HitRadiusWorld => HitRadiusWorldBase + TargetRadiusBonus;
    public string ExcludedTargetTypeId => ExcludedTarget != null &&
        GodotObject.IsInstanceValid(ExcludedTarget) && !ExcludedTarget.IsQueuedForDeletion()
        ? ExcludedTarget.TypeId : string.Empty;
    public bool Finished { get; private set; }

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private double _tickAccumulator;
    private readonly HashSet<ulong> _hitIds = new();

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_tag_fire_explosion");
        AddToGroup("whip_tag_proc");
        BuildVisual();
        PlayInitialEffects();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_918", 1, 1, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "FirecrackerExplosionSprite",
                SpriteName = "Projectile_918",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = SpritePixelWorldSize,
                BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
            {
                mat.AlbedoColor = new Color(1f, 0.76f, 0.42f);
                mat.EmissionEnabled = true;
                mat.Emission = new Color(1f, 0.5f, 0.16f);
                mat.EmissionEnergyMultiplier = 2.2f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "FirecrackerExplosionLight",
            LightColor = new Color(1f, 0.5f, 0.18f),
            LightEnergy = 3.2f,
            OmniRange = 9f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private void PlayInitialEffects()
    {
        SoundManager.PlayLegacyNamedCue(SoundSpawnName, GlobalPosition);
        SoundCount++;
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        SpawnDust(parent, 31, 14, 1.35f, "whip_firecracker_dust");
        SpawnDust(parent, 6, 30, 1.15f, "whip_firecracker_dust");
    }

    private void SpawnDust(Node parent, int dustId, int count, float scale, string group)
    {
        VanillaDustBurst.Spawn(parent, GlobalPosition, dustId, count, 2.8f, 0.9f, 0.55f,
            scale, group, noGravity: dustId == 6);
        DustBurstsSpawned++;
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
        ApplyExplosionDamage();
        if (TicksProcessed >= LifetimeTicks)
            Finish();
    }

    private void ApplyExplosionDamage()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        ulong excludedId = ExcludedTarget != null && GodotObject.IsInstanceValid(ExcludedTarget)
            ? ExcludedTarget.GetInstanceId() : 0UL;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (id == excludedId || !_hitIds.Add(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > HitRadiusWorld) continue;
            Vector3 kb = targetCenter - GlobalPosition;
            kb.Y = 0f;
            if (kb.LengthSquared() < 1e-5f) kb = Vector3.Forward;
            kb = kb.Normalized();
            hostile.ReceiveDamage(Damage, kb, 0f, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: 0);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
