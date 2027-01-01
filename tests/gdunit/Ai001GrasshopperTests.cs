using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI001-GRASSHOPPER: pure AI_001_Slimes movement rules for critter
/// NPC 377 Grasshopper and 446 GoldGrasshopper (NPC.cs AI_001 51423-51992):
/// chase flag3 within 200 px dry, ground charge +3, hop vy*0.9/vx*0.6,
/// fleeing direction+velocity reversal and solid-ceiling upward clamp.
/// </summary>
[TestSuite]
public partial class Ai001GrasshopperTests
{
    private static Enemy.Ai001SlimeState State(float ai0 = -100f,
        float ai2 = 1f, float vx = 0f, float vy = 0f,
        float headingX = 1f, int facing = 1) => new()
        {
            Ai0 = ai0,
            Ai1 = 0f,
            Ai2 = ai2,
            LocalAi0 = 0f,
            VelocityPx = new Vector3(vx, vy, 0f),
            Heading = new Vector3(headingX, 0f, 0f),
            FacingSign = facing,
        };

    private static Enemy.Ai001SlimeContext Ctx(bool onFloor = true,
        bool wet = false, bool chase = false, bool targetValid = true,
        Vector3 targetHeading = default, bool headBlocked = false) => new()
        {
            SelfPositionPx = Vector3.Zero,
            TargetHeading = targetHeading == default
                ? new Vector3(1f, 0f, 0f) : targetHeading,
            TargetValid = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            ChaseAllowed = chase,
            TargetAbove = false,
            ExpertMode = false,
            DistanceToTargetPx = 100f,
            LineOfSight = false,
            ExpandedLineOfSight = false,
            LifeFraction = 1f,
            HeadBlocked = headBlocked,
            NextInt = null,
        };

    private static Enemy.Ai001SlimeState Step(Enemy.Ai001SlimeState state,
        Enemy.Ai001SlimeContext ctx) =>
        Enemy.StepAi001SlimeState(state, Enemy.Ai001SlimeKind.Grasshopper, ctx);

