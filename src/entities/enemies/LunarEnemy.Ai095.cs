using System;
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
        public int DustAttempts;
        public int DustSpawned;
        public float DustRingRadiusPx;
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
    public int Ai095DustSpawnedTotal { get; private set; }
    public int Ai095DustBurstTicks { get; private set; }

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
        Ai095DustSpawnedTotal = 0;
        Ai095DustBurstTicks = 0;
        CollisionMask = 1;
    }

    /// <summary>One fixed 60 Hz AI_095 tick (pure).</summary>
    public static Ai095State StepAi095State(Ai095State state,
        Func<int, int, int>? nextInt = null)
    {
        state.TransformReady = false;
        state.DustAttempts = 0;
        state.DustSpawned = 0;
        state.DustRingRadiusPx = 0f;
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
        if (state.Ai0 > 20f)
        {
            int num1398 = (int)(state.Ai0 / (Ai095LifetimeTicks / 2f));
            state.DustAttempts = num1398 + 1;
            state.DustRingRadiusPx = 12f - num1398 * 2f;
            if (nextInt != null)
            {
                for (int i = 0; i < num1398 + 1; i++)
                {
                    if (nextInt(0, 2) != 0)
                        state.DustSpawned++;
                }
            }
        }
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
        _ai095State = StepAi095State(_ai095State,
            (min, max) => GD.RandRange(min, max - 1));
        if (_ai095State.DustSpawned > 0)
        {
            Ai095DustSpawnedTotal += _ai095State.DustSpawned;
            Ai095DustBurstTicks++;
            var main = GetTree()?.CurrentScene as Main;
            if (main != null && main.Network?.IsClient != true)
            {
                Terraria3D.entities.VanillaDustBurst.Spawn(main, GlobalPosition,
                    226, _ai095State.DustSpawned, 1.5f, 0.8f, 0.7f, 0.5f,
                    "lunar_enemy_dust", true);
            }
        }
        if (_ai095State.TransformReady)
        {
            TryTransformLunarAi095ToBig();
            return;
        }
        Scale = Vector3.One * _ai095State.Scale;
        Rotation = new Vector3(0f, Rotation.Y, _ai095State.Rotation);
        Vector3 motion = _ai095State.VelocityPx * Ai095Pixel;
        if (CollisionMask != 0)
        {
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (Mathf.Abs(normal.X) > 0.01f)
                    _ai095State.VelocityPx.X *= -0.5f;
                if (Mathf.Abs(normal.Y) > 0.01f)
                    _ai095State.VelocityPx.Y *= -0.5f;
                if (Mathf.Abs(normal.Z) > 0.01f)
                    _ai095State.VelocityPx.Z *= -0.5f;
            }
        }
        else
        {
            GlobalPosition += motion;
        }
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
        Ai095DustSpawnedTotal = 0;
        Ai095DustBurstTicks = 0;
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
