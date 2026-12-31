using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI114-DRAGONFLIES: pure vanilla dragonfly init, home steering,
/// mode1 scans, wet lift, avoidance and perch/ground retargeting.
/// </summary>
[TestSuite]
public partial class Ai114DragonflyTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        private readonly Queue<float> _floats;
        public List<string> Log { get; } = [];
        public Scripted(int[]? ints = null, float[]? floats = null)
        {
            _ints = new Queue<int>(ints ?? []);
            _floats = new Queue<float>(floats ?? []);
        }
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
        public float NextFloat()
        {
            Log.Add("F");
            return _floats.Count > 0 ? _floats.Dequeue() : 0f;
        }
    }

    private static AmbientCritter.Ai114State State(
        float mode = 1f, float timer = 0f, float homeX = 100f,
        float homeY = 100f, int localAi0 = 1, int localAi1 = 15,
        int direction = 1, float vx = 0f, float vy = 0f,
        float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai114State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = mode,
            Ai1 = timer,
            Ai2 = homeX,
            Ai3 = homeY,
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            Direction = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
        };
    }

    private static AmbientCritter.Ai114Context Ctx(
        int blocked3 = 0, bool solid30 = true, bool wet = false,
        int avoidCount = 0, float avoidSumX = 0f, float avoidSumY = 0f,
        bool homeCattail = false, bool cattailFound = false,
        int cattailTileX = 0, int cattailTileY = 0, bool groundFound = false,
        int groundColumn = 0, int groundStop = 0)
    {
        return new AmbientCritter.Ai114Context
        {
            DownBlocked3SolidLiquid = blocked3,
            SolidBelow30 = solid30,
            Wet = wet,
            AvoidCount = avoidCount,
            AvoidSumX = avoidSumX,
            AvoidSumY = avoidSumY,
            HomeTileIsCattail = homeCattail,
            CattailFound = cattailFound,
            CattailTileX = cattailTileX,
            CattailTileY = cattailTileY,
            GroundFound = groundFound,
            GroundColumnTileX = groundColumn,
            GroundStopTileY = groundStop,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai114ProfilesAndConstantsMatchVanilla()
    {
        string[] types =
        [
            "BlackDragonfly", "BlueDragonfly", "GreenDragonfly",
            "OrangeDragonfly", "RedDragonfly", "YellowDragonfly",
            "GoldDragonfly",
        ];
        int[] ids = [595, 596, 597, 598, 599, 600, 601];
        for (int i = 0; i < types.Length; i++)
        {
            AssertBool(AmbientCritter.IsAi114Type(types[i])).IsTrue();
            AssertInt(AmbientCritter.Ai114NpcId(types[i])).IsEqual(ids[i]);
            AssertBool(AmbientCritter.IsAi114NpcId(ids[i])).IsTrue();
        }
        AssertBool(AmbientCritter.IsAi114Type("LadyBug")).IsFalse();
        AssertBool(AmbientCritter.IsAi114NpcId(594)).IsFalse();
        AssertBool(AmbientCritter.IsAi114NpcId(602)).IsFalse();
        AssertFloat(AmbientCritter.Ai114Damp).IsEqual(0.94f);
        AssertInt(AmbientCritter.Ai114RandomHomeTimerMin).IsEqual(60);
        AssertInt(AmbientCritter.Ai114RandomHomeTimerMaxExclusive).IsEqual(60);
        AssertFloat(AmbientCritter.Ai114HomeNearPx).IsEqual(16f);
        AssertFloat(AmbientCritter.Ai114HomeSteerPx).IsEqual(96f);
        AssertFloat(AmbientCritter.Ai114HomeLongPx).IsEqual(112f);
        AssertInt(AmbientCritter.Ai114Mode1Ticks).IsEqual(4);
        AssertInt(AmbientCritter.Ai114Mode1FarTicks).IsEqual(200);
        AssertInt(AmbientCritter.Ai114AvoidanceCooldown).IsEqual(15);
        AssertFloat(AmbientCritter.Ai114AvoidanceEnemyPx).IsEqual(100f);
        AssertFloat(AmbientCritter.Ai114AvoidancePlayerPx).IsEqual(150f);
        AssertFloat(AmbientCritter.Ai114MaxAvoidSpeedPx).IsEqual(16f);
        AssertInt(AmbientCritter.Ai114CattailTileId).IsEqual(519);
        AssertInt(AmbientCritter.Ai114CattailScan).IsEqual(30);
        AssertInt(AmbientCritter.Ai114DefaultScan).IsEqual(4);
        AssertInt(AmbientCritter.Ai114GroundDropMin).IsEqual(3);
        AssertInt(AmbientCritter.Ai114GroundDropMaxExclusive).IsEqual(6);
        var initial = AmbientCritter.InitialAi114State(12f, 34f);
        AssertFloat(initial.PositionXPx).IsEqual(12f);
        AssertFloat(initial.PositionYPx).IsEqual(34f);
        AssertInt(initial.Direction).IsEqual(1);
        AssertInt(initial.LocalAi0).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai114InitCircularVelocityAndPerchBranchesMatchVanilla()
    {
        // Init: circular(5,3) uses angle0,mag1 -> (5,0); edge angle0 ->
        // (5,0); sum*0.4 = (4,0). Then case1 timer 1; at home <16 perch
        // Next(0,4)=1 returns without relocation.
        var init = AmbientCritter.InitialAi114State(100f, 100f);
        var rng = new Scripted(ints: [1], floats: [0f, 1f, 0f]);
        init = AmbientCritter.StepAi114State(init, Ctx(), rng.NextInt,
            rng.NextFloat);
        AssertString(string.Join(",", rng.Log)).IsEqual("F,F,F,I(0,4)");
        AssertFloat(init.Ai2).IsEqual(100f);
        AssertFloat(init.Ai3).IsEqual(100f);
        AssertFloat(init.VelocityXPx).IsEqual(4f);
        AssertFloat(init.VelocityYPx).IsEqual(0f);
        AssertFloat(init.Ai1).IsEqual(1f);
        AssertFloat(init.Ai0).IsEqual(1f);
        AssertInt(init.LocalAi0).IsEqual(1);
        AssertInt(init.LocalAi1).IsEqual(15);
        AssertInt(init.Direction).IsEqual(1);

        // Init with perch success for a cattail home: HomeTileIsCattail uses
        // Next(30), CattailFound sets home to tile*16.
        var cattail = AmbientCritter.InitialAi114State(100f, 100f);
        var rngCat = new Scripted(ints: [0], floats: [0f, 1f, 0f]);
        cattail = AmbientCritter.StepAi114State(cattail,
            Ctx(homeCattail: true, cattailFound: true, cattailTileX: 7,
                cattailTileY: 8), rngCat.NextInt, rngCat.NextFloat);
        AssertString(string.Join(",", rngCat.Log)).IsEqual("F,F,F,I(0,30)");
        AssertFloat(cattail.Ai2).IsEqual(112f);
        AssertFloat(cattail.Ai3).IsEqual(128f);

        // Non-cattail perch success falls back to ground column:
        // HomeX = tileX*16, HomeY = (stopTile - Next(3,6))*16.
        var ground = State(mode: 1f, timer: 1f, homeX: 100f, homeY: 100f,
            localAi0: 1, localAi1: 0, posX: 100f, posY: 100f);
        var rngGround = new Scripted(ints: [0, 5]);
        ground = AmbientCritter.StepAi114State(ground,
            Ctx(groundFound: true, groundColumn: 12, groundStop: 30),
            rngGround.NextInt, rngGround.NextFloat);
        AssertString(string.Join(",", rngGround.Log)).IsEqual("I(0,4),I(3,6)");
        AssertFloat(ground.Ai2).IsEqual(192f);
        AssertFloat(ground.Ai3).IsEqual(400f);
        AssertInt(ground.LocalAi1).IsEqual(15);
        AssertFloat(ground.Ai1).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai114Mode0DampTimerAndHomeSteeringBranchesMatchVanilla()
    {
        // Every mode0 tick consumes Next(60); 51 < 60+59 no transition.
        var wait = State(mode: 0f, timer: 50f, vx: 1f, vy: 2f);
        var rngWait = new Scripted(ints: [59]);
        wait = AmbientCritter.StepAi114State(wait, Ctx(), rngWait.NextInt,
            rngWait.NextFloat);
        AssertString(string.Join(",", rngWait.Log)).IsEqual("I(0,60)");
        AssertFloat(wait.VelocityXPx).IsEqualApprox(0.94f, 0.00001f);
        AssertFloat(wait.VelocityYPx).IsEqualApprox(1.88f, 0.00001f);
        AssertFloat(wait.Ai1).IsEqual(51f);
        AssertFloat(wait.Ai0).IsEqual(0f);
        AssertInt(wait.LocalAi1).IsEqual(14);

        // Transition with home >96: velocity = normalized*3, no extra RNG.
        var far = State(mode: 0f, timer: 118f, homeX: 300f, homeY: 100f,
            vx: 0.5f, vy: 0.5f);
        var rngFar = new Scripted(ints: [0]);
        far = AmbientCritter.StepAi114State(far, Ctx(), rngFar.NextInt,
            rngFar.NextFloat);
        AssertString(string.Join(",", rngFar.Log)).IsEqual("I(0,60)");
        AssertFloat(far.VelocityXPx).IsEqual(3f);
        AssertFloat(far.VelocityYPx).IsEqual(0f);
        AssertFloat(far.Ai1).IsEqual(0f);
        AssertFloat(far.Ai0).IsEqual(1f);
        AssertInt(far.Direction).IsEqual(1);

        // Transition 16 < home <=96: normalized*1 + circular(1,.5).
        var mid = State(mode: 0f, timer: 118f, homeX: 150f, homeY: 100f,
            vx: 0.5f, vy: 0.5f);
        var rngMid = new Scripted(ints: [0], floats: [0.25f, 1f]);
        mid = AmbientCritter.StepAi114State(mid, Ctx(), rngMid.NextInt,
            rngMid.NextFloat);
        AssertString(string.Join(",", rngMid.Log)).IsEqual("I(0,60),F,F");
        AssertFloat(mid.VelocityXPx).IsEqualApprox(1f, 0.00001f);
        AssertFloat(mid.VelocityYPx).IsEqualApprox(0.5f, 0.00001f);
        AssertFloat(mid.Ai0).IsEqual(1f);

        // Transition at home <=16: circular+edge *.4 (3 floats).
        var near = State(mode: 0f, timer: 118f, homeX: 100f, homeY: 100f,
            vx: 0.5f, vy: 0.5f);
        var rngNear = new Scripted(ints: [0], floats: [0f, 1f, 0f]);
        near = AmbientCritter.StepAi114State(near, Ctx(), rngNear.NextInt,
            rngNear.NextFloat);
        AssertString(string.Join(",", rngNear.Log)).IsEqual("I(0,60),F,F,F");
        AssertFloat(near.VelocityXPx).IsEqual(4f);
        AssertFloat(near.VelocityYPx).IsEqual(0f);
        AssertFloat(near.Ai0).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai114Mode1TimersScanWetAndAvoidanceMatchVanilla()
    {
        var noRng = new Scripted();
        // Mode1 duration 4: timer 0->1; two blocked rows each apply
        // vy = (vy>0 ? vy*.9 : vy) - .2: 1 -> .7 -> .43.
        var scan2 = State(mode: 1f, timer: 0f, vx: 0.5f, vy: 1f);
        scan2 = AmbientCritter.StepAi114State(scan2, Ctx(blocked3: 2),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(scan2.Ai1).IsEqual(1f);
        AssertFloat(scan2.VelocityYPx).IsEqualApprox(0.43f, 0.00001f);
        AssertFloat(scan2.Ai0).IsEqual(1f);

        // Two hits when first hit pushes velocity negative: second does not
        // damp again, final vy = .1*.9-.2-.2 = -.31; upward no-support then
        // damps * .9 => -0.279.
        var scanNeg = State(mode: 1f, timer: 0f, vy: 0.1f);
        scanNeg = AmbientCritter.StepAi114State(scanNeg,
            Ctx(blocked3: 2, solid30: false), noRng.NextInt, noRng.NextFloat);
        AssertFloat(scanNeg.VelocityYPx).IsEqualApprox(-0.279f, 0.00001f);

        // Upward velocity with solidBelow30 true is preserved; false damps.
        var upHeld = State(mode: 1f, timer: 0f, vy: -1f);
        upHeld = AmbientCritter.StepAi114State(upHeld,
            Ctx(solid30: true), noRng.NextInt, noRng.NextFloat);
        AssertFloat(upHeld.VelocityYPx).IsEqual(-1f);
        var upFree = State(mode: 1f, timer: 0f, vy: -1f);
        upFree = AmbientCritter.StepAi114State(upFree,
            Ctx(solid30: false), noRng.NextInt, noRng.NextFloat);
        AssertFloat(upFree.VelocityYPx).IsEqualApprox(-0.9f, 0.00001f);

        // Timer reaches 4 -> toggles mode 0; far home >112 uses 200.
        var toggle = State(mode: 1f, timer: 3f);
        toggle = AmbientCritter.StepAi114State(toggle, Ctx(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(toggle.Ai0).IsEqual(0f);
        AssertFloat(toggle.Ai1).IsEqual(0f);
        var farTimer = State(mode: 1f, timer: 0f, homeX: 213f);
        farTimer = AmbientCritter.StepAi114State(farTimer, Ctx(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(farTimer.Ai0).IsEqual(1f);
        AssertFloat(farTimer.Ai1).IsEqual(1f);
        farTimer.Ai1 = 199f;
        farTimer = AmbientCritter.StepAi114State(farTimer, Ctx(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(farTimer.Ai0).IsEqual(0f);
        AssertFloat(farTimer.Ai1).IsEqual(0f);

        // Wet overrides Y=-3 after mode logic; mode0 damp happened first.
        var wet = State(mode: 0f, timer: 0f, vx: 0f, vy: 5f);
        wet = AmbientCritter.StepAi114State(wet, Ctx(wet: true),
            new Scripted(ints: [59]).NextInt, noRng.NextFloat);
        AssertFloat(wet.VelocityYPx).IsEqual(-3f);

        // Avoidance: LocalAi1=0 -> set15; count1 away vector (-1,0) gives
        // zeroX=-2; velocity -2, ai1=-10, ai0=1, home = pos + zero*10.
        var avoid = State(mode: 1f, timer: 1f, homeX: 100f, homeY: 100f,
            localAi1: 0, vx: 0f, vy: 0f, posX: 100f, posY: 100f);
        avoid = AmbientCritter.StepAi114State(avoid,
            Ctx(avoidCount: 1, avoidSumX: -1f), noRng.NextInt, noRng.NextFloat);
        AssertInt(avoid.LocalAi1).IsEqual(15);
        AssertFloat(avoid.VelocityXPx).IsEqual(-2f);
        AssertFloat(avoid.VelocityYPx).IsEqual(0f);
        AssertFloat(avoid.Ai1).IsEqual(-10f);
        AssertFloat(avoid.Ai0).IsEqual(1f);
        AssertFloat(avoid.Ai2).IsEqual(80f);
        AssertFloat(avoid.Ai3).IsEqual(100f);

        // Avoidance cap 16: velocity 16 + 4 = 20 -> 16; home shift uses
        // un-clamped zero * 10 = +40.
        var cap = State(mode: 1f, timer: 1f, localAi1: 0, vx: 16f, vy: 0f);
        cap = AmbientCritter.StepAi114State(cap,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.NextInt, noRng.NextFloat);
        AssertFloat(cap.VelocityXPx).IsEqual(16f);
        AssertFloat(cap.Ai2).IsEqual(140f);
        AssertFloat(cap.Ai1).IsEqual(-10f);

        // Cooldown: LocalAi1>0 decrements and returns before avoidance/perch.
        var cooldown = State(mode: 1f, timer: 1f, localAi1: 1, homeX: 100f,
            homeY: 100f, vx: 1f, vy: 0f);
        cooldown = AmbientCritter.StepAi114State(cooldown,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.NextInt, noRng.NextFloat);
        AssertInt(cooldown.LocalAi1).IsEqual(0);
        AssertFloat(cooldown.VelocityXPx).IsEqual(1f);
        AssertFloat(cooldown.Ai2).IsEqual(100f);
        AssertFloat(cooldown.Ai1).IsEqual(2f);
    }
}
