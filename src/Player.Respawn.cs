using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 player death/respawn timer lifecycle (Player.cs:32220-32345).
/// </summary>
public partial class Player
{
    public bool IsDead { get; private set; }
    public float RespawnTimerSeconds { get; private set; }
    public float RespawnTimerTotalSeconds { get; private set; }
    public float DeadElapsedSeconds { get; private set; }
    public bool LastDeathWasBossFight { get; private set; }
    public bool LastDeathWasPvp { get; private set; }

    /// <summary>Vanilla Player.AnyBossHindersRespawnTime (Player.cs:32335-32344).</summary>
    public bool AnyBossHindersRespawnTime()
    {
        if (!IsInsideTree())
            return false;

        var tree = GetTree();
        if (tree == null)
            return false;

        const float maxDistMeters = 4000f * AggroSystem.PixelWorldSize; // 125m
        var rawBosses = tree.GetNodesInGroup("boss");
        var bosses = new List<Node>(rawBosses.Count);
        foreach (var node in rawBosses)
            bosses.Add(node);

        foreach (var node in bosses)
        {
            if (node is not Entity boss || !GodotObject.IsInstanceValid(boss) ||
                boss.IsQueuedForDeletion() || boss.IsDead)
                continue;
            if (boss.TypeId == "MartianSaucer" || BossCatalog.IsCelestialPillar(boss.TypeId))
                continue;
            if (GlobalPosition.DistanceTo(boss.GlobalPosition) < maxDistMeters ||
                HasBossInteractionInTracker(boss))
                return true;
        }

        return false;
    }

    /// <summary>Vanilla Player.GetRespawnTime (Player.cs:32306-32333) with server overrides.</summary>
    public float ComputeRespawnSeconds(
        bool pvp,
        bool? forceMultiplayer = null,
        int? forceActivePlayerCount = null)
    {
        bool bossPresent = !pvp && AnyBossHindersRespawnTime();
        if (_main != null)
        {
            if (bossPresent && _main.CustomBossRespawnSeconds >= 0f)
                return Mathf.Clamp(_main.CustomBossRespawnSeconds, 0f, 60f);
            if (!bossPresent && _main.CustomRespawnSeconds >= 0f)
                return Mathf.Clamp(_main.CustomRespawnSeconds, 0f, 60f);
        }

        int ticks = 600;
        bool isMp = forceMultiplayer ?? (_main?.Network?.SessionActive == true);
        bool bossHinders = isMp && bossPresent;
        if (bossHinders)
            ticks += 600;

        string difficulty = _main?.WorldDifficulty ?? "Classic";
        if (difficulty is "Expert" or "Master" or "Legendary")
            ticks = (int)(ticks * 1.5);

        int activePlayers = forceActivePlayerCount ??
            (1 + (_main?.Network?.GetRemotePlayerAvatars()?.Count() ?? 0));
        if (bossHinders && WorldPlan.GetGoodWorld && isMp && activePlayers >= 2)
            ticks *= 2;

        ticks = Math.Clamp(ticks, 0, 3600);
        return ticks / 60f;
    }

    /// <summary>GDScript-callable wrapper for ComputeRespawnSeconds (avoids nullable value-type parameters).</summary>
    public float ComputeRespawnSecondsForTest(bool pvp, bool forceMultiplayer, int forceActivePlayerCount) =>
        ComputeRespawnSeconds(pvp, forceMultiplayer, forceActivePlayerCount);

    /// <summary>Vanilla Player.AllowsRespawnTimerSkip (Player.cs:32220-32275).</summary>
    public bool AllowsRespawnTimerSkip()
    {
        if (!IsDead || IsGhost || LastDeathWasPvp || DeadElapsedSeconds < 90f / 60f)
            return false;
        if (AnyBossHindersRespawnTime())
            return false;

        var events = _main?.WorldEvents;
        if (events != null && (events.MoonEventActive || events.ActiveInvasion == "OldOnesArmy"))
            return false;

        if (NearAnyNpcsThatBlockRespawn(events?.ActiveInvasion ?? string.Empty))
            return false;

        return true;
    }

    /// <summary>Vanilla Player.SkipRespawnTime (Player.cs:32270-32273).</summary>
    public void SkipRespawnTime()
    {
        if (!IsDead)
            return;
        RespawnTimerSeconds = MathF.Min(RespawnTimerSeconds, 1f / 60f);
        if (RespawnTimerSeconds <= 0f)
            CompleteRespawn();
    }

