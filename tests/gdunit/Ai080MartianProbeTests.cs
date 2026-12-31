using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI080-MARTIAN-PROBE: pure vanilla AI_080 tests for Martian Probe 399
/// (NPC.cs 30848-30924, SetDefaults 11741-11757).
/// </summary>
[TestSuite]
public partial class Ai080MartianProbeTests
{
    private static MartianProbe.Ai080Context Ctx(
        bool playerValid = true, Vector3? delta = null,
        bool collideX = false, int solidBelow = 30, bool inWorld = true,
        bool aboveWorldTop = false, bool isClient = false) => new()
        {
            PlayerValid = playerValid,
            PlayerCenterDeltaPx = delta ?? new Vector3(500f, 0f, 0f),
            CollideX = collideX,
            SolidBelowCells = solidBelow,
            InWorld = inWorld,
            AboveWorldTop = aboveWorldTop,
            IsClient = isClient,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai080ConstantsAndSetDefaults()
    {
        AssertFloat(MartianProbe.Ai080Pixel).IsEqual(0.03125f);
        AssertInt(MartianProbe.Ai080WidthPx).IsEqual(42);
        AssertInt(MartianProbe.Ai080HeightPx).IsEqual(72);
        AssertFloat(MartianProbe.Ai080PatrolSpeedPx).IsEqual(3f);
        AssertFloat(MartianProbe.Ai080PatrolVerticalAccelPx).IsEqual(0.05f);
        AssertFloat(MartianProbe.Ai080PatrolUpCapPx).IsEqual(3.5f);
        AssertFloat(MartianProbe.Ai080PatrolDownCapPx).IsEqual(1.5f);
        AssertInt(MartianProbe.Ai080SolidScanCells).IsEqual(30);
        AssertInt(MartianProbe.Ai080LowSolidCells).IsEqual(15);
        AssertInt(MartianProbe.Ai080MidSolidCells).IsEqual(20);
        AssertFloat(MartianProbe.Ai080ScanDecay).IsEqual(0.95f);
        AssertFloat(MartianProbe.Ai080ScanTicks).IsEqual(60f);
        AssertFloat(MartianProbe.Ai080AscendVerticalAccelPx).IsEqual(0.1f);
        AssertFloat(MartianProbe.Ai080AscendVerticalCapPx).IsEqual(10f);
        AssertFloat(MartianProbe.Ai080AscendHorizontalAccelPx).IsEqual(0.05f);
        AssertFloat(MartianProbe.Ai080AscendHorizontalCapPx).IsEqual(4f);
        AssertFloat(MartianProbe.Ai080AscendTicks).IsEqual(180f);
        AssertFloat(MartianProbe.Ai080ScanDistancePx).IsEqual(352f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PatrolDirectionCollisionAndSolidScanSteering()
    {
        // Initial direction 0 calls TargetClosest: player left/below selects
        // direction -1, velocity.X = -3, 30 px distance accelerates 2D down
        // (+0.05 screen Y -> Godot -0.05 Y), and triggers scan (<352, below).
        var s = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(-100f, -200f, 0f)));
        AssertInt(s.Direction).IsEqual(-1);
        AssertFloat(s.VelocityPx.X).IsEqual(-3f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0001f);
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertBool(s.TargetMissing).IsFalse();

        // Player right/above selects direction +1 and does not trigger scan.
        // 14 solid cells below (<15) accelerates up +0.05 Godot Y.
        var above = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(50f, 100f, 0f), solidBelow: 14));
        AssertInt(above.Direction).IsEqual(1);
        AssertFloat(above.VelocityPx.X).IsEqual(3f);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(above.Ai0).IsEqual(0f);
        AssertBool(above.TargetMissing).IsFalse();

