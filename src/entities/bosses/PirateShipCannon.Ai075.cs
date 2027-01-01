using System;
using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla NPC 492 Flying Dutchman cannon AI_075 type-492 branch (NPC.cs 30082-30226).
/// Anchored to NPC 491 with vanilla screen-space offset (-122 + 68*slot, -6) px,
/// rotated by parent rotation and flipped by parent spriteDirection. Fires Projectile 240
/// (damage 30 classic) at ai[3] >= 240; otherwise updates 8-direction aim ai[2].
/// </summary>
public partial class PirateShipCannon
{
    public const float Ai075ShipWidthPx = 30f;
    public const float Ai075ShipHeightPx = 30f;
    public const float Ai075AnchorBaseXPx = -122f;
    public const float Ai075AnchorStepXPx = 68f;
    public const float Ai075AnchorYPx = -6f;
    public const float Ai075FireTimerCap = 240f;
    public const int Ai075ProjectileId = 240;
    public const int Ai075ClassicDamage = 30;
    public const float Ai075ProjectileDirSpeed = 14f;
    public const float Ai075ProjectileDropYPx = 5f;
    public const float Ai075AimProbeRadiusPx = 50f;
    public const int Ai075AimDirections = 8;

    public struct Ai075State
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float CenterXPx;
        public float CenterYScreenPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float TimeLeft;
        public float VelocityXPx;
        public float VelocityYScreenPx;
    }

    public struct Ai075Context
    {
        public bool ShipAlive;
        public float ShipCenterXPx;
        public float ShipCenterYScreenPx;
        public float ShipRotation;
        public float ShipScale;
        public int ShipSpriteDirection;
        public int ShipDirection;
        public float ShipTimeLeft;
        public float ShipVelocityXPx;
        public float ShipVelocityYScreenPx;
        public float TargetCenterXPx;
        public float TargetCenterYScreenPx;
        public bool TargetAlive;
        public bool CanHitTarget;
        public bool IsServerSide;
    }

    public struct Ai075Events
    {
        public bool Anchored;
        public bool Despawn;
        public bool TargetRefreshed;
        public bool FireCannonball;
        public float OriginXPx;
        public float OriginYScreenPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public int Damage;
        public bool AimChanged;
        public bool NetUpdate;

        public void Reset()
        {
            Anchored = false;
            Despawn = false;
            TargetRefreshed = false;
            FireCannonball = false;
            OriginXPx = 0f;
            OriginYScreenPx = 0f;
            VelocityXPx = 0f;
            VelocityYScreenPx = 0f;
            Damage = 0;
            AimChanged = false;
            NetUpdate = false;
        }
    }

    public static Ai075State CreateAi075State(int slot)
    {
        return new Ai075State
        {
            Ai0 = 0f,
            Ai1 = slot,
            Ai2 = 0f,
            Ai3 = 60f * slot,
            CenterXPx = 0f,
            CenterYScreenPx = 0f,
            Rotation = 0f,
            Direction = 0,
            SpriteDirection = 0,
            TimeLeft = 0f,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
        };
    }

    private static Vector2 Ai075Rotate(float x, float y, float angle)
    {
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        return new Vector2(x * cos - y * sin, x * sin + y * cos);
    }

    private static float Ai075Normalize(ref float x, ref float y)
    {
        float length = MathF.Sqrt(x * x + y * y);
        if (length <= 0.000001f)
        {
            x = 0f;
            y = 0f;
            return 0f;
        }
        x /= length;
        y /= length;
        return length;
    }

    /// <summary>Vanilla screen-space hull anchor for NPC 492 on NPC 491.</summary>
    public static Vector2 Ai075AnchorOffsetPx(float slot, int shipSpriteDirection,
        float shipRotation, float shipScale)
    {
        float flip = shipSpriteDirection != 1 ? 1f : -1f;
        float localX = (Ai075AnchorBaseXPx + Ai075AnchorStepXPx * slot) * flip;
        float localY = Ai075AnchorYPx;
        Vector2 rotated = Ai075Rotate(localX * shipScale, localY * shipScale, shipRotation);
        return rotated;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_075 for type 492 cannon.</summary>
    public static Ai075State StepAi075PirateCannon(Ai075State state, in Ai075Context ctx,
        ref Ai075Events events)
    {
        events.Reset();
        if (!ctx.ShipAlive)
        {
            events.Despawn = true;
            return state;
        }

        Vector2 offset = Ai075AnchorOffsetPx(state.Ai1, ctx.ShipSpriteDirection,
            ctx.ShipRotation, ctx.ShipScale <= 0f ? 1f : ctx.ShipScale);
        state.CenterXPx = ctx.ShipCenterXPx + offset.X;
        state.CenterYScreenPx = ctx.ShipCenterYScreenPx + offset.Y;
        state.Rotation = ctx.ShipRotation;
        state.Direction = ctx.ShipDirection;
        state.SpriteDirection = ctx.ShipSpriteDirection;
        state.TimeLeft = ctx.ShipTimeLeft;
        state.VelocityXPx = ctx.ShipVelocityXPx;
        state.VelocityYScreenPx = ctx.ShipVelocityYScreenPx;
        events.Anchored = true;

        if (state.Ai3 < Ai075FireTimerCap)
            state.Ai3++;
        if (state.Ai3 == 2f)
            events.TargetRefreshed = true;

        if (ctx.CanHitTarget && ctx.TargetAlive)
        {
            float dx = ctx.TargetCenterXPx - state.CenterXPx;
            float dy = ctx.TargetCenterYScreenPx - state.CenterYScreenPx;
            if (state.Ai3 >= Ai075FireTimerCap)
            {
                state.Ai3 = 0f;
                float nx = dx;
                float ny = dy;
                float len = Ai075Normalize(ref nx, ref ny);
                if (len <= 0f || float.IsNaN(nx) || float.IsNaN(ny))
                {
                    nx = 0f;
                    ny = 1f;
                }
                events.FireCannonball = true;
                events.OriginXPx = state.CenterXPx;
                events.OriginYScreenPx = state.CenterYScreenPx;
                events.VelocityXPx = nx * Ai075ProjectileDirSpeed;
                events.VelocityYScreenPx = ny * Ai075ProjectileDirSpeed - Ai075ProjectileDropYPx;
                events.Damage = Ai075ClassicDamage;
                events.NetUpdate = true;
            }
            else
            {
                float oldAim = state.Ai2;
                float bestDistance = float.MaxValue;
                int bestIndex = 0;
                for (int i = 0; i < Ai075AimDirections; i++)
                {
                    float angle = i * (-MathF.PI / 4f);
                    Vector2 probeOffset = Ai075Rotate(0f, Ai075AimProbeRadiusPx, angle);
                    float px = state.CenterXPx + probeOffset.X;
                    float py = state.CenterYScreenPx + probeOffset.Y;
                    float ddx = ctx.TargetCenterXPx - px;
                    float ddy = ctx.TargetCenterYScreenPx - py;
                    float distance = MathF.Sqrt(ddx * ddx + ddy * ddy);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIndex = i;
                    }
                }

                state.Ai2 = bestIndex + 1;
                if (state.SpriteDirection == 1)
                    state.Ai2 = 9f - state.Ai2;
                if (state.Ai2 != oldAim)
                {
                    events.AimChanged = true;
                    events.NetUpdate = true;
                }
            }
        }
        else
        {
            if (state.Ai2 != 0f)
                events.NetUpdate = true;
            state.Ai2 = 0f;
        }

        return state;
    }
}