    public void ClampActiveRespawnTimer(float maxSeconds)
    {
        if (!IsDead)
            return;
        float clamped = MathF.Max(0f, maxSeconds);
        if (RespawnTimerSeconds > clamped)
            RespawnTimerSeconds = clamped;
        if (RespawnTimerSeconds <= 0f)
            CompleteRespawn();
    }

    public void CompleteRespawnForTest() => CompleteRespawn();

    public void AdvanceRespawnTimerForTest(float seconds) => TickRespawnTimer(seconds);

    private void TickRespawnTimer(float delta)
    {
        if (!IsDead)
            return;
        float dt = MathF.Max(0f, delta);
        DeadElapsedSeconds += dt;
        RespawnTimerSeconds = MathF.Max(0f, RespawnTimerSeconds - dt);
        if (RespawnTimerSeconds <= 0f)
            CompleteRespawn();
    }

    private void CompleteRespawn()
    {
        if (!IsDead)
            return;
        Health = EffectiveMaxHealth;
        Mana = EffectiveMaxMana;
        _invincibilityTimer = InvincibilityTime * 2f;
        IsDead = false;
        RespawnTimerSeconds = 0f;
        RespawnTimerTotalSeconds = 0f;
        DeadElapsedSeconds = 0f;
        PostDeathAggroGraceTimer = AggroSystem.PostDeathGraceSeconds;
        if (PlayerModel != null)
            PlayerModel.Visible = ThirdPersonView;
        UpdateHeldItemVisual(0f);
        if (!TryApplyBedSpawnPoint())
        {
            PrepareSpawn();
            StartRunning();
        }
    }

    private static bool HasBossInteractionInTracker(Entity boss)
    {
        foreach (var attempt in BossDamageTracker.ActiveAttempts())
        {
            if (attempt.Finished || attempt.Credits.Count == 0)
                continue;
            if (string.Equals(attempt.GroupId, boss.TypeId, StringComparison.Ordinal))
                return true;
            if (attempt.GroupId == "TheTwins" && boss.TypeId is "Retinazer" or "Spazmatism")
                return true;
        }
        return false;
    }

    private bool NearAnyNpcsThatBlockRespawn(string activeInvasion)
    {
        if (!IsInsideTree())
            return false;
        var tree = GetTree();
        if (tree == null)
            return false;

        int activeInvasionGroup = activeInvasion switch
        {
            "GoblinArmy" => 1,
            "FrostLegion" => 2,
            "PirateInvasion" => 3,
            "MartianMadness" => 4,
            _ => 0,
        };

        const float blockRadiusMeters = 60f;
        foreach (string groupName in new[] { "enemy", "boss" })
        {
            var raw = tree.GetNodesInGroup(groupName);
            foreach (var node in raw)
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsQueuedForDeletion() || entity.IsDead)
                    continue;
                if (GlobalPosition.DistanceTo(entity.GlobalPosition) > blockRadiusMeters)
                    continue;
                if (!VanillaNpcIdMap.TryGet(entity.TypeId, out int npcId))
                    continue;
                if (IsDangerThatPreventsOtherDangers(npcId))
                    return true;
                if (activeInvasionGroup > 0 && GetNpcInvasionGroup(npcId) == activeInvasionGroup)
                    return true;
            }
        }
        return false;
    }

    /// <summary>Vanilla NPCID.Sets.DangerThatPreventsOtherDangers (NPCID.cs:5359).</summary>
    private static bool IsDangerThatPreventsOtherDangers(int npcId) =>
        npcId is 517 or 422 or 507 or 493 or 399 or 13 or 14 or 15;

    /// <summary>Vanilla NPC.GetNPCInvasionGroup (NPC.cs:65276).</summary>
    private static int GetNpcInvasionGroup(int npcId) => npcId switch
    {
        26 or 27 or 28 or 29 or 111 or 471 or 472 => 1, // Goblin Army
        143 or 144 or 145 => 2,                         // Frost Legion
        212 or 213 or 214 or 215 or 216 or 252 or 491 or 492 or 662 => 3, // Pirate Invasion
        381 or 382 or 383 or 384 or 385 or 386 or 387 or 388 or 389 or 390 or 391 or 392 or 393 or 394 or 395 or 520 => 4, // Martian Madness
        _ => 0,
    };
}
