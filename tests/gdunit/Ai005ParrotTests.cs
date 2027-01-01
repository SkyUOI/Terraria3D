using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-PARROT: pure AI_005_EaterOfSouls generic flight branch for
/// NPC 252 Parrot (NPC.cs 42553-43107): 6/0.1 with target+LOS else 2/0.01,
/// 8 px center snap, flag5 crossing-zero extra accel, no wobble/despawn,
/// generic rotation.
/// </summary>
[TestSuite]
public partial class Ai005ParrotTests
{
    private static PirateEnemy.Ai005ParrotState State(float vx = 0f, float vy = 0f,
        float vz = 0f, int facing = 1) => new()
        {
            Phase = 0f,
            VelocityPx = new Vector3(vx, vy, vz),
            FacingSign = facing,
            SpriteDirection = facing,
            RotationRadians = 0f,
        };

    private static PirateEnemy.Ai005ParrotContext Ctx(Vector3 self, Vector3 target,
        bool available = true, bool dead = false, bool los = true) => new()
        {
            SelfCenterPx = self,
            TargetCenterPx = target,
            TargetAvailable = available,
            TargetDead = dead,
            HasLineOfSight = los,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ParrotProfileAndAi005ConstantsMatchVanilla()
    {
        AssertBool(PirateEnemy.Info.TryGetValue(252, out var info)).IsTrue();
        AssertInt(info.Life).IsEqual(100);
        AssertInt(info.Defense).IsEqual(12);
        AssertInt(info.ContactDamage).IsEqual(80);
        AssertFloat(info.WidthPx).IsEqual(32f);
        AssertFloat(info.HeightPx).IsEqual(32f);
        AssertInt(info.Frames).IsEqual(5);
        AssertString(info.Sprite).IsEqual("NPC_252");
        AssertFloat(PirateEnemy.Ai005ParrotPixel).IsEqual(0.03125f);
        AssertFloat(PirateEnemy.Ai005ParrotFastSpeedPx).IsEqual(6f);
        AssertFloat(PirateEnemy.Ai005ParrotFastAccelPx).IsEqual(0.1f);
        AssertFloat(PirateEnemy.Ai005ParrotSlowSpeedPx).IsEqual(2f);
        AssertFloat(PirateEnemy.Ai005ParrotSlowAccelPx).IsEqual(0.01f);
        AssertFloat(PirateEnemy.Ai005ParrotGridPx).IsEqual(8f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TargetLosSpeedAndFlag5CrossingAccelMatchVanilla()
    {
        // Target right with LOS: max 6, accel 0.1. Snapped delta (80,0,0).
        var fast = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(new Vector3(0f, 0f, 0f), new Vector3(80f, 0f, 0f), los: true));
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(fast.VelocityPx.Y).IsEqual(0f);
        AssertFloat(fast.VelocityPx.Z).IsEqual(0f);
        AssertInt(fast.FacingSign).IsEqual(1);
        AssertFloat(fast.RotationRadians).IsEqualApprox(-Mathf.Pi * 0.5f, 0.0001f);

        // Crossing zero toward +desired with flag5 adds a second accel step.
        var crossing = PirateEnemy.StepAi005ParrotState(State(vx: -1f),
            Ctx(new Vector3(0f, 0f, 0f), new Vector3(80f, 0f, 0f), los: true));
        AssertFloat(crossing.VelocityPx.X).IsEqualApprox(-0.8f, 0.0001f);

        // Target blocked by tiles (no LOS): slow max 2, accel 0.01; crossing zero
        // from -0.05 gets two 0.01 steps -> -0.03.
        var slow = PirateEnemy.StepAi005ParrotState(State(vx: -0.05f),
            Ctx(new Vector3(0f, 0f, 0f), new Vector3(80f, 0f, 0f), los: false));
        AssertFloat(slow.VelocityPx.X).IsEqualApprox(-0.03f, 0.0001f);

        // No target: also slow 2/.01, dead-target desired is (facing*max/2, +max/2 up).
        var noTarget = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(Vector3.Zero, Vector3.Zero, available: false, dead: true, los: false));
        AssertFloat(noTarget.VelocityPx.X).IsEqualApprox(0.01f, 0.0001f);
        AssertFloat(noTarget.VelocityPx.Y).IsEqualApprox(0.01f, 0.0001f);

        var deadFast = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(Vector3.Zero, new Vector3(80f, 0f, 0f), dead: true, los: true));
        AssertFloat(deadFast.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(deadFast.VelocityPx.Y).IsEqualApprox(0.1f, 0.0001f);
        var deadSlow = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(Vector3.Zero, new Vector3(80f, 0f, 0f), dead: true, los: false));
        AssertFloat(deadSlow.VelocityPx.X).IsEqualApprox(0.01f, 0.0001f);
        AssertFloat(deadSlow.VelocityPx.Y).IsEqualApprox(0.01f, 0.0001f);

        // Facing -1 dead target desired flips X to -.
        var deadLeft = PirateEnemy.StepAi005ParrotState(State(facing: -1),
            Ctx(Vector3.Zero, new Vector3(80f, 0f, 0f), dead: true, los: true));
        AssertFloat(deadLeft.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(deadLeft.VelocityPx.Y).IsEqualApprox(0.1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ThreeAxisSteeringGridSnapAndNoWobbleMatchVanilla()
    {
        // 3D delta (24,0,32) -> desired (3.6,0,4.8); accel .1 each axis.
        var diagonal = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(new Vector3(0f, 0f, 0f), new Vector3(24f, 0f, 32f)));
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Z).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqual(0f);

        // 8 px grid snap: self (7,7) -> (0,0), target (15,7) -> (8,0).
        var snapped = PirateEnemy.StepAi005ParrotState(State(),
            Ctx(new Vector3(7f, 7f, 0f), new Vector3(15f, 7f, 0f)));
        AssertFloat(snapped.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(snapped.VelocityPx.Y).IsEqual(0f);
        AssertFloat(snapped.VelocityPx.Z).IsEqual(0f);

        // Same snapped cell: desired = current velocity, no steering change.
        var sameCell = PirateEnemy.StepAi005ParrotState(State(vx: 0.5f),
            Ctx(new Vector3(8f, 8f, 0f), new Vector3(15f, 15f, 0f)));
        AssertFloat(sameCell.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(sameCell.VelocityPx.Y).IsEqual(0f);

        // Parrot 252 has no wobble: Phase stays 0 and zero velocity does not drift.
        var stable = State();
        for (int i = 0; i < 10; i++)
            stable = PirateEnemy.StepAi005ParrotState(stable,
                Ctx(new Vector3(8f, 8f, 0f), new Vector3(15f, 15f, 0f)));
        AssertFloat(stable.Phase).IsEqual(0f);
        AssertFloat(stable.VelocityPx.X).IsEqual(0f);
        AssertFloat(stable.VelocityPx.Y).IsEqual(0f);
        AssertFloat(stable.VelocityPx.Z).IsEqual(0f);

        // Rotation generic branch uses screen -Godot Y: up velocity -> -pi,
        // left velocity -> +pi/2.
        var up = PirateEnemy.StepAi005ParrotState(State(vy: 1f),
            Ctx(new Vector3(8f, 8f, 0f), new Vector3(8f, 8f, 0f)));
        AssertFloat(up.RotationRadians).IsEqualApprox(-Mathf.Pi, 0.0001f);
        var left = PirateEnemy.StepAi005ParrotState(State(vx: -1f),
            Ctx(new Vector3(8f, 8f, 0f), new Vector3(8f, 8f, 0f)));
        AssertFloat(left.RotationRadians).IsEqualApprox(Mathf.Pi * 0.5f, 0.0001f);
        AssertInt(left.SpriteDirection).IsEqual(-1);
    }
}
