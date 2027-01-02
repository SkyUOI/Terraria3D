using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI000-UNCONSCIOUS-BOUND: pure vanilla AI_000 (NPC.cs 16924-17017)
/// tests for facing update, dry/wet horizontal damping, solid scan gate,
/// 579 forced-solid damp, 376 water drift and wet lift velocity.
/// </summary>
[TestSuite]
public partial class NpcAi000Tests
{
    private static Npc.NpcAi000State State(float vx = 0f, float vyScreen = 0f,
        int direction = 1) => new()
        {
            VelocityXPx = vx,
            VelocityYScreenPx = vyScreen,
            Direction = direction,
        };

    private static Npc.NpcAi000Context Ctx(bool special = false,
        bool wet = false, bool solidScan = false, bool forceSolid = false,
        int drift = 1, bool targetValid = false, float targetX = 0f,
        float npcX = 0f) => new()
        {
            IsSpecialWetType = special,
            WetOrWaterAbove = wet,
            SolidScanHit = solidScan,
            ForceSolidFlag = forceSolid,
            DriftDirection = drift,
            TargetValid = targetValid,
            TargetCenterXPx = targetX,
            NpcCenterXPx = npcX,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void TypeRosterMatchesUnconsciousAndBoundTownNpcs()
    {
        AssertBool(Npc.IsAi000TypeId("BartenderUnconscious")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("BoundGoblin")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("BoundWizard")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("BoundMechanic")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("WebbedStylist")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("SleepingAngler")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("GolferRescue")).IsTrue();
        AssertBool(Npc.IsAi000TypeId("Guide")).IsFalse();
        AssertBool(Npc.IsAi000TypeId("Tavernkeep")).IsFalse();
        AssertBool(Npc.IsAi000SpecialWetType("BartenderUnconscious")).IsTrue();
        AssertBool(Npc.IsAi000SpecialWetType("SleepingAngler")).IsTrue();
        AssertBool(Npc.IsAi000SpecialWetType("BoundGoblin")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NonSpecialBoundNpcFacingAndDryDampMatchVanilla()
    {
        // Bound 105/106/123/354/589: TargetClosest direction + dry x0.93 / 0.1 stop.
        var right = Npc.StepNpcAi000(State(vx: 1f, direction: 1),
            Ctx(targetValid: true, targetX: 50f, npcX: 0f));
        AssertInt(right.Direction).IsEqual(1);
        AssertFloat(right.VelocityXPx).IsEqualApprox(0.93f, 0.0001f);
        AssertBool(right.WetLiftThisTick).IsFalse();
        AssertFloat(right.VelocityYScreenPx).IsEqual(0f);

        var left = Npc.StepNpcAi000(State(vx: 1f, direction: 1),
            Ctx(targetValid: true, targetX: -50f, npcX: 0f));
        AssertInt(left.Direction).IsEqual(-1);
        AssertFloat(left.VelocityXPx).IsEqualApprox(0.93f, 0.0001f);

        var stop = Npc.StepNpcAi000(State(vx: 0.05f), Ctx());
        AssertFloat(stop.VelocityXPx).IsEqual(0f);
        var stopNeg = Npc.StepNpcAi000(State(vx: -0.05f), Ctx());
        AssertFloat(stopNeg.VelocityXPx).IsEqual(0f);

        // Non-special types ignore wet branch and never modify Y.
        var dryOnly = Npc.StepNpcAi000(State(vx: 1f, vyScreen: 3f),
            Ctx(special: false, wet: true, forceSolid: true));
        AssertFloat(dryOnly.VelocityXPx).IsEqualApprox(0.93f, 0.0001f);
        AssertFloat(dryOnly.VelocityYScreenPx).IsEqual(3f);
        AssertBool(dryOnly.WetLiftThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpecialTypesDryDampAndNoFacingChange()
    {
        var state = State(vx: 1f, direction: 1);
        var dry = Npc.StepNpcAi000(state,
            Ctx(special: true, wet: false, targetValid: true,
                targetX: -100f, npcX: 0f));
        AssertInt(dry.Direction).IsEqual(1); // 376/579 skip TargetClosest
        AssertFloat(dry.VelocityXPx).IsEqualApprox(0.93f, 0.0001f);
        AssertBool(dry.WetLiftThisTick).IsFalse();
        AssertFloat(dry.VelocityYScreenPx).IsEqual(0f);

        var stop = Npc.StepNpcAi000(State(vx: -0.1f), Ctx(special: true));
        AssertFloat(stop.VelocityXPx).IsEqual(0f);
        var keep = Npc.StepNpcAi000(State(vx: 0.5f), Ctx(special: true));
        AssertFloat(keep.VelocityXPx).IsEqualApprox(0.465f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Wet579ForcedSolidDampsXAndLiftsY()
    {
        var wet = Npc.StepNpcAi000(State(vx: 1f, vyScreen: 2f),
            Ctx(special: true, wet: true, forceSolid: true,
                drift: 1, targetValid: true, targetX: -100f, npcX: 0f));
        AssertFloat(wet.VelocityYScreenPx).IsEqual(-0.4f);
        AssertBool(wet.WetLiftThisTick).IsTrue();
        AssertFloat(wet.VelocityXPx).IsEqualApprox(0.99f, 0.0001f);
        AssertInt(wet.Direction).IsEqual(1);

        var snap = Npc.StepNpcAi000(State(vx: 0.005f),
            Ctx(special: true, wet: true, forceSolid: true));
        AssertFloat(snap.VelocityXPx).IsEqual(0f);
        var snapNeg = Npc.StepNpcAi000(State(vx: -0.005f),
            Ctx(special: true, wet: true, forceSolid: true));
        AssertFloat(snapNeg.VelocityXPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Wet376SolidScanDampsOrDriftsAndCapsAtPointTwo()
    {
        // Solid scan flag -> x0.99 damp (no drift).
        var solid = Npc.StepNpcAi000(State(vx: 0.5f),
            Ctx(special: true, wet: true, solidScan: true, drift: 1));
        AssertFloat(solid.VelocityXPx).IsEqualApprox(0.495f, 0.0001f);
        AssertFloat(solid.VelocityYScreenPx).IsEqual(-0.4f);
        AssertBool(solid.WetLiftThisTick).IsTrue();

        // No solid ahead: drift +0.01/tick in direction; >0.2 then *0.95.
        var drift = State();
        var ctx = Ctx(special: true, wet: true, solidScan: false, drift: 1);
        drift = Npc.StepNpcAi000(drift, ctx);
        AssertFloat(drift.VelocityXPx).IsEqualApprox(0.01f, 0.0001f);
        for (int i = 0; i < 25; i++)
            drift = Npc.StepNpcAi000(drift, ctx);
        AssertFloat(drift.VelocityXPx).IsLessEqual(0.2f);
        AssertFloat(drift.VelocityXPx).IsGreater(0.15f);

        // Crossing >0.2 applies x0.95 on that tick: 0.195 + 0.01 = 0.205 -> 0.19475.
        var over = Npc.StepNpcAi000(State(vx: 0.195f), ctx);
        AssertFloat(over.VelocityXPx).IsEqualApprox(0.19475f, 0.0001f);

        var driftLeft = Npc.StepNpcAi000(State(vx: 0.005f),
            Ctx(special: true, wet: true, solidScan: false, drift: -1));
        AssertFloat(driftLeft.VelocityXPx).IsEqualApprox(-0.005f, 0.0001f);
        var negativeCap = State(vx: -0.21f);
        negativeCap = Npc.StepNpcAi000(negativeCap,
            Ctx(special: true, wet: true, solidScan: false, drift: -1));
        AssertFloat(negativeCap.VelocityXPx).IsEqualApprox(-0.209f, 0.0001f);
    }
}
