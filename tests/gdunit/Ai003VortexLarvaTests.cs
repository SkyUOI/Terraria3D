using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VORTEX-LARVA: profile/NoJump behavior for NPC 428 through the
/// shared AI_003 pure core plus the type-428 localAI0/transform/rotation/dust
/// meta state machine (NPC.cs 48149-48176, 48920-48935, 49622-49627, 50487).
/// </summary>
[TestSuite]
public partial class Ai003VortexLarvaTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool onFloor = true, bool moved = true, bool justHit = false,
        bool discouraged = false, bool dayAboveSurface = false,
        bool aheadFootSolid = false, bool aheadTorsoBlocked = false,
        bool aheadHeadBlocked = false, bool aheadAboveHeadBlocked = false,
        bool stepUpPossible = false, bool ledgeNoFloor = false,
        bool targetAtOrAboveBottom = false, bool expertJump = false,
        float horizDist = 500f, float vertDelta = 0f,
        float targetCenterDist = 500f) => new()
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            AheadFootSolid = aheadFootSolid,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            AheadAboveHeadBlocked = aheadAboveHeadBlocked,
            StepUpPossible = stepUpPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            ExpertMode = expertJump,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            TargetCenterDistancePx = targetCenterDist,
            LifeFraction = 1f,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileSlowSpeedAndNoJumpGate()
    {
        var profile = Enemy.ResolveAi003FighterProfile("VortexLarva");
        AssertBool(profile.Valid).IsTrue();
        AssertFloat(profile.BaseMaxSpeedPx).IsEqual(0.5f);
        AssertFloat(profile.AccelPx).IsEqual(0.03f);
        AssertFloat(profile.Drag).IsEqual(0.7f);
        AssertBool(profile.DoorPushAllowed).IsFalse();
        AssertBool(profile.NoJump).IsTrue();
        AssertBool(profile.DayDiscouragedImmune).IsTrue();

        var alias = Enemy.ResolveAi003FighterProfile("LunarEnemy_428");
        AssertBool(alias.Valid).IsTrue();
        AssertBool(alias.NoJump).IsTrue();
        AssertFloat(alias.BaseMaxSpeedPx).IsEqual(0.5f);

        // Slow speed branch .5/.03/.7: +.03 per tick capped at .5.
        var s = Enemy.StepAi003FighterState(State(), profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.03f, 0.0001f);
        for (int i = 0; i < 25; i++)
            s = Enemy.StepAi003FighterState(s, profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);

        // Grounded overspeed (>0.5) drags x0.7 and skips acceleration.
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(0.7f, 0.0001f);

        // Airborne velocity is preserved without grounded drag.
        var air = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, -1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        // NoJump (vanilla flag5=false): obstacle/torso/head/ledge/expert jump
        // gates must not set upward velocity or JumpedThisTick.
        var head = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true, aheadAboveHeadBlocked: true));
        AssertFloat(head.VelocityPx.Y).IsEqual(0f);
        AssertBool(head.JumpedThisTick).IsFalse();
        var torso = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), profile,
            Ctx(aheadTorsoBlocked: true));
        AssertFloat(torso.VelocityPx.Y).IsEqual(0f);
        AssertBool(torso.JumpedThisTick).IsFalse();
        var ledge = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), profile,
            Ctx(ledgeNoFloor: true, targetAtOrAboveBottom: true));
        AssertFloat(ledge.VelocityPx.Y).IsEqual(0f);
        AssertBool(ledge.JumpedThisTick).IsFalse();
        var expert = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), profile,
            Ctx(expertJump: true));
        AssertFloat(expert.VelocityPx.Y).IsEqual(0f);
        AssertBool(expert.JumpedThisTick).IsFalse();
        // Rest hop (would be 5 px/tick for flag5=true profiles) is skipped.
        var rest = Enemy.StepAi003FighterState(
            State(ai3: 1f), profile, Ctx());
        AssertFloat(rest.VelocityPx.Y).IsEqual(0f);
        AssertBool(rest.JumpedThisTick).IsFalse();

        // flag10=true: stuck counter runs, justHit clears it.
        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var hit = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(justHit: true, moved: false));
        AssertFloat(hit.Ai3).IsEqual(0f);

        // DespawnEncouragement_NotDiscouraged: never discouraged during day,
        // but ai[3]>=60 idle branch still flags DespawnEncouraged on day surface.
        var dayChase = Enemy.StepAi003FighterState(
            State(), profile, Ctx(discouraged: false, dayAboveSurface: true));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.VelocityPx.X).IsEqualApprox(0.03f, 0.0001f);
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f), profile,
            Ctx(discouraged: false, dayAboveSurface: true));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LarvaMetaTimerTransformSpaceRotationAndDustRates()
    {
        AssertInt(LunarEnemy.LunarAi003LarvaNpcId).IsEqual(428);
        AssertFloat(LunarEnemy.LunarAi003LarvaTransformTicks).IsEqual(300f);
        AssertFloat(LunarEnemy.LunarAi003LarvaRotationFactor).IsEqual(0.08f);

        // Grounded resets rotation to 0; localAI[0] increments every tick.
        var meta = new LunarEnemy.LunarAi003LarvaMetaState { Rotation = 2f };
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 3f,
                Grounded = true,
                SpaceClear = false,
                IsClient = false,
            });
        AssertFloat(meta.LocalAi0).IsEqual(1f);
        AssertFloat(meta.Rotation).IsEqual(0f);
        AssertBool(meta.TransformRequested).IsFalse();

        // Airborne rotation += velocity.X * 0.08 each tick.
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 2f,
                Grounded = false,
                SpaceClear = false,
                IsClient = false,
            });
        AssertFloat(meta.LocalAi0).IsEqual(2f);
        AssertFloat(meta.Rotation).IsEqualApprox(0.16f, 0.0001f);
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 2f,
                Grounded = false,
                SpaceClear = false,
                IsClient = false,
            });
        AssertFloat(meta.LocalAi0).IsEqual(3f);
        AssertFloat(meta.Rotation).IsEqualApprox(0.32f, 0.0001f);

        // At localAI[0] 300 with clear 3x2 space and host: resets timer,
        // requests Transform(427), and returns before rotation update.
        meta = new LunarEnemy.LunarAi003LarvaMetaState
        {
            LocalAi0 = 299f,
            Rotation = 1f,
        };
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 5f,
                Grounded = false,
                SpaceClear = true,
                IsClient = false,
            });
        AssertBool(meta.TransformRequested).IsTrue();
        AssertFloat(meta.LocalAi0).IsEqual(0f);
        AssertFloat(meta.Rotation).IsEqual(1f);

        // Blocked space: timer stays at 300, no transform, rotation updates.
        meta = new LunarEnemy.LunarAi003LarvaMetaState
        {
            LocalAi0 = 299f,
            Rotation = 1f,
        };
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 5f,
                Grounded = false,
                SpaceClear = false,
                IsClient = false,
            });
        AssertBool(meta.TransformRequested).IsFalse();
        AssertFloat(meta.LocalAi0).IsEqual(300f);
        AssertFloat(meta.Rotation).IsEqualApprox(1.4f, 0.0001f);

        // Once space clears on the next tick, transform triggers at 301.
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 5f,
                Grounded = false,
                SpaceClear = true,
                IsClient = false,
            });
        AssertBool(meta.TransformRequested).IsTrue();
        AssertFloat(meta.LocalAi0).IsEqual(0f);
        AssertFloat(meta.Rotation).IsEqualApprox(1.4f, 0.0001f);

        // Client never transforms even with space clear.
        meta = new LunarEnemy.LunarAi003LarvaMetaState
        {
            LocalAi0 = 299f,
            Rotation = 0f,
        };
        meta = LunarEnemy.StepLunarAi003LarvaMeta(meta,
            new LunarEnemy.LunarAi003LarvaMetaContext
            {
                VelocityXPx = 0f,
                Grounded = false,
                SpaceClear = true,
                IsClient = true,
            });
        AssertBool(meta.TransformRequested).IsFalse();
        AssertFloat(meta.LocalAi0).IsEqual(300f);

        // Dust rate denominators: 16 / 8 / 4 / 2 / 1.
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(0f)).IsEqual(16);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(59.9f)).IsEqual(16);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(60f)).IsEqual(8);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(119f)).IsEqual(8);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(120f)).IsEqual(4);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(180f)).IsEqual(2);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(239f)).IsEqual(2);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(240f)).IsEqual(1);
        AssertInt(LunarEnemy.LunarAi003LarvaDustRateDenominator(300f)).IsEqual(1);
    }
}
