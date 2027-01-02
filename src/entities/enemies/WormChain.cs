using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.SetDefaults / AI_006_Worms chain metadata for one worm family.
/// Segment counts and widths come from Terraria 1.4.6.2 NPC.cs; <see cref="VanillaSpeed"/>
/// and <see cref="VanillaAccel"/> are the AI_006 head steering constants (px/tick).
/// </summary>
public sealed record WormFamilyDefinition(
    string HeadType,
    string BodyType,
    string TailType,
    int MinBodies,
    int MaxBodies,
    float SpacingPx,
    float VanillaSpeed,
    float VanillaAccel,
    string[]? ExplicitTrailing = null);

/// <summary>
/// Multi-segment worm catalog (NPC AI_006_Worms). Vanilla spawns the full chain from
/// the head: <c>ai[2] = Main.rand.Next(...)</c> body segments plus a tail, except
/// Wyvern which uses a fixed 14-segment body/legs/wing/tail layout. The Hungry and
/// Phantasm Dragon are handled by their dedicated Wall of Flesh / Cultist systems.
/// </summary>
public static class WormChainCatalog
{
    public const float PixelWorldSize = 0.03125f;

    public static readonly WormFamilyDefinition[] Families =
    [
        // Devourer (NPC 7/8/9): ai[2] = rand.Next(8, 13) -> 8..12 bodies + tail.
        new("DevourerHead", "DevourerBody", "DevourerTail", 8, 12, 22f, 9f, 0.10f),
        // Giant Worm (NPC 10/11/12): rand.Next(4, 7) -> 4..6 bodies + tail.
        new("GiantWormHead", "GiantWormBody", "GiantWormTail", 4, 6, 14f, 6f, 0.05f),
        // Bone Serpent (NPC 39/40/41): rand.Next(14, 23) -> 14..22 bodies + tail.
        new("BoneSerpentHead", "BoneSerpentBody", "BoneSerpentTail", 14, 22, 22f, 9f, 0.10f),
        // Wyvern (NPC 87 head): fixed 14-segment trailing layout, 42 px link spacing.
        new("WyvernHead", "WyvernBody", "WyvernTail", 0, 0, 42f, 11f, 0.25f,
            ExplicitTrailing:
            [
                "WyvernBody", "WyvernLegs", "WyvernBody", "WyvernBody", "WyvernBody",
                "WyvernBody", "WyvernBody", "WyvernBody", "WyvernLegs", "WyvernBody",
                "WyvernBody", "WyvernBody2", "WyvernBody3", "WyvernTail",
            ]),
        // Digger (NPC 95/96/97): rand.Next(6, 12) -> 6..11 bodies + tail.
        new("DiggerHead", "DiggerBody", "DiggerTail", 6, 11, 22f, 5.5f, 0.045f),
        // World Feeder / Seeker (NPC 98/99/100): rand.Next(20, 26) -> 20..25 bodies + tail.
        new("SeekerHead", "SeekerBody", "SeekerTail", 20, 25, 22f, 8f, 0.07f),
        // Leech (NPC 117/118/119): rand.Next(3, 6) -> 3..5 bodies + tail.
        new("LeechHead", "LeechBody", "LeechTail", 3, 5, 14f, 8f, 0.07f),
        // Dune Splicer (NPC 510/511/512): rand.Next(12, 21) -> 12..20 bodies + tail.
        new("DuneSplicerHead", "DuneSplicerBody", "DuneSplicerTail", 12, 20, 34f, 10f, 0.25f),
        // Tomb Crawler (NPC 513/514/515): rand.Next(6, 10) -> 6..9 bodies + tail; 22-6=16 px spacing.
        new("TombCrawlerHead", "TombCrawlerBody", "TombCrawlerTail", 6, 9, 16f, 7f, 0.10f),
    ];

    private static readonly Dictionary<string, WormFamilyDefinition> ByHead = BuildByHead();
    private static readonly Dictionary<string, WormFamilyDefinition> BySegment = BuildBySegment();

    private static Dictionary<string, WormFamilyDefinition> BuildByHead()
    {
        var map = new Dictionary<string, WormFamilyDefinition>(StringComparer.Ordinal);
        foreach (var family in Families)
            map[family.HeadType] = family;
        return map;
    }

