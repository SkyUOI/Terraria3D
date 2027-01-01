using System;

namespace Terraria3D.entities;

/// <summary>
/// Pure fixed-60Hz state machines for vanilla NPC 384 Force Bubble AI_072
/// (NPC.cs 29569-29585) and the NPC 383 Martian Officer bubble lifecycle
/// (NPC.cs 47608-47631). 2D pixels use Terraria's +X right / +Y down screen space.
/// </summary>
public partial class MartianForceBubble
{
    public const int Ai072NpcId = 384;
    public const int Ai072OwnerNpcId = 383;
    public const int Ai072RespawnCooldownTicks = 180;
    public const int Ai072DeathDustCount = 70;
    public const float Ai072LightR = 0.1f;
    public const float Ai072LightG = 0.5f;
    public const float Ai072LightB = 0.7f;
    public const int Ai072WidthPx = 18;
    public const int Ai072HeightPx = 40;
    public const int Ai072LifeMax = 1000;
    public const int Ai072Defense = 20;

    public enum Ai072Mode
    {
        Following = 0,
        Vanished = 1,
    }

    public struct Ai072State
    {
        public float Ai0;
        public bool Active;
        public Ai072Mode Mode;
        public bool ZeroVelocity;
    }

    public struct Ai072Context
    {
        public bool OwnerActive;
        public bool OwnerTypeIsOfficer383;
    }

    public sealed class Ai072Events
    {
        public bool FollowOwner;
        public bool ZeroVelocity;
        public bool AddLight;
        public bool RunHitEffect;
        public bool SetLifeZero;
        public bool Deactivate;

        public void Reset()
        {
            FollowOwner = false;
            ZeroVelocity = false;
            AddLight = false;
            RunHitEffect = false;
            SetLifeZero = false;
            Deactivate = false;
        }
    }

    /// <summary>
    /// One fixed tick of AI_072: an active NPC 383 owner makes the bubble snap to
    /// owner center, zero velocity and emit cyan light (0.1, 0.5, 0.7). Otherwise
    /// life = 0, HitEffect runs (70x dust 226 on death) and the bubble deactivates.
    /// </summary>
    public static Ai072State StepAi072(Ai072State state, in Ai072Context ctx,
        Ai072Events events)
    {
        events.Reset();
        if (ctx.OwnerActive && ctx.OwnerTypeIsOfficer383)
        {
            state.Mode = Ai072Mode.Following;
            state.Active = true;
            state.ZeroVelocity = true;
            events.FollowOwner = true;
            events.ZeroVelocity = true;
            events.AddLight = true;
            return state;
        }

        state.Mode = Ai072Mode.Vanished;
        state.Active = false;
        state.ZeroVelocity = false;
        events.SetLifeZero = true;
        events.RunHitEffect = true;
        events.Deactivate = true;
        return state;
    }

    /// <summary>
    /// Vanilla HitEffect 384 hit iteration count: loop while i &lt; dmg / lifeMax * 50.
    /// </summary>
    public static int Ai072HitDustIterations(int damage, int lifeMax)
    {
        if (damage <= 0 || lifeMax <= 0) return 0;
        int count = 0;
        while (count < damage / (double)lifeMax * 50.0)
            count++;
        return count;
    }

    public static int Ai072HitDustCount(int damage, int lifeMax) =>
        Math.Max(1, Ai072HitDustIterations(damage, lifeMax));

    public struct OfficerBubbleState
    {
        /// <summary>Vanilla ai[2] != 0: slot points at the live bubble NPC.</summary>
        public bool BubbleSlotAssigned;
        /// <summary>Vanilla localAI[0]: 0 ready, -1 linked, then 180..0 cooldown.</summary>
        public float LocalAi0;
        /// <summary>Vanilla dontTakeDamage while the linked bubble is active.</summary>
        public bool Immune;
    }

    public struct OfficerBubbleContext
    {
        public bool BubbleActive;
        public bool CanSpawn;
    }

    public sealed class OfficerBubbleEvents
    {
        public bool SpawnBubble;
        public bool ImmuneChanged;
        public bool Immune;
        public bool ClearSlot;
        public bool CooldownStarted;
        public bool CooldownTicked;
        public int CooldownRemaining;

        public void Reset()
        {
            SpawnBubble = false;
            ImmuneChanged = false;
            Immune = false;
            ClearSlot = false;
            CooldownStarted = false;
            CooldownTicked = false;
            CooldownRemaining = 0;
        }
    }

    /// <summary>
    /// One fixed tick of NPC 383's post-AI bubble lifecycle (NPC.cs 47608-47631):
    /// deploy at ai[2]==0 &amp; localAI[0]==0, stay immune while the linked bubble is
    /// active, otherwise clear ai[2], start localAI[0]=180 and decrement 1/tick.
    /// The bubble redeploys on the tick after localAI[0] reaches 0.
    /// </summary>
    public static OfficerBubbleState StepOfficerBubble(OfficerBubbleState state,
        in OfficerBubbleContext ctx, OfficerBubbleEvents events)
    {
        events.Reset();
        bool previousImmune = state.Immune;

        if (!state.BubbleSlotAssigned && state.LocalAi0 == 0f && ctx.CanSpawn)
        {
            events.SpawnBubble = true;
            state.BubbleSlotAssigned = true;
            state.LocalAi0 = -1f;
        }

        bool bubbleActive = ctx.BubbleActive ||
            (events.SpawnBubble && ctx.CanSpawn);
        if (state.BubbleSlotAssigned && bubbleActive)
        {
            state.Immune = true;
        }
        else
        {
            state.Immune = false;
            if (state.BubbleSlotAssigned)
                events.ClearSlot = true;
            state.BubbleSlotAssigned = false;
            if (state.LocalAi0 == -1f)
            {
                state.LocalAi0 = Ai072RespawnCooldownTicks;
                events.CooldownStarted = true;
            }
            if (state.LocalAi0 > 0f)
            {
                state.LocalAi0 -= 1f;
                events.CooldownTicked = true;
            }
        }

        events.Immune = state.Immune;
        events.ImmuneChanged = previousImmune != state.Immune;
        events.CooldownRemaining = (int)state.LocalAi0;
        return state;
    }
}
