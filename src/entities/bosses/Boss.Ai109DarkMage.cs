using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Dark Mage 564/565 AI_109_DarkMage (NPC.cs 55415-55737) plus
/// DD2Event dead-goblin spot tracking (DD2Event.cs 573-618).
/// 2D side-view pixels map to world +X / -Y at a fixed spawn Z plane.
/// </summary>
public partial class Boss
{
    public const float Ai109Pixel = 0.03125f;
    public const float Ai109WidthPx = 34f;
    public const float Ai109HeightPx = 62f;
    public const float Ai109HalfWidthPx = 17f;
    public const float Ai109HalfHeightPx = 31f;
    public const float Ai109GravityPx = 0.05f;
    public const float Ai109MaxFallPx = 0.2f;
    public const float Ai109FallAccelPx = -0.05f;
    public const float Ai109MaxRisePx = -0.4f;
    public const float Ai109MaxSpeedXPx = 0.5f;
    public const float Ai109AccelXPx = 0.1f;
    public const float Ai109MaxSpeedYPx = 0.5f;
    public const float Ai109AccelYPx = 0.02f;
    public const float Ai109CastDamp = 0.9f;

    private const float Ai109SpotRadiusSq = 640000f;
    private const float Ai109RaiseRadiusSq = 722500f;
    private static readonly List<Vector2> Dd2DeadGoblinSpots = [];

