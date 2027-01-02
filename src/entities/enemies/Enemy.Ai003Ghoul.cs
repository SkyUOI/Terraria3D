using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla Desert Ghoul family (NPC 524-527, AI_003_Fighters). Ground chase:
/// max 2 px/tick with 0.07 accel, *0.8 slowdown when over speed on floor;
/// ai[3] stuck counter threshold 60 / cap 600 resets on justHit or player
/// overlap; stuck idle flips direction after 2 floor ticks; obstacle hops
/// 5/6/7/8 px/tick; while on floor within 100 px horizontal / 50 px vertical
/// and moving >=1 px/tick toward the player, lunges: velocity.X *= 2 (cap 3)
/// and hops +4 px/tick.
/// </summary>
public partial class Enemy
{
    public const float Ai003GhoulPixel = 0.03125f;
    public const float Ai003GhoulMaxSpeedPx = 2f;
    public const float Ai003GhoulAccelPx = 0.07f;
    public const float Ai003GhoulSlowDrag = 0.8f;
    public const float Ai003GhoulStuckLimit = 60f;
    public const float Ai003GhoulStuckMax = 600f;
    public const float Ai003GhoulLungeDistancePx = 100f;
    public const float Ai003GhoulLungeVerticalPx = 50f;
    public const float Ai003GhoulLungeMinSpeedPx = 1f;
    public const float Ai003GhoulLungeSpeedCapPx = 3f;
    public const float Ai003GhoulLungeJumpPx = 4f;
    public const float Ai003GhoulWidthPx = 24f;
    public const float Ai003GhoulHeightPx = 44f;
    public const float Ai003GhoulDoorPushTicks = 60f;
    public const float Ai003GhoulDoorProgressPerPush = 5f;
    public const float Ai003GhoulDoorOpenProgress = 10f;
    public const int Ai003GhoulAmbientSoundInterval = 700;
    public const float Ai003GhoulLightTopOffsetPx = 15f;
    public const float Ai003GhoulCorruptionLightR = 0.35f;
    public const float Ai003GhoulCorruptionLightG = 0.5f;
    public const float Ai003GhoulCorruptionLightB = 0.1f;
    public const float Ai003GhoulCrimsonLightR = 0.4f;
    public const float Ai003GhoulCrimsonLightG = 0.4f;
    public const float Ai003GhoulCrimsonLightB = 0.2f;
    public const float Ai003GhoulHallowLightR = 0.24f;
    public const float Ai003GhoulHallowLightG = 0.12f;
    public const float Ai003GhoulHallowLightB = 0.4f;

    public struct Ai003GhoulState
    {
        public float Ai0;
        public float Ai1; // vanilla ai[1] door open progress (goal 10)
        public float Ai2; // vanilla ai[2] 60-tick door push timer
        public float Ai3;
        public float Direction;
        public float SpriteDirection;
        public Vector3 Heading;
        public Vector3 VelocityPx;
        public bool DoorInteractRequested;
    }

    private bool _ai003GhoulActive;
    private Ai003GhoulState _ai003GhoulState;
    private float _ai003GhoulTickAccumulator;
    private bool _ai003GhoulHasLastPos;
    private Vector3 _ai003GhoulLastPos;
    private bool _ai003GhoulJustHit;
    private OmniLight3D? _ai003GhoulLight;

    public bool IsAi003Ghoul => _ai003GhoulActive;
    public Ai003GhoulState Ai003GhoulSnapshot => _ai003GhoulState;
    public Vector3 Ai003GhoulVelocityPx => _ai003GhoulState.VelocityPx;
    public Vector3 Ai003GhoulHeading => _ai003GhoulState.Heading;
    public float Ai003GhoulAi0 => _ai003GhoulState.Ai0;
    public float Ai003GhoulAi1 => _ai003GhoulState.Ai1;
    public float Ai003GhoulAi2 => _ai003GhoulState.Ai2;
    public float Ai003GhoulAi3 => _ai003GhoulState.Ai3;
    public float Ai003GhoulDirection => _ai003GhoulState.Direction;
    public int Ai003GhoulDoorInteractions { get; private set; }
    public int Ai003GhoulAmbientSoundCount { get; private set; }
    public int Ai003GhoulAmbientRollOverrideForTest { get; set; } = -1;
    public bool Ai003GhoulDoorInteractRequested =>
        _ai003GhoulState.DoorInteractRequested;

