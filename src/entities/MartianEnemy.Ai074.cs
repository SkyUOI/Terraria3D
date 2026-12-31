using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_074 (NPC.cs 29698-29961) for Martian Drone 388.
/// 2D screen pixels map onto a 3D vector: horizontal X becomes the XZ
/// direction toward the target, screen-down Y becomes -Godot Y. The 2D
/// rotation cone therefore becomes an elevation/depression gate.
/// </summary>
public partial class MartianEnemy
{
    public const float Ai074Pixel = 0.03125f;
    public const float Ai074ApproachSpeedPx = 10f;
    public const float Ai074WaypointUpPx = 200f;
    public const float Ai074MinApproachDistancePx = 0f;
    public const float Ai074MaxApproachDistancePx = 750f;
    public const int Ai074ApproachSteerDivisor = 30;
    public const float Ai074BrakeFactor = 0.95f;
    public const int Ai074BrakeTicks = 30;
    public const float Ai074DashSpeedPx = 14f;
    public const int Ai074AimJitterHalfRangePx = 50;
    public const float Ai074AimJitterScale = 0.04f;
    public const int Ai074DashMaxTicks = 30;
    public const float Ai074DashAbortDistancePx = 100f;
    public const float Ai074DashMinSpeedPx = 7f;
    public const int Ai074DashSteerDivisor = 20;
    public const float Ai074DetonationProximityPx = 64f;
    public const float Ai074DetonationHalfExtentPx = 96f;
    public const float Ai074DetonationHalfExtentWorld = Ai074DetonationHalfExtentPx * Ai074Pixel;
    public const float Ai074DetonateClassicDamage = 80f;
    public const int Ai074DetonateTicks = 3;
    public const float Ai074LoSOverrideTicks = 120f;
    public const float Ai074ConeSectorDivisor = 8f;

    public struct Ai074State
    {
        public int Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public Vector3 AimHorizontalDir;
        public Vector3 VelocityPx;
        public float Rotation;
        public bool EnteredDetonationThisTick;
        public bool DetonatedThisTick;
    }

    public struct Ai074Context
    {
        public Vector3 ToTargetCenterPx;
        public bool CanHit;
        public bool SolidOverlap;
    }

    private static Vector3 Ai074SafeNormalize(Vector3 value, Vector3 fallback)
    {
        float length = value.Length();
        return length > 0.000001f ? value / length : fallback;
    }

    private static float Ai074ComputeRotation(Vector3 velocityPx)
    {
        float horizontal = new Vector2(velocityPx.X, velocityPx.Z).Length();
        float screenDown = -velocityPx.Y;
        if (horizontal <= 0.0001f && Mathf.Abs(screenDown) <= 0.0001f)
            return 0f;
        return Mathf.Atan2(screenDown, horizontal);
    }

    private static int NextAi074Jitter(Func<int, int, int> nextInt)
    {
        int value = nextInt(-Ai074AimJitterHalfRangePx, Ai074AimJitterHalfRangePx + 1);
        return Math.Clamp(value, -Ai074AimJitterHalfRangePx, Ai074AimJitterHalfRangePx);
    }

