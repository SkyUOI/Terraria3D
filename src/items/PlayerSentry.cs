using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla summon sentry: MoonlordTurretStaff's Lunar Portal (Projectile 641) or
/// RainbowCrystalStaff's Rainbow Crystal (Projectile 643). Sentries use dedicated
/// sentry slots (base 1 + Stardust Helmet's +1), not minion slots, attack nearby
/// enemies with Summon damage, and expire after vanilla's 36000-tick (10 minute)
/// projectile lifetime. In multiplayer the host simulates the authoritative sentry
/// (including attacks) and broadcasts spawn/attack/remove events to client mirrors.
/// </summary>
public partial class PlayerSentry : Node3D
{
    public const float TargetingRange = 24f;
    public const float PortalAttackInterval = 0.45f;
    public const float RainbowAttackInterval = 0.55f;
    /// <summary>Vanilla Projectile 641/643 spawn with timeLeft = 36000 ticks (600 s at 60 ticks/s).</summary>
    public const int VanillaLifetimeTicks = 36000;
    public const float VanillaLifetimeSeconds = VanillaLifetimeTicks / 60f;

    public Player? OwnerPlayer { get; set; }
    /// <summary>"LunarPortal" (Projectile_641) or "RainbowCrystal" (Projectile_643).</summary>
    public string SentryKind { get; set; } = "LunarPortal";
    public int BaseDamage { get; set; } = 100;
    public long NetId { get; set; }
    public long OwnerPeerId { get; set; } = 1;
    /// <summary>Client visual mirror: spawn/attack/remove events come from the host.</summary>
    public bool IsNetworkProxy { get; set; }
    public float RemainingLifetime { get; set; } = VanillaLifetimeSeconds;
    public int LifetimeTicksRemaining => Mathf.Max(0, Mathf.CeilToInt(RemainingLifetime * 60f));
    public int AttacksPerformed { get; private set; }
    public string ItemId => SentryKind == "RainbowCrystal" ? "RainbowCrystalStaff" : "MoonlordTurretStaff";

    private Hd2dSprite? _sprite;
    private float _attackCooldown = 0.15f;
    private float _clock;

