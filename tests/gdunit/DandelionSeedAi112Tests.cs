using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.items;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI112-DANDELION-SEED: pure coverage for vanilla Projectile 836
/// Dandelion Seed AI_112 (Projectile.cs 29312-29374): first-tick localAI0 dust,
/// 6-tick/4-frame animation, wind spriteDirection vs target direction mismatch,
/// close-range wind/target steering limits, target top/below logic, lost-target
/// fall, and rotation = velocity.X * 0.125.
/// </summary>
[TestSuite]
public partial class DandelionSeedAi112Tests
{
    private static DandelionSeedAi112.Context Ctx(
        bool active = true, bool alive = true, float wind = 1f,
        float seedX = 0f, float seedY = 0f,
        float targetX = 100f, float targetY = 100f,
        float targetTopY = 79f) => new()
        {
            TargetActive = active,
            TargetAlive = alive,
            WindForVisuals = wind,
            SeedCenterXPx = seedX,
            SeedCenterYScreenPx = seedY,
            TargetCenterXPx = targetX,
            TargetCenterYScreenPx = targetY,
            TargetTopYScreenPx = targetTopY,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void FirstTickDustFrameCycleAndVisualDirectionsMatchVanilla()
    {
        var state = new DandelionSeedAi112.State();
        for (int tick = 1; tick <= 6; tick++)
        {
            state = DandelionSeedAi112.Step(state, Ctx(wind: 1f, targetX: 200f));
            AssertBool(state.FirstTickDust).IsEqual(tick == 1);
            AssertInt(state.SpriteDirection).IsEqual(1);
            AssertInt(state.Direction).IsEqual(1);
            if (tick < 6)
            {
                AssertFloat(state.FrameCounter).IsEqual(tick);
                AssertInt(state.Frame).IsEqual(0);
            }
            else
            {
                AssertFloat(state.FrameCounter).IsEqual(0f);
                AssertInt(state.Frame).IsEqual(1);
            }
        }
        for (int tick = 0; tick < 18; tick++)
            state = DandelionSeedAi112.Step(state, Ctx(wind: 1f, targetX: 200f));
        AssertInt(state.Frame).IsEqual(0);

        // Wind sign drives spriteDirection; target side drives direction.
        var leftWind = new DandelionSeedAi112.State();
        leftWind = DandelionSeedAi112.Step(leftWind, Ctx(wind: -1f, targetX: -200f));
        AssertInt(leftWind.SpriteDirection).IsEqual(-1);
        AssertInt(leftWind.Direction).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SameDirectionWindAndVerticalSteeringMatchVanilla()
    {
        // Wind +1, target right & below: vx += .05*1*(.6+1)=.08;
        // target top >= seed center => vy += .05; rotation = vx*.125.
        var state = new DandelionSeedAi112.State();
        state = DandelionSeedAi112.Step(state, Ctx(
            wind: 1f, targetX: 100f, targetTopY: 79f));
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.08f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(state.Rotation).IsEqualApprox(0.01f, 0.0001f);

        // Wind magnitude enters the horizontal formula: .05*(.6+.8)=.07.
        var mag = DandelionSeedAi112.Step(new DandelionSeedAi112.State(), Ctx(
            wind: 0.8f, targetX: 100f, targetTopY: 79f));
        AssertFloat(mag.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Horizontal overspeed (> maxX 2.5): adds accel then subtracts 0.1.
        var fastX = new DandelionSeedAi112.State { VelocityXPx = 2.5f };
        fastX = DandelionSeedAi112.Step(fastX, Ctx(wind: 1f, targetX: 100f));
        AssertFloat(fastX.VelocityXPx).IsEqualApprox(2.48f, 0.0001f);

        // Target top above seed center: vy -= 0.1; below -2.0 corrects +0.2.
        var up = new DandelionSeedAi112.State { VelocityYScreenPx = -1.95f };
        up = DandelionSeedAi112.Step(up, Ctx(
            wind: 1f, targetX: 100f, targetTopY: -31f));
        AssertFloat(up.VelocityYScreenPx).IsEqualApprox(-1.85f, 0.0001f);
        var upSlow = new DandelionSeedAi112.State { VelocityYScreenPx = 0f };
        upSlow = DandelionSeedAi112.Step(upSlow, Ctx(
            wind: 1f, targetX: 100f, targetTopY: -31f));
        AssertFloat(upSlow.VelocityYScreenPx).IsEqualApprox(-0.1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DirectionMismatchLimitsAndLostTargetFallMatchVanilla()
    {
        // Wind +1 but target left => mismatch; maxX=1.5, maxFalling=1.0.
        // No horizontal wind accel; vertical uses downward rule because flag55.
        var mismatch = new DandelionSeedAi112.State
        {
            VelocityXPx = 1f,
            VelocityYScreenPx = 1.6f,
        };
        mismatch = DandelionSeedAi112.Step(mismatch, Ctx(
            wind: 1f, targetX: -100f, targetTopY: -500f));
        AssertInt(mismatch.SpriteDirection).IsEqual(1);
        AssertInt(mismatch.Direction).IsEqual(-1);
        AssertFloat(mismatch.VelocityXPx).IsEqual(1f);
        // 1.6 + .05 = 1.65 > maxX 1.5 => -.1 = 1.55.
        AssertFloat(mismatch.VelocityYScreenPx).IsEqualApprox(1.55f, 0.0001f);

        // Mismatch upward rule is bypassed by `|| flag55`; target above still adds .05.
        var mismatchAbove = new DandelionSeedAi112.State();
        mismatchAbove = DandelionSeedAi112.Step(mismatchAbove, Ctx(
            wind: 1f, targetX: -100f, targetTopY: -500f));
        AssertFloat(mismatchAbove.VelocityYScreenPx).IsEqualApprox(0.05f, 0.0001f);

        // Lost/dead target: vy += .2, then <-maxFall +.2, then >maxFall -.2.
        // For same direction maxFall=2.0: -2.5 -> -2.3 -> -2.1 (still < -2).
        var lostDown = new DandelionSeedAi112.State { VelocityYScreenPx = -2.5f };
        lostDown = DandelionSeedAi112.Step(lostDown, Ctx(alive: false, wind: 1f, targetX: 100f));
        AssertFloat(lostDown.VelocityYScreenPx).IsEqualApprox(-2.1f, 0.0001f);

        var lostUp = new DandelionSeedAi112.State { VelocityYScreenPx = 2.5f };
        lostUp = DandelionSeedAi112.Step(lostUp, Ctx(active: false, wind: 1f, targetX: 100f));
        AssertFloat(lostUp.VelocityYScreenPx).IsEqualApprox(2.5f, 0.0001f);

        // Target range gate is strict < 800 px measured between centers.
        var edgeActive = DandelionSeedAi112.Step(
            new DandelionSeedAi112.State(),
            Ctx(targetX: 799f, targetY: 0f, targetTopY: 50f));
        AssertBool(edgeActive.FirstTickDust).IsTrue();
        AssertFloat(edgeActive.VelocityXPx).IsGreater(0f);
        var edgeLost = DandelionSeedAi112.Step(
            new DandelionSeedAi112.State(),
            Ctx(targetX: 800f, targetY: 0f, targetTopY: 50f));
        AssertFloat(edgeLost.VelocityXPx).IsEqual(0f);
        AssertFloat(edgeLost.VelocityYScreenPx).IsEqualApprox(0.2f, 0.0001f);
    }
}
