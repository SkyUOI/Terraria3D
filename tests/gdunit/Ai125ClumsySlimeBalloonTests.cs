using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI125-CLUMSY-SLIME-BALLOON: pure vanilla AI_125 Clumsy Balloon Slime
/// wind acceleration, ahead column scan, target-approach vertical follow and
/// wet/collision pop rules.
/// </summary>
[TestSuite]
public partial class Ai125ClumsySlimeBalloonTests
{
    private static Enemy.Ai125Context Ctx(bool target = false, float px = 0f,
        float py = 0f, float wind = 0f, bool canHit = false, bool wet = false,
        bool collideX = false, bool collideY = false, float oldVx = 0f,
        float oldVy = 0f) =>
        new()
        {
            TargetValid = target,
            PlayerCenterXPx = px,
            PlayerCenterYPx = py,
            WindSpeedTarget = wind,
            CanHit = canHit,
            SelfWet = wet,
            CollideX = collideX,
            CollideY = collideY,
            OldVelocityXPx = oldVx,
            OldVelocityYPx = oldVy,
        };

    private static Enemy.Ai125State State(float cx = 100f, float cy = 100f,
        float vx = 0f, float vy = 0f, int direction = 1,
        bool localStarted = true)
    {
        var state = Enemy.InitialAi125State(cx, cy, direction);
        state.VelocityXPx = vx;
        state.VelocityYPx = vy;
        state.LocalAi0 = localStarted ? 1f : 0f;
        return state;
    }

    private static readonly Func<int, int, bool> NoTiles = (_, _) => false;

