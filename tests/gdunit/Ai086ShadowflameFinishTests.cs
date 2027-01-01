using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI086-SHADOWFLAME-FINISH: pure coverage for NPC 472 Shadowflame
/// Apparition AI_086 intro dust 27 (first-tick 20 burst plus per-tick
/// ceil((1-localAI0/120)*20) Next(5) rolls; NPC.cs 31463-31513).
/// </summary>
[TestSuite]
public partial class Ai086ShadowflameFinishTests
{
    private static Enemy.Ai086StepContext Ctx() => new()
    {
        SelfCenterPx = Vector3.Zero,
        PlayerCenterPx = new Vector3(200f, 0f, 0f),
        TargetAvailable = true,
        SeparationDeltaPx = Vector3.Zero,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void IntroDust27BurstAttemptsAndLastTickMatchVanilla()
    {
        var state = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 255f,
        };
        var ctx = Ctx();
        int calls = 0;
        int AlwaysHit(int min, int max)
        {
            calls++;
            return 0;
        }
        // Tick 1: first-tick burst 20 + localAi0 becomes 1 => ceil(19.833)=20
        // rolls; all hit => 40 total, 20 attempts.
        state = Enemy.StepAi086State(state,
            Enemy.Ai086Kind.ShadowFlameApparition, ctx, AlwaysHit);
        AssertFloat(state.Alpha).IsEqual(225f);
        AssertInt(state.Dust27Attempts).IsEqual(20);
        AssertInt(state.Dust27Count).IsEqual(40);
        AssertInt(calls).IsEqual(20);
        AssertInt(state.Dust228Count).IsEqual(0);

        // Rolls that all miss still keep the deterministic first burst.
        var missState = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
        };
        missState = Enemy.StepAi086State(missState,
            Enemy.Ai086Kind.ShadowFlameApparition, ctx, (min, max) => 1);
        AssertInt(missState.Dust27Attempts).IsEqual(20);
        AssertInt(missState.Dust27Count).IsEqual(20);

        // localAI0 60 -> 61: num1276 = (59/120)*20 = 9.833 => 10 attempts.
        // Alternating Next(5) results hit on every even call => 5 dust.
        int alternator = 0;
        int HalfHit(int min, int max) => alternator++ % 2 == 0 ? 0 : 1;
        var mid = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            LocalAi0 = 60f,
        };
        mid = Enemy.StepAi086State(mid,
            Enemy.Ai086Kind.ShadowFlameApparition, ctx, HalfHit);
        AssertFloat(mid.LocalAi0).IsEqual(61f);
        AssertInt(mid.Dust27Attempts).IsEqual(10);
        AssertInt(mid.Dust27Count).IsEqual(5);

        // Last intro tick localAI0 119 -> 120: num1276 = 0 => no attempts.
        int boundaryCalls = 0;
        var boundary = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            LocalAi0 = 119f,
        };
        boundary = Enemy.StepAi086State(boundary,
            Enemy.Ai086Kind.ShadowFlameApparition, ctx,
            (min, max) => { boundaryCalls++; return 0; });
        AssertFloat(boundary.LocalAi0).IsEqual(120f);
        AssertInt(boundary.Dust27Attempts).IsEqual(0);
        AssertInt(boundary.Dust27Count).IsEqual(0);
        AssertInt(boundaryCalls).IsEqual(0);

        // After intro (localAI0 120) no dust 27.
        var after = Enemy.StepAi086State(boundary,
            Enemy.Ai086Kind.ShadowFlameApparition, ctx,
            (min, max) => { boundaryCalls++; return 0; });
        AssertInt(after.Dust27Attempts).IsEqual(0);
        AssertInt(after.Dust27Count).IsEqual(0);
        AssertInt(boundaryCalls).IsEqual(0);

        // 521 never sets dust27, and dust228 remains its deterministic shape.
        var squid = new Enemy.Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
        };
        squid = Enemy.StepAi086State(squid,
            Enemy.Ai086Kind.AncientCultistSquidhead, ctx, AlwaysHit);
        AssertInt(squid.Dust27Attempts).IsEqual(0);
        AssertInt(squid.Dust27Count).IsEqual(0);
        AssertInt(squid.Dust228Count).IsEqual(3);
    }
}