    private void ConfigureAi003Ghoul()
    {
        _ai003GhoulActive = TypeId is "DesertGhoul" or "DesertGhoulCorruption" or
            "DesertGhoulCrimson" or "DesertGhoulHallow";
        if (!_ai003GhoulActive) return;
        _ai003GhoulState = new Ai003GhoulState
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1f,
            SpriteDirection = 1f,
        };
        _ai003GhoulTickAccumulator = 0f;
        _ai003GhoulHasLastPos = false;
        _ai003GhoulLastPos = GlobalPosition;
        _ai003GhoulJustHit = false;
        Ai003GhoulDoorInteractions = 0;
        Ai003GhoulAmbientSoundCount = 0;
        ConfigureAi003GhoulLight();
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz Desert Ghoul AI_003 tick (pure; terrain/physics flags from runtime).</summary>
    public static Ai003GhoulState StepAi003GhoulState(Ai003GhoulState state,
        Vector3 toPlayerPx, bool targetValid, bool onFloor, bool moved, bool justHit,
        bool playerOverlap, float obstacleJumpPx,
        bool doorAhead = false, bool doorLocked = false)
    {
        state.DoorInteractRequested = false;
        if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(1f, 0f, 0f);
        if (state.Direction == 0f)
            state.Direction = 1f;

        Vector3 flat = new(toPlayerPx.X, 0f, toPlayerPx.Z);
        float flatLength = flat.Length();
        Vector3 targetHeading = targetValid && flatLength > 0.0001f
            ? flat / flatLength
            : state.Heading;
        Vector3 oldHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        bool reversing = onFloor && oldHorizontal.Dot(state.Heading) < 0f;
        bool stuckIncrement = !moved || state.Ai3 >= Ai003GhoulStuckLimit || reversing;
        if (stuckIncrement)
            state.Ai3 += 1f;
        else if (oldHorizontal.Length() > 0.9f && state.Ai3 > 0f)
            state.Ai3 -= 1f;
        if (state.Ai3 > Ai003GhoulStuckMax)
            state.Ai3 = 0f;
        if (justHit || playerOverlap)
            state.Ai3 = 0f;

        if (state.Ai3 < Ai003GhoulStuckLimit)
        {
            if (targetValid && flatLength > 0.0001f)
            {
                state.Heading = targetHeading;
                state.Direction = targetHeading.X >= 0f ? 1f : -1f;
            }
        }
        else
        {
            Vector3 idleHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            if (idleHorizontal.LengthSquared() < 0.0001f)
            {
                if (onFloor)
                {
                    state.Ai0 += 1f;
                    if (state.Ai0 >= 2f)
                    {
                        state.Heading = -state.Heading;
                        state.Direction = -state.Direction;
                        state.Ai0 = 0f;
                    }
                }
            }
            else
            {
                state.Ai0 = 0f;
            }
            if (state.Direction == 0f)
                state.Direction = 1f;
        }

        if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(1f, 0f, 0f);
        else
            state.Heading = state.Heading.Normalized();

        Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        float speedAlong = horiz.Dot(state.Heading);
        if (speedAlong > Ai003GhoulMaxSpeedPx || speedAlong < -Ai003GhoulMaxSpeedPx)
        {
            if (onFloor)
            {
                horiz *= Ai003GhoulSlowDrag;
                state.VelocityPx.Y *= Ai003GhoulSlowDrag;
            }
        }
        else if (speedAlong < Ai003GhoulMaxSpeedPx)
        {
            horiz += state.Heading * Ai003GhoulAccelPx;
            float newSpeed = horiz.Dot(state.Heading);
            if (newSpeed > Ai003GhoulMaxSpeedPx)
                horiz -= state.Heading * (newSpeed - Ai003GhoulMaxSpeedPx);
        }

        state.VelocityPx.X = horiz.X;
        state.VelocityPx.Z = horiz.Z;

        // Vanilla AI_003 flag8 door push/open (NPC.cs 50579-50652). Desert Ghoul
        // 524-527 are flag8 types: 60 grounded push ticks add 5 progress;
        // >=10 opens the door and sets velocity away at -0.5 px/tick.
        if (onFloor && state.VelocityPx.Y == 0f)
        {
            if (doorAhead)
            {
                state.Ai2 += 1f;
                state.Ai3 = 0f;
                if (state.Ai2 >= Ai003GhoulDoorPushTicks)
                {
                    state.Ai2 = 0f;
                    state.Ai1 += Ai003GhoulDoorProgressPerPush;
                    horiz = state.Heading * -0.5f;
                    state.VelocityPx.X = horiz.X;
                    state.VelocityPx.Z = horiz.Z;
                    if (state.Ai1 >= Ai003GhoulDoorOpenProgress)
                    {
                        state.Ai1 = Ai003GhoulDoorOpenProgress;
                        state.DoorInteractRequested = true;
                        if (doorLocked)
                            state.Ai3 = Ai003GhoulStuckLimit;
                    }
                }
            }
            else
            {
                state.Ai1 = 0f;
                state.Ai2 = 0f;
            }
        }
        else
        {
            state.Ai1 = 0f;
            state.Ai2 = 0f;
        }

        bool obstacleHopped = false;
        if (obstacleJumpPx > 0f && onFloor && horiz.Dot(state.Heading) > 0.05f)
        {
            state.VelocityPx.Y = obstacleJumpPx;
            obstacleHopped = true;
        }

        if (!obstacleHopped && onFloor && targetValid &&
            flatLength < Ai003GhoulLungeDistancePx &&
            Mathf.Abs(toPlayerPx.Y) < Ai003GhoulLungeVerticalPx &&
            horiz.Dot(targetHeading) >= Ai003GhoulLungeMinSpeedPx)
        {
            horiz *= 2f;
            float horizLength = horiz.Length();
            if (horizLength > Ai003GhoulLungeSpeedCapPx)
                horiz = horiz / horizLength * Ai003GhoulLungeSpeedCapPx;
            state.VelocityPx.X = horiz.X;
            state.VelocityPx.Z = horiz.Z;
            state.VelocityPx.Y = Ai003GhoulLungeJumpPx;
        }

        state.SpriteDirection = state.Direction;
        return state;
    }