    [TestCase]
    [RequireGodotRuntime]
    public void GrasshopperKindChargeAndRangeConstantsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsGrasshopperType("Grasshopper")).IsTrue();
        AssertBool(AmbientCritter.IsGrasshopperType("GoldGrasshopper")).IsTrue();
        AssertBool(AmbientCritter.IsGrasshopperType("Bunny")).IsFalse();
        AssertFloat(AmbientCritter.GrasshopperPlayerFleeRangePx).IsEqual(200f);
        AssertFloat(AmbientCritter.GrasshopperWidthPx).IsEqual(14f);
        AssertFloat(AmbientCritter.GrasshopperHeightPx).IsEqual(10f);

        AssertInt((int)Enemy.ResolveAi001SlimeKind("Grasshopper"))
            .IsEqual((int)Enemy.Ai001SlimeKind.Grasshopper);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("GoldGrasshopper"))
            .IsEqual((int)Enemy.Ai001SlimeKind.Grasshopper);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Grasshopper))
            .IsEqual(3f);
        AssertFloat(Enemy.Ai001JumpThreshold(Enemy.Ai001SlimeKind.Grasshopper))
            .IsEqual(Enemy.Ai001DefaultJumpThreshold);
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Grasshopper)).IsFalse();
        AssertBool(Enemy.Ai001TypeCanContainItems("Grasshopper")).IsFalse();
        AssertBool(Enemy.Ai001TypeCanContainItems("GoldGrasshopper")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundChargeAddsThreeAndFirstTickStartsAtMinus100()
    {
        // ai[2]==0 resets ai[0]=-100, ai[2]=1, then grounded tick adds base 1 + 3 = 4.
        var first = Step(State(ai0: 0f, ai2: 0f), Ctx());
        AssertFloat(first.Ai2).IsEqual(1f);
        AssertFloat(first.Ai0).IsEqual(-96f);

        // Full-life dry day grounded with no chase: +4 per tick.
        var noChase = Step(State(ai0: -50f), Ctx());
        AssertFloat(noChase.Ai0).IsEqual(-46f);

        // Chase flag3 adds the extra +1 as well: 1 + 1 + 3 = 5 per tick.
        var chase = Step(State(ai0: -50f), Ctx(chase: true));
        AssertFloat(chase.Ai0).IsEqual(-45f);

        // Ground friction x0.8 and snap below 0.1.
        var friction = Step(State(ai0: -50f, vx: 1f), Ctx());
        AssertFloat(friction.VelocityPx.X).IsEqualApprox(0.8f, 0.0001f);
        var snap = Step(State(ai0: -50f, vx: 0.1f), Ctx());
        AssertFloat(snap.VelocityPx.X).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LowAndHighHopsScaleBy090And060AndFlipWhenFleeing()
    {
        // Low band ai[0] crossing >=0: vy=6*0.9=5.4, vx=(0+2)*0.6=1.2, ai0=-1120.
        var low = Step(State(ai0: -4f), Ctx());
        AssertBool(low.JumpedThisTick).IsTrue();
        AssertInt(low.JumpBand).IsEqual(1);
        AssertFloat(low.VelocityPx.Y).IsEqualApprox(5.1f, 0.0001f);
        AssertFloat(low.VelocityPx.X).IsEqualApprox(1.2f, 0.0001f);
        AssertFloat(low.Ai0).IsEqual(-1120f);
        AssertInt(low.FacingSign).IsEqual(1);
        AssertFloat(low.Heading.X).IsEqual(1f);

        // Low hop while fleeing: direction flips, horizontal sign flips.
        var lowChase = Step(State(ai0: -4f), Ctx(chase: true));
        AssertBool(lowChase.JumpedThisTick).IsTrue();
        AssertFloat(lowChase.VelocityPx.Y).IsEqualApprox(5.1f, 0.0001f);
        AssertFloat(lowChase.VelocityPx.X).IsEqualApprox(-1.2f, 0.0001f);
        AssertInt(lowChase.FacingSign).IsEqual(-1);
        AssertFloat(lowChase.Heading.X).IsEqual(-1f);
        AssertFloat(lowChase.Ai0).IsEqual(-1120f);

        // High band [num54*2, num54*1.5]: vy=8*0.9=7.2, vx=3*0.6=1.8, ai0=-200.
        var high = Step(State(ai0: -1504f), Ctx());
        AssertBool(high.JumpedThisTick).IsTrue();
        AssertInt(high.JumpBand).IsEqual(3);
        AssertFloat(high.VelocityPx.Y).IsEqualApprox(6.9f, 0.0001f);
        AssertFloat(high.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(high.Ai0).IsEqual(-200f);

        // High hop fleeing flips both; facing/heading updated.
        var highChase = Step(State(ai0: -1505f), Ctx(chase: true));
        AssertFloat(highChase.VelocityPx.Y).IsEqualApprox(6.9f, 0.0001f);
        AssertFloat(highChase.VelocityPx.X).IsEqualApprox(-1.8f, 0.0001f);
        AssertInt(highChase.FacingSign).IsEqual(-1);
        AssertFloat(highChase.Heading.X).IsEqual(-1f);
        AssertFloat(highChase.Ai0).IsEqual(-200f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SolidCeilingClampsUpwardSpeedToSixAndLandingAnchorFlips()
    {
        // Head tile above center blocks during a high hop: 7.2 + 10 > 16 -> 6.
        var ceiling = Step(State(ai0: -1504f), Ctx(headBlocked: true));
        AssertFloat(ceiling.VelocityPx.Y).IsEqualApprox(5.7f, 0.0001f);
        AssertFloat(ceiling.VelocityPx.X).IsEqualApprox(1.8f, 0.0001f);

        // Low hop 5.4 + 10 = 15.4 <= 16 is not clamped by a head tile.
        var lowCeiling = Step(State(ai0: -4f), Ctx(headBlocked: true));
        AssertFloat(lowCeiling.VelocityPx.Y).IsEqualApprox(5.1f, 0.0001f);

        // Grounded at launch anchor (ai[3] == position.X): flip heading and ai[2]=200.
        var anchored = State(ai0: -50f, ai2: 1f);
        anchored.AnchorPx = Vector3.Zero;
        anchored.HasAnchor = true;
        var landed = Step(anchored, Ctx());
        AssertInt(landed.FacingSign).IsEqual(-1);
        AssertFloat(landed.Heading.X).IsEqual(-1f);
        AssertFloat(landed.Ai2).IsEqual(200f);

        // Airborne without floor applies gravity 0.3 (cap 10) and no hop.
        var airborne = Step(State(ai0: -50f, vy: 0f), Ctx(onFloor: false));
        AssertFloat(airborne.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
        AssertBool(airborne.JumpedThisTick).IsFalse();
        AssertFloat(airborne.Ai0).IsEqual(-50f);

        // Wet generic slime buoyancy rises and clamps; grasshopper type has no extra wet branch.
        var wet = Step(State(ai0: -50f, vy: 0f), Ctx(wet: true));
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(2.2f, 0.0001f);
        AssertFloat(wet.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
    }
}