    /// <summary>
    /// Vanilla NPC.GetAttackDamage_ScaledByDifficulty(80): GameDifficultyData
    /// EnemyDamageMultiplier (Journey 0.5, Classic 1, Expert 2, Master 3,
    /// Legendary 5.3333335).
    /// </summary>
    public static int ResolveAi074DetonateDamage(string? difficulty)
    {
        float scale = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" => 3f,
            "Legendary" => 16f / 3f,
            _ => 1f,
        };
        return (int)(Ai074DetonateClassicDamage * scale);
    }

    public static Ai074State StepAi074State(Ai074State state, in Ai074Context ctx,
        Func<int, int, int> nextInt)
    {
        state.EnteredDetonationThisTick = false;
        state.DetonatedThisTick = false;
        int previousState = state.Ai0;
        state.Rotation = Ai074ComputeRotation(state.VelocityPx);
        Vector3 hdir = state.AimHorizontalDir;
        hdir.Y = 0f;
        hdir = hdir.LengthSquared() > 0.000001f ? hdir.Normalized() : Vector3.Right;
        state.AimHorizontalDir = hdir;

        Vector3 toTarget = ctx.ToTargetCenterPx;
        float distance = toTarget.Length();
        float horizontal = new Vector2(toTarget.X, toTarget.Z).Length();
        float screenDown = -toTarget.Y;
        float targetAngle = horizontal > 0.0001f || Mathf.Abs(screenDown) > 0.0001f
            ? Mathf.Atan2(screenDown, horizontal)
            : 0f;
        Vector3 targetDir = Ai074SafeNormalize(toTarget, Vector3.Zero);
        Vector3 approachDashDir = targetDir * Ai074ApproachSpeedPx;
        Vector3 waypointDelta = toTarget + Vector3.Up * Ai074WaypointUpPx;
        Vector3 waypointDir = Ai074SafeNormalize(waypointDelta, Vector3.Up) *
            Ai074ApproachSpeedPx;

        if (state.Ai0 == 0)
        {
            Vector3 targetFlat = new(toTarget.X, 0f, toTarget.Z);
            Vector3 transitionDir = targetFlat.LengthSquared() > 0.000001f
                ? targetFlat.Normalized()
                : hdir;
            bool canHit = ctx.CanHit;
            if (state.Ai3 >= Ai074LoSOverrideTicks)
                canHit = true;
            bool inCone = targetAngle > Mathf.Pi / Ai074ConeSectorDivisor &&
                targetAngle < Mathf.Pi - Mathf.Pi / Ai074ConeSectorDivisor;
            canHit = canHit && inCone;
            bool tooClose = distance < Ai074MinApproachDistancePx;
            bool tooFar = distance > Ai074MaxApproachDistancePx;
            if (tooClose || tooFar || !canHit)
            {
                state.VelocityPx = (state.VelocityPx * (Ai074ApproachSteerDivisor - 1) +
                    waypointDir) / Ai074ApproachSteerDivisor;
                if (!canHit)
                {
                    if (!tooClose && !tooFar)
                        state.Ai3 += 1f;
                }
                else
                {
                    state.Ai3 = 0f;
                }
            }
            else
            {
                state.Ai0 = 1;
                state.AimHorizontalDir = transitionDir;
                state.Ai2 = approachDashDir.Dot(transitionDir);
                state.Ai3 = -approachDashDir.Y;
            }
        }
        else if (state.Ai0 == 1)
        {
            state.VelocityPx *= Ai074BrakeFactor;
            state.Ai1 += 1f;
            if (state.Ai1 >= Ai074BrakeTicks)
            {
                state.Ai0 = 2;
                state.Ai1 = 0f;
                int jitterH = NextAi074Jitter(nextInt);
                int jitterDown = NextAi074Jitter(nextInt);
                float aimHorizontal = state.Ai2 + jitterH * Ai074AimJitterScale;
                float aimDown = state.Ai3 + jitterDown * Ai074AimJitterScale;
                Vector3 aim = state.AimHorizontalDir * aimHorizontal +
                    Vector3.Up * -aimDown;
                state.VelocityPx = aim.LengthSquared() > 0.00000001f
                    ? aim.Normalized() * Ai074DashSpeedPx
                    : state.AimHorizontalDir * Ai074DashSpeedPx;
            }
        }
        else if (state.Ai0 == 2)
        {
            state.Ai1 += 1f;
            float speed = state.VelocityPx.Length();
            bool droneBelowTarget = toTarget.Y > 0f;
            bool abortByTimer = state.Ai1 >= Ai074DashMaxTicks &&
                distance > Ai074DashAbortDistancePx && droneBelowTarget;
            if (abortByTimer || speed < Ai074DashMinSpeedPx)
            {
                state.Ai0 = 0;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
                state.VelocityPx /= 2f;
            }
            else
            {
                Vector3 dir = Ai074SafeNormalize(toTarget, state.AimHorizontalDir);
                state.VelocityPx = (state.VelocityPx * (Ai074DashSteerDivisor - 1) +
                    dir * speed) / Ai074DashSteerDivisor;
            }
            if (ctx.SolidOverlap)
            {
                state.Ai0 = 3;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }

        if (state.Ai0 != 3 && distance < Ai074DetonationProximityPx)
        {
            state.Ai0 = 3;
            state.Ai1 = 0f;
            state.Ai2 = 0f;
            state.Ai3 = 0f;
        }
        if (state.Ai0 != 3)
            return state;
        if (previousState != 3)
            state.EnteredDetonationThisTick = true;
        state.VelocityPx = Vector3.Zero;
        state.Ai1 += 1f;
        if (state.Ai1 >= Ai074DetonateTicks)
            state.DetonatedThisTick = true;
        return state;
    }

    // ===== Runtime =====

    private bool _ai074Initialized;
    private Ai074State _ai074State;
    private float _ai074Accumulator;
    private bool _ai074Exploded;
    private bool _ai074SelfDestructed;
    private int _ai074TicksProcessed;
    private int _ai074DetonationTicks;
    private int _ai074LastDetonationDamage;

    public bool IsAi074MartianDrone => NpcId == 388;
    public int MartianDroneAi0 => _ai074State.Ai0;
    public float MartianDroneAi1 => _ai074State.Ai1;
    public float MartianDroneAi2 => _ai074State.Ai2;
    public float MartianDroneAi3 => _ai074State.Ai3;
    public Vector3 MartianDroneVelocityPx => _ai074State.VelocityPx;
    public Vector3 MartianDroneAimHorizontalDir => _ai074State.AimHorizontalDir;
    public float MartianDroneRotation => _ai074State.Rotation;
    public bool MartianDroneExploded => _ai074Exploded;
    public int MartianDroneTicksProcessed => _ai074TicksProcessed;
    public int MartianDroneDetonationTicks => _ai074DetonationTicks;
    public int MartianDroneLastDetonationDamage => _ai074LastDetonationDamage;

    private void EnsureAi074Initialized()
    {
        if (_ai074Initialized) return;
        _ai074Initialized = true;
        _ai074State = new Ai074State { AimHorizontalDir = Vector3.Right };
        _ai074Accumulator = 0f;
        _ai074Exploded = false;
        _ai074SelfDestructed = false;
        _ai074TicksProcessed = 0;
        _ai074DetonationTicks = 0;
        _ai074LastDetonationDamage = 0;
    }

    private int NextAi074Int(int min, int maxExclusive) =>
        maxExclusive <= min ? min : GD.RandRange(min, maxExclusive - 1);

    private bool Ai074CanHit(Vector3 from, Vector3 to)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool Ai074SolidOverlap()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = Data.WidthPx * 0.5f * Ai074Pixel;
        float halfY = Data.HeightPx * 0.5f * Ai074Pixel;
        float halfZ = halfX;
        Vector3 pos = GlobalPosition;
        Vector3I min = FluidSystem.WorldToCell(
            pos - new Vector3(halfX, halfY, halfZ));
        Vector3I max = FluidSystem.WorldToCell(
            pos + new Vector3(halfX, halfY, halfZ));
        for (int x = min.X; x <= max.X; x++)
        {
            for (int y = min.Y; y <= max.Y; y++)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
                }
            }
        }
        return false;
    }

    private void ApplyAi074DetonationShape()
    {
        float side = Ai074DetonationHalfExtentWorld * 2f;
        var collider = GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (collider != null)
        {
            collider.Shape = new BoxShape3D { Size = new Vector3(side, side, side) };
            collider.Position = Vector3.Zero;
        }
        ConfigureContactDamageShape(new BoxShape3D
        {
            Size = new Vector3(side, side, side),
        });
    }

    private void TryAi074DetonationContact(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 delta = targetCenter - GlobalPosition;
        float horizontalReach = Ai074DetonationHalfExtentWorld + 10f * Ai074Pixel;
        float verticalReach = Ai074DetonationHalfExtentWorld + 21f * Ai074Pixel;
        if (Mathf.Abs(delta.X) > horizontalReach ||
            Mathf.Abs(delta.Z) > horizontalReach ||
            Mathf.Abs(delta.Y) > verticalReach)
            return;
        DealContactDamageToPlayerForTest(target, 3f);
    }

    private void TickAi074Runtime(float dt)
    {
        if (NpcId != 388 || IsDead || _ai074Exploded || dt <= 0f) return;
        EnsureAi074Initialized();
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0 ? players[0] as Player : null;
        }
        if (target == null || target.IsDead) return;
        _ai074Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_ai074Accumulator);
        if (steps <= 0) return;
        _ai074Accumulator -= steps;
        for (int i = 0; i < steps && !IsDead && !_ai074Exploded; i++)
            StepAi074RuntimeTick(target);
    }

    private void StepAi074RuntimeTick(Player target)
    {
        var main = GetTree()?.CurrentScene as Main;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai074Pixel;
        var ctx = new Ai074Context
        {
            ToTargetCenterPx = toTargetPx,
            CanHit = Ai074CanHit(GlobalPosition, targetCenter),
            SolidOverlap = Ai074SolidOverlap(),
        };
        _ai074State = StepAi074State(_ai074State, in ctx, NextAi074Int);
        _ai074TicksProcessed++;

        if (_ai074State.Ai0 == 3)
        {
            _ai074DetonationTicks++;
            if (_ai074State.EnteredDetonationThisTick)
            {
                int detonationDamage = ResolveAi074DetonateDamage(main?.WorldDifficulty);
                _ai074LastDetonationDamage = detonationDamage;
                ContactDamage = detonationDamage;
                AttackDamage = detonationDamage;
                ApplyAi074DetonationShape();
                var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
                if (sprite != null) sprite.Visible = false;
                var modelRoot = GetNodeOrNull<Node3D>("Enemy3dModel");
                if (modelRoot != null) modelRoot.Visible = false;
            }
            SpawnDust(10, 31, 1.5f, 1.5f, true);
            SpawnDust(40, 226, 2.1f, 0.5f, true);
            TryAi074DetonationContact(target);
            if (_ai074State.DetonatedThisTick)
            {
                PlayEnemySound("Item_14");
                SpawnDust(10, 226, 2.5f, 0.5f);
                _ai074Exploded = true;
                _ai074SelfDestructed = true;
                Velocity = Vector3.Zero;
                if (Health != null && !Health.IsDead)
                    Health.Kill();
            }
            Velocity = Vector3.Zero;
            return;
        }

        GlobalPosition += _ai074State.VelocityPx * Ai074Pixel;
        Velocity = _ai074State.VelocityPx * (Ai074Pixel * 60f);
    }

    /// <summary>Deterministic test helper for setting the pure AI_074 state.</summary>
    public void SetAi074StateForTest(int ai0, float ai1 = 0f, float ai2 = 0f,
        float ai3 = 0f, Vector3? velocityPx = null)
    {
        EnsureAi074Initialized();
        _ai074State.Ai0 = ai0;
        _ai074State.Ai1 = ai1;
        _ai074State.Ai2 = ai2;
        _ai074State.Ai3 = ai3;
        _ai074State.VelocityPx = velocityPx ?? Vector3.Zero;
        _ai074State.AimHorizontalDir = Vector3.Right;
        _ai074State.Rotation = 0f;
        _ai074State.EnteredDetonationThisTick = false;
        _ai074State.DetonatedThisTick = false;
        _ai074Accumulator = 0f;
    }

    /// <summary>Deterministic test helper: advance real runtime ticks without waiting frames.</summary>
    public void AdvanceAi074ForTest(int ticks)
    {
        if (NpcId != 388 || IsDead) return;
        EnsureAi074Initialized();
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (IsDead || _ai074Exploded) return;
            StepAi074RuntimeTick(target);
        }
    }
}