    private float ProbeAi003GhoulObstacleJump()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return 0f;
        Vector3 heading = _ai003GhoulState.Heading;
        if (heading.LengthSquared() < 0.0001f) return 0f;
        float speedPx = Mathf.Abs(new Vector3(
            _ai003GhoulState.VelocityPx.X, 0f, _ai003GhoulState.VelocityPx.Z).Dot(heading));
        if (speedPx < 0.05f) return 0f;
        float aheadPx = Ai003GhoulWidthPx * 0.5f + 2f + speedPx * 5f;
        Vector3 feet = GlobalPosition - Vector3.Up * (Ai003GhoulHeightPx * 0.5f * Ai003GhoulPixel);
        Vector3 probe = feet + heading * (aheadPx * Ai003GhoulPixel);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0f;
        bool Solid(float up)
        {
            Vector3I cell = FluidSystem.WorldToCell(probe + Vector3.Up * up);
            return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        }
        if (Solid(1.0f))
            return Solid(1.5f) ? 8f : 7f;
        if (Solid(0.5f))
            return 6f;
        if (Solid(0.05f))
            return 5f;
        return 0f;
    }

    private void TickAi003Ghoul(float dt)
    {
        if (!_ai003GhoulActive || IsDead || dt <= 0f) return;
        _ai003GhoulTickAccumulator += dt * 60f;
        int steps = (int)_ai003GhoulTickAccumulator;
        if (steps <= 0) return;
        _ai003GhoulTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool justHit = _ai003GhoulJustHit;
        _ai003GhoulJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi003GhoulRuntimeTick(justHit && i == 0);
        }
        Velocity = _ai003GhoulState.VelocityPx * (Ai003GhoulPixel * 60f);
    }

    private void StepAi003GhoulRuntimeTick(bool justHit)
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toPlayerPx = Vector3.Zero;
        bool playerOverlap = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            toPlayerPx = (targetCenter - GlobalPosition) / Ai003GhoulPixel;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            playerOverlap = horizontal < 0.75f && Mathf.Abs(delta.Y) < 1.5f;
        }
        bool onFloor = IsOnFloor();
        bool moved = _ai003GhoulHasLastPos &&
            new Vector2(GlobalPosition.X - _ai003GhoulLastPos.X,
                GlobalPosition.Z - _ai003GhoulLastPos.Z).LengthSquared() > 0.000004f;
        float obstacleJump = onFloor ? ProbeAi003GhoulObstacleJump() : 0f;
        PlacedHouseItem? door = FindAi003GhoulDoorAhead(targetValid,
            toPlayerPx);
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        _ai003GhoulState = StepAi003GhoulState(_ai003GhoulState, toPlayerPx, targetValid,
            onFloor, moved, justHit, playerOverlap, obstacleJump,
            doorAhead, doorLocked);
        ResolveAi003GhoulDoorInteraction(door);
        MaybePlayAi003GhoulAmbientSound();
    }

    private float Ai003GhoulColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return Ai003GhoulHeightPx * 0.5f * Ai003GhoulPixel;
    }

    private void ConfigureAi003GhoulLight()
    {
        Color? color = TypeId switch
        {
            "DesertGhoulCorruption" => new Color(
                Ai003GhoulCorruptionLightR, Ai003GhoulCorruptionLightG,
                Ai003GhoulCorruptionLightB),
            "DesertGhoulCrimson" => new Color(
                Ai003GhoulCrimsonLightR, Ai003GhoulCrimsonLightG,
                Ai003GhoulCrimsonLightB),
            "DesertGhoulHallow" => new Color(
                Ai003GhoulHallowLightR, Ai003GhoulHallowLightG,
                Ai003GhoulHallowLightB),
            _ => null,
        };
        if (color == null) return;
        // Vanilla NPC.cs 49301-49312: Lighting.AddLight(base.Top + (0,15), rgb).
        // base.Top + 15 screen-down maps to center + (halfHeight - 15px).
        float offsetY = Mathf.Max(0f,
            Ai003GhoulColliderHalfHeight() -
            Ai003GhoulLightTopOffsetPx * Ai003GhoulPixel);
        _ai003GhoulLight = new OmniLight3D
        {
            Name = "GhoulLight",
            LightColor = color.Value,
            LightEnergy = 0.8f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
            Position = new Vector3(0f, offsetY, 0f),
        };
        AddChild(_ai003GhoulLight);
    }

    private PlacedHouseItem? FindAi003GhoulDoorAhead(bool targetValid,
        Vector3 toPlayerPx)
    {
        Vector3 probeHeading = _ai003GhoulState.Heading;
        bool targetBranch = _ai003GhoulState.Ai3 <
            Ai003GhoulStuckLimit;
        if (!targetBranch || !targetValid) return FindAi003DoorAhead(probeHeading);
        Vector3 flat = new(toPlayerPx.X, 0f, toPlayerPx.Z);
        if (flat.LengthSquared() > 0.0001f)
            probeHeading = flat.Normalized();
        return FindAi003DoorAhead(probeHeading);
    }

    private void ResolveAi003GhoulDoorInteraction(PlacedHouseItem? door)
    {
        if (!_ai003GhoulState.DoorInteractRequested) return;
        var main = Player?.MainScene;
        if (door != null && !door.IsDoorLocked && main != null &&
            door.UseDoorFrom(main, GlobalPosition))
            Ai003GhoulDoorInteractions++;
        else
            _ai003GhoulState.Ai3 = Ai003GhoulStuckLimit;
    }

    private void MaybePlayAi003GhoulAmbientSound()
    {
        if (!_ai003GhoulActive) return;
        int roll = Ai003GhoulAmbientRollOverrideForTest >= 0
            ? Ai003GhoulAmbientRollOverrideForTest
            : GD.RandRange(0, Ai003GhoulAmbientSoundInterval - 1);
        if (roll != 0) return;
        // Vanilla NPC.cs 75731-75732: random ambient type 29 style 55/56.
        int style = GD.RandRange(55, 56);
        SoundManager.Instance?.PlayLegacy(29, style, GlobalPosition);
        Ai003GhoulAmbientSoundCount++;
    }

    public void ResetAi003GhoulStateForTest(Vector3 heading, Vector3 velocityPx)
    {
        _ai003GhoulState = new Ai003GhoulState
        {
            Heading = heading.LengthSquared() > 0.0001f
                ? heading.Normalized()
                : new Vector3(1f, 0f, 0f),
            Direction = heading.X < 0f ? -1f : 1f,
            SpriteDirection = heading.X < 0f ? -1f : 1f,
            VelocityPx = velocityPx,
        };
        _ai003GhoulTickAccumulator = 0f;
        _ai003GhoulHasLastPos = false;
        _ai003GhoulJustHit = false;
    }

    public void SetAi003GhoulVelocityForTest(Vector3 velocityPx)
    {
        _ai003GhoulState.VelocityPx = velocityPx;
    }

    public void AdvanceAi003GhoulForTest(int ticks, bool onFloor = true, bool moved = true)
    {
        if (!_ai003GhoulActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            Player? target = Player;
            bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
            Vector3 toPlayerPx = Vector3.Zero;
            bool playerOverlap = false;
            if (targetValid && target != null)
            {
                Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
                toPlayerPx = (targetCenter - GlobalPosition) / Ai003GhoulPixel;
                Vector3 delta = target.GlobalPosition - GlobalPosition;
                float horizontal = new Vector2(delta.X, delta.Z).Length();
                playerOverlap = horizontal < 0.75f && Mathf.Abs(delta.Y) < 1.5f;
            }
            float obstacleJump = onFloor ? ProbeAi003GhoulObstacleJump() : 0f;
            PlacedHouseItem? door = FindAi003GhoulDoorAhead(targetValid,
                toPlayerPx);
            _ai003GhoulState = StepAi003GhoulState(_ai003GhoulState, toPlayerPx, targetValid,
                onFloor, moved, false, playerOverlap, obstacleJump,
                door != null, door?.IsDoorLocked == true);
            ResolveAi003GhoulDoorInteraction(door);
            MaybePlayAi003GhoulAmbientSound();
        }
        Velocity = _ai003GhoulState.VelocityPx * (Ai003GhoulPixel * 60f);
    }
}
