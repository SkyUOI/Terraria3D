using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC.cs AI_080 (NPC 399 Martian Probe, 30848-30924).
/// Pure fixed-60Hz state machine plus the runtime bridge that maps 2D X to
/// Godot world X, 2D screen Y to Godot -Y, and uses voxel cells/ray collision.
/// </summary>
public partial class MartianProbe
{
    public const float Ai080Pixel = 0.03125f;
    public const int Ai080WidthPx = 42;
    public const int Ai080HeightPx = 72;
    public const float Ai080PatrolSpeedPx = 3f;
    public const float Ai080PatrolVerticalAccelPx = 0.05f;
    public const float Ai080PatrolUpCapPx = 3.5f;
    public const float Ai080PatrolDownCapPx = 1.5f;
    public const int Ai080SolidScanCells = 30;
    public const int Ai080LowSolidCells = 15;
    public const int Ai080MidSolidCells = 20;
    public const float Ai080ScanDecay = 0.95f;
    public const float Ai080ScanTicks = 60f;
    public const float Ai080AscendVerticalAccelPx = 0.1f;
    public const float Ai080AscendVerticalCapPx = 10f;
    public const float Ai080AscendHorizontalAccelPx = 0.05f;
    public const float Ai080AscendHorizontalCapPx = 4f;
    public const float Ai080AscendTicks = 180f;
    public const float Ai080ScanDistancePx = 352f;

    public struct Ai080State
    {
        public float Ai0; // 0 patrol, 1 scan, 2 ascend
        public float Ai1; // scan / ascend counter
        public float Ai3; // horizontal ascend acceleration sign
        public int Direction; // vanilla direction -1/0/+1
        public Vector3 VelocityPx; // Godot axes pixels per tick (Y up)
        public bool NoTileCollide;
        public bool TriggeredInvasion;
        public bool TargetMissing;
    }

    public struct Ai080Context
    {
        public bool PlayerValid;
        public Vector3 PlayerCenterDeltaPx; // Godot axes px (player center - probe center)
        public bool CollideX;
        public int SolidBelowCells;
        public bool InWorld;
        public bool AboveWorldTop;
        public bool IsClient;
    }

    public static Ai080State StepAi080State(Ai080State state, in Ai080Context ctx)
    {
        state.TriggeredInvasion = false;
        state.TargetMissing = false;

        if (state.Ai0 == 0f)
        {
            if (state.Direction == 0 && ctx.PlayerValid)
                state.Direction = ctx.PlayerCenterDeltaPx.X < 0f ? -1 : 1;
            if (ctx.CollideX)
                state.Direction = -state.Direction;
            state.VelocityPx.X = Ai080PatrolSpeedPx * state.Direction;

            int below = ctx.InWorld
                ? Mathf.Clamp(ctx.SolidBelowCells, 0, Ai080SolidScanCells)
                : Ai080SolidScanCells;
            if (below < Ai080LowSolidCells)
                state.VelocityPx.Y = Mathf.Min(
                    state.VelocityPx.Y + Ai080PatrolVerticalAccelPx,
                    Ai080PatrolUpCapPx);
            else if (below < Ai080MidSolidCells)
                state.VelocityPx.Y *= Ai080ScanDecay;
            else
                state.VelocityPx.Y = Mathf.Max(
                    state.VelocityPx.Y - Ai080PatrolVerticalAccelPx,
                    -Ai080PatrolDownCapPx);

            if (!ctx.PlayerValid)
            {
                state.TargetMissing = true;
                return state;
            }
            if (ctx.PlayerCenterDeltaPx.Length() < Ai080ScanDistancePx &&
                ctx.PlayerCenterDeltaPx.Y < 0f)
            {
                state.Ai0 = 1f;
                state.Ai1 = 0f;
            }
        }
        else if (state.Ai0 == 1f)
        {
            state.Ai1 += 1f;
            state.VelocityPx *= Ai080ScanDecay;
            if (state.Ai1 >= Ai080ScanTicks)
            {
                state.Ai1 = 0f;
                state.Ai0 = 2f;
                if (ctx.PlayerValid)
                    state.Ai3 = ctx.PlayerCenterDeltaPx.X > 0f ? -1f : 1f;
                else
                    state.Ai3 = 1f;
            }
        }
        else if (state.Ai0 == 2f)
        {
            state.NoTileCollide = true;
            state.Ai1 += 1f;
            state.VelocityPx.Y = Mathf.Min(
                state.VelocityPx.Y + Ai080AscendVerticalAccelPx,
                Ai080AscendVerticalCapPx);
            state.VelocityPx.X = Mathf.Min(
                state.VelocityPx.X + state.Ai3 * Ai080AscendHorizontalAccelPx,
                Ai080AscendHorizontalCapPx);
            if ((ctx.AboveWorldTop || state.Ai1 >= Ai080AscendTicks) &&
                !ctx.IsClient)
                state.TriggeredInvasion = true;
        }
        return state;
    }