        // Low-solid up acceleration caps at 3.5 Godot Y.
        var lowUp = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1, VelocityPx = new Vector3(0f, 3.48f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 14));
        AssertFloat(lowUp.VelocityPx.Y).IsEqualApprox(3.5f, 0.0001f);
        var lowCap = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1, VelocityPx = new Vector3(0f, 3.5f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 0));
        AssertFloat(lowCap.VelocityPx.Y).IsEqualApprox(3.5f, 0.0001f);

        // 15..19 cells only decays velocity.Y x0.95.
        var mid = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1, VelocityPx = new Vector3(0f, 2f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 15));
        AssertFloat(mid.VelocityPx.X).IsEqual(3f);
        AssertFloat(mid.VelocityPx.Y).IsEqualApprox(1.9f, 0.0001f);
        var mid19 = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = -1, VelocityPx = new Vector3(0f, -2f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 19));
        AssertFloat(mid19.VelocityPx.X).IsEqual(-3f);
        AssertFloat(mid19.VelocityPx.Y).IsEqualApprox(-1.9f, 0.0001f);

        // 20..30 cells accelerates 2D down (+0.05 screen Y -> -0.05 Godot Y),
        // capped at -1.5 Godot Y. Out-of-world also uses the 30 default.
        var high = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1 },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 20));
        AssertFloat(high.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0001f);
        var downCap = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1, VelocityPx = new Vector3(0f, -1.49f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 30));
        AssertFloat(downCap.VelocityPx.Y).IsEqualApprox(-1.5f, 0.0001f);
        var outOfWorld = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1, VelocityPx = new Vector3(0f, 2f, 0f) },
            Ctx(delta: new Vector3(500f, 0f, 0f), solidBelow: 0, inWorld: false));
        AssertFloat(outOfWorld.VelocityPx.Y).IsEqualApprox(1.95f, 0.0001f);

        // collideX flips direction before setting velocity.X (after TargetClosest).
        var flip = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = 1 },
            Ctx(delta: new Vector3(500f, 0f, 0f), collideX: true));
        AssertInt(flip.Direction).IsEqual(-1);
        AssertFloat(flip.VelocityPx.X).IsEqual(-3f);
        var flipOther = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = -1 },
            Ctx(delta: new Vector3(500f, 0f, 0f), collideX: true));
        AssertInt(flipOther.Direction).IsEqual(1);
        AssertFloat(flipOther.VelocityPx.X).IsEqual(3f);
        var flipInit = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(-10f, -500f, 0f), collideX: true));
        AssertInt(flipInit.Direction).IsEqual(1);
        AssertFloat(flipInit.VelocityPx.X).IsEqual(3f);

        // No valid player: initial direction stays 0 (velocity.X 0), vertical
        // steering still runs, and TargetMissing is reported without scan.
        var noTarget = MartianProbe.StepAi080State(default,
            Ctx(playerValid: false, solidBelow: 30));
        AssertInt(noTarget.Direction).IsEqual(0);
        AssertFloat(noTarget.VelocityPx.X).IsEqual(0f);
        AssertFloat(noTarget.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0001f);
        AssertBool(noTarget.TargetMissing).IsTrue();
        AssertFloat(noTarget.Ai0).IsEqual(0f);

        // Existing nonzero direction continues when target is invalid.
        var noTargetMoving = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Direction = -1 },
            Ctx(playerValid: false, solidBelow: 20));
        AssertInt(noTargetMoving.Direction).IsEqual(-1);
        AssertFloat(noTargetMoving.VelocityPx.X).IsEqual(-3f);
        AssertBool(noTargetMoving.TargetMissing).IsTrue();

        // Strict <352 px and strictly below (Godot delta.Y < 0).
        var justOutside = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(352f, -0.1f, 0f)));
        AssertFloat(justOutside.Ai0).IsEqual(0f);
        var justInside = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(351f, -0.1f, 0f)));
        AssertFloat(justInside.Ai0).IsEqual(1f);
        var level = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(100f, 0f, 0f)));
        AssertFloat(level.Ai0).IsEqual(0f);
        var aboveOnly = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(100f, 100f, 0f)));
        AssertFloat(aboveOnly.Ai0).IsEqual(0f);
        // 3D depth contributes to the distance in this 3D mapping.
        var depthFar = MartianProbe.StepAi080State(default,
            Ctx(delta: new Vector3(0f, -100f, 400f)));
        AssertFloat(depthFar.Ai0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ScanTimerAndAscendBranch()
    {
        // Scan: ai[1]++ and velocity *= 0.95 each tick.
        var s = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 1f,
                Ai1 = 0f,
                Direction = 1,
                VelocityPx = new Vector3(3f, -2f, 0f),
            }, Ctx());
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertFloat(s.Ai1).IsEqual(1f);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(2.85f, 0.0001f);
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(-1.9f, 0.0001f);

        // 60th tick transitions to state 2, resets ai[1], and picks ai[3]
        // -1 when the player is to the right.
        s = new MartianProbe.Ai080State
        {
            Ai0 = 1f,
            Ai1 = 0f,
            Direction = 1,
            VelocityPx = new Vector3(3f, 0f, 0f),
        };
        for (int i = 0; i < 59; i++)
            s = MartianProbe.StepAi080State(s, Ctx(delta: new Vector3(50f, 0f, 0f)));
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertFloat(s.Ai1).IsEqual(59f);
        s = MartianProbe.StepAi080State(s, Ctx(delta: new Vector3(50f, 0f, 0f)));
        AssertFloat(s.Ai0).IsEqual(2f);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertFloat(s.Ai3).IsEqual(-1f);
        double decay = System.Math.Pow(0.95, 60.0);
        AssertFloat(s.VelocityPx.X).IsEqualApprox((float)(3.0 * decay), 0.0001f);

        // Player left / exactly same X / no target all pick ai[3] = +1.
        var left = new MartianProbe.Ai080State { Ai0 = 1f, Ai1 = 59f };
        left = MartianProbe.StepAi080State(left, Ctx(delta: new Vector3(-50f, 0f, 0f)));
        AssertFloat(left.Ai3).IsEqual(1f);
        var sameX = new MartianProbe.Ai080State { Ai0 = 1f, Ai1 = 59f };
        sameX = MartianProbe.StepAi080State(sameX, Ctx(delta: new Vector3(0f, -100f, 0f)));
        AssertFloat(sameX.Ai3).IsEqual(1f);
        var noTarget = new MartianProbe.Ai080State { Ai0 = 1f, Ai1 = 59f };
        noTarget = MartianProbe.StepAi080State(noTarget, Ctx(playerValid: false));
        AssertFloat(noTarget.Ai3).IsEqual(1f);

        // State 2: noTileCollide, ai[1]++, Godot Y +=0.1 capped 10,
        // X += ai[3]*0.05 capped by min(...,4).
        var a = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 0f,
                Ai3 = 1f,
                VelocityPx = new Vector3(3f, 1f, 0f),
            }, Ctx());
        AssertBool(a.NoTileCollide).IsTrue();
        AssertFloat(a.Ai1).IsEqual(1f);
        AssertFloat(a.VelocityPx.Y).IsEqualApprox(1.1f, 0.0001f);
        AssertFloat(a.VelocityPx.X).IsEqualApprox(3.05f, 0.0001f);
        AssertBool(a.TriggeredInvasion).IsFalse();

        var capY = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 5f,
                Ai3 = 1f,
                VelocityPx = new Vector3(3.98f, 9.95f, 0f),
            }, Ctx());
        AssertFloat(capY.VelocityPx.Y).IsEqualApprox(10f, 0.0001f);
        AssertFloat(capY.VelocityPx.X).IsEqualApprox(4f, 0.0001f);
        var capX = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 5f,
                Ai3 = 1f,
                VelocityPx = new Vector3(4f, 0f, 0f),
            }, Ctx());
        AssertFloat(capX.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // ai[3] = -1 has no lower clamp on the min(...,4) formula.
        var neg = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 5f,
                Ai3 = -1f,
                VelocityPx = new Vector3(3.9f, 0f, 0f),
            }, Ctx());
        AssertFloat(neg.VelocityPx.X).IsEqualApprox(3.85f, 0.0001f);
        var neg2 = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 5f,
                Ai3 = -1f,
                VelocityPx = new Vector3(-1f, 0f, 0f),
            }, Ctx());
        AssertFloat(neg2.VelocityPx.X).IsEqualApprox(-1.05f, 0.0001f);
        var over4Neg = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State
            {
                Ai0 = 2f,
                Ai1 = 5f,
                Ai3 = -1f,
                VelocityPx = new Vector3(5f, 0f, 0f),
            }, Ctx());
        AssertFloat(over4Neg.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // Trigger at ai[1] >= 180 or above world top, only on host.
        var tick179 = new MartianProbe.Ai080State
        {
            Ai0 = 2f,
            Ai1 = 179f,
            Ai3 = 1f,
        };
        var tick179Host = MartianProbe.StepAi080State(tick179, Ctx());
        AssertFloat(tick179Host.Ai1).IsEqual(180f);
        AssertBool(tick179Host.TriggeredInvasion).IsTrue();
        var tick179Client = MartianProbe.StepAi080State(tick179,
            Ctx(isClient: true));
        AssertFloat(tick179Client.Ai1).IsEqual(180f);
        AssertBool(tick179Client.TriggeredInvasion).IsFalse();
        var aboveTop = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Ai0 = 2f, Ai1 = 0f, Ai3 = 1f },
            Ctx(aboveWorldTop: true));
        AssertFloat(aboveTop.Ai1).IsEqual(1f);
        AssertBool(aboveTop.TriggeredInvasion).IsTrue();
        var aboveTopClient = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Ai0 = 2f, Ai1 = 0f, Ai3 = 1f },
            Ctx(aboveWorldTop: true, isClient: true));
        AssertBool(aboveTopClient.TriggeredInvasion).IsFalse();
        var notYet = MartianProbe.StepAi080State(
            new MartianProbe.Ai080State { Ai0 = 2f, Ai1 = 178f, Ai3 = 1f },
            Ctx());
        AssertFloat(notYet.Ai1).IsEqual(179f);
        AssertBool(notYet.TriggeredInvasion).IsFalse();
    }
}