    public override void _Ready()
    {
        AddToGroup("player_sentry");
        if (SentryKind == "RainbowCrystal")
        {
            _sprite = new Hd2dSprite
            {
                Name = "SentrySprite",
                SpriteName = "Projectile_643",
                TotalFrames = 8,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 8,
                AnimationFps = 20f,
                PixelWorldSize = 0.041f,
                BottomOffsetY = -50f * 0.041f * 0.5f,
                AlwaysAnimate = true,
            };
            AddChild(_sprite);
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.85f, 0.62f, 1.0f),
                LightEnergy = 2.3f,
                OmniRange = 7.5f,
                ShadowEnabled = false,
            });
        }
        else
        {
            _sprite = new Hd2dSprite
            {
                Name = "SentrySprite",
                SpriteName = "Projectile_641",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.040f,
                BottomOffsetY = -60f * 0.040f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.35f, 1.0f, 0.78f),
                LightEnergy = 2.4f,
                OmniRange = 8.0f,
                ShadowEnabled = false,
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsNetworkProxy && OwnerPlayer != null &&
            (!GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead))
        {
            Despawn();
            return;
        }
        float dt = (float)delta;
        RemainingLifetime -= dt;
        if (RemainingLifetime <= 0f)
        {
            Despawn();
            return;
        }
        _clock += dt;
        // Gentle hover bob around the placed position.
        if (_sprite != null)
            _sprite.Position = new Vector3(0f, Mathf.Sin(_clock * 2.4f) * 0.14f, 0f);

        if (IsNetworkProxy) return; // client visual mirror: attacks arrive via RPC
        if (_attackCooldown > 0f)
        {
            _attackCooldown -= dt;
            return;
        }
        var target = FindNearestHostile(this, OwnerPlayer, TargetingRange);
        if (target == null) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        if (SentryKind == "RainbowCrystal")
        {
            FireRainbowBolts(targetCenter, false);
            _attackCooldown = RainbowAttackInterval;
        }
        else
        {
            FirePortalLaser(targetCenter, false);
            _attackCooldown = PortalAttackInterval;
        }
        (GetTree()?.CurrentScene as Main)?.Network?.NotifyHostSentryAttack(this, targetCenter);
    }

    /// <summary>Play a host-broadcast attack as a visual-only mirror on a network proxy.</summary>
    public void PlayNetworkAttack(Vector3 targetCenter)
    {
        if (!IsNetworkProxy) return;
        if (SentryKind == "RainbowCrystal")
            FireRainbowBolts(targetCenter, true);
        else
            FirePortalLaser(targetCenter, true);
    }

    private void Despawn()
    {
        if (!IsNetworkProxy && NetId > 0)
            (GetTree()?.CurrentScene as Main)?.Network?.NotifyHostSentryRemoved(this);
        QueueFree();
    }

    private void FirePortalLaser(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 aim = targetCenter - GlobalPosition;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        // Start 60 degrees to one side so the beam sweeps across the target like
        // vanilla projectile 642's +-pi/3 arc over its 50-tick lifetime.
        Vector3 startDir = aim.Rotated(Vector3.Up, Mathf.DegToRad(-60f));
        if (Mathf.Abs(startDir.Dot(Vector3.Up)) > 0.98f)
            startDir = aim;
        var laser = new SentryLaser
        {
            Name = "SentryLaser",
            OwnerPlayer = OwnerPlayer,
            Damage = BaseDamage,
            VisualOnly = visualOnly,
            StartDirection = startDir,
            SweepRadians = Mathf.DegToRad(120f),
            Range = 19f,
            Lifetime = 0.8f,
            HitInterval = 0.2f,
            HitRadius = 0.9f,
            BeamColor = new Color(0.35f, 1.0f, 0.78f),
        };
        main.AddChild(laser);
        laser.GlobalPosition = GlobalPosition;
        AttacksPerformed++;
    }

    private void FireRainbowBolts(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        for (int i = 0; i < 3; i++)
        {
            Vector3 spread = new(
                (GD.Randf() - 0.5f) * 1.7f,
                (GD.Randf() - 0.5f) * 1.3f,
                (GD.Randf() - 0.5f) * 1.7f);
            var bolt = new RainbowCrystalBolt
            {
                Name = "RainbowCrystalBolt",
                OwnerPlayer = OwnerPlayer,
                Damage = BaseDamage,
                VisualOnly = visualOnly,
                StartPosition = GlobalPosition,
                TargetPosition = targetCenter + spread,
                TravelSeconds = 0.34f + i * 0.04f,
                ExplosionRadius = 2.2f,
                BoltColor = i switch
                {
                    0 => new Color(1.0f, 0.45f, 0.9f),
                    1 => new Color(0.4f, 0.95f, 1.0f),
                    _ => new Color(0.95f, 0.9f, 0.45f),
                },
            };
            main.AddChild(bolt);
            bolt.GlobalPosition = GlobalPosition;
        }
        AttacksPerformed++;
    }

    internal static Entity? FindNearestHostile(Node3D origin, Player? owner, float range)
    {
        var tree = origin.GetTree();
        if (tree == null) return null;
        Entity? best = null;
        float bestDistSq = range * range;
        foreach (string group in new[] { "boss", "enemy", "lunar_enemy", "boss_part", "boss_minion" })
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                float distSq = entity.GlobalPosition.DistanceSquaredTo(origin.GlobalPosition);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = entity;
                }
            }
        }
        return best;
    }

    internal static IEnumerable<Entity> EnumerateHostiles(Node3D origin, Player? owner)
    {
        var seen = new HashSet<ulong>();
        var tree = origin.GetTree();
        if (tree == null) yield break;
        foreach (string group in new[] { "boss", "enemy", "lunar_enemy", "boss_part", "boss_minion" })
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                if (seen.Add(entity.GetInstanceId()))
                    yield return entity;
            }
        }
    }
}
