using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Cool Whip (4911) summoned snowflake, Projectile 917
/// (aiStyle 177 IceWhipSlicer):
/// - SetDefaults: width/height 30, aiStyle 177, friendly, tileCollide false,
///   penetrate -1, usesLocalNPCImmunity localNPCHitCooldown 20, coldDamage,
///   armorPenetration 30, alpha 255; sprite Projectile_917 is a single 46x46
///   frame; spawn damage 15, knockback 0.
/// - Whip projectile 912 (Projectile.cs 12132-12139) spawns 917 at the target
///   center with Vector2.Zero velocity when player.coolWhipBuff is false, sets
///   player.coolWhipBuff = true, and always AddBuff(312, 180). Player.UpdateBuffs
///   sets coolWhipBuff = true while buff 312 is active; ResetEffects clears it
///   each tick. AI_177 keeps 917 alive by setting timeLeft = 2 every tick while
///   player.coolWhipBuff is true, so it lives as long as the 3s buff is
///   refreshed and dies one tick after the buff expires. Player death kills it.
/// - AI_177 type 917: pick nearest valid target within 400 px whose
///   localNPCImmunity is 0; if current target is invalid/immune re-pick; then
///   speed = min(18 px/update, distance), velocity = Vector2.Lerp(velocity,
///   DirectionTo(target.Center) * speed, 0.1); no target => velocity *= 0.92;
///   rotation += 0.020943953 + abs(velocity.X) * 0.2; 1/3 chance Dust 43 at a
///   random point in a 10 px circle around center. Hit damage uses local
///   immunity 20 ticks and 30 armor penetration; it can hit multiple enemies.
/// 3D mapping: 2D velocity maps directly to world XZ+Y px/update (16 px = 0.5
/// world units); target seeking is 3D center distance <= 400 px (12.5 world
/// units); no collision with terrain (tileCollide false); collision is a 15 px
/// sphere + 0.45 target body radius; authentic 46x46 sprite is a fixed-Y HD2D
/// billboard with pale icy emission and light; rotation and Dust 43 are visual
/// approximations; local immunity is tracked per victim instance id for 20
/// ticks.
/// </summary>
public partial class WhipSnowflakeProjectile : Node3D
{
    public const int VanillaProjectileId = 917;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 30;
    public const int HeightPx = 30;
    public const int FrameWidthPx = 46;
    public const int FrameHeightPx = 46;
    public const int FrameCount = 1;
    public const float VanillaTargetRangePx = 400f;
    public const float VanillaHomingSpeedPx = 18f;
    public const float VanillaHomingLerp = 0.1f;
    public const float NoTargetDamping = 0.92f;
    public const int VanishTicksAfterBuffExpires = 2;
    public const int TrailDustId = 43;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld + 0.45f;
    public const string ProjectileSpriteName = "Projectile_917";
    public const string RequiredBuffId = "CoolWhip";
    public const string TrailDustGroup = "whip_cool_snowflake_dust";
    public const string HitDustGroup = "whip_cool_snowflake_hit_dust";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 15;
    public float Knockback { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public string SpriteName => ProjectileSpriteName;
    public int SpriteFrames => FrameCount;
    public int ArmorPenetration => 30;
    public int LocalHitCooldownTicks => 20;
    public float TargetRangePx => VanillaTargetRangePx;
    public float HomingSpeedPx => VanillaHomingSpeedPx;
    public float HomingLerp => VanillaHomingLerp;
    public float HitRadius => HitRadiusWorld;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed => TicksProcessed;
    public int GraceTicksRemaining { get; private set; } = VanishTicksAfterBuffExpires;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string CurrentTargetTypeId { get; private set; } = string.Empty;
    public bool HasTarget { get; private set; }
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
    private float _rotation;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_cool_snowflake");
        AddToGroup("whip_tag_proc");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(ProjectileSpriteName, FrameCount, 1, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "CoolWhipSnowflakeSprite",
                SpriteName = ProjectileSpriteName,
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = 1,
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
                mat.AlbedoColor = new Color(0.86f, 0.95f, 1f);
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.45f, 0.78f, 1f);
                mat.EmissionEnergyMultiplier = 1.3f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "CoolWhipSnowflakeLight",
            LightColor = new Color(0.45f, 0.78f, 1f),
            LightEnergy = 1.6f,
            OmniRange = 4.5f,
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
        // AI_177 type 917 keepalive: timeLeft = 2 every tick while buff 312
        // (coolWhipBuff) is active; once it expires the projectile dies in <=2 ticks.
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

        if (_target != null && !IsTargetSelectable(_target))
            _target = null;
        if (_target == null)
            _target = FindTargetWithinRange();
        HasTarget = _target != null;
        CurrentTargetTypeId = _target != null ? _target.TypeId : string.Empty;

        if (_target != null)
        {
            Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = targetCenter - GlobalPosition;
            float distancePx = delta.Length() / PxWorld;
            float speedPx = Mathf.Min(VanillaHomingSpeedPx, distancePx);
            Vector3 desired = delta.LengthSquared() > 1e-8f
                ? delta.Normalized() * speedPx
                : Vector3.Zero;
            VelocityPxPerUpdate = VelocityPxPerUpdate.Lerp(desired, VanillaHomingLerp);
        }
        else
        {
            VelocityPxPerUpdate *= NoTargetDamping;
        }

        GlobalPosition += VelocityPxPerUpdate * PxWorld;
        _rotation += 0.020943953f + Mathf.Abs(VelocityPxPerUpdate.X) * 0.2f;
        if (GD.Randf() < 1f / 3f)
            SpawnTrailDust();
        TryHitHostiles();
        UpdateVisual();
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

    private bool IsTargetSelectable(Entity candidate)
    {
        if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
            candidate.IsDead || candidate.IsQueuedForDeletion() || candidate.DamageImmune)
            return false;
        return !_localImmunityTicks.ContainsKey(candidate.GetInstanceId());
    }

    private Entity? FindTargetWithinRange()
    {
        Entity? best = null;
        float bestDist = VanillaTargetRangePx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (!IsTargetSelectable(hostile)) continue;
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
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (_localImmunityTicks.ContainsKey(id)) continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > HitRadiusWorld) continue;
            Vector3 dir = center - GlobalPosition;
            if (dir.LengthSquared() < 1e-6f) dir = Vector3.Forward;
            dir = dir.Normalized();
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            _localImmunityTicks[id] = LocalHitCooldownTicks;
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            SpawnHitDust(center);
        }
    }

    private void SpawnTrailDust()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 offset = new(
            (GD.Randf() * 2f - 1f) * 10f * PxWorld,
            (GD.Randf() * 2f - 1f) * 10f * PxWorld,
            (GD.Randf() * 2f - 1f) * 10f * PxWorld);
        VanillaDustBurst.Spawn(main, GlobalPosition + offset, TrailDustId, 1,
            0.55f, 0.2f, 0.28f, 0.5f, TrailDustGroup, noGravity: true);
        DustBurstsSpawned++;
    }

    private void SpawnHitDust(Vector3 position)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        VanillaDustBurst.Spawn(main, position, 43, 4, 0.9f, 0.35f, 0.32f, 0.75f,
            HitDustGroup, noGravity: true);
        DustBurstsSpawned++;
    }

    private void UpdateVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            // Fixed-Y billboard ignores Z spin; keep subtle sinusoidal scale pulse
            // to read as the spinning 2D snowflake in 3D.
            float pulse = 1f + 0.04f * Mathf.Sin(_rotation * 2f);
            _sprite.Scale = Vector3.One * pulse;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 1.6f + 0.25f * Mathf.Sin(_rotation * 1.7f);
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
