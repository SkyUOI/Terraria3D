using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 406 Mini Star Cell (StardustCellSmall, NPC.cs SetDefaults
/// 12645-12656, AI_095 33276-33317). noGravity flyer: each 60 Hz tick, if
/// speed > 4 px/tick velocity *= 0.95, then velocity *= 0.99 overall; ai[0]
/// increments, scale = 1 + 0.3 * clamp(ai[0]/300, 0, 1); at ai[0] >= 300 it
/// transforms into NPC 405 StardustCellBig, preserving current health ratio.
/// Otherwise rotation += velocity.X * 0.1 (state only). Dust ring effects
/// for ai[0] > 20 are omitted. Spawn velocities use the vanilla Big Star Cell
/// death range of 3..7 px/tick in a random direction.
/// </summary>
public partial class LunarEnemy
{
    public struct Ai095State
    {
        public float Ai0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public float Scale;
        public float Rotation;
        public bool TransformReady;
    }

    public const float Ai095Pixel = 0.03125f;
    public const float Ai095LifetimeTicks = 300f;
    public const float Ai095MaxSpeedPx = 4f;
    public const float Ai095OverSpeedDamp = 0.95f;
    public const float Ai095Damp = 0.99f;
    public const float Ai095MaxScaleGrowth = 0.3f;
    public const float Ai095RotationFactor = 0.1f;
    public const float Ai095SpawnSpeedMinPx = 3f;
    public const float Ai095SpawnSpeedRangePx = 4f;

    private bool _ai095Active;
    private Ai095State _ai095State;
    private float _ai095TickAccumulator;

    public bool IsAi095StardustCellSmall => _ai095Active;
    public float Ai095Ai0 => _ai095State.Ai0;
    public Vector3 Ai095VelocityPx => _ai095State.VelocityPx;
    public float Ai095Scale => _ai095State.Scale;
    public float Ai095RotationRadians => _ai095State.Rotation;
    public int Ai095TransformCount { get; private set; }

    private void ConfigureLunarAi095()
    {
        _ai095Active = TypeId == "StardustCellSmall";
        if (!_ai095Active) return;
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        float vertical = (float)GD.RandRange(-1.0, 1.0);
        float horizontal = Mathf.Sqrt(Mathf.Max(0f, 1f - vertical * vertical));
        Vector3 dir = new(Mathf.Cos(angle) * horizontal, vertical,
            Mathf.Sin(angle) * horizontal);
        float speed = Ai095SpawnSpeedMinPx +
            (float)GD.RandRange(0.0, Ai095SpawnSpeedRangePx);
        _ai095State = new Ai095State
        {
            VelocityPx = dir * speed,
            Scale = 1f,
        };
        _ai095TickAccumulator = 0f;
        Ai095TransformCount = 0;
    }

    /// <summary>One fixed 60 Hz AI_095 tick (pure).</summary>
    public static Ai095State StepAi095State(Ai095State state)
    {
        state.TransformReady = false;
        if (state.VelocityPx.Length() > Ai095MaxSpeedPx)
            state.VelocityPx *= Ai095OverSpeedDamp;
        state.VelocityPx *= Ai095Damp;
        state.Ai0 += 1f;
        float progress = Mathf.Clamp(state.Ai0 / Ai095LifetimeTicks, 0f, 1f);
        state.Scale = 1f + Ai095MaxScaleGrowth * progress;
        if (state.Ai0 >= Ai095LifetimeTicks)
        {
            state.TransformReady = true;
            return state;
        }
        state.Rotation += state.VelocityPx.X * Ai095RotationFactor;
        return state;
    }

    private bool TryTickLunarAi095(float dt)
    {
        if (!_ai095Active || IsDead) return false;
        _ai095TickAccumulator += dt * 60f;
        int steps = (int)_ai095TickAccumulator;
        if (steps <= 0) return true;
        _ai095TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi095RuntimeTick();
            if (IsQueuedForDeletion()) return true;
        }
        return true;
    }

    private void StepLunarAi095RuntimeTick()
    {
        _ai095State = StepAi095State(_ai095State);
        if (_ai095State.TransformReady)
        {
            TryTransformLunarAi095ToBig();
            return;
        }
        GlobalPosition += _ai095State.VelocityPx * Ai095Pixel;
    }

    private bool TryTransformLunarAi095ToBig()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.SpawnManager == null || main.Network?.IsClient == true)
            return false;
        int oldHp = Mathf.Max(1, Health?.CurrentHealth ?? 1);
        int oldMax = Mathf.Max(1, Health?.MaxHealth ?? 1);
        var big = main.SpawnManager.SpawnLunarEnemy("StardustCellBig", GlobalPosition, PillarTypeId);
        if (big == null) return false;
        if (big.Health != null)
        {
            int newMax = Mathf.Max(1, big.Health.MaxHealth);
            int scaled = Mathf.Max(1, Mathf.RoundToInt(oldHp * (float)newMax / oldMax));
            big.Health.CurrentHealth = Mathf.Min(newMax, scaled);
        }
        Ai095TransformCount++;
        QueueFree();
        return true;
    }

    public void ResetLunarAi095StateForTest(Vector3 velocityPx, float ai0 = 0f)
    {
        _ai095State = new Ai095State
        {
            Ai0 = ai0,
            VelocityPx = velocityPx,
            Scale = 1f + Ai095MaxScaleGrowth *
                Mathf.Clamp(ai0 / Ai095LifetimeTicks, 0f, 1f),
        };
        _ai095TickAccumulator = 0f;
        Ai095TransformCount = 0;
    }

    public void AdvanceLunarAi095ForTest(int ticks)
    {
        if (!_ai095Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi095RuntimeTick();
        }
    }
}