    private bool _ai080Initialized;
    private Ai080State _ai080State;
    private float _ai080Accumulator;
    private bool _ai080CollideX;
    private bool _ai080Triggered;
    private float _ai080ScanTicks;

    // Vanilla NPC.CheckActive for Martian Probe 399: the generic clock runs
    // for ai0 == 0, while ai0 == 1/2 (scan/ascend) resets timeLeft to
    // activeTime and keeps the probe active (NPC.cs 64964-64968).
    private readonly AiDespawnClock _ai080DespawnClock = new();
    public int AiDespawnTimeLeft => _ai080DespawnClock.TimeLeft;
    public bool AiDespawnEncouraged => _ai080DespawnClock.DespawnEncouraged;
    public bool AiDespawnRemoved { get; private set; }

    public void SetAiDespawnClockForTest(int timeLeft, bool encouraged)
    {
        _ai080DespawnClock.SetState(timeLeft, encouraged);
        AiDespawnRemoved = false;
    }

    public void ResetAiDespawnClockForTest()
    {
        _ai080DespawnClock.Reset();
        AiDespawnRemoved = false;
    }

    private Vector2 Ai080DespawnColliderHalfExtents()
    {
        var collider = HitCollider ?? GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (collider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (collider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
                box.Size.Y * 0.5f);
        if (collider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(Ai080WidthPx * Ai080Pixel * 0.5f,
            Ai080HeightPx * Ai080Pixel * 0.5f);
    }

    private void StepAi080DespawnClock()
    {
        if (IsDead || IsQueuedForDeletion() || AiDespawnRemoved) return;
        if (_ai080State.Ai0 is 1f or 2f)
        {
            // flag2 = true and timeLeft = activeTime every tick; then the
            // shared decrement leaves 749 so it can never be removed.
            _ai080DespawnClock.SetState(AiDespawnClock.ActiveTimeTicks, false);
        }
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0 ? players[0] as Player : null;
        }
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target);
        Vector3 playerCenter = hasTarget
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + new Vector3(10000f, 0f, 0f);
        Vector2 half = Ai080DespawnColliderHalfExtents();
        if (!_ai080DespawnClock.Step(GlobalPosition, playerCenter,
            half.X, half.Y))
            return;
        AiDespawnRemoved = true;
        QueueFree();
    }

    public int State => Mathf.RoundToInt(_ai080State.Ai0);
    public float StateTimer => _ai080State.Ai0 is 1f or 2f
        ? _ai080State.Ai1 / 60f
        : 0f;
    public float ScanTicks => _ai080ScanTicks;
    public bool HasTriggeredInvasion => _ai080Triggered;
    public float Ai1 => _ai080State.Ai1;
    public float Ai3 => _ai080State.Ai3;
    public int PatrolDirection => _ai080State.Direction;
    public Vector3 Ai080VelocityPx => _ai080State.VelocityPx;
    public bool NoTileCollide => _ai080State.NoTileCollide;
    public bool Ai080TargetMissing => _ai080State.TargetMissing;
    public Color ProbeLightColor => _light?.LightColor ?? new Color(0, 0, 0, 0);

    private void EnsureAi080Initialized()
    {
        if (_ai080Initialized) return;
        _ai080Initialized = true;
        _ai080State = default;
        _ai080Accumulator = 0f;
        _ai080CollideX = false;
        _ai080Triggered = false;
        _ai080ScanTicks = 0f;
    }

    private static bool IsAi080InWorldCell(Vector3I cell, int margin)
    {
        if (!WorldPlan.IsBounded)
            return cell.Y >= WorldPlan.MinWorldY + margin &&
                cell.Y <= WorldPlan.SkyCeilingY - margin;
        return cell.X >= WorldPlan.MinWorldX + margin &&
            cell.X <= WorldPlan.MaxWorldX - margin &&
            cell.Y >= WorldPlan.MinWorldY + margin &&
            cell.Y <= WorldPlan.SkyCeilingY - margin &&
            cell.Z >= WorldPlan.MinWorldZ + margin &&
            cell.Z <= WorldPlan.MaxWorldZ - margin;
    }

