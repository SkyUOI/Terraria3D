using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_016 fish enemies (NPC.cs 19934-20337): NPC 55 Goldfish, 57
/// Corrupt Goldfish, 58 Piranha, 65 Shark, 102 Angler Fish, 157 Arapaima, 241
/// Blood Feeder, 465 Crimson Goldfish, 592 Gold Goldfish, 607 Pupfish, 615
/// Dolphin, 688 Pufferfish and 692 Orca. In water, chase-capable kinds chase
/// visible wet players with per-type acceleration/caps; Goldfish/GoldGoldfish/
/// Pupfish/Dolphin/Pufferfish never chase and swim with persistent heading,
/// wall bounce and oscillation. Out of water, Shark/Orca slide to a stop while
/// all other fish flop and fall under 0.3 px/tick^2 gravity (max 10 px/tick).
/// Pufferfish 688 runs the ai[2]/localAI[0] puff timer (180 on hit, 120 decay,
/// 0.98 velocity damping, waterline buoyancy); Dolphin 615 runs the ai[2]/ai[3]
/// jump/spout state machine (300..1199 tick idle timer, state 1 upward leap,
/// state 2 waterline spout with 300-tick float, 60-tick sound roll and exit
/// upward 4 px/tick). Rotation rules mirror NPC.cs including Orca's player-
/// facing rotation while ai[0]==0.
/// </summary>
public partial class Enemy
{
    public enum FishAi016Kind
    {
        None,
        Default,
        SharkAngler,
        Arapaima,
        NoChase,
        Angler,
        Dolphin,
        Pufferfish,
        Orca,
    }

    public const float FishAi016Pixel = 0.03125f;
    public const float FishAi016ArapaimaAccelHoriz = 0.25f;
    public const float FishAi016ArapaimaAccelVert = 0.2f;
    public const float FishAi016ArapaimaMaxHoriz = 8f;
    public const float FishAi016ArapaimaSetHoriz = 7f;
    public const float FishAi016ArapaimaMaxVert = 5f;
    public const float FishAi016ArapaimaSetVert = 4f;
    public const float FishAi016SharkAccel = 0.15f;
    public const float FishAi016SharkMaxHoriz = 5f;
    public const float FishAi016SharkMaxVert = 3f;
    public const float FishAi016DefaultAccel = 0.1f;
    public const float FishAi016DefaultMaxHoriz = 3f;
    public const float FishAi016DefaultMaxVert = 2f;
    public const float FishAi016DryGravity = 0.3f;
    public const float FishAi016DryMaxFall = 10f;
    public const float FishAi016DolphinHorizontalMax = 3f;
    public const int FishAi016DolphinJumpDelayMin = 300;
    public const int FishAi016DolphinJumpDelayMax = 1200;
    public const float FishAi016DolphinLiftAccel = 0.4f;
    public const float FishAi016DolphinMaxLift = 6f;
    public const float FishAi016DolphinRotationFactor = 0.3f;
    public const float FishAi016DolphinMaxRotation = MathF.PI * 2f / 5f;
    public const float FishAi016DolphinDryRotationStep = 0.2f;
    public const float FishAi016DolphinSpoutRotation = MathF.PI / 5f;
    public const float FishAi016DolphinSpoutDamp = 0.95f;
    public const float FishAi016DolphinSpoutFloatTicks = 300f;
    public const float FishAi016DolphinSpoutSoundTick = 60f;
    public const float FishAi016DolphinSpoutExitVelocityPx = 4f;
    public const float FishAi016DolphinSpoutMinClamp = -0.5f;
    public const float FishAi016DolphinSpoutMaxClamp = 2f;
    public const int FishAi016PufferHitPulseTicks = 180;
    public const int FishAi016PufferNormalPulseTicks = 120;
    public const float FishAi016PufferVelocityDamp = 0.98f;
    public const float FishAi016PufferLiftAccel = 0.3f;
    public const float FishAi016PufferLiftMax = 10f;
    public const float FishAi016PufferWaterlineLiftAccel = 0.4f;
    public const float FishAi016PufferWaterlineMaxLift = 2f;
    public const float FishAi016PufferWaterlineTopOffsetPx = 5f;
    public const float FishAi016PufferWaterlineSnapPx = 2f;
    public const float FishAi016OrcaMaxRotation = 0.3f;
    public const float FishAi016DefaultRotationFactor = 0.1f;
    public const float FishAi016MaxRotation = 0.2f;

