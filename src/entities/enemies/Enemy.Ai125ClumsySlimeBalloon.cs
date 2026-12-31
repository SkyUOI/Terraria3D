using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 686 Clumsy Balloon Slime (BoundTownSlimePurple) AI_125
/// (NPC.cs SetDefaults 15059-15072, AI_125_ClumsySlimeBalloon 36937-37070,
/// death transform 68215-68245). 2D screen pixels (+X right, +Y down) map to
/// world +X / -Y with a fixed spawn Z plane; tile row ty maps to voxel cell
/// Y = -ty - 1. First tick targets the player once (localAI[0]=1). Rotation is
/// Velocity.X*0.05. Wet / horizontal collision / rising vertical collision
/// pops the balloon: shift X by -(OldVelocity.X+direction*8), flip direction,
/// set Velocity.X=direction*2, play NPCDeath63 and transform into the
/// TownSlimePurple NPC 680 at Bottom+48px. A vertical collision without pop
/// sets Velocity.Y=sign(OldVelocity.Y). Horizontal speed caps at
/// 3+|windSpeedTarget|*2 with 0.04 acceleration and 0.15/0.1 counter-sign
/// correction. The ahead column at Center.X cell + direction is scanned
/// downward from the bottom row for 8+num2 rows (near threshold 5+num2) for
/// solid/liquid; num2 comes from a target above the bottom (zero.Y<0,
/// (int)zero.Y/-16, zero when facing away). Within 400 px and line of sight,
/// vertical speed nudges 0.035 (doubled across zero) toward Center.Y+5 vs
/// player.position.Y+10.5 with a +/-2 guard; otherwise +0.05 down when clear,
/// -0.1 up when blocked and -0.2 extra near obstacles, clamped [-4,2].
/// </summary>
public partial class Enemy
{
    public const float Ai125Pixel = 0.03125f;
    public const float Ai125WidthPx = 20f;
    public const float Ai125HeightPx = 20f;
    public const float Ai125PlayerWidthPx = 20f;
    public const float Ai125PlayerHeightPx = 42f;
    public const float Ai125HorizontalBaseSpeed = 3f;
    public const float Ai125HorizontalWindScale = 2f;
    public const float Ai125HorizontalAccel = 0.04f;
    public const float Ai125HorizontalCounterFast = 0.15f;
    public const float Ai125HorizontalCounterSlow = 0.1f;
    public const float Ai125AheadBaseRows = 8f;
    public const float Ai125AheadNearBaseRows = 5f;
    public const float Ai125PlayerApproachRangePx = 400f;
    public const float Ai125ApproachMaxSpeed = 2f;
    public const float Ai125ApproachAccel = 0.035f;
    public const float Ai125ClearDownAccel = 0.05f;
    public const float Ai125BlockedUpAccel = 0.1f;
    public const float Ai125NearBlockUpAccel = 0.2f;
    public const float Ai125MinVY = -4f;
    public const float Ai125MaxVY = 2f;
    public const float Ai125PopPushPx = 8f;
    public const float Ai125PopBounceX = 2f;
    public const float Ai125RotationScale = 0.05f;
    public const float Ai125HeightQuarterPx = Ai125HeightPx * 0.25f;
    public const float Ai125PlayerQuarterHeightPx = Ai125PlayerHeightPx * 0.25f;
    public const float Ai125TileSizePx = 16f;
    public const int Ai125TransformedNpcId = 680;
    public const string Ai125TransformedTypeId = "TownSlimePurple";
    public const float Ai125TransformDropPx = 48f;
    public const float Ai125TransformCenterOffsetXPx = 9f;

