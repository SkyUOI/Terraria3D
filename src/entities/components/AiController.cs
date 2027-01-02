using Godot;

namespace Terraria3D.entities.components;

/// <summary>States every AI entity can be in.</summary>
public enum AiState
{
    Idle,
    Wander,
    Chase,
    Attack,
    Flee,
    Die,
}

/// <summary>
/// Finite-state-machine driver for entity AI. Attached as a child Node of
/// any <see cref="Entity"/>. Evaluates transitions each physics frame and
/// delegates movement/attack calls to the owning entity.
/// </summary>
public partial class AiController : Node
{
    /// <summary>The entity this AI controls. Set via editor or code.</summary>
    [Export]
    public Entity Entity { get; set; }

    /// <summary>Distance at which the entity notices the player.</summary>
    [Export]
    public float AggroRange { get; set; } = 12.0f;

    /// <summary>Distance at which the entity can attack.</summary>
    [Export]
    public float AttackRange { get; set; } = 2.0f;

    /// <summary>Hysteresis multiplier — lose interest when target is this far beyond aggro range.</summary>
    [Export]
    public float LoseInterestMultiplier { get; set; } = 1.5f;

    /// <summary>Minimum seconds spent in Idle before transitioning.</summary>
    [Export]
    public float IdleTimeMin { get; set; } = 1.0f;

    /// <summary>Maximum seconds spent in Idle before transitioning.</summary>
    [Export]
    public float IdleTimeMax { get; set; } = 3.0f;

    /// <summary>Minimum seconds spent in Wander before transitioning.</summary>
    [Export]
    public float WanderTimeMin { get; set; } = 2.0f;

    /// <summary>Maximum seconds spent in Wander before transitioning.</summary>
    [Export]
    public float WanderTimeMax { get; set; } = 5.0f;

    public AiState CurrentState { get; private set; } = AiState.Idle;

    private float _stateTimer;
    private float _currentStateDuration;
    private Vector3 _wanderDirection;
    private IDamageable _target;
    private Node3D _targetNode;
    private net.RemotePlayerAvatar? _targetRemote;

    public override void _Ready()
    {
        base._Ready();
        _currentStateDuration = RandomDuration(IdleTimeMin, IdleTimeMax);
    }

    public void OnTargetPlayerDied(Player deadPlayer)
    {
        if (_target is Player p && p == deadPlayer)
            ResetAggro();
    }

    public void ResetAggro()
    {
        _target = null;
        _targetNode = null;
        _targetRemote = null;
        _stateTimer = 0f;
        if (CurrentState is AiState.Chase or AiState.Attack or AiState.Flee)
            TransitionTo(AiState.Wander);
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        // AI_001 slimes own their movement through Enemy's fixed-tick simulation; a
        // released Windy Balloon tethered slime re-enables this node, so stay inert.
        if (Entity is enemies.Enemy { IsAi001Slime: true })
            return;
        if (Entity == null || Entity.IsDead)
        {
            if (CurrentState != AiState.Die)
                TransitionTo(AiState.Die);
            return;
        }

        if (Entity is npcs.Npc { Talking: true })
        {
            Entity.StopMoving();
            return;
        }
        EvaluateTransitions((float)delta);
        ExecuteState((float)delta);
    }

    private void EvaluateTransitions(float delta)
    {
        _stateTimer += delta;
        AggroTarget aggroTarget = RefreshTarget(out float distToTarget, out float effectiveAggroRange);

        switch (CurrentState)
        {
            case AiState.Idle:
                if (_stateTimer >= _currentStateDuration)
                    TransitionTo(AiState.Wander);
                else if (aggroTarget.Found && distToTarget < effectiveAggroRange)
                    TransitionTo(AiState.Chase);
                break;

            case AiState.Wander:
                if (_stateTimer >= _currentStateDuration)
                    TransitionTo(AiState.Idle);
                else if (aggroTarget.Found && distToTarget < effectiveAggroRange)
                    TransitionTo(AiState.Chase);
                break;

            case AiState.Chase:
                if (!aggroTarget.Found || distToTarget > effectiveAggroRange * LoseInterestMultiplier)
                    TransitionTo(AiState.Wander);
                else if (distToTarget < AttackRange)
                    TransitionTo(AiState.Attack);
                break;

            case AiState.Attack:
                if (!aggroTarget.Found || distToTarget > effectiveAggroRange * LoseInterestMultiplier)
                    TransitionTo(AiState.Wander);
                else if (distToTarget > AttackRange * 1.2f)
                    TransitionTo(AiState.Chase);
                break;

            case AiState.Flee:
                if (!aggroTarget.Found || distToTarget > effectiveAggroRange * 2f)
                    TransitionTo(AiState.Wander);
                break;

            case AiState.Die:
                break;
        }
    }

