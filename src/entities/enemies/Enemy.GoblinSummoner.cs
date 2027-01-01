using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 471 Goblin Summoner compatibility surface over the generic
/// AI_003_Fighters type-471 state block (NPC.cs 47840-48031, integrated in
/// Enemy.Ai003Fighter.StateMachine/Runtime).
/// </summary>
public partial class Enemy
{
    private bool _goblinSummonerActive;
    private int _ai003GoblinBaseDefense;
    private int _ai003GoblinShadowFlameSummons;
    private int _ai003GoblinChaosBallsSpawned;

    public bool IsGoblinSummoner => _goblinSummonerActive;
    public int GoblinSummonerState => (int)_ai003FighterState.Ai3;
    public int GoblinSummonerPhaseTicks => (int)_ai003FighterState.Ai2;
    public bool GoblinSummonerInAir => _ai003FighterState.Ai3 < 0f;
    public int GoblinSummonerShadowFlameSummons => _ai003GoblinShadowFlameSummons;
    public int GoblinSummonerChaosBallsSpawned => _ai003GoblinChaosBallsSpawned;
    public Vector3 GoblinSummonerAirVelocityPerTick =>
        _ai003FighterState.VelocityPx * Ai003FighterPixel;
    public float GoblinSummonerTilt => _ai003FighterState.Rotation;

    private void ConfigureGoblinSummoner()
    {
        _goblinSummonerActive = true;
        _ai003GoblinShadowFlameSummons = 0;
        _ai003GoblinChaosBallsSpawned = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>
    /// Legacy hook kept for Enemy._PhysicsProcess ordering; the generic
    /// AI_003 branch runs this state machine before this compatibility path.
    /// </summary>
    private void TickGoblinSummoner(float dt)
    {
        if (_ai003FighterActive)
            TickAi003Fighter(dt);
    }

    private void ResetAi003GoblinSummonerState()
    {
        _ai003GoblinShadowFlameSummons = 0;
        _ai003GoblinChaosBallsSpawned = 0;
        if (Health != null)
        {
            Health.Defense = _ai003GoblinBaseDefense;
            float resist = Ai003FighterGoblinSummonerGroundKnockbackResist *
                Ai003DifficultyKnockbackMultiplier(
                    Player?.MainScene?.WorldDifficulty);
            Health.KnockbackResistance = 1f - resist;
        }
    }

    private void ApplyAi003GoblinSummonerDefense(bool airborne, bool summoning,
        string? difficulty)
    {
        if (Health == null) return;
        if (airborne)
        {
            Health.Defense = (int)(_ai003GoblinBaseDefense *
                Ai003FighterGoblinSummonerAirDefenseMultiplier);
            Health.KnockbackResistance = 1f;
            return;
        }
        Health.Defense = _ai003GoblinBaseDefense;
        float resist = Ai003FighterGoblinSummonerGroundKnockbackResist *
            Ai003DifficultyKnockbackMultiplier(difficulty);
        Health.KnockbackResistance = 1f - resist;
        if (summoning)
        {
            Health.Defense += Ai003FighterGoblinSummonerSummonDefenseBonus;
            Health.KnockbackResistance = 1f;
        }
    }

    private int CountLiveShadowFlameApparitions()
    {
        if (!IsInsideTree()) return 0;
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && enemy != this &&
                enemy.TypeId == "ShadowFlameApparition" &&
                !enemy.IsDead && !enemy.IsQueuedForDeletion())
                count++;
        }
        return count;
    }

    private void SpawnAi003GoblinSummonerShadowFlame()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Network?.IsClient == true) return;
        var spawner = main?.SpawnManager;
        if (spawner == null || !EntityRegistry.Exists("ShadowFlameApparition"))
            return;
        Vector3 spawnPosition = GlobalPosition + Vector3.Up *
            (Ai003FighterGoblinSummonerApparitionOffsetUpPx *
                Ai003FighterPixel);
        spawner.SpawnMinion("ShadowFlameApparition", spawnPosition);
        _ai003GoblinShadowFlameSummons++;
    }

    private void SpawnAi003GoblinSummonerChaosBall()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Network?.IsClient == true) return;
        var spawner = main?.SpawnManager;
        if (spawner == null || !EntityRegistry.Exists("ChaosBall")) return;
        Vector3 spawnPosition = GlobalPosition +
            _ai003FighterState.VelocityPx * Ai003FighterPixel;
        spawner.SpawnMinion("ChaosBall", spawnPosition);
        _ai003GoblinChaosBallsSpawned++;
    }

    /// <summary>Deterministic regression hook: advance fixed ticks without body movement.</summary>
    public void AdvanceGoblinSummonerForTest(int ticks)
    {
        if (!_goblinSummonerActive || !_ai003FighterActive || IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi003FighterRuntimeTick(applyMovement: false);
        }
    }

    /// <summary>Regression hook to set the vanilla ai[3] phase and ai[2] timer.</summary>
    public void SetGoblinSummonerStateForTest(int state, int phaseTicks = 0)
    {
        _ai003FighterState.Ai3 = state;
        _ai003FighterState.Ai2 = Mathf.Max(0, phaseTicks);
        _ai003FighterState.VelocityPx = Vector3.Zero;
        if (state >= 0 && state != 1)
        {
            _ai003FighterState.LocalAi3 = 0f;
            _ai003FighterState.GoblinSummonerAirThisTick = false;
            _ai003FighterState.GoblinSummonerSummonHoldThisTick = false;
        }
        ApplyAi003GoblinSummonerDefense(state < 0, state == 1,
            Player?.MainScene?.WorldDifficulty);
    }

    public void SetGoblinSummonerChaosCounterForTest(float counter) =>
        _ai003FighterState.LocalAi3 = counter;

    public void SetGoblinSummonerAirVelocityForTest(Vector3 worldPerTick) =>
        _ai003FighterState.VelocityPx = worldPerTick / Ai003FighterPixel;

    public void SetGoblinSummonerDashDirectionForTest(Vector3 direction)
    {
        direction.Y = 0f;
        _ai003FighterState.Heading = direction.LengthSquared() > 0.0001f
            ? direction.Normalized()
            : Vector3.Forward;
        _ai003FighterState.Ai2 = _ai003FighterState.Heading.X < 0f ? -1f : 1f;
    }
}
