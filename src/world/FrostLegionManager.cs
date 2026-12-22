using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.world;

/// <summary>
/// Frost Legion invasion engine (vanilla Main.StartInvasion(2), Main.UpdateInvasion
/// type 2, NPC.cs invasionType == 2 spawn pool and NPC 143-145 AI_038).
/// </summary>
public partial class WorldEventManager
{
    // Vanilla Main.StartInvasion(2): invasionSize = 80 + 40 * active players.
    public const int FrostLegionInvasionBaseSize = 80;
    public const int FrostLegionInvasionSizePerPlayer = 40;
    public const int FrostLegionEnemyCap = 12;

    public bool FrostLegionActive => ActiveInvasion == "FrostLegion";
    public int FrostLegionInvasionSize { get; private set; }
    public int FrostLegionInvasionSizeStart { get; private set; } =
        FrostLegionInvasionBaseSize + FrostLegionInvasionSizePerPlayer;
    public int FrostLegionPointsSpent => Math.Max(0, FrostLegionInvasionSizeStart - FrostLegionInvasionSize);

    private float _frostLegionSpawnTimer;

    /// <summary>Start the Frost Legion (vanilla Snow Globe item 602 / Main.StartInvasion(2)).</summary>
    public void StartFrostLegion()
    {
        if (MainScene?.Network?.IsClient == true || FrostLegionActive) return;
        StartInvasion("FrostLegion");
    }

    private int FrostLegionActivePlayerCount()
    {
        int count = 1;
        var net = MainScene?.Network;
        if (net != null && net.SessionActive)
            count += Math.Max(0, net.ConnectedPeers.Count - 1);
        return Math.Max(1, count);
    }

    private void InitializeFrostLegion()
    {
        FrostLegionInvasionSizeStart = Math.Max(1,
            FrostLegionInvasionBaseSize + FrostLegionInvasionSizePerPlayer * FrostLegionActivePlayerCount());
        FrostLegionInvasionSize = FrostLegionInvasionSizeStart;
        InvasionSizeStart = FrostLegionInvasionSizeStart;
        InvasionSize = FrostLegionInvasionSize;
        InvasionProgress = 0;
        _frostLegionSpawnTimer = 0.7f;
        LastInvasionLost = false;
    }

    /// <summary>
    /// Vanilla NPC.cs invasionType == 2 spawn pool:
    /// rand.Next(7) == 0 -> NPC 145 Snow Balla, else rand.Next(3) == 0 -> NPC 143 Snowman Gangsta,
    /// otherwise NPC 144 Mister Stabby. <paramref name="next"/> returns 0..max-1.
    /// </summary>
    public static int ChooseFrostInvasionNpc(Func<int, int> next)
    {
        if (next(7) == 0) return 145;
        if (next(3) == 0) return 143;
        return 144;
    }

    /// <summary>Deterministic spawn-pool selection for regression tests (independent rand.Next calls).</summary>
    public static int SelectFrostInvasionSpawn(int roll7, int roll3) =>
        roll7 == 0 ? 145 : roll3 == 0 ? 143 : 144;

    private int RollFrostInvasionNpc() =>
        ChooseFrostInvasionNpc(max => max <= 1 ? 0 : GD.RandRange(0, max - 1));

    /// <summary>Deterministic spawn-pool roll using a seeded vanilla rand.Next(max) sequence.</summary>
    public int RollFrostInvasionNpcForTest(int seed)
    {
        var rng = new Random(seed);
        return ChooseFrostInvasionNpc(max => max <= 1 ? 0 : rng.Next(max));
    }

