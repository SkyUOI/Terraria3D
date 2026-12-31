using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 690 Statue Mimic AI_126 (NPC.cs 36731-36930 with
/// IsThisAGoodPlaceForAStatueMimic 36723-36729 and CanAnyPlayerSeeThisTile
/// 36711-36721). 2D screen pixels (+X right, +Y down) map to world +X / -Y
/// with a fixed spawn Z plane; tile row ty maps to voxel cell Y = -ty - 1.
/// Hidden (ai[0] == 0): immortal/dontTakeDamage, timeLeft=60, rolls statue
/// style 0..82 excluding 43..49, emerges when the target is within 96 px with
/// clear hit line, otherwise every 10 localAI[0] ticks searches a 1920x1200
/// screen box around the player for an unobserved, closer 2-wide statue spot.
/// Emerged: clears immortality, plays scare once, jumps every 20 grounded
/// ticks with -9.01 - clamp((Bottom.Y - player.Bottom.Y) / 40, 0, 10) vertical
/// speed and (4 + min(|Center.X - player.Center.X| / 50, 12)) * direction
/// horizontal speed, gravity +0.3 px/tick^2 down while descending, 0.96 damping
/// past the target, 0.75 overlap damping, 16 px vertical smash through the
/// player when horizontally overlapping above them, laugh timer ai[3] on a
/// dead target and noTileCollide toggling.
/// </summary>
public partial class Enemy
{
    public const float Ai126Pixel = 0.03125f;
    public const float Ai126GravityPx = 0.3f;
    public const float Ai126WidthPx = 28f;
    public const float Ai126HeightPx = 38f;
    public const float Ai126PlayerWidthPx = 20f;
    public const float Ai126PlayerHeightPx = 42f;
    public const float Ai126EmergeDistancePx = 96f;
    public const int Ai126TimeLeftHidden = 60;
    public const int Ai126TeleportIntervalTicks = 10;
    public const int Ai126TeleportAttempts = 10;
    public const int Ai126GroundScanSteps = 10;
    public const int Ai126StatueTilesWide = 2;
    public const int Ai126StatueAirRows = 3;
    public const int Ai126ScreenWidthPx = 1920;
    public const int Ai126ScreenHeightPx = 1200;
    public const float Ai126VisibilityPaddingPx = 32f;
    public const int Ai126StatueStyleCount = 83;
    public const int Ai126StatueStyleExcludeMin = 43;
    public const int Ai126StatueStyleExcludeMax = 49;
    public const int Ai126JumpPeriodTicks = 20;
    public const float Ai126JumpBaseVelocityPx = -9.01f;
    public const float Ai126JumpBottomDivisorPx = 40f;
    public const float Ai126JumpMaxBonusPx = 10f;
    public const float Ai126JumpHorizontalBasePx = 4f;
    public const float Ai126JumpHorizontalDivisorPx = 50f;
    public const float Ai126JumpHorizontalMaxBonusPx = 12f;
    public const float Ai126SmashVelocityPx = 16f;
    public const float Ai126PastTargetDamp = 0.96f;
    public const float Ai126OverlapDamp = 0.75f;
    public const int Ai126LaughCooldownTicks = 300;
    public const int Ai126LaughActiveThreshold = 200;
    public const int Ai126TileSizePx = 16;
    public const int Ai126TilesPerScreenHalfCheck = 16;

    public struct Ai126State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0; // 0 hidden statue, 1 emerged
        public float Ai1; // statue style
        public float Ai2; // grounded jump countdown
        public float Ai3; // dead-target laugh timer
        public float LocalAi0; // teleport check timer
        public float LocalAi1; // style rolled flag
        public float LocalAi2; // scare sound played flag
        public int Direction;
        public bool NoTileCollide;
        public bool Immortal;
        public bool DontTakeDamage;
        public int TimeLeft;
    }

    public struct Ai126Context
    {
        public bool PlayerPresent;
        public bool PlayerDead;
        public float PlayerCenterXPx;
        public float PlayerCenterYPx;
        public bool CanHitPlayer;
        public float GravityPx;
    }

    public sealed class Ai126Events
    {
        public bool PlayScareSound;
        public bool PlayJumpSound;
        public bool PlayLaughSound;
        public bool Emerged;
        public bool Teleported;
        public bool NetUpdate;

        public void Reset()
        {
            PlayScareSound = false;
            PlayJumpSound = false;
            PlayLaughSound = false;
            Emerged = false;
            Teleported = false;
            NetUpdate = false;
        }
    }

    public delegate int Ai126NextInt(int minInclusive, int maxExclusive);

    private bool _ai126Active;
    private Ai126State _ai126State;
    private float _ai126TickAccumulator;
    private float _ai126AnchorZ;
    private Ai126Events _ai126Events = new();

    public bool IsAi126StatueMimic => _ai126Active;
    public Ai126State Ai126Snapshot => _ai126State;
    public int Ai126StateCode => (int)_ai126State.Ai0;
    public float Ai126CenterXPx => _ai126State.CenterXPx;
    public float Ai126CenterYPx => _ai126State.CenterYPx;
    public float Ai126VelocityXPx => _ai126State.VelocityXPx;
    public float Ai126VelocityYPx => _ai126State.VelocityYPx;
    public float Ai126Ai0 => _ai126State.Ai0;
    public float Ai126Ai1 => _ai126State.Ai1;
    public float Ai126Ai2 => _ai126State.Ai2;
    public float Ai126Ai3 => _ai126State.Ai3;
    public float Ai126LocalAi0 => _ai126State.LocalAi0;
    public float Ai126LocalAi1 => _ai126State.LocalAi1;
    public float Ai126LocalAi2 => _ai126State.LocalAi2;
    public int Ai126StatueStyle => (int)_ai126State.Ai1;
    public int Ai126Direction => _ai126State.Direction;
    public int Ai126TimeLeft => _ai126State.TimeLeft;
    public bool Ai126NoTileCollide => _ai126State.NoTileCollide;
    public bool Ai126Immortal => _ai126State.Immortal;
    public bool Ai126DontTakeDamage => _ai126State.DontTakeDamage;
    public int Ai126TicksProcessed { get; private set; }
    public int Ai126TeleportCount { get; private set; }
    public int Ai126EmergenceCount { get; private set; }
    public int Ai126ScareSoundCount { get; private set; }
    public int Ai126JumpSoundCount { get; private set; }
    public int Ai126LaughSoundCount { get; private set; }

    public static Ai126State InitialAi126State(float centerXPx, float centerYPx,
        int direction = 1) =>
        new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Ai0 = 0f,
            Direction = direction,
            NoTileCollide = false,
            Immortal = true,
            DontTakeDamage = true,
            TimeLeft = Ai126TimeLeftHidden,
        };

    private void ConfigureAi126StatueMimic()
    {
        _ai126Active = TypeId == "StatueMimic";
        if (!_ai126Active) return;
        _ai126AnchorZ = GlobalPosition.Z;
        _ai126State = InitialAi126State(
            GlobalPosition.X / Ai126Pixel, -GlobalPosition.Y / Ai126Pixel);
        _ai126TickAccumulator = 0f;
        _ai126Events = new Ai126Events();
        Ai126TicksProcessed = 0;
        Ai126TeleportCount = 0;
        Ai126EmergenceCount = 0;
        Ai126ScareSoundCount = 0;
        Ai126JumpSoundCount = 0;
        Ai126LaughSoundCount = 0;
        Immortal = true;
        DamageImmune = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    public static bool Ai126CanAnyPlayerSeeThisTile(int tileX, int tileY,
        float playerCenterXPx, float playerCenterYPx)
    {
        float halfW = Ai126ScreenWidthPx * 0.5f + Ai126VisibilityPaddingPx * 0.5f;
        float halfH = Ai126ScreenHeightPx * 0.5f + Ai126VisibilityPaddingPx * 0.5f;
        float centerX = tileX * (float)Ai126TileSizePx;
        float centerY = tileY * (float)Ai126TileSizePx;
        float playerLeft = playerCenterXPx - Ai126PlayerWidthPx * 0.5f;
        float playerRight = playerCenterXPx + Ai126PlayerWidthPx * 0.5f;
        float playerTop = playerCenterYPx - Ai126PlayerHeightPx * 0.5f;
        float playerBottom = playerCenterYPx + Ai126PlayerHeightPx * 0.5f;
        return playerRight > centerX - halfW && playerLeft < centerX + halfW &&
            playerBottom > centerY - halfH && playerTop < centerY + halfH;
    }

    public static bool Ai126IsThisAGoodPlaceForAStatueMimic(int tileX, int tileY,
        Func<int, int, bool> isSolid, Func<int, int, bool> isActive)
    {
        if (!isSolid(tileX, tileY) || !isSolid(tileX + 1, tileY))
            return false;
        for (int row = 1; row <= Ai126StatueAirRows; row++)
        {
            if (isActive(tileX, tileY - row) || isActive(tileX + 1, tileY - row))
                return false;
        }
        return true;
    }

    private static bool Ai126OverlapsSolid(float centerXPx, float centerYPx,
        float widthPx, float heightPx, Func<int, int, bool> isSolid)
    {
        const float eps = 0.001f;
        float left = centerXPx - widthPx * 0.5f + eps;
        float right = centerXPx + widthPx * 0.5f - eps;
        float top = centerYPx - heightPx * 0.5f + eps;
        float bottom = centerYPx + heightPx * 0.5f - eps;
        int minX = (int)MathF.Floor(left / Ai126TileSizePx);
        int maxX = (int)MathF.Floor(right / Ai126TileSizePx);
        int minY = (int)MathF.Floor(top / Ai126TileSizePx);
        int maxY = (int)MathF.Floor(bottom / Ai126TileSizePx);
        for (int ty = minY; ty <= maxY; ty++)
            for (int tx = minX; tx <= maxX; tx++)
            {
                if (isSolid(tx, ty))
                    return true;
            }
        return false;
    }

    private static void Ai126IntegrateMovement(ref Ai126State state,
        Func<int, int, bool> isSolid)
    {
        if (state.NoTileCollide)
        {
            state.CenterXPx += state.VelocityXPx;
            state.CenterYPx += state.VelocityYPx;
            return;
        }

        float remainingX = state.VelocityXPx;
        float signX = MathF.Sign(remainingX);
        while (MathF.Abs(remainingX) > 0f)
        {
            float step = MathF.Min(MathF.Abs(remainingX), 4f) * signX;
            float previousCenterX = state.CenterXPx;
            float attemptedCenterX = state.CenterXPx + step;
            state.CenterXPx = attemptedCenterX;
            if (!Ai126OverlapsSolid(state.CenterXPx, state.CenterYPx,
                Ai126WidthPx, Ai126HeightPx, isSolid))
            {
                remainingX -= step;
                continue;
            }
            state.CenterXPx = previousCenterX;
            if (signX > 0f)
            {
                int tileX = (int)MathF.Floor(
                    (attemptedCenterX + Ai126WidthPx * 0.5f - 0.001f) /
                    Ai126TileSizePx);
                float wallLeft = tileX * (float)Ai126TileSizePx;
                state.CenterXPx = wallLeft - Ai126WidthPx * 0.5f - 0.0001f;
            }
            else
            {
                int tileX = (int)MathF.Floor(
                    (attemptedCenterX - Ai126WidthPx * 0.5f + 0.001f) /
                    Ai126TileSizePx);
                float wallRight = (tileX + 1) * (float)Ai126TileSizePx;
                state.CenterXPx = wallRight + Ai126WidthPx * 0.5f + 0.0001f;
            }
            state.VelocityXPx = 0f;
            break;
        }

        float remainingY = state.VelocityYPx;
        float signY = MathF.Sign(remainingY);
        while (MathF.Abs(remainingY) > 0f)
        {
            float step = MathF.Min(MathF.Abs(remainingY), 4f) * signY;
            float previousCenterY = state.CenterYPx;
            float attemptedCenterY = state.CenterYPx + step;
            state.CenterYPx = attemptedCenterY;
            if (!Ai126OverlapsSolid(state.CenterXPx, state.CenterYPx,
                Ai126WidthPx, Ai126HeightPx, isSolid))
            {
                remainingY -= step;
                continue;
            }
            state.CenterYPx = previousCenterY;
            if (signY > 0f)
            {
                int tileY = (int)MathF.Floor(
                    (attemptedCenterY + Ai126HeightPx * 0.5f - 0.001f) /
                    Ai126TileSizePx);
                float floorTop = tileY * (float)Ai126TileSizePx;
                state.CenterYPx = floorTop - Ai126HeightPx * 0.5f;
            }
            else
            {
                int tileY = (int)MathF.Floor(
                    (attemptedCenterY - Ai126HeightPx * 0.5f + 0.001f) /
                    Ai126TileSizePx);
                float ceilingBottom = (tileY + 1) * (float)Ai126TileSizePx;
                state.CenterYPx = ceilingBottom + Ai126HeightPx * 0.5f;
            }
            state.VelocityYPx = 0f;
            break;
        }
    }

    /// <summary>One fixed 60 Hz AI_126 Statue Mimic tick (pure).</summary>
    public static Ai126State StepAi126State(Ai126State state,
        in Ai126Context ctx, Func<int, int, bool> isSolid,
        Func<int, int, bool> isActive, Ai126NextInt nextInt,
        Ai126Events events)
    {
        events.Reset();

        if (state.Ai0 == 0f)
        {
            state.TimeLeft = Ai126TimeLeftHidden;
            if (state.LocalAi1 == 0f)
            {
                state.LocalAi1 = 1f;
                int style = nextInt(0, Ai126StatueStyleCount);
                int guard = 0;
                while (style >= Ai126StatueStyleExcludeMin &&
                       style <= Ai126StatueStyleExcludeMax && guard < 256)
                {
                    style = nextInt(0, Ai126StatueStyleCount);
                    guard++;
                }
                state.Ai1 = style;
                events.NetUpdate = true;
            }

            state.LocalAi0 += 1f;
            float dx = state.CenterXPx - ctx.PlayerCenterXPx;
            float dy = state.CenterYPx - ctx.PlayerCenterYPx;
            if (!ctx.PlayerDead && MathF.Sqrt(dx * dx + dy * dy) <
                Ai126EmergeDistancePx)
            {
                if (ctx.CanHitPlayer)
                {
                    state.Ai0 = 1f;
                    events.Emerged = true;
                    events.NetUpdate = true;
                }
            }
            else
            {
                if (state.LocalAi0 < Ai126TeleportIntervalTicks)
                    return state;
                state.LocalAi0 = 0f;
                int centerTileX = (int)state.CenterXPx / Ai126TileSizePx;
                int bottomTileY =
                    (int)(state.CenterYPx + Ai126HeightPx * 0.5f) /
                    Ai126TileSizePx;
                if (Ai126CanAnyPlayerSeeThisTile(centerTileX, bottomTileY,
                    ctx.PlayerCenterXPx, ctx.PlayerCenterYPx))
                    return state;

                int num = 0;
                int num2;
                int num3;
                float halfScreenW = Ai126ScreenWidthPx * 0.5f;
                if (MathF.Abs(ctx.PlayerCenterXPx - state.CenterXPx) < halfScreenW)
                {
                    num2 = (int)((ctx.PlayerCenterXPx - halfScreenW - num) /
                        Ai126TileSizePx);
                    num3 = (int)((ctx.PlayerCenterXPx + halfScreenW + num) /
                        Ai126TileSizePx);
                }
                else if (ctx.PlayerCenterXPx < state.CenterXPx)
                {
                    num2 = (int)((ctx.PlayerCenterXPx + halfScreenW + num) /
                        Ai126TileSizePx);
                    num3 = (int)state.CenterXPx / Ai126TileSizePx;
                }
                else
                {
                    num2 = (int)state.CenterXPx / Ai126TileSizePx;
                    num3 = (int)((ctx.PlayerCenterXPx - halfScreenW - num) /
                        Ai126TileSizePx);
                }

                int num4;
                int num5;
                float halfScreenH = Ai126ScreenHeightPx * 0.5f;
                if (MathF.Abs(ctx.PlayerCenterYPx - state.CenterYPx) < halfScreenH)
                {
                    num4 = (int)((ctx.PlayerCenterYPx - halfScreenH - num) /
                        Ai126TileSizePx);
                    num5 = (int)((ctx.PlayerCenterYPx + halfScreenH + num) /
                        Ai126TileSizePx);
                }
                else if (ctx.PlayerCenterYPx < state.CenterYPx)
                {
                    num4 = (int)((ctx.PlayerCenterYPx + halfScreenH + num) /
                        Ai126TileSizePx);
                    num5 = (int)state.CenterYPx / Ai126TileSizePx;
                }
                else
                {
                    num4 = (int)state.CenterYPx / Ai126TileSizePx;
                    num5 = (int)((ctx.PlayerCenterYPx - halfScreenH - num) /
                        Ai126TileSizePx);
                }

                if (num3 <= num2 || num5 <= num4)
                    return state;

                for (int attempt = 0; attempt < Ai126TeleportAttempts; attempt++)
                {
                    int num7 = nextInt(num2, num3);
                    int num8 = nextInt(num4, num5);
                    bool flag = false;
                    for (int i = 0; i < Ai126GroundScanSteps; i++)
                    {
                        if (isSolid(num7, num8) && isSolid(num7 + 1, num8))
                        {
                            if (!Ai126CanAnyPlayerSeeThisTile(num7 + 1, num8,
                                ctx.PlayerCenterXPx, ctx.PlayerCenterYPx))
                                flag = true;
                            break;
                        }
                        num8++;
                    }
                    if (!flag || !Ai126IsThisAGoodPlaceForAStatueMimic(num7, num8,
                        isSolid, isActive))
                        continue;
                    float newTopLeftX = num7 * (float)Ai126TileSizePx +
                        Ai126TileSizePx - Ai126WidthPx * 0.5f;
                    float newTopLeftY = num8 * (float)Ai126TileSizePx -
                        Ai126HeightPx;
                    float oldLeft = state.CenterXPx - Ai126WidthPx * 0.5f;
                    float oldTop = state.CenterYPx - Ai126HeightPx * 0.5f;
                    float playerLeft = ctx.PlayerCenterXPx -
                        Ai126PlayerWidthPx * 0.5f;
                    float playerTop = ctx.PlayerCenterYPx -
                        Ai126PlayerHeightPx * 0.5f;
                    float newDx = newTopLeftX - playerLeft;
                    float newDy = newTopLeftY - playerTop;
                    float oldDx = oldLeft - playerLeft;
                    float oldDy = oldTop - playerTop;
                    if (newDx * newDx + newDy * newDy >=
                        oldDx * oldDx + oldDy * oldDy)
                        continue;
                    if (newTopLeftX < oldLeft)
                        state.Direction = -1;
                    else if (newTopLeftX > oldLeft)
                        state.Direction = 1;
                    state.CenterXPx = newTopLeftX + Ai126WidthPx * 0.5f;
                    state.CenterYPx = newTopLeftY + Ai126HeightPx * 0.5f;
                    events.Teleported = true;
                    events.NetUpdate = true;
                    break;
                }
            }
            return state;
        }

        state.Immortal = false;
        state.DontTakeDamage = false;
        bool flag2 = false;
        if (state.LocalAi2 == 0f)
        {
            state.LocalAi2 = 1f;
            events.PlayScareSound = true;
        }

        float halfW = Ai126WidthPx * 0.5f;
        float halfH = Ai126HeightPx * 0.5f;
        float topY = state.CenterYPx - halfH;
        float bottomY = state.CenterYPx + halfH;
        float leftX = state.CenterXPx - halfW;
        float rightX = state.CenterXPx + halfW;
        float playerTopY = ctx.PlayerCenterYPx - Ai126PlayerHeightPx * 0.5f;
        float playerBottomY = ctx.PlayerCenterYPx + Ai126PlayerHeightPx * 0.5f;
        float playerLeftX = ctx.PlayerCenterXPx - Ai126PlayerWidthPx * 0.5f;
        float playerRightX = ctx.PlayerCenterXPx + Ai126PlayerWidthPx * 0.5f;
        bool solidCollision = Ai126OverlapsSolid(state.CenterXPx, state.CenterYPx,
            Ai126WidthPx, Ai126HeightPx, isSolid);

        if (state.VelocityYPx > 0f && topY > playerBottomY)
        {
            if (solidCollision)
            {
                flag2 = true;
                events.PlayJumpSound = true;
            }
        }
        else if (state.VelocityYPx == 0f)
        {
            if (state.Ai2 == Ai126JumpPeriodTicks)
                events.PlayJumpSound = true;
            state.VelocityXPx = 0f;
            state.Ai2 -= 1f;
            if (state.Ai2 <= 0f)
            {
                state.Ai2 = Ai126JumpPeriodTicks;
                flag2 = true;
                events.NetUpdate = true;
            }
        }

        bool flag3 = false;
        if (rightX >= playerLeftX && leftX <= playerRightX)
        {
            if (bottomY < playerTopY)
            {
                state.VelocityXPx *= Ai126OverlapDamp;
                if (state.VelocityYPx < 0f)
                    state.VelocityYPx *= Ai126OverlapDamp;
            }
            flag3 = true;
        }

        if (ctx.PlayerDead)
        {
            if (state.Ai3 == 0f)
            {
                events.PlayLaughSound = true;
                state.Ai3 = Ai126LaughCooldownTicks;
            }
            if (state.Ai3 > Ai126LaughActiveThreshold)
            {
                flag3 = true;
                state.Ai3 -= 1f;
            }
        }
        else if (state.Ai3 > 0f)
        {
            state.Ai3 -= 1f;
        }

        if (flag2)
        {
            state.NoTileCollide = true;
            if (!ctx.PlayerDead)
                state.Direction = ctx.PlayerCenterXPx < state.CenterXPx ? -1 : 1;
            float num10 = (bottomY - playerBottomY) / Ai126JumpBottomDivisorPx;
            num10 = !ctx.PlayerDead
                ? Math.Clamp(num10, 0f, Ai126JumpMaxBonusPx)
                : 0f;
            state.VelocityYPx = Ai126JumpBaseVelocityPx - num10;
            float num11 = MathF.Abs(state.CenterXPx - ctx.PlayerCenterXPx) /
                Ai126JumpHorizontalDivisorPx;
            if (num11 > Ai126JumpHorizontalMaxBonusPx)
                num11 = Ai126JumpHorizontalMaxBonusPx;
            state.VelocityXPx =
                (Ai126JumpHorizontalBasePx + num11) * state.Direction;
            events.NetUpdate = true;
        }
        else
        {
            if (state.VelocityYPx == 0f)
                return state;

            if (ctx.PlayerDead && flag3 && bottomY < playerBottomY)
            {
                state.VelocityYPx = Ai126SmashVelocityPx;
            }
            else if (flag3 && bottomY < playerTopY)
            {
                state.VelocityYPx = Ai126SmashVelocityPx;
            }
            else
            {
                float gravity = ctx.GravityPx > 0f ? ctx.GravityPx : Ai126GravityPx;
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx += gravity;
                if (!ctx.PlayerDead)
                {
                    if (state.Direction > 0 && state.CenterXPx > ctx.PlayerCenterXPx)
                    {
                        state.VelocityXPx *= Ai126PastTargetDamp;
                        state.VelocityYPx *= Ai126PastTargetDamp;
                    }
                    if (state.Direction < 0 && state.CenterXPx < ctx.PlayerCenterXPx)
                    {
                        state.VelocityXPx *= Ai126PastTargetDamp;
                        state.VelocityYPx *= Ai126PastTargetDamp;
                    }
                }
            }

            if (state.VelocityYPx < 0f)
                state.NoTileCollide = true;
            else if (flag3 && bottomY < playerTopY)
                state.NoTileCollide = true;
            else if (!solidCollision)
                state.NoTileCollide = false;
        }

        Ai126IntegrateMovement(ref state, isSolid);
        return state;
    }

    private Vector3 Ai126PixelToWorld(float xPx, float yPx) =>
        new(xPx * Ai126Pixel, -yPx * Ai126Pixel, _ai126AnchorZ);

    private int Ai126NextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private int Ai126AnchorCellZ(VoxelTerrain terrain)
    {
        Vector3 local = terrain.ToLocal(GlobalPosition);
        return Mathf.FloorToInt(local.Z);
    }

    private void TickAi126StatueMimic(float dt)
    {
        if (!_ai126Active || IsDead || dt <= 0f) return;
        _ai126TickAccumulator += dt * 60f;
        int steps = (int)_ai126TickAccumulator;
        if (steps <= 0) return;
        _ai126TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi126RuntimeTick();
        }
    }

    private void StepAi126RuntimeTick()
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null)
        {
            Immortal = _ai126State.Immortal;
            DamageImmune = _ai126State.DontTakeDamage;
            return;
        }
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
        {
            Immortal = _ai126State.Immortal;
            DamageImmune = _ai126State.DontTakeDamage;
            return;
        }
        int cellZ = Ai126AnchorCellZ(terrain);
        bool Solid(int tileX, int tileY) =>
            Blocks.IsFullSolidModel((int)tool.GetVoxel(
                new Vector3I(tileX, -tileY - 1, cellZ)));
        bool Active(int tileX, int tileY) =>
            (int)tool.GetVoxel(new Vector3I(tileX, -tileY - 1, cellZ)) != 0;

        Player? target = Player;
        bool present = target != null && GodotObject.IsInstanceValid(target);
        bool dead = !present || target!.IsDead;
        float playerXPx = 0f;
        float playerYPx = 0f;
        bool canHit = false;
        if (present && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            playerXPx = targetCenter.X / Ai126Pixel;
            playerYPx = -targetCenter.Y / Ai126Pixel;
            if (!dead)
            {
                Vector3 selfWorld = Ai126PixelToWorld(
                    _ai126State.CenterXPx, _ai126State.CenterYPx);
                canHit = Ai126TerrainCanHit(tool, selfWorld, targetCenter);
            }
        }
        var ctx = new Ai126Context
        {
            PlayerPresent = present,
            PlayerDead = dead,
            PlayerCenterXPx = playerXPx,
            PlayerCenterYPx = playerYPx,
            CanHitPlayer = canHit,
            GravityPx = Ai126GravityPx,
        };
        _ai126State = StepAi126State(_ai126State, ctx, Solid, Active,
            Ai126NextIntRuntime, _ai126Events);
        if (_ai126Events.PlayScareSound)
        {
            Ai126ScareSoundCount++;
            SoundManager.PlayAt("statuemimic_scare", GlobalPosition, -4f, 0.1f);
        }
        if (_ai126Events.PlayJumpSound)
        {
            Ai126JumpSoundCount++;
            SoundManager.PlayAt("statuemimic_jump", GlobalPosition, -8f, 0.1f);
        }
        if (_ai126Events.PlayLaughSound)
        {
            Ai126LaughSoundCount++;
            int variant = GD.RandRange(0, 2);
            SoundManager.PlayAt($"statuemimic_laugh_{variant}",
                GlobalPosition, -4f, 0.1f);
        }
        if (_ai126Events.Emerged)
            Ai126EmergenceCount++;
        if (_ai126Events.Teleported)
            Ai126TeleportCount++;
        Immortal = _ai126State.Immortal;
        DamageImmune = _ai126State.DontTakeDamage;
        Ai126TicksProcessed++;
        GlobalPosition = Ai126PixelToWorld(
            _ai126State.CenterXPx, _ai126State.CenterYPx);
        Velocity = new Vector3(
            _ai126State.VelocityXPx * Ai126Pixel * 60f,
            -_ai126State.VelocityYPx * Ai126Pixel * 60f, 0f);
    }

    private static bool Ai126TerrainCanHit(VoxelTool tool, Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    public void PlaceAi126ForTest(Vector3 worldPos, bool hidden = true,
        int direction = 1, int statueStyle = 7)
    {
        if (!_ai126Active) return;
        _ai126AnchorZ = worldPos.Z;
        _ai126State = InitialAi126State(
            worldPos.X / Ai126Pixel, -worldPos.Y / Ai126Pixel, direction);
        _ai126State.Ai0 = hidden ? 0f : 1f;
        _ai126State.Ai1 = statueStyle;
        _ai126State.LocalAi1 = hidden ? 0f : 1f;
        _ai126State.Immortal = hidden;
        _ai126State.DontTakeDamage = hidden;
        _ai126State.TimeLeft = Ai126TimeLeftHidden;
        _ai126TickAccumulator = 0f;
        Immortal = hidden;
        DamageImmune = hidden;
        GlobalPosition = worldPos;
        Velocity = Vector3.Zero;
    }

    public void AdvanceAi126ForTest(int ticks)
    {
        if (!_ai126Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi126RuntimeTick();
        }
    }
}
