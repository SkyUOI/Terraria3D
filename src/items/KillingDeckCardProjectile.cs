using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Killing Deck card, Projectile 1024 (aiStyle 113 TargetSticker):
/// - SetDefaults: width/height 16, aiStyle 113, friendly, magic, penetrate -1,
///   alpha 255, drawLayer 3, usesLocalNPCImmunity localNPCHitCooldown -1,
///   extraUpdates 1, default timeLeft 3600 updates (30 s at 2 updates/tick).
/// - Player.ItemCheck_Shoot 5461 killingCardFireType 0..3 spawns 1 forward card,
///   forward+backward cards, a 6-card 45-degree fan (PI/4 span) with alternating
///   ai2 +-0.4, or recalls every owned card (velocity zero, ai0=2, clear local
///   immunity, Damage() burst).
/// - AI_113 (34804-35045): alpha decays 25/update; ai0==0 frame cycles every 4
///   updates (8 frames, 18x18 each); ai1++ and from update 60 applies X *= 0.98,
///   Y += 0.35 capped at 12; update 1 randomizes frame and emits 6 Dust 306.
///   Spiral acceleration num7=PI/30, num8=40*ai2,
///   num9 = num8*num7^2*(-sin(ai1*num7)) + (ai1==1 ? num8*num7 : 0).
/// - Terrain hit (15779-15791): Sound Item10, embed one step, ai0=1, ai1=-1,
///   velocity=lastVelocity normalized -> next update bursts because no target.
/// - NPC hit (11488-11494): attach ai0=1, store victim, velocity =
///   (target.Center - card.Center) * 0.75; card sticks at target.Center -
///   velocity*2 for 60 * (5 * MaxUpdates) = 600 updates; Damage_CanDealDamage
///   is false while ai0==1, so the hit happens on the initial contact only.
/// - Burst (34979-34988): clear local immunity, ai0=2, velocity zero, Damage()
///   with 1.5x multiplier (12673), then return at 16 px/update toward the
///   player; kill on player contact/death/timeout with Sound Item8 + 12 Dust306.
/// 3D mapping: vanilla 2D X/Y velocity maps to the 3D world horizontal plane
/// plus world Y (2D downward velocity maps to -Y). The fan rotates around world
/// Up. Spiral perpendicular uses the horizontal right-hand normal of velocity;
/// gravity pulls toward world -Y. Collision is a 28 px (16 + 6 inflate each side)
/// capsule against hostile centers; sprites are authentic 8-frame HD2D billboards.
/// </summary>
public partial class KillingDeckCardProjectile : Node3D
{
    public const int VanillaProjectileId = 1024;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const int ExtraUpdates = 1;
    public const int UpdatesPerTick = ExtraUpdates + 1;
    public const int DefaultTimeLeftUpdates = 3600;
    public const int FrameCount = 8;
    public const int FrameSizePx = 18;
    public const int SpiralPeriodUpdates = 60;
    public const float HorizontalDragAfter60 = 0.98f;
    public const float GravityPerUpdatePx = 0.35f;
    public const float MaxFallSpeedPx = 12f;
    public const float CurveFrequency = Mathf.Pi / 30f;
    public const float CurveAmplitudeFactor = 40f;
    public const float AttachDurationUpdatesPerMaxUpdate = 5;
    public const float AttachDurationUpdates = AttachDurationUpdatesPerMaxUpdate * UpdatesPerTick;
    public const int AttachTimeoutUpdates = (int)(60 * AttachDurationUpdates);
    public const float ReturnSpeedPx = 16f;
    public const float ReturnDamageMultiplier = 1.5f;
    public const float ContactInflatePx = 6f;
    public const int DustId = 306;
    public const string SoundHitTerrain = "Item_10";
    public const string SoundKill = "Item_8";

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "DeadCellsKillingDeck";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; } = 22;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 5f;
    public int ArmorPenetration { get; set; }
    public float CurveParam { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int Alpha { get; private set; } = 255;
    public int Ai0 { get; private set; }
    public float Ai1 { get; private set; }
    public float OutboundUpdateCount => Ai1;
    public int Frame { get; private set; }
    public int FrameCounter { get; private set; }
    public int LocalAi0 { get; private set; }
    public int LocalAi1 { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TicksProcessed { get; private set; }
    public int HitsDealt { get; private set; }
    public int BurstCount { get; private set; }
    public int DustBurstCount { get; private set; }
    public int DustParticleCount { get; private set; }
    public int SoundCount { get; private set; }
    public int TerrainCollisions { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string AttachedTargetTypeId => _attachedTarget != null &&
        GodotObject.IsInstanceValid(_attachedTarget) && !_attachedTarget.IsQueuedForDeletion()
        ? _attachedTarget.TypeId : string.Empty;
    public bool HasAttachedTarget => _attachedTarget != null &&
        GodotObject.IsInstanceValid(_attachedTarget) && !_attachedTarget.IsDead &&
        !_attachedTarget.IsQueuedForDeletion();
    public bool Finished { get; private set; }
    public bool IsReturning => Ai0 == 2;
    public bool IsAttached => Ai0 == 1;
    public float VisualOpacity => 1f - Mathf.Clamp(Alpha / 255f, 0f, 1f);
    public int UpdatesRemaining => Mathf.Max(0, DefaultTimeLeftUpdates - UpdatesProcessed);
    public bool HasImmunityTo(Entity target) => _immuneIds.Contains(target.GetInstanceId());

    private double _tickAccumulator;
    private Entity? _attachedTarget;
    private ulong _attachedTargetInstanceId;
    private readonly HashSet<ulong> _immuneIds = new();
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private bool _spawnDustDone;
    private bool _attachDustDone;
    private bool _returnDustDone;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("killing_deck_card");
        AddToGroup("killing_deck_projectile");
        AddToGroup("deadcells_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1024", FrameCount);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "KillingDeckCardSprite",
                SpriteName = "Projectile_1024",
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = FrameCount,
                IdleFrame = Frame % FrameCount,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -FrameSizePx * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(Frame % FrameCount);
        }
        _light = new OmniLight3D
        {
            Name = "KillingDeckCardLight",
            LightColor = new Color(0.55f, 0.94f, 0.72f),
            LightEnergy = 1.25f,
            OmniRange = 3.4f,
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
        UpdateVisual();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        for (int u = 0; u < UpdatesPerTick && !Finished; u++)
            StepUpdate();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        UpdatesProcessed++;
        RunAi();
        if (Finished) return;
        HandleMovement();
        if (Finished) return;
        Damage_CanDealDamageAndApply();
        if (UpdatesProcessed >= DefaultTimeLeftUpdates)
            Finish();
        UpdateVisual();
    }

    private void RunAi()
    {
        if (Alpha > 0) Alpha = Mathf.Max(0, Alpha - 25);
        if (Ai0 == 0)
        {
            Ai1 += 1f;
            FrameCounter++;
            if (FrameCounter > 3)
            {
                FrameCounter = 0;
                Frame++;
                if (Frame >= FrameCount) Frame = 0;
            }
            if (Ai1 >= SpiralPeriodUpdates)
            {
                VelocityPxPerUpdate = new Vector3(
                    VelocityPxPerUpdate.X * HorizontalDragAfter60,
                    Mathf.Max(-MaxFallSpeedPx, VelocityPxPerUpdate.Y - GravityPerUpdatePx),
                    VelocityPxPerUpdate.Z * HorizontalDragAfter60);
            }
            if (Ai1 == 1f)
            {
                Frame = (int)(GD.Randi() % FrameCount);
                SpawnDust(6, "KillingDeckCardSpawnDust");
                _spawnDustDone = true;
            }
            float num7 = CurveFrequency;
            float num8 = CurveAmplitudeFactor * CurveParam;
            double num9 = (double)(num8 * num7 * num7) * (0.0 - Math.Sin(Ai1 * num7));
            if (Ai1 == 1f)
                num9 += (double)(num8 * num7);
            Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 1e-8f
                ? VelocityPxPerUpdate.Normalized() : Vector3.Forward;
            Vector3 perp = Vector3.Up.Cross(dir);
            if (perp.LengthSquared() < 1e-5f)
                perp = dir.Cross(Vector3.Right);
            if (perp.LengthSquared() < 1e-5f) perp = Vector3.Right;
            perp = perp.Normalized();
            VelocityPxPerUpdate += perp * (float)num9;
        }
        else if (Ai0 == 1)
        {
            Frame = 0;
            if (LocalAi0 == 0)
            {
                SpawnDust(12, "KillingDeckCardAttachDust");
                _attachDustDone = true;
            }
            LocalAi0++;
            bool flag = false;
            if (LocalAi0 >= AttachTimeoutUpdates)
            {
                flag = true;
            }
            else if (_attachedTarget == null || _attachedTargetInstanceId == 0)
            {
                // ai1 == -1: terrain hit or no valid victim.
                flag = true;
            }
            else if (!GodotObject.IsInstanceValid(_attachedTarget) ||
                _attachedTarget.IsDead || _attachedTarget.IsQueuedForDeletion() ||
                _attachedTarget.DamageImmune)
            {
                flag = true;
            }
            else
            {
                Vector3 targetCenter = _attachedTarget.GlobalPosition + Vector3.Up * 0.7f;
                GlobalPosition = targetCenter - VelocityPxPerUpdate * (PxWorld * 2f);
            }
            if (flag)
            {
                VelocityPxPerUpdate = Vector3.Zero;
                Ai0 = 2;
                _immuneIds.Clear();
                ApplyBurstDamage();
            }
        }
        else if (Ai0 == 2)
        {
            FrameCounter++;
            if (FrameCounter > 3)
            {
                FrameCounter = 0;
                Frame++;
                if (Frame >= FrameCount) Frame = 0;
            }
            if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
                OwnerPlayer.IsDead)
            {
                Finish();
                return;
            }
            Vector3 playerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
            Vector3 delta = playerCenter - GlobalPosition;
            if (delta.Length() <= 0.62f)
            {
                Finish();
                return;
            }
            if (delta.LengthSquared() > 1e-8f)
                VelocityPxPerUpdate = delta.Normalized() * ReturnSpeedPx;
            if (LocalAi1 == 0)
            {
                LocalAi1++;
                SpawnDust(6, "KillingDeckCardReturnDust");
                _returnDustDone = true;
            }
        }
    }

    private void HandleMovement()
    {
        if (Ai0 == 1) return; // sticker follows target in AI unless burst triggered.
        if (Ai0 == 2)
        {
            GlobalPosition += VelocityPxPerUpdate * PxWorld;
            return;
        }
        // ai0 == 0 outbound: tile collision (Projectile.cs 15779-15791).
        Vector3 lastVelocity = VelocityPxPerUpdate;
        Vector3 next = GlobalPosition + VelocityPxPerUpdate * PxWorld;
        if (IsSolidVoxelAt(next))
        {
            GlobalPosition += VelocityPxPerUpdate * PxWorld;
            SoundManager.PlayLegacyNamedCue(SoundHitTerrain, GlobalPosition);
            SoundCount++;
            TerrainCollisions++;
            Ai0 = 1;
            LocalAi0 = 0;
            _attachedTarget = null;
            _attachedTargetInstanceId = 0;
            float len = lastVelocity.Length();
            VelocityPxPerUpdate = len > 1e-6f ? lastVelocity / len : Vector3.Zero;
            return;
        }
        GlobalPosition = next;
    }

    private void Damage_CanDealDamageAndApply()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        if (Ai0 == 1) return; // Damage_CanDealDamage false while stuck.
        float mult = Ai0 == 2 ? ReturnDamageMultiplier : 1f;
        float hitRadius = (WidthPx * 0.5f + ContactInflatePx) * PxWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (_immuneIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > hitRadius) continue;
            DealCardHit(hostile, mult);
            if (Ai0 == 0)
            {
                Ai0 = 1;
                LocalAi0 = 0;
                _attachedTarget = hostile;
                _attachedTargetInstanceId = id;
                Vector3 delta = targetCenter - GlobalPosition;
                VelocityPxPerUpdate = delta / PxWorld * 0.75f;
                break;
            }
        }
    }

    /// <summary>Recall cast (Player.cs 41049-41060) and timeout burst share ResetLocalNPCHitImmunity + Damage().</summary>
    public void RecallAndBurst()
    {
        if (Finished) return;
        VelocityPxPerUpdate = Vector3.Zero;
        Ai0 = 2;
        _immuneIds.Clear();
        ApplyBurstDamage();
        UpdateVisual();
    }

    private void ApplyBurstDamage()
    {
        BurstCount++;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        float hitRadius = (WidthPx * 0.5f + ContactInflatePx) * PxWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (_immuneIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > hitRadius) continue;
            DealCardHit(hostile, ReturnDamageMultiplier);
        }
    }

    private void DealCardHit(Entity hostile, float multiplier)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        int damage = Mathf.Max(1, (int)(Damage * multiplier));
        bool crit = DamageCalculator.RollHitCrit(false, CritChance);
        Vector3 dir = hostile.GlobalPosition - GlobalPosition;
        dir.Y = 0f;
        if (dir.LengthSquared() < 1e-5f) dir = Vector3.Forward;
        dir = dir.Normalized();
        hostile.ReceiveDamage(damage, dir, Knockback, DamageType.Magic,
            playerAttack: true, respectInvincibility: false, crit: crit,
            rollDamageVariance: true, armorPenetration: ArmorPenetration);
        _immuneIds.Add(hostile.GetInstanceId());
        HitsDealt++;
        LastHitTypeId = hostile.TypeId;
    }

    private void SpawnDust(int count, string group)
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstCount++;
        DustParticleCount += count;
        VanillaDustBurst.Spawn(parent, GlobalPosition, DustId, count, 2.7f, 0.65f, 0.45f,
            1.0f, group, noGravity: true);
    }

    private bool IsSolidVoxelAt(Vector3 worldPos)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        var voxel = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int model = main.GetVoxelModel(voxel);
        return model != 0 && Blocks.IsSolidModel(model);
    }

    private void UpdateVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.ShowFrame(Mathf.Clamp(Frame, 0, FrameCount - 1));
            _sprite.Visible = !Finished && _sprite.TotalFrames > 0;
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
                mat.AlbedoColor = new Color(1f, 1f, 1f, Mathf.Clamp(VisualOpacity, 0.25f, 1f));
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = !Finished;
            _light.LightEnergy = 1.25f * Mathf.Clamp(VisualOpacity, 0.15f, 1f);
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        SoundManager.PlayLegacyNamedCue(SoundKill, GlobalPosition);
        SoundCount++;
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent != null)
        {
            DustBurstCount++;
            DustParticleCount += 12;
            VanillaDustBurst.Spawn(parent, GlobalPosition, DustId, 12, 2.7f, 0.65f, 0.45f,
                1.0f, "KillingDeckCardKillDust", noGravity: true);
        }
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
