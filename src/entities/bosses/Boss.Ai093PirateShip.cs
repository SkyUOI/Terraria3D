using System;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla NPC 491 Flying Dutchman AI_093 (NPC.cs 32815-32910).
/// Fixed-Z side-view mapping: screen X -> world X, screen Y down -> -Godot Y.
/// Pure fixed-60Hz state machine; runtime integration lives in PirateShipBehaviors.cs.
/// </summary>
public partial class Boss
{
    public const float Ai093Pixel = 0.03125f;
    public const float Ai093WidthPx = 350f;
    public const float Ai093HeightPx = 120f;
    public const float Ai093HoverMinPx = 350f;
    public const float Ai093HoverMaxPx = 450f;
    public const float Ai093HoverMaxVelocityPx = 4f;
    public const float Ai093HoverLerp = 0.05f;
    public const float Ai093HoverDamp = 0.95f;
    public const float Ai093HorizontalRangePx = 300f;
    public const float Ai093MaxHorizontalSpeedPx = 6f;
    public const float Ai093HorizontalAccelPx = 0.06f;
    public const float Ai093RotationFactor = 0.025f;
    public const int Ai093PirateSpawnDenominator = 300;
    public const int Ai093CannonCount = 4;
    public const float Ai093CannonSlotSpacingPx = 40f;
    public const float Ai093CannonSpawnBaseOffsetPx = -150f;
    public const float Ai093AnimationModulo = 64f;
    public const float Ai093PirateTimeLeftTicks = 600f;
    public const int Ai093CannonWidthPx = 30;
    public const int Ai093CannonHeightPx = 30;

    public static readonly int[] Ai093PirateIds = [213, 215, 214, 212];

    public delegate int Ai093NextInt(int minInclusive, int maxExclusive);
    public delegate float Ai093NextFloat();

    public struct Ai093State
    {
        public float CenterXPx;
        public float CenterYScreenPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float LocalAI0;
        public float LocalAI3;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
    }

    public struct Ai093Context
    {
        public bool TargetAvailable;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
        public float GroundGapPx;
        public int CannonsAliveMask;
        public bool IsServerSide;
    }

    public struct Ai093Events
    {
        public bool SpawnCannons;
        public bool Die;
        public bool SpawnPirate;
        public int PirateNpcId;
        public float PirateOriginXPx;
        public float PirateOriginYScreenPx;
        public float PirateVelocityXPx;
        public float PirateVelocityYScreenPx;
        public float PirateTimeLeftTicks;
        public int Dust228Count;
        public bool TargetUpdated;
        public bool NetUpdate;
        public bool Moved;

        public void Reset()
        {
            SpawnCannons = false;
            Die = false;
            SpawnPirate = false;
            PirateNpcId = 0;
            PirateOriginXPx = 0f;
            PirateOriginYScreenPx = 0f;
            PirateVelocityXPx = 0f;
            PirateVelocityYScreenPx = 0f;
            PirateTimeLeftTicks = 0f;
            Dust228Count = 0;
            TargetUpdated = false;
            NetUpdate = false;
            Moved = false;
        }
    }

    private static float Ai093Lerp(float from, float to, float amount) =>
        from + (to - from) * amount;

    private static Vector2 Ai093Rotate(float x, float y, float angle)
    {
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        return new Vector2(x * cos - y * sin, x * sin + y * cos);
    }

    public static Ai093State CreateAi093State(Vector3 worldPosition)
    {
        var state = new Ai093State
        {
            CenterXPx = worldPosition.X / Ai093Pixel,
            CenterYScreenPx = -worldPosition.Y / Ai093Pixel,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
            Rotation = 0f,
            Direction = 1,
            SpriteDirection = 0,
            LocalAI0 = 0f,
            LocalAI3 = 0f,
            Ai0 = -1f,
            Ai1 = -1f,
            Ai2 = -1f,
            Ai3 = -1f,
        };
        return state;
    }

