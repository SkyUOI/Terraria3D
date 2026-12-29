using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 32 Dark Caster, NPC 45 Tim and NPC 24 Fire Imp (NPC.cs aiStyle 8,
/// block 17741-18380). Casters stand still, damp planar velocity *0.93 per tick,
/// cast a summon at ai[0] 100/200/300 (ai[1]=30 -> summon 5 ticks later for Dark
/// Caster/Tim, 20 ticks later for Fire Imp) and teleport every 650 ticks to a
/// random surface spot around the player.
/// </summary>
public partial class Enemy
{
    public enum CasterAiKind
    {
        None,
        DarkCaster,
        Tim,
        FireImp,
    }

    public const float CasterPixel = 0.03125f;
    public const float CasterPlanarDamp = 0.93f;
    public const float CasterStopThresholdPxPerTick = 0.1f;
    public const float CasterFiringRangeWorld = 120f;
    public const int CasterFirstAttackTick = 100;
    public const int CasterAttackStep = 100;
    public const int CasterLastAttackTick = 300;
    public const int CasterTeleportTick = 650;
    public const int CasterCastWindupTicks = 30;
    public const int CasterSummonTick = 25;
    public const int FireImpSummonTick = 10;
    public const int CasterTeleportDelayTicks = 20;
    public const int FireImpTeleportDelayTicks = 5;
    public const float CasterTeleportSearchRadiusWorld = 10f; // 20 tiles * 0.5
    public const float CasterTeleportPlayerClearanceWorld = 2.5f; // 5 tiles * 0.5
    public const float CasterTeleportSelfClearanceWorld = 0.5f; // > 1 tile separation

    private bool _casterActive;
    private CasterAiKind _casterKind;
    private int _casterAttackTimer;   // vanilla ai[0]
    private int _casterCastTimer;     // vanilla ai[1]
    private float _casterTickAccumulator;
    private bool _casterHasDestination;
    private Vector3 _casterDestination;

    public bool IsCaster => _casterActive;
    public CasterAiKind CasterKind => _casterKind;
    public int CasterAttackTimer => _casterAttackTimer;
    public int CasterCastTimer => _casterCastTimer;
    public bool CasterDestinationPending => _casterHasDestination;
    public int CasterSummonsSpawned { get; private set; }

    private void ConfigureCaster()
    {
        _casterActive = true;
        _casterKind = TypeId switch
        {
            "DarkCaster" => CasterAiKind.DarkCaster,
            "Tim" => CasterAiKind.Tim,
            "FireImp" => CasterAiKind.FireImp,
            _ => CasterAiKind.None,
        };
        _casterAttackTimer = 500;
        _casterCastTimer = 0;
        _casterTickAccumulator = 0f;
        _casterHasDestination = false;
        _casterDestination = Vector3.Zero;
        CasterSummonsSpawned = 0;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>Vanilla ai[0] cast triggers after the increment: 100, 200 and 300.</summary>
    public static bool IsCasterAttackTick(int attackTimer) =>
        attackTimer == CasterFirstAttackTick ||
        attackTimer == CasterFirstAttackTick + CasterAttackStep ||
        attackTimer == CasterFirstAttackTick + 2 * CasterAttackStep;

    /// <summary>Summon spawned when ai[1] reaches the given value, or null.</summary>
    public static string? CasterSummonAt(CasterAiKind kind, int castTimer) => kind switch
    {
        CasterAiKind.DarkCaster when castTimer == CasterSummonTick => "WaterSphere",
        CasterAiKind.Tim when castTimer == CasterSummonTick => "ChaosBallTim",
        CasterAiKind.FireImp when castTimer == FireImpSummonTick => "BurningSphere",
        _ => null,
    };

    private void TickCaster(float dt)
    {
        if (!_casterActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _casterTickAccumulator += dt * 60f;
        int steps = (int)_casterTickAccumulator;
        if (steps <= 0) return;
        _casterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepCasterTick(target);
        }
    }

    private void StepCasterTick(Player target)
    {
        // Vanilla teleport executes on the following tick when ai[2]/ai[3] are set.
        if (_casterHasDestination)
        {
            GlobalPosition = _casterDestination;
            Velocity = Vector3.Zero;
            _casterHasDestination = false;
        }

        // Vanilla velocity.X *= 0.93 with stop threshold 0.1 px/tick (planar X/Z in 3D).
        float scale = 60f * CasterPixel;
        float vx = Velocity.X / scale;
        float vz = Velocity.Z / scale;
        if (Mathf.Abs(vx) < CasterStopThresholdPxPerTick) vx = 0f;
        else vx *= CasterPlanarDamp;
        if (Mathf.Abs(vz) < CasterStopThresholdPxPerTick) vz = 0f;
        else vz *= CasterPlanarDamp;
        Velocity = new Vector3(vx * scale, Velocity.Y, vz * scale);

        if (_casterAttackTimer == 0) _casterAttackTimer = 500;
        _casterAttackTimer++;
        bool inFiringRange = GlobalPosition.DistanceTo(target.GlobalPosition) <= CasterFiringRangeWorld;
        if (inFiringRange && IsCasterAttackTick(_casterAttackTimer))
            _casterCastTimer = CasterCastWindupTicks;

        if (_casterAttackTimer >= CasterTeleportTick)
        {
            _casterAttackTimer = 1;
            if (TryFindCasterTeleportDestination(target, out Vector3 destination))
            {
                _casterCastTimer = _casterKind == CasterAiKind.FireImp
                    ? FireImpTeleportDelayTicks
                    : CasterTeleportDelayTicks;
                _casterDestination = destination;
                _casterHasDestination = true;
            }
        }

        if (_casterCastTimer > 0)
        {
            _casterCastTimer--;
            string? summon = CasterSummonAt(_casterKind, _casterCastTimer);
            if (summon != null)
                SpawnCasterSummon(summon);
        }
    }

    private void SpawnCasterSummon(string typeId)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 position = GlobalPosition + Vector3.Up * 0.8f;
        spawner.SpawnMinion(typeId, position);
        CasterSummonsSpawned++;
    }

    private bool TryFindCasterTeleportDestination(Player target, out Vector3 destination)
    {
        destination = Vector3.Zero;
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;

        for (int attempt = 0; attempt < 30; attempt++)
        {
            float dx = (float)GD.RandRange(-CasterTeleportSearchRadiusWorld, CasterTeleportSearchRadiusWorld);
            float dz = (float)GD.RandRange(-CasterTeleportSearchRadiusWorld, CasterTeleportSearchRadiusWorld);
            Vector3 probe = target.GlobalPosition + new Vector3(dx, 0f, dz);
            using var hit = tool.Raycast(probe + Vector3.Up * 5f, Vector3.Down, 10f);
            if (hit == null) continue;
            Vector3 ground = terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1f, 0.5f));
            float verticalOffset = Mathf.Abs(ground.Y - target.GlobalPosition.Y);
            if (verticalOffset > CasterTeleportSearchRadiusWorld) continue;
            if (ground.DistanceTo(target.GlobalPosition) < CasterTeleportPlayerClearanceWorld) continue;
            if (ground.DistanceTo(GlobalPosition) < CasterTeleportSelfClearanceWorld) continue;
            // Require clear headroom above the floor spot (3 tiles / 1.5 world units).
            using var head = tool.Raycast(ground + Vector3.Up * 0.55f, Vector3.Up, 1.5f);
            if (head != null) continue;
            destination = ground + Vector3.Up * 0.6f;
            return true;
        }
        return false;
    }

    public void ResetCasterStateForTest()
    {
        _casterAttackTimer = 500;
        _casterCastTimer = 0;
        _casterTickAccumulator = 0f;
        _casterHasDestination = false;
        CasterSummonsSpawned = 0;
    }

    public void SetCasterStateForTest(int attackTimer, int castTimer)
    {
        _casterAttackTimer = attackTimer;
        _casterCastTimer = castTimer;
        _casterTickAccumulator = 0f;
    }

    public void SetCasterDestinationForTest(Vector3 worldDestination)
    {
        _casterDestination = worldDestination;
        _casterHasDestination = true;
    }

    public void AdvanceCasterForTest(int ticks)
    {
        if (!_casterActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepCasterTick(target);
        }
    }
}
