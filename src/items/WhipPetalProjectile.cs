using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Vulgar Display of Flower (FlowerWhip 5477) tag proc petal,
/// Projectile 1038 (aiStyle 196 Petal):
/// - SetDefaults: width/height 18, aiStyle 196, friendly, timeLeft 120 updates,
///   penetrate 1, usesLocalNPCImmunity localNPCHitCooldown -1, tileCollide false,
///   ignoreWater true, armorPenetration 50; 8-frame 18x20 sheet
///   (Projectile_1038, Main.projFrames[1038] = 8).
/// - Spawned by WhipTagEffect_ViolentDisplayOfFlower.OnProcHit: count = 3 + rand(0..3),
///   damage = ceil((int)((calcDamage + bonusTagDamage) * 2.25) / count), radial
///   velocity from target size/8 px/tick rotated by random +-PI/8, local immunity
///   of original victim set to 30 updates. Sound Item17 on first update, random
///   frame then cycle every 4 updates (rotation += velocity.X*0.1 + velocity.Y*0.1).
/// - AI_196: updates 1..19 damp velocity by 0.95/tick; from update 20 it steers
///   toward the nearest hostile NPC within 2000 px (no LOS needed inside 400 px,
///   otherwise requires Collision.CanHit) at 24 px/tick with Lerp 15/16; without a
///   target it sways (sin(ai0)*2.5, +0.3) with Lerp 0.1. Dies at 120 updates.
/// 3D mapping: 2D radial X/Y plane maps to world horizontal XZ around the target;
/// homing velocity uses world XZ+Y; 18x18 collision rect approximates a 9 px
/// radius sphere plus target body radius; original victim is immune for the first
/// 30 updates. Sprite is authentic 8-frame fixed-Y HD2D billboard.
/// </summary>
public partial class WhipPetalProjectile : Node3D
{
    public const int VanillaProjectileId = 1038;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 18;
    public const int HeightPx = 18;
    public const int FrameCount = 8;
    public const int FrameWidthPx = 18;
    public const int FrameHeightPx = 20;
    public const int MaxUpdates = 120;
    public const int DragUpdates = 20;
    public const float DragPerUpdate = 0.95f;
    public const float HomingSpeedPx = 24f;
    public const float HomingLerpWeight = 15f;
    public const float HomingRangePx = 2000f;
    public const float CloseHomingRangePx = 400f;
    public const int OriginalImmunityUpdates = 30;
    public const int ArmorPenetration = 50;
    public const float HitRadiusWorldBase = 9f * PxWorld;
    public const float TargetRadiusBonus = 0.45f;
    public const string SoundSpawnName = "Item17";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public Entity? OriginalTarget { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; } = Vector3.Forward;
    public int ProjectileId => VanillaProjectileId;
    public int Frame { get; private set; }
    public int FrameCounter { get; private set; }
    public int LocalAi0 => UpdatesProcessed;
    public int UpdatesProcessed { get; private set; }
    public int TicksProcessed { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int OriginalTargetImmunityRemaining => _originalImmunityUpdates;
    public float VisualScale { get; private set; } = 1f;
    public string OriginalTargetTypeId => OriginalTarget != null &&
        GodotObject.IsInstanceValid(OriginalTarget) && !OriginalTarget.IsQueuedForDeletion()
        ? OriginalTarget.TypeId : string.Empty;
    public float HitRadiusWorld => HitRadiusWorldBase + TargetRadiusBonus;
    public bool Finished { get; private set; }

    private Hd2dSprite? _sprite;
    private double _tickAccumulator;
    private bool _initialized;
    private int _originalImmunityUpdates = OriginalImmunityUpdates;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_tag_petal");
        AddToGroup("whip_tag_proc");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1038", FrameCount);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "FlowerWhipPetalSprite",
                SpriteName = "Projectile_1038",
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = FrameCount,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -FrameHeightPx * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
            {
                mat.EmissionEnabled = true;
                mat.Emission = new Color(1f, 0.55f, 0.78f);
                mat.EmissionEnergyMultiplier = 1.1f;
            }
        }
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
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish(playDust: false);
            return;
        }
        TicksProcessed++;
        UpdatesProcessed++;
        InitializeFirstUpdate();
        FrameCounter++;
        if (FrameCounter >= 4)
        {
            FrameCounter = 0;
            Frame = (Frame + 1) % FrameCount;
        }
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.ShowFrame(Frame);

        if (_originalImmunityUpdates > 0)
            _originalImmunityUpdates--;

        if (UpdatesProcessed <= DragUpdates)
        {
            VelocityPxPerUpdate *= DragPerUpdate;
            MoveAndCollide();
            CheckTimeLeft();
            return;
        }

        Entity? target = FindHomingTarget();
        if (target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 deltaPx = (targetCenter - GlobalPosition) / PxWorld;
            Vector3 desired = deltaPx.LengthSquared() > 1e-6f
                ? deltaPx.Normalized() * HomingSpeedPx
                : Vector3.Zero;
            VelocityPxPerUpdate = (VelocityPxPerUpdate * HomingLerpWeight + desired) /
                (HomingLerpWeight + 1f);
        }
        else
        {
            // Vanilla AI_196 no-target sway: velocity.X -> sin(ai0)*2.5,
            // velocity.Y -> 0.3 with Lerp 0.1. 2D X/Y plane maps to world X/Z.
            Vector3 v = VelocityPxPerUpdate;
            v.X = Mathf.Lerp(v.X, Mathf.Sin(LocalAi0) * 2.5f, 0.1f);
            v.Z = Mathf.Lerp(v.Z, 0.3f, 0.1f);
            VelocityPxPerUpdate = v;
        }
        MoveAndCollide();
        CheckTimeLeft();
    }

    private void InitializeFirstUpdate()
    {
        if (_initialized) return;
        _initialized = true;
        if (SoundManager.PlaySoundIdStyle(SoundSpawnName, GlobalPosition))
            SoundCount++;
        else
        {
            SoundManager.PlayLegacyNamedCue("Item_17", GlobalPosition);
            SoundCount++;
        }
        Frame = (int)(GD.Randi() % FrameCount);
        FrameCounter = 0;
        VisualScale = 0.6f + 0.3f * GD.Randf();
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Scale = Vector3.One * VisualScale;
    }

    private void MoveAndCollide()
    {
        GlobalPosition += VelocityPxPerUpdate * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            bool isOriginal = OriginalTarget != null &&
                GodotObject.IsInstanceValid(OriginalTarget) &&
                hostile.GetInstanceId() == OriginalTarget.GetInstanceId();
            if (isOriginal && _originalImmunityUpdates > 0) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > HitRadiusWorld) continue;
            Vector3 dir = targetCenter - GlobalPosition;
            if (dir.LengthSquared() < 1e-5f) dir = Vector3.Forward;
            dir = dir.Normalized();
            hostile.ReceiveDamage(Damage, dir, 0f, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            Finish(playDust: true);
            return;
        }
    }

    private Entity? FindHomingTarget()
    {
        Entity? best = null;
        float bestDist = HomingRangePx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.7f;
            float dist = GlobalPosition.DistanceTo(tc);
            if (dist >= bestDist) continue;
            if (dist > CloseHomingRangePx * PxWorld && !HasClearTerrainLine(GlobalPosition, tc))
                continue;
            best = hostile;
            bestDist = dist;
        }
        return best;
    }

    private bool HasClearTerrainLine(Vector3 from, Vector3 to)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        return tool.Raycast(from, delta / dist, dist) == null;
    }

    private void CheckTimeLeft()
    {
        if (UpdatesProcessed >= MaxUpdates)
            Finish(playDust: true);
    }

    private void Finish(bool playDust)
    {
        if (Finished) return;
        Finished = true;
        if (playDust)
        {
            Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
            if (parent != null)
            {
                VanillaDustBurst.Spawn(parent, GlobalPosition, 166, 4, 1.2f, 0.3f, 0.35f,
                    1.35f, "whip_petal_dust", noGravity: true);
                DustBurstsSpawned++;
            }
        }
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        QueueFree();
    }
}