    /// <summary>Initial NPC 492 center after AI_093 NewNPC placement (before its first anchor tick).</summary>
    public static Vector2 Ai093InitialCannonCenterPx(in Ai093State state, int slot)
    {
        float centerX = state.CenterXPx + slot * Ai093CannonSlotSpacingPx + Ai093CannonSpawnBaseOffsetPx +
            Ai093CannonWidthPx * 0.5f;
        float centerY = state.CenterYScreenPx + Ai093CannonHeightPx * 0.5f;
        return new Vector2(centerX, centerY);
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_093 (Flying Dutchman, NPC 491).</summary>
    public static Ai093State StepAi093PirateShip(Ai093State state, in Ai093Context ctx,
        Ai093NextInt nextInt, Ai093NextFloat nextFloat, ref Ai093Events events)
    {
        events.Reset();

        if (ctx.IsServerSide && state.LocalAI0 == 0f)
        {
            state.LocalAI0 = 1f;
            events.SpawnCannons = true;
            events.NetUpdate = true;
            for (int slot = 0; slot < Ai093CannonCount; slot++)
                SetCannonSlot(ref state, slot, slot);
        }

        bool flag101 = true;
        int aliveMask = ctx.CannonsAliveMask;
        if (events.SpawnCannons)
            aliveMask = 0xF;
        for (int slot = 0; slot < Ai093CannonCount; slot++)
        {
            float slotValue = GetCannonSlot(in state, slot);
            bool alive = (aliveMask & (1 << slot)) != 0;
            if (slotValue >= 0f && !alive)
            {
                SetCannonSlot(ref state, slot, -1);
                events.NetUpdate = true;
            }
            else if (slotValue >= 0f && alive)
            {
                flag101 = false;
            }
            else if (slotValue < 0f && alive)
            {
                // First tick after spawning cannons keeps the vanilla NewNPC slot indices.
                SetCannonSlot(ref state, slot, slot);
                flag101 = false;
            }
        }

        if (flag101)
        {
            events.Die = true;
            return state;
        }

        if (ctx.IsServerSide && nextInt(0, Ai093PirateSpawnDenominator) == 0)
        {
            float randomX = nextFloat();
            float randomY = nextFloat();
            float localX = (randomX - 0.5f) * (Ai093WidthPx - 70f);
            float localY = (randomY - 0.5f) * 20f - Ai093HeightPx * 0.5f - 20f;
            Vector2 origin = Ai093Rotate(localX, localY, state.Rotation);
            origin.X += state.CenterXPx;
            origin.Y += state.CenterYScreenPx;
            int pirateIndex = Math.Clamp(nextInt(0, Ai093PirateIds.Length), 0, Ai093PirateIds.Length - 1);
            int pirateId = Ai093PirateIds[pirateIndex];
            float velocityX = (nextFloat() - 0.5f) * 5f;
            float velocityY = -8.01f;
            events.SpawnPirate = true;
            events.PirateNpcId = pirateId;
            events.PirateOriginXPx = origin.X;
            events.PirateOriginYScreenPx = origin.Y;
            events.PirateVelocityXPx = velocityX + state.VelocityXPx;
            events.PirateVelocityYScreenPx = velocityY + state.VelocityYScreenPx;
            events.PirateTimeLeftTicks = Ai093PirateTimeLeftTicks;
        }

        state.LocalAI3 += 1f;
        if (state.LocalAI3 >= Ai093AnimationModulo)
            state.LocalAI3 = 0f;

        if (ctx.TargetAvailable)
        {
            state.Direction = ctx.TargetCenterXPx - state.CenterXPx < 0f ? -1 : 1;
            events.TargetUpdated = true;
        }

        if (ctx.GroundGapPx < Ai093HoverMinPx)
        {
            float desired = ctx.GroundGapPx - Ai093HoverMinPx;
            if (desired < -Ai093HoverMaxVelocityPx)
                desired = -Ai093HoverMaxVelocityPx;
            state.VelocityYScreenPx = Ai093Lerp(state.VelocityYScreenPx, desired, Ai093HoverLerp);
        }
        else if (ctx.GroundGapPx > Ai093HoverMaxPx)
        {
            float desired = ctx.GroundGapPx - Ai093HoverMinPx;
            if (desired > Ai093HoverMaxVelocityPx)
                desired = Ai093HoverMaxVelocityPx;
            state.VelocityYScreenPx = Ai093Lerp(state.VelocityYScreenPx, desired, Ai093HoverLerp);
        }
        else
        {
            state.VelocityYScreenPx *= Ai093HoverDamp;
        }

        if (ctx.TargetAvailable)
        {
            float dx = ctx.TargetCenterXPx - state.CenterXPx;
            if (MathF.Abs(dx) >= Ai093HorizontalRangePx &&
                (MathF.Abs(state.VelocityXPx) < Ai093MaxHorizontalSpeedPx ||
                 Math.Sign(state.VelocityXPx) != state.Direction))
            {
                state.VelocityXPx += state.Direction * Ai093HorizontalAccelPx;
            }
        }

        state.Rotation = state.VelocityXPx * Ai093RotationFactor;
        state.SpriteDirection = -Math.Sign(state.VelocityXPx);

        int dustCount = 0;
        for (int i = 0; i < 2; i++)
        {
            if (nextInt(0, 2) != 0)
                dustCount++;
        }
        events.Dust228Count = dustCount;

        state.CenterXPx += state.VelocityXPx;
        state.CenterYScreenPx += state.VelocityYScreenPx;
        events.Moved = true;
        return state;
    }

    private static float GetCannonSlot(in Ai093State state, int slot) => slot switch
    {
        0 => state.Ai0,
        1 => state.Ai1,
        2 => state.Ai2,
        3 => state.Ai3,
        _ => -1f,
    };

    private static void SetCannonSlot(ref Ai093State state, int slot, float value)
    {
        switch (slot)
        {
            case 0: state.Ai0 = value; break;
            case 1: state.Ai1 = value; break;
            case 2: state.Ai2 = value; break;
            case 3: state.Ai3 = value; break;
        }
    }
}
