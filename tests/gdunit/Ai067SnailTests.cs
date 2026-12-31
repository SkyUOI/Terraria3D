using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI067-SNAILS: pure vanilla snail wall-climb, mode 2 falling,
/// collision latch rotation, scale/size adjustment and lights.
/// </summary>
[TestSuite]
public partial class Ai067SnailTests
{
    private sealed class ScriptedRng
    {
        private readonly Queue<int> _values;
        public List<(int Min, int MaxExclusive)> Ranges { get; } = [];
        public ScriptedRng(params int[] values) => _values = new Queue<int>(values);
        public int Next(int min, int maxExclusive)
        {
            Ranges.Add((min, maxExclusive));
            return _values.Count > 0 ? _values.Dequeue() : min;
        }
    }

    private static AmbientCritter.Ai067State State(
        int npcId = 359, float ai0 = 1f, float ai1 = 0f, float ai2 = 0f,
        float ai3 = 1f, int direction = 1, int directionY = 1,
        float vx = 0f, float vy = 0f, bool collideX = false,
        bool collideY = false, float rotation = 0f, float localAi3 = 0f,
        float localAi2 = 0f, float localAi1X = 0f, bool noGravity = true,
        float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai067State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            BodyWidthPx = AmbientCritter.Ai067DefaultWidthPx(npcId),
            BodyHeightPx = AmbientCritter.Ai067DefaultHeightPx(npcId),
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Direction = direction,
            DirectionY = directionY,
            SpriteDirection = direction == 0 ? 1 : direction,
            LocalAi1X = localAi1X,
            LocalAi2 = localAi2,
            LocalAi3 = localAi3,
            VelocityXPx = vx,
            VelocityYPx = vy,
            CollideX = collideX,
            CollideY = collideY,
            Rotation = rotation,
            NoGravity = noGravity,
        };
    }

    private static AmbientCritter.Ai067Context Ctx(
        bool targetValid = true, float targetX = 300f, bool inShimmer = false,
        bool floorBehind = false, bool wallSlope = false)
    {
        return new AmbientCritter.Ai067Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetX,
            InShimmer = inShimmer,
            FloorBehindSolid = floorBehind,
            WallAheadBottomSlope = wallSlope,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai067ProfilesAndConstantsMatchVanilla()
    {
        foreach (string t in new[] { "Snail", "GlowingSnail", "MagmaSnail" })
            AssertBool(AmbientCritter.IsAi067Type(t)).IsTrue();
        AssertBool(AmbientCritter.IsAi067Type("LadyBug")).IsFalse();
        AssertInt(AmbientCritter.Ai067NpcId("Snail")).IsEqual(359);
        AssertInt(AmbientCritter.Ai067NpcId("GlowingSnail")).IsEqual(360);
        AssertInt(AmbientCritter.Ai067NpcId("MagmaSnail")).IsEqual(655);
        AssertFloat(AmbientCritter.Ai067SpeedPx(359)).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai067SpeedPx(360)).IsEqual(0.6f);
        AssertFloat(AmbientCritter.Ai067SpeedPx(655)).IsEqual(0.6f);
        AssertFloat(AmbientCritter.Ai067DefaultWidthPx(359)).IsEqual(12f);
        AssertFloat(AmbientCritter.Ai067DefaultWidthPx(360)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai067DefaultWidthPx(655)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai067DefaultHeightPx(359)).IsEqual(12f);
        AssertFloat(AmbientCritter.Ai067DefaultHeightPx(360)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai067GravityPxPerTickSq).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai067MaxFallPx).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai067RotationStep).IsEqual(0.1f);
        AssertFloat(AmbientCritter.Ai067RotationWrap).IsEqual(6.28f);
        AssertFloat(AmbientCritter.Ai067GlowingLightR).IsEqual(0.1f);
        AssertFloat(AmbientCritter.Ai067GlowingLightG).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai067GlowingLightB).IsEqual(0.7f);
        AssertFloat(AmbientCritter.Ai067MagmaLightR).IsEqual(0.6f);
        AssertFloat(AmbientCritter.Ai067MagmaLightG).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai067MagmaLightB).IsEqual(0.1f);
        AssertInt(AmbientCritter.Ai067RandomFallChance).IsEqual(7200);
        AssertInt(AmbientCritter.Ai067AirborneTicksToFall).IsEqual(5);
        AssertFloat(AmbientCritter.Ai067StuckTicksLimit).IsEqual(10f);
        var initial = AmbientCritter.InitialAi067State(359, 10f, 20f);
        AssertFloat(initial.BodyWidthPx).IsEqual(12f);
        AssertFloat(initial.BodyHeightPx).IsEqual(12f);
        AssertFloat(initial.Ai0).IsEqual(0f);
        AssertInt(initial.Direction).IsEqual(0);
        AssertInt(initial.DirectionY).IsEqual(1);
        AssertInt(initial.SpriteDirection).IsEqual(1);
        AssertBool(initial.NoGravity).IsTrue();
        var glowInit = AmbientCritter.InitialAi067State(360, 10f, 20f);
        AssertFloat(glowInit.BodyWidthPx).IsEqual(14f);
        AssertFloat(glowInit.BodyHeightPx).IsEqual(14f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai067FirstTickInitScaleLightAndSizeAdjustMatchVanilla()
    {
        var snake = AmbientCritter.InitialAi067State(359, 100f, 100f);
        var rng = new ScriptedRng(100, 1);
        snake = AmbientCritter.StepAi067State(snake, 359, Ctx(targetX: 300f),
            rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(2);
        AssertInt(rng.Ranges[0].Min).IsEqual(80);
        AssertInt(rng.Ranges[0].MaxExclusive).IsEqual(111);
        AssertInt(rng.Ranges[1].Min).IsEqual(0);
        AssertInt(rng.Ranges[1].MaxExclusive).IsEqual(7200);
        AssertFloat(snake.Ai3).IsEqual(1f);
        AssertFloat(snake.Ai0).IsEqual(1f);
        AssertInt(snake.Direction).IsEqual(1);
        AssertInt(snake.DirectionY).IsEqual(1);
        AssertInt(snake.SpriteDirection).IsEqual(1);
        AssertFloat(snake.Ai2).IsEqual(0f);
        AssertFloat(snake.LocalAi3).IsEqual(1f);
        AssertFloat(snake.VelocityXPx).IsEqual(0.3f);
        AssertFloat(snake.VelocityYPx).IsEqual(0.3f);
        AssertBool(snake.NoGravity).IsTrue();
        AssertBool(snake.LightComputed).IsFalse();

        // Target left sets direction -1; spriteDirection is only forced to 1
        // when direction > 0, so initial 1 remains.
        var left = AmbientCritter.InitialAi067State(359, 100f, 100f);
        left = AmbientCritter.StepAi067State(left, 359, Ctx(targetX: 50f),
            new ScriptedRng(100, 1).Next);
        AssertInt(left.Direction).IsEqual(-1);
        AssertInt(left.SpriteDirection).IsEqual(1);
        AssertFloat(left.VelocityXPx).IsEqual(-0.3f);

        // Second tick applies ai[3]=.8 to size 9 and translates center:
        // width: centerX - newW/2 - 2 = 100 - 4.5 - 2 = 93.5;
        // height: centerY + (oldH - newH)/2 = 100 + 1.5 = 101.5.
        var resized = State(ai3: 0.8f, posX: 100f, posY: 100f);
        resized = AmbientCritter.StepAi067State(resized, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(resized.BodyWidthPx).IsEqual(9f);
        AssertFloat(resized.BodyHeightPx).IsEqual(9f);
        AssertFloat(resized.PositionXPx).IsEqual(93.5f);
        AssertFloat(resized.PositionYPx).IsEqual(101.5f);

        // GlowingSnail 360 and MagmaSnail 655 fixed 14 body and exact light.
        var glow = AmbientCritter.InitialAi067State(360, 100f, 100f);
        glow = AmbientCritter.StepAi067State(glow, 360, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(glow.BodyWidthPx).IsEqual(14f);
        AssertFloat(glow.VelocityXPx).IsEqual(0.6f);
        AssertBool(glow.LightComputed).IsTrue();
        AssertFloat(glow.LightR).IsEqual(0.1f);
        AssertFloat(glow.LightG).IsEqual(0.2f);
        AssertFloat(glow.LightB).IsEqual(0.7f);
        var magma = AmbientCritter.InitialAi067State(655, 100f, 100f);
        magma = AmbientCritter.StepAi067State(magma, 655, Ctx(),
            new ScriptedRng(1).Next);
        AssertBool(magma.LightComputed).IsTrue();
        AssertFloat(magma.LightR).IsEqual(0.6f);
        AssertFloat(magma.LightG).IsEqual(0.3f);
        AssertFloat(magma.LightB).IsEqual(0.1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai067ShimmerFallTriggerAndFallingModeMatchVanilla()
    {
        // Shimmer branch returns immediately with no RNG/light/velocity change.
        var shimmer = State(npcId: 360, ai0: 0f, ai2: 0f, vx: 5f,
            vy: 6f, direction: 1, directionY: 1);
        var noRng = new ScriptedRng();
        shimmer = AmbientCritter.StepAi067State(shimmer, 360,
            Ctx(inShimmer: true), noRng.Next);
        AssertBool(shimmer.Shimmered).IsTrue();
        AssertInt(noRng.Ranges.Count).IsEqual(0);
        AssertBool(shimmer.LightComputed).IsFalse();
        AssertFloat(shimmer.VelocityXPx).IsEqual(5f);
        AssertFloat(shimmer.VelocityYPx).IsEqual(6f);

        // Six collision-free ticks (localAI3 5 -> 6 > 5) enter falling mode 2
        // and execute the mode>0 branch on the same tick.
        var air = State(ai0: 1f, ai1: 0f, ai2: 0f, ai3: 1f, direction: 1,
            directionY: 1, vx: 0f, vy: 0.3f, collideX: false,
            collideY: false, localAi3: 5f);
        air = AmbientCritter.StepAi067State(air, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(air.Ai2).IsEqual(2f);
        AssertFloat(air.LocalAi3).IsEqual(6f);
        AssertBool(air.NoGravity).IsFalse();
        AssertFloat(air.VelocityXPx).IsEqual(0.3f);
        AssertFloat(air.VelocityYPx).IsEqual(0.3f);
        AssertInt(air.SpriteDirection).IsEqual(1);

        // Next(0,7200)==0 also enters falling mode while collisions reset
        // LocalAI3. FloorBehind=false + collideY=true does not decrement.
        var randomFall = State(ai0: 1f, ai1: 0f, ai2: 0f, ai3: 1f,
            direction: 1, directionY: 1, collideX: false, collideY: true,
            localAi3: 4f);
        var rng = new ScriptedRng(0);
        randomFall = AmbientCritter.StepAi067State(randomFall, 359,
            Ctx(floorBehind: false), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(1);
        AssertInt(rng.Ranges[0].MaxExclusive).IsEqual(7200);
        AssertFloat(randomFall.Ai2).IsEqual(2f);
        AssertFloat(randomFall.LocalAi3).IsEqual(0f);
        AssertBool(randomFall.NoGravity).IsFalse();

        // Floor behind solid + collideY decrements ai2 on grounded falling
        // ticks; after reaching 0 flow continues into normal mode (noGravity
        // true, ai0=2, velocity .3/.3).
        var grounded = State(ai0: 1f, ai1: 0f, ai2: 2f, ai3: 1f,
            direction: 1, directionY: 1, collideX: false, collideY: true,
            localAi3: 0f, posX: 100f);
        grounded = AmbientCritter.StepAi067State(grounded, 359,
            Ctx(floorBehind: true), noRng.Next);
        AssertFloat(grounded.Ai2).IsEqual(1f);
        AssertBool(grounded.NoGravity).IsFalse();
        AssertFloat(grounded.LocalAi1X).IsEqual(94f);
        grounded = AmbientCritter.StepAi067State(grounded, 359,
            Ctx(floorBehind: true), noRng.Next);
        AssertFloat(grounded.Ai2).IsEqual(0f);
        AssertBool(grounded.NoGravity).IsTrue();
        AssertFloat(grounded.Ai0).IsEqual(2f);
        AssertFloat(grounded.VelocityXPx).IsEqual(0.3f);
        AssertFloat(grounded.VelocityYPx).IsEqual(0.3f);
        AssertFloat(grounded.Rotation).IsEqual(0f);
        AssertInt(grounded.SpriteDirection).IsEqual(1);

        // WallAheadBottomSlope flips direction after velocity was already set
        // from old direction; spriteDirection was also captured before flip.
        var slope = State(ai0: 1f, ai1: 0f, ai2: 2f, direction: 1,
            directionY: 1, collideX: false, collideY: false);
        slope = AmbientCritter.StepAi067State(slope, 359,
            Ctx(wallSlope: true), noRng.Next);
        AssertInt(slope.Direction).IsEqual(-1);
        AssertFloat(slope.VelocityXPx).IsEqual(0.3f);
        AssertInt(slope.SpriteDirection).IsEqual(1);
        AssertFloat(slope.Ai2).IsEqual(2f);

        // collideX && velocity.Y==0 sets flag71: exits to ai2=0, ai1=1,
        // directionY=-1, then normal ai1!=0 branch marks ai0=2 and skips
        // rotation update (flag71), velocity becomes (.3,-.3).
        var wall = State(ai0: 1f, ai1: 0f, ai2: 2f, direction: 1,
            directionY: 1, vy: 0f, collideX: true, collideY: false,
            rotation: 0.5f);
        wall = AmbientCritter.StepAi067State(wall, 359, Ctx(), noRng.Next);
        AssertFloat(wall.Ai2).IsEqual(0f);
        AssertFloat(wall.Ai1).IsEqual(1f);
        AssertInt(wall.DirectionY).IsEqual(-1);
        AssertFloat(wall.Ai0).IsEqual(2f);
        AssertBool(wall.NoGravity).IsTrue();
        AssertFloat(wall.VelocityXPx).IsEqual(0.3f);
        AssertFloat(wall.VelocityYPx).IsEqual(-0.3f);
        // Mode>0 resets rotation to 0 when velocity.Y <= speed and flag71
        // skips the later rotation smoothing.
        AssertFloat(wall.Rotation).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai067FallingModeStuckResetMatchVanilla()
    {
        // While falling mode stays active (ai2=2) and velocity.Y==0, stuck
        // X comparison increments LocalAi2 each tick and after >10 forces
        // direction=1 and velocity.X=+speed.
        var state = State(ai0: 1f, ai1: 0f, ai2: 2f, direction: -1,
            directionY: 1, collideX: false, collideY: true,
            localAi3: 0f, posX: 100f);
        var rng = new ScriptedRng();
        state = AmbientCritter.StepAi067State(state, 359,
            Ctx(floorBehind: false), rng.Next);
        AssertFloat(state.Ai2).IsEqual(2f);
        AssertFloat(state.LocalAi1X).IsEqual(94f);
        AssertFloat(state.LocalAi2).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(-1);
        AssertFloat(state.VelocityXPx).IsEqual(-0.3f);
        // Nine more ticks: LocalAi2 1..9 (still < limit).
        for (int i = 0; i < 9; i++)
            state = AmbientCritter.StepAi067State(state, 359,
                Ctx(floorBehind: false), rng.Next);
        AssertFloat(state.LocalAi2).IsEqual(9f);
        AssertInt(state.Direction).IsEqual(-1);
        // 10th extra tick: LocalAi2 10 not > 10; 11th -> 11 > 10 reset.
        state = AmbientCritter.StepAi067State(state, 359,
            Ctx(floorBehind: false), rng.Next);
        AssertFloat(state.LocalAi2).IsEqual(10f);
        AssertInt(state.Direction).IsEqual(-1);
        state = AmbientCritter.StepAi067State(state, 359,
            Ctx(floorBehind: false), rng.Next);
        AssertFloat(state.LocalAi2).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(1);
        AssertFloat(state.VelocityXPx).IsEqual(0.3f);
        AssertFloat(state.Ai2).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai067NormalModeLatchRotationAndSmoothingMatchVanilla()
    {
        var noRng = new ScriptedRng(1);
        // Baseline normal mode tick consumes Next(0,7200), sets velocity
        // (speed, speed) and leaves rotation at old target.
        var normal = State(ai0: 1f, ai1: 0f, ai2: 0f, direction: 1,
            directionY: 1, rotation: 0.123f);
        normal = AmbientCritter.StepAi067State(normal, 359, Ctx(),
            noRng.Next);
        AssertInt(noRng.Ranges.Count).IsEqual(1);
        AssertInt(noRng.Ranges[0].Min).IsEqual(0);
        AssertInt(noRng.Ranges[0].MaxExclusive).IsEqual(7200);
        AssertFloat(normal.VelocityXPx).IsEqual(0.3f);
        AssertFloat(normal.VelocityYPx).IsEqual(0.3f);
        AssertFloat(normal.Rotation).IsEqual(0.123f);

        // ai1=0 + collideY: ai0=2, rotation target 0 from old 1.0 -> .9,
        // spriteDirection=1.
        var hitFloor = State(ai0: 1f, ai1: 0f, direction: 1,
            directionY: 1, collideY: true, rotation: 1.0f);
        hitFloor = AmbientCritter.StepAi067State(hitFloor, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(hitFloor.Ai0).IsEqual(2f);
        AssertFloat(hitFloor.Rotation).IsEqualApprox(0.9f, 0.00001f);
        AssertInt(hitFloor.SpriteDirection).IsEqual(1);
        // Next no-collision tick: ai0==2 flips direction, ai1=1, ai0=1.
        hitFloor.CollideY = false;
        hitFloor = AmbientCritter.StepAi067State(hitFloor, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertInt(hitFloor.Direction).IsEqual(-1);
        AssertFloat(hitFloor.Ai1).IsEqual(1f);
        AssertFloat(hitFloor.Ai0).IsEqual(1f);
        AssertFloat(hitFloor.VelocityXPx).IsEqual(-0.3f);
        AssertFloat(hitFloor.Rotation).IsEqualApprox(0.9f, 0.00001f);

        // ai1=0 + collideX flips directionY and ai1=1 before rotation;
        // directionY=-1, direction=1, collideX -> target 4.71 sprite +1;
        // old rotation 0 < target and diff>3.14 -> .1 away (negative).
        var hitWall = State(ai0: 1f, ai1: 0f, direction: 1,
            directionY: 1, collideX: true, collideY: false);
        hitWall = AmbientCritter.StepAi067State(hitWall, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertInt(hitWall.DirectionY).IsEqual(-1);
        AssertFloat(hitWall.Ai1).IsEqual(1f);
        AssertInt(hitWall.Direction).IsEqual(1);
        AssertFloat(hitWall.Rotation).IsEqualApprox(-0.1f, 0.00001f);
        AssertInt(hitWall.SpriteDirection).IsEqual(1);

        // ai1=1 + collideX: ai0=2, target 4.71 sprite -1, rotation moves -0.1.
        var wall2 = State(ai0: 1f, ai1: 1f, direction: 1,
            directionY: 1, collideX: true, collideY: false);
        wall2 = AmbientCritter.StepAi067State(wall2, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(wall2.Ai0).IsEqual(2f);
        AssertFloat(wall2.Rotation).IsEqualApprox(-0.1f, 0.00001f);
        AssertInt(wall2.SpriteDirection).IsEqual(-1);
        // Next no-collision tick: ai1=1 branch ai0==2 flips directionY=-1,
        // ai1=0, ai0=1; rotation stays -0.1 (target old no collision).
        wall2.CollideX = false;
        wall2 = AmbientCritter.StepAi067State(wall2, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertInt(wall2.DirectionY).IsEqual(-1);
        AssertFloat(wall2.Ai1).IsEqual(0f);
        AssertFloat(wall2.Ai0).IsEqual(1f);
        AssertFloat(wall2.VelocityXPx).IsEqual(0.3f);
        AssertFloat(wall2.VelocityYPx).IsEqual(-0.3f);
        // Old rotation -0.1 wraps to 6.18 while target remains -0.1, giving
        // diff 6.28 > pi and rotation += .1 -> 6.28 (vanilla wrap quirk).
        AssertFloat(wall2.Rotation).IsEqualApprox(6.28f, 0.00001f);

        // ai1=1 + collideX with direction=-1: target 1.57 sprite +1.
        var leftWall = State(ai0: 1f, ai1: 1f, direction: -1,
            directionY: 1, collideX: true, collideY: false);
        leftWall = AmbientCritter.StepAi067State(leftWall, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(leftWall.Ai0).IsEqual(2f);
        AssertFloat(leftWall.Rotation).IsEqualApprox(0.1f, 0.00001f);
        AssertInt(leftWall.SpriteDirection).IsEqual(1);

        // ai1=1 + collideY: direction flips, ai1=0; resulting directionY=1,
        // direction=-1, collideY -> target 0 sprite -1; old rotation 0 stays.
        var floor2 = State(ai0: 1f, ai1: 1f, direction: 1,
            directionY: 1, collideX: false, collideY: true);
        floor2 = AmbientCritter.StepAi067State(floor2, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertInt(floor2.Direction).IsEqual(-1);
        AssertFloat(floor2.Ai1).IsEqual(0f);
        AssertFloat(floor2.Rotation).IsEqual(0f);
        AssertInt(floor2.SpriteDirection).IsEqual(-1);

        // directionY<0 / direction<0 / collideX target 1.57 sprite -1.
        var upLeft = State(ai0: 1f, ai1: 1f, direction: -1,
            directionY: -1, collideX: true, collideY: false,
            rotation: 1.3f);
        upLeft = AmbientCritter.StepAi067State(upLeft, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(upLeft.Rotation).IsEqualApprox(1.4f, 0.00001f);
        AssertInt(upLeft.SpriteDirection).IsEqual(-1);

        // Wrap: old rotation 6.3 normalizes to .02, target 0 (collideY) ->
        // .02 > 0 and diff <=3.14 -> subtract .1 => clamped to 0.
        var wrapHigh = State(ai0: 1f, ai1: 0f, direction: 1,
            directionY: 1, collideY: true, rotation: 6.3f);
        wrapHigh = AmbientCritter.StepAi067State(wrapHigh, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(wrapHigh.Rotation).IsEqual(0f);

        // Wrap negative: old -0.05 normalizes to 6.23, target 0 (collideY)
        // with diff >3.14 and rotation > target -> add .1 => 6.33.
        var wrapLow = State(ai0: 1f, ai1: 0f, direction: 1,
            directionY: 1, collideY: true, rotation: -0.05f);
        wrapLow = AmbientCritter.StepAi067State(wrapLow, 359, Ctx(),
            new ScriptedRng(1).Next);
        AssertFloat(wrapLow.Rotation).IsEqualApprox(6.33f, 0.00001f);
    }
}
