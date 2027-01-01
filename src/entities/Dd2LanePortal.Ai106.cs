using System;
using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla NPC 549 DD2 lane portal AI_106 (NPC.cs 34623-34689).
/// Pure fixed-60Hz state machine; runtime hooks live in Dd2LanePortal.cs.
/// </summary>
public partial class Dd2LanePortal
{
    public const float Ai106IdleLoopLocalAi = 150f;
    public const float Ai106CloseTick = 550f;
    public const float Ai106ScaleStartTick = 500f;
    public const float Ai106ScaleEndTick = 600f;
    public const float Ai106MinScale = 0.05f;
    public const float Ai106CloseMaxLocalAi = 180f;
    public const int Ai106SlotInvalid = -1;

    public struct Ai106State
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float LocalAI0;
        public float LocalAI3;
        public float Scale;
        public bool DontTakeDamage;
    }

    public struct Ai106Context
    {
        public bool EnemySpawningIsOnHold;
        public int LaneSpawnRate;
        public bool CrystalExists;
        public bool IsServerSide;
        public bool IdleSoundActive;
    }

    public struct Ai106Events
    {
        public bool LightActive;
        public bool OpenSound;
        public bool IdleLoopStart;
        public bool UpdateIdleLoopVolume;
        public float IdleLoopVolume;
        public bool SpawnMonster;
        public bool LeftGate;
        public bool NetUpdate;
        public bool FinishDeath;
        public bool StopIdleLoop;
        public bool ScaleChanged;

        public void Reset()
        {
            LightActive = false;
            OpenSound = false;
            IdleLoopStart = false;
            UpdateIdleLoopVolume = false;
            IdleLoopVolume = 1f;
            SpawnMonster = false;
            LeftGate = true;
            NetUpdate = false;
            FinishDeath = false;
            StopIdleLoop = false;
            ScaleChanged = false;
        }
    }

    private static float Ai106Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Ai106GetLerpValue(float from, float to, float t, bool clamped = true)
    {
        float value = (t - from) / (to - from);
        return clamped ? Math.Clamp(value, 0f, 1f) : value;
    }

    public static Ai106State CreateAi106State(bool leftGate) => new()
    {
        Ai0 = 0f,
        Ai1 = 0f,
        Ai2 = leftGate ? 0f : 1f,
        LocalAI0 = 0f,
        LocalAI3 = Ai106SlotInvalid,
        Scale = 1f,
        DontTakeDamage = true,
    };

    /// <summary>Vanilla StartVictoryScene / AI_105 loss portal assignment.</summary>
    public static Ai106State BeginAi106Close(Ai106State state)
    {
        state.Ai1 = 1f;
        state.Ai0 = 0f;
        state.DontTakeDamage = true;
        return state;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_106 (DD2 lane portal, NPC 549).</summary>
    public static Ai106State StepAi106Portal(Ai106State state, in Ai106Context ctx,
        ref Ai106Events events)
    {
        events.Reset();
        bool leftGate = state.Ai2 == 0f;
        // Lane portals never fade in AI_106: alpha stays 0 and AddLight runs every tick.
        events.LightActive = true;

        if (state.Ai1 == 0f)
        {
            if (state.LocalAI0 == 0f)
            {
                events.OpenSound = true;
                state.LocalAI3 = Ai106SlotInvalid;
            }

            if (state.LocalAI0 > Ai106IdleLoopLocalAi && !ctx.IdleSoundActive)
                events.IdleLoopStart = true;

            if (!ctx.EnemySpawningIsOnHold)
                state.Ai0++;

            int laneSpawnRate = Math.Max(1, ctx.LaneSpawnRate);
            if (state.Ai0 >= laneSpawnRate)
            {
                if (state.Ai0 >= laneSpawnRate * 3)
                    state.Ai0 = 0f;

                events.NetUpdate = true;
                if (ctx.IsServerSide && (int)state.Ai0 % laneSpawnRate == 0)
                {
                    events.SpawnMonster = true;
                    events.LeftGate = leftGate;
                    if (ctx.EnemySpawningIsOnHold)
                        state.Ai0++;
                }
            }

            state.LocalAI0++;
            if (state.LocalAI0 > Ai106CloseMaxLocalAi)
                state.LocalAI0 = Ai106CloseMaxLocalAi;

            if (ctx.IsServerSide && state.LocalAI0 >= Ai106CloseMaxLocalAi)
            {
                if (ctx.CrystalExists)
                {
                    state.DontTakeDamage = true;
                    return state;
                }

                state.Ai1 = 1f;
                state.Ai0 = 0f;
                state.DontTakeDamage = true;
            }
        }
        else if (state.Ai1 == 1f)
        {
            state.Ai0++;
            float previousScale = state.Scale;
            state.Scale = Ai106Lerp(1f, Ai106MinScale,
                Ai106GetLerpValue(Ai106ScaleStartTick, Ai106ScaleEndTick, state.Ai0, clamped: true));
            events.ScaleChanged = previousScale != state.Scale;

            if (!ctx.IdleSoundActive)
                events.IdleLoopStart = true;
            events.UpdateIdleLoopVolume = true;
            events.IdleLoopVolume = state.Scale;

            if (state.Ai0 >= Ai106CloseTick)
            {
                state.DontTakeDamage = false;
                events.FinishDeath = true;
                events.StopIdleLoop = true;
            }
        }

        return state;
    }
}
