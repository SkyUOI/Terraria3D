using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_026_Unicorns (NPC.cs 52560-53018) for NPC 86 Unicorn, 155 Wolf and
/// 546 Tumbleweed. Ground chasing with 6 px/tick max speed and 0.07 px/tick^2
/// acceleration, stalled-counter direction flips at 30 ticks, 100 px high-speed
/// hops (Wolf/Tumbleweed), obstacle hops by height, and Tumbleweed sandstorm
/// wind speed / rotation / non-desert despawn flag.
/// </summary>
public partial class Enemy
{
    public enum Ai026Kind
    {
        None,
        Unicorn,
        Wolf,
        Tumbleweed,
        Hellhound,
        HeadlessHorseman,
    }

    public const float Ai026Pixel = 0.03125f;
    public const float Ai026MaxSpeedPx = 6f;
    public const float Ai026AccelPx = 0.07f;
    public const float Ai026StuckLimit = 30f;
    public const float Ai026CloseJumpDistancePx = 100f;
    public const float Ai026CloseJumpSpeedPx = 3f;
    public const float Ai026CloseJumpVelocityPx = 4f;
    public const float Ai026UnicornWidthPx = 46f;
    public const float Ai026UnicornHeightPx = 42f;
    public const float Ai026WolfWidthPx = 46f;
    public const float Ai026WolfHeightPx = 30f;
    public const float Ai026TumbleweedWidthPx = 30f;
    public const float Ai026TumbleweedHeightPx = 30f;
    public const float Ai026HellhoundWidthPx = 46f;
    public const float Ai026HellhoundHeightPx = 30f;
    public const float Ai026HorsemanWidthPx = 74f;
    public const float Ai026HorsemanHeightPx = 70f;
    public const float Ai026HorsemanPumpkinIntervalTicks = 480f;
    public const float Ai026HorsemanPumpkinCirclePx = 40f;
    public const float Ai026HorsemanPumpkinVerticalJitterPx = 3f;
    public const float Ai026HorsemanPumpkinClassicDamage = 40f;
    public const float Ai026HorsemanPumpkinExpertBaseDamage = 30f;

    public struct Ai026State
    {
        public float Ai0;
        public float Ai3;
        public float Direction;
        public float SpriteDirection;
        public float Rotation;
        public Vector3 Heading;
        public Vector3 VelocityPx;
        public bool JumpSound;
        public bool DespawnEncouraged;
        public float LocalAi0; // vanilla localAI[0], Horseman 480-tick pumpkin timer
        public bool FireHorsemanPumpkin;
        public float PumpkinOffsetXPx;
        public float PumpkinOffsetYPx;
        public float PumpkinVelocityScreenXPx;
        public float PumpkinVelocityScreenYPx;
        public bool CloseJump;
    }

    private Ai026Kind _ai026Kind;
    private Ai026State _ai026State;
    private float _ai026TickAccumulator;
    private bool _ai026HasLastPos;
    private Vector3 _ai026LastPos;
    private bool _ai026JustHit;

    public bool IsAi026 => _ai026Kind != Ai026Kind.None;
    public Ai026Kind Ai026Variant => _ai026Kind;
    public Vector3 Ai026VelocityPx => _ai026State.VelocityPx;
    public Vector3 Ai026Heading => _ai026State.Heading;
    public float Ai026Ai0 => _ai026State.Ai0;
    public float Ai026Ai3 => _ai026State.Ai3;
    public float Ai026Direction => _ai026State.Direction;
    public float Ai026RotationRadians => _ai026State.Rotation;
    public bool Ai026DespawnEncouraged => _ai026State.DespawnEncouraged;
    public int Ai026JumpSoundCount { get; private set; }

