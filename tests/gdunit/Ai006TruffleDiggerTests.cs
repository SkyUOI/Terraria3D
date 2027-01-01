using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-AI104-TRUFFLE-DD2: pure TruffleWormDigger 375 AI_006 steering and
/// DD2AttackerTest 547 AI_104 deactivation (NPC.cs 43151-44226, 34412-34414).
/// </summary>
[TestSuite]
public partial class Ai006TruffleDiggerTests
{
    private static Enemy.Ai006DiggerState State(float vx = 0f, float vy = 0f) =>
        new() { VelocityXPx = vx, VelocityYPx = vy };

    private static Enemy.Ai006DiggerContext Ctx(float dx, float dy,
        bool inside = true, bool far = false) => new()
        {
            TargetValid = true,
            TargetDeltaXPx = dx,
            TargetDeltaYPx = dy,
            InsideSolidOrLiquid = inside,
            NoPlayerWithin1000Px = far,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void TruffleDiggerGridSnapAndInvertedDeltaMatchVanilla()
    {
        // Self (100,100) snaps to 96,96; target (200,132) snaps to 192,128;
        // 375 inverts the delta: (-96, -32).
        var (dx, dy) = Enemy.ResolveAi006TruffleDiggerDelta(100f, 100f,
            200f, 132f);
        AssertFloat(dx).IsEqual(-96f);
        AssertFloat(dy).IsEqual(-32f);
        // Negative values truncate toward zero like vanilla (int)(v / 16f) * 16:
        // self snaps to (0,0), target (-20,-40) to (-16,-32), inverted (16,32).
        var (nx, ny) = Enemy.ResolveAi006TruffleDiggerDelta(10f, 10f,
            -20f, -40f);
        AssertFloat(nx).IsEqual(16f);
        AssertFloat(ny).IsEqual(32f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TruffleDiggerInsideFlag3SteeringMatchesVanilla()
    {
        // From rest, desired horizontal away vector (-160,0) normalizes to
        // (-6,0). absX>absY branch: vx -= .15*1.1 = -.165; speed <3 nudges
        // vy by -.15 (vy 0 takes else branch).
        var first = Enemy.StepAi006TruffleDiggerState(State(),
            Ctx(-160f, 0f, inside: true));
        AssertFloat(first.VelocityXPx).IsEqualApprox(-0.165f, 0.0001f);
        AssertFloat(first.VelocityYPx).IsEqualApprox(-0.15f, 0.0001f);
        AssertFloat(first.Rotation).IsEqualApprox(
            Mathf.Atan2(-0.15f, -0.165f) + Mathf.Pi / 2f, 0.0001f);

        // Next tick same-sign branch (vx/desiredX both negative) steers vx
        // toward -6 by .15 -> -.315; vy steers toward desiredY 0 -> 0.
        var second = Enemy.StepAi006TruffleDiggerState(first,
            Ctx(-160f, 0f, inside: true));
        AssertFloat(second.VelocityXPx).IsEqualApprox(-0.315f, 0.0001f);
        AssertFloat(second.VelocityYPx).IsEqual(0f);

        // Same-sign branch steers both axes by .15: v(1,0), desired (6,3)
        // -> (1.15, .15); abs desiredY 3 not cross threshold.
        var same = Enemy.StepAi006TruffleDiggerState(State(1f, 0f),
            Ctx(160f, 80f, inside: true));
        AssertFloat(same.VelocityXPx).IsEqualApprox(1.15f, 0.0001f);
        AssertFloat(same.VelocityYPx).IsEqualApprox(0.15f, 0.0001f);

        // Cross-axis boost: v(1,1), desired normalized (-6,.5) after scale:
        // raw delta (-160, 13.333) => normalized (-6, 0.5). Same-sign true
        // (vy>0 && desiredY>0). vx 1 > -6 => -.15=.85; vy 1>.5=>-.15=.85;
        // abs(desiredY .5)<1.2 and vx>0 vs desiredX<0 => vy += .3 = 1.15.
        var cross = Enemy.StepAi006TruffleDiggerState(State(1f, 1f),
            Ctx(-160f, 13.333f, inside: true));
        AssertFloat(cross.VelocityXPx).IsEqualApprox(0.85f, 0.0001f);
        AssertFloat(cross.VelocityYPx).IsEqualApprox(1.15f, 0.0001f);

        // Desired larger Y axis: absX<=absY branch steers vy by .165 and
        // nudges vx by .15 while speed < 3.
        var vertical = Enemy.StepAi006TruffleDiggerState(State(),
            Ctx(0f, 160f, inside: true));
        AssertFloat(vertical.VelocityYPx).IsEqualApprox(0.165f, 0.0001f);
        AssertFloat(vertical.VelocityXPx).IsEqualApprox(-0.15f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TruffleDiggerNonFlag3AirBranchMatchesVanilla()
    {
        // Not inside solid/fluid and player within 1000px: gravity .11 caps at
        // 6; when |vx|+|vy| < 2.4, vx moves away from zero by .165.
        var air = Enemy.StepAi006TruffleDiggerState(State(),
            Ctx(100f, 0f, inside: false));
        AssertFloat(air.VelocityYPx).IsEqualApprox(0.11f, 0.0001f);
        AssertFloat(air.VelocityXPx).IsEqualApprox(0.165f, 0.0001f);
        AssertFloat(air.Rotation).IsEqualApprox(
            Mathf.Atan2(0.11f, 0.165f) + Mathf.Pi / 2f, 0.0001f);

        // vy==6 branch steers vx toward desiredX by .15.
        var cap = Enemy.StepAi006TruffleDiggerState(State(0f, 6f),
            Ctx(3f, 0f, inside: false));
        AssertFloat(cap.VelocityYPx).IsEqual(6f);
        AssertFloat(cap.VelocityXPx).IsEqualApprox(0.15f, 0.0001f);

        // vy>4 but not 6: vx damps toward zero by .135.
        var fastFall = Enemy.StepAi006TruffleDiggerState(State(-1f, 5f),
            Ctx(0f, 0f, inside: false));
        AssertFloat(fastFall.VelocityYPx).IsEqualApprox(5.11f, 0.0001f);
        AssertFloat(fastFall.VelocityXPx).IsEqualApprox(-0.865f, 0.0001f);

        // Far player (>1000 px) makes flag3 true; state unchanged if caller
        // passes far + huge vertical delta uses flag3 steering instead.
        var far = Enemy.StepAi006TruffleDiggerState(State(),
            Ctx(0f, 160f, inside: false, far: true));
        AssertFloat(far.VelocityYPx).IsEqualApprox(0.165f, 0.0001f);

        // Invalid target is a no-op.
        var unchanged = Enemy.StepAi006TruffleDiggerState(State(2f, -1f),
            new Enemy.Ai006DiggerContext());
        AssertFloat(unchanged.VelocityXPx).IsEqual(2f);
        AssertFloat(unchanged.VelocityYPx).IsEqual(-1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai104StateDeactivatesOnFirstTick()
    {
        AssertBool(Enemy.StepAi104State(true)).IsFalse();
        AssertBool(Enemy.StepAi104State(false)).IsFalse();
    }
}
