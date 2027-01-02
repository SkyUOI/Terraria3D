using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-MOON-EVENT-GROUND: pure vanilla AI_003 profiles and special
/// branches for Scarecrow 305-314, Splinterling 326, Zombie Elf 338-340,
/// Gingerbread Man 342, Yeti 343, Nutcracker 348/349 and Krampus 351.
/// </summary>
[TestSuite]
public partial class MoonEventEnemyAi003Tests
{
    private static Enemy.Ai003FighterContext Ctx(bool onFloor = true,
        bool moved = true, bool justHit = false, Vector3? targetHeading = null,
        Vector3? velocity = null) => new()
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = true,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            TargetAtOrAboveBottom = true,
            HorizontalDistanceToTargetPx = 300f,
            VerticalCenterDeltaPx = 0f,
            TargetCenterDistancePx = 300f,
            LifeFraction = 1f,
        };

    private static Enemy.Ai003FighterState BaseState(Vector3 velocityPx) => new()
    {
        Heading = Vector3.Right,
        FacingSign = 1,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void MoonProfilesMatchVanillaSpeedTableAndFlags()
    {
        var rows = new (string Name, float Speed, bool Hop, bool Spin, bool Door)[]
        {
            ("MoonEnemy_305", 2f, true, false, false),
            ("MoonEnemy_306", 1.25f, true, false, false),
            ("MoonEnemy_307", 2.25f, true, false, false),
            ("MoonEnemy_308", 1.5f, true, false, false),
            ("MoonEnemy_309", 1f, true, false, false),
            ("MoonEnemy_310", 2f, false, false, true),
            ("MoonEnemy_311", 1.25f, false, false, true),
            ("MoonEnemy_312", 2.25f, false, false, true),
            ("MoonEnemy_313", 1.5f, false, false, true),
            ("MoonEnemy_314", 1f, false, false, true),
            ("MoonEnemy_326", 2f, false, false, true),
            ("MoonEnemy_338", 1.75f, false, false, true),
            ("MoonEnemy_339", 1.25f, false, false, true),
            ("MoonEnemy_340", 2f, false, false, true),
            ("MoonEnemy_342", 1.5f, false, false, true),
            ("MoonEnemy_343", 2f, false, false, false),
            ("MoonEnemy_348", 2f, false, false, false),
            ("MoonEnemy_349", 6f, false, true, false),
            ("MoonEnemy_351", 2f, false, false, false),
        };
        foreach (var row in rows)
        {
            var profile = Enemy.ResolveAi003FighterProfile(row.Name);
            AssertBool(profile.Valid).OverrideFailureMessage(row.Name + " profile invalid").IsTrue();
            AssertFloat(profile.BaseMaxSpeedPx).OverrideFailureMessage(row.Name + " speed").IsEqualApprox(row.Speed, 0.001f);
            AssertFloat(profile.AccelPx).IsEqualApprox(0.07f, 0.0001f);
            AssertFloat(profile.Drag).IsEqualApprox(0.8f, 0.0001f);
            AssertBool(profile.HasScarecrowHop).OverrideFailureMessage(row.Name + " hop flag").IsEqual(row.Hop);
            AssertBool(profile.HasSpinningNutcrackerSpeed).OverrideFailureMessage(row.Name + " spin flag").IsEqual(row.Spin);
            AssertBool(profile.DoorPushAllowed).OverrideFailureMessage(row.Name + " door flag").IsEqual(row.Door);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ScarecrowHopBranchGroundLeapFrictionAirSteerAndStandard()
    {
        // 305 max 2: grounded from rest — after x0.85 friction (0 < .3) hops
        // 7 px/tick with facing max-speed 2, then -0.3 gravity applied at end.
        var hopProfile = Enemy.ResolveAi003FighterProfile("MoonEnemy_305");
        var hop = Enemy.StepAi003FighterState(BaseState(Vector3.Zero), hopProfile, Ctx());
        AssertBool(hop.JumpedThisTick).IsTrue();
        AssertFloat(hop.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(6.7f, 0.0001f);

        // Mid-speed grounded friction 0.85 without jumping (no generic accel).
        var friction = Enemy.StepAi003FighterState(
            BaseState(new Vector3(1f, 0f, 0f)), hopProfile, Ctx());
        AssertBool(friction.JumpedThisTick).IsFalse();
        AssertFloat(friction.VelocityPx.X).IsEqualApprox(0.85f, 0.0001f);
        AssertFloat(friction.VelocityPx.Y).IsEqual(0f);

        // Air steer (v*10 + maxSpeed)/11; 307 max 2.25, vx -2 -> -1.613636.
        var airProfile = Enemy.ResolveAi003FighterProfile("MoonEnemy_307");
        var air = Enemy.StepAi003FighterState(
            BaseState(new Vector3(-2f, 5f, 0f)), airProfile,
            Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox((-20f + 2.25f) / 11f, 0.001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f);

        // 310 is standard speed-2 branch (no hop; generic +0.07 acceleration).
        var standardProfile = Enemy.ResolveAi003FighterProfile("MoonEnemy_310");
        var standard = Enemy.StepAi003FighterState(
            BaseState(Vector3.Zero), standardProfile, Ctx());
        AssertBool(standard.JumpedThisTick).IsFalse();
        AssertFloat(standard.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(standard.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpinningNutcrackerSpeedBranchAndGenericMoonSpeeds()
    {
        var spinProfile = Enemy.ResolveAi003FighterProfile("MoonEnemy_349");
        // Over-speed 8 -> only 0.8 drag (not generic double-drag). 
        var over = Enemy.StepAi003FighterState(
            BaseState(new Vector3(8f, 0f, 0f)), spinProfile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(6.4f, 0.0001f);
        AssertFloat(over.VelocityPx.Y).IsEqual(0f);

        // Wrong-way grounded velocity gets x0.99 then +0.07: -4 -> -3.89.
        var reverse = Enemy.StepAi003FighterState(
            BaseState(new Vector3(-4f, 0f, 0f)), spinProfile, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-3.89f, 0.0001f);

        // Mid-range 5.5 -> 5.57; exactly 6 stays 6 (strict >6 drag, <6 accel).
        var mid = Enemy.StepAi003FighterState(
            BaseState(new Vector3(5.5f, 0f, 0f)), spinProfile, Ctx());
        AssertFloat(mid.VelocityPx.X).IsEqualApprox(5.57f, 0.0001f);
        var atCap = Enemy.StepAi003FighterState(
            BaseState(new Vector3(6f, 0f, 0f)), spinProfile, Ctx());
        AssertFloat(atCap.VelocityPx.X).IsEqual(6f);

        // Airborne over-speed drag is skipped (requires velocity.Y == 0).
        var airborne = Enemy.StepAi003FighterState(
            BaseState(new Vector3(8f, 5f, 0f)), spinProfile, Ctx(onFloor: false));
        AssertFloat(airborne.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(airborne.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);

        // Standard moon profiles: 343 Yeti max 2, generic acceleration .07.
        var yeti = Enemy.ResolveAi003FighterProfile("MoonEnemy_343");
        var yetiStep = Enemy.StepAi003FighterState(
            BaseState(Vector3.Zero), yeti, Ctx());
        AssertFloat(yetiStep.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var yetiOver = Enemy.StepAi003FighterState(
            BaseState(new Vector3(8f, 0f, 0f)), yeti, Ctx());
        AssertFloat(yetiOver.VelocityPx.X).IsEqualApprox(6.4f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DaySurfaceMoonAi003SetsDespawnEncouragedFlag()
    {
        var profile = Enemy.ResolveAi003FighterProfile("MoonEnemy_305");
        var state = new Enemy.Ai003FighterState
        {
            Heading = Vector3.Left,
            FacingSign = -1,
            VelocityPx = Vector3.Zero,
        };
        var ctx = new Enemy.Ai003FighterContext
        {
            TargetHeading = Vector3.Right,
            TargetValid = true,
            Discouraged = true,
            DayAboveSurface = true,
            OnFloor = true,
            MovedHorizontally = false,
            TargetAtOrAboveBottom = true,
            HorizontalDistanceToTargetPx = 300f,
            VerticalCenterDeltaPx = 0f,
            TargetCenterDistancePx = 300f,
            LifeFraction = 1f,
        };
        var day = Enemy.StepAi003FighterState(state, profile, ctx);
        AssertBool(day.DespawnEncouraged).IsTrue();

        var nightCtx = ctx;
        nightCtx.Discouraged = false;
        nightCtx.DayAboveSurface = false;
        var night = Enemy.StepAi003FighterState(state, profile, nightCtx);
        AssertBool(night.DespawnEncouraged).IsFalse();
    }
}
