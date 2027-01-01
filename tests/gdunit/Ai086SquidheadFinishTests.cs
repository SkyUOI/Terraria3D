using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI086-SQUIDHEAD-FINISH: pure coverage for AI_086 alpha fade (30/tick
/// from 255 to 0) and type 521 Ancient Vision dust 228 counts (2 during each
/// localAI0 &lt; 120 intro tick plus 1 after every state update).
/// </summary>
[TestSuite]
public partial class Ai086SquidheadFinishTests
{
    private static Enemy.Ai086StepContext Ctx() => new()
    {
        SelfCenterPx = new Vector3(0f, 0f, 0f),
        PlayerCenterPx = new Vector3(200f, 0f, 0f),
        TargetAvailable = true,
        SeparationDeltaPx = Vector3.Zero,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void AlphaFadeAndSquidheadDustCountsMatchVanilla()
    {
        var state = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 255f,
        };
        var ctx = Ctx();
        // Tick 1: alpha 255->225; 521 intro dust 2 + per-tick dust 1 = 3.
        state = Enemy.StepAi086State(state, Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
        AssertFloat(state.Alpha).IsEqual(225f);
        AssertBool(state.PlayIntroSound).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertInt(state.Dust228Count).IsEqual(3);

        // Ticks 2..8 bring alpha to 15; tick 9 reaches 0.
        for (int tick = 2; tick <= 8; tick++)
        {
            state = Enemy.StepAi086State(state, Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
            AssertFloat(state.Alpha).IsEqual(255f - 30f * tick);
            AssertInt(state.Dust228Count).IsEqual(3);
        }
        state = Enemy.StepAi086State(state, Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
        AssertFloat(state.Alpha).IsEqual(0f);
        state = Enemy.StepAi086State(state, Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertInt(state.Dust228Count).IsEqual(3);

        // Last intro tick: localAI0 119 -> 120 still adds 2 intro + 1 per tick.
        var lastIntro = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 0f,
            LocalAi0 = 119f,
        };
        lastIntro = Enemy.StepAi086State(lastIntro,
            Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
        AssertFloat(lastIntro.LocalAi0).IsEqual(120f);
        AssertInt(lastIntro.Dust228Count).IsEqual(3);

        // After intro (localAI0 == 120): only the 1 per-tick dust 228 remains.
        var afterIntro = Enemy.StepAi086State(lastIntro,
            Enemy.Ai086Kind.AncientCultistSquidhead, ctx);
        AssertFloat(afterIntro.LocalAi0).IsEqual(120f);
        AssertInt(afterIntro.Dust228Count).IsEqual(1);

        // Shadowflame 472 also fades alpha but has no 521 dust shape count.
        var shadow = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 255f,
        };
        shadow = Enemy.StepAi086State(shadow, Enemy.Ai086Kind.ShadowFlameApparition, ctx);
        AssertFloat(shadow.Alpha).IsEqual(225f);
        AssertInt(shadow.Dust228Count).IsEqual(0);
    }
}
