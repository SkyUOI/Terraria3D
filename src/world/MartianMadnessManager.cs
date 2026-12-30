using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Martian Madness invasion engine (vanilla Main.StartInvasion(4) / Main.UpdateInvasion,
/// NPC.cs invasionType == 4 spawn pool and NPC 399 Martian Probe trigger).
/// </summary>
public partial class WorldEventManager
{
    public const int MartianInvasionBaseSize = 160;
    public const int MartianInvasionSizePerPlayer = 40;

    public bool MartianMadnessActive => ActiveInvasion == "MartianMadness";
    public int MartianInvasionSize { get; private set; }
    public int MartianInvasionSizeStart { get; private set; } = MartianInvasionBaseSize + MartianInvasionSizePerPlayer;
    public int MartianInvasionPointsSpent => Math.Max(0, MartianInvasionSizeStart - MartianInvasionSize);

    private float _martianSpawnTimer;
    private float _martianProbeTimer = 6f;

    /// <summary>Start Martian Madness (vanilla Main.StartInvasion(4) / NPC 399 probe trigger).</summary>
    public void StartMartianMadness()
    {
        if (MainScene?.Network?.IsClient == true || MartianMadnessActive) return;
        StartInvasion("MartianMadness");
    }

    // Vanilla Main.StartInvasion(4): invasionSize = 160 + 40 * active players.
    private int MartianActivePlayerCount()
    {
        int count = 1;
        var net = MainScene?.Network;
        if (net != null && net.SessionActive)
            count += Math.Max(0, net.ConnectedPeers.Count - 1);
        return Math.Max(1, count);
    }

    private void InitializeMartianMadness()
    {
        MartianInvasionSizeStart = Math.Max(1, MartianInvasionBaseSize + MartianInvasionSizePerPlayer * MartianActivePlayerCount());
        MartianInvasionSize = MartianInvasionSizeStart;
        InvasionProgress = 0;
        _martianSpawnTimer = 0.7f;
        LastInvasionLost = false;
    }

    private bool IsMartianSaucerAlive()
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead &&
                !boss.IsQueuedForDeletion() && boss.TypeId == "MartianSaucer")
                return true;
        return false;
    }

    /// <summary>
    /// Vanilla NPC.cs invasionType == 4 weighted spawn selection (rand45 / rand7 / rand5 /
    /// rand4 / rand20 branches). <paramref name="next"/> returns 0..max-1 like Random.Next.
    /// </summary>
    public static int ChooseMartianInvaderNpc(float progress, bool saucerAlive, bool walkerAlive, Func<int, int> next)
    {
        bool flag6 = progress >= 0.3f && !saucerAlive;
        if (next(45) == 0 && flag6)
            return 395;
        int num6 = next(7);
        if (num6 >= 6)
        {
            if (next(20) == 0 && flag6)
                return 395;
            int num7 = next(2);
            return num7 == 0 ? 390 : 386;
        }
        if (num6 >= 4)
        {
            int num8 = next(5);
            return num8 < 2 ? 382 : num8 >= 4 ? 388 : 381;
        }
        int num9 = next(4);
        if (num9 == 3)
        {
            if (!walkerAlive)
                return 520;
            num9 = next(3);
        }
        return num9 == 0 ? 385 : num9 == 1 ? 389 : 383;
    }

    private int RollMartianInvasionNpc()
    {
        float progress = (MartianInvasionSizeStart - MartianInvasionSize) / (float)Math.Max(1, MartianInvasionSizeStart);
        bool saucerAlive = IsMartianSaucerAlive();
        bool walkerAlive = CountAliveMartianEnemiesByNpc(520) > 0;
        return ChooseMartianInvaderNpc(progress, saucerAlive, walkerAlive,
            max => max <= 1 ? 0 : GD.RandRange(0, max - 1));
    }

    private int CountAliveMartianEnemies()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("martian_enemy"))
            if (node is MartianEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion())
                count++;
        return count;
    }

    private int CountAliveMartianEnemiesByNpc(int npcId)
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("martian_enemy"))
            if (node is MartianEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() && enemy.NpcId == npcId)
                count++;
        return count;
    }

    private int CountAliveMartianProbes()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("martian_probe"))
            if (node is MartianProbe probe && GodotObject.IsInstanceValid(probe) && !probe.IsDead &&
                !probe.IsQueuedForDeletion())
                count++;
        return count;
    }

    private void TickMartianMadness(float dt)
    {
        if (MainScene?.Network?.IsClient == true) return;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        _martianSpawnTimer -= dt;
        if (_martianSpawnTimer > 0f) return;
        _martianSpawnTimer = 1.15f;
        if (CountAliveMartianEnemies() >= 12) return;
        SpawnMartianInvasionEnemy(player.GlobalPosition);
    }

    private void SpawnMartianInvasionEnemy(Vector3 around)
    {
        var main = MainScene;
        if (main?.SpawnManager == null) return;
        int npcId = RollMartianInvasionNpc();
        if (npcId == 395)
        {
            Vector3 bossPos = around + new Vector3((float)GD.RandRange(-6.0, 6.0),
                (float)GD.RandRange(8.5, 11.5), (float)GD.RandRange(-6.0, 6.0));
            var boss = main.SpawnManager.SpawnBossAt("MartianSaucer", bossPos);
            if (boss != null)
            {
                boss.AddToGroup("martian_boss");
                InvasionEnemiesSpawned++;
            }
            return;
        }
        Vector3 spawnPos = MartianSpawnPoint(around, npcId);
        var enemy = MartianEnemy.Spawn(main, npcId, spawnPos);
        if (enemy != null)
            InvasionEnemiesSpawned++;
    }

    private static Vector3 MartianSpawnPoint(Vector3 around, int npcId)
    {
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float dist = (float)GD.RandRange(7.5f, 12.0f);
        bool flying = npcId == 388;
        return around + new Vector3(Mathf.Cos(angle) * dist,
            flying ? (float)GD.RandRange(3.6f, 5.6f) : 0.35f,
            Mathf.Sin(angle) * dist);
    }

    /// <summary>Vanilla NPC.checkDead invasion size decrement (NPC 387 = 0, 395 = 10, others = 1).</summary>
    public void NotifyMartianEnemyKilled(int npcId)
    {
        if (!MartianMadnessActive) return;
        int deduction = npcId switch
        {
            387 => 0,
            395 => 10,
            _ => 1,
        };
        if (deduction <= 0) return;
        ApplyMartianInvasionDeduction(deduction);
    }

    public void NotifyMartianSaucerKilled(Vector3? deathPosition = null)
    {
        if (!MartianMadnessActive) return;
        ApplyMartianInvasionDeduction(10);
    }

    private void ApplyMartianInvasionDeduction(int deduction)
    {
        if (!MartianMadnessActive || deduction <= 0) return;
        MartianInvasionSize = Math.Max(0, MartianInvasionSize - deduction);
        int start = Math.Max(1, MartianInvasionSizeStart);
        InvasionProgress = Mathf.Clamp((int)((start - MartianInvasionSize) * 100f / start), 0, 99);
        if (MartianInvasionSize <= 0)
        {
            InvasionProgress = 100;
            MainScene?.MarkMartianMadnessDefeated();
            CleanupMartianMadnessHostiles();
            AchievementManager.Unlock("TIN_FOIL_HATTER");
            // Main.InvasionWarning(ChatColors.BossOrEvent): "The martians have been defeated!"
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.42");
            LastInvasionLost = false;
            GD.Print("[Event] Martian Madness defeated!");
            ActiveInvasion = string.Empty;
        }
    }

    private void CleanupMartianMadnessHostiles()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("martian_enemy"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("martian_projectile"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("martian_probe"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("martian_boss"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsQueuedForDeletion() &&
                boss.TypeId == "MartianSaucer")
                boss.QueueFree();
        }
        foreach (Node node in tree.GetNodesInGroup("boss_part"))
        {
            if (node is BossPart part && GodotObject.IsInstanceValid(part) && !part.IsQueuedForDeletion() &&
                part.TypeId.StartsWith("MartianSaucer", StringComparison.Ordinal))
                part.QueueFree();
        }
    }

    // ===== Martian Probe (NPC 399) trigger, vanilla AI_080 =====

    private void TickMartianProbeSpawner(float dt)
    {
        var main = MainScene;
        if (main?.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(ActiveInvasion) || MoonEventActive) return;
        if (!main.IsBossDefeated("Golem")) return;
        if (main.Persistence?.IsHardmode != true) return;
        if (CountAliveMartianProbes() > 0) return;
        var player = main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        _martianProbeTimer -= dt;
        if (_martianProbeTimer > 0f) return;
        _martianProbeTimer = 5f;
        int denominator = main.IsMartianMadnessDefeated() ? 30 : 8;
        if (GD.RandRange(0, denominator - 1) == 0)
            TrySpawnMartianProbeInternal(player.GlobalPosition);
    }

    /// <summary>Attempt to spawn a Martian Probe near the player; exposed for tests/showcase.</summary>
    public MartianProbe? TrySpawnMartianProbe(bool ignoreChance = false)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        if (!string.IsNullOrEmpty(ActiveInvasion) || MoonEventActive) return null;
        if (!main.IsBossDefeated("Golem")) return null;
        if (CountAliveMartianProbes() > 0) return null;
        var player = main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return null;
        if (!ignoreChance)
        {
            int denominator = main.IsMartianMadnessDefeated() ? 30 : 8;
            if (GD.RandRange(0, denominator - 1) != 0) return null;
        }
        return TrySpawnMartianProbeInternal(player.GlobalPosition);
    }

    private MartianProbe? TrySpawnMartianProbeInternal(Vector3 around)
    {
        float side = GD.Randf() < 0.5f ? -1f : 1f;
        Vector3 pos = around + new Vector3(side * (float)GD.RandRange(5.0, 8.0),
            (float)GD.RandRange(6.5, 8.0), (float)GD.RandRange(-2.5, 2.5));
        return MartianProbe.Spawn(MainScene, pos);
    }

    /// <summary>Called by NPC 399 when it finishes its scan and ascends off-screen.</summary>
    public void NotifyMartianProbeAscended()
    {
        if (MainScene?.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(ActiveInvasion) || MoonEventActive) return;
        StartMartianMadness();
    }

    // ===== Persistence / snapshots / test helpers =====

    public MartianMadnessSaveData? CaptureMartianMadnessSave()
    {
        if (!MartianMadnessActive) return null;
        return new MartianMadnessSaveData
        {
            Active = true,
            Size = MartianInvasionSize,
            SizeStart = MartianInvasionSizeStart,
            SpawnTimer = _martianSpawnTimer,
        };
    }

    public bool RestoreMartianMadnessSave(MartianMadnessSaveData? data, Main main)
    {
        if (data == null || !data.Active || main == null) return false;
        MainScene ??= main;
        ActiveInvasion = "MartianMadness";
        MartianInvasionSizeStart = Math.Max(1, data.SizeStart > 0 ? data.SizeStart : MartianInvasionBaseSize + MartianInvasionSizePerPlayer);
        MartianInvasionSize = Mathf.Clamp(data.Size, 1, MartianInvasionSizeStart);
        InvasionProgress = Mathf.Clamp((int)((MartianInvasionSizeStart - MartianInvasionSize) * 100f / MartianInvasionSizeStart), 0, 99);
        _martianSpawnTimer = data.SpawnTimer > 0f ? Mathf.Clamp(data.SpawnTimer, 0.1f, 3.0f) : 0.5f;
        LastInvasionLost = false;
        GD.Print($"[Event] Resumed Martian Madness ({MartianInvasionSize}/{MartianInvasionSizeStart})");
        return true;
    }

    /// <summary>True when no Martian Madness invasion is active (nothing to save).</summary>
    public bool CaptureMartianSaveIsNullForTest() => CaptureMartianMadnessSave() == null;

    /// <summary>
    /// Regression helper: capture the active invasion, cancel it, then restore the saved
    /// size/start/spawn timer exactly like a world reload.
    /// </summary>
    public bool MartianSaveRoundTripForTest()
    {
        var data = CaptureMartianMadnessSave();
        if (data == null || !data.Active) return false;
        CancelInvasion();
        if (CaptureMartianMadnessSave() != null) return false;
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        return main != null && RestoreMartianMadnessSave(data, main);
    }

    private void SyncMartianNetworkState(string activeInvasion, int progressPercent)
    {
        if (activeInvasion == "MartianMadness")
        {
            if (MartianInvasionSizeStart <= 0)
                MartianInvasionSizeStart = MartianInvasionBaseSize + MartianInvasionSizePerPlayer;
            MartianInvasionSizeStart = Math.Max(1, MartianInvasionSizeStart);
            int p = Mathf.Clamp(progressPercent, 0, 100);
            MartianInvasionSize = Mathf.Clamp(
                (int)(MartianInvasionSizeStart * (100 - p) / 100.0), 0, MartianInvasionSizeStart);
        }
        else
        {
            MartianInvasionSizeStart = MartianInvasionBaseSize + MartianInvasionSizePerPlayer;
            MartianInvasionSize = 0;
        }
    }

    /// <summary>Deterministic spawn-pool roll for regression tests.</summary>
    public int RollMartianInvasionNpcForTest(int progressPercent, bool saucerAlive, bool walkerAlive, int seed)
    {
        var rng = new Random(seed);
        float progress = Mathf.Clamp(progressPercent, 0, 100) / 100f;
        return ChooseMartianInvaderNpc(progress, saucerAlive, walkerAlive, max => max <= 1 ? 0 : rng.Next(max));
    }

    public MartianEnemy? SpawnMartianEnemyForTest(int npcId, Vector3 worldPos) =>
        MartianEnemy.Spawn(MainScene, npcId, worldPos);

    /// <summary>Test helper: immediately run one invasion spawn roll near the player.</summary>
    public void SpawnMartianWaveForTest()
    {
        if (MainScene?.Player != null)
            SpawnMartianInvasionEnemy(MainScene.Player.GlobalPosition);
    }

    public Boss? SpawnMartianSaucerForTest(Vector3 worldPos)
    {
        var boss = MainScene?.SpawnManager?.SpawnBossAt("MartianSaucer", worldPos);
        if (boss != null)
            boss.AddToGroup("martian_boss");
        return boss;
    }

    public MartianProbe? SpawnMartianProbeForTest(Vector3 worldPos) =>
        MartianProbe.Spawn(MainScene, worldPos);
}
