using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-MIMIC-ICEMIMIC-AI025-JUMP: pure vanilla AI_025 Mimic / Ice Mimic rules.
/// </summary>
[TestSuite]
public partial class MimicAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void InitialOffsetAndForcedSurfaceDepthBandMatchVanilla()
    {
        AssertFloat(Enemy.MimicInitialXOffsetPx).IsEqual(8f);
        AssertFloat(Enemy.MimicInitialXOffsetWorld).IsEqualApprox(8f * 0.03125f, 0.00001f);
        AssertInt(Enemy.ResolveMimicDepthBand("Mimic", 2)).IsEqual(2);
        AssertInt(Enemy.ResolveMimicDepthBand("Mimic", 3)).IsEqual(3);
        AssertInt(Enemy.ResolveMimicDepthBand("IceMimic", 3)).IsEqual(1);
        AssertInt(Enemy.ResolveMimicDepthBand("PresentMimic", 2)).IsEqual(1);
        AssertInt(Enemy.ResolveMimicDepthBand("Other", 2)).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DormantWakeConditionsAndDepthBand()
    {
        var targetRight = new Vector3(300f, 0f, 0f);
        var dormant = new Enemy.MimicState { DepthBand = 1 };
        dormant = Enemy.StepMimicState(dormant, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(dormant.Awake).IsEqual(0f);
        AssertInt(dormant.FacingSign).IsEqual(1);
        AssertBool(dormant.Grounded).IsTrue();

        var near = new Enemy.MimicState { DepthBand = 1 };
        near = Enemy.StepMimicState(near, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: true);
        AssertFloat(near.Awake).IsEqual(1f);

        var hurt = new Enemy.MimicState { DepthBand = 1 };
        hurt = Enemy.StepMimicState(hurt, targetRight, grounded: true, damaged: true,
            playerInTriggerBox: false);
        AssertFloat(hurt.Awake).IsEqual(1f);

        var falling = new Enemy.MimicState { DepthBand = 1, VelocityPx = new Vector3(0f, -0.31f, 0f) };
        falling = Enemy.StepMimicState(falling, targetRight, grounded: false, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(falling.Awake).IsEqual(1f);

        var slowFall = new Enemy.MimicState { DepthBand = 1, VelocityPx = new Vector3(0f, -0.3f, 0f) };
        slowFall = Enemy.StepMimicState(slowFall, targetRight, grounded: false, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(slowFall.Awake).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundTimersAlternateJumpsAndAirControl()
    {
        var targetRight = new Vector3(300f, 0f, 0f);
        var ground = new Enemy.MimicState { Awake = 1f, DepthBand = 1, FacingSign = 1 };
        for (int i = 0; i < Enemy.MimicLowJumpDelayTicks - 1; i++)
        {
            ground = Enemy.StepMimicState(ground, targetRight, grounded: true, damaged: false,
                playerInTriggerBox: false);
        }
        AssertFloat(ground.GroundTimer).IsEqual(Enemy.MimicLowJumpDelayTicks - 1);
        AssertInt(ground.JumpCycle).IsEqual(0);
        ground = Enemy.StepMimicState(ground, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(ground.GroundTimer).IsEqual(0f);
        AssertInt(ground.JumpCycle).IsEqual(1);
        AssertFloat(ground.VelocityPx.X).IsEqual(3.5f);
        AssertFloat(ground.VelocityPx.Y).IsEqual(4f);

        for (int i = 0; i < Enemy.MimicHighJumpDelayTicks - 1; i++)
        {
            ground = Enemy.StepMimicState(ground, targetRight, grounded: true, damaged: false,
                playerInTriggerBox: false);
        }
        AssertInt(ground.JumpCycle).IsEqual(1);
        ground = Enemy.StepMimicState(ground, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertInt(ground.JumpCycle).IsEqual(0);
        AssertFloat(ground.VelocityPx.X).IsEqual(2.5f);
        AssertFloat(ground.VelocityPx.Y).IsEqual(8f);

        var damp = new Enemy.MimicState
        {
            Awake = 1f,
            DepthBand = 1,
            FacingSign = 1,
            VelocityPx = new Vector3(3f, 0f, -2f),
        };
        damp = Enemy.StepMimicState(damp, targetRight, grounded: true, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(damp.VelocityPx.X).IsEqualApprox(2.7f, 0.0001f);
        AssertFloat(damp.VelocityPx.Z).IsEqualApprox(-1.8f, 0.0001f);

        var targetZ = new Vector3(0f, 0f, 300f);
        var air = new Enemy.MimicState { Awake = 1f, DepthBand = 1, FacingSign = 1 };
        for (int i = 0; i < 10; i++)
        {
            air = Enemy.StepMimicState(air, targetZ, grounded: false, damaged: false,
                playerInTriggerBox: false);
        }
        AssertFloat(air.VelocityPx.Z).IsEqualApprox(1f, 0.0001f);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        air = Enemy.StepMimicState(air, targetZ, grounded: false, damaged: false,
            playerInTriggerBox: false);
        AssertFloat(air.VelocityPx.Z).IsEqualApprox(1f, 0.0001f);
    }
}
