using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Influx Waver projectile (vanilla Projectile 451, item 2880, AI_081): flies forward at
/// 11 px/tick (20.625 units/s) with 3 pierce, then blinks between nearby targets (within
/// 250 px / 7.8 m) up to its remaining pierce count, dashing through each for 100 base
/// melee damage and 4.5 knockback.
/// </summary>
public partial class InfluxWaverBlade : Node3D
{
    public const float SpeedUnitsPerSecond = 11f * 0.03125f * 60f;
    public const float TeleportSearchRadius = 250f * 0.03125f;
    public const float OutboundSeconds = 0.45f;
    public const float DashSpeed = 34f;
    public Player? OwnerPlayer { get; set; }
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 100;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 4.5f;
    public int TargetsRemaining { get; set; } = 3;
    public int TeleportCount { get; private set; }
    public int HitCount { get; private set; }
    public string SpriteName => "Projectile_451";
    public int SpriteFrames => 1;

    private readonly HashSet<ulong> _hitIds = new();
    private float _age;
    private float _phaseAge;
    private int _phase;
    private Entity? _dashTarget;
    private Vector3 _dashTargetPoint;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("influx_waver_blade");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "InfluxWaverBladeSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.04f,
                BottomOffsetY = -frames[0].Height * 0.04f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        _light = new OmniLight3D
        {
            Name = "InfluxWaverBladeLight",
            LightColor = new Color(0.55f, 0.9f, 1f),
            LightEnergy = 1.8f,
            OmniRange = 5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _phaseAge += dt;
        if (_age > 4.5f)
        {
            QueueFree();
            return;
        }
        if (_phase == 0)
        {
            GlobalPosition += Direction.Normalized() * SpeedUnitsPerSecond * dt;
            CheckOutboundContact();
            if (IsQueuedForDeletion()) return;
            if (_phaseAge >= OutboundSeconds)
            {
                if (!TryTeleportToNextTarget())
                    QueueFree();
            }
        }
        else if (_phase == 1)
        {
            Vector3 toTarget = _dashTargetPoint - GlobalPosition;
            float distance = toTarget.Length();
            float step = DashSpeed * dt;
            if (distance <= step + 0.75f || _phaseAge >= 0.28f)
            {
                if (_dashTarget != null && GodotObject.IsInstanceValid(_dashTarget) && !_dashTarget.IsDead)
                    HitEntity(_dashTarget);
                if (TargetsRemaining > 0 && TryTeleportToNextTarget())
                    return;
                QueueFree();
                return;
            }
            GlobalPosition += toTarget / distance * step;
        }
    }

    private void CheckOutboundContact()
    {
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || entity.IsDead) continue;
            if (_hitIds.Contains(entity.GetInstanceId())) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > 0.95f) continue;
            HitEntity(entity);
            if (TargetsRemaining > 0 && TryTeleportToNextTarget())
                return;
            QueueFree();
            return;
        }
    }

    private bool TryTeleportToNextTarget()
    {
        Entity? best = null;
        float bestDistance = TeleportSearchRadius;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity == null || entity.IsDead) continue;
            if (_hitIds.Contains(entity.GetInstanceId())) continue;
            float d = entity.GlobalPosition.DistanceTo(GlobalPosition);
            if (d > bestDistance) continue;
            bestDistance = d;
            best = entity;
        }
        if (best == null) return false;
        Vector3 center = best.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 offset = GlobalPosition - center;
        offset.Y = 0f;
        offset = offset.LengthSquared() > 0.01f ? offset.Normalized() : Vector3.Right;
        GlobalPosition = center + offset * 1.7f;
        _dashTarget = best;
        _dashTargetPoint = center;
        _phase = 1;
        _phaseAge = 0f;
        TeleportCount++;
        if (_light != null)
            _light.LightEnergy = 3.0f;
        return true;
    }

    private void HitEntity(Entity entity)
    {
        ulong id = entity.GetInstanceId();
        if (!_hitIds.Add(id)) return;
        Vector3 dir = entity.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
        if (dir.LengthSquared() < 0.001f) dir = Direction;
        else dir = dir.Normalized();
        int before = entity.Health?.CurrentHealth ?? 0;
        entity.TakeDamage(Damage, dir, Knockback, DamageType.Melee, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
        if ((entity.Health?.CurrentHealth ?? 0) < before)
            HitCount++;
        TargetsRemaining--;
    }
}
