using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Cobwhip (5473) summoned tiny spider, Projectile 1036
/// (aiStyle 67 FreakingPirates / Projectile_1036 4-frame sprite):
/// - SetDefaults: width/height 18/10, aiStyle 67, friendly, penetrate -1,
///   netImportant, usesLocalNPCImmunity localNPCHitCooldown 20,
///   armorPenetration 30, decidesManualFallThrough; sprite Projectile_1036 has
///   Main.projFrames[1036] = 4 (24x56 sheet -> 4 frames of 24x14); spawn damage
///   2, knockback 0.
/// - Whip projectile 1028 (Projectile.cs 12142-12150) spawns 1036 at target
///   center when player.cobWhipBuff is false, sets cobWhipBuff = true, and always
///   AddBuff(365, 180) (CobWhipPlayerBuff "Whip Spider"). Player.UpdateBuffs sets
///   cobWhipBuff = true while buff 365 is active; ResetEffects clears it each
///   tick. AI_067 type 1036 sets timeLeft = 2 while player.cobWhipBuff is true
///   (keepalive), so the spider lives while the 3s buff is refreshed and dies one
///   or two ticks after the buff expires; player death kills it.
/// - AI_067 type 1036 default pirate-minion movement values: target acquisition
///   range 450 px (28.125 tiles), horizontal acceleration 0.5 px/update, max
///   speed 4 px/update, collision width/height 18x10, local immunity 20 ticks
///   and penetrate -1 (can damage every valid enemy in contact, each on its own
///   20-tick cooldown); no tag-damage/proc consumption (1.4.6: the spider does not
///   benefit from whip tags and ignores the player's prioritized target).
/// 3D mapping: 2D ground walking/stepping/jumping is mapped to direct 3D steering
/// toward the nearest valid hostile within 450 px (14.0625 world units) with the
/// same 0.5 px/update acceleration and 4 px/update cap; no target slowly follows
/// the owner if >3 world units away else damps velocity by 0.8. Collision is a
/// 9 px sphere + 0.45 target body radius. Authentic 4-frame sprite is rendered
/// on a fixed-Y HD2D billboard cycling every 4 ticks; Dust 5 ambient webbing
/// chance 1/3 approximates the type-1036 dust draw. Local immunity is tracked
/// per victim instance id for 20 ticks. This is a documented 3D AI_067 movement
/// approximation rather than a full ground/jump physics port.
/// </summary>
public partial class WhipTinySpiderProjectile : Node3D
{
    public const int VanillaProjectileId = 1036;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 18;
    public const int HeightPx = 10;
    public const int FrameCount = 4;
    public const int FrameWidthPx = 24;
    public const int FrameHeightPx = 14;
    public const float VanillaTargetRangePx = 450f;
    public const float VanillaAccelerationPx = 0.5f;
    public const float VanillaMaxSpeedPx = 4f;
    public const float NoTargetDamping = 0.8f;
    public const float FollowOwnerRangeWorld = 3f;
    public const int VanishTicksAfterBuffExpires = 2;
    public const int TrailDustId = 5;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld + 0.45f;
    public const string ProjectileSpriteName = "Projectile_1036";
    public const string RequiredBuffId = "CobWhip";
    public const string TrailDustGroup = "whip_cob_spider_dust";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 2;
    public float Knockback { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public string SpriteName => ProjectileSpriteName;
    public int SpriteFrames => FrameCount;
    public int ArmorPenetration => 30;
    public int LocalHitCooldownTicks => 20;
    public float TargetRangePx => VanillaTargetRangePx;
    public float AccelerationPx => VanillaAccelerationPx;
    public float MaxSpeedPx => VanillaMaxSpeedPx;
    public float HitRadius => HitRadiusWorld;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed => TicksProcessed;
    public int GraceTicksRemaining { get; private set; } = VanishTicksAfterBuffExpires;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string CurrentTargetTypeId { get; private set; } = string.Empty;
    public bool HasTarget { get; private set; }
    public string LastAiAction { get; private set; } = "SpiderIdle";
    public int Frame { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool Finished { get; private set; }

    public int LocalImmunityTicksRemainingForTest(Node targetNode)
    {
        if (targetNode == null || !GodotObject.IsInstanceValid(targetNode)) return 0;
        return _localImmunityTicks.TryGetValue(targetNode.GetInstanceId(), out int ticks)
            ? ticks : 0;
    }

    private double _tickAccumulator;
    private Entity? _target;
    private readonly Dictionary<ulong, int> _localImmunityTicks = new();
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_cob_spider");
        AddToGroup("whip_tag_proc");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(ProjectileSpriteName, FrameCount, 1, FrameCount);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "CobWhipSpiderSprite",
                SpriteName = ProjectileSpriteName,
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = FrameCount,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -frames[0].Height * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
            {
                mat.AlbedoColor = new Color(1f, 0.92f, 0.82f);
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.34f, 0.27f, 0.19f);
                mat.EmissionEnergyMultiplier = 0.65f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "CobWhipSpiderLight",
            LightColor = new Color(0.92f, 0.8f, 0.62f),
            LightEnergy = 1.25f,
            OmniRange = 3.8f,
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
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            OwnerPlayer.IsDead)
        {
            Finish();
            return;
        }
        if (OwnerPlayer.HasBuff(RequiredBuffId))
        {
            GraceTicksRemaining = VanishTicksAfterBuffExpires;
        }
        else
        {
            GraceTicksRemaining--;
            if (GraceTicksRemaining <= 0)
            {
                Finish();
                return;
            }
        }
        TickLocalImmunity();

        if (_target != null && !IsTargetValid(_target))
            _target = null;
        if (_target == null)
            _target = FindNearestHostileInRange();
        HasTarget = _target != null;
        CurrentTargetTypeId = _target != null ? _target.TypeId : string.Empty;

        if (_target != null)
        {
            Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = targetCenter - GlobalPosition;
            if (delta.LengthSquared() > 1e-8f)
            {
                VelocityPxPerUpdate += delta.Normalized() * VanillaAccelerationPx;
                if (VelocityPxPerUpdate.Length() > VanillaMaxSpeedPx)
                    VelocityPxPerUpdate = VelocityPxPerUpdate.Normalized() * VanillaMaxSpeedPx;
            }
            LastAiAction = "SpiderChase";
        }
        else
        {
            Vector3 toOwner = OwnerPlayer.GlobalPosition + Vector3.Up * 0.3f - GlobalPosition;
            if (toOwner.Length() > FollowOwnerRangeWorld)
            {
                VelocityPxPerUpdate += toOwner.Normalized() * VanillaAccelerationPx;
                if (VelocityPxPerUpdate.Length() > VanillaMaxSpeedPx)
                    VelocityPxPerUpdate = VelocityPxPerUpdate.Normalized() * VanillaMaxSpeedPx;
                LastAiAction = "SpiderFollowOwner";
            }
            else
            {
                VelocityPxPerUpdate *= NoTargetDamping;
                LastAiAction = "SpiderIdle";
            }
        }

        GlobalPosition += VelocityPxPerUpdate * PxWorld;
        if (TicksProcessed % 4 == 0)
        {
            Frame = (Frame + 1) % FrameCount;
            if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
                _sprite.ShowFrame(Frame);
        }
        if (GD.Randf() < 1f / 3f)
            SpawnTrailDust();
        TryHitHostiles();
    }