    public struct FishAi016State
    {
        public float Ai0;
        public Vector3 VelocityPx; // Godot X, Y-up, Z
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float Rotation;
        public int Direction;
        public bool NetUpdate;
        public bool PlaySpoutSound;
    }

    private bool _fish016Active;
    private FishAi016Kind _fish016Kind;
    private FishAi016State _fish016State;
    private float _fish016TickAccumulator;
    private bool _fish016CollideHorizontal;
    private bool _fish016CollideVertical;
    private bool _fish016JustHit;

    public bool IsFishAi016 => _fish016Active;
    public FishAi016Kind Fish016Variant => _fish016Kind;
    public FishAi016State Fish016Snapshot => _fish016State;
    public float Fish016Ai0 => _fish016State.Ai0;
    public Vector3 Fish016VelocityPx => _fish016State.VelocityPx;
    public float Fish016Ai2 => _fish016State.Ai2;
    public float Fish016Ai3 => _fish016State.Ai3;
    public float Fish016LocalAi0 => _fish016State.LocalAi0;
    public float Fish016Rotation => _fish016State.Rotation;
    public int Fish016Direction => _fish016State.Direction;
    public int Fish016NetUpdates { get; private set; }
    public int Fish016SpoutSounds { get; private set; }

    private void ConfigureFishAi016()
    {
        _fish016Kind = TypeId switch
        {
            "Piranha" or "CorruptGoldfish" or "CrimsonGoldfish" or "BloodFeeder" =>
                FishAi016Kind.Default,
            "Shark" => FishAi016Kind.SharkAngler,
            "AnglerFish" => FishAi016Kind.Angler,
            "Arapaima" => FishAi016Kind.Arapaima,
            "Goldfish" or "GoldGoldfish" or "Pupfish" => FishAi016Kind.NoChase,
            "Dolphin" => FishAi016Kind.Dolphin,
            "Pufferfish" => FishAi016Kind.Pufferfish,
            "Orca" => FishAi016Kind.Orca,
            _ => FishAi016Kind.None,
        };
        _fish016Active = _fish016Kind != FishAi016Kind.None;
        if (!_fish016Active) return;
        _fish016State = new FishAi016State { Direction = 1 };
        _fish016TickAccumulator = 0f;
        _fish016CollideHorizontal = false;
        _fish016CollideVertical = false;
        _fish016JustHit = false;
        Fish016NetUpdates = 0;
        Fish016SpoutSounds = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_016 fish tick (pure).</summary>
    public static FishAi016State StepFishAi016State(FishAi016State state, FishAi016Kind kind,
        Vector3 toTargetPx, bool targetValid, bool wet, bool playerWet, bool canHit,
        bool collideHorizontal, bool collideVertical, Vector3 flopImpulsePx,
        bool justHit = false, bool hasWaterLine = false, float waterLineYpx = 0f,
        float centerYpx = 0f, float topYpx = 0f, bool canReachUp = false,
        Func<int, int, int>? nextInt = null)
    {
        if (kind == FishAi016Kind.None) return state;
        state.NetUpdate = false;
        state.PlaySpoutSound = false;
        if (state.Direction == 0)
            state.Direction = 1;

        bool excludedFromChase = kind is FishAi016Kind.NoChase or
            FishAi016Kind.Dolphin or FishAi016Kind.Pufferfish;
        bool slidingDry = kind is FishAi016Kind.SharkAngler or FishAi016Kind.Orca;
        bool highSpeedChase = kind is FishAi016Kind.SharkAngler or
            FishAi016Kind.Angler or FishAi016Kind.Orca;

        if (kind == FishAi016Kind.Pufferfish)
        {
            // NPC.cs 19940-19976: ai[2] puffed state, localAI[0] 180 on hit or
            // 120 after decay; velocity *0.98 then waterline/wet/dry buoyancy.
            if (justHit && state.Ai2 == 0f)
            {
                state.Ai2 = 1f;
                state.LocalAi0 = FishAi016PufferHitPulseTicks;
                state.NetUpdate = true;
            }
            else
            {
                state.LocalAi0 -= 1f;
                if (state.LocalAi0 <= 0f)
                {
                    state.LocalAi0 = FishAi016PufferNormalPulseTicks;
                    if (state.Ai2 == 1f)
                        state.Ai2 = 0f;
                    if (justHit)
                        state.Ai2 = 1f;
                    state.NetUpdate = true;
                }
            }
            if (state.Ai2 == 1f)
            {
                state.VelocityPx *= FishAi016PufferVelocityDamp;
                if (hasWaterLine)
                {
                    float topAbovePx = topYpx + FishAi016PufferWaterlineTopOffsetPx;
                    if (centerYpx < waterLineYpx)
                    {
                        state.VelocityPx.Y += FishAi016PufferWaterlineLiftAccel;
                        if (state.VelocityPx.Y > FishAi016PufferWaterlineMaxLift)
                            state.VelocityPx.Y = FishAi016PufferWaterlineMaxLift;
                        if (topAbovePx + state.VelocityPx.Y > waterLineYpx)
                            state.VelocityPx.Y = waterLineYpx - topAbovePx;
                    }
                    else
                    {
                        state.VelocityPx.Y = MathF.Max(state.VelocityPx.Y,
                            waterLineYpx - topAbovePx);
                        if (MathF.Abs(topAbovePx - waterLineYpx) <
                            FishAi016PufferWaterlineSnapPx)
                            state.VelocityPx.Y = 0f;
                    }
                }
                else if (wet)
                {
                    state.VelocityPx.Y += FishAi016PufferLiftAccel;
                    if (state.VelocityPx.Y > FishAi016PufferLiftMax)
                        state.VelocityPx.Y = FishAi016PufferLiftMax;
                }
                else
                {
                    state.VelocityPx.Y -= FishAi016PufferLiftAccel;
                    if (state.VelocityPx.Y < -FishAi016PufferLiftMax)
                        state.VelocityPx.Y = -FishAi016PufferLiftMax;
                }
                return state;
            }
        }

        if (kind == FishAi016Kind.Dolphin)
        {
            // NPC.cs 19977-20077: ai[2] 0 idle / 1 upward leap / 2 waterline
            // spout; ai[3] idle 300..1199 tick threshold, leap flag, or spout
            // float timer (300 ticks; sound roll at 60 ticks).
            if (state.Ai2 == 0f)
            {
                int threshold = RollFish016(nextInt,
                    FishAi016DolphinJumpDelayMin, FishAi016DolphinJumpDelayMax);
                state.Ai3 += 1f;
                if (state.Ai3 >= threshold)
                {
                    state.Ai2 = RollFish016(nextInt, 1, 3);
                    if (state.Ai2 == 1f && !canReachUp)
                        state.Ai2 = 2f;
                    if (state.Ai2 == 2f)
                        UpdateFish016TargetDirection(ref state, toTargetPx, targetValid);
                    state.Ai3 = 0f;
                    state.NetUpdate = true;
                }
            }
            if (state.Ai2 == 1f)
            {
                if (collideHorizontal || collideVertical)
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                    state.NetUpdate = true;
                }
                else if (wet)
                {
                    state.VelocityPx.Y += FishAi016DolphinLiftAccel;
                    if (state.VelocityPx.Y > FishAi016DolphinMaxLift)
                        state.VelocityPx.Y = FishAi016DolphinMaxLift;
                    float vanillaVy = -state.VelocityPx.Y;
                    state.Rotation = Math.Clamp(
                        vanillaVy * state.Direction * FishAi016DolphinRotationFactor,
                        -FishAi016DolphinMaxRotation, FishAi016DolphinMaxRotation);
                    if (state.Ai3 == 1f)
                    {
                        state.Ai2 = 0f;
                        state.Ai3 = 0f;
                        state.NetUpdate = true;
                    }
                }
                else
                {
                    state.Rotation += state.Direction * FishAi016DolphinDryRotationStep;
                    state.Ai3 = 1f;
                    state.VelocityPx.Y -= FishAi016DryGravity;
                    if (state.VelocityPx.Y < -FishAi016DryMaxFall)
                        state.VelocityPx.Y = -FishAi016DryMaxFall;
                }
                return state;
            }
            if (state.Ai2 == 2f)
            {
                if (collideHorizontal || collideVertical)
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                    state.NetUpdate = true;
                }
                else if (wet)
                {
                    state.VelocityPx.Y += FishAi016DolphinLiftAccel;
                    if (state.VelocityPx.Y > FishAi016DolphinMaxLift)
                        state.VelocityPx.Y = FishAi016DolphinMaxLift;
                    float vanillaVy = -state.VelocityPx.Y;
                    state.Rotation = Math.Clamp(
                        vanillaVy * state.Direction * FishAi016DolphinRotationFactor,
                        -FishAi016DolphinMaxRotation, FishAi016DolphinMaxRotation);
                    if (hasWaterLine)
                    {
                        // Vanilla velocity.Y = clamp(waterLine - position.Y,
                        // -2, 0.5) with Y-down -> Godot Y-up [-0.5, 2].
                        state.VelocityPx.Y = Math.Clamp(
                            waterLineYpx - topYpx,
                            FishAi016DolphinSpoutMinClamp,
                            FishAi016DolphinSpoutMaxClamp);
                        state.Rotation = -FishAi016DolphinSpoutRotation *
                            state.Direction;
                        state.VelocityPx.X *= FishAi016DolphinSpoutDamp;
                        state.VelocityPx.Z *= FishAi016DolphinSpoutDamp;
                        if (state.Ai3 == 0f)
                            state.NetUpdate = true;
                        state.Ai3 += 1f;
                        if (state.Ai3 >= FishAi016DolphinSpoutFloatTicks)
                        {
                            state.Ai2 = 0f;
                            state.Ai3 = 0f;
                            state.NetUpdate = true;
                            // Vanilla velocity.Y = 4 (Terraria Y-down, pushes
                            // down) maps to Godot Y-up -4.
                            state.VelocityPx.Y = -FishAi016DolphinSpoutExitVelocityPx;
                        }
                        if (state.Ai3 == FishAi016DolphinSpoutSoundTick &&
                            RollFish016(nextInt, 0, 2) == 0)
                            state.PlaySpoutSound = true;
                    }
                }
                else
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                    state.NetUpdate = true;
                    state.VelocityPx.Y -= FishAi016DryGravity;
                    if (state.VelocityPx.Y < -FishAi016DryMaxFall)
                        state.VelocityPx.Y = -FishAi016DryMaxFall;
                }
                return state;
            }
        }

        if (wet)
        {
            bool chase = false;
            if (!excludedFromChase)
            {
                UpdateFish016TargetDirection(ref state, toTargetPx, targetValid);
                chase = targetValid && playerWet && canHit;
            }

            if (!chase)
            {
                if (collideHorizontal)
                {
                    state.VelocityPx.X = -state.VelocityPx.X;
                    state.VelocityPx.Z = -state.VelocityPx.Z;
                    state.Direction *= -1;
                    state.NetUpdate = true;
                }
                if (collideVertical)
                {
                    state.NetUpdate = true;
                    if (state.VelocityPx.Y > 0f)
                    {
                        state.VelocityPx.Y = -MathF.Abs(state.VelocityPx.Y);
                        state.Ai0 = -1f;
                    }
                    else if (state.VelocityPx.Y < 0f)
                    {
                        state.VelocityPx.Y = MathF.Abs(state.VelocityPx.Y);
                        state.Ai0 = 1f;
                    }
                }
            }

            Vector3 dirH;
            if (excludedFromChase)
                dirH = new Vector3(state.Direction, 0f, 0f);
            else
            {
                Vector3 targetHorizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
                dirH = targetHorizontal.LengthSquared() > 0.0001f
                    ? targetHorizontal.Normalized()
                    : new Vector3(state.Direction, 0f, 0f);
                // Horizontal direction sign follows vanilla `direction` after
                // collision reversals while preserving 3D Z steering.
                dirH.X = MathF.Abs(dirH.X) * (state.Direction >= 0 ? 1f : -1f);
            }

            if (chase)
            {
                state.Ai0 = 0f;
                UpdateFish016TargetDirection(ref state, toTargetPx, targetValid);
                Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
                float dirV = toTargetPx.Y > 0f ? 1f : -1f;
                if (kind == FishAi016Kind.Arapaima)
                {
                    if (horiz.Dot(dirH) < 0f)
                        horiz *= 0.95f;
                    horiz += dirH * FishAi016ArapaimaAccelHoriz;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016ArapaimaMaxHoriz)
                        horiz = horiz / horizLength * FishAi016ArapaimaSetHoriz;
                    state.VelocityPx.Y += dirV * FishAi016ArapaimaAccelVert;
                    if (state.VelocityPx.Y > FishAi016ArapaimaMaxVert)
                        state.VelocityPx.Y = FishAi016ArapaimaSetVert;
                    if (state.VelocityPx.Y < -FishAi016ArapaimaMaxVert)
                        state.VelocityPx.Y = -FishAi016ArapaimaSetVert;
                }
                else if (highSpeedChase)
                {
                    horiz += dirH * FishAi016SharkAccel;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016SharkMaxHoriz)
                        horiz = horiz / horizLength * FishAi016SharkMaxHoriz;
                    state.VelocityPx.Y += dirV * FishAi016SharkAccel;
                    if (state.VelocityPx.Y > FishAi016SharkMaxVert)
                        state.VelocityPx.Y = FishAi016SharkMaxVert;
                    if (state.VelocityPx.Y < -FishAi016SharkMaxVert)
                        state.VelocityPx.Y = -FishAi016SharkMaxVert;
                }
                else
                {
                    horiz += dirH * FishAi016DefaultAccel;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016DefaultMaxHoriz)
                        horiz = horiz / horizLength * FishAi016DefaultMaxHoriz;
                    state.VelocityPx.Y += dirV * FishAi016DefaultAccel;
                    if (state.VelocityPx.Y > FishAi016DefaultMaxVert)
                        state.VelocityPx.Y = FishAi016DefaultMaxVert;
                    if (state.VelocityPx.Y < -FishAi016DefaultMaxVert)
                        state.VelocityPx.Y = -FishAi016DefaultMaxVert;
                }
                state.VelocityPx.X = horiz.X;
                state.VelocityPx.Z = horiz.Z;
            }
            else
            {
                if (state.Ai0 == 0f)
                    state.Ai0 = 1f;
                Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
                if (kind == FishAi016Kind.Arapaima)
                {
                    horiz += dirH * 0.2f;
                    if (horiz.Length() > 2f)
                        horiz *= 0.95f;
                    float dirV = toTargetPx.Y > 0f ? 1f : -1f;
                    if (state.Ai0 == -1f)
                    {
                        float limitUp = dirV > 0f ? 1.0f : (dirV < 0f ? 0.2f : 0.6f);
                        state.VelocityPx.Y += 0.02f;
                        if (state.VelocityPx.Y > limitUp)
                            state.Ai0 = 1f;
                    }
                    else
                    {
                        float limitDown = dirV > 0f ? 0.2f : (dirV < 0f ? 1.0f : 0.6f);
                        state.VelocityPx.Y -= 0.02f;
                        if (state.VelocityPx.Y < -limitDown)
                            state.Ai0 = -1f;
                    }
                }
                else
                {
                    horiz += dirH * 0.1f;
                    float maxHoriz = kind == FishAi016Kind.Dolphin
                        ? FishAi016DolphinHorizontalMax : 1f;
                    if (horiz.Length() > maxHoriz)
                        horiz *= 0.95f;
                    if (state.Ai0 == -1f)
                    {
                        state.VelocityPx.Y += 0.01f;
                        if (state.VelocityPx.Y > 0.3f)
                            state.Ai0 = 1f;
                    }
                    else
                    {
                        state.VelocityPx.Y -= 0.01f;
                        if (state.VelocityPx.Y < -0.3f)
                            state.Ai0 = -1f;
                    }
                    if (Mathf.Abs(state.VelocityPx.Y) > 0.4f)
                        state.VelocityPx.Y *= 0.95f;
                }
                state.VelocityPx.X = horiz.X;
                state.VelocityPx.Z = horiz.Z;
            }
        }
        else
        {
            Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            if (Mathf.Abs(state.VelocityPx.Y) < 0.0001f)
            {
                if (slidingDry)
                {
                    horiz *= 0.94f;
                    if (Mathf.Abs(horiz.X) < 0.2f && Mathf.Abs(horiz.Z) < 0.2f)
                        horiz = Vector3.Zero;
                }
                else
                {
                    state.VelocityPx = flopImpulsePx;
                    horiz = new Vector3(state.VelocityPx.X, 0f, state.VelocityPx.Z);
                }
            }
            state.VelocityPx.X = horiz.X;
            state.VelocityPx.Z = horiz.Z;
            state.VelocityPx.Y -= FishAi016DryGravity;
            if (state.VelocityPx.Y < -FishAi016DryMaxFall)
                state.VelocityPx.Y = -FishAi016DryMaxFall;
            state.Ai0 = 1f;
        }

        ApplyFish016CommonRotation(ref state, kind, toTargetPx);
        return state;
    }

    private static int RollFish016(Func<int, int, int>? nextInt, int min, int maxExclusive) =>
        nextInt != null ? nextInt(min, maxExclusive) : min;

    private static void UpdateFish016TargetDirection(ref FishAi016State state,
        Vector3 toTargetPx, bool targetValid)
    {
        if (!targetValid) return;
        if (MathF.Abs(toTargetPx.X) > 0.0001f)
            state.Direction = toTargetPx.X < 0f ? -1 : 1;
    }

    private static void ApplyFish016CommonRotation(ref FishAi016State state,
        FishAi016Kind kind, Vector3 toTargetPx)
    {
        if (kind == FishAi016Kind.Orca && state.Ai0 == 0f)
        {
            // Terraria player->npc vector is (-toTarget.X, +toTarget.YGodot).
            float angle = MathF.Atan2(toTargetPx.Y, -toTargetPx.X);
            if (state.Direction == -1)
                angle += MathF.PI;
            // MathHelper.WrapAngle equivalent.
            angle = MathF.IEEERemainder(angle, MathF.PI * 2f);
            if (angle <= -MathF.PI) angle += MathF.PI * 2f;
            if (angle > MathF.PI) angle -= MathF.PI * 2f;
            state.Rotation = Math.Clamp(angle,
                -FishAi016OrcaMaxRotation, FishAi016OrcaMaxRotation);
            return;
        }
        float vanillaVelocityY = -state.VelocityPx.Y;
        state.Rotation = Math.Clamp(
            vanillaVelocityY * state.Direction * FishAi016DefaultRotationFactor,
            -FishAi016MaxRotation, FishAi016MaxRotation);
    }

    private bool Fish016CanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void TickFishAi016(float dt)
    {
        if (!_fish016Active || IsDead || dt <= 0f) return;
        _fish016TickAccumulator += dt * 60f;
        int steps = (int)_fish016TickAccumulator;
        if (steps <= 0) return;
        _fish016TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFish016RuntimeTick();
            Vector3 motion = _fish016State.VelocityPx * FishAi016Pixel;
            if (motion.LengthSquared() <= 0.0000001f)
                continue;
            var collision = MoveAndCollide(motion);
            _fish016CollideHorizontal = false;
            _fish016CollideVertical = false;
            if (collision == null) continue;
            Vector3 normal = collision.GetNormal();
            if (Mathf.Abs(normal.X) > 0.1f || Mathf.Abs(normal.Z) > 0.1f)
                _fish016CollideHorizontal = true;
            if (Mathf.Abs(normal.Y) > 0.1f)
                _fish016CollideVertical = true;
            var main = Player?.MainScene;
            bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
            if (!wet)
            {
                if (normal.Y > 0.5f && _fish016State.VelocityPx.Y < 0f)
                    _fish016State.VelocityPx.Y = 0f;
                else if (normal.Y < -0.5f && _fish016State.VelocityPx.Y > 0f)
                    _fish016State.VelocityPx.Y = 0f;
            }
        }
    }

    private static float Fish016HalfHeightPx(FishAi016Kind kind) => kind switch
    {
        FishAi016Kind.Pufferfish => 8f,  // NPC 688 height 16
        FishAi016Kind.Dolphin => 9f,     // NPC 615 height 18
        _ => 9f,
    };

    private bool Fish016TryGetWaterLine(out float waterLineYpx)
    {
        waterLineYpx = 0f;
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        Vector3 pos = GlobalPosition;
        if (fluids.GetFluidAt(pos) == FluidType.None) return false;
        const float step = 0.05f;
        float y = pos.Y;
        float limit = pos.Y + 48f;
        while (y < limit)
        {
            if (fluids.GetFluidAt(new Vector3(pos.X, y + step, pos.Z)) ==
                FluidType.None)
            {
                waterLineYpx = (y + step) / FishAi016Pixel;
                return true;
            }
            y += step;
        }
        waterLineYpx = y / FishAi016Pixel;
        return true;
    }

    private bool Fish016CanReachUp()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        using var hit = tool.Raycast(GlobalPosition + Vector3.Up * 0.05f,
            Vector3.Up, 4f);
        return hit == null;
    }

    private int Fish016NextInt(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private void StepFish016RuntimeTick()
    {
        var main = Player?.MainScene;
        bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        bool playerWet = false;
        bool canHit = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            toTargetPx = (targetCenter - GlobalPosition) / FishAi016Pixel;
            playerWet = main?.FluidSystem?.GetFluidAt(targetCenter) != FluidType.None;
            canHit = Fish016CanHit(GlobalPosition, targetCenter);
        }
        Vector3 flopImpulse = Vector3.Zero;
        if (!wet && !(_fish016Kind is FishAi016Kind.SharkAngler or FishAi016Kind.Orca))
        {
            float vyTerraria = GD.RandRange(-50, -20) * 0.1f;
            float vx = GD.RandRange(-20, 19) * 0.1f;
            flopImpulse = new Vector3(vx, -vyTerraria, 0f);
        }
        bool justHit = _fish016JustHit;
        _fish016JustHit = false;
        bool needsWaterLine = _fish016Kind is FishAi016Kind.Pufferfish or FishAi016Kind.Dolphin;
        float waterLinePx = 0f;
        bool hasWaterLine = needsWaterLine && Fish016TryGetWaterLine(out waterLinePx);
        float centerYpx = GlobalPosition.Y / FishAi016Pixel;
        float topYpx = centerYpx + Fish016HalfHeightPx(_fish016Kind);
        bool canReachUp = _fish016Kind == FishAi016Kind.Dolphin && Fish016CanReachUp();
        _fish016State = StepFishAi016State(_fish016State, _fish016Kind, toTargetPx,
            targetValid, wet, playerWet, canHit, _fish016CollideHorizontal,
            _fish016CollideVertical, flopImpulse, justHit, hasWaterLine,
            waterLinePx, centerYpx, topYpx, canReachUp, Fish016NextInt);
        if (_fish016State.NetUpdate) Fish016NetUpdates++;
        if (_fish016State.PlaySpoutSound)
        {
            Fish016SpoutSounds++;
            EmitFish016SpoutSound();
        }
    }

    private void EmitFish016SpoutSound()
    {
        // Vanilla NPC.AI_016 Dolphin: SoundEngine.PlaySound(45, position) on ai[3] == 60
        // when Main.rand.Next(2) == 0.
        var sm = SoundManager.Instance;
        if (sm != null && GodotObject.IsInstanceValid(sm))
            sm.PlayLegacy(45, 1, GlobalPosition);
    }

    public void ResetFish016StateForTest(Vector3 velocityPx) =>
        SetFish016SpecialStateForTest(velocityPx, 1, 0f, 0f, 0f, 0f);

    public void SetFish016SpecialStateForTest(Vector3 velocityPx, int direction,
        float ai0, float ai2, float ai3, float localAi0)
    {
        _fish016State = new FishAi016State
        {
            Ai0 = ai0,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = localAi0,
            Direction = direction,
            VelocityPx = velocityPx,
        };
        _fish016TickAccumulator = 0f;
        _fish016CollideHorizontal = false;
        _fish016CollideVertical = false;
        _fish016JustHit = false;
        Fish016NetUpdates = 0;
        Fish016SpoutSounds = 0;
    }

    public void SetFish016VelocityForTest(Vector3 velocityPx)
    {
        _fish016State.VelocityPx = velocityPx;
    }

    public void SetFish016JustHitForTest() => _fish016JustHit = true;

    public void AdvanceFish016ForTest(int ticks, bool wet, bool playerWet, bool canHit,
        bool collideHorizontal, bool collideVertical) =>
        AdvanceFish016SpecialForTest(ticks, wet, playerWet, canHit,
            collideHorizontal, collideVertical, false, false, 0f, 0f, 0f, false);

    public void AdvanceFish016SpecialForTest(int ticks, bool wet, bool playerWet,
        bool canHit, bool collideHorizontal, bool collideVertical, bool justHit,
        bool hasWaterLine, float waterLineYpx, float centerYpx, float topYpx,
        bool canReachUp)
    {
        if (!_fish016Active) return;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        if (targetValid && target != null)
            toTargetPx = (target.GlobalPosition + Vector3.Up * 0.8f - GlobalPosition) / FishAi016Pixel;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            Vector3 flop = Vector3.Zero;
            if (!wet && _fish016Kind is not (FishAi016Kind.SharkAngler or FishAi016Kind.Orca))
            {
                float vyTerraria = GD.RandRange(-50, -20) * 0.1f;
                float vx = GD.RandRange(-20, 19) * 0.1f;
                flop = new Vector3(vx, -vyTerraria, 0f);
            }
            bool hitThisTick = justHit || _fish016JustHit;
            _fish016JustHit = false;
            _fish016State = StepFishAi016State(_fish016State, _fish016Kind, toTargetPx,
                targetValid, wet, playerWet, canHit, collideHorizontal, collideVertical,
                flop, hitThisTick, hasWaterLine, waterLineYpx, centerYpx, topYpx,
                canReachUp, null);
            if (_fish016State.NetUpdate) Fish016NetUpdates++;
            if (_fish016State.PlaySpoutSound)
            {
                Fish016SpoutSounds++;
                EmitFish016SpoutSound();
            }
        }
    }
}
