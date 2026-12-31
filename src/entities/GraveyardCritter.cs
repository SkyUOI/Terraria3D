using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Friendly ambient graveyard critter (vanilla Maggot NPC 606 and Rat NPC 610).
/// Harmless 5 HP critters with no aggro/contact damage that wander along the
/// ground; they use the vanilla NPC_606 / NPC_610 sheets and enter the Bestiary.
/// </summary>
public partial class GraveyardCritter : Entity
{
    private float _wanderTimer;
    private Vector3 _heading = Vector3.Zero;
    private float _hopPhase;
    private Node3D? _model3d;
    private float _modelBaseY;

    private bool _isAi066;
    private AmbientCritter.Ai066State _ai066;
    private float _ai066Accumulator;
    private float _ai066Z;
    private bool _ai066Initialized;

    public bool IsAi066ForTest => _isAi066;
    public float Ai066Ai0 => _ai066.Ai0;
    public int Ai066Ai1 => _ai066.Ai1;
    public int Ai066LocalAi1 => _ai066.LocalAi1;
    public int Ai066Direction => _ai066.Direction;
    public float Ai066VelocityXPx => _ai066.VelocityXPx;
    public float Ai066VelocityYPx => _ai066.VelocityYPx;
    public int Ai066TicksProcessed { get; private set; }

    public void SetAi066StateForTest(float ai0, int ai1, int localAi1,
        int direction, float vx, float vy, bool collideX)
    {
        _ai066.Ai0 = ai0;
        _ai066.Ai1 = ai1;
        _ai066.LocalAi1 = localAi1;
        _ai066.Direction = direction;
        _ai066.SpriteDirection = direction;
        _ai066.VelocityXPx = vx;
        _ai066.VelocityYPx = vy;
        _ai066.CollideX = collideX;
        _ai066.CollideY = false;
    }

    public void AdvanceAi066ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead; i++)
            StepAi066RuntimeTick();
    }

    private void InitializeAi066Runtime()
    {
        _isAi066 = true;
        float px = AmbientCritter.Ai024Pixel;
        _ai066 = AmbientCritter.InitialAi066State(GlobalPosition.X / px,
            -GlobalPosition.Y / px);
        _ai066Z = GlobalPosition.Z;
        _ai066Initialized = true;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("graveyard_critters");
        // Friendly critters never deal contact damage or chase the player.
        ContactDamage = 0;
        AggroRange = 0f;
        _model3d = AmbientCritter.AttachCritterModel(this, out _modelBaseY);
        if (TypeId == "Maggot")
            InitializeAi066Runtime();
    }

    private void StepAi066RuntimeTick()
    {
        if (IsDead) return;
        float px = AmbientCritter.Ai024Pixel;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var target = Player;
        if (target == null)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0)
                target = players[0] as Player;
        }
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        _ai066.PositionXPx = GlobalPosition.X / px;
        _ai066.PositionYPx = -GlobalPosition.Y / px;
        var ctx = new AmbientCritter.Ai066Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetValid
                ? target!.GlobalPosition.X / px : 0f,
            EssScale = AmbientCritter.Ai066EssScaleDefault,
            PlayerWithin160Px = false,
        };
        int Next(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        _ai066 = AmbientCritter.StepAi066State(_ai066,
            AmbientCritter.Ai066Maggot, ctx, Next);
        AmbientCritter.ApplyAi066Physics(ref _ai066,
            AmbientCritter.Ai066Maggot, main, _ai066Z);
        GlobalPosition = new Vector3(_ai066.PositionXPx * px,
            -_ai066.PositionYPx * px, _ai066Z);
        Ai066TicksProcessed++;
        Velocity = Vector3.Zero;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            bool moving = Mathf.Abs(_ai066.VelocityXPx) > 0.001f;
            float blend = Mathf.Min(1f, (1f / 60f) * 10f);
            if (moving)
            {
                float dir = Mathf.Sign(_ai066.VelocityXPx);
                float yaw = Mathf.Atan2(dir, 0f) - Rotation.Y;
                _model3d.Rotation = new Vector3(0f,
                    Mathf.LerpAngle(_model3d.Rotation.Y, yaw, blend), 0f);
                _hopPhase += (1f / 60f) * 9f;
            }
            else
            {
                _hopPhase = 0f;
            }
            float hop = moving ? Mathf.Abs(Mathf.Sin(_hopPhase)) : 0f;
            _model3d.Position = new Vector3(0f,
                _modelBaseY + hop * 0.04f, 0f);
            _model3d.Scale = _model3d.Scale.Lerp(
                new Vector3(1f - hop * 0.05f, 1f + hop * 0.10f,
                    1f - hop * 0.05f), blend);
        }
    }

    private void AdvanceAi066Runtime(float delta)
    {
        if (!_ai066Initialized) return;
        _ai066Accumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai066Accumulator);
        _ai066Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi066RuntimeTick();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        // Vanilla NPC.UpdateNPC invokes UpdateNPC_CritterSounds per active NPC.
        SoundManager.Instance?.CritterAmbience?.TryPlayForCritter(this);
        float dt = (float)delta;
        if (_isAi066)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi066Runtime(dt);
            return;
        }
        _wanderTimer -= dt;
        if (_wanderTimer <= 0f)
        {
            _wanderTimer = (float)GD.RandRange(1.2, 3.6);
            if (GD.RandRange(0, 2) == 0)
            {
                _heading = Vector3.Zero;
            }
            else
            {
                float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                _heading = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
        }
        var velocity = Velocity;
        velocity.X = _heading.X * MoveSpeed;
        velocity.Z = _heading.Z * MoveSpeed;
        Velocity = velocity;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            float speed = new Vector2(velocity.X, velocity.Z).Length();
            float blend = Mathf.Min(1f, dt * 10f);
            if (speed > 0.05f)
            {
                float targetYaw = Mathf.Atan2(velocity.X, velocity.Z) - Rotation.Y;
                _model3d.Rotation = new Vector3(0f, Mathf.LerpAngle(_model3d.Rotation.Y, targetYaw, blend), 0f);
                _hopPhase += dt * 9f;
            }
            else
            {
                _hopPhase = 0f;
            }
            float hop = speed > 0.05f ? Mathf.Abs(Mathf.Sin(_hopPhase)) : 0f;
            _model3d.Position = new Vector3(0f, _modelBaseY + hop * 0.04f, 0f);
            _model3d.Scale = _model3d.Scale.Lerp(
                new Vector3(1f - hop * 0.05f, 1f + hop * 0.10f, 1f - hop * 0.05f), blend);
        }
        base._PhysicsProcess(delta);
    }
}
