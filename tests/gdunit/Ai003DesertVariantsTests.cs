using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-DESERT-VARIANTS: pure AI_003 profiles and steering for desert
/// fighters 528/529 Desert Lamia, 530 Desert Scorpion Walk, 532 Desert Beast,
/// 534 Demon Tax Collector, 580 Walking Antlion, 508 Giant Walking Antlion,
/// 582 Larvae Antlion against NPC.cs 48689-49180, 49671-49682.
/// </summary>
[TestSuite]
public partial class Ai003DesertVariantsTests
{
    private static Enemy.Ai003FighterState State(Vector3? velocity = null,
        float localAi1 = 0f, float ai0 = 0f, float ai2 = 0f, float ai3 = 0f) =>
        new()
        {
            Ai0 = ai0,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi1 = localAi1,
            Heading = Vector3.Right,
            FacingSign = 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };

    private static Enemy.Ai003FighterContext Ctx(float horizDist = 100f,
        bool wallAvailable = false, bool onFloor = true) =>
        new()
        {
            TargetHeading = Vector3.Right,
            TargetValid = true,
            OnFloor = onFloor,
            MovedHorizontally = true,
            HorizontalDistanceToTargetPx = horizDist,
            TargetCenterDistancePx = 900f,
            LifeFraction = 1f,
            WallTransformAvailable = wallAvailable,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void DesertVariantProfilesMatchVanilla()
    {
        foreach (var id in new[] { "DesertLamiaLight", "DesertLamiaDark" })
        {
            var p = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(p.Valid).IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).IsEqual(3f);
            AssertFloat(p.AccelPx).IsEqual(0.07f);
            AssertFloat(p.Drag).IsEqual(0.8f);
            AssertBool(p.DayDiscouragedImmune).IsTrue();
            AssertBool(p.DoorPushAllowed).IsFalse();
            AssertBool(p.HasLamiaSteering).IsTrue();
        }
        var scorpion = Enemy.ResolveAi003FighterProfile("DesertScorpionWalk");
        AssertBool(scorpion.Valid).IsTrue();
        AssertFloat(scorpion.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(scorpion.AccelPx).IsEqual(0.07f);
        AssertFloat(scorpion.Drag).IsEqual(0.8f);
        AssertBool(scorpion.DayDiscouragedImmune).IsTrue();
        AssertBool(scorpion.DoorPushAllowed).IsFalse();
        AssertBool(scorpion.HasDesertScorpionWalk).IsTrue();

        var beast = Enemy.ResolveAi003FighterProfile("DesertBeast");
        AssertBool(beast.Valid).IsTrue();
        AssertFloat(beast.BaseMaxSpeedPx).IsEqual(5f);
        AssertFloat(beast.AccelPx).IsEqual(0.15f);
        AssertFloat(beast.Drag).IsEqual(0.98f);
        AssertBool(beast.DayDiscouragedImmune).IsTrue();
        AssertBool(beast.DoorPushAllowed).IsFalse();

        var tax = Enemy.ResolveAi003FighterProfile("DemonTaxCollector");
        AssertBool(tax.Valid).IsTrue();
        AssertFloat(tax.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(tax.AccelPx).IsEqual(0.07f);
        AssertFloat(tax.Drag).IsEqual(0.8f);
        AssertBool(tax.DayDiscouragedImmune).IsFalse();
        AssertBool(tax.DoorPushAllowed).IsTrue();
        AssertBool(tax.HasLamiaSteering).IsFalse();
        AssertBool(tax.HasWalkingAntlionSteering).IsFalse();
        AssertBool(tax.HasLarvaeAntlionSteering).IsFalse();

        foreach (var id in new[] { "WalkingAntlion", "GiantWalkingAntlion" })
        {
            var ant = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(ant.Valid).IsTrue();
            AssertBool(ant.DayDiscouragedImmune).IsTrue();
            AssertBool(ant.DoorPushAllowed).IsFalse();
            AssertBool(ant.HasWalkingAntlionSteering).IsTrue();
            AssertBool(ant.HasLarvaeAntlionSteering).IsFalse();
        }
        var larva = Enemy.ResolveAi003FighterProfile("LarvaeAntlion");
        AssertBool(larva.Valid).IsTrue();
        AssertBool(larva.DayDiscouragedImmune).IsTrue();
        AssertBool(larva.DoorPushAllowed).IsFalse();
        AssertBool(larva.HasLarvaeAntlionSteering).IsTrue();
        AssertBool(larva.HasWalkingAntlionSteering).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LamiaBeastAndTaxCollectorSteeringMatchVanilla()
    {
        // Lamia reversal while grounded and moving against facing: -1 -> *0.99
        // -> +0.07 = -0.92.
        var lamia = Enemy.StepAi003FighterState(State(new Vector3(-1f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("DesertLamiaLight"), Ctx());
        AssertFloat(lamia.VelocityPx.X).IsEqualApprox(-0.92f, 0.0001f);

        // Over max speed 3 on the floor: drag *0.8 -> 4.0 -> 3.2.
        var lamiaOver = Enemy.StepAi003FighterState(State(new Vector3(4f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("DesertLamiaDark"), Ctx());
        AssertFloat(lamiaOver.VelocityPx.X).IsEqualApprox(3.2f, 0.0001f);

        // Desert Beast accel .15 to cap 5; overspeed 6 *0.98 = 5.88.
        var beast = Enemy.StepAi003FighterState(State(),
            Enemy.ResolveAi003FighterProfile("DesertBeast"), Ctx());
        AssertFloat(beast.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        var beastOver = Enemy.StepAi003FighterState(State(new Vector3(6f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("DesertBeast"), Ctx());
        AssertFloat(beastOver.VelocityPx.X).IsEqualApprox(5.88f, 0.0001f);

        // Demon Tax Collector generic speed 1, accel .07, drag .8.
        var tax = Enemy.StepAi003FighterState(State(),
            Enemy.ResolveAi003FighterProfile("DemonTaxCollector"), Ctx());
        AssertFloat(tax.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var taxOver = Enemy.StepAi003FighterState(State(new Vector3(2f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("DemonTaxCollector"), Ctx());
        AssertFloat(taxOver.VelocityPx.X).IsEqualApprox(1.6f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WalkingAndLarvaeAntlionScaledSteeringMatchVanilla()
    {
        // Walking/Giant Walking Antlion from rest: (0*10 + 2.5)/11 = 0.2272727.
        var walk = Enemy.StepAi003FighterState(State(),
            Enemy.ResolveAi003FighterProfile("WalkingAntlion"), Ctx());
        AssertFloat(walk.VelocityPx.X).IsEqualApprox(2.5f / 11f, 0.0001f);

        // >2.75 tier: top 3.5, dragCount 90 -> (3*90+3.5)/91 = 3.0054945.
        var fast = Enemy.StepAi003FighterState(State(new Vector3(3f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("GiantWalkingAntlion"), Ctx());
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(273.5f / 91f, 0.0001f);

        // Grounded moving against facing with target >20 px away:
        // -1 *0.95 = -0.95, then *0.99 + 0.025 = -0.9155.
        var opposite = Enemy.StepAi003FighterState(State(new Vector3(-1f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("WalkingAntlion"), Ctx(horizDist: 100f));
        AssertFloat(opposite.VelocityPx.X).IsEqualApprox(-0.9155f, 0.0001f);

        // Target within 20 px: opposite branch skips *0.99+0.025 -> stays -0.95.
        var close = Enemy.StepAi003FighterState(State(new Vector3(-1f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("WalkingAntlion"), Ctx(horizDist: 10f));
        AssertFloat(close.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);

        // Airborne rising: abs(vy)=2 > gravity 0.3 multiplies dragCount by 3:
        // (0*30 + 2.5)/31 = 0.080645, then gravity -0.3 -> vy 1.7.
        var air = Enemy.StepAi003FighterState(State(new Vector3(0f, 2f, 0f)),
            Enemy.ResolveAi003FighterProfile("WalkingAntlion"), Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox(2.5f / 31f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(1.7f, 0.0001f);

        // Larvae Antlion >2.5 tier: top 3, dragCount 7+75=82;
        // (2.6*82 + 3)/83 = 2.6048193.
        var larvae = Enemy.StepAi003FighterState(State(new Vector3(2.6f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("LarvaeAntlion"), Ctx());
        AssertFloat(larvae.VelocityPx.X).IsEqualApprox(216.2f / 83f, 0.0001f);

        // >2 tier: top 2.75, dragCount 7+55=62; (2.1*62+2.75)/63.
        var mid = Enemy.StepAi003FighterState(State(new Vector3(2.1f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("LarvaeAntlion"), Ctx());
        AssertFloat(mid.VelocityPx.X).IsEqualApprox(132.95f / 63f, 0.0001f);

        // Base tier: top 2.25, dragCount 7; (1*7+2.25)/8 = 1.15625.
        var baseTier = Enemy.StepAi003FighterState(State(new Vector3(1f, 0f, 0f)),
            Enemy.ResolveAi003FighterProfile("LarvaeAntlion"), Ctx());
        AssertFloat(baseTier.VelocityPx.X).IsEqualApprox(1.15625f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DesertScorpionWalkWallTransformCooldownMatchesVanilla()
    {
        var profile = Enemy.ResolveAi003FighterProfile("DesertScorpionWalk");
        // Grounded, LocalAi1==0, walls+space available -> request transform and
        // set 12-tick cooldown. Vanilla Transform changes type to wall form
        // before line 49682, so the cooldown is NOT decremented on this tick.
        var trigger = Enemy.StepAi003FighterState(State(localAi1: 0f),
            profile, Ctx(wallAvailable: true));
        AssertBool(trigger.WallTransformRequested).IsTrue();
        AssertFloat(trigger.LocalAi1).IsEqual(12f);

        // Next tick request transient resets and cooldown decrements 12 -> 11.
        var cooldown = Enemy.StepAi003FighterState(trigger, profile,
            Ctx(wallAvailable: true));
        AssertBool(cooldown.WallTransformRequested).IsFalse();
        AssertFloat(cooldown.LocalAi1).IsEqual(11f);

        // No walls/space available: no request, cooldown clamps at zero.
        var blocked = Enemy.StepAi003FighterState(State(localAi1: 0f), profile,
            Ctx(wallAvailable: false));
        AssertBool(blocked.WallTransformRequested).IsFalse();
        AssertFloat(blocked.LocalAi1).IsEqual(0f);

        // Last cooldown tick decrements 1 -> 0 without retrigger; following
        // tick with LocalAi1==0 and space triggers again.
        var last = Enemy.StepAi003FighterState(State(localAi1: 1f), profile,
            Ctx(wallAvailable: true));
        AssertBool(last.WallTransformRequested).IsFalse();
        AssertFloat(last.LocalAi1).IsEqual(0f);
        var again = Enemy.StepAi003FighterState(last, profile,
            Ctx(wallAvailable: true));
        AssertBool(again.WallTransformRequested).IsTrue();
        AssertFloat(again.LocalAi1).IsEqual(12f);
    }
}