    private static Dictionary<string, WormFamilyDefinition> BuildBySegment()
    {
        var map = new Dictionary<string, WormFamilyDefinition>(StringComparer.Ordinal);
        foreach (var family in Families)
        {
            if (family.ExplicitTrailing != null)
            {
                foreach (string segmentType in family.ExplicitTrailing)
                    map[segmentType] = family;
            }
            else
            {
                map[family.BodyType] = family;
                map[family.TailType] = family;
            }
        }
        return map;
    }

    public static bool TryGetFamilyForHead(string? typeId, out WormFamilyDefinition definition)
    {
        if (!string.IsNullOrEmpty(typeId) && ByHead.TryGetValue(typeId, out var found))
        {
            definition = found;
            return true;
        }
        definition = null!;
        return false;
    }

    public static bool IsWormSegmentType(string? typeId) =>
        !string.IsNullOrEmpty(typeId) && BySegment.ContainsKey(typeId);

    /// <summary>Vanilla AI_006_Worms steering constants (px/tick, px/tick^2) after
    /// family and type-specific branches (NPC.cs 43772-43869).</summary>
    public readonly record struct WormHeadSteering(
        float SpeedPxPerTick, float AccelPxPerTickSq);

    public static WormHeadSteering ResolveHeadSteering(string headTypeId,
        bool targetDead, bool targetInSandstormZone, bool goodWorld,
        float? wallOfFleshLifeFraction)
    {
        if (!TryGetFamilyForHead(headTypeId, out var family))
            return new WormHeadSteering(8f, 0.07f);
        float speed = family.VanillaSpeed;
        float accel = family.VanillaAccel;
        if (headTypeId == "BoneSerpentHead" && goodWorld)
        {
            speed = 10f;
            accel = 0.12f;
        }
        if (headTypeId == "DuneSplicerHead")
        {
            if (!targetDead && targetInSandstormZone)
            {
                speed = 16f;
                accel = 0.35f;
            }
            else
            {
                speed = 10f;
                accel = 0.25f;
            }
        }
        if (headTypeId == "LeechHead" && wallOfFleshLifeFraction.HasValue)
        {
            float life = wallOfFleshLifeFraction.Value;
            if (life < 0.5f) { speed += 1f; accel += 0.1f; }
            if (life < 0.25f) { speed += 1f; accel += 0.1f; }
            if (life < 0.1f) { speed += 2f; accel += 0.1f; }
        }
        return new WormHeadSteering(speed, accel);
    }

    /// <summary>Build the trailing segment TypeIds spawned behind the head in vanilla order.</summary>
    public static List<string> BuildTrailingSequence(WormFamilyDefinition definition)
    {
        var sequence = new List<string>();
        if (definition.ExplicitTrailing != null)
        {
            sequence.AddRange(definition.ExplicitTrailing);
            return sequence;
        }
        int bodyCount = definition.MinBodies >= definition.MaxBodies
            ? definition.MinBodies
            : GD.RandRange(definition.MinBodies, definition.MaxBodies);
        // Vanilla special-seed count adjustments in AI_006_Worms spawn block.
        if (definition.HeadType == "DevourerHead" && Terraria3D.WorldPlan.RemixWorld)
            bodyCount *= 2;
        if (definition.HeadType == "BoneSerpentHead" && Terraria3D.WorldPlan.GetGoodWorld)
        {
            bodyCount += 3;
            if (Terraria3D.WorldPlan.RemixWorld)
                bodyCount += 4;
        }
        for (int i = 0; i < bodyCount; i++)
            sequence.Add(definition.BodyType);
        sequence.Add(definition.TailType);
        return sequence;
    }
}

/// <summary>
/// Runtime state for one live worm chain. Every trailing segment is a real
/// <see cref="Enemy"/> sharing registry stats, sprites and contact hitboxes; the
/// chain follows vanilla AI_006 link-point math (each segment snaps to its
/// predecessor at the family's vanilla pixel width). Killing any segment kills the
/// whole worm (vanilla regular worms propagate death along ai[0]/ai[1]); the head
/// carries kill credit, banner credit, bestiary and loot so segments never duplicate drops.
/// </summary>
public sealed class WormChain
{
    private readonly Enemy _head;
    private readonly WormFamilyDefinition _definition;
    private readonly List<Enemy> _segments = [];
    private bool _initialized;
    private bool _destroying;