    public struct Ai125State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float LocalAi0;
        public bool Popped;
        public float PopShiftXPx;
        public bool AheadClear;
        public bool AheadNearObstacle;
    }

    public struct Ai125Context
    {
        public bool TargetValid;
        public float PlayerCenterXPx;
        public float PlayerCenterYPx;
        public float WindSpeedTarget;
        public bool CanHit;
        public bool SelfWet;
        public bool CollideX;
        public bool CollideY;
        public float OldVelocityXPx;
        public float OldVelocityYPx;
    }

    public sealed class Ai125Events
    {
        public bool Popped;
        public bool NetUpdate;

        public void Reset()
        {
            Popped = false;
            NetUpdate = false;
        }
    }

    private bool _ai125Active;
    private Ai125State _ai125State;
    private float _ai125TickAccumulator;
    private float _ai125AnchorZ;
    private float _ai125OldVelocityXPx;
    private float _ai125OldVelocityYPx;
    private readonly Ai125Events _ai125Events = new();
    private bool _ai125PopHandled;

    public bool IsAi125ClumsySlimeBalloon => _ai125Active;
    public Ai125State Ai125Snapshot => _ai125State;
    public float Ai125CenterXPx => _ai125State.CenterXPx;
    public float Ai125CenterYPx => _ai125State.CenterYPx;
    public float Ai125VelocityXPx => _ai125State.VelocityXPx;
    public float Ai125VelocityYPx => _ai125State.VelocityYPx;
    public float Ai125Rotation => _ai125State.Rotation;
    public int Ai125Direction => _ai125State.Direction;
    public int Ai125SpriteDirection => _ai125State.SpriteDirection;
    public float Ai125LocalAi0 => _ai125State.LocalAi0;
    public bool Ai125Popped => _ai125State.Popped;
    public bool Ai125AheadClear => _ai125State.AheadClear;
    public bool Ai125AheadNearObstacle => _ai125State.AheadNearObstacle;
    public int Ai125TicksProcessed { get; private set; }
    public int Ai125PopCount { get; private set; }
    public int Ai125PopSoundCount { get; private set; }
    public int Ai125TransformCount { get; private set; }
    public int Ai125TransformSpawnCount { get; private set; }

    public static Ai125State InitialAi125State(float centerXPx, float centerYPx,
        int direction = 1) =>
        new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = direction,
            SpriteDirection = direction,
            AheadClear = true,
        };

    private void ConfigureAi125ClumsySlimeBalloon()
    {
        _ai125Active = TypeId == "BoundTownSlimePurple";
        if (!_ai125Active) return;
        _ai125AnchorZ = GlobalPosition.Z;
        _ai125State = InitialAi125State(
            GlobalPosition.X / Ai125Pixel, -GlobalPosition.Y / Ai125Pixel);
        _ai125TickAccumulator = 0f;
        _ai125OldVelocityXPx = 0f;
        _ai125OldVelocityYPx = 0f;
        Ai125TicksProcessed = 0;
        Ai125PopCount = 0;
        Ai125PopSoundCount = 0;
        Ai125TransformCount = 0;
        Ai125TransformSpawnCount = 0;
        _ai125PopHandled = false;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_125 Clumsy Balloon Slime tick (pure).</summary>
    public static Ai125State StepAi125State(Ai125State state,
        in Ai125Context ctx, Func<int, int, bool> isSolidTile,
        Func<int, int, bool> isLiquidTile, Ai125Events events)
    {
        events.Reset();
        state.Popped = false;
        state.PopShiftXPx = 0f;
        if (state.Direction == 0)
            state.Direction = 1;

        if (state.LocalAi0 == 0f)
        {
            state.LocalAi0 = 1f;
            if (ctx.TargetValid)
                state.Direction = ctx.PlayerCenterXPx < state.CenterXPx ? -1 : 1;
            events.NetUpdate = true;
        }

        state.SpriteDirection = state.Direction;
        state.Rotation = state.VelocityXPx * Ai125RotationScale;

        float zeroX = 0f;
        float zeroY = 0f;
        float num = float.PositiveInfinity;
        int num2 = 0;
        if (ctx.TargetValid)
        {
            float bottomY = state.CenterYPx + Ai125HeightPx * 0.5f;
            zeroX = ctx.PlayerCenterXPx - state.CenterXPx;
            zeroY = ctx.PlayerCenterYPx - bottomY;
            if (zeroY < 0f)
                num2 = (int)zeroY / -16;
            num = MathF.Sqrt(
                (ctx.PlayerCenterXPx - state.CenterXPx) *
                (ctx.PlayerCenterXPx - state.CenterXPx) +
                zeroY * zeroY);
            int signX = zeroX > 0f ? 1 : zeroX < 0f ? -1 : 0;
            if (state.Direction != signX)
                num2 = 0;
        }

        if (ctx.SelfWet || ctx.CollideX ||
            (ctx.CollideY && ctx.OldVelocityYPx < 0f))
        {
            float num3 = ctx.OldVelocityXPx + state.Direction * Ai125PopPushPx;
            state.CenterXPx -= num3;
            state.PopShiftXPx = num3;
            state.Direction *= -1;
            state.VelocityXPx = state.Direction * Ai125PopBounceX;
            state.Popped = true;
            events.Popped = true;
            events.NetUpdate = true;
            return state;
        }

        if (ctx.CollideY)
            state.VelocityYPx = ctx.OldVelocityYPx > 0f ? 1f : -1f;

        float num4 = Ai125HorizontalBaseSpeed +
            MathF.Abs(ctx.WindSpeedTarget) * Ai125HorizontalWindScale;
        if (MathF.Sign(state.VelocityXPx) != state.Direction ||
            MathF.Abs(state.VelocityXPx) < num4)
        {
            state.VelocityXPx += state.Direction * Ai125HorizontalAccel;
            if (state.VelocityXPx * state.Direction < 0f)
            {
                if (MathF.Abs(state.VelocityXPx) > num4)
                    state.VelocityXPx += state.Direction * Ai125HorizontalCounterFast;
                else
                    state.VelocityXPx += state.Direction * Ai125HorizontalCounterSlow;
            }
            else if (MathF.Abs(state.VelocityXPx) > num4)
            {
                state.VelocityXPx = state.Direction * num4;
            }
        }

        int num5 = (int)(state.CenterXPx / Ai125TileSizePx) + state.Direction;
        int num6 = (int)((state.CenterYPx + Ai125HeightPx * 0.5f) /
            Ai125TileSizePx);
        bool flag = true;
        int num7 = (int)(Ai125AheadBaseRows + num2);
        bool flag2 = false;
        for (int i = num6; i < num6 + num7; i++)
        {
            if (!isSolidTile(num5, i) && !isLiquidTile(num5, i))
                continue;
            if (i < num6 + (int)(Ai125AheadNearBaseRows + num2))
                flag2 = true;
            flag = false;
            break;
        }
        state.AheadClear = flag;
        state.AheadNearObstacle = flag2;

        float mimicQuarterY = state.CenterYPx + Ai125HeightQuarterPx;
        float playerQuarterY = ctx.PlayerCenterYPx -
            Ai125PlayerHeightPx * 0.5f + Ai125PlayerQuarterHeightPx;
        if (ctx.TargetValid && num < Ai125PlayerApproachRangePx && ctx.CanHit)
        {
            if (mimicQuarterY > playerQuarterY &&
                state.VelocityYPx > -Ai125ApproachMaxSpeed)
            {
                state.VelocityYPx -= Ai125ApproachAccel;
                if (state.VelocityYPx > 0f)
                    state.VelocityYPx -= Ai125ApproachAccel;
            }
            else if (mimicQuarterY < playerQuarterY &&
                state.VelocityYPx < Ai125ApproachMaxSpeed)
            {
                state.VelocityYPx += Ai125ApproachAccel;
                if (state.VelocityYPx < 0f)
                    state.VelocityYPx += Ai125ApproachAccel;
            }
        }
        else
        {
            if (flag)
                state.VelocityYPx += Ai125ClearDownAccel;
            else
                state.VelocityYPx -= Ai125BlockedUpAccel;
            if (flag2)
                state.VelocityYPx -= Ai125NearBlockUpAccel;
            state.VelocityYPx = Math.Clamp(state.VelocityYPx,
                Ai125MinVY, Ai125MaxVY);
        }

        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    private Vector3 Ai125PixelToWorld(float xPx, float yPx) =>
        new(xPx * Ai125Pixel, -yPx * Ai125Pixel, _ai125AnchorZ);

    private void TickAi125ClumsySlimeBalloon(float dt)
    {
        if (!_ai125Active || IsDead || dt <= 0f) return;
        _ai125TickAccumulator += dt * 60f;
        int steps = (int)_ai125TickAccumulator;
        if (steps <= 0) return;
        _ai125TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi125RuntimeTick();
        }
    }

    private void StepAi125RuntimeTick()
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        int cellZ = 0;
        if (terrain != null)
            cellZ = Mathf.FloorToInt(terrain.ToLocal(GlobalPosition).Z);

        bool Solid(int tileX, int tileY)
        {
            if (tool == null) return false;
            return Blocks.IsFullSolidModel((int)tool.GetVoxel(
                new Vector3I(tileX, -tileY - 1, cellZ)));
        }
        bool Liquid(int tileX, int tileY)
        {
            if (main?.FluidSystem == null || terrain == null) return false;
            Vector3 cellWorld = terrain.ToGlobal(new Vector3(
                tileX + 0.5f, -tileY - 0.5f, cellZ + 0.5f));
            return main.FluidSystem.GetFluidAt(cellWorld) != FluidType.None;
        }
        Player? target = Player;
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        float playerXPx = 0f;
        float playerYPx = 0f;
        bool canHit = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenterWorld =
                target.GlobalPosition + Vector3.Up * 0.85f;
            playerXPx = targetCenterWorld.X / Ai125Pixel;
            playerYPx = -targetCenterWorld.Y / Ai125Pixel;
            Vector3 selfWorld = Ai125PixelToWorld(
                _ai125State.CenterXPx, _ai125State.CenterYPx);
            canHit = Ai125TerrainCanHit(tool, selfWorld, targetCenterWorld);
        }

        // Vanilla NPC 686 has noTileCollide=true in SetDefaults, so UpdateNPC
        // skips UpdateCollision and wet/collideX/collideY stay false. The pop
        // branches are pure-state faithful and still reached by lethal damage.
        var ctx = new Ai125Context
        {
            TargetValid = targetValid,
            PlayerCenterXPx = playerXPx,
            PlayerCenterYPx = playerYPx,
            WindSpeedTarget = main?.WorldEvents?.WindSpeedTarget ?? 0f,
            CanHit = canHit,
            SelfWet = false,
            CollideX = false,
            CollideY = false,
            OldVelocityXPx = _ai125OldVelocityXPx,
            OldVelocityYPx = _ai125OldVelocityYPx,
        };
        _ai125State = StepAi125State(_ai125State, ctx, Solid, Liquid,
            _ai125Events);
        _ai125OldVelocityXPx = _ai125State.VelocityXPx;
        _ai125OldVelocityYPx = _ai125State.VelocityYPx;
        Ai125TicksProcessed++;
        if (_ai125Events.Popped)
            HandleAi125Pop();
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        GlobalPosition = Ai125PixelToWorld(
            _ai125State.CenterXPx, _ai125State.CenterYPx);
        Velocity = new Vector3(
            _ai125State.VelocityXPx * Ai125Pixel * 60f,
            -_ai125State.VelocityYPx * Ai125Pixel * 60f, 0f);
    }

    private static bool Ai125TerrainCanHit(VoxelTool? tool, Vector3 from, Vector3 to)
    {
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    private void HandleAi125Pop()
    {
        if (_ai125PopHandled) return;
        _ai125PopHandled = true;
        Ai125PopCount++;
        Ai125PopSoundCount++;
        SoundManager.PlayAt("NPC_Killed_63", GlobalPosition, -4f, 0.04f);
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Network?.IsClient == true)
        {
            QueueFree();
            return;
        }
        Ai125TransformCount++;
        Vector3 townWorld = Ai125PixelToWorld(
            _ai125State.CenterXPx + Ai125TransformCenterOffsetXPx,
            _ai125State.CenterYPx + Ai125HeightPx * 0.5f +
                Ai125TransformDropPx + 10f);
        var spawner = main?.SpawnManager;
        if (spawner != null)
        {
            var town = spawner.SpawnTownNpcInstance(Ai125TransformedTypeId,
                townWorld);
            if (town != null)
                Ai125TransformSpawnCount++;
        }
        main?.Network?.NotifyEntityDied(this);
        QueueFree();
    }

    public void PlaceAi125ForTest(Vector3 worldPos, int direction = 1,
        float vx = 0f, float vy = 0f, bool resetLocalAi0 = true)
    {
        if (!_ai125Active) return;
        _ai125AnchorZ = worldPos.Z;
        _ai125State = InitialAi125State(
            worldPos.X / Ai125Pixel, -worldPos.Y / Ai125Pixel, direction);
        _ai125State.VelocityXPx = vx;
        _ai125State.VelocityYPx = vy;
        if (!resetLocalAi0)
            _ai125State.LocalAi0 = 1f;
        _ai125OldVelocityXPx = 0f;
        _ai125OldVelocityYPx = 0f;
        _ai125TickAccumulator = 0f;
        _ai125PopHandled = false;
        GlobalPosition = worldPos;
        Velocity = Vector3.Zero;
    }

    public void AdvanceAi125ForTest(int ticks)
    {
        if (!_ai125Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi125RuntimeTick();
        }
    }
}