    private void ConfigureAi026()
    {
        _ai026Kind = TypeId switch
        {
            "Unicorn" => Ai026Kind.Unicorn,
            "Wolf" => Ai026Kind.Wolf,
            "Tumbleweed" => Ai026Kind.Tumbleweed,
            "Hellhound" => Ai026Kind.Hellhound,
            "HeadlessHorseman" => Ai026Kind.HeadlessHorseman,
            _ => Ai026Kind.None,
        };
        if (_ai026Kind == Ai026Kind.None) return;
        _ai026State = new Ai026State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1f,
            SpriteDirection = 1f,
        };
        _ai026TickAccumulator = 0f;
        _ai026HasLastPos = false;
        _ai026LastPos = GlobalPosition;
        _ai026JustHit = false;
        Ai026JumpSoundCount = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_026 tick (pure; terrain/physics flags supplied by runtime).</summary>
    public static Ai026State StepAi026State(Ai026State state, Ai026Kind kind,
        Vector3 toPlayerPx, bool targetValid, bool onFloor, bool wet, bool moved,
        bool justHit, float obstacleJumpPx, float windSpeedTarget, bool desertZone,
        Vector3 separationPx = default, bool pumpkinMoonActive = true,
        System.Func<float>? nextFloat = null)
    {
        state.JumpSound = false;
        state.DespawnEncouraged = false;
        state.FireHorsemanPumpkin = false;
        state.CloseJump = false;
        if (kind == Ai026Kind.None) return state;
        if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(1f, 0f, 0f);
        if (state.Direction == 0f)
            state.Direction = 1f;

        // Vanilla AI_026: Headless Horseman localAI[0]++ >= 480 spawns a
        // homing Projectile 1001 Horseman's Pumpkin around its center.
        if (kind == Ai026Kind.HeadlessHorseman)
        {
            float previous = state.LocalAi0;
            state.LocalAi0 += 1f;
            if (previous >= Ai026HorsemanPumpkinIntervalTicks)
            {
                state.LocalAi0 = 0f;
                if (targetValid)
                {
                    state.FireHorsemanPumpkin = true;
                    float rx = 0f, ry = 0f;
                    var rng = nextFloat ?? (() => 0f);
                    for (int attempt = 0; attempt < 64; attempt++)
                    {
                        rx = rng() * 2f - 1f;
                        ry = rng() * 2f - 1f;
                        if (rx * rx + ry * ry <= 1f) break;
                    }
                    state.PumpkinOffsetXPx = rx * Ai026HorsemanPumpkinCirclePx;
                    state.PumpkinOffsetYPx = ry * Ai026HorsemanPumpkinCirclePx;
                    state.PumpkinVelocityScreenXPx = state.VelocityPx.X;
                    state.PumpkinVelocityScreenYPx = (rng() * 2f - 1f) *
                        Ai026HorsemanPumpkinVerticalJitterPx;
                }
            }
        }

        float dist = toPlayerPx.Length();
        Vector3 flat = new(toPlayerPx.X, 0f, toPlayerPx.Z);
        float flatLength = flat.Length();
        Vector3 targetHeading = targetValid && flatLength > 0.0001f
            ? flat / flatLength
            : state.Heading;

        Vector3 oldHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        bool reversing = onFloor && oldHorizontal.Dot(state.Heading) < 0f;
        bool stuckIncrement = !moved || state.Ai3 >= Ai026StuckLimit || reversing;
        if (stuckIncrement)
            state.Ai3 += 1f;
        else if (state.Ai3 > 0f)
            state.Ai3 -= 1f;
        float stuckCap = kind == Ai026Kind.Tumbleweed
            ? Ai026StuckLimit * 4f
            : Ai026StuckLimit * 10f;
        if (state.Ai3 > stuckCap)
            state.Ai3 = 0f;
        if (justHit)
            state.Ai3 = 0f;

        if (kind == Ai026Kind.Tumbleweed && separationPx.LengthSquared() > 0.000001f)
        {
            state.VelocityPx += separationPx;
            if (onFloor)
                state.VelocityPx.Y = 0f;
        }

        if (dist < 200f && !stuckIncrement)
            state.Ai3 = 0f;

        if (kind == Ai026Kind.Tumbleweed && !desertZone)
        {
            state.Ai3 = Ai026StuckLimit;
            state.DespawnEncouraged = true;
        }

        if (state.Ai3 < Ai026StuckLimit)
        {
            bool moonEventDespawn = kind is Ai026Kind.Hellhound or Ai026Kind.HeadlessHorseman &&
                !pumpkinMoonActive;
            if (moonEventDespawn)
            {
                // Vanilla: inside ai[3] < 30, 329/315 call EncourageDespawn(10)
                // instead of TargetClosest while not in Pumpkin Moon.
                state.DespawnEncouraged = true;
            }
            else if (targetValid && flatLength > 0.0001f)
            {
                state.Heading = targetHeading;
                state.Direction = targetHeading.X >= 0f ? 1f : -1f;
            }
        }
        else
        {
            Vector3 horizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            if (horizontal.LengthSquared() < 0.0001f)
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
        }

        if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(1f, 0f, 0f);
        else
            state.Heading = state.Heading.Normalized();

        Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
        float preSpeedAlong = horiz.Dot(targetHeading);
        if (kind is Ai026Kind.Wolf or Ai026Kind.Tumbleweed or Ai026Kind.Hellhound &&
            onFloor && state.VelocityPx.Y == 0f && dist < Ai026CloseJumpDistancePx &&
            preSpeedAlong > Ai026CloseJumpSpeedPx)
        {
            // Vanilla type 155/329 close leap: velocity.Y -= 4 screen => +4 Godot Y.
            state.CloseJump = true;
            state.VelocityPx.Y += Ai026CloseJumpVelocityPx;
            if (kind == Ai026Kind.Tumbleweed)
                state.JumpSound = true;
        }

        bool allowAccel = onFloor || wet || horiz.Dot(state.Heading) >= 0f;
        if (allowAccel)
        {
            float maxSpeed = Ai026MaxSpeedPx;
            float accel = Ai026AccelPx;
            if (kind == Ai026Kind.Tumbleweed)
            {
                maxSpeed = 4f;
                accel = 0.05f;
                if (windSpeedTarget != 0f)
                {
                    float windTerm = Mathf.Lerp(0.6f, 1f, Mathf.Abs(windSpeedTarget)) *
                        Mathf.Sign(windSpeedTarget);
                    maxSpeed = 4f + windTerm * state.Direction * 3f;
                }
            }

            // Vanilla type-specific pre-acceleration branches run inside the same
            // velocity.Y==0 || wet || facing-forward guard, before the generic
            // num11/num12 acceleration block (which also runs afterward).
            float speedAlong = horiz.Dot(state.Heading);
            if (kind == Ai026Kind.Wolf)
            {
                if (speedAlong < 0f)
                    horiz *= 0.95f;
            }
            else if (kind == Ai026Kind.Tumbleweed)
            {
                if (speedAlong < 0f)
                    horiz *= 0.92f;
            }
            else if (kind == Ai026Kind.Hellhound)
            {
                if (speedAlong < 0f)
                    horiz *= 0.9f;
                speedAlong = horiz.Dot(state.Heading);
                if (speedAlong < 3f)
                    horiz += state.Heading * 0.1f;
            }
            else if (kind == Ai026Kind.HeadlessHorseman)
            {
                if (speedAlong < 0f)
                    horiz *= 0.95f;
                speedAlong = horiz.Dot(state.Heading);
                if (speedAlong > maxSpeed || speedAlong < -maxSpeed)
                {
                    if (onFloor)
                    {
                        horiz *= 0.8f;
                        state.VelocityPx.Y *= 0.8f;
                    }
                }
                else
                {
                    horiz += state.Heading * accel;
                    float updated = horiz.Dot(state.Heading);
                    if (updated > maxSpeed)
                        horiz -= state.Heading * (updated - maxSpeed);
                }
            }

            speedAlong = horiz.Dot(state.Heading);
            if (speedAlong > maxSpeed || speedAlong < -maxSpeed)
            {
                if (onFloor)
                {
                    horiz *= 0.8f;
                    state.VelocityPx.Y *= 0.8f;
                }
            }
            else
            {
                horiz += state.Heading * accel;
                float updated = horiz.Dot(state.Heading);
                if (updated > maxSpeed)
                    horiz -= state.Heading * (updated - maxSpeed);
            }
        }

        state.VelocityPx.X = horiz.X;
        state.VelocityPx.Z = horiz.Z;

        if (obstacleJumpPx > 0f && onFloor && horiz.Dot(state.Heading) > 0.05f)
            state.VelocityPx.Y = obstacleJumpPx;

        if (kind == Ai026Kind.Tumbleweed)
        {
            state.Rotation += state.VelocityPx.X * 0.05f;
            state.SpriteDirection = -state.Direction;
        }
        else
        {
            state.SpriteDirection = state.Direction;
        }
        return state;
    }

