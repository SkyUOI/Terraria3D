using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Exact vanilla 1.4.6.2 pure state for Mothron Egg 478 AI_089 (NPC.cs
/// 32389-32423) and Baby Mothron 479 AI_090 (NPC.cs 32424-32613).
/// Coordinates use vanilla pixel units per fixed 60 Hz tick. The runtime maps
/// 2D screen coordinates to 3D world axes (Godot Y is up, so vanilla screen-Y
/// subtract becomes Godot up), while pure tests exercise vanilla numbers.
/// </summary>
public partial class MothronEnemy
{
    public const float MothronEggPixelWorld = 0.03125f;
    public const float MothronEggPixelToSpeed = MothronEggPixelWorld * 60f;
    public const int MothronEggHatchTicksClassic = 900;
    public const int MothronEggHatchTicksExpert = 600;
    public const float MothronEggJitterFrictionGround = 0.9f;
    public const float MothronEggJitterFrictionAir = 0.99f;
    public const float MothronAi090SiblingDistancePx = 76f; // width 46 + height 30
    public const float MothronAi090SiblingPushPx = 0.1f;

    public struct MothronEggAi089State
    {
        public float Ai0;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public bool Finished;
        public bool JitteredThisTick;
    }

    public struct MothronEggAi089Context
    {
        public bool Grounded;
        public int HatchTicksThreshold;
        public float JustHitReductionTicks;
        public int JitterRollP10To119;
        public int JitterRandomY20To40;
        public int JitterRandomXNeg20To20;
    }

    public struct MothronSpawnAi090State
    {
        public int Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public Vector3 VelocityPx;
        public bool Escaping;
        public bool NoTileCollide;
        public bool SpawnDashedThisTick;
        public float EscapingTicks;
    }

    public struct MothronSpawnAi090Context
    {
        public Vector3 TargetDeltaPx;
        public Vector3 SiblingPushPx;
        public bool EclipseActive;
        public bool BodySolid;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_089 Mothron Egg.</summary>
    public static MothronEggAi089State StepMothronEggAi089State(
        MothronEggAi089State state, in MothronEggAi089Context ctx)
    {
        state.Finished = false;
        state.JitteredThisTick = false;

        if (ctx.Grounded)
        {
            state.VelocityXPx *= 0.9f;
            state.Rotation += state.VelocityXPx * 0.02f;
        }
        else
        {
            state.VelocityXPx *= 0.99f;
            state.Rotation += state.VelocityXPx * 0.04f;
        }

        if (ctx.JustHitReductionTicks > 0f)
            state.Ai0 -= ctx.JustHitReductionTicks;

        int threshold = ctx.HatchTicksThreshold > 0
            ? ctx.HatchTicksThreshold
            : MothronEggHatchTicksClassic;
        state.Ai0 += 1f;
        if (state.Ai0 >= threshold)
            state.Finished = true;

        if (ctx.Grounded && MathF.Abs(state.VelocityXPx) < 0.2f &&
            state.Ai0 >= threshold * 0.75f)
        {
            float num1331 = (state.Ai0 - threshold * 0.75f) /
                (threshold * 0.25f);
            if (ctx.JitterRollP10To119 < num1331 * 100f)
            {
                state.VelocityYScreenPx -= ctx.JitterRandomY20To40 * 0.025f;
                state.VelocityXPx += ctx.JitterRandomXNeg20To20 * 0.025f;
                float scale = 1f + num1331 * 2f;
                state.VelocityXPx *= scale;
                state.VelocityYScreenPx *= scale;
                state.JitteredThisTick = true;
            }
        }
        return state;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_090 Baby Mothron.</summary>
    public static MothronSpawnAi090State StepMothronSpawnAi090State(
        MothronSpawnAi090State state, in MothronSpawnAi090Context ctx)
    {
        state.NoTileCollide = state.Ai0 is 1 or 2 or 21;
        state.SpawnDashedThisTick = false;

        if (!ctx.EclipseActive)
        {
            state.Escaping = true;
            state.NoTileCollide = true;
            state.VelocityPx.Y = MathF.Min(state.VelocityPx.Y + 0.2f, 8f);
            state.EscapingTicks += 1f;
            return state;
        }

        if (state.Ai0 is 0 or 1)
            state.VelocityPx += ctx.SiblingPushPx;

        switch (state.Ai0)
        {
            case 0:
                {
                    float length = ctx.TargetDeltaPx.Length();
                    if (length > 800f)
                    {
                        state.Ai0 = 1;
                        state.Ai1 = 0f;
                        state.Ai2 = 0f;
                        state.Ai3 = 0f;
                        return state;
                    }
                    if (length > 200f)
                    {
                        float speed = 5.5f + length / 100f + state.Ai1 / 15f;
                        Vector3 desired = length > 0.0001f
                            ? ctx.TargetDeltaPx / length * speed
                            : Vector3.Zero;
                        state.VelocityPx = (state.VelocityPx * 39f + desired) / 40f;
                    }
                    else if (state.VelocityPx.Length() > 2f)
                    {
                        state.VelocityPx *= 0.95f;
                    }
                    else if (state.VelocityPx.Length() < 1f)
                    {
                        state.VelocityPx *= 1.05f;
                    }
                    state.Ai1 += 1f;
                    if (state.Ai1 >= 90f)
                    {
                        state.Ai1 = 0f;
                        state.Ai0 = 2;
                    }
                    return state;
                }
            case 1:
                {
                    if (ctx.TargetDeltaPx.Length() < 300f && !ctx.BodySolid)
                    {
                        state.Ai0 = 0;
                        state.Ai1 = 0f;
                        state.Ai2 = 0f;
                    }
                    state.Ai2 += 1f / 60f;
                    float length = ctx.TargetDeltaPx.Length();
                    float speed = 5.5f + state.Ai2 + length / 150f;
                    Vector3 desired = length > 0.0001f
                        ? ctx.TargetDeltaPx / length * speed
                        : Vector3.Zero;
                    state.VelocityPx = (state.VelocityPx * 34f + desired) / 35f;
                    return state;
                }
            case 2:
                {
                    Vector3 aim = ctx.TargetDeltaPx + new Vector3(0f, 8f, 0f);
                    float length = aim.Length();
                    Vector3 desired = length > 0.0001f
                        ? aim / length * 9f
                        : Vector3.Zero;
                    state.VelocityPx = (state.VelocityPx * 7f + desired) / 8f;
                    state.Ai1 += 1f;
                    if (state.Ai1 > 10f)
                    {
                        state.VelocityPx = desired;
                        state.Ai0 = 21;
                        state.Ai1 = 0f;
                        state.SpawnDashedThisTick = true;
                    }
                    return state;
                }
            case 21:
                {
                    state.VelocityPx *= 1.01f;
                    state.Ai1 += 1f;
                    if (state.Ai1 > 45f)
                    {
                        if (!ctx.BodySolid)
                        {
                            state.Ai0 = 0;
                            state.Ai1 = 0f;
                            state.Ai2 = 0f;
                        }
                        else if (state.Ai1 > 90f)
                        {
                            state.Ai0 = 1;
                            state.Ai1 = 0f;
                            state.Ai2 = 0f;
                        }
                    }
                    return state;
                }
            default:
                {
                    state.Ai0 = 0;
                    state.Ai1 = 0f;
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                    return state;
                }
        }
    }

    private float _ai089TickAccumulator;
    private float _eggRotationRadians;
    private float _ai090TickAccumulator;
    private MothronSpawnAi090State _ai090State;
    private bool _ai090Initialized;

    public float EggRotationRadians => _eggRotationRadians;
    public Vector3 SpawnAi090VelocityPx => _ai090State.VelocityPx;
    public float SpawnAi090Ai1 => _ai090State.Ai1;
    public float SpawnAi090Ai2 => _ai090State.Ai2;

    private void InitializeAi090State(int state)
    {
        _ai090State = new MothronSpawnAi090State();
        _ai090State.Ai0 = state;
        _ai090TickAccumulator = 0f;
        _ai090Initialized = true;
    }

    private void EnsureAi090State()
    {
        if (_ai090Initialized) return;
        InitializeAi090State(_state);
        if (_state == 2)
            _ai090State.Ai1 = 9f; // mirrors test hook initialization
    }

    private bool MothronBodySolid()
    {
        var main = GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        // 46x30 px body centered at GlobalPosition: half extents 23x15 px = 0.71875 x 0.46875 m.
        float halfW = 23f * PxWorld;
        float halfH = 15f * PxWorld;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - halfW + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + halfW - 0.0001f);
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
        return false;
    }

    private Vector3 ComputeSpawnSiblingPushPx()
    {
        Vector3 push = Vector3.Zero;
        var tree = GetTree();
        if (tree == null) return push;
        foreach (Node node in tree.GetNodesInGroup("mothron_young"))
        {
            if (node is not MothronEnemy other || ReferenceEquals(other, this) ||
                !GodotObject.IsInstanceValid(other) || other.IsDead ||
                other.IsQueuedForDeletion() || other.NpcId != 479)
                continue;
            Vector3 diffPx = (other.GlobalPosition - GlobalPosition) / PxWorld;
            float length = diffPx.Length();
            if (length <= 0.0001f || length >= MothronAi090SiblingDistancePx)
                continue;
            Vector3 vector177 = -diffPx / length * MothronAi090SiblingPushPx;
            push += vector177;
            // Vanilla sibling loop also subtracts vector177 from the other NPC.
            other.Velocity -= vector177 * PxTickToSpeed;
        }
        return push;
    }
}
