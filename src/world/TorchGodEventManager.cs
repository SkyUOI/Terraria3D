using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 Torch God minigame (Player.TryRecalculatingTorchLuck / TorchAttack /
/// AI_184_BadTorchLuck):
/// - Triggers underground when &gt;100 lit torches are within 40 tiles, the player has not
///   unlocked biome torches, has no Torch God's Favor (5043) in inventory and cooldown is 0.
/// - Every 21 ticks picks a random lit torch within 100 tiles (max 400), extinguishes it and
///   fires hostile projectile 949 (40 * HostileProjectileDamageMultiplier damage) toward the
///   player; Torch God's Favor drops after &gt;=95 attacks once all 200 attacks finish / no torches remain.
/// - RelightTorches restores every extinguished torch and sets the 3600-tick (60 s) cooldown.
/// </summary>
public partial class TorchGodEventManager : Node3D
{
    public const int TriggerTorchThreshold = 100;
    public const int TriggerScanRadiusTiles = 40;
    public const int AttackScanRadiusTiles = 100;
    public const int MaxAttackTorchPool = 400;
    public const int MaxTorchAttacks = 200;
    public const int FavorDropAttackThreshold = 95;
    public const int CooldownTicks = 3600;
    public const int AttackIntervalTicks = 21;
    public const int TorchScanIntervalTicks = 12;
    public const float FixedTickSeconds = 1f / 60f;

    public Main? MainScene { get; set; }
    public Player? Player => MainScene?.Player;
    public bool IsEventActive { get; private set; }
    public bool HappyFunTorchTime => IsEventActive;
    public int NumberOfTorchAttacksMade { get; private set; }
    public int TorchGodCooldownTicks { get; private set; }
    public int TorchFunTimerTicks { get; private set; }
    public int NearbyTorchCount { get; private set; }
    public int UnlitTorchCount => _unlitTorches.Count;
    public int LastEventAttackCount { get; private set; }
    public bool LastEventGrantedFavor { get; private set; }
    public int CompletedEventCount { get; private set; }
    public int ProjectileSpawnCount { get; private set; }

    private readonly List<PlacedTorch> _unlitTorches = [];
    private readonly RandomNumberGenerator _rng = new();
    private float _tickAccumulator;
    private int _scanTicks;

    public override void _Ready()
    {
        AddToGroup("torch_god_event");
        _rng.Randomize();
        _scanTicks = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (MainScene?.Network?.IsClient == true)
            return;
        _tickAccumulator += (float)delta;
        int steps = 0;
        while (_tickAccumulator >= FixedTickSeconds && steps < 8)
        {
            _tickAccumulator -= FixedTickSeconds;
            StepTick(spawnProjectiles: true);
            steps++;
        }
        if (_tickAccumulator > FixedTickSeconds * 8f) _tickAccumulator = 0f;
    }

    private void StepTick(bool spawnProjectiles)
    {
        if (TorchGodCooldownTicks > 0)
            TorchGodCooldownTicks--;

        if (!IsEventActive)
        {
            if (++_scanTicks < TorchScanIntervalTicks) return;
            _scanTicks = 0;
            ScanAndMaybeStartEvent();
            return;
        }

        var player = Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead)
        {
            EndOngoingTorchGodEvent();
            return;
        }
        if (!IsPlayerUnderground(player))
        {
            EndOngoingTorchGodEvent();
            return;
        }

        // Vanilla TorchAttack calls AddBuff(80, 2) (Blackout) every tick while active.
        player.Buffs.ApplyBuff("Blackout", 4f * FixedTickSeconds, log: false);

        TorchFunTimerTicks++;
        if (TorchFunTimerTicks <= AttackIntervalTicks - 1) return;
        TorchFunTimerTicks = 0;
        TorchAttack(spawnProjectiles);
    }

    /// <summary>
    /// Scan all placed torches within ±40 tiles around the player and start the event when
    /// vanilla Torch God conditions are satisfied (&gt;100 lit torches, underground, no Favor item,
    /// biome torches not unlocked, cooldown elapsed).
    /// </summary>
    public bool ScanAndMaybeStartEvent()
    {
        var main = MainScene;
        var player = Player;
        if (main?.Terrain == null || player == null || !GodotObject.IsInstanceValid(player)) return false;
        if (main.Network?.IsClient == true) return false;
        var terrain = main.Terrain;
        Vector3 playerLocal = terrain.ToLocal(player.GlobalPosition);
        NearbyTorchCount = CountLitTorchesInBox(playerLocal, TriggerScanRadiusTiles);
        if (IsEventActive || TorchGodCooldownTicks > 0 || player.UnlockedBiomeTorches) return false;
        if (NearbyTorchCount <= TriggerTorchThreshold || !IsPlayerUnderground(player)) return false;
        if (player.CountInventoryItem("TorchGodsFavor") > 0) return false;
        StartEvent();
        return true;
    }

    public bool IsPlayerUnderground(Player? player = null)
    {
        player ??= Player;
        var main = MainScene;
        if (player == null || main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(player.GlobalPosition);
        int surface = BiomeDetector.GetSurfaceHeight(local.X, local.Z);
        // Player capsule is 4 voxels tall in terrain local units (0.5 world units per tile);
        // vanilla checks the top of the player hitbox below worldSurface.
        return local.Y + 2f < surface;
    }

    private int CountLitTorchesInBox(Vector3 playerLocal, int radiusTiles)
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || !GodotObject.IsInstanceValid(torch) || !torch.IsLit) continue;
            Vector3 local = torch.GlobalPosition;
            // Torch nodes are children of Main (world origin), so GlobalPosition is world space.
            if (MainScene?.Terrain != null) local = MainScene.Terrain.ToLocal(torch.GlobalPosition);
            if (Mathf.Abs(local.X - playerLocal.X) > radiusTiles ||
                Mathf.Abs(local.Y - playerLocal.Y) > radiusTiles ||
                Mathf.Abs(local.Z - playerLocal.Z) > radiusTiles)
                continue;
            count++;
        }
        return count;
    }

    private List<PlacedTorch> CollectLitTorches(Vector3 playerLocal, int radiusTiles, int maxCount)
    {
        var result = new List<PlacedTorch>();
        var tree = GetTree();
        if (tree == null) return result;
        foreach (Node node in tree.GetNodesInGroup("placed_torch"))
        {
            if (result.Count >= maxCount) break;
            if (node is not PlacedTorch torch || !GodotObject.IsInstanceValid(torch) || !torch.IsLit) continue;
            Vector3 local = MainScene?.Terrain != null
                ? MainScene.Terrain.ToLocal(torch.GlobalPosition)
                : torch.GlobalPosition;
            if (Mathf.Abs(local.X - playerLocal.X) > radiusTiles ||
                Mathf.Abs(local.Y - playerLocal.Y) > radiusTiles ||
                Mathf.Abs(local.Z - playerLocal.Z) > radiusTiles)
                continue;
            result.Add(torch);
        }
        return result;
    }

    public void StartEvent()
    {
        IsEventActive = true;
        NumberOfTorchAttacksMade = 0;
        TorchFunTimerTicks = 0;
        LastEventGrantedFavor = false;
        _unlitTorches.Clear();
        _scanTicks = 0;
    }

    private void TorchAttack(bool spawnProjectiles)
    {
        var main = MainScene;
        var player = Player;
        if (main?.Terrain == null || player == null || !GodotObject.IsInstanceValid(player))
        {
            EndOngoingTorchGodEvent();
            return;
        }

        var pool = CollectLitTorches(main.Terrain.ToLocal(player.GlobalPosition), AttackScanRadiusTiles, MaxAttackTorchPool);
        if (pool.Count == 0 || NumberOfTorchAttacksMade >= MaxTorchAttacks)
        {
            FinishEventWithReward();
            return;
        }

        int index = pool.Count <= 1 ? 0 : _rng.RandiRange(0, pool.Count - 1);
        ExtinguishTorchAndFire(pool[index], player, spawnProjectiles);
    }

    private TorchGodProjectile? ExtinguishTorchAndFire(PlacedTorch torch, Player player, bool spawnProjectiles)
    {
        var main = MainScene;
        if (main == null || !GodotObject.IsInstanceValid(torch) || !torch.IsLit) return null;
        torch.SetLit(false);
        main.Network?.NotifyHostTorchStateChanged(torch);
        _unlitTorches.Add(torch);
        NumberOfTorchAttacksMade++;

        Vector3 origin = torch.GlobalPosition + Vector3.Up * 0.35f;
        Vector3 target = player.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 delta = target - origin;
        float distance = delta.Length();
        Vector3 direction = distance > 0.001f ? delta / distance : Vector3.Up;
        if (distance < 0.05f) distance = 0.05f;

        if (!spawnProjectiles) return null;
        var projectile = new TorchGodProjectile
        {
            Name = $"TorchGodFlame_{NumberOfTorchAttacksMade}",
            Velocity = direction * TorchGodProjectile.SpeedUnitsPerSecond,
            TravelRemaining = distance,
            TileCollide = false,
            TargetPlayer = player,
            TorchStyle = torch.TorchStyle,
            Damage = TorchGodCatalog.TorchDamageForDifficulty(main.WorldDifficulty),
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        ProjectileSpawnCount++;
        SoundManager.PlayLegacyNamedCue("Item_8");
        return projectile;
    }

    private void FinishEventWithReward()
    {
        int attacks = NumberOfTorchAttacksMade;
        RelightTorches();
        IsEventActive = false;
        TorchFunTimerTicks = 0;
        LastEventAttackCount = attacks;
        LastEventGrantedFavor = attacks >= FavorDropAttackThreshold;
        if (LastEventGrantedFavor)
        {
            var main = MainScene;
            var player = Player;
            if (main != null && main.Network?.IsClient != true && main.SpawnManager != null &&
                player != null && GodotObject.IsInstanceValid(player))
            {
                main.SpawnManager.SpawnDroppedItem("TorchGodsFavor", 1, player.GlobalPosition + Vector3.Up * 0.6f);
            }
        }
        CompletedEventCount++;
        GD.Print($"[Event] Torch God ended after {attacks} attacks (favor={LastEventGrantedFavor})");
    }

    /// <summary>Vanilla EndOngoingTorchGodEvent: surface/death interruption relights torches but grants no Favor.</summary>
    public void EndOngoingTorchGodEvent()
    {
        if (!IsEventActive) return;
        int attacks = NumberOfTorchAttacksMade;
        RelightTorches();
        IsEventActive = false;
        TorchFunTimerTicks = 0;
        LastEventAttackCount = attacks;
        LastEventGrantedFavor = false;
    }

    private void RelightTorches()
    {
        TorchGodCooldownTicks = CooldownTicks;
        foreach (var torch in _unlitTorches)
        {
            if (torch != null && GodotObject.IsInstanceValid(torch))
            {
                torch.SetLit(true);
                MainScene?.Network?.NotifyHostTorchStateChanged(torch);
            }
        }
        _unlitTorches.Clear();
    }

    // ── Deterministic test/showcase helpers ─────────────────────────────

    public bool ScanForTest() => ScanAndMaybeStartEvent();

    public void StartEventForTest() => StartEvent();

    public string StyleItemIdForTest(int style) => TorchGodCatalog.StyleItemId(style);

    public int StyleForBiomeForTest(string biome) => TorchGodCatalog.StyleForBiome(biome);

    public int TorchDamageForDifficultyForTest(string difficulty) => TorchGodCatalog.TorchDamageForDifficulty(difficulty);

    public int ResolveBiomeStyleAtForTest(Vector3 worldPos) => TorchGodCatalog.ResolveBiomeStyle(MainScene, worldPos);

    public void AdvanceTicksForTest(int ticks, bool spawnProjectiles = true)
    {
        for (int i = 0; i < ticks; i++)
            StepTick(spawnProjectiles);
    }

    public TorchGodProjectile? AttackTorchForTest(PlacedTorch torch, bool spawnProjectile = true)
    {
        var player = Player;
        if (player == null) return null;
        return ExtinguishTorchAndFire(torch, player, spawnProjectile);
    }

    public void EndEventEarlyForTest() => EndOngoingTorchGodEvent();

    public void ResetForTest()
    {
        foreach (var torch in _unlitTorches)
            if (torch != null && GodotObject.IsInstanceValid(torch)) torch.SetLit(true);
        _unlitTorches.Clear();
        IsEventActive = false;
        NumberOfTorchAttacksMade = 0;
        TorchFunTimerTicks = 0;
        TorchGodCooldownTicks = 0;
        NearbyTorchCount = 0;
        LastEventAttackCount = 0;
        LastEventGrantedFavor = false;
        _tickAccumulator = 0f;
        _scanTicks = 0;
    }
}