    private void ExecuteState(float delta)
    {
        switch (CurrentState)
        {
            case AiState.Idle:
                Entity.Velocity = Vector3.Zero;
                break;

            case AiState.Wander:
                if (Entity is npcs.Npc { TypeId: "OldMan" } oldMan && oldMan.HomePosition != Vector3.Zero)
                {
                    Vector3 toHome = oldMan.HomePosition - oldMan.GlobalPosition;
                    toHome.Y = 0f;
                    if (toHome.LengthSquared() > 1.8f * 1.8f)
                        _wanderDirection = toHome.Normalized();
                }
                Entity.MoveInDirection(_wanderDirection, delta);
                if (_stateTimer < 0.5f && Entity.Velocity.Length() < 0.1f)
                    PickNewWanderDirection();
                break;

            case AiState.Chase:
                if (_targetRemote != null && GodotObject.IsInstanceValid(_targetRemote))
                    Entity.MoveToward(_targetRemote.GlobalPosition, delta);
                else if (_targetNode != null && GodotObject.IsInstanceValid(_targetNode))
                    Entity.MoveToward(_targetNode.GlobalPosition, delta);
                break;

            case AiState.Attack:
                if (_target != null && !_target.IsDead)
                    Entity.PerformAttack(_target, delta);
                else if (_targetRemote != null && GodotObject.IsInstanceValid(_targetRemote))
                    Entity.MoveToward(_targetRemote.GlobalPosition, delta);
                break;

            case AiState.Flee:
                if (_targetNode != null && GodotObject.IsInstanceValid(_targetNode))
                    Entity.MoveToward(Entity.GlobalPosition * 2 - _targetNode.GlobalPosition, delta);
                break;

            case AiState.Die:
                Entity.Velocity = Vector3.Zero;
                break;
        }
    }

    private void TransitionTo(AiState newState)
    {
        if (CurrentState == newState) return;

        CurrentState = newState;
        _stateTimer = 0f;

        _currentStateDuration = newState switch
        {
            AiState.Idle => RandomDuration(IdleTimeMin, IdleTimeMax),
            AiState.Wander => RandomDuration(WanderTimeMin, WanderTimeMax),
            _ => float.MaxValue,
        };

        if (newState == AiState.Wander)
            PickNewWanderDirection();
    }

    private void PickNewWanderDirection()
    {
        float angle = (float)GD.RandRange(0, Mathf.Pi * 2);
        _wanderDirection = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)).Normalized();
    }

    private AggroTarget RefreshTarget(out float distToTarget, out float effectiveAggroRange)
    {
        distToTarget = float.MaxValue;
        effectiveAggroRange = AggroRange;
        if (Entity == null)
            return default;

        bool isBoss = Entity.IsInGroup("boss");
        bool hasOldTarget = _targetNode != null && GodotObject.IsInstanceValid(_targetNode);
        AggroTarget result = AggroSystem.SearchForTarget(Entity, isBoss: isBoss, hasOldTarget: hasOldTarget);
        if (!result.Found)
        {
            _target = null;
            _targetNode = null;
            _targetRemote = null;
            return result;
        }

        _target = result.LocalPlayer;
        _targetRemote = result.RemotePlayer;
        _targetNode = (Node3D?)result.LocalPlayer ?? result.RemotePlayer;
        distToTarget = result.RealDistanceMeters;
        effectiveAggroRange = AggroSystem.ComputeEffectiveAggroRange(
            AggroRange, result.TargetAggro, result.NoAggroForNpc, isBoss);
        return result;
    }

    private static float RandomDuration(float min, float max)
    {
        return (float)GD.RandRange(min, max);
    }
}