    private float Ai026WidthPx => _ai026Kind switch
    {
        Ai026Kind.Unicorn => Ai026UnicornWidthPx,
        Ai026Kind.Wolf => Ai026WolfWidthPx,
        Ai026Kind.Tumbleweed => Ai026TumbleweedWidthPx,
        Ai026Kind.Hellhound => Ai026HellhoundWidthPx,
        Ai026Kind.HeadlessHorseman => Ai026HorsemanWidthPx,
        _ => 0f,
    };

    private float Ai026HeightPx => _ai026Kind switch
    {
        Ai026Kind.Unicorn => Ai026UnicornHeightPx,
        Ai026Kind.Wolf => Ai026WolfHeightPx,
        Ai026Kind.Tumbleweed => Ai026TumbleweedHeightPx,
        Ai026Kind.Hellhound => Ai026HellhoundHeightPx,
        Ai026Kind.HeadlessHorseman => Ai026HorsemanHeightPx,
        _ => 0f,
    };

    private float ProbeAi026ObstacleJump()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return 0f;
        Vector3 heading = _ai026State.Heading;
        if (heading.LengthSquared() < 0.0001f) return 0f;
        float speedPx = Mathf.Abs(new Vector3(_ai026State.VelocityPx.X, 0f, _ai026State.VelocityPx.Z).Dot(heading));
        if (speedPx < 0.05f) return 0f;
        float aheadPx = Ai026WidthPx * 0.5f + 2f + speedPx * 5f;
        Vector3 feet = GlobalPosition - Vector3.Up * (Ai026HeightPx * 0.5f * Ai026Pixel);
        Vector3 probe = feet + heading * (aheadPx * Ai026Pixel);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0f;
        bool Solid(float up)
        {
            Vector3I cell = FluidSystem.WorldToCell(probe + Vector3.Up * up);
            return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        }
        if (Solid(1.0f))
            return Solid(1.5f) ? 8.5f : 7.5f;
        if (Solid(0.5f))
            return 7f;
        if (Solid(0.05f))
            return 6f;
        return 0f;
    }

    private Vector3 Ai026TumbleweedSeparation()
    {
        if (_ai026Kind != Ai026Kind.Tumbleweed) return Vector3.Zero;
        float widthWorld = Ai026TumbleweedWidthPx * Ai026Pixel;
        Vector3 pushTotal = Vector3.Zero;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node == this || node is not Enemy other || other.IsDead) continue;
            if (other.TypeId != TypeId) continue;
            Vector3 delta = other.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.X) + Mathf.Abs(delta.Z) >= widthWorld) continue;
            Vector3 push = Vector3.Zero;
            push.X = GlobalPosition.X < other.GlobalPosition.X ? -0.05f : 0.05f;
            push.Z = GlobalPosition.Z < other.GlobalPosition.Z ? -0.05f : 0.05f;
            pushTotal += push;
        }
        return pushTotal;
    }

    private void TickAi026(float dt)
    {
        if (_ai026Kind == Ai026Kind.None || IsDead || dt <= 0f) return;
        _ai026TickAccumulator += dt * 60f;
        int steps = (int)_ai026TickAccumulator;
        if (steps <= 0) return;
        _ai026TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        bool justHit = _ai026JustHit;
        _ai026JustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi026RuntimeTick(justHit && i == 0);
            if (IsQueuedForDeletion()) return;
        }
        Velocity = _ai026State.VelocityPx * (Ai026Pixel * 60f);
    }

    private void StepAi026RuntimeTick(bool justHit)
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toPlayerPx = Vector3.Zero;
        bool desert = false;
        bool sandstorm = false;
        float windSpeedTarget = 0f;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            toPlayerPx = (targetCenter - GlobalPosition) / Ai026Pixel;
            if (_ai026Kind == Ai026Kind.Tumbleweed)
            {
                desert = target.GetActiveBiomes().Contains("Desert");
                var main = target.MainScene;
                sandstorm = desert && main?.WorldEvents?.SandstormHappening == true;
                if (sandstorm)
                    windSpeedTarget = main?.WorldEvents?.WindSpeedTarget ?? 0f;
            }
        }
        var world = Player?.MainScene;
        bool wet = world?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
        bool onFloor = IsOnFloor();
        bool moved = _ai026HasLastPos &&
            new Vector2(GlobalPosition.X - _ai026LastPos.X, GlobalPosition.Z - _ai026LastPos.Z)
                .LengthSquared() > 0.000004f;
        float obstacleJump = onFloor ? ProbeAi026ObstacleJump() : 0f;
        Vector3 separation = Ai026TumbleweedSeparation();
        _ai026State = StepAi026State(_ai026State, _ai026Kind, toPlayerPx, targetValid,
            onFloor, wet, moved, justHit, obstacleJump, windSpeedTarget, desert, separation);
        if (_ai026Kind == Ai026Kind.Tumbleweed)
            _model3d?.SetRollRadians(-_ai026State.Rotation);
        if (_ai026State.JumpSound)
        {
            Ai026JumpSoundCount++;
            SoundManager.PlayNpcHit(11, GlobalPosition);
        }
        if (_ai026State.DespawnEncouraged) EncourageAiDespawn(10);
        StepAiDespawnClock(target);
    }

    public void ResetAi026StateForTest(Vector3 heading, Vector3 velocityPx)
    {
        _ai026State = new Ai026State
        {
            Heading = heading.LengthSquared() > 0.0001f ? heading.Normalized() : new Vector3(1f, 0f, 0f),
            Direction = heading.X < 0f ? -1f : 1f,
            SpriteDirection = heading.X < 0f ? -1f : 1f,
            VelocityPx = velocityPx,
        };
        _ai026TickAccumulator = 0f;
        _ai026HasLastPos = false;
        _ai026JustHit = false;
        Ai026JumpSoundCount = 0;
        if (_ai026Kind == Ai026Kind.Tumbleweed)
            _model3d?.SetRollRadians(0f);
    }

    public void SetAi026VelocityForTest(Vector3 velocityPx)
    {
        _ai026State.VelocityPx = velocityPx;
    }

    public void AdvanceAi026ForTest(int ticks, bool onFloor = true, bool moved = true)
    {
        if (_ai026Kind == Ai026Kind.None) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            Player? target = Player;
            bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
            Vector3 toPlayerPx = Vector3.Zero;
            bool desert = false;
            bool sandstorm = false;
            float windSpeedTarget = 0f;
            if (targetValid && target != null)
            {
                Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
                toPlayerPx = (targetCenter - GlobalPosition) / Ai026Pixel;
                if (_ai026Kind == Ai026Kind.Tumbleweed)
                {
                    desert = target.GetActiveBiomes().Contains("Desert");
                    var main = target.MainScene;
                    sandstorm = desert && main?.WorldEvents?.SandstormHappening == true;
                    if (sandstorm)
                        windSpeedTarget = main?.WorldEvents?.WindSpeedTarget ?? 0f;
                }
            }
            float obstacleJump = onFloor ? ProbeAi026ObstacleJump() : 0f;
            _ai026State = StepAi026State(_ai026State, _ai026Kind, toPlayerPx, targetValid,
                onFloor, false, moved, false, obstacleJump, windSpeedTarget, desert, Vector3.Zero);
            if (_ai026Kind == Ai026Kind.Tumbleweed)
                _model3d?.SetRollRadians(-_ai026State.Rotation);
            if (_ai026State.JumpSound)
            {
                Ai026JumpSoundCount++;
                SoundManager.PlayNpcHit(11, GlobalPosition);
            }
            if (_ai026State.DespawnEncouraged) EncourageAiDespawn(10);
            if (StepAiDespawnClock(target)) return;
        }
        Velocity = _ai026State.VelocityPx * (Ai026Pixel * 60f);
    }
}
