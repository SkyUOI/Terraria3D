using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla dungeon mechanism enemies:
/// - NPC 70 Spike Ball (AI_020, NPC.cs 20759-20828): noTileCollide/noGravity
///   looping hazard. Initial direction = opposite target X, directionY = 1,
///   ai[3] = 1 + rand(15)*0.1, then vertical phase for int(6s/(0.2s)/2) ticks,
///   horizontal launch (velocity.X = 6s*direction, Y=0, directionY flip),
///   followed by 0.2s acceleration with +/-6s direction flips.
/// - NPC 72 Blazing Wheel (AI_021, NPC.cs 20829-20874): noGravity wall/floor
///   bouncer with constant 6 px/tick velocity; ai[1] toggles rotation sign
///   direction each collision and ai[0]=2 latch flips direction after the
///   blocking collision clears.
/// </summary>
public partial class Enemy
{
    public const float DungeonHazardPixel = 0.03125f;
    public const float SpikeBallSpeedBasePx = 6f;
    public const float SpikeBallAccelBasePx = 0.2f;
    public const float SpikeBallInitSpawnDownPx = 25f; // height 34 / 2 + 8
    public const float SpikeBallInitSpawnDownWorld = SpikeBallInitSpawnDownPx * DungeonHazardPixel;
    public const float BlazingWheelSpeedPx = 6f;
    public const float BlazingWheelRotationStep = 0.13f;
    public const float BlazingWheelLightR = 0.9f;
    public const float BlazingWheelLightG = 0.55f;
    public const float BlazingWheelLightB = 0.2f;

    public struct SpikeBallState
    {
        public float Ai0;       // 0 uninitialized, 1..N vertical phase, -1 loop
        public float Ai3;       // speed scale 1.0..2.4
        public float Direction; // +/-1 horizontal
        public float DirectionY; // +/-1 Terraria Y-down (1 down)
        public Vector3 VelocityPx; // Godot X, Y-up, Z
    }

    public struct BlazingWheelState
    {
        public float Ai0;
        public float Ai1;
        public float Direction;
        public float DirectionY; // Terraria Y-down
        public float RotationRadians;
        public Vector3 VelocityPx; // Godot X, Y-up, Z
    }

    private bool _spikeBallActive;
    private SpikeBallState _spikeBallState;
    private float _spikeBallTickAccumulator;
    private bool _blazingWheelActive;
    private BlazingWheelState _blazingWheelState;
    private float _blazingWheelTickAccumulator;
    private OmniLight3D? _blazingWheelLight;
    private bool _blazingWheelCollideX;
    private bool _blazingWheelCollideY;

    public bool IsSpikeBall => _spikeBallActive;
    public SpikeBallState SpikeBallSnapshot => _spikeBallState;
    public float SpikeBallAi0 => _spikeBallState.Ai0;
    public int SpikeBallLaunchTick => GetSpikeBallLaunchTick(_spikeBallState.Ai3);
    public float SpikeBallScale => _spikeBallState.Ai3;
    public float SpikeBallDirection => _spikeBallState.Direction;
    public float SpikeBallDirectionY => _spikeBallState.DirectionY;
    public Vector3 SpikeBallVelocityPx => _spikeBallState.VelocityPx;

    public bool IsBlazingWheel => _blazingWheelActive;
    public BlazingWheelState BlazingWheelSnapshot => _blazingWheelState;
    public float BlazingWheelAi0 => _blazingWheelState.Ai0;
    public float BlazingWheelAi1 => _blazingWheelState.Ai1;
    public float BlazingWheelDirection => _blazingWheelState.Direction;
    public float BlazingWheelDirectionY => _blazingWheelState.DirectionY;
    public float BlazingWheelRotationRadians => _blazingWheelState.RotationRadians;
    public Vector3 BlazingWheelVelocityPx => _blazingWheelState.VelocityPx;
    public bool BlazingWheelCollideX => _blazingWheelCollideX;
    public bool BlazingWheelCollideY => _blazingWheelCollideY;