    public Enemy Head => _head;
    public WormFamilyDefinition Definition => _definition;
    public int TrailingCount => _segments.Count;
    public int TotalSegmentCount => _segments.Count + 1;
    public float SpacingWorld => _definition.SpacingPx * WormChainCatalog.PixelWorldSize;
    public IReadOnlyList<Enemy> Segments => _segments;
    public bool IsDestroying => _destroying;

    public WormChain(Enemy head, WormFamilyDefinition definition)
    {
        _head = head;
        _definition = definition;
    }

    /// <summary>
    /// Create all trailing segments behind the head using the head's SpawnManager.
    /// Called deferred from Enemy._Ready so adding children to the entity container is safe.
    /// </summary>
    public bool Initialize()
    {
        if (_initialized) return true;
        var main = _head.Player?.MainScene;
        var spawner = main?.SpawnManager;
        if (spawner == null || main?.Network?.IsClient == true) return false;

        Vector3 headPos = _head.GlobalPosition;
        Vector3 forward = Vector3.Forward;
        if (_head.Player != null && GodotObject.IsInstanceValid(_head.Player))
        {
            Vector3 toPlayer = _head.Player.GlobalPosition + Vector3.Up * 0.8f - headPos;
            if (toPlayer.LengthSquared() > 0.01f)
                forward = toPlayer.Normalized();
        }
        Vector3 trailDirection = -forward;
        float spacing = SpacingWorld;
        var sequence = WormChainCatalog.BuildTrailingSequence(_definition);
        Enemy previous = _head;
        for (int i = 0; i < sequence.Count; i++)
        {
            Vector3 segmentPos = headPos + trailDirection * (spacing * (i + 1));
            var segment = spawner.SpawnWormSegment(sequence[i], segmentPos, this, previous);
            if (segment == null) break;
            _segments.Add(segment);
            previous = segment;
        }
        _initialized = _segments.Count > 0;
        return _initialized;
    }

    /// <summary>Vanilla AI_006 segment follow: snap each segment to its predecessor at link distance.</summary>
    public void UpdateFollow()
    {
        if (!_initialized || _destroying) return;
        if (!GodotObject.IsInstanceValid(_head)) return;
        float spacing = SpacingWorld;
        Vector3 previousPos = _head.GlobalPosition;
        foreach (var segment in _segments)
        {
            if (!GodotObject.IsInstanceValid(segment)) continue;
            Vector3 toPrevious = previousPos - segment.GlobalPosition;
            float distance = toPrevious.Length();
            if (distance > 0.0001f)
                segment.GlobalPosition += toPrevious * ((distance - spacing) / distance);
            previousPos = segment.GlobalPosition;
        }
    }

    /// <summary>Any segment death propagates along the whole chain, like vanilla regular worms.</summary>
    public void OnMemberDied(Enemy member)
    {
        if (_destroying) return;
        _destroying = true;
        if (!ReferenceEquals(member, _head) &&
            GodotObject.IsInstanceValid(_head) && !_head.IsDead)
        {
            _head.InheritBannerCreditFrom(member);
            _head.Health?.Kill();
        }
        foreach (var segment in _segments)
        {
            if (ReferenceEquals(segment, member)) continue;
            if (!GodotObject.IsInstanceValid(segment) || segment.IsDead) continue;
            segment.Health?.Kill();
        }
    }

    /// <summary>When any chain node is removed externally, tear down the rest without death rewards.</summary>
    public void OnMemberExitTree(Enemy member)
    {
        if (_destroying) return;
        _destroying = true;
        if (!ReferenceEquals(member, _head) &&
            GodotObject.IsInstanceValid(_head) && !_head.IsQueuedForDeletion())
            _head.QueueFree();
        foreach (var segment in _segments)
        {
            if (ReferenceEquals(segment, member)) continue;
            if (GodotObject.IsInstanceValid(segment) && !segment.IsQueuedForDeletion())
                segment.QueueFree();
        }
    }
}