    private int CountAliveFrostEnemies()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("frost_enemy"))
            if (node is FrostLegionEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion())
                count++;
        return count;
    }

    private void TickFrostLegion(float dt)
    {
        if (MainScene?.Network?.IsClient == true) return;
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        _frostLegionSpawnTimer -= dt;
        if (_frostLegionSpawnTimer > 0f) return;
        _frostLegionSpawnTimer = 1.15f;
        if (CountAliveFrostEnemies() >= FrostLegionEnemyCap) return;
        SpawnFrostInvasionEnemy(player.GlobalPosition);
    }

    private void SpawnFrostInvasionEnemy(Vector3 around)
    {
        var main = MainScene;
        if (main?.SpawnManager == null) return;
        int npcId = RollFrostInvasionNpc();
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float dist = (float)GD.RandRange(7.5f, 12.0f);
        Vector3 spawnPos = around + new Vector3(Mathf.Cos(angle) * dist, 0.35f, Mathf.Sin(angle) * dist);
        var enemy = FrostLegionEnemy.Spawn(main, npcId, spawnPos);
        if (enemy != null)
            InvasionEnemiesSpawned++;
    }

    /// <summary>
    /// Vanilla NPC.checkDead invasion size decrement for group 2: NPC 143/144/145
    /// each reduce invasionSize by 1 (no special multi-point deductions).
    /// </summary>
    public int FrostLegionKillWeight(string typeId) => typeId switch
    {
        "SnowmanGangsta" or "MisterStabby" or "SnowBalla" => 1,
        _ => 0,
    };

    public void NotifyFrostEnemyKilled(int npcId)
    {
        if (!FrostLegionActive) return;
        if (npcId is 143 or 144 or 145)
            ApplyFrostLegionDeduction(1);
    }

    private void ApplyFrostLegionDeduction(int deduction)
    {
        if (!FrostLegionActive || deduction <= 0) return;
        FrostLegionInvasionSize = Math.Max(0, FrostLegionInvasionSize - deduction);
        InvasionSize = FrostLegionInvasionSize;
        if (FrostLegionInvasionSize <= 0)
        {
            InvasionProgress = 100;
            AdvanceInvasion(100);
            return;
        }
        int start = Math.Max(1, FrostLegionInvasionSizeStart);
        InvasionProgress = Mathf.Clamp(
            (int)((start - FrostLegionInvasionSize) * 100.0 / start), 0, 99);
    }

    private void CleanupFrostLegionHostiles()
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("frost_enemy"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("frost_projectile"))
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion()) node.QueueFree();
    }

    // ===== Persistence / snapshots / test helpers =====

    public FrostLegionSaveData? CaptureFrostLegionSave()
    {
        if (!FrostLegionActive) return null;
        return new FrostLegionSaveData
        {
            Active = true,
            Size = FrostLegionInvasionSize,
            SizeStart = FrostLegionInvasionSizeStart,
            SpawnTimer = _frostLegionSpawnTimer,
        };
    }

    public bool RestoreFrostLegionSave(FrostLegionSaveData? data, Main main)
    {
        if (data == null || !data.Active || main == null) return false;
        MainScene ??= main;
        ActiveInvasion = "FrostLegion";
        FrostLegionInvasionSizeStart = Math.Max(1,
            data.SizeStart > 0 ? data.SizeStart : FrostLegionInvasionBaseSize + FrostLegionInvasionSizePerPlayer);
        FrostLegionInvasionSize = Mathf.Clamp(data.Size, 1, FrostLegionInvasionSizeStart);
        InvasionSizeStart = FrostLegionInvasionSizeStart;
        InvasionSize = FrostLegionInvasionSize;
        InvasionProgress = Mathf.Clamp(
            (int)((FrostLegionInvasionSizeStart - FrostLegionInvasionSize) * 100f / FrostLegionInvasionSizeStart),
            0, 99);
        _frostLegionSpawnTimer = data.SpawnTimer > 0f ? Mathf.Clamp(data.SpawnTimer, 0.1f, 3.0f) : 0.5f;
        LastInvasionLost = false;
        GD.Print($"[Event] Resumed Frost Legion ({FrostLegionInvasionSize}/{FrostLegionInvasionSizeStart})");
        return true;
    }

    public bool CaptureFrostSaveIsNullForTest() => CaptureFrostLegionSave() == null;

    public bool FrostSaveRoundTripForTest()
    {
        var data = CaptureFrostLegionSave();
        if (data == null || !data.Active) return false;
        CancelInvasion();
        if (CaptureFrostLegionSave() != null) return false;
        var main = MainScene ?? GetTree()?.CurrentScene as Main;
        return main != null && RestoreFrostLegionSave(data, main);
    }

    private void SyncFrostLegionNetworkState(string activeInvasion, int progressPercent)
    {
        if (activeInvasion == "FrostLegion")
        {
            if (FrostLegionInvasionSizeStart <= 0)
                FrostLegionInvasionSizeStart = FrostLegionInvasionBaseSize + FrostLegionInvasionSizePerPlayer;
            FrostLegionInvasionSizeStart = Math.Max(1, FrostLegionInvasionSizeStart);
            int p = Mathf.Clamp(progressPercent, 0, 100);
            FrostLegionInvasionSize = Mathf.Clamp(
                (int)(FrostLegionInvasionSizeStart * (100 - p) / 100.0), 0, FrostLegionInvasionSizeStart);
            InvasionSizeStart = FrostLegionInvasionSizeStart;
            InvasionSize = FrostLegionInvasionSize;
        }
        else
        {
            FrostLegionInvasionSizeStart = FrostLegionInvasionBaseSize + FrostLegionInvasionSizePerPlayer;
            FrostLegionInvasionSize = 0;
        }
    }

    public FrostLegionEnemy? SpawnFrostEnemyForTest(int npcId, Vector3 worldPos) =>
        FrostLegionEnemy.Spawn(MainScene, npcId, worldPos);

    /// <summary>Test helper: immediately run one invasion spawn roll near the player.</summary>
    public void SpawnFrostWaveForTest()
    {
        if (MainScene?.Player != null)
            SpawnFrostInvasionEnemy(MainScene.Player.GlobalPosition);
    }
}
