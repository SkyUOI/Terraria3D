using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.net;

namespace Terraria3D.entities;

/// <summary>
/// Result of a vanilla-weighted aggro target query across local and remote players.
/// </summary>
public readonly record struct AggroTarget(
    bool Found,
    Player? LocalPlayer,
    RemotePlayerAvatar? RemotePlayer,
    Vector3 Position,
    float RealDistanceMeters,
    float AdjustedDistancePx,
    int TargetAggro,
    bool IsUsingItem,
    bool NoAggroForNpc,
    bool ShouldFaceTarget);

/// <summary>
/// Core vanilla 1.4.6.2 aggro scoring, Royal Gel pacification, stealth facing suppression,
/// and player-death notification routing.
/// </summary>
public static class AggroSystem
{
    public const float PixelWorldSize = Constants.BlockSize / 16f;
    public const float RoyalGelPenaltyPx = 1000f;
    public const float StealthFaceSuppressExtraPx = 800f;
    public const float MinStealthAggroRangeMeters = 2.0f;
    public const float PostDeathGraceSeconds = 1.5f;

    /// <summary>
    /// Strict vanilla Royal Gel NPC pacification list (Player.cs:11744-11766).
    /// Explicitly excludes King Slime (50), Spiked Slime (535), Queen Slime (657),
    /// Queen Slime minions (658-660), and Hoppin' Jack (304).
    /// </summary>
    public static bool IsRoyalGelPacified(string? typeId)
    {
        if (string.IsNullOrEmpty(typeId))
            return false;

        if (typeId is "KingSlime" or "SlimeSpiked" or "QueenSlime" or
            "QueenSlimeMinionBlue" or "QueenSlimeMinionPink" or "QueenSlimeMinionPurple" or
            "HoppinJack")
            return false;

        if (VanillaNpcIdMap.TryGet(typeId, out int npcId))
        {
            return npcId is
                1 or -3 or -4 or       // Type 1: BlueSlime, GreenSlime (-3), Pinky (-4)
                16 or                  // MotherSlime
                59 or                  // LavaSlime
                71 or                  // DungeonSlime
                81 or                  // CorruptSlime
                121 or -2 or           // Slimer (121), Slimer2 (-2)
                122 or                 // Gastropod (vanilla Player.cs:11752 npcTypeNoAggro[122] = true)
                138 or                 // IlluminantSlime
                141 or                 // ToxicSludge
                147 or                 // IceSlime
                183 or                 // Crimslime
                184 or                 // SpikedIceSlime
                204 or                 // SpikedJungleSlime
                225 or                 // UmbrellaSlime
                244 or                 // RainbowSlime
                302 or                 // SlimeMasked
                333 or 334 or 335 or 336 or // SlimeRibbonWhite/Yellow/Green/Red
                537 or                 // SandSlime
                667 or                 // GoldenSlime
                676;                   // ShimmerSlime
        }

        // Fallback for Type 1 / negative netID slime variants absent from VanillaNpcIdMap.
        return typeId is "BlueSlime" or "GreenSlime" or "Pinky" or "PurpleSlime" or
            "RedSlime" or "YellowSlime" or "BlackSlime" or "BabySlime" or
            "JungleSlime" or "Slimer2";
    }

    public static bool CanTargetPlayer(Player? player, Entity? searcher = null)
    {
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsQueuedForDeletion())
            return false;
        if (player.IsDead || player.IsGhost || !player.Enable)
            return false;

        bool isBoss = searcher != null && GodotObject.IsInstanceValid(searcher) && searcher.IsInGroup("boss");
        if (!isBoss && player.PostDeathAggroGraceTimer > 0f)
            return false;

