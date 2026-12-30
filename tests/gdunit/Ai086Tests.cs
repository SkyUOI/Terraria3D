using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI086-SHADOWFLAME-SQUIDHEAD: pure vanilla AI_086 tests (intro boost,
/// state 0/1/2/3 flight, vertical smoothing, clamping/damping, turnaround,
/// separation push and kind-specific parameters).
/// </summary>
[TestSuite]
public partial class Ai086Tests
{
    private static Enemy.Ai086State Step(Enemy.Ai086State state, Enemy.Ai086Kind kind,
        Enemy.Ai086StepContext ctx) => Enemy.StepAi086State(state, kind, ctx);

    private static Enemy.Ai086StepContext Ctx(Vector3 player, Vector3 self = default,
        Vector3 separation = default) => new()
        {
            TargetAvailable = true,
            SelfCenterPx = self,
            PlayerCenterPx = player,
            SeparationDeltaPx = separation,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void IntroBoostStateOneVerticalSmoothingAndTurnaround()
    {
        // Tick 1: intro sound +2 horizontal boost toward player, then state 0 -> 1.
        var state = new Enemy.Ai086State { Direction = 1, Heading = new Vector3(1f, 0f, 0f) };
        state = Step(state, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertBool(state.PlayIntroSound).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqual(2f);
        AssertFloat(state.Heading.X).IsEqual(1f);

        // Tick 2: state 1 adds 0.3 accel, no further intro sound.
        state = Step(state, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertBool(state.PlayIntroSound).IsFalse();
        AssertFloat(state.LocalAi0).IsEqual(2f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(2.3f, 0.0002f);
        AssertFloat(state.Ai0).IsEqual(1f);

        // State 1 clamps horizontal speed to 7 for Shadowflame Apparition.
        var capped = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(10f, 0f, 0f),
        };
        capped = Step(capped, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertFloat(capped.VelocityPx.X).IsEqual(7f);

        // Shadowflame vertical: dy 20 > snap 4 => divisor 15, clamp 4 => 4/15.
        var vertical = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        vertical = Step(vertical, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 20f, 0f)));
        AssertFloat(vertical.VelocityPx.Y).IsEqualApprox(4f / 15f, 0.0002f);
        AssertFloat(vertical.VelocityPx.X).IsEqualApprox(0.3f, 0.0002f);

        // State 1 turnaround when player is behind beyond 660 px; vertical sign is set.
        var turn = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        turn = Step(turn, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(-700f, 0f, 0f)));
        AssertFloat(turn.Ai0).IsEqual(2f);
        AssertFloat(turn.Ai1).IsEqual(-1f);
        AssertFloat(turn.VelocityPx.X).IsEqualApprox(0.3f, 0.0002f);

        // Same player distance does not turn at 600 px (< 660).
        var noTurn = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        noTurn = Step(noTurn, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(-600f, 0f, 0f)));
        AssertFloat(noTurn.Ai0).IsEqual(1f);

        // 3D Z heading: state 0 sets +Z heading, next state 1 accelerates +Z.
        var zState = new Enemy.Ai086State
        {
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        zState = Step(zState, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(0f, 0f, 100f), separation: Vector3.Zero));
        zState.LocalAi0 = 120f;
        zState.VelocityPx = Vector3.Zero;
        AssertFloat(zState.Ai0).IsEqual(1f);
        AssertFloat(zState.Heading.Z).IsEqual(1f);
        zState = Step(zState, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(0f, 0f, 100f)));
        AssertFloat(zState.VelocityPx.X).IsEqual(0f);
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.3f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StateTwoVerticalDampingAndStateThreeRecovery()
    {
        // State 2, Ai1=-1: Terraria Y-down sign -1 maps to +0.4 Y-up acceleration.
        var s2 = new Enemy.Ai086State
        {
            Ai0 = 2f,
            Ai1 = -1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(2f, 0f, 0f),
        };
        s2 = Step(s2, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertFloat(s2.VelocityPx.Y).IsEqualApprox(0.4f, 0.0002f);
        AssertFloat(s2.Ai0).IsEqual(2f);

        // Speed over max 5 multiplies whole velocity by 0.95: (5,0.4) -> (4.75,0.38).
        var damp = new Enemy.Ai086State
        {
            Ai0 = 2f,
            Ai1 = -1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(5f, 0f, 0f),
        };
        damp = Step(damp, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertFloat(damp.VelocityPx.X).IsEqualApprox(4.75f, 0.0005f);
        AssertFloat(damp.VelocityPx.Y).IsEqualApprox(0.38f, 0.0005f);

        // Horizontal speed < 1 exits state 2 into state 3 facing player.
        var exit = new Enemy.Ai086State
        {
            Ai0 = 2f,
            Ai1 = -1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(0.5f, 0f, 0f),
        };
        exit = Step(exit, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(exit.Ai0).IsEqual(3f);
        AssertFloat(exit.Ai1).IsEqual(1f);
        AssertFloat(exit.Heading.X).IsEqual(1f);

        // State 3 Shadowflame: accel X .4, vertical toward player -.2, |Y|<1 -> state 0.
        var s3 = new Enemy.Ai086State
        {
            Ai0 = 3f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        s3 = Step(s3, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(s3.VelocityPx.X).IsEqualApprox(0.4f, 0.0002f);
        AssertFloat(s3.VelocityPx.Y).IsEqualApprox(-0.2f, 0.0002f);
        AssertFloat(s3.Ai0).IsEqual(0f);
        AssertFloat(s3.Ai1).IsEqual(1f);

        // State 3 Ancient Vision: accel X .6, vertical .3 upward when player above.
        var squid = new Enemy.Ai086State
        {
            Ai0 = 3f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        squid = Step(squid, Enemy.Ai086Kind.AncientCultistSquidhead,
            Ctx(new Vector3(100f, 5f, 0f)));
        AssertFloat(squid.VelocityPx.X).IsEqualApprox(0.6f, 0.0002f);
        AssertFloat(squid.VelocityPx.Y).IsEqualApprox(0.3f, 0.0002f);
        AssertFloat(squid.Ai0).IsEqual(0f);

        // State 3 over max 5 with damp .95: (6,0)+(.4,-.2) -> (6.08,-0.19).
        var s3Damp = new Enemy.Ai086State
        {
            Ai0 = 3f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(6f, 0f, 0f),
        };
        s3Damp = Step(s3Damp, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(s3Damp.VelocityPx.X).IsEqualApprox(6.08f, 0.001f);
        AssertFloat(s3Damp.VelocityPx.Y).IsEqualApprox(-0.19f, 0.001f);

        // Large absolute Y (>=1) keeps state 3 active.
        var stay = new Enemy.Ai086State
        {
            Ai0 = 3f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(0f, 2f, 0f),
        };
        stay = Step(stay, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(stay.Ai0).IsEqual(3f);
        AssertFloat(stay.VelocityPx.Y).IsEqualApprox(1.8f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IntroLimitSeparationAndKindSpecificParameters()
    {
        // Intro runs for 120 ticks, sound/boost only at localAI0 == 0.
        var intro = new Enemy.Ai086State
        {
            Ai0 = 99f,
            LocalAi0 = 0f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        int sounds = 0;
        for (int i = 0; i < 120; i++)
        {
            intro = Step(intro, Enemy.Ai086Kind.ShadowFlameApparition,
                Ctx(new Vector3(100f, 0f, 0f)));
            if (intro.PlayIntroSound) sounds++;
        }
        AssertInt(sounds).IsEqual(1);
        AssertFloat(intro.LocalAi0).IsEqual(120f);
        AssertFloat(intro.VelocityPx.X).IsEqual(2f);
        intro = Step(intro, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertBool(intro.PlayIntroSound).IsFalse();
        AssertFloat(intro.LocalAi0).IsEqual(120f);
        AssertFloat(intro.VelocityPx.X).IsEqual(2f);

        // Separation delta is added directly to velocity before state logic.
        var sep = new Enemy.Ai086State
        {
            Ai0 = 99f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        sep = Step(sep, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(100f, 0f, 0f), separation: new Vector3(-0.4f, 0f, 0f)));
        AssertFloat(sep.VelocityPx.X).IsEqualApprox(-0.4f, 0.0002f);

        // Ancient Vision state 1 accel .7 and horizontal cap 14.
        var squidCap = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
            VelocityPx = new Vector3(20f, 0f, 0f),
        };
        squidCap = Step(squidCap, Enemy.Ai086Kind.AncientCultistSquidhead,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertFloat(squidCap.VelocityPx.X).IsEqual(14f);
        var squidAccel = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        squidAccel = Step(squidAccel, Enemy.Ai086Kind.AncientCultistSquidhead,
            Ctx(new Vector3(200f, 0f, 0f)));
        AssertFloat(squidAccel.VelocityPx.X).IsEqualApprox(0.7f, 0.0002f);

        // Vertical snap differs: dy 6 uses smooth 15/clamp 4 for 472 vs smooth 3/clamp 6 for 521.
        var shadowDy6 = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        shadowDy6 = Step(shadowDy6, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(200f, 6f, 0f)));
        AssertFloat(shadowDy6.VelocityPx.Y).IsEqualApprox(4f / 15f, 0.0002f);
        var squidDy6 = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        squidDy6 = Step(squidDy6, Enemy.Ai086Kind.AncientCultistSquidhead,
            Ctx(new Vector3(200f, 6f, 0f)));
        AssertFloat(squidDy6.VelocityPx.Y).IsEqualApprox(2f, 0.0002f);

        // Turn distance differs: 550 px turns Ancient Vision (500) but not Shadowflame (660).
        var squidTurn = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        squidTurn = Step(squidTurn, Enemy.Ai086Kind.AncientCultistSquidhead,
            Ctx(new Vector3(-550f, 0f, 0f)));
        AssertFloat(squidTurn.Ai0).IsEqual(2f);
        var shadowNoTurn = new Enemy.Ai086State
        {
            Ai0 = 1f,
            Ai1 = 1f,
            LocalAi0 = 120f,
            Direction = 1,
            Heading = new Vector3(1f, 0f, 0f),
        };
        shadowNoTurn = Step(shadowNoTurn, Enemy.Ai086Kind.ShadowFlameApparition,
            Ctx(new Vector3(-550f, 0f, 0f)));
        AssertFloat(shadowNoTurn.Ai0).IsEqual(1f);
    }
}