    private Ai080Context BuildAi080Context()
    {
        var main = GetTree()?.CurrentScene as Main;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0 ? players[0] as Player : null;
        }
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 playerDeltaPx = targetValid && target != null
            ? (target.GlobalPosition - GlobalPosition) / Ai080Pixel
            : Vector3.Zero;

        bool inWorld = false;
        bool aboveWorldTop = false;
        int solidBelow = Ai080SolidScanCells;
        var terrain = main?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            Vector3 localCenter = terrain.ToLocal(GlobalPosition);
            float halfHeightVoxels = Ai080HeightPx * 0.5f * Ai080Pixel /
                Constants.BlockSize;
            aboveWorldTop = localCenter.Y >
                WorldPlan.SkyCeilingY + halfHeightVoxels;
            Vector3I centerCell = FluidSystem.WorldToCell(GlobalPosition);
            inWorld = IsAi080InWorldCell(centerCell, Ai080SolidScanCells);
            if (inWorld && tool != null)
            {
                for (int i = 0; i < Ai080SolidScanCells; i++)
                {
                    var cell = new Vector3I(
                        centerCell.X, centerCell.Y - i, centerCell.Z);
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                    {
                        solidBelow = i;
                        break;
                    }
                }
            }
        }
        return new Ai080Context
        {
            PlayerValid = targetValid,
            PlayerCenterDeltaPx = playerDeltaPx,
            CollideX = _ai080CollideX,
            SolidBelowCells = solidBelow,
            InWorld = inWorld,
            AboveWorldTop = aboveWorldTop,
            IsClient = main?.Network?.IsClient == true,
        };
    }

    private void StepAi080Tick()
    {
        EnsureAi080Initialized();
        var ctx = BuildAi080Context();
        float previousState = _ai080State.Ai0;
        _ai080State = StepAi080State(_ai080State, in ctx);
        if (previousState is 1f or 2f)
            _ai080ScanTicks += 1f;
        if (!Mathf.IsEqualApprox(previousState, _ai080State.Ai0))
            UpdateLightColor();

        if (!_ai080State.NoTileCollide)
        {
            bool nextCollideX = false;
            Vector3 motion = _ai080State.VelocityPx * Ai080Pixel;
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (normal.Y > 0.5f)
                {
                    if (_ai080State.VelocityPx.Y < 0f)
                        _ai080State.VelocityPx.Y = 0f;
                }
                else if (normal.Y < -0.5f)
                {
                    if (_ai080State.VelocityPx.Y > 0f)
                        _ai080State.VelocityPx.Y = 0f;
                }
                else
                {
                    Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                    if (flatNormal.LengthSquared() > 0.0001f)
                    {
                        flatNormal = flatNormal.Normalized();
                        float into = _ai080State.VelocityPx.X * flatNormal.X +
                            _ai080State.VelocityPx.Z * flatNormal.Z;
                        if (into < 0f)
                        {
                            _ai080State.VelocityPx.X -= into * flatNormal.X;
                            _ai080State.VelocityPx.Z -= into * flatNormal.Z;
                            nextCollideX = true;
                        }
                    }
                }
            }
            _ai080CollideX = nextCollideX;
        }
        else
        {
            GlobalPosition += _ai080State.VelocityPx * Ai080Pixel;
            _ai080CollideX = false;
        }

        if (_ai080State.TriggeredInvasion)
        {
            _ai080Triggered = true;
            Velocity = _ai080State.VelocityPx * (Ai080Pixel * 60f);
            var main = GetTree()?.CurrentScene as Main;
            main?.WorldEvents?.NotifyMartianProbeAscended();
            QueueFree();
            return;
        }
        Velocity = _ai080State.VelocityPx * (Ai080Pixel * 60f);
        StepAi080DespawnClock();
    }

    private void TickAi080Runtime(float dt)
    {
        EnsureAi080Initialized();
        if (IsDead || _ai080Triggered || dt <= 0f) return;
        _ai080Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_ai080Accumulator);
        if (steps <= 0) return;
        _ai080Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || _ai080Triggered || IsQueuedForDeletion()) return;
            StepAi080Tick();
        }
    }

    private void AdvanceAi080ForTest(float seconds)
    {
        EnsureAi080Initialized();
        if (IsDead || _ai080Triggered) return;
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds * 60f));
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || _ai080Triggered || IsQueuedForDeletion()) break;
            StepAi080Tick();
        }
    }
}
