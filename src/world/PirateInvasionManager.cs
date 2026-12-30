using System;
using Godot;
using Terraria3D.achievements;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Pirate Invasion engine (vanilla Main.StartInvasion(3), NPC.cs invasionType == 3 spawn
/// pool, Pirate Captain / Flying Dutchman boss rules and Pirate Map item 1315 trigger).
/// </summary>
public partial class WorldEventManager
{
    // Vanilla StartInvasion(3): invasionSize = (80 + 40*players) + (40 + 20*players).
    public const int PirateInvasionBaseSize = 120;
    public const int PirateInvasionSizePerPlayer = 60;

    public bool PirateInvasionActive => ActiveInvasion == "PirateInvasion";
    public int PirateInvasionSize { get; private set; }
    public int PirateInvasionSizeStart { get; private set; } = PirateInvasionBaseSize + PirateInvasionSizePerPlayer;
    public int PirateInvasionPointsSpent => Math.Max(0, PirateInvasionSizeStart - PirateInvasionSize);

    private float _pirateSpawnTimer;

    public void StartPirateInvasion()
    {
        if (MainScene?.Network?.IsClient == true || PirateInvasionActive) return;
        StartInvasion("PirateInvasion");
    }

    private int PirateActivePlayerCount()
    {
        int count = 1;
        var net = MainScene?.Network;
        if (net != null && net.SessionActive)
            count += Math.Max(0, net.ConnectedPeers.Count - 1);
        return Math.Max(1, count);
    }

    private void InitializePirateInvasion()
    {
        PirateInvasionSizeStart = Math.Max(1, PirateInvasionBaseSize + PirateInvasionSizePerPlayer * PirateActivePlayerCount());
        PirateInvasionSize = PirateInvasionSizeStart;
        InvasionProgress = 0;
        _pirateSpawnTimer = 0.7f;
        LastInvasionLost = false;
    }

    private bool IsPirateShipAlive()
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsDead &&
                !boss.IsQueuedForDeletion() && boss.TypeId == "PirateShip")
                return true;
        return false;
    }

    /// <summary>
    /// Vanilla NPC.cs invasionType == 3 pooled spawn selection. <paramref name="next"/>
    /// returns 0..max-1, matching Main.rand.Next(max).
    /// </summary>
    public static int ChoosePirateInvaderNpc(int size, int sizeStart, bool shipAlive, bool captainAlive, Func<int, int> next)
    {
        if (size < sizeStart / 2 && next(20) == 0 && !shipAlive)
            return 491;
        if (next(30) == 0 && !captainAlive)
            return 216;
        if (next(11) == 0)
            return 215;
        if (next(9) == 0)
            return 252;
        if (next(7) == 0)
            return 214;
        if (next(3) == 0)
            return 213;
        return 212;
    }

    private int RollPirateInvasionNpc()
    {
        bool shipAlive = IsPirateShipAlive();
        bool captainAlive = CountAlivePirateEnemiesByNpc(216) > 0;
        return ChoosePirateInvaderNpc(PirateInvasionSize, PirateInvasionSizeStart, shipAlive, captainAlive,
            max => max <= 1 ? 0 : GD.RandRange(0, max - 1));
    }

    private int CountAlivePirateEnemies()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("pirate_enemy"))
            if (node is PirateEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion())
                count++;
        return count;
    }

    private int CountAlivePirateEnemiesByNpc(int npcId)
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("pirate_enemy"))
            if (node is PirateEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() && enemy.NpcId == npcId)
                count++;
        return count;
    }

    private void TickPirateInvasion(float dt)
    {
        if (MainScene?.Network?.IsClient == true) return;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        _pirateSpawnTimer -= dt;
        if (_pirateSpawnTimer > 0f) return;
        _pirateSpawnTimer = 1.15f;
        if (CountAlivePirateEnemies() >= 12) return;
        SpawnPirateInvasionEnemy(player.GlobalPosition);
    }

    private void SpawnPirateInvasionEnemy(Vector3 around)
    {
        var main = MainScene;
        if (main?.SpawnManager == null) return;
        int npcId = RollPirateInvasionNpc();
        if (npcId == 491)
        {
            Vector3 shipPos = around + new Vector3((float)GD.RandRange(-5.0, 5.0),
                (float)GD.RandRange(8.5, 10.5), (float)GD.RandRange(-7.0, -3.0));
            var boss = main.SpawnManager.SpawnBossAt("PirateShip", shipPos);
            if (boss != null)
            {
                boss.AddToGroup("pirate_boss");
                InvasionEnemiesSpawned++;
            }
            return;
        }
        Vector3 spawnPos = PirateSpawnPoint(around, npcId);
        var enemy = PirateEnemy.Spawn(main, npcId, spawnPos);
        if (enemy != null)
            InvasionEnemiesSpawned++;
    }

    private static Vector3 PirateSpawnPoint(Vector3 around, int npcId)
    {
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float dist = (float)GD.RandRange(7.5f, 12.0f);
        bool flying = npcId == 252;
        return around + new Vector3(Mathf.Cos(angle) * dist,
            flying ? (float)GD.RandRange(2.5f, 4.0f) : 0.35f,
            Mathf.Sin(angle) * dist);
    }

    /// <summary>
    /// Vanilla NPC.checkDead invasion size decrement for group 3: Pirate Captain (216) = 5,
    /// Flying Dutchman (491) = 10, all other pirates/cannons/parrot/curse = 1.
    /// </summary>
    public void NotifyPirateEnemyKilled(int npcId)
    {
        if (!PirateInvasionActive) return;
        int deduction = npcId switch
        {
            216 => 5,
            491 => 10,
            _ => 1,
        };
        ApplyPirateInvasionDeduction(deduction);
    }

    public void NotifyPirateShipKilled(Vector3? deathPosition = null)
    {
        if (!PirateInvasionActive) return;
        ApplyPirateInvasionDeduction(10);
    }

    private void ApplyPirateInvasionDeduction(int deduction)
    {
        if (!PirateInvasionActive || deduction <= 0) return;
        PirateInvasionSize = Math.Max(0, PirateInvasionSize - deduction);
        int start = Math.Max(1, PirateInvasionSizeStart);
        InvasionProgress = Mathf.Clamp((int)((start - PirateInvasionSize) * 100f / start), 0, 99);
        if (PirateInvasionSize <= 0)
        {
            InvasionProgress = 100;
            MainScene?.MarkPirateInvasionDefeated();
            CleanupPirateInvasionHostiles();
            AchievementManager.Unlock("WALK_THE_PLANK");
            // Main.InvasionWarning(ChatColors.BossOrEvent): "The pirates have been defeated!"
            VanillaChat.SayBossOrEvent(MainScene, "Legacy.LegacyMisc.24");
            LastInvasionLost = false;
            GD.Print("[Event] Pirate Invasion defeated!");
            ActiveInvasion = string.Empty;
        }
    }

    private void CleanupPirateInvasionHostiles()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("pirate_enemy"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("pirate_projectile"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("pirate_boss"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsQueuedForDeletion() &&
                boss.TypeId == "PirateShip")
                boss.QueueFree();
        }
        foreach (Node node in tree.GetNodesInGroup("boss_part"))
        {
            if (node is BossPart part && GodotObject.IsInstanceValid(part) && !part.IsQueuedForDeletion() &&
                part.TypeId.StartsWith("PirateShip", StringComparison.Ordinal))
                part.QueueFree();
        }
    }

    // ===== Persistence / snapshots / test helpers =====

    public PirateInvasionSaveData? CapturePirateInvasionSave()
    {
        if (!PirateInvasionActive) return null;
        return new PirateInvasionSaveData
        {
            Active = true,
            Size = PirateInvasionSize,
            SizeStart = PirateInvasionSizeStart,
            SpawnTimer = _pirateSpawnTimer,
        };
    }

    public bool RestorePirateInvasionSave(PirateInvasionSaveData? data, Main main)
    {
        if (data == null || !data.Active || main == null) return false;
        MainScene ??= main;
        ActiveInvasion = "PirateInvasion";
        PirateInvasionSizeStart = Math.Max(1, data.SizeStart > 0 ? data.SizeStart : PirateInvasionBaseSize + PirateInvasionSizePerPlayer);
        PirateInvasionSize = Mathf.Clamp(data.Size, 1, PirateInvasionSizeStart);
        InvasionProgress = Mathf.Clamp((int)((PirateInvasionSizeStart - PirateInvasionSize) * 100f / PirateInvasionSizeStart), 0, 99);
        _pirateSpawnTimer = data.SpawnTimer > 0f ? Mathf.Clamp(data.SpawnTimer, 0.1f, 3.0f) : 0.5f;
        LastInvasionLost = false;
        GD.Print($"[Event] Resumed Pirate Invasion ({PirateInvasionSize}/{PirateInvasionSizeStart})");
        return true;
    }

    public bool CapturePirateSaveIsNullForTest() => CapturePirateInvasionSave() == null;

    public bool PirateSaveRoundTripForTest()
    {
        var data = CapturePirateInvasionSave();
        if (data == null || !data.Active) return false;
        CancelInvasion();
        if (CapturePirateInvasionSave() != null) return false;
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        return main != null && RestorePirateInvasionSave(data, main);
    }

    private void SyncPirateNetworkState(string activeInvasion, int progressPercent)
    {
        if (activeInvasion == "PirateInvasion")
        {
            if (PirateInvasionSizeStart <= 0)
                PirateInvasionSizeStart = PirateInvasionBaseSize + PirateInvasionSizePerPlayer;
            PirateInvasionSizeStart = Math.Max(1, PirateInvasionSizeStart);
            int p = Mathf.Clamp(progressPercent, 0, 100);
            PirateInvasionSize = Mathf.Clamp(
                (int)(PirateInvasionSizeStart * (100 - p) / 100.0), 0, PirateInvasionSizeStart);
        }
        else
        {
            PirateInvasionSizeStart = PirateInvasionBaseSize + PirateInvasionSizePerPlayer;
            PirateInvasionSize = 0;
        }
    }

    /// <summary>Deterministic spawn-pool roll for regression tests.</summary>
    public int RollPirateInvasionNpcForTest(int size, int sizeStart, bool shipAlive, bool captainAlive, int seed)
    {
        var rng = new Random(seed);
        return ChoosePirateInvaderNpc(size, Math.Max(1, sizeStart), shipAlive, captainAlive,
            max => max <= 1 ? 0 : rng.Next(max));
    }

    public PirateEnemy? SpawnPirateEnemyForTest(int npcId, Vector3 worldPos) =>
        PirateEnemy.Spawn(MainScene, npcId, worldPos);

    /// <summary>Test helper: immediately run one invasion spawn roll near the player.</summary>
    public void SpawnPirateWaveForTest()
    {
        if (MainScene?.Player != null)
            SpawnPirateInvasionEnemy(MainScene.Player.GlobalPosition);
    }

    public Boss? SpawnPirateShipForTest(Vector3 worldPos)
    {
        var boss = MainScene?.SpawnManager?.SpawnBossAt("PirateShip", worldPos);
        if (boss != null)
            boss.AddToGroup("pirate_boss");
        return boss;
    }
}
