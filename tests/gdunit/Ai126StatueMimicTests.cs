using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI126-STATUE-MIMIC: pure vanilla AI_126 Statue Mimic disguise,
/// statue-spot teleport, emergence, jumping and collision semantics.
/// </summary>
[TestSuite]
public partial class Ai126StatueMimicTests
{
    private sealed class Tiles
    {
        public readonly HashSet<(int X, int Y)> Active = [];
        public readonly HashSet<(int X, int Y)> Solid = [];
        public bool IsSolid(int x, int y) => Solid.Contains((x, y));
        public bool IsActive(int x, int y) => Active.Contains((x, y));

        public void AddSolid(int x, int y)
        {
            Solid.Add((x, y));
            Active.Add((x, y));
        }

        public void AddActive(int x, int y) => Active.Add((x, y));

        public void AddGroundRow(int y, int minX, int maxX)
        {
            for (int x = minX; x <= maxX; x++)
                AddSolid(x, y);
        }
    }

    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        public List<string> Log { get; } = [];
        public Scripted(params int[] ints) => _ints = new Queue<int>(ints);
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
    }

    private static Enemy.Ai126Context Ctx(float px = 0f, float py = 0f,
        bool dead = false, bool canHit = true, bool present = true) =>
        new()
        {
            PlayerPresent = present,
            PlayerDead = dead,
            PlayerCenterXPx = px,
            PlayerCenterYPx = py,
            CanHitPlayer = canHit,
            GravityPx = Enemy.Ai126GravityPx,
        };

    private static Enemy.Ai126State Hidden(float cx, float cy,
        int direction = 1, int style = 7)
    {
        var state = Enemy.InitialAi126State(cx, cy, direction);
        state.LocalAi1 = 1f;
        state.Ai1 = style;
        return state;
    }

    private static Enemy.Ai126State Emerged(float cx, float cy,
        float vx = 0f, float vy = 0f, int direction = 1)
    {
        var state = Hidden(cx, cy, direction);
        state.Ai0 = 1f;
        state.LocalAi2 = 1f;
        state.VelocityXPx = vx;
        state.VelocityYPx = vy;
        state.Immortal = false;
        state.DontTakeDamage = false;
        state.Ai2 = 10f;
        return state;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126ConstantsVisibilityAndStatuePlaceMatchVanilla()
    {
        AssertFloat(Enemy.Ai126Pixel).IsEqual(0.03125f);
        AssertFloat(Enemy.Ai126GravityPx).IsEqual(0.3f);
        AssertFloat(Enemy.Ai126WidthPx).IsEqual(28f);
        AssertFloat(Enemy.Ai126HeightPx).IsEqual(38f);
        AssertFloat(Enemy.Ai126PlayerWidthPx).IsEqual(20f);
        AssertFloat(Enemy.Ai126PlayerHeightPx).IsEqual(42f);
        AssertFloat(Enemy.Ai126EmergeDistancePx).IsEqual(96f);
        AssertInt(Enemy.Ai126TimeLeftHidden).IsEqual(60);
        AssertInt(Enemy.Ai126TeleportIntervalTicks).IsEqual(10);
        AssertInt(Enemy.Ai126TeleportAttempts).IsEqual(10);
        AssertInt(Enemy.Ai126GroundScanSteps).IsEqual(10);
        AssertInt(Enemy.Ai126ScreenWidthPx).IsEqual(1920);
        AssertInt(Enemy.Ai126ScreenHeightPx).IsEqual(1200);
        AssertFloat(Enemy.Ai126VisibilityPaddingPx).IsEqual(32f);
        AssertInt(Enemy.Ai126StatueStyleCount).IsEqual(83);
        AssertInt(Enemy.Ai126StatueStyleExcludeMin).IsEqual(43);
        AssertInt(Enemy.Ai126StatueStyleExcludeMax).IsEqual(49);
        AssertInt(Enemy.Ai126JumpPeriodTicks).IsEqual(20);
        AssertFloat(Enemy.Ai126JumpBaseVelocityPx).IsEqual(-9.01f);
        AssertFloat(Enemy.Ai126JumpBottomDivisorPx).IsEqual(40f);
        AssertFloat(Enemy.Ai126JumpMaxBonusPx).IsEqual(10f);
        AssertFloat(Enemy.Ai126JumpHorizontalBasePx).IsEqual(4f);
        AssertFloat(Enemy.Ai126JumpHorizontalDivisorPx).IsEqual(50f);
        AssertFloat(Enemy.Ai126JumpHorizontalMaxBonusPx).IsEqual(12f);
        AssertFloat(Enemy.Ai126SmashVelocityPx).IsEqual(16f);
        AssertFloat(Enemy.Ai126PastTargetDamp).IsEqual(0.96f);
        AssertFloat(Enemy.Ai126OverlapDamp).IsEqual(0.75f);
        AssertInt(Enemy.Ai126LaughCooldownTicks).IsEqual(300);
        AssertInt(Enemy.Ai126LaughActiveThreshold).IsEqual(200);

        // CanAnyPlayerSeeThisTile: 1920x1200 view + 32 px padding around the tile.
        AssertBool(Enemy.Ai126CanAnyPlayerSeeThisTile(75, 20, 1200f, 300f)).IsTrue();
        AssertBool(Enemy.Ai126CanAnyPlayerSeeThisTile(75, 20, 0f, 300f)).IsFalse();
        AssertBool(Enemy.Ai126CanAnyPlayerSeeThisTile(75, 20, 1200f, 956f)).IsTrue();
        AssertBool(Enemy.Ai126CanAnyPlayerSeeThisTile(75, 20, 1200f, 957f)).IsFalse();

        var solid = new HashSet<(int, int)>();
        var active = new HashSet<(int, int)>();
        foreach (var cell in new[]
                 {
                     (10, 20), (11, 20),
                 })
        {
            solid.Add(cell);
            active.Add(cell);
        }
        AssertBool(Enemy.Ai126IsThisAGoodPlaceForAStatueMimic(10, 20,
            (x, y) => solid.Contains((x, y)),
            (x, y) => active.Contains((x, y)))).IsTrue();
        AssertBool(Enemy.Ai126IsThisAGoodPlaceForAStatueMimic(9, 20,
            (x, y) => solid.Contains((x, y)),
            (x, y) => active.Contains((x, y)))).IsFalse();
        active.Add((10, 18));
        AssertBool(Enemy.Ai126IsThisAGoodPlaceForAStatueMimic(10, 20,
            (x, y) => solid.Contains((x, y)),
            (x, y) => active.Contains((x, y)))).IsFalse();
        active.Remove((10, 18));
        active.Add((11, 17));
        AssertBool(Enemy.Ai126IsThisAGoodPlaceForAStatueMimic(10, 20,
            (x, y) => solid.Contains((x, y)),
            (x, y) => active.Contains((x, y)))).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126DisguiseRollEmergeThresholdAndTimeLeftMatchVanilla()
    {
        var tiles = new Tiles();
        tiles.AddGroundRow(20, -100, 300);
        var events = new Enemy.Ai126Events();
        var rng = new Scripted(43, 49, 7);
        var state = Enemy.InitialAi126State(100f, 100f, direction: -1);
        AssertBool(state.Immortal).IsTrue();
        AssertBool(state.DontTakeDamage).IsTrue();
        AssertInt(state.TimeLeft).IsEqual(60);
        AssertFloat(state.Ai0).IsEqual(0f);

        state = Enemy.StepAi126State(state, Ctx(px: 1000f, py: 100f, canHit: false),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(state.Ai1).IsEqual(7f);
        AssertFloat(state.LocalAi1).IsEqual(1f);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertInt(state.TimeLeft).IsEqual(60);
        AssertInt(state.Direction).IsEqual(-1);
        AssertBool(state.Immortal).IsTrue();
        AssertBool(state.DontTakeDamage).IsTrue();
        AssertInt(rng.Log.Count).IsEqual(3);
        AssertString(rng.Log[0]).IsEqual("I(0,83)");
        AssertString(rng.Log[2]).IsEqual("I(0,83)");
        AssertBool(events.NetUpdate).IsTrue();

        state = Enemy.StepAi126State(state, Ctx(px: 1000f, py: 100f, canHit: false),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertInt(rng.Log.Count).IsEqual(3);
        AssertFloat(state.LocalAi0).IsEqual(2f);
        AssertFloat(state.Ai1).IsEqual(7f);
        AssertBool(events.NetUpdate).IsFalse();

        // Distance must be strictly < 96 px and Collision.CanHit must pass.
        var boundary = Hidden(100f, 100f);
        boundary.LocalAi0 = 1f;
        boundary = Enemy.StepAi126State(boundary,
            Ctx(px: 196f, py: 100f, canHit: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(boundary.Ai0).IsEqual(0f);
        AssertBool(events.Emerged).IsFalse();

        var blocked = Hidden(100f, 100f);
        blocked.LocalAi0 = 1f;
        blocked = Enemy.StepAi126State(blocked,
            Ctx(px: 150f, py: 100f, canHit: false), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(blocked.Ai0).IsEqual(0f);
        AssertBool(events.Emerged).IsFalse();

        var emerge = Hidden(100f, 100f, direction: -1);
        emerge.LocalAi0 = 1f;
        emerge = Enemy.StepAi126State(emerge,
            Ctx(px: 195.9f, py: 100f, canHit: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(emerge.Ai0).IsEqual(1f);
        AssertBool(events.Emerged).IsTrue();
        AssertBool(events.NetUpdate).IsTrue();
        AssertBool(emerge.Immortal).IsTrue();
        AssertBool(emerge.DontTakeDamage).IsTrue();
        AssertInt(emerge.TimeLeft).IsEqual(60);
        AssertInt(emerge.Direction).IsEqual(-1);

        // Dead player never triggers the 96 px emergence branch.
        var deadTarget = Hidden(100f, 100f);
        deadTarget.LocalAi0 = 1f;
        deadTarget = Enemy.StepAi126State(deadTarget,
            Ctx(px: 110f, py: 100f, dead: true, canHit: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(deadTarget.Ai0).IsEqual(0f);
        AssertBool(events.Emerged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126TeleportSearchVisibilityScanAndCloserRuleMatchVanilla()
    {
        var tiles = new Tiles();
        tiles.AddGroundRow(20, -100, 300);
        var events = new Enemy.Ai126Events();
        var rng = new Scripted(62, 18);

        // Hidden on floor at (1200, 301), unobserved by player at (0, 300).
        var state = Hidden(1200f, 301f, direction: 1);
        state.LocalAi0 = 9f;
        state = Enemy.StepAi126State(state, Ctx(px: 0f, py: 300f, canHit: false),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(state.LocalAi0).IsEqual(0f);
        AssertBool(events.Teleported).IsTrue();
        AssertBool(events.NetUpdate).IsTrue();
        AssertFloat(state.CenterXPx).IsEqualApprox(1008f, 0.0001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(301f, 0.0001f);
        AssertInt(state.Direction).IsEqual(-1);
        AssertInt(rng.Log.Count).IsEqual(2);
        AssertString(rng.Log[0]).IsEqual("I(60,75)");
        AssertString(rng.Log[1]).IsEqual("I(-18,56)");

        // 9th tick does not attempt teleport then the 10th resets and searches.
        var timerTiles = new Tiles();
        timerTiles.AddGroundRow(20, -100, 300);
        var noRng = new Scripted();
        var timerState = Hidden(1200f, 301f);
        for (int i = 0; i < 9; i++)
        {
            timerState = Enemy.StepAi126State(timerState,
                Ctx(px: 0f, py: 300f, canHit: false), timerTiles.IsSolid,
                timerTiles.IsActive, noRng.NextInt, events);
        }
        AssertBool(events.Teleported).IsFalse();
        AssertFloat(timerState.LocalAi0).IsEqual(9f);
        AssertInt(noRng.Log.Count).IsEqual(0);

        // Current statue tile observed by the player blocks the whole search.
        var visibleRng = new Scripted();
        var visible = Hidden(1200f, 301f);
        visible.LocalAi0 = 9f;
        visible = Enemy.StepAi126State(visible,
            Ctx(px: 1200f, py: 300f, canHit: false), tiles.IsSolid,
            tiles.IsActive, visibleRng.NextInt, events);
        AssertBool(events.Teleported).IsFalse();
        AssertInt(visibleRng.Log.Count).IsEqual(0);
        AssertFloat(visible.CenterXPx).IsEqual(1200f);

        // First candidate is blocked by an active tile in the required 3 air rows;
        // the second candidate is valid and relocates to tile x=63 boundary.
        var blocked = new Tiles();
        blocked.AddGroundRow(20, -100, 300);
        blocked.AddActive(62, 18);
        var blockRng = new Scripted(62, 18, 63, 18);
        var second = Hidden(1200f, 301f);
        second.LocalAi0 = 9f;
        second = Enemy.StepAi126State(second,
            Ctx(px: 0f, py: 300f, canHit: false), blocked.IsSolid,
            blocked.IsActive, blockRng.NextInt, events);
        AssertBool(events.Teleported).IsTrue();
        AssertFloat(second.CenterXPx).IsEqualApprox(1024f, 0.0001f);
        AssertFloat(second.CenterYPx).IsEqualApprox(301f, 0.0001f);
        AssertInt(blockRng.Log.Count).IsEqual(4);

        // Candidate at the same distance as the current top-left is rejected.
        var equalRng = new Scripted(62, 18);
        var equal = Hidden(1008f, 301f);
        equal.LocalAi0 = 9f;
        equal = Enemy.StepAi126State(equal,
            Ctx(px: 0f, py: 300f, canHit: false), tiles.IsSolid,
            tiles.IsActive, equalRng.NextInt, events);
        AssertBool(events.Teleported).IsFalse();
        AssertFloat(equal.CenterXPx).IsEqual(1008f);
        AssertFloat(equal.CenterYPx).IsEqual(301f);

        // No solid floor within the 10-row downward scan finds no placement.
        var airTiles = new Tiles();
        var airRng = new Scripted(62, 18);
        var air = Hidden(1200f, 301f);
        air.LocalAi0 = 9f;
        air = Enemy.StepAi126State(air,
            Ctx(px: 0f, py: 300f, canHit: false), airTiles.IsSolid,
            airTiles.IsActive, airRng.NextInt, events);
        AssertBool(events.Teleported).IsFalse();
        AssertFloat(air.CenterXPx).IsEqual(1200f);
        AssertInt(airRng.Log.Count).IsGreaterEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126EmergedScareJumpRatesAndDeadTargetLaughMatchVanilla()
    {
        var tiles = new Tiles();
        var events = new Enemy.Ai126Events();
        var rng = new Scripted();

        var scare = Emerged(100f, 100f, vy: -1f);
        scare.LocalAi2 = 0f;
        scare.LocalAi0 = 0f;
        scare = Enemy.StepAi126State(scare,
            Ctx(px: 1000f, py: 100f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertBool(events.PlayScareSound).IsTrue();
        AssertBool(scare.Immortal).IsFalse();
        AssertBool(scare.DontTakeDamage).IsFalse();
        AssertFloat(scare.LocalAi2).IsEqual(1f);
        AssertBool(scare.NoTileCollide).IsTrue();
        AssertFloat(scare.CenterYPx).IsEqualApprox(99f, 0.0001f);
        scare = Enemy.StepAi126State(scare,
            Ctx(px: 1000f, py: 100f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertBool(events.PlayScareSound).IsFalse();

        // Grounded ai2==20 plays the jump cue, zeroes vx, decrements to 19 and waits.
        var cue = Emerged(100f, 301f, vx: 3f);
        cue.Ai2 = 20f;
        cue = Enemy.StepAi126State(cue,
            Ctx(px: 300f, py: 301f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertBool(events.PlayJumpSound).IsTrue();
        AssertFloat(cue.VelocityXPx).IsEqual(0f);
        AssertFloat(cue.Ai2).IsEqual(19f);
        AssertFloat(cue.CenterXPx).IsEqual(100f);
        AssertFloat(cue.CenterYPx).IsEqual(301f);
        AssertBool(events.NetUpdate).IsFalse();

        // Grounded countdown ai2 0 -> -1 launches a jump: same-floor player,
        // 200 px horizontal delta -> vx = 4 + 200/50 = 8, vy = -9.01.
        var jump = Emerged(100f, 301f);
        jump.Ai2 = 0f;
        jump = Enemy.StepAi126State(jump,
            Ctx(px: 300f, py: 301f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertInt(jump.Direction).IsEqual(1);
        AssertFloat(jump.Ai2).IsEqual(20f);
        AssertBool(jump.NoTileCollide).IsTrue();
        AssertFloat(jump.VelocityXPx).IsEqualApprox(8f, 0.0001f);
        AssertFloat(jump.VelocityYPx).IsEqualApprox(-9.01f, 0.0001f);
        AssertFloat(jump.CenterXPx).IsEqualApprox(108f, 0.0001f);
        AssertFloat(jump.CenterYPx).IsEqualApprox(291.99f, 0.0001f);
        AssertBool(events.NetUpdate).IsTrue();

        // Jump bonus clamps: vertical bonus 10, horizontal bonus 12.
        var clamp = Emerged(0f, 1000f);
        clamp.Ai2 = 0f;
        clamp = Enemy.StepAi126State(clamp,
            Ctx(px: 1000f, py: 0f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertInt(clamp.Direction).IsEqual(1);
        AssertFloat(clamp.VelocityXPx).IsEqual(16f);
        AssertFloat(clamp.VelocityYPx).IsEqualApprox(-19.01f, 0.0001f);

        // Dead player: launch clamp is 0 and TargetClosest(faceTarget=false)
        // keeps direction; no horizontal bonus lost.
        var deadJump = Emerged(0f, 100f, direction: -1);
        deadJump.Ai2 = 0f;
        deadJump.Ai3 = 100f;
        deadJump = Enemy.StepAi126State(deadJump,
            Ctx(px: 100f, py: 100f, dead: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertInt(deadJump.Direction).IsEqual(-1);
        AssertFloat(deadJump.VelocityXPx).IsEqualApprox(-6f, 0.0001f);
        AssertFloat(deadJump.VelocityYPx).IsEqualApprox(-9.01f, 0.0001f);

        // Dead target: laugh once, timer 300 -> 299, flag3 forces 16 px smash.
        var dead = Emerged(100f, 100f, vy: -1f);
        dead.Ai3 = 0f;
        dead = Enemy.StepAi126State(dead,
            Ctx(px: 100f, py: 1000f, dead: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertBool(events.PlayLaughSound).IsTrue();
        AssertFloat(dead.Ai3).IsEqual(299f);
        AssertFloat(dead.VelocityYPx).IsEqual(16f);
        AssertFloat(dead.VelocityXPx).IsEqual(0f);
        AssertBool(dead.NoTileCollide).IsTrue();
        AssertFloat(dead.CenterYPx).IsEqualApprox(116f, 0.0001f);
        var deadSecond = Enemy.StepAi126State(dead,
            Ctx(px: 100f, py: 1000f, dead: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertBool(events.PlayLaughSound).IsFalse();
        AssertFloat(deadSecond.Ai3).IsEqual(298f);

        // Living player decrements ai3 and dead<=200 does not decrement further.
        var aliveDecay = Emerged(100f, 100f, vy: -1f);
        aliveDecay.Ai3 = 5f;
        aliveDecay = Enemy.StepAi126State(aliveDecay,
            Ctx(px: 1000f, py: 100f), tiles.IsSolid, tiles.IsActive,
            rng.NextInt, events);
        AssertFloat(aliveDecay.Ai3).IsEqual(4f);
        var deadStuck = Emerged(100f, 100f, vy: -1f);
        deadStuck.Ai3 = 201f;
        deadStuck = Enemy.StepAi126State(deadStuck,
            Ctx(px: 1000f, py: 100f, dead: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(deadStuck.Ai3).IsEqual(200f);
        deadStuck = Enemy.StepAi126State(deadStuck,
            Ctx(px: 1000f, py: 100f, dead: true), tiles.IsSolid,
            tiles.IsActive, rng.NextInt, events);
        AssertFloat(deadStuck.Ai3).IsEqual(200f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126DampingSmashGravityAndNoTileCollideMatchVanilla()
    {
        var tiles = new Tiles();
        var events = new Enemy.Ai126Events();
        var rng = new Scripted();

        // Passing the target in facing direction damps both velocity components.
        var damp = Emerged(200f, 100f, vx: 10f, vy: -5f);
        damp = Enemy.StepAi126State(damp, Ctx(px: 100f, py: 100f),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(damp.VelocityXPx).IsEqualApprox(9.6f, 0.0001f);
        AssertFloat(damp.VelocityYPx).IsEqualApprox(-4.8f, 0.0001f);
        AssertFloat(damp.CenterXPx).IsEqualApprox(209.6f, 0.0001f);
        AssertFloat(damp.CenterYPx).IsEqualApprox(95.2f, 0.0001f);

        // Moving toward the target (not past it) does not damp.
        var toward = Emerged(50f, 100f, vx: 10f, vy: -5f);
        toward = Enemy.StepAi126State(toward, Ctx(px: 100f, py: 100f),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(toward.VelocityXPx).IsEqual(10f);
        AssertFloat(toward.VelocityYPx).IsEqual(-5f);

        // Horizontal overlap above the player: damp 0.75 then smash down at 16.
        var smash = Emerged(100f, 100f, vx: 8f, vy: -6f);
        smash = Enemy.StepAi126State(smash, Ctx(px: 100f, py: 300f),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(smash.VelocityXPx).IsEqualApprox(6f, 0.0001f);
        AssertFloat(smash.VelocityYPx).IsEqual(16f);
        AssertBool(smash.NoTileCollide).IsTrue();
        AssertFloat(smash.CenterXPx).IsEqualApprox(106f, 0.0001f);
        AssertFloat(smash.CenterYPx).IsEqualApprox(116f, 0.0001f);

        // Rising through a ceiling while noTileCollide: gravity is not applied
        // during ascent and solid tiles are ignored.
        var ceilingTiles = new Tiles();
        for (int x = 0; x <= 30; x++)
            ceilingTiles.AddSolid(x, 5);
        var rising = Emerged(200f, 150f, vy: -80f);
        rising = Enemy.StepAi126State(rising, Ctx(px: 500f, py: 1000f),
            ceilingTiles.IsSolid, ceilingTiles.IsActive, rng.NextInt, events);
        AssertBool(rising.NoTileCollide).IsTrue();
        AssertFloat(rising.VelocityYPx).IsEqual(-80f);
        AssertFloat(rising.CenterYPx).IsEqualApprox(70f, 0.0001f);

        // Falling inside/near solid: SolidCollision true leaves noTileCollide true.
        var insideSolid = new Tiles();
        for (int x = 10; x <= 15; x++)
            for (int y = 5; y <= 8; y++)
                insideSolid.AddSolid(x, y);
        var trapped = Emerged(200f, 110f, vy: 1f);
        trapped.NoTileCollide = true;
        trapped = Enemy.StepAi126State(trapped, Ctx(px: 1000f, py: 1000f),
            insideSolid.IsSolid, insideSolid.IsActive, rng.NextInt, events);
        AssertBool(trapped.NoTileCollide).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai126TileCollisionLandingWallSnapAndGroundedCueMatchVanilla()
    {
        var tiles = new Tiles();
        tiles.AddGroundRow(20, -100, 300);
        var events = new Enemy.Ai126Events();
        var rng = new Scripted();

        // Falling onto floor row 20 (top y=320): gravity +0.3 then snap to bottom.
        var fall = Emerged(200f, 298f, vy: 10f);
        fall.Ai2 = 10f;
        fall = Enemy.StepAi126State(fall, Ctx(px: 500f, py: 1000f),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertFloat(fall.VelocityYPx).IsEqual(0f);
        AssertFloat(fall.CenterYPx).IsEqualApprox(301f, 0.0001f);
        AssertFloat(fall.CenterXPx).IsEqual(200f);

        // Next grounded tick plays the landing/jump cue when ai2==20.
        fall.Ai2 = 20f;
        fall = Enemy.StepAi126State(fall, Ctx(px: 500f, py: 1000f),
            tiles.IsSolid, tiles.IsActive, rng.NextInt, events);
        AssertBool(events.PlayJumpSound).IsTrue();
        AssertFloat(fall.Ai2).IsEqual(19f);
        AssertFloat(fall.VelocityYPx).IsEqual(0f);

        // Horizontal wall collision while falling: snap to wall left (tile 14 x=224).
        var wallTiles = new Tiles();
        for (int y = 0; y <= 20; y++)
            wallTiles.AddSolid(14, y);
        var wall = Emerged(200f, 100f, vx: 12f, vy: 5f, direction: -1);
        wall = Enemy.StepAi126State(wall, Ctx(px: 0f, py: 1000f),
            wallTiles.IsSolid, wallTiles.IsActive, rng.NextInt, events);
        AssertFloat(wall.VelocityXPx).IsEqual(0f);
        AssertFloat(wall.CenterXPx).IsEqualApprox(209.9999f, 0.001f);
        AssertFloat(wall.VelocityYPx).IsEqualApprox(5.3f, 0.0001f);
        AssertFloat(wall.CenterYPx).IsEqualApprox(105.3f, 0.0001f);
        AssertBool(wall.NoTileCollide).IsFalse();

        // Falling with mimic head below player feet triggers solid-collision
        // jump (flag2) plus jump sound.
        var belowTiles = new Tiles();
        for (int x = 0; x <= 40; x++)
            belowTiles.AddSolid(x, 20);
        // Put solid overlapping mimic's 28x38 box while Top.Y > player.Bottom.Y.
        for (int y = 18; y <= 19; y++)
            for (int x = 11; x <= 14; x++)
                belowTiles.AddSolid(x, y);
        var hitFloor = Emerged(200f, 301f, vy: 1f);
        hitFloor.Ai2 = 10f;
        hitFloor = Enemy.StepAi126State(hitFloor, Ctx(px: 500f, py: 0f),
            belowTiles.IsSolid, belowTiles.IsActive, rng.NextInt, events);
        AssertBool(events.PlayJumpSound).IsTrue();
        AssertFloat(hitFloor.Ai2).IsEqual(10f);
        AssertFloat(hitFloor.VelocityYPx).IsLess(-9f);
    }
}