    private void TickLocalImmunity()
    {
        if (_localImmunityTicks.Count == 0) return;
        ulong[] keys = new ulong[_localImmunityTicks.Count];
        _localImmunityTicks.Keys.CopyTo(keys, 0);
        foreach (ulong key in keys)
        {
            int ticks = _localImmunityTicks[key] - 1;
            if (ticks <= 0) _localImmunityTicks.Remove(key);
            else _localImmunityTicks[key] = ticks;
        }
    }

    private bool IsTargetValid(Entity candidate) =>
        candidate != null && GodotObject.IsInstanceValid(candidate) &&
        !candidate.IsDead && !candidate.IsQueuedForDeletion() && !candidate.DamageImmune;

    private Entity? FindNearestHostileInRange()
    {
        Entity? best = null;
        float bestDist = VanillaTargetRangePx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (!IsTargetValid(hostile)) continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            float dist = GlobalPosition.DistanceTo(center);
            if (dist > bestDist) continue;
            best = hostile;
            bestDist = dist;
        }
        return best;
    }

    private void TryHitHostiles()
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (!IsTargetValid(hostile)) continue;
            ulong id = hostile.GetInstanceId();
            if (_localImmunityTicks.ContainsKey(id)) continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > HitRadiusWorld) continue;
            Vector3 dir = center - GlobalPosition;
            if (dir.LengthSquared() < 1e-6f) dir = Vector3.Forward;
            dir = dir.Normalized();
            // 1036 is not a minion/minionShot/sentry shot in ProjectileID.Sets, so
            // it neither applies whip tags nor consumes tag procs.
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            _localImmunityTicks[id] = LocalHitCooldownTicks;
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void SpawnTrailDust()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 offset = new(
            (GD.Randf() * 2f - 1f) * 4f * PxWorld,
            (GD.Randf() * 2f - 1f) * 4f * PxWorld,
            (GD.Randf() * 2f - 1f) * 4f * PxWorld);
        VanillaDustBurst.Spawn(main, GlobalPosition + offset, TrailDustId, 1,
            0.45f, 0.15f, 0.28f, 0.55f, TrailDustGroup, noGravity: true);
        DustBurstsSpawned++;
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
