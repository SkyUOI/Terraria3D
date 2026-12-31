using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Harpy Charm active effect (Items 6166 Harpy Charm,
/// 6180 Seraph Necklace, 6181 Phoenix Quiver):
/// Player.Update_HarpyCharm / HarpyCharmEffect scans owned aiStyle-1 arrows
/// between 400 and 1200 px from the player, picks the closest with an enemy
/// within 1600 px line of sight, and applies one HarpyCharm mark on a 90-tick
/// cooldown (72 ticks with Seraph Necklace). Projectile.AI_001 then steers the
/// marked arrow toward the target, accelerating speeds below 12 px/update by
/// 1.05x, until an NPC is hit or LOS is lost.
/// Implemented as a lazy per-arrow tick hook so Player.cs remains untouched.
/// </summary>
public partial class Player
{
    public const int HarpyCharmItemId = 6166;
    public const int SeraphNecklaceItemId = 6180;
    public const int PhoenixQuiverItemId = 6181;
    public const int HarpyCharmCooldownTicks = 90;
    public const int SeraphNecklaceHarpyCharmCooldownTicks = 72;
    public const int HarpyCharmTimeLeftCapUpdates = 300;
    public const float HarpyCharmMinArrowDistancePx = 400f;
    public const float HarpyCharmMaxArrowDistancePx = 1200f;
    public const float HarpyCharmTargetRangePx = 1600f;
    public const float HarpyCharmMinSpeedPxPerUpdate = 12f;
    public const float HarpyCharmSpeedAcceleration = 1.05f;

    private long _harpyCharmReadyFrame = long.MinValue / 2;
    private PhysicsRayQueryParameters3D? _harpyCharmLosQuery;
    private readonly Godot.Collections.Array<Rid> _harpyCharmExcludeRids = new();

    public int HarpyCharmProcs { get; private set; }
    public int LastHarpyCharmItemId { get; private set; }
    public bool HasHarpyCharmAccessory => Equipment.HasHarpyCharmAccessory;
    public int AggroReduction => Equipment.AggroReduction;

    public int HarpyCharmCurrentCooldownTicks => Equipment.HasSeraphNecklace
        ? SeraphNecklaceHarpyCharmCooldownTicks
        : HarpyCharmCooldownTicks;

    /// <summary>Remaining 60 Hz cooldown ticks before the next HarpyCharm scan can proc.</summary>
    public int HarpyCharmCooldownRemainingTicks
    {
        get
        {
            long remaining = _harpyCharmReadyFrame - (long)Engine.GetPhysicsFrames() - 1;
            return remaining > 0 ? (int)remaining : 0;
        }
    }

    public void ResetHarpyCharmCooldownForTest() => _harpyCharmReadyFrame = long.MinValue / 2;

    public void SetHarpyCharmCooldownForTest(int remainingTicks)
    {
        _harpyCharmReadyFrame = remainingTicks <= 0
            ? long.MinValue / 2
            : (long)Engine.GetPhysicsFrames() + remainingTicks + 1;
    }

    public static Color HarpyCharmParticleColor(int itemId) => itemId switch
    {
        PhoenixQuiverItemId => new Color(1f, 0.55f, 0.15f),
        SeraphNecklaceItemId => new Color(1f, 0.9f, 0.5f),
        _ => new Color(0.85f, 0.95f, 1f),
    };

    /// <summary>
    /// Lazy Player.Update_HarpyCharm equivalent called once per physics frame by
    /// arrow projectiles; returns true when this call applied a new mark.
    /// </summary>
    public bool TryApplyHarpyCharmProc()
    {
        if (!Equipment.HasHarpyCharmAccessory) return false;
        long frame = (long)Engine.GetPhysicsFrames();
        if (frame < _harpyCharmReadyFrame) return false;
        if (GetTree() == null || _main == null) return false;

        const float worldPerPixel = SpecialArrowCatalog.WorldUnitsPerPixel;
        float minDistance = HarpyCharmMinArrowDistancePx * worldPerPixel; // 12.5u
        float maxDistance = HarpyCharmMaxArrowDistancePx * worldPerPixel; // 37.5u
        SpecialArrowProjectile? bestSpecial = null;
        ArrowProjectile? bestLegacy = null;
        MagicProjectile? bestMagic = null;
        Entity? bestTarget = null;
        Vector3 bestPosition = GlobalPosition;
        float bestDistance = float.MaxValue;

        foreach (Node node in GetTree().GetNodesInGroup("special_arrow_projectile"))
        {
            if (node is not SpecialArrowProjectile arrow ||
                arrow.OwnerPlayer != this || !arrow.HarpyCharmEligible ||
                arrow.HarpyCharmed || arrow.Finished || arrow.IsQueuedForDeletion())
                continue;
            float distance = GlobalPosition.DistanceTo(arrow.GlobalPosition);
            if (distance < minDistance || distance > maxDistance || distance >= bestDistance)
                continue;
            Entity? target = FindHarpyCharmTarget(arrow.GlobalPosition);
            if (target == null) continue;
            bestDistance = distance;
            bestSpecial = arrow;
            bestLegacy = null;
            bestMagic = null;
            bestTarget = target;
            bestPosition = arrow.GlobalPosition;
        }

        // MagicProjectile 710 (Aerial Bane + split shards) is arrow=true aiStyle1 too.
        foreach (Node node in GetTree().GetNodesInGroup("magic_projectile"))
        {
            if (node is not MagicProjectile magic ||
                magic.OwnerPlayer != this || !magic.HarpyCharmEligible ||
                magic.HarpyCharmed || magic.Finished || magic.IsQueuedForDeletion())
                continue;
            float distance = GlobalPosition.DistanceTo(magic.GlobalPosition);
            if (distance < minDistance || distance > maxDistance || distance >= bestDistance)
                continue;
            Entity? target = FindHarpyCharmTarget(magic.GlobalPosition);
            if (target == null) continue;
            bestDistance = distance;
            bestSpecial = null;
            bestLegacy = null;
            bestMagic = magic;
            bestTarget = target;
            bestPosition = magic.GlobalPosition;
        }

        // Legacy dedicated bow arrows (Tsunami/Eventide outer/DD2) also use
        // Projectile.aiStyle 1 arrow=true in vanilla.
        foreach (Node node in GetTree().GetNodesInGroup("arrow_projectile"))
        {
            if (node is not ArrowProjectile arrow ||
                arrow.OwnerPlayer != this || arrow.HarpyCharmed ||
                arrow.IsQueuedForDeletion())
                continue;
            float distance = GlobalPosition.DistanceTo(arrow.GlobalPosition);
            if (distance < minDistance || distance > maxDistance || distance >= bestDistance)
                continue;
            Entity? target = FindHarpyCharmTarget(arrow.GlobalPosition);
            if (target == null) continue;
            bestDistance = distance;
            bestSpecial = null;
            bestLegacy = arrow;
            bestMagic = null;
            bestTarget = target;
            bestPosition = arrow.GlobalPosition;
        }

        if (bestTarget == null) return false;

        int itemId = Equipment.HasPhoenixQuiver
            ? PhoenixQuiverItemId
            : Equipment.HasSeraphNecklace
                ? SeraphNecklaceItemId
                : HarpyCharmItemId;
        if (bestSpecial != null)
            bestSpecial.ApplyHarpyCharm(bestTarget, itemId);
        else if (bestMagic != null)
            bestMagic.ApplyHarpyCharm(bestTarget, itemId);
        else
            bestLegacy!.ApplyHarpyCharm(bestTarget, itemId);

        int cooldownTicks = Equipment.HasSeraphNecklace
            ? SeraphNecklaceHarpyCharmCooldownTicks
            : HarpyCharmCooldownTicks;
        _harpyCharmReadyFrame = frame + cooldownTicks + 1;
        HarpyCharmProcs++;
        LastHarpyCharmItemId = itemId;
        SpawnHarpyCharmBurst(bestPosition, itemId);
        return true;
    }

    /// <summary>Vanilla Projectile.FindTargetWithLineOfSight(1600) used by HarpyCharm.</summary>
    public Entity? FindHarpyCharmTarget(Vector3 origin)
    {
        if (GetTree() == null) return null;
        float maxRange = HarpyCharmTargetRangePx * SpecialArrowCatalog.WorldUnitsPerPixel;
        Entity? best = null;
        float bestDistance = maxRange;
        foreach (var candidate in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            float distance = origin.DistanceTo(center);
            if (distance >= bestDistance || distance <= 0.001f) continue;
            if (!HarpyCharmHasLineOfSight(origin, center)) continue;
            bestDistance = distance;
            best = candidate;
        }
        return best;
    }

    private bool HarpyCharmHasLineOfSight(Vector3 origin, Vector3 targetCenter)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return true;
        _harpyCharmLosQuery ??= new PhysicsRayQueryParameters3D { CollisionMask = 1 };
        _harpyCharmExcludeRids.Clear();
        _harpyCharmExcludeRids.Add(GetRid());
        _harpyCharmLosQuery.From = origin;
        _harpyCharmLosQuery.To = targetCenter;
        _harpyCharmLosQuery.Exclude = _harpyCharmExcludeRids;
        var hit = space.IntersectRay(_harpyCharmLosQuery);
        if (hit.Count == 0) return true;
        // Vanilla FindTargetWithLineOfSight only tests solid tiles: another
        // creature along the line does not block, solid world geometry does.
        return hit["collider"].AsGodotObject() is Entity;
    }

    private void SpawnHarpyCharmBurst(Vector3 position, int itemId)
    {
        if (_main == null) return;
        DeerclopsDustBurst.Spawn(_main, position, 8,
            HarpyCharmParticleColor(itemId), 2.0f, 0.45f, 0.45f, 0.075f,
            "harpy_charm_dust");
    }

    /// <summary>Test/showcase helper: spawn one Aerial Bane Projectile_710 MagicProjectile.</summary>
    public MagicProjectile SpawnHarpyCharmArrow710ForTest(Vector3 position, Vector3 velocity,
        int pierceRemaining)
    {
        var arrow = new MagicProjectile
        {
            Name = "HarpyCharmArrow710Test",
            Position = position,
            Velocity = velocity,
            Damage = 38,
            CritChance = 0,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            SpriteName = "Projectile_710",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            LifeSeconds = 5.0f,
            CollisionRadius = 0.5f,
            PierceRemaining = Math.Max(1, pierceRemaining),
            GravityScale = 0f,
            BoltColor = new Color(1f, 0.78f, 0.45f),
            TriggersPhantasmEcho = true,
        };
        _main!.AddChild(arrow);
        arrow.GlobalPosition = position;
        return arrow;
    }
}
