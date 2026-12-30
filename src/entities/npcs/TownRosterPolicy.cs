using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Unified Town NPC &amp; Site-NPC multiplicity policy for bounded and infinite worlds:
/// <list type="bullet">
/// <item>Bounded worlds (<c>Small</c>/<c>Medium</c>/<c>Large</c>): strict vanilla cap of 1 instance per NPC type.</item>
/// <item>Infinite worlds (<c>Infinite</c>): supports multiple independent instances of every town NPC,
/// town pet/slime, and site-bound <c>OldMan</c> (each identified by a unique <see cref="Npc.NpcId"/>
/// such as <c>"Merchant"</c>, <c>"Merchant#2"</c>, or <c>"OldMan@Dungeon:1,-2"</c>).</item>
/// </list>
/// </summary>
public static class TownRosterPolicy
{
    /// <summary>Safety cap on simultaneous live instances per town NPC type in Infinite worlds.</summary>
    public const int InfiniteMaxInstancesPerType = 32;

    /// <summary>Minimum horizontal separation (meters) before an extra town NPC auto-arrives at a distant settlement.</summary>
    public const float DistantSettlementMinMeters = 72f;

    /// <summary>Whether the active world permits multiple simultaneous instances of <paramref name="typeId"/>.</summary>
    public static bool AllowsMultipleInstances(string typeId)
    {
        if (WorldPlan.IsBounded) return false;
        return !string.IsNullOrEmpty(typeId) && !BoundTownNpcSystem.IsBoundType(typeId);
    }

    /// <summary>Maximum live instances of a town/guardian NPC type permitted in the current world.</summary>
    public static int MaxInstancesPerType(string typeId) =>
        AllowsMultipleInstances(typeId) ? InfiniteMaxInstancesPerType : 1;

    /// <summary>Extract the base <c>TypeId</c> from an instance <c>NpcId</c> (e.g. <c>"Merchant#2"</c> -> <c>"Merchant"</c>).</summary>
    public static string ExtractBaseTypeId(string? npcIdOrType)
    {
        if (string.IsNullOrEmpty(npcIdOrType)) return string.Empty;
        int at = npcIdOrType.IndexOf('@');
        int hash = npcIdOrType.IndexOf('#');
        int cut = at >= 0 && hash >= 0 ? Math.Min(at, hash) : Math.Max(at, hash);
        return cut > 0 ? npcIdOrType[..cut] : npcIdOrType;
    }

    /// <summary>Canonical instance ID for a site-bound NPC (e.g. <c>"OldMan"</c> for primary Dungeon, <c>"OldMan@Dungeon:1,-2"</c> for outer Dungeons).</summary>
    public static string FormatSiteNpcId(string typeId, string? boundSiteKey)
    {
        if (string.IsNullOrEmpty(boundSiteKey) || boundSiteKey == WorldSiteRegistry.PrimaryDungeonSiteKey)
            return typeId;
        return $"{typeId}@{boundSiteKey}";
    }

    /// <summary>Count live non-dead instances of <paramref name="typeId"/> in the scene tree.</summary>
    public static int CountLiveInstances(SceneTree? tree, string typeId)
    {
        if (tree == null || string.IsNullOrEmpty(typeId)) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsDead &&
                !npc.IsQueuedForDeletion() && npc.TypeId == typeId)
                count++;
        }
        return count;
    }

    /// <summary>True if a live NPC of <paramref name="typeId"/> is already bound to <paramref name="siteKey"/>.</summary>
    public static bool HasSiteNpc(SceneTree? tree, string typeId, string siteKey)
    {
        if (tree == null || string.IsNullOrEmpty(typeId) || string.IsNullOrEmpty(siteKey)) return false;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead || npc.IsQueuedForDeletion())
                continue;
            if (npc.TypeId != typeId) continue;
            string effectiveSite = string.IsNullOrEmpty(npc.BoundSiteKey)
                ? WorldSiteRegistry.PrimaryDungeonSiteKey
                : npc.BoundSiteKey;
            if (effectiveSite == siteKey) return true;
        }
        return false;
    }

    /// <summary>Check whether spawning another instance of <paramref name="typeId"/> is allowed by policy.</summary>
    public static bool CanSpawnInstance(SceneTree? tree, string typeId, string? boundSiteKey = null)
    {
        if (string.IsNullOrEmpty(typeId)) return false;
        if (!string.IsNullOrEmpty(boundSiteKey) && HasSiteNpc(tree, typeId, boundSiteKey))
            return false;
        int live = CountLiveInstances(tree, typeId);
        return live < MaxInstancesPerType(typeId);
    }

    /// <summary>
    /// Allocate a deterministic, collision-free <see cref="Npc.NpcId"/> for a new instance:
    /// the first instance of any type always receives the bare <paramref name="typeId"/> for
    /// 100% compatibility with existing bounded-world saves and tests; subsequent instances
    /// receive <c>"{typeId}#2"</c>, <c>"{typeId}#3"</c>, or <c>"{typeId}@{boundSiteKey}"</c>.
    /// </summary>
    public static string AllocateNpcId(SceneTree? tree, string typeId, string? boundSiteKey = null)
    {
        if (!string.IsNullOrEmpty(boundSiteKey))
            return FormatSiteNpcId(typeId, boundSiteKey);

        var used = new HashSet<string>(StringComparer.Ordinal);
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("npc"))
            {
                if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion())
                {
                    string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
                    used.Add(key);
                }
            }
        }

        if (!used.Contains(typeId)) return typeId;
        for (int n = 2; n <= InfiniteMaxInstancesPerType + 64; n++)
        {
            string candidate = $"{typeId}#{n}";
            if (!used.Contains(candidate)) return candidate;
        }
        return $"{typeId}#{Guid.NewGuid():N}";
    }

    /// <summary>
    /// True if <paramref name="worldPos"/> is at least <paramref name="minSpacingMeters"/> away horizontally
    /// from every live instance of <paramref name="typeId"/> (used for multi-settlement arrivals in Infinite worlds).
    /// </summary>
    public static bool IsFarFromExistingInstances(SceneTree? tree, string typeId, Vector3 worldPos,
        float minSpacingMeters = DistantSettlementMinMeters)
    {
        if (tree == null) return true;
        float minSq = minSpacingMeters * minSpacingMeters;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead || npc.IsQueuedForDeletion())
                continue;
            if (npc.TypeId != typeId) continue;
            Vector3 anchor = npc.HasMovedIn && npc.HomePosition != Vector3.Zero ? npc.HomePosition : npc.GlobalPosition;
            float dx = anchor.X - worldPos.X;
            float dz = anchor.Z - worldPos.Z;
            if (dx * dx + dz * dz < minSq)
                return false;
        }
        return true;
    }
}