    [TestCase]
    [RequireGodotRuntime]
    public void Ai125ConstantsAndFirstTickTargetingMatchVanilla()
    {
        AssertFloat(Enemy.Ai125Pixel).IsEqual(0.03125f);
        AssertFloat(Enemy.Ai125WidthPx).IsEqual(20f);
        AssertFloat(Enemy.Ai125HeightPx).IsEqual(20f);
        AssertFloat(Enemy.Ai125PlayerWidthPx).IsEqual(20f);
        AssertFloat(Enemy.Ai125PlayerHeightPx).IsEqual(42f);
        AssertFloat(Enemy.Ai125HorizontalBaseSpeed).IsEqual(3f);
        AssertFloat(Enemy.Ai125HorizontalWindScale).IsEqual(2f);
        AssertFloat(Enemy.Ai125HorizontalAccel).IsEqual(0.04f);
        AssertFloat(Enemy.Ai125HorizontalCounterFast).IsEqual(0.15f);
        AssertFloat(Enemy.Ai125HorizontalCounterSlow).IsEqual(0.1f);
        AssertFloat(Enemy.Ai125AheadBaseRows).IsEqual(8f);
        AssertFloat(Enemy.Ai125AheadNearBaseRows).IsEqual(5f);
        AssertFloat(Enemy.Ai125PlayerApproachRangePx).IsEqual(400f);
        AssertFloat(Enemy.Ai125ApproachMaxSpeed).IsEqual(2f);
        AssertFloat(Enemy.Ai125ApproachAccel).IsEqual(0.035f);
        AssertFloat(Enemy.Ai125ClearDownAccel).IsEqual(0.05f);
        AssertFloat(Enemy.Ai125BlockedUpAccel).IsEqual(0.1f);
        AssertFloat(Enemy.Ai125NearBlockUpAccel).IsEqual(0.2f);
        AssertFloat(Enemy.Ai125MinVY).IsEqual(-4f);
        AssertFloat(Enemy.Ai125MaxVY).IsEqual(2f);
        AssertFloat(Enemy.Ai125PopPushPx).IsEqual(8f);
        AssertFloat(Enemy.Ai125PopBounceX).IsEqual(2f);
        AssertFloat(Enemy.Ai125RotationScale).IsEqual(0.05f);
        AssertFloat(Enemy.Ai125HeightQuarterPx).IsEqual(5f);
        AssertFloat(Enemy.Ai125PlayerQuarterHeightPx).IsEqual(10.5f);
        AssertInt(Enemy.Ai125TransformedNpcId).IsEqual(680);
        AssertString(Enemy.Ai125TransformedTypeId).IsEqual("TownSlimePurple");
        AssertFloat(Enemy.Ai125TransformDropPx).IsEqual(48f);

        var events = new Enemy.Ai125Events();
        var initial = Enemy.InitialAi125State(100f, 100f);
        AssertInt(initial.Direction).IsEqual(1);
        AssertInt(initial.SpriteDirection).IsEqual(1);
        AssertFloat(initial.LocalAi0).IsEqual(0f);
        AssertBool(initial.AheadClear).IsTrue();

        // First tick targets a live player once (so target to the left -> -1) and
        // still runs the rest of the same AI tick (0.04 accel, +0.05 clear down).
        var first = Enemy.StepAi125State(initial,
            Ctx(target: true, px: 50f, py: 700f), NoTiles, NoTiles, events);
        AssertFloat(first.LocalAi0).IsEqual(1f);
        AssertInt(first.Direction).IsEqual(-1);
        AssertInt(first.SpriteDirection).IsEqual(-1);
        AssertBool(events.NetUpdate).IsTrue();
        AssertFloat(first.Rotation).IsEqual(0f);
        AssertFloat(first.VelocityXPx).IsEqualApprox(-0.04f, 0.00001f);
        AssertFloat(first.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);
        AssertFloat(first.CenterXPx).IsEqualApprox(99.96f, 0.0001f);
        AssertFloat(first.CenterYPx).IsEqualApprox(100.05f, 0.0001f);

        var noTarget = Enemy.StepAi125State(
            Enemy.InitialAi125State(100f, 100f), Ctx(), NoTiles, NoTiles, events);
        AssertFloat(noTarget.LocalAi0).IsEqual(1f);
        AssertInt(noTarget.Direction).IsEqual(1);
        AssertBool(events.NetUpdate).IsTrue();
        AssertFloat(noTarget.VelocityXPx).IsEqualApprox(0.04f, 0.00001f);
        AssertFloat(noTarget.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai125HorizontalWindSpeedCorrectionAndRotationMatchVanilla()
    {
        var events = new Enemy.Ai125Events();

        // Settled same-sign speed below cap accelerates 0.04; rotation uses
        // pre-acceleration velocity * 0.05.
        var accel = State(vx: 2.9f, cy: 110.5f);
        accel = Enemy.StepAi125State(accel, Ctx(), NoTiles, NoTiles, events);
        AssertFloat(accel.Rotation).IsEqualApprox(0.145f, 0.00001f);
        AssertFloat(accel.VelocityXPx).IsEqualApprox(2.94f, 0.00001f);
        AssertFloat(accel.CenterXPx).IsEqualApprox(102.94f, 0.0001f);
        AssertFloat(accel.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);
        AssertFloat(accel.CenterYPx).IsEqualApprox(110.55f, 0.0001f);

        // Speed cap 3 + |wind|*2 = 8 with wind 2.5; overshoot clamps to cap.
        var windCap = State(vx: 7.98f);
        windCap = Enemy.StepAi125State(windCap,
            Ctx(wind: 2.5f), NoTiles, NoTiles, events);
        AssertFloat(windCap.VelocityXPx).IsEqual(8f);
        AssertFloat(windCap.Rotation).IsEqualApprox(0.399f, 0.00001f);

        // Same-sign speed already beyond cap is not clamped (vanilla condition).
        var beyond = State(vx: 4f);
        beyond = Enemy.StepAi125State(beyond, Ctx(wind: 0f),
            NoTiles, NoTiles, events);
        AssertFloat(beyond.VelocityXPx).IsEqual(4f);

        // Opposite sign: +0.04 then +0.10 when <= cap, +0.15 when still > cap.
        var slowCross = State(vx: -0.5f);
        slowCross = Enemy.StepAi125State(slowCross, Ctx(wind: 0f),
            NoTiles, NoTiles, events);
        AssertFloat(slowCross.VelocityXPx).IsEqualApprox(-0.36f, 0.00001f);

        var fastCross = State(vx: -3.5f);
        fastCross = Enemy.StepAi125State(fastCross, Ctx(wind: 0f),
            NoTiles, NoTiles, events);
        AssertFloat(fastCross.VelocityXPx).IsEqualApprox(-3.31f, 0.00001f);

        // Negative direction mirrors the acceleration and cap.
        var negative = State(vx: 0f, direction: -1);
        negative = Enemy.StepAi125State(negative, Ctx(wind: 2f),
            NoTiles, NoTiles, events);
        AssertFloat(negative.VelocityXPx).IsEqualApprox(-0.04f, 0.00001f);
        AssertInt(negative.SpriteDirection).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai125AheadColumnScanAndNoLosVerticalRulesMatchVanilla()
    {
        var events = new Enemy.Ai125Events();
        // Center 100 -> ahead tile X = (int)100/16 + 1 = 7;
        // bottom row = (int)(100+10)/16 = 6.
        var clear = State();
        clear = Enemy.StepAi125State(clear, Ctx(), NoTiles, NoTiles, events);
        AssertBool(clear.AheadClear).IsTrue();
        AssertBool(clear.AheadNearObstacle).IsFalse();
        AssertFloat(clear.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);

        // Obstacle on row 10 (within 5 rows below starting row 6) sets near flag
        // and applies -0.1 -0.2 = -0.3.
        var near = State();
        near = Enemy.StepAi125State(near, Ctx(),
            (x, y) => x == 7 && y == 10, NoTiles, events);
        AssertBool(near.AheadClear).IsFalse();
        AssertBool(near.AheadNearObstacle).IsTrue();
        AssertFloat(near.VelocityYPx).IsEqualApprox(-0.3f, 0.00001f);

        // Row 12 is beyond 5-row near window but inside 8-row scan: -0.1 only.
        var far = State();
        far = Enemy.StepAi125State(far, Ctx(),
            (x, y) => x == 7 && y == 12, NoTiles, events);
        AssertBool(far.AheadClear).IsFalse();
        AssertBool(far.AheadNearObstacle).IsFalse();
        AssertFloat(far.VelocityYPx).IsEqualApprox(-0.1f, 0.00001f);

        // Row 14 is outside rows 6..13 completely.
        var outside = State();
        outside = Enemy.StepAi125State(outside, Ctx(),
            (x, y) => x == 7 && y == 14, NoTiles, events);
        AssertBool(outside.AheadClear).IsTrue();
        AssertFloat(outside.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);

        // Liquid also blocks the column and marks near obstacles.
        var liquid = State();
        liquid = Enemy.StepAi125State(liquid, Ctx(), NoTiles,
            (x, y) => x == 7 && y == 8, events);
        AssertBool(liquid.AheadClear).IsFalse();
        AssertBool(liquid.AheadNearObstacle).IsTrue();
        AssertFloat(liquid.VelocityYPx).IsEqualApprox(-0.3f, 0.00001f);

        // Target above by 30 px with matching facing adds num2 = (int)-30 / -16 = 1:
        // scan rows 6..14 and near threshold 5+1=6 => row 11 counts as near.
        var extended = State();
        extended = Enemy.StepAi125State(extended,
            Ctx(target: true, px: 150f, py: 80f),
            (x, y) => x == 7 && y == 11, NoTiles, events);
        AssertBool(extended.AheadNearObstacle).IsTrue();
        AssertFloat(extended.VelocityYPx).IsEqualApprox(-0.3f, 0.00001f);

        // Facing away from the target zeroes num2: row 11 is no longer near.
        var away = State();
        away = Enemy.StepAi125State(away,
            Ctx(target: true, px: 50f, py: 80f),
            (x, y) => x == 7 && y == 11, NoTiles, events);
        AssertBool(away.AheadNearObstacle).IsFalse();
        AssertFloat(away.VelocityYPx).IsEqualApprox(-0.1f, 0.00001f);

        // Vertical clamp [-4, 2].
        var low = State(vy: -3.9f);
        low = Enemy.StepAi125State(low, Ctx(),
            (x, y) => x == 7 && y == 10, NoTiles, events);
        AssertFloat(low.VelocityYPx).IsEqual(-4f);
        var high = State(vy: 1.99f);
        high = Enemy.StepAi125State(high, Ctx(), NoTiles, NoTiles, events);
        AssertFloat(high.VelocityYPx).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai125NearTargetVerticalApproachAndRangeBoundaryMatchVanilla()
    {
        var events = new Enemy.Ai125Events();

        // Player center (300,100): zero=(200,-10), len~200 <400, CanHit true.
        // mimicQuarter = 100+5 = 105 > playerQuarter = 100-21+10.5 = 89.5.
        var towardUp = State();
        towardUp = Enemy.StepAi125State(towardUp,
            Ctx(target: true, px: 300f, py: 100f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(towardUp.VelocityYPx).IsEqualApprox(-0.035f, 0.00001f);
        AssertFloat(towardUp.CenterYPx).IsEqualApprox(99.965f, 0.0001f);

        // Crossing zero doubles the 0.035 nudge: 0.04 -> 0.005 -> -0.03.
        var crossDownZero = State(vy: 0.04f);
        crossDownZero = Enemy.StepAi125State(crossDownZero,
            Ctx(target: true, px: 300f, py: 100f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(crossDownZero.VelocityYPx).IsEqualApprox(-0.03f, 0.00001f);

        // Player center (300,300): mimicQuarter 105 < playerQuarter 289.5;
        // -0.04 -> -0.005 -> +0.03.
        var towardDown = State(vy: -0.04f);
        towardDown = Enemy.StepAi125State(towardDown,
            Ctx(target: true, px: 300f, py: 300f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(towardDown.VelocityYPx).IsEqualApprox(0.03f, 0.00001f);

        // Guard: already at/beyond the +/-2 approach speed in that direction.
        var upGuard = State(vy: -2.5f);
        upGuard = Enemy.StepAi125State(upGuard,
            Ctx(target: true, px: 300f, py: 100f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(upGuard.VelocityYPx).IsEqual(-2.5f);
        var downGuard = State(vy: 2.5f);
        downGuard = Enemy.StepAi125State(downGuard,
            Ctx(target: true, px: 300f, py: 300f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(downGuard.VelocityYPx).IsEqual(2.5f);

        // Distance must be strictly < 400 px: zero=(400,0) uses no-LOS clear rule.
        var atRange = State();
        atRange = Enemy.StepAi125State(atRange,
            Ctx(target: true, px: 500f, py: 110f, canHit: true),
            NoTiles, NoTiles, events);
        AssertFloat(atRange.VelocityYPx).IsEqualApprox(0.05f, 0.00001f);

        // No line of sight near target uses the ahead obstacle rules.
        var noLos = State();
        noLos = Enemy.StepAi125State(noLos,
            Ctx(target: true, px: 300f, py: 100f, canHit: false),
            (x, y) => x == 7 && y == 12, NoTiles, events);
        AssertFloat(noLos.VelocityYPx).IsEqualApprox(-0.1f, 0.00001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai125PopBranchesShiftFlipBounceAndCollideYMatchVanilla()
    {
        var events = new Enemy.Ai125Events();

        // Wet pop: oldVx=3, direction=1 => num3=3+8=11; center-=11,
        // direction=-1, vx=-2, rotation uses pre-pop vx=5 => 0.25.
        var wet = State(vx: 5f, vy: -1f);
        wet = Enemy.StepAi125State(wet,
            Ctx(wet: true, oldVx: 3f, oldVy: -1f),
            NoTiles, NoTiles, events);
        AssertBool(wet.Popped).IsTrue();
        AssertBool(events.Popped).IsTrue();
        AssertBool(events.NetUpdate).IsTrue();
        AssertFloat(wet.PopShiftXPx).IsEqual(11f);
        AssertFloat(wet.CenterXPx).IsEqual(89f);
        AssertFloat(wet.CenterYPx).IsEqual(100f);
        AssertInt(wet.Direction).IsEqual(-1);
        AssertFloat(wet.VelocityXPx).IsEqual(-2f);
        AssertFloat(wet.Rotation).IsEqualApprox(0.25f, 0.00001f);

        // Horizontal collision pop: oldVx=-4 => num3=-4+8=4.
        var collideX = State(vx: 2f);
        collideX = Enemy.StepAi125State(collideX,
            Ctx(collideX: true, oldVx: -4f, oldVy: 0f),
            NoTiles, NoTiles, events);
        AssertBool(collideX.Popped).IsTrue();
        AssertFloat(collideX.PopShiftXPx).IsEqual(4f);
        AssertFloat(collideX.CenterXPx).IsEqual(96f);
        AssertInt(collideX.Direction).IsEqual(-1);
        AssertFloat(collideX.VelocityXPx).IsEqual(-2f);

        // Vertical collision while rising (oldVelocity.Y < 0) also pops.
        var collideYUp = State(vx: 0f);
        collideYUp = Enemy.StepAi125State(collideYUp,
            Ctx(collideY: true, oldVx: 0f, oldVy: -2f),
            NoTiles, NoTiles, events);
        AssertBool(collideYUp.Popped).IsTrue();
        AssertFloat(collideYUp.CenterXPx).IsEqual(92f);
        AssertInt(collideYUp.Direction).IsEqual(-1);

        // Vertical collision when not rising does not pop; velocity.Y becomes
        // sign(oldVelocity.Y) = -1 for oldVy==0, then clear-down +0.05 => -0.95.
        var collideYZero = State();
        collideYZero = Enemy.StepAi125State(collideYZero,
            Ctx(collideY: true, oldVx: 0f, oldVy: 0f),
            NoTiles, NoTiles, events);
        AssertBool(collideYZero.Popped).IsFalse();
        AssertFloat(collideYZero.VelocityXPx).IsEqualApprox(0.04f, 0.00001f);
        AssertFloat(collideYZero.VelocityYPx).IsEqualApprox(-0.95f, 0.00001f);

        // oldVy > 0 sets velocity.Y = +1, then +0.05 clear => 1.05.
        var collideYDown = State();
        collideYDown = Enemy.StepAi125State(collideYDown,
            Ctx(collideY: true, oldVx: 0f, oldVy: 3f),
            NoTiles, NoTiles, events);
        AssertBool(collideYDown.Popped).IsFalse();
        AssertFloat(collideYDown.VelocityYPx).IsEqualApprox(1.05f, 0.00001f);
    }
}
