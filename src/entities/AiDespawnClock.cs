using System;
using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC.CheckActive (NPC.cs 64907-65000) inactivity/despawn clock:
/// activeTime 750 ticks, awake rectangle sWidth/2+width by sHeight/2+height,
/// active-range rectangle 2.1*sWidth by 2.1*sHeight, timeLeft reset while a
/// player overlaps the awake rectangle (clearing despawnEncouraged), one decrement
/// per tick, and removal only when timeLeft &lt;= 0 outside the active range.
/// </summary>
public sealed class AiDespawnClock
{
    public const int ActiveTimeTicks = 750;
    public const float ScreenWidthPx = 1920f;
    public const float ScreenHeightPx = 1200f;
    public const float ActiveRangeScale = 2.1f;
    public const float PlayerHalfWidthPx = 10f;
    public const float PlayerHalfHeightPx = 21f;
    public const float WorldPerPixel = Constants.BlockSize / 16f;

    public struct State
    {
        public int TimeLeft;
        public bool DespawnEncouraged;
    }

    public State Current;

    public AiDespawnClock()
    {
        Reset();
    }

    public int TimeLeft => Current.TimeLeft;
    public bool DespawnEncouraged => Current.DespawnEncouraged;

    public void Reset() => Current = new State { TimeLeft = ActiveTimeTicks };

    public void SetState(int timeLeft, bool encouraged)
    {
        Current.TimeLeft = timeLeft;
        Current.DespawnEncouraged = encouraged;
    }

    public void Encourage(int despawnTime)
    {
        if (Current.TimeLeft > despawnTime)
            Current.TimeLeft = despawnTime;
        Current.DespawnEncouraged = true;
    }

    public void Discourage(int despawnTime)
    {
        if (Current.TimeLeft < despawnTime)
            Current.TimeLeft = despawnTime;
        Current.DespawnEncouraged = false;
    }

    public bool Step(Vector3 npcCenter, Vector3 playerCenter,
        float npcHalfWidthWorld, float npcHalfHeightWorld)
    {
        float px = WorldPerPixel;
        float awakeHalfX = (ScreenWidthPx * 0.5f + npcHalfWidthWorld / px +
            PlayerHalfWidthPx) * px;
        float awakeHalfY = (ScreenHeightPx * 0.5f + npcHalfHeightWorld / px +
            PlayerHalfHeightPx) * px;
        float activeHalfX = ScreenWidthPx * ActiveRangeScale * px;
        float activeHalfY = ScreenHeightPx * ActiveRangeScale * px;
        Vector3 delta = playerCenter - npcCenter;
        bool awake = MathF.Abs(delta.X) <= awakeHalfX &&
            MathF.Abs(delta.Z) <= awakeHalfX &&
            MathF.Abs(delta.Y) <= awakeHalfY;
        bool active = MathF.Abs(delta.X) <= activeHalfX &&
            MathF.Abs(delta.Z) <= activeHalfX &&
            MathF.Abs(delta.Y) <= activeHalfY;
        return StepState(ref Current, awake, active, exempt: false);
    }

    public static bool StepState(ref State state, bool playerInAwakeRect,
        bool playerInActiveRange, bool exempt = false)
    {
        if (exempt)
        {
            state = new State { TimeLeft = ActiveTimeTicks };
            return false;
        }
        if (playerInAwakeRect)
        {
            state.TimeLeft = ActiveTimeTicks;
            state.DespawnEncouraged = false;
        }
        state.TimeLeft -= 1;
        return state.TimeLeft <= 0 && !playerInActiveRange;
    }
}
