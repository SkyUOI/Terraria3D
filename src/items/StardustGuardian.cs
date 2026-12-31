using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Stardust armor set bonus guardian (vanilla projectile 623): follows the player,
/// seeks hostile targets and performs damage-30 punches with knockback 10. Uses the
/// authentic 19-frame Projectile_623 sprite sheet.
/// </summary>
public partial class StardustGuardian : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int PunchCount { get; private set; }
    public const int PunchDamage = 30;
    public const float PunchKnockback = 10f;

    private Hd2dSprite? _sprite;
    private float _clock;
    private float _cooldown;
    private float _punchTimer;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("stardust_guardian");
        _sprite = new Hd2dSprite
        {
            Name = "GuardianSprite",
            SpriteName = "Projectile_623",
            TotalFrames = 19,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = 0.020f,
            BottomOffsetY = -92f * 0.020f * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        // Animation is driven explicitly by this node (idle frames 0-14, punch 12-18).
        _sprite.SetProcess(false);
        _sprite.ShowFrame(0);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            QueueFree();
            return;
        }

        float dt = (float)delta;
        _clock += dt;
        if (_cooldown > 0f) _cooldown -= dt;
        if (_punchTimer > 0f) _punchTimer -= dt;

        Entity? target = FindNearestHostile(18f);
        Vector3 desired;
        if (target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 fromPlayer = targetCenter - OwnerPlayer.GlobalPosition;
            Vector3 side = fromPlayer.LengthSquared() > 0.01f ? fromPlayer.Normalized() : Vector3.Forward;
            desired = targetCenter - side * 1.55f;
            float distance = GlobalPosition.DistanceTo(targetCenter);
            if (distance <= 2.25f && _cooldown <= 0f)
            {
                _cooldown = 0.5f;
                _punchTimer = 0.35f;
                PunchCount++;
                Vector3 dir = targetCenter - GlobalPosition;
                dir = dir.LengthSquared() > 0.001f ? dir.Normalized() : side;
                target.TakeDamage(OwnerPlayer.ComputeSummonDamage(PunchDamage), dir,
                    PunchKnockback + OwnerPlayer.MinionKnockbackBonus, DamageType.Summon,
                    crit: false, rollDamageVariance: true);
            }
        }
        else
        {
            desired = OwnerPlayer.GlobalPosition + new Vector3(
                -1.7f,
                0.95f + Mathf.Sin(_clock * 2.2f) * 0.16f,
                0.85f);
        }
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 6.5f, 0f, 1f));

        if (_sprite != null)
        {
            if (_punchTimer > 0f)
            {
                float progress = 1f - Mathf.Clamp(_punchTimer / 0.35f, 0f, 1f);
                int frame = 12 + Mathf.Min(6, (int)(progress * 7f));
                _sprite.ShowFrame(frame);
            }
            else
            {
                _sprite.ShowFrame((int)(_clock * 6.5f) % 15);
            }
        }
    }

    private Entity? FindNearestHostile(float range)
    {
        var tree = GetTree();
        if (tree == null) return null;
        Entity? best = null;
        float bestDist = range;
        foreach (string group in new[] { "boss", "enemy", "lunar_enemy", "boss_part" })
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                float d = entity.GlobalPosition.DistanceTo(OwnerPlayer.GlobalPosition);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = entity;
                }
            }
        }
        return best;
    }
}