        return true;
    }

    public static AggroTarget SearchForTarget(
        Entity searcher,
        float maxRangeMeters = float.MaxValue,
        bool isBoss = false,
        bool hasOldTarget = false,
        bool hasDirection = true)
    {
        if (searcher == null || !GodotObject.IsInstanceValid(searcher))
            return default;

        Main? main = (searcher.IsInsideTree() ? searcher.GetTree()?.CurrentScene as Main : null)
            ?? searcher.Player?.MainScene;

        AggroTarget best = default;
        float bestScorePx = float.MaxValue;
        Vector3 searcherPos = searcher.GlobalPosition;
        bool effectiveIsBoss = isBoss || searcher.IsInGroup("boss");

        Player? localCandidate = main?.Player;
        if (localCandidate == null || !GodotObject.IsInstanceValid(localCandidate))
            localCandidate = searcher.Player;

        if (localCandidate != null && GodotObject.IsInstanceValid(localCandidate) &&
            !localCandidate.IsQueuedForDeletion() &&
            !localCandidate.IsDead && !localCandidate.IsGhost && localCandidate.Enable &&
            (effectiveIsBoss || localCandidate.PostDeathAggroGraceTimer <= 0f))
        {
            float distMeters = searcherPos.DistanceTo(localCandidate.GlobalPosition);
            if (distMeters <= maxRangeMeters)
            {
                float distPx = distMeters / PixelWorldSize;
                int aggro = localCandidate.EffectiveAggro;
                bool noAggro = localCandidate.HasNoAggroForNpc(searcher.TypeId);
                bool isUsingItem = localCandidate.IsUsingItemForAggro;
                float scorePx = distPx - aggro + (noAggro && hasDirection ? RoyalGelPenaltyPx : 0f);
                if (!best.Found || scorePx < bestScorePx)
                {
                    bool shouldFace = ComputeShouldFaceTarget(
                        isDead: false,
                        noAggroForNpc: noAggro,
                        hasDirection: hasDirection,
                        isBoss: effectiveIsBoss,
                        targetAggro: aggro,
                        isUsingItem: isUsingItem,
                        hasOldTarget: hasOldTarget,
                        distPx: distPx);
                    bestScorePx = scorePx;
                    best = new AggroTarget(
                        Found: true,
                        LocalPlayer: localCandidate,
                        RemotePlayer: null,
                        Position: localCandidate.GlobalPosition,
                        RealDistanceMeters: distMeters,
                        AdjustedDistancePx: scorePx,
                        TargetAggro: aggro,
                        IsUsingItem: isUsingItem,
                        NoAggroForNpc: noAggro,
                        ShouldFaceTarget: shouldFace);
                }
            }
        }

        var remotes = main?.Network?.GetRemotePlayerAvatars();
        if (remotes != null)
        {
            foreach (var remote in remotes)
            {
                if (remote == null || !GodotObject.IsInstanceValid(remote) || remote.IsQueuedForDeletion())
                    continue;
                if (remote.SyncedIsDead)
                    continue;

                float distMeters = searcherPos.DistanceTo(remote.GlobalPosition);
                if (distMeters > maxRangeMeters)
                    continue;

                float distPx = distMeters / PixelWorldSize;
                int aggro = remote.SyncedAggro;
                bool isUsingItem = remote.SyncedIsUsingItem;
                bool noAggro = remote.SyncedHasRoyalGel && IsRoyalGelPacified(searcher.TypeId);
                float scorePx = distPx - aggro + (noAggro && hasDirection ? RoyalGelPenaltyPx : 0f);
                if (!best.Found || scorePx < bestScorePx)
                {
                    bool shouldFace = ComputeShouldFaceTarget(
                        isDead: false,
                        noAggroForNpc: noAggro,
                        hasDirection: hasDirection,
                        isBoss: effectiveIsBoss,
                        targetAggro: aggro,
                        isUsingItem: isUsingItem,
                        hasOldTarget: hasOldTarget,
                        distPx: distPx);
                    bestScorePx = scorePx;
                    best = new AggroTarget(
                        Found: true,
                        LocalPlayer: null,
                        RemotePlayer: remote,
                        Position: remote.GlobalPosition,
                        RealDistanceMeters: distMeters,
                        AdjustedDistancePx: scorePx,
                        TargetAggro: aggro,
                        IsUsingItem: isUsingItem,
                        NoAggroForNpc: noAggro,
                        ShouldFaceTarget: shouldFace);
                }
            }
        }

        return best;
    }

    public static float ComputeEffectiveAggroRange(
        float baseRangeMeters,
        int playerAggro,
        bool noAggroForNpc,
        bool isBoss = false)
    {
        if (baseRangeMeters <= 0f)
            return 0f;
        if (isBoss)
            return baseRangeMeters;
        if (noAggroForNpc)
            return 0f;
        if (baseRangeMeters >= float.MaxValue * 0.5f)
            return baseRangeMeters;

        return MathF.Max(MinStealthAggroRangeMeters, baseRangeMeters + playerAggro * PixelWorldSize);
    }

    public static bool AnyAlivePlayerExists(Main? main, Player? excludeLocal = null, long excludeRemotePeerId = 0)
    {
        if (main == null || !GodotObject.IsInstanceValid(main))
            return false;

        var local = main.Player;
        if (local != null && GodotObject.IsInstanceValid(local) && !local.IsQueuedForDeletion() &&
            local != excludeLocal && !local.IsDead && !local.IsGhost && local.Enable)
            return true;

        var remotes = main.Network?.GetRemotePlayerAvatars();
        if (remotes != null)
        {
            foreach (var remote in remotes)
            {
                if (remote == null || !GodotObject.IsInstanceValid(remote) || remote.IsQueuedForDeletion())
                    continue;
                if (excludeRemotePeerId != 0 && remote.PeerId == excludeRemotePeerId)
                    continue;
                if (!remote.SyncedIsDead)
                    return true;
            }
        }

        return false;
    }

    public static void NotifyPlayerDied(Main? main, Player deadPlayer)
    {
        SceneTree? tree = (main != null && GodotObject.IsInstanceValid(main) && main.IsInsideTree() ? main.GetTree() : null)
            ?? (deadPlayer != null && GodotObject.IsInstanceValid(deadPlayer) && deadPlayer.IsInsideTree() ? deadPlayer.GetTree() : null);
        if (tree == null)
            return;

        bool anyAlive = AnyAlivePlayerExists(main, excludeLocal: deadPlayer);
        NotifyEntityGroupLocalDeath(tree, "boss", deadPlayer, anyAlive);
        NotifyEntityGroupLocalDeath(tree, "enemy", deadPlayer, anyAlive);
        NotifyEntityGroupLocalDeath(tree, "boss_minion", deadPlayer, anyAlive);

        var projectiles = SnapshotGroup(tree, "hostile_projectile");
        foreach (var node in projectiles)
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
                continue;
            if (node.HasMethod("OnTargetPlayerDied"))
                node.Call("OnTargetPlayerDied", deadPlayer);
        }
    }

    public static void NotifyRemotePlayerDied(Main? main, long peerId)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree())
            return;

        var tree = main.GetTree();
        if (tree == null)
            return;

        bool anyAlive = AnyAlivePlayerExists(main, excludeRemotePeerId: peerId);
        NotifyEntityGroupRemoteDeath(tree, "boss", peerId, anyAlive);
        NotifyEntityGroupRemoteDeath(tree, "enemy", peerId, anyAlive);
        NotifyEntityGroupRemoteDeath(tree, "boss_minion", peerId, anyAlive);
    }

    /// <summary>Vanilla NPC.cs:64666-64678, 64764-64791 facing suppression rule.</summary>
    private static bool ComputeShouldFaceTarget(
        bool isDead,
        bool noAggroForNpc,
        bool hasDirection,
        bool isBoss,
        int targetAggro,
        bool isUsingItem,
        bool hasOldTarget,
        float distPx)
    {
        if (isDead)
            return false;
        if (noAggroForNpc && hasDirection)
            return false;
        if (!isBoss && targetAggro < 0 && !isUsingItem &&
            (hasOldTarget || distPx > StealthFaceSuppressExtraPx + 32f))
            return false;
        return true;
    }

    private static List<Node> SnapshotGroup(SceneTree tree, string groupName)
    {
        var raw = tree.GetNodesInGroup(groupName);
        var snapshot = new List<Node>(raw.Count);
        foreach (var node in raw)
            snapshot.Add(node);
        return snapshot;
    }

    private static void NotifyEntityGroupLocalDeath(SceneTree tree, string groupName, Player deadPlayer, bool anyAlive)
    {
        var snapshot = SnapshotGroup(tree, groupName);
        foreach (var node in snapshot)
        {
            if (node is Entity entity && GodotObject.IsInstanceValid(entity) && !entity.IsQueuedForDeletion())
                entity.OnTargetPlayerDied(deadPlayer, anyAlive);
        }
    }

    private static void NotifyEntityGroupRemoteDeath(SceneTree tree, string groupName, long peerId, bool anyAlive)
    {
        var snapshot = SnapshotGroup(tree, groupName);
        foreach (var node in snapshot)
        {
            if (node is Entity entity && GodotObject.IsInstanceValid(entity) && !entity.IsQueuedForDeletion())
                entity.OnRemotePlayerDied(peerId, anyAlive);
        }
    }
}