    public struct Ai109State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int Direction;
        public int DirectionY;
        public int SpriteDirection;
        public float Ai0;
        public float Ai1;
        public float LocalAi0;
        public float LocalAi1;
        public float LocalAi2;
        public float LocalAi3;
        public float Alpha;
    }

    public struct Ai109Context
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public bool TargetLineOfSight;
        public int NearbyDamagedNpcCount;
        public bool CanRaiseGoblinsHere;
        public bool ForwardTileBlocked;
        public bool ForwardTileBlockedNear;
        public bool BottomCenterTileBlocked;
        public bool CollideX;
        public bool CollideY;
        public float OldVelocityXPx;
        public float OldVelocityYPx;
        public bool JustHit;
    }

    public struct Ai109Events
    {
        public bool PortalSoundAt30;
        public int FadeDustCount;
        public bool CastStarted;
        public int CastType;
        public bool BoltFired;
        public float BoltOriginXPx;
        public float BoltOriginYPx;
        public float BoltVelocityXPx;
        public float BoltVelocityYPx;
        public bool HealCastSound;
        public bool HealRockSpawn;
        public bool SummonCastSound;
        public bool RaiseGoblins;

        public void Reset()
        {
            PortalSoundAt30 = false;
            FadeDustCount = 0;
            CastStarted = false;
            CastType = 0;
            BoltFired = false;
            BoltOriginXPx = 0f;
            BoltOriginYPx = 0f;
            BoltVelocityXPx = 0f;
            BoltVelocityYPx = 0f;
            HealCastSound = false;
            HealRockSpawn = false;
            SummonCastSound = false;
            RaiseGoblins = false;
        }
    }

    public static float Ai109CenterX(in Ai109State state) =>
        state.PositionXPx + Ai109HalfWidthPx;
    public static float Ai109CenterY(in Ai109State state) =>
        state.PositionYPx + Ai109HalfHeightPx;

    public static Ai109State StepAi109State(Ai109State state,
        in Ai109Context ctx, ref Ai109Events events)
    {
        events.Reset();

        state.Rotation = state.VelocityXPx * 0.04f;
        state.SpriteDirection = state.Direction > 0 ? 1 : -1;
        state.LocalAi2 = 0f;
        if (state.Ai0 < 0f)
            state.Ai0 = MathF.Min(state.Ai0 + 1f, 0f);

        bool flag = false;
        bool flag6 = false;
        float num12 = 0.96f;
        float num4 = 0.05f;
        float num5 = 0.2f;
        float num6 = -0.05f;
        float num7 = -0.4f;
        float num8 = 0.5f;
        float num9 = 0.1f;
        float num10 = 0.5f;
        float num11 = 0.02f;

        if (state.Ai0 > 0f)
        {
            flag6 = true;
            num12 = Ai109CastDamp;
            state.Ai0 -= 1f;
            if (state.Ai0 == 80f && state.Ai1 == 2f)
                events.SummonCastSound = true;

            if (state.Ai1 == 2f && state.Ai0 == 64f)
            {
                // Projectile 673 + DD2Event.RaiseGoblins.
                events.RaiseGoblins = true;
            }

            if (state.Ai1 == 0f && state.Ai0 == 32f)
            {
                float centerX = Ai109CenterX(state);
                float centerY = Ai109CenterY(state);
                float spawnX = centerX + state.Direction * 10f;
                float spawnY = centerY - 16f;
                float dx = ctx.TargetCenterXPx - spawnX;
                float dy = ctx.TargetCenterYPx - spawnY;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                float vx, vy;
                if (len > 0.0001f)
                {
                    vx = dx / len * 14f;
                    vy = dy / len * 14f;
                }
                else
                {
                    vx = 0f;
                    vy = 14f;
                }
                state.Direction = vx > 0f ? 1 : -1;
                events.BoltFired = true;
                events.BoltOriginXPx = centerX + state.Direction * 10f;
                events.BoltOriginYPx = centerY - 16f;
                events.BoltVelocityXPx = vx;
                events.BoltVelocityYPx = vy;
            }

            if (state.Ai0 == 126f && state.Ai1 == 1f)
                events.HealCastSound = true;

            if (state.Ai1 == 1f &&
                (state.Ai0 == 40f || state.Ai0 == 48f || state.Ai0 == 56f))
                events.HealRockSpawn = true;

            if (state.Ai0 <= 0f)
            {
                float num13 = state.Ai1;
                state.Ai1 += 1f;
                if (state.Ai1 >= 3f)
                    state.Ai1 = 0f;
                state.Ai0 = num13 == 0f ? -20f : -120f;
            }
        }

        if (state.Ai0 == 0f && state.LocalAi3 >= 60f)
        {
            bool flag8 = ctx.NearbyDamagedNpcCount >= 2;
            if (!flag8)
                state.Ai1 = 2f;
            if (state.Ai1 == 2f && !ctx.CanRaiseGoblinsHere)
                state.Ai1 = 0f;
            bool flag9 = true;
            float cxp = Ai109CenterX(state);
            float cyp = Ai109CenterY(state);
            float tdx = ctx.TargetCenterXPx - cxp;
            float tdy = ctx.TargetCenterYPx - cyp;
            float dist = MathF.Sqrt(tdx * tdx + tdy * tdy);
            if (state.Ai1 == 0f &&
                (dist >= 1000f || !ctx.TargetLineOfSight))
                flag9 = false;
            if (flag9)
            {
                switch ((int)state.Ai1)
                {
                    case 0: state.Ai0 = 97f; break;
                    case 1: state.Ai0 = 127f; break;
                    case 2: state.Ai0 = 183f; break;
                }
                events.CastStarted = true;
                events.CastType = (int)state.Ai1;
                flag6 = true;
            }
        }

        if (state.LocalAi3 == 0f)
            state.Alpha = 255f;
        if (state.LocalAi3 == 30f)
            events.PortalSoundAt30 = true;
        if (state.LocalAi3 < 60f)
        {
            state.LocalAi3 += 1f;
            state.Alpha -= 5f;
            if (state.Alpha < 0f) state.Alpha = 0f;
            events.FadeDustCount = (int)state.LocalAi3 / 10;
        }

        if (ctx.JustHit)
            state.LocalAi2 = 0f;

        bool collideX = ctx.CollideX;
        bool collideY = ctx.CollideY;
        if (state.LocalAi2 >= 0f)
        {
            float num17 = 16f;
            bool flag10 = false;
            bool flag11 = false;
            if (state.PositionXPx > state.LocalAi0 - num17 &&
                state.PositionXPx < state.LocalAi0 + num17)
            {
                flag10 = true;
            }
            else if ((state.VelocityXPx < 0f && state.Direction > 0) ||
                     (state.VelocityXPx > 0f && state.Direction < 0))
            {
                flag10 = true;
                num17 += 24f;
            }
            if (state.PositionYPx > state.LocalAi1 - num17 &&
                state.PositionYPx < state.LocalAi1 + num17)
                flag11 = true;
            if (flag10 && flag11)
            {
                state.LocalAi2 += 1f;
                if (state.LocalAi2 >= 30f && num17 == 16f)
                    flag = true;
                if (state.LocalAi2 >= 60f)
                {
                    state.LocalAi2 = -180f;
                    state.Direction *= -1;
                    state.VelocityXPx *= -1f;
                    collideX = false;
                }
            }
            else
            {
                state.LocalAi0 = state.PositionXPx;
                state.LocalAi1 = state.PositionYPx;
                state.LocalAi2 = 0f;
            }
        }
        else
        {
            state.LocalAi2 += 1f;
            state.Direction = ctx.TargetCenterXPx > Ai109CenterX(state) ? 1 : -1;
        }

        if (flag6)
        {
            state.VelocityXPx *= num12;
            state.VelocityYPx *= num12;
            state.PositionXPx += state.VelocityXPx;
            state.PositionYPx += state.VelocityYPx;
            return state;
        }

        bool flag3 = true;
        bool flag4 = false;
        if (ctx.ForwardTileBlocked)
        {
            if (ctx.ForwardTileBlockedNear)
                flag4 = true;
            flag3 = false;
        }
        if (ctx.BottomCenterTileBlocked)
        {
            flag4 = true;
            flag3 = false;
        }
        if (flag)
        {
            flag4 = false;
            flag3 = true;
        }

        if (flag3)
        {
            state.VelocityYPx += num4;
            if (state.VelocityYPx > num5)
                state.VelocityYPx = num5;
        }
        else
        {
            if ((state.DirectionY < 0 && state.VelocityYPx > 0f) || flag4)
                state.VelocityYPx += num6;
            if (state.VelocityYPx < num7)
                state.VelocityYPx = num7;
        }

        if (collideX)
        {
            state.VelocityXPx = ctx.OldVelocityXPx * -0.4f;
            if (state.Direction == -1 && state.VelocityXPx > 0f &&
                state.VelocityXPx < 1f)
                state.VelocityXPx = 1f;
            if (state.Direction == 1 && state.VelocityXPx < 0f &&
                state.VelocityXPx > -1f)
                state.VelocityXPx = -1f;
        }
        if (collideY)
        {
            state.VelocityYPx = ctx.OldVelocityYPx * -0.25f;
            if (state.VelocityYPx > 0f && state.VelocityYPx < 1f)
                state.VelocityYPx = 1f;
            if (state.VelocityYPx < 0f && state.VelocityYPx > -1f)
                state.VelocityYPx = -1f;
        }

        if (state.Direction == -1 && state.VelocityXPx > 0f - num8)
        {
            state.VelocityXPx -= num9;
            if (state.VelocityXPx > num8)
                state.VelocityXPx -= num9;
            else if (state.VelocityXPx > 0f)
                state.VelocityXPx += num9 / 2f;
            if (state.VelocityXPx < 0f - num8)
                state.VelocityXPx = 0f - num8;
        }
        else if (state.Direction == 1 && state.VelocityXPx < num8)
        {
            state.VelocityXPx += num9;
            if (state.VelocityXPx < 0f - num8)
                state.VelocityXPx += num9;
            else if (state.VelocityXPx < 0f)
                state.VelocityXPx -= num9 / 2f;
            if (state.VelocityXPx > num8)
                state.VelocityXPx = num8;
        }

        if (state.DirectionY == -1 && state.VelocityYPx > 0f - num10)
        {
            state.VelocityYPx -= num11;
            if (state.VelocityYPx > num10)
                state.VelocityYPx -= num11 * 1.25f;
            else if (state.VelocityYPx > 0f)
                state.VelocityYPx += num11 * 0.75f;
            if (state.VelocityYPx < 0f - num10)
                state.VelocityYPx = 0f - num8;
        }
        else if (state.DirectionY == 1 && state.VelocityYPx < num10)
        {
            state.VelocityYPx += num11;
            if (state.VelocityYPx < 0f - num10)
                state.VelocityYPx += num11 * 1.25f;
            else if (state.VelocityYPx < 0f)
                state.VelocityYPx -= num11 * 0.75f;
            if (state.VelocityYPx > num10)
                state.VelocityYPx = num10;
        }

        state.PositionXPx += state.VelocityXPx;
        state.PositionYPx += state.VelocityYPx;
        return state;
    }

    public static void AnnounceDd2GoblinDeath(Vector3 worldPos)
    {
        Dd2DeadGoblinSpots.Add(new Vector2(
            worldPos.X / Ai109Pixel, -worldPos.Y / Ai109Pixel));
    }

    public static bool CanDd2RaiseGoblinsHere(float centerXPx, float centerYPx)
    {
        int count = 0;
        foreach (Vector2 spot in Dd2DeadGoblinSpots)
        {
            float dx = spot.X - centerXPx;
            float dy = spot.Y - centerYPx;
            if (dx * dx + dy * dy <= Ai109SpotRadiusSq && ++count >= 3)
                return true;
        }
        return false;
    }

    private bool _ai109Active;
    private Ai109State _ai109State;
    private Ai109Events _ai109Events;
    private float _ai109Accumulator;
    private float _ai109AnchorZ;
    private bool _ai109JustHit;
    private bool _ai109CollideXPending;
    private bool _ai109CollideYPending;
    private float _ai109OldVxPending;
    private float _ai109OldVyPending;

    public bool IsAi109DarkMage => _ai109Active;
    public Ai109State Ai109Snapshot => _ai109State;
    public float Ai109Ai0 => _ai109State.Ai0;
    public int Ai109CastType => (int)_ai109State.Ai1;
    public float Ai109LocalAi2 => _ai109State.LocalAi2;
    public float Ai109LocalAi3 => _ai109State.LocalAi3;
    public float Ai109Alpha => _ai109State.Alpha;
    public float Ai109CenterXPx => Ai109CenterX(_ai109State);
    public float Ai109CenterYPx => Ai109CenterY(_ai109State);
    public float Ai109VelocityXPx => _ai109State.VelocityXPx;
    public float Ai109VelocityYPx => _ai109State.VelocityYPx;
    public int Ai109TicksProcessed { get; private set; }

    private void InitializeAi109DarkMage()
    {
        _ai109Active = TypeId is "DarkMage" or "DarkMageT3";
        if (!_ai109Active) return;
        var main = MainScene;
        if (main?.WorldEvents?.ActiveInvasion != "OldOnesArmy")
            Dd2DeadGoblinSpots.Clear();
        Vector3 p = GlobalPosition;
        float centerXPx = p.X / Ai109Pixel;
        float centerYPx = -p.Y / Ai109Pixel;
        _ai109State = new Ai109State
        {
            PositionXPx = centerXPx - Ai109HalfWidthPx,
            PositionYPx = centerYPx - Ai109HalfHeightPx,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
            Rotation = 0f,
            Direction = 1,
            DirectionY = 1,
            SpriteDirection = 1,
            Ai0 = 0f,
            Ai1 = 0f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            LocalAi2 = 0f,
            LocalAi3 = 0f,
            Alpha = 255f,
        };
        _ai109AnchorZ = p.Z;
        _ai109Accumulator = 0f;
        Ai109TicksProcessed = 0;
        _ai109JustHit = false;
        _ai109CollideXPending = false;
        _ai109CollideYPending = false;
        TargetSnapshot(out float tx, out float ty, out bool alive);
        _ = alive;
        _ai109State.Direction = tx >= centerXPx ? 1 : -1;
        _ai109State.DirectionY = ty >= centerYPx ? 1 : -1;
    }

    private Vector3 Ai109PixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai109Pixel, -yScreenPx * Ai109Pixel, _ai109AnchorZ);

    private void TargetSnapshot(out float targetXPx, out float targetYPx,
        out bool alive)
    {
        var p = Player;
        alive = p != null && GodotObject.IsInstanceValid(p) && !p.IsDead;
        if (alive && p != null)
        {
            Vector3 w = p.GlobalPosition + Vector3.Up * 0.85f;
            targetXPx = w.X / Ai109Pixel;
            targetYPx = -w.Y / Ai109Pixel;
        }
        else
        {
            float cx = Ai109CenterX(_ai109State);
            float cy = Ai109CenterY(_ai109State);
            targetXPx = cx;
            targetYPx = cy;
        }
    }

    private void TickAi109DarkMage(float dt)
    {
        if (!_ai109Active)
            InitializeAi109DarkMage();
        if (!_ai109Active || IsDead || dt <= 0f) return;
        _ai109Accumulator += dt * 60f;
        int steps = (int)_ai109Accumulator;
        if (steps <= 0) return;
        _ai109Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi109RuntimeTick();
        }
    }

    private void StepAi109RuntimeTick()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        TargetSnapshot(out float tx, out float ty, out bool targetAlive);
        float centerXPx = Ai109CenterX(_ai109State);
        float centerYPx = Ai109CenterY(_ai109State);
        Vector3 centerWorld = Ai109PixelToWorld(centerXPx, centerYPx);
        Vector3 targetWorld = targetAlive && Player != null
            ? Player.GlobalPosition + Vector3.Up * 0.85f
            : centerWorld;

        bool canHitLine = true;
        bool forwardBlocked = false;
        bool forwardNear = false;
        bool bottomBlocked = false;
        using var tool = terrain?.GetVoxelTool();
        if (terrain != null && tool != null)
        {
            Vector3 delta = targetWorld - centerWorld;
            float dist = delta.Length();
            if (dist > 0.05f)
            {
                using var hit = tool.Raycast(centerWorld, delta / dist, dist - 0.05f);
                canHitLine = hit == null;
            }
            int cellZ = Mathf.FloorToInt(terrain.ToLocal(centerWorld).Z);
            bool TileBlocked(int tileX, int tileY)
            {
                if (Blocks.IsSolidModel((int)tool.GetVoxel(
                    new Vector3I(tileX, -tileY - 1, cellZ))))
                    return true;
                if (main?.FluidSystem != null)
                {
                    Vector3 w = new(
                        (tileX + 0.5f) * 16f * Ai109Pixel,
                        -(tileY + 0.5f) * 16f * Ai109Pixel,
                        _ai109AnchorZ);
                    if (main.FluidSystem.GetFluidAt(w) != FluidType.None)
                        return true;
                }
                return false;
            }
            int num19 = (int)((_ai109State.PositionYPx + Ai109HeightPx) / 16f);
            int centerTileX = (int)((_ai109State.PositionXPx + Ai109HalfWidthPx) / 16f);
            int num18 = centerTileX + _ai109State.Direction * 2;
            for (int k = num19; k < num19 + 4; k++)
            {
                if (!TileBlocked(num18, k)) continue;
                if (k <= num19 + 1) forwardNear = true;
                forwardBlocked = true;
                break;
            }
            for (int l = num19; l < num19 + 2; l++)
            {
                if (!TileBlocked(centerTileX, l)) continue;
                bottomBlocked = true;
                break;
            }
        }

        int damagedCount = 0;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_enemy"))
            {
                if (node is not OldOnesArmyEnemy other ||
                    !GodotObject.IsInstanceValid(other) || other.IsDead ||
                    other.IsQueuedForDeletion() || other.Health == null)
                    continue;
                if (other.Health.CurrentHealth == other.Health.MaxHealth)
                    continue;
                float ox = other.GlobalPosition.X / Ai109Pixel;
                float oy = -other.GlobalPosition.Y / Ai109Pixel;
                if (Mathf.Abs(ox - centerXPx) <= 600f &&
                    Mathf.Abs(oy - centerYPx) <= 200f)
                    damagedCount++;
            }
        }

        var ctx = new Ai109Context
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetLineOfSight = canHitLine,
            NearbyDamagedNpcCount = damagedCount,
            CanRaiseGoblinsHere = CanDd2RaiseGoblinsHere(centerXPx, centerYPx),
            ForwardTileBlocked = forwardBlocked,
            ForwardTileBlockedNear = forwardNear,
            BottomCenterTileBlocked = bottomBlocked,
            CollideX = _ai109CollideXPending,
            CollideY = _ai109CollideYPending,
            OldVelocityXPx = _ai109CollideXPending
                ? _ai109OldVxPending : _ai109State.VelocityXPx,
            OldVelocityYPx = _ai109CollideYPending
                ? _ai109OldVyPending : _ai109State.VelocityYPx,
            JustHit = _ai109JustHit,
        };
        float oldCenterXPx = centerXPx;
        float oldCenterYPx = centerYPx;
        _ai109State = StepAi109State(_ai109State, ctx, ref _ai109Events);
        _ai109JustHit = false;
        Ai109TicksProcessed++;
        ApplyAi109Events();

        // Pending collide flags for the next fixed tick, approximate voxel box.
        _ai109CollideXPending = false;
        _ai109CollideYPending = false;
        float newCenterXPx = Ai109CenterX(_ai109State);
        float newCenterYPx = Ai109CenterY(_ai109State);
        if (terrain != null && tool != null)
        {
            if (Ai109BoxSolidAt(tool, terrain,
                oldCenterXPx, newCenterYPx))
            {
                _ai109State.PositionXPx = oldCenterXPx - Ai109HalfWidthPx;
                _ai109CollideXPending = true;
                _ai109OldVxPending = _ai109State.VelocityXPx;
                newCenterXPx = oldCenterXPx;
            }
            if (Ai109BoxSolidAt(tool, terrain,
                newCenterXPx, newCenterYPx))
            {
                _ai109State.PositionYPx = oldCenterYPx - Ai109HalfHeightPx;
                _ai109CollideYPending = true;
                _ai109OldVyPending = _ai109State.VelocityYPx;
            }
        }

        GlobalPosition = Ai109PixelToWorld(
            Ai109CenterX(_ai109State), Ai109CenterY(_ai109State));
        Velocity = Vector3.Zero;
        if (MainSprite != null)
        {
            bool casting = _ai109State.Ai0 > 0f;
            if (casting)
            {
                int frame = Mathf.Clamp(11 + Ai109TicksProcessed / 6 % 10, 11, 20);
                MainSprite.ShowFrame(frame);
            }
            else
            {
                MainSprite.ShowFrame(Ai109TicksProcessed / 10 % 9);
            }
        }
    }

    private bool Ai109BoxSolidAt(VoxelTool tool, VoxelTerrain terrain,
        float centerXPx, float centerYPx)
    {
        Vector3 center = Ai109PixelToWorld(centerXPx, centerYPx);
        Vector3 local = terrain.ToLocal(center);
        float halfW = Ai109HalfWidthPx * Ai109Pixel;
        float halfH = Ai109HalfHeightPx * Ai109Pixel;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - 0.2f);
        int maxZ = Mathf.FloorToInt(local.Z + 0.2f);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
        return false;
    }

    private void ApplyAi109Events()
    {
        if (_ai109Events.PortalSoundAt30)
            PlayDd2BossSound("dd2_etherian_portal_spawn_enemy");
        if (_ai109Events.FadeDustCount > 0 && GD.RandRange(0, 4) == 0)
            SpawnDd2Dust(GlobalPosition + Vector3.Up * 0.2f, 1,
                new Color(0.62f, 0.34f, 1f), 0.8f);
        if (_ai109Events.CastStarted)
        {
            LastDd2BossAttack = _ai109Events.CastType switch
            {
                1 => "DarkMageHeal",
                2 => "DarkMageSummon",
                _ => "DarkMageBolt",
            };
        }
        if (_ai109Events.BoltFired)
        {
            Vector3 origin = Ai109PixelToWorld(
                _ai109Events.BoltOriginXPx, _ai109Events.BoltOriginYPx);
            Vector3 velocity = new(
                _ai109Events.BoltVelocityXPx * Ai109Pixel * 60f,
                -_ai109Events.BoltVelocityYPx * Ai109Pixel * 60f, 0f);
            SpawnDd2Projectile("DarkMageBolt", "Projectile_675", origin,
                velocity, BetsyHazardDamage(40), 4.5f, 0.4f);
            Dd2BossAttackSoundCount++;
            Dd2BossAttacks++;
            LastDd2BossAttack = "DarkMageBolt";
            SpawnDd2Dust(origin, 4, new Color(0.72f, 0.42f, 1f), 1.4f);
        }
        if (_ai109Events.HealCastSound)
        {
            PlayDd2BossSound("dd2_dark_mage_cast_heal");
            Dd2BossAttackSoundCount++;
            Dd2BossAttacks++;
            LastDd2BossAttack = "DarkMageHeal";
            SpawnDd2Dust(GlobalPosition, 7, new Color(0.78f, 0.42f, 1f), 2.0f);
        }
        if (_ai109Events.HealRockSpawn)
            SpawnAi109HealRock();
        if (_ai109Events.SummonCastSound)
        {
            PlayDd2BossSound("dd2_dark_mage_summon_skeleton");
            Dd2BossAttackSoundCount++;
        }
        if (_ai109Events.RaiseGoblins)
            SpawnAi109RaiseGoblins();
    }

    private void SpawnAi109HealRock()
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (main == null || main.Network?.IsClient == true || terrain == null)
            return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        float centerXPx = Ai109CenterX(_ai109State);
        float centerYPx = Ai109CenterY(_ai109State);
        float offsetXPx = centerXPx + _ai109State.Direction * 240f;
        int tileX = Mathf.FloorToInt(offsetXPx / 16f);
        int startTileY = Mathf.FloorToInt(centerYPx / 16f);
        int cellZ = Mathf.FloorToInt(terrain.ToLocal(GlobalPosition).Z);
        for (int i = 0; i < 50; i++)
        {
            int tileY = startTileY + i;
            if (!Blocks.IsSolidModel((int)tool.GetVoxel(
                new Vector3I(tileX, -tileY - 1, cellZ))))
                continue;
            Vector3 pos = Ai109PixelToWorld(tileX * 16f + 8f, tileY * 16f);
            SpawnDd2Projectile("DarkMageHeal", "Projectile_674", pos,
                Vector3.Zero, 0, 2.5f, 0.4f);
            SpawnDd2Dust(pos, 3, new Color(0.78f, 0.42f, 1f), 1.2f);
            return;
        }
    }

    private void SpawnAi109RaiseGoblins()
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        float centerXPx = Ai109CenterX(_ai109State);
        float centerYPx = Ai109CenterY(_ai109State);
        Vector3 origin = Ai109PixelToWorld(
            centerXPx + _ai109State.Direction * 24f, centerYPx - 40f);
        SpawnDd2Projectile("DarkMageRaise", "Projectile_673", origin,
            Vector3.Zero, 0, 2.0f, 0.4f);
        LastDd2BossAttack = "DarkMageSummon";
        Dd2BossAttacks++;

        var terrain = main.Terrain;
        using var tool = terrain?.GetVoxelTool();
        if (terrain == null || tool == null) return;
        List<Vector2> spots = [];
        foreach (Vector2 spot in Dd2DeadGoblinSpots)
        {
            float dx = spot.X - centerXPx;
            float dy = spot.Y - centerYPx;
            if (dx * dx + dy * dy <= Ai109RaiseRadiusSq)
                spots.Add(spot);
        }
        foreach (Vector2 spot in spots)
            Dd2DeadGoblinSpots.Remove(spot);
        int spawned = 0;
        foreach (Vector2 spot in spots)
        {
            int tileX = Mathf.FloorToInt(spot.X / 16f) +
                GD.RandRange(-15, 15);
            int startTileY = Mathf.FloorToInt(spot.Y / 16f);
            int cellZ = Mathf.FloorToInt(terrain.ToLocal(GlobalPosition).Z);
            for (int i = 0; i < 50; i++)
            {
                int tileY = startTileY + i;
                if (!Blocks.IsSolidModel((int)tool.GetVoxel(
                    new Vector3I(tileX, -tileY - 1, cellZ))))
                    continue;
                Vector3 spawnPos = Ai109PixelToWorld(
                    tileX * 16f + 8f, tileY * 16f - 20f);
                int npcId = TypeId == "DarkMageT3" ? 567 : 566;
                if (OldOnesArmyEnemy.Spawn(main, npcId, spawnPos) != null)
                {
                    Dd2BossSummons++;
                    spawned++;
                }
                break;
            }
            if (spawned >= 8) break;
        }
    }
}
