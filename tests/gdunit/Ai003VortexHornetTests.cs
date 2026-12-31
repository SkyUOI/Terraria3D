using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VORTEX-HORNET: profile + AI_003 special branch for VortexHornet
/// 427 (NPC.cs 48178-48202 localAI0/transform/dust, 49145-49188 speed branch,
/// 49467-49527 hover/jump branch, 76290-76294 hover gravity).
/// </summary>
[TestSuite]
public partial class Ai003VortexHornetTests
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
        bool aheadHeadBlocked = false, bool aheadTorsoBlocked = false,
        float horizontalDistance = 0f, float verticalDelta = 0f,
        bool centerLos = false, Vector3[]? neighbors = null,
        bool doorAhead = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            AheadHeadBlocked = aheadHeadBlocked,
            AheadTorsoBlocked = aheadTorsoBlocked,
            HorizontalDistanceToTargetPx = horizontalDistance,
            VerticalCenterDeltaPx = verticalDelta,
            TargetCenterDistancePx = 500f,
            DoorAhead = doorAhead,
            ExpertMode = false,
            LifeFraction = 1f,
            VortexHornetCenterLineOfSight = centerLos,
            VortexHornetNeighborDeltasPx = neighbors,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileSpeed6BranchDayImmunityAndGroundAi2Reset()
    {
        foreach (string id in new[] { "VortexHornet", "LunarEnemy_427" })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(6f);
            AssertFloat(alias.AccelPx).IsEqual(0.2f);
            AssertFloat(alias.Drag).IsEqual(0.8f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
            AssertBool(alias.HasVortexHornetHover).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        var profile = Enemy.ResolveAi003FighterProfile("VortexHornet");
        var s = Enemy.StepAi003FighterState(State(), profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(s.VelocityPx.Y).IsEqual(0f);
        AssertFloat(s.Rotation).IsEqual(0f);
        foreach (int _ in new int[29])
            s = Enemy.StepAi003FighterState(s, profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(6f, 0.0001f);

        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, 0f, 0f)), profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(5.6f, 0.0001f);

        var reverse = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-2f, 0f, 0f)), profile, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-1.8f, 0.0001f);

        // Airborne default gravity .3 / maxFall 10 when ai2 != 1.
        var air = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2f, -1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox(2.2f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-1.3f, 0.0001f);
        AssertFloat(air.Rotation).IsEqualApprox(0.22f, 0.0001f);

        // Day-immune NotDiscouraged branch.
        var dayChase = Enemy.StepAi003FighterState(
            State(), profile, Ctx(dayAboveSurface: true));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();

        // flag10 stuck counter and justHit reset.
        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var hit = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(justHit: true, moved: false));
        AssertFloat(hit.Ai3).IsEqual(0f);

        // Grounded velocity.Y == 0 resets ai2/rotation; flag8=false ignores doors.
        var groundedReset = State(ai1: 5f, ai2: 59f);
        groundedReset.Rotation = 1.5f;
        var reset = Enemy.StepAi003FighterState(
            groundedReset, profile, Ctx(doorAhead: true));
        AssertFloat(reset.Ai2).IsEqual(0f);
        AssertFloat(reset.Rotation).IsEqual(0f);
        AssertFloat(reset.Ai1).IsEqual(5f);
        AssertBool(reset.DoorInteractRequested).IsFalse();

        // Facing -X reverses signed velocity.X for rotation.
        var left = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left, velocity: new Vector3(-2f, -1f, 0f)),
            profile, Ctx(targetHeading: Vector3.Left, onFloor: false));
        AssertFloat(left.VelocityPx.X).IsEqualApprox(-2.2f, 0.0001f);
        AssertFloat(left.Rotation).IsEqualApprox(-0.22f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HoverSteeringVerticalGravityAndNeighborSeparation()
    {
        var profile = Enemy.ResolveAi003FighterProfile("VortexHornet");

        // Hover ai2==1, target above >20px: vx +0.2 speed branch then
        // +.015 steering, vy +.15 steering, hover gravity .1.
        var up = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 100f, verticalDelta: 100f,
                centerLos: true));
        AssertFloat(up.VelocityPx.X).IsEqualApprox(4.215f, 0.0001f);
        AssertFloat(up.VelocityPx.Y).IsEqualApprox(1.05f, 0.0001f);
        AssertFloat(up.Rotation).IsEqualApprox(0.42f, 0.0001f);

        // Target below >20px: falling vy damps, then steer down -.15.
        var down = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, -1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 100f, verticalDelta: -100f,
                centerLos: true));
        AssertFloat(down.VelocityPx.X).IsEqualApprox(4.215f, 0.0001f);
        AssertFloat(down.VelocityPx.Y).IsEqualApprox(-1.25f, 0.0001f);

        // Moving backward horizontally damps x.98 then accelerates +.015.
        var away = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-2f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 100f, verticalDelta: 0f,
                centerLos: true));
        AssertFloat(away.VelocityPx.X).IsEqualApprox(-1.749f, 0.0001f);
        AssertFloat(away.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(away.Rotation).IsEqualApprox(-0.18f, 0.0001f);

        // Inside horizontal deadzone (<=20px) no +.015 steer.
        var deadzone = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 10f, verticalDelta: 0f,
                centerLos: true));
        AssertFloat(deadzone.VelocityPx.X).IsEqualApprox(4.2f, 0.0001f);
        AssertFloat(deadzone.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);

        // Horizontal speed clamps to +-6 while hovering (speed branch does
        // not floor-drag while vertical velocity is nonzero).
        var clamp = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6.5f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 100f, verticalDelta: 0f,
                centerLos: true));
        AssertFloat(clamp.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(clamp.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);

        // Hover gravity is .1 maxFall 4; non-hover gravity is .3 maxFall 10.
        var hoverFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -3.95f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, centerLos: false));
        AssertFloat(hoverFall.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(hoverFall.VelocityPx.Y).IsEqualApprox(-4f, 0.0001f);

        var normalFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f), ai2: 0f), profile,
            Ctx(onFloor: false, centerLos: false));
        AssertFloat(normalFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Neighbor separation: offset (20, -10) px (<40 Manhattan) pushes
        // horizontally away (-.05 X) and vertically away (+.05 Y because
        // the neighbor is below), then hover gravity .1 applies.
        var sepNear = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 0f, verticalDelta: 0f,
                centerLos: true,
                neighbors: new[] { new Vector3(20f, -10f, 0f) }));
        AssertFloat(sepNear.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(sepNear.VelocityPx.Y).IsEqualApprox(0.95f, 0.0001f);

        // Exactly 40px Manhattan separation is ignored.
        var sepFar = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 0f, verticalDelta: 0f,
                centerLos: true,
                neighbors: new[] { new Vector3(20f, -20f, 0f) }));
        AssertFloat(sepFar.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(sepFar.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);

        // Zero flat delta mirrors vanilla else branch pushing +X,
        // and a neighbor above pushes the hoverer downward.
        var sepAbove = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false, horizontalDistance: 0f, verticalDelta: 0f,
                centerLos: true,
                neighbors: new[] { new Vector3(0f, 10f, 0f) }));
        AssertFloat(sepAbove.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(sepAbove.VelocityPx.Y).IsEqualApprox(0.85f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JumpTriggerThresholdLoSAndMidairScan()
    {
        var profile = Enemy.ResolveAi003FighterProfile("VortexHornet");

        // Grounded when player center is >114px above (+114 = 100 + 14):
        // jump to vy +5 Godot-up, ai2=1, hover gravity .1 -> 4.9.
        var jump = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(verticalDelta: 114.1f, centerLos: true));
        AssertFloat(jump.Ai2).IsEqual(1f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(4.9f, 0.0001f);
        AssertFloat(jump.Rotation).IsEqual(0f);
        AssertBool(jump.JumpedThisTick).IsTrue();

        // Exact 114px does not trigger (strict < on vanilla screen top).
        var boundary = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(verticalDelta: 114f, centerLos: true));
        AssertFloat(boundary.Ai2).IsEqual(0f);
        AssertFloat(boundary.VelocityPx.Y).IsEqual(0f);
        AssertBool(boundary.JumpedThisTick).IsFalse();

        var noLos = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(verticalDelta: 200f, centerLos: false));
        AssertFloat(noLos.Ai2).IsEqual(0f);
        AssertFloat(noLos.VelocityPx.Y).IsEqual(0f);

        // Honoring flag=true ground scan without floor under feet: the
        // upward velocity is zeroed, but ai2 stays 1 and hover gravity .1
        // then yields velocity.Y = -0.1 (Godot down).
        var airborneTrigger = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -1f, 0f)), profile,
            Ctx(onFloor: false, verticalDelta: 200f, centerLos: true));
        AssertFloat(airborneTrigger.Ai2).IsEqual(1f);
        AssertFloat(airborneTrigger.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(airborneTrigger.VelocityPx.Y).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(airborneTrigger.Rotation).IsEqualApprox(0.02f, 0.0001f);
        AssertBool(airborneTrigger.JumpedThisTick).IsTrue();

        // Normal grounded obstacle jumps still work while ai2==0.
        var obstacle = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true));
        AssertBool(obstacle.JumpedThisTick).IsTrue();
        AssertFloat(obstacle.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MetaTransformDustAndKnockbackScaling()
    {
        AssertInt(LunarEnemy.LunarAi003HornetNpcId).IsEqual(427);
        AssertFloat(LunarEnemy.LunarAi003HornetBaseKnockbackResist)
            .IsEqual(0.5f);
        AssertFloat(LunarEnemy.LunarAi003HornetTransformThreshold)
            .IsEqual(1200f);
        AssertInt(LunarEnemy.LunarAi003HornetTransformMinCellX).IsEqual(-2);
        AssertInt(LunarEnemy.LunarAi003HornetTransformMinCellY).IsEqual(-3);
        AssertInt(LunarEnemy.LunarAi003HornetTransformSpan).IsEqual(5);

        // localAI0 += 1 + |vx|/2; threshold 1200 requires clear space + host.
        var meta = new LunarEnemy.LunarAi003HornetMetaState
        {
            LocalAi0 = 100f,
        };
        meta = LunarEnemy.StepLunarAi003HornetMeta(meta,
            new LunarEnemy.LunarAi003HornetMetaContext
            {
                VelocityXPx = -4f,
                SpaceClear = false,
                IsClient = false,
            });
        AssertFloat(meta.LocalAi0).IsEqual(103f);
        AssertBool(meta.TransformRequested).IsFalse();

        // 1196 + 1 + 3 = 1200, clear/host -> transform and reset localAI0.
        meta = new LunarEnemy.LunarAi003HornetMetaState
        {
            LocalAi0 = 1196f,
        };
        meta = LunarEnemy.StepLunarAi003HornetMeta(meta,
            new LunarEnemy.LunarAi003HornetMetaContext
            {
                VelocityXPx = 6f,
                SpaceClear = true,
                IsClient = false,
            });
        AssertBool(meta.TransformRequested).IsTrue();
        AssertFloat(meta.LocalAi0).IsEqual(0f);

        // Blocked space: timer stays at 1200 and no transform.
        meta = new LunarEnemy.LunarAi003HornetMetaState
        {
            LocalAi0 = 1196f,
        };
        meta = LunarEnemy.StepLunarAi003HornetMeta(meta,
            new LunarEnemy.LunarAi003HornetMetaContext
            {
                VelocityXPx = 6f,
                SpaceClear = false,
                IsClient = false,
            });
        AssertBool(meta.TransformRequested).IsFalse();
        AssertFloat(meta.LocalAi0).IsEqual(1200f);

        // Client never transforms even with clear space.
        meta = new LunarEnemy.LunarAi003HornetMetaState
        {
            LocalAi0 = 1199f,
        };
        meta = LunarEnemy.StepLunarAi003HornetMeta(meta,
            new LunarEnemy.LunarAi003HornetMetaContext
            {
                VelocityXPx = 2f,
                SpaceClear = true,
                IsClient = true,
            });
        AssertBool(meta.TransformRequested).IsFalse();
        AssertFloat(meta.LocalAi0).IsEqual(1201f);

        // Dust denominators 32 / 16 / 6 / 2 / 1.
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(0f))
            .IsEqual(32);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(359.9f))
            .IsEqual(32);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(360f))
            .IsEqual(16);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(719f))
            .IsEqual(16);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(720f))
            .IsEqual(6);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(1079f))
            .IsEqual(6);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(1080f))
            .IsEqual(2);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(1439f))
            .IsEqual(2);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(1440f))
            .IsEqual(1);
        AssertInt(LunarEnemy.LunarAi003HornetDustRateDenominator(3000f))
            .IsEqual(1);

        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetKnockbackResist(null))
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetKnockbackResist("Classic"))
            .IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetKnockbackResist("Expert"))
            .IsEqualApprox(0.45f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetKnockbackResist("Master"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003HornetKnockbackResist("Legendary"))
            .IsEqualApprox(0.4f, 0.0001f);
    }
}