    private void ConfigureDungeonHazards()
    {
        _spikeBallActive = TypeId == "SpikeBall";
        _blazingWheelActive = TypeId == "BlazingWheel";
        if (!_spikeBallActive && !_blazingWheelActive) return;
        _spikeBallState = default;
        _spikeBallTickAccumulator = 0f;
        _blazingWheelState = new BlazingWheelState
        {
            Direction = 1f,
            DirectionY = 1f,
        };
        _blazingWheelTickAccumulator = 0f;
        _blazingWheelCollideX = false;
        _blazingWheelCollideY = false;
        IsFlying = true;
        if (_spikeBallActive)
            CollisionMask = 0; // vanilla noTileCollide
        if (_blazingWheelActive)
        {
            // Vanilla AI_021 Lighting.AddLight (NPC.cs 20877-20878): warm
            // orange light centered on the wheel.
            _blazingWheelLight = new OmniLight3D
            {
                Name = "BlazingWheelLight",
                LightColor = new Color(BlazingWheelLightR,
                    BlazingWheelLightG, BlazingWheelLightB),
                LightEnergy = 0.8f,
                OmniRange = 4.5f,
                ShadowEnabled = false,
            };
            AddChild(_blazingWheelLight);
        }
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>
    /// Vanilla AI_020 first tick position.Y += height / 2 + 8 (NPC.cs 20770):
    /// 34 / 2 + 8 = 25 px screen-down, which maps to Godot -Y.
    /// </summary>
    public static Vector3 ApplySpikeBallInitialSpawnOffset(Vector3 centerWorld) =>
        centerWorld + new Vector3(0f, -SpikeBallInitSpawnDownWorld, 0f);

    /// <summary>Vanilla AI_020 first-tick initialization.</summary>
    public static SpikeBallState InitializeSpikeBallState(float targetSideSign, float scale)
    {
        float clampedScale = Mathf.Clamp(scale, 1f, 2.5f);
        float toward = targetSideSign < 0f ? -1f : 1f;
        float direction = -toward; // vanilla direction *= -1
        if (direction == 0f) direction = 1f;
        return new SpikeBallState
        {
            Ai0 = 1f,
            Ai3 = clampedScale,
            Direction = direction,
            DirectionY = 1f,
            VelocityPx = new Vector3(0f, -SpikeBallSpeedBasePx * clampedScale, 0f),
        };
    }

    /// <summary>Vanilla AI_020 launch threshold: (int)(6*scale / (0.2*scale) / 2).</summary>
    public static int GetSpikeBallLaunchTick(float scale) =>
        (int)((SpikeBallSpeedBasePx * scale) / (SpikeBallAccelBasePx * scale) / 2f);

    /// <summary>One fixed 60 Hz AI_020 Spike Ball tick (pure).</summary>
    public static SpikeBallState StepSpikeBallState(SpikeBallState state)
    {
        float speed = SpikeBallSpeedBasePx * state.Ai3;
        float accel = SpikeBallAccelBasePx * state.Ai3;
        int launchTick = GetSpikeBallLaunchTick(state.Ai3);
        if (state.Ai0 >= 1f && state.Ai0 < launchTick)
        {
            state.VelocityPx.Y = -state.DirectionY * speed;
            state.VelocityPx.Z = 0f;
            state.Ai0 += 1f;
            return state;
        }
        if (state.Ai0 >= launchTick)
        {
            state.VelocityPx.Y = 0f;
            state.DirectionY = -state.DirectionY;
            state.VelocityPx.X = speed * state.Direction;
            state.VelocityPx.Z = 0f;
            state.Ai0 = -1f;
            return state;
        }

        float vyTerraria = -state.VelocityPx.Y;
        if (state.DirectionY > 0f)
        {
            if (vyTerraria >= speed)
            {
                state.DirectionY = -state.DirectionY;
                vyTerraria = speed;
            }
        }
        else if (state.DirectionY < 0f && vyTerraria <= -speed)
        {
            state.DirectionY = -state.DirectionY;
            vyTerraria = -speed;
        }

        if (state.Direction > 0f)
        {
            if (state.VelocityPx.X >= speed)
            {
                state.Direction = -state.Direction;
                state.VelocityPx.X = speed;
            }
        }
        else if (state.Direction < 0f && state.VelocityPx.X <= -speed)
        {
            state.Direction = -state.Direction;
            state.VelocityPx.X = -speed;
        }

        state.VelocityPx.X += accel * state.Direction;
        vyTerraria += accel * state.DirectionY;
        state.VelocityPx.Y = -vyTerraria;
        state.VelocityPx.Z = 0f;
        return state;
    }

    private void TickSpikeBall(float dt)
    {
        if (!_spikeBallActive || IsDead || dt <= 0f) return;
        _spikeBallTickAccumulator += dt * 60f;
        int steps = (int)_spikeBallTickAccumulator;
        if (steps <= 0) return;
        _spikeBallTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            if (_spikeBallState.Ai0 == 0f)
            {
                float side = 0f;
                if (Player != null && GodotObject.IsInstanceValid(Player))
                    side = Mathf.Sign(Player.GlobalPosition.X - GlobalPosition.X);
                float scale = 1f + GD.RandRange(0, 14) * 0.1f;
                _spikeBallState = InitializeSpikeBallState(side, scale);
                GlobalPosition =
                    ApplySpikeBallInitialSpawnOffset(GlobalPosition);
            }
            else
            {
                _spikeBallState = StepSpikeBallState(_spikeBallState);
            }
            GlobalPosition += _spikeBallState.VelocityPx * DungeonHazardPixel;
        }
    }

