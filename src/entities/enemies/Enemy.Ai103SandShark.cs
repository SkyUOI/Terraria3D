using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_103 Sand Shark / Bone Biter / Flesh Reaver / Crystal Thresher
/// (NPC 542-545, NPC.cs 34258-34406). While its center tile is sand-like or
/// wet (flag122): tracks whether a sand tile sits above (flag124 -> ai[1]),
/// increments ai[2] up to 30, and if the player is not rising quickly and is
/// more than 150 px away (flag123) accelerates toward the player at 0.15 px/tick
/// (X cap 5, Y cap 3). It probes ahead along normalized velocity * body radius
/// + velocity for sand/water; when the probe is clear, horizontal velocity is
/// toward the facing direction, distance is under 400 px (700 remix), and
/// ai[2] >= 30 or ai[2] < 0, it leaps at 12 px/tick toward the player's center
/// 80 px above, resets ai[2] = -30, and on the first leap (localAI[0] == 0)
/// plays the leap sound and sets localAI[0] = -1. Without flag123 it swims
/// with 0.1 X acceleration (cap 6, over-speed *0.95), bounces X/Y collisions,
/// and oscillates Y by +/-0.01 between +/-0.06 (over 0.4 *0.95). Outside sand:
/// horizontal 0.1 acceleration toward the player when on ground (cap 1, over
/// cap *0.95) and 0.3 px/tick^2 gravity clamped to 10. Leaving sand turns a -1
/// leap marker into a 20-tick sound cooldown. 2D X/Y maps to 3D X/Y-up/Z with
/// sand/water voxel sampling and AABB collision ignoring sand tiles.
/// </summary>
public partial class Enemy
{
    public struct Ai103SandSharkState
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float LocalAi0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public int Direction;
        public int DirectionY; // Terraria sign: -1 up, +1 down
        public float Rotation;
        public int SoundDelay;
        public bool PlayLeapSound;
        public bool PlaySandSound;
        public bool LeapTriggered;
    }

    public struct Ai103SandSharkContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool TargetAvailable;
        public bool InSandOrWet;
        public bool SandAboveProbe;
        public bool ChasesPlayer;
        public bool CollideX;
        public bool CollideY;
        public float LeapDistancePx;
        public Func<Vector3, bool>? ProbeAheadSandOrWet;
    }

    public const float Ai103Pixel = 0.03125f;
    public const float Ai103WidthPx = 100f;
    public const float Ai103HeightPx = 24f;
    public const float Ai103ProbeRadiusPx = 51.4203f; // sqrt(100^2 + 24^2) / 2
    public const float Ai103LeapSoundDistanceMinPx = 10f;
    public const float Ai103CatchDistancePx = 150f;
    public const float Ai103PlayerRisingThresholdPx = 0.1f;
    public const float Ai103SandAboveOffsetPx = 24f;
    public const float Ai103SandAboveTileUp = 2f;
    public const float Ai103SandRunAccelPx = 0.15f;
    public const float Ai103SandRunMaxX = 5f;
    public const float Ai103SandRunMaxY = 3f;
    public const float Ai103SandRunProbeLengthPx = 400f;
    public const float Ai103SandRunProbeLengthRemixPx = 700f;
    public const float Ai103SwimAccelX = 0.1f;
    public const float Ai103SwimMaxX = 6f;
    public const float Ai103SwimOverSpeedDamp = 0.95f;
    public const float Ai103SwimBobAccel = 0.01f;
    public const float Ai103SwimBobThreshold = 0.06f;
    public const float Ai103SwimBobDampThreshold = 0.4f;
    public const float Ai103LeapSpeedPx = 12f;
    public const float Ai103LeapAimAbovePx = 80f;
    public const float Ai103LeapCooldownReset = -30f;
    public const float Ai103LeapCooldownTick = 30f;
    public const float Ai103LeapSoundCooldown = 20f;
    public const float Ai103GroundAccelX = 0.1f;
    public const float Ai103GroundMaxX = 1f;
    public const float Ai103GravityPx = 0.3f;
    public const float Ai103MaxFallPx = 10f;
    public const float Ai103RotationScale = 0.1f;
    public const float Ai103RotationClamp = 0.2f;
    public const int Ai103SandSoundType = 15;
    public const int Ai103SandSoundStyle = 4;
    public const float Ai103SandSoundDistanceDivisor = 40f;
    public const int Ai103SandSoundDelayMin = 10;
    public const int Ai103SandSoundDelayMax = 20;
    public const int Ai103LeapSoundType = 14;
    public const int Ai103LeapSoundStyle = 542;

    private static readonly HashSet<string> SandBlockIds = new(StringComparer.Ordinal)
    {
        "Sand",
        "Pearlsand",
        "EbonsandBlock",
        "CrimsandBlock",
        "Sandstone",
        "CorruptSandstone",
        "CrimsonSandstone",
        "HallowSandstone",
        "HardenedSand",
        "CorruptHardenedSand",
        "CrimsonHardenedSand",
        "HallowHardenedSand",
    };

    private bool _ai103SandSharkActive;
    private Ai103SandSharkState _ai103SandSharkState;
    private float _ai103TickAccumulator;
    private bool _ai103PrevCollideX;
    private bool _ai103PrevCollideY;

    public bool IsAi103SandShark => _ai103SandSharkActive;
    public Ai103SandSharkState Ai103Snapshot => _ai103SandSharkState;
    public float Ai103Ai0 => _ai103SandSharkState.Ai0;
    public float Ai103Ai1 => _ai103SandSharkState.Ai1;
    public float Ai103Ai2 => _ai103SandSharkState.Ai2;
    public float Ai103LocalAi0 => _ai103SandSharkState.LocalAi0;
    public Vector3 Ai103VelocityPx => _ai103SandSharkState.VelocityPx;
    public int Ai103Direction => _ai103SandSharkState.Direction;
    public int Ai103DirectionY => _ai103SandSharkState.DirectionY;
    public float Ai103RotationRadians => _ai103SandSharkState.Rotation;
    public int Ai103SoundDelay => _ai103SandSharkState.SoundDelay;
    public int Ai103LeapSoundsPlayed { get; private set; }
    public int Ai103SandSoundsPlayed { get; private set; }
    public int Ai103LeapsTriggered { get; private set; }

    private void ConfigureAi103SandShark()
    {
        _ai103SandSharkActive = TypeId is "SandShark" or "SandsharkCorrupt" or
            "SandsharkCrimson" or "SandsharkHallow";
        if (!_ai103SandSharkActive) return;
        _ai103SandSharkState = default;
        _ai103TickAccumulator = 0f;
        _ai103PrevCollideX = false;
        _ai103PrevCollideY = false;
        Ai103LeapSoundsPlayed = 0;
        Ai103SandSoundsPlayed = 0;
        Ai103LeapsTriggered = 0;
        IsFlying = true;
        CollisionMask = 0; // movement/collision is resolved against voxel tiles in AI_103
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void Ai103FaceTarget(ref Ai103SandSharkState state, Vector3 toPlayer,
        bool targetAvailable)
    {
        if (!targetAvailable) return;
        state.Direction = toPlayer.X < 0f ? -1 : 1;
        // Terraria Y-down: directionY = player.Center.Y < self.Center.Y ? -1 : 1.
        // In Godot Y-up that is player above (toPlayer.Y > 0) => -1 (up).
        state.DirectionY = toPlayer.Y > 0f ? -1 : 1;
    }

    /// <summary>One fixed 60 Hz AI_103 Sand Shark tick (pure).</summary>
    public static Ai103SandSharkState StepAi103SandSharkState(
        Ai103SandSharkState state, Ai103SandSharkContext ctx)
    {
        state.PlayLeapSound = false;
        state.PlaySandSound = false;
        state.LeapTriggered = false;
        if (state.SoundDelay > 0)
            state.SoundDelay--;
        Vector3 toPlayer = ctx.PlayerCenterPx - ctx.SelfCenterPx;
        if (state.Direction == 0)
            Ai103FaceTarget(ref state, toPlayer, ctx.TargetAvailable);

        bool flag122 = ctx.InSandOrWet;
        bool flag123 = ctx.TargetAvailable && ctx.ChasesPlayer;

        if (state.LocalAi0 == -1f && !flag122)
            state.LocalAi0 = Ai103LeapSoundCooldown;
        if (state.LocalAi0 > 0f)
            state.LocalAi0--;

        if (flag122)
        {
            if (state.SoundDelay == 0 && ctx.TargetAvailable)
            {
                float delay = toPlayer.Length() / Ai103SandSoundDistanceDivisor;
                if (delay < Ai103SandSoundDelayMin)
                    delay = Ai103SandSoundDelayMin;
                if (delay > Ai103SandSoundDelayMax)
                    delay = Ai103SandSoundDelayMax;
                state.SoundDelay = (int)delay;
                state.PlaySandSound = true;
            }
            bool flag124 = ctx.SandAboveProbe;
            state.Ai1 = flag124 ? 1f : 0f;
            if (state.Ai2 < Ai103LeapCooldownTick)
                state.Ai2++;

            if (flag123)
            {
                Ai103FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
                state.VelocityPx.X += state.Direction * Ai103SandRunAccelPx;
                // Terraria velocity.Y += directionY * 0.15 (Y-down) => minus in Y-up.
                state.VelocityPx.Y -= state.DirectionY * Ai103SandRunAccelPx;
                state.VelocityPx.X = Mathf.Clamp(state.VelocityPx.X,
                    -Ai103SandRunMaxX, Ai103SandRunMaxX);
                state.VelocityPx.Y = Mathf.Clamp(state.VelocityPx.Y,
                    -Ai103SandRunMaxY, Ai103SandRunMaxY);

                Vector3 probeDir = state.VelocityPx.LengthSquared() > 1e-8f
                    ? state.VelocityPx.Normalized()
                    : Vector3.Zero;
                Vector3 probePx = ctx.SelfCenterPx +
                    probeDir * Ai103ProbeRadiusPx + state.VelocityPx;
                bool flag125 = ctx.ProbeAheadSandOrWet?.Invoke(probePx) ?? false;
                float leapDistance = ctx.LeapDistancePx > 0f
                    ? ctx.LeapDistancePx
                    : Ai103SandRunProbeLengthPx;
                bool movingFacingDirection = state.Direction != 0 &&
                    Mathf.Sign(state.VelocityPx.X) == state.Direction;
                bool cooldownReady = state.Ai2 >= Ai103LeapCooldownTick ||
                    state.Ai2 < 0f;
                if (!flag125 && movingFacingDirection && toPlayer.Length() < leapDistance &&
                    cooldownReady)
                {
                    if (state.LocalAi0 == 0f)
                    {
                        state.PlayLeapSound = true;
                        state.LocalAi0 = -1f;
                    }
                    state.Ai2 = Ai103LeapCooldownReset;
                    Vector3 target = ctx.PlayerCenterPx +
                        new Vector3(0f, Ai103LeapAimAbovePx, 0f);
                    Vector3 leapDir = target - ctx.SelfCenterPx;
                    leapDir = leapDir.LengthSquared() > 1e-8f
                        ? leapDir.Normalized()
                        : Vector3.Zero;
                    state.VelocityPx = leapDir * Ai103LeapSpeedPx;
                    state.LeapTriggered = true;
                }
            }
            else
            {
                if (ctx.CollideX)
                {
                    state.VelocityPx.X *= -1f;
                    state.Direction *= -1;
                }
                if (ctx.CollideY)
                {
                    state.VelocityPx.Y *= -1f;
                    // directionY = Math.Sign(velocity.Y) in Terraria Y-down.
                    state.DirectionY = -(int)Mathf.Sign(state.VelocityPx.Y);
                    state.Ai0 = state.DirectionY;
                }

                state.VelocityPx.X += state.Direction * Ai103SwimAccelX;
                if (state.VelocityPx.X < -Ai103SwimMaxX ||
                    state.VelocityPx.X > Ai103SwimMaxX)
                    state.VelocityPx.X *= Ai103SwimOverSpeedDamp;

                state.Ai0 = flag124 ? -1f : 1f;
                if (state.Ai0 == -1f)
                {
                    // Terraria velocity.Y -= 0.01 => +0.01 in Y-up.
                    state.VelocityPx.Y += Ai103SwimBobAccel;
                    if (state.VelocityPx.Y > Ai103SwimBobThreshold)
                        state.Ai0 = 1f;
                }
                else
                {
                    state.VelocityPx.Y -= Ai103SwimBobAccel;
                    if (state.VelocityPx.Y < -Ai103SwimBobThreshold)
                        state.Ai0 = -1f;
                }
                if (Mathf.Abs(state.VelocityPx.Y) > Ai103SwimBobDampThreshold)
                    state.VelocityPx.Y *= Ai103SwimOverSpeedDamp;
            }
        }
        else
        {
            if (Mathf.Abs(state.VelocityPx.Y) < 1e-8f)
            {
                if (flag123)
                    Ai103FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
                state.VelocityPx.X += state.Direction * Ai103GroundAccelX;
                if (state.VelocityPx.X < -Ai103GroundMaxX ||
                    state.VelocityPx.X > Ai103GroundMaxX)
                    state.VelocityPx.X *= Ai103SwimOverSpeedDamp;
            }
            state.VelocityPx.Y -= Ai103GravityPx; // Terraria Y-down +0.3 => Y-up -0.3
            if (state.VelocityPx.Y < -Ai103MaxFallPx)
                state.VelocityPx.Y = -Ai103MaxFallPx;
            state.Ai0 = 1f;
        }

        // Terraria rotation = velocity.Y(Y-down) * direction * 0.1, clamped.
        state.Rotation = Mathf.Clamp(
            -state.VelocityPx.Y * state.Direction * Ai103RotationScale,
            -Ai103RotationClamp, Ai103RotationClamp);
        return state;
    }

    private static bool IsSandModel(int model)
    {
        if (model <= 0) return false;
        return SandBlockIds.Contains(Blocks.Id(model));
    }

    private bool Ai103IsSandAtWorld(Vector3 worldPos)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I cell = FluidSystem.WorldToCell(worldPos);
        return IsSandModel((int)tool.GetVoxel(cell));
    }

    private bool Ai103IsSandOrWetAtWorld(Vector3 worldPos)
    {
        if (Ai103IsSandAtWorld(worldPos)) return true;
        var fluids = Player?.MainScene?.FluidSystem;
        return fluids != null && fluids.GetFluidAt(worldPos) != FluidType.None;
    }

    private bool Ai103SandAboveProbe()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 baseWorld = GlobalPosition + Vector3.Down * (Ai103SandAboveOffsetPx * Ai103Pixel);
        Vector3I cell = FluidSystem.WorldToCell(baseWorld);
        cell += Vector3I.Up * (int)Ai103SandAboveTileUp;
        return IsSandModel((int)tool.GetVoxel(cell));
    }

    private bool Ai103BoxBlockedAt(Vector3 center)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = Ai103WidthPx * 0.5f * Ai103Pixel;
        float halfY = Ai103HeightPx * 0.5f * Ai103Pixel;
        float halfZ = Ai103HeightPx * 0.5f * Ai103Pixel;
        float[] offsets = [-0.85f, 0f, 0.85f];
        foreach (float ox in offsets)
        {
            foreach (float oy in offsets)
            {
                foreach (float oz in offsets)
                {
                    Vector3 sample = center + new Vector3(
                        ox * halfX, oy * halfY, oz * halfZ);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0 || !Blocks.IsSolidModel(model)) continue;
                    if (IsSandModel(model)) continue; // ForSandshark ignored tiles
                    return true;
                }
            }
        }
        return false;
    }

    private void MoveAi103SandSharkTick()
    {
        _ai103PrevCollideX = false;
        _ai103PrevCollideY = false;
        Vector3 delta = _ai103SandSharkState.VelocityPx * Ai103Pixel;
        Vector3 pos = GlobalPosition;

        if (Mathf.Abs(delta.X) > 1e-8f)
        {
            Vector3 nextX = pos + new Vector3(delta.X, 0f, 0f);
            if (Ai103BoxBlockedAt(nextX))
            {
                _ai103SandSharkState.VelocityPx.X = 0f;
                _ai103PrevCollideX = true;
            }
            else
            {
                pos.X = nextX.X;
            }
        }
        if (Mathf.Abs(delta.Y) > 1e-8f)
        {
            Vector3 nextY = pos + new Vector3(0f, delta.Y, 0f);
            if (Ai103BoxBlockedAt(nextY))
            {
                _ai103SandSharkState.VelocityPx.Y = 0f;
                _ai103PrevCollideY = true;
            }
            else
            {
                pos.Y = nextY.Y;
            }
        }
        if (Mathf.Abs(delta.Z) > 1e-8f)
        {
            Vector3 nextZ = pos + new Vector3(0f, 0f, delta.Z);
            if (Ai103BoxBlockedAt(nextZ))
                _ai103SandSharkState.VelocityPx.Z = 0f;
            else
                pos.Z = nextZ.Z;
        }
        GlobalPosition = pos;
    }

    private void TickAi103SandShark(float dt)
    {
        if (!_ai103SandSharkActive || IsDead || dt <= 0f) return;
        _ai103TickAccumulator += dt * 60f;
        int steps = (int)_ai103TickAccumulator;
        if (steps <= 0) return;
        _ai103TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi103SandSharkRuntimeTick();
        }
    }

    private void StepAi103SandSharkRuntimeTick()
    {
        Player? target = Player;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 self = GlobalPosition;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        Vector3 selfPx = self / Ai103Pixel;
        Vector3 playerPx = playerCenter / Ai103Pixel;
        Vector3 toPlayerPx = playerPx - selfPx;
        bool inSandOrWet = Ai103IsSandOrWetAtWorld(self);
        bool sandAbove = inSandOrWet && Ai103SandAboveProbe();
        bool playerReady = targetAvailable && target != null &&
            target.Velocity.Y < Ai103PlayerRisingThresholdPx * Ai103Pixel * 60f &&
            toPlayerPx.Length() > Ai103CatchDistancePx;
        float leapDistance = WorldPlan.RemixTerrainActive
            ? Ai103SandRunProbeLengthRemixPx
            : Ai103SandRunProbeLengthPx;
        var ctx = new Ai103SandSharkContext
        {
            SelfCenterPx = selfPx,
            PlayerCenterPx = playerPx,
            TargetAvailable = targetAvailable,
            InSandOrWet = inSandOrWet,
            SandAboveProbe = sandAbove,
            ChasesPlayer = playerReady,
            CollideX = _ai103PrevCollideX,
            CollideY = _ai103PrevCollideY,
            LeapDistancePx = leapDistance,
            ProbeAheadSandOrWet = probePx =>
            {
                Vector3 probeWorld = probePx * Ai103Pixel;
                if (Ai103IsSandAtWorld(probeWorld)) return true;
                var fluids = Player?.MainScene?.FluidSystem;
                return fluids != null && fluids.GetFluidAt(probeWorld) != FluidType.None;
            },
        };
        _ai103SandSharkState = StepAi103SandSharkState(_ai103SandSharkState, ctx);
        if (_ai103SandSharkState.PlaySandSound)
        {
            Ai103SandSoundsPlayed++;
            SoundManager.Instance?.PlayLegacy(Ai103SandSoundType, Ai103SandSoundStyle,
                GlobalPosition);
        }
        if (_ai103SandSharkState.PlayLeapSound)
        {
            Ai103LeapSoundsPlayed++;
            SoundManager.Instance?.PlayLegacy(Ai103LeapSoundType, Ai103LeapSoundStyle,
                GlobalPosition);
        }
        if (_ai103SandSharkState.LeapTriggered)
            Ai103LeapsTriggered++;
        _model3d?.SetRollRadians(-_ai103SandSharkState.Rotation);
        MoveAi103SandSharkTick();
    }

    public void ResetAi103SandSharkStateForTest()
    {
        _ai103SandSharkState = default;
        _ai103TickAccumulator = 0f;
        _ai103PrevCollideX = false;
        _ai103PrevCollideY = false;
        Ai103LeapSoundsPlayed = 0;
        Ai103SandSoundsPlayed = 0;
        Ai103LeapsTriggered = 0;
        _model3d?.SetRollRadians(0f);
    }

    public void SetAi103SandSharkStateForTest(float ai0, float ai1, float ai2,
        float localAi0, Vector3 velocityPx, int direction = 1, int directionY = 1)
    {
        _ai103SandSharkState = new Ai103SandSharkState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            LocalAi0 = localAi0,
            VelocityPx = velocityPx,
            Direction = direction,
            DirectionY = directionY,
        };
    }

    public void AdvanceAi103SandSharkForTest(int ticks)
    {
        if (!_ai103SandSharkActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi103SandSharkRuntimeTick();
        }
    }
}