    /// <summary>One fixed 60 Hz AI_021 Blazing Wheel tick (pure).</summary>
    public static BlazingWheelState StepBlazingWheelState(BlazingWheelState state,
        float targetSideSign, bool collideX, bool collideY)
    {
        if (state.Direction == 0f)
            state.Direction = 1f;
        if (state.DirectionY == 0f)
            state.DirectionY = 1f;
        if (state.Ai0 == 0f)
        {
            if (targetSideSign != 0f)
                state.Direction = targetSideSign < 0f ? -1f : 1f;
            state.DirectionY = 1f;
            state.Ai0 = 1f;
        }

        if (state.Ai1 == 0f)
        {
            state.RotationRadians += state.Direction * state.DirectionY * BlazingWheelRotationStep;
            if (collideY)
                state.Ai0 = 2f;
            if (!collideY && state.Ai0 == 2f)
            {
                state.Direction = -state.Direction;
                state.Ai1 = 1f;
                state.Ai0 = 1f;
            }
            if (collideX)
            {
                state.DirectionY = -state.DirectionY;
                state.Ai1 = 1f;
            }
        }
        else
        {
            state.RotationRadians -= state.Direction * state.DirectionY * BlazingWheelRotationStep;
            if (collideX)
                state.Ai0 = 2f;
            if (!collideX && state.Ai0 == 2f)
            {
                state.DirectionY = -state.DirectionY;
                state.Ai1 = 0f;
                state.Ai0 = 1f;
            }
            if (collideY)
            {
                state.Direction = -state.Direction;
                state.Ai1 = 0f;
            }
        }

        state.VelocityPx = new Vector3(
            BlazingWheelSpeedPx * state.Direction,
            -BlazingWheelSpeedPx * state.DirectionY,
            0f);
        return state;
    }

    private void TickBlazingWheel(float dt)
    {
        if (!_blazingWheelActive || IsDead || dt <= 0f) return;
        _blazingWheelTickAccumulator += dt * 60f;
        int steps = (int)_blazingWheelTickAccumulator;
        if (steps <= 0) return;
        _blazingWheelTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            float side = 0f;
            if (Player != null && GodotObject.IsInstanceValid(Player))
                side = Mathf.Sign(Player.GlobalPosition.X - GlobalPosition.X);
            _blazingWheelState = StepBlazingWheelState(
                _blazingWheelState, side, _blazingWheelCollideX, _blazingWheelCollideY);
            _blazingWheelCollideX = false;
            _blazingWheelCollideY = false;
            Vector3 motion = new(
                _blazingWheelState.VelocityPx.X * DungeonHazardPixel,
                _blazingWheelState.VelocityPx.Y * DungeonHazardPixel,
                0f);
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (Mathf.Abs(normal.X) > 0.1f || Mathf.Abs(normal.Z) > 0.1f)
                    _blazingWheelCollideX = true;
                if (Mathf.Abs(normal.Y) > 0.1f)
                    _blazingWheelCollideY = true;
            }
        }
        // Vanilla rotation is screen-space clockwise; map to Godot -Z roll.
        _model3d?.SetRollRadians(-_blazingWheelState.RotationRadians);
    }

    public void ResetSpikeBallStateForTest(float ai0, float direction, float directionY,
        float scale, Vector3 velocityPx)
    {
        _spikeBallState = new SpikeBallState
        {
            Ai0 = ai0,
            Direction = direction,
            DirectionY = directionY,
            Ai3 = scale,
            VelocityPx = velocityPx,
        };
        _spikeBallTickAccumulator = 0f;
    }

    public void AdvanceSpikeBallForTest(int ticks)
    {
        if (!_spikeBallActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            _spikeBallState = StepSpikeBallState(_spikeBallState);
            GlobalPosition += _spikeBallState.VelocityPx * DungeonHazardPixel;
        }
    }

    public void ResetBlazingWheelStateForTest(float direction, float directionY)
    {
        _blazingWheelState = new BlazingWheelState
        {
            Ai0 = 1f,
            Ai1 = 0f,
            Direction = direction,
            DirectionY = directionY,
            VelocityPx = new Vector3(
                BlazingWheelSpeedPx * direction,
                -BlazingWheelSpeedPx * directionY,
                0f),
        };
        _blazingWheelTickAccumulator = 0f;
        _blazingWheelCollideX = false;
        _blazingWheelCollideY = false;
        _model3d?.SetRollRadians(0f);
    }
}
