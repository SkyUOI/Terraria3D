using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-SOLAR-CRAWLTIPEDE: pure tests for NPC 412 Crawltipede head,
/// 413 body and 414 tail (NPC.cs SetDefaults 12862-12912, spawn
/// 43504-43524, chain integrity 43526-43608, tail localAI 43735-43751,
/// 412 steering 43874-44189, segment follow 43951-43994).
/// </summary>
[TestSuite]
public partial class Ai006CrawltipedeTests
{
    private static LunarEnemy.Ai006CrawltipedeHeadState HeadState(
        Vector3? velocity = null) => new()
        {
            VelocityPx = velocity ?? Vector3.Zero,
        };

    private static LunarEnemy.Ai006CrawltipedeHeadContext HeadCtx(
        Vector2? self = null, Vector2? player = null,
        float playerTopY = 0f, bool floorFound = false,
        float floorTopY = 0f, Vector2[]? others = null) => new()
        {
            HorizontalAxis = Vector3.Right,
            TargetAvailable = true,
            SelfCenterScreenPx = self ?? Vector2.Zero,
            PlayerCenterScreenPx = player ?? Vector2.Zero,
            PlayerTopScreenYPx = playerTopY,
            FloorFound = floorFound,
            FloorTopScreenYPx = floorTopY,
            OtherHeadDeltasScreenPx = others ?? Array.Empty<Vector2>(),
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ConstantsAndSegmentSequence()
    {
        AssertInt(LunarEnemy.LunarAi006CrawltipedeHeadNpcId).IsEqual(412);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeBodyNpcId).IsEqual(413);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeTailNpcId).IsEqual(414);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeSegmentCount).IsEqual(30);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeBodyCount).IsEqual(29);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeLinkSpacingPx)
            .IsEqual(26f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeHitboxWidthPx)
            .IsEqual(20f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeTailTakenDamageMultiplier)
            .IsEqual(10f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeHeadMaxHealth)
            .IsEqual(10000f);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeHeadDefense)
            .IsEqual(1000);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeHeadContactDamage)
            .IsEqual(120);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeBodyContactDamage)
            .IsEqual(80);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeTailContactDamage)
            .IsEqual(50);
        AssertInt(LunarEnemy.LunarAi006CrawltipedeTailDefense).IsEqual(0);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeNormalMaxSpeedPx)
            .IsEqual(10f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeNormalAccelPx)
            .IsEqual(0.3f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeNoFloorMaxSpeedPx)
            .IsEqual(14f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeNoFloorAccelPx)
            .IsEqual(0.5f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeHoverAboveFloorPx)
            .IsEqual(800f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeHorizontalOffsetThresholdPx)
            .IsEqual(500f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeHorizontalOffsetPx)
            .IsEqual(600f);
        AssertFloat(LunarEnemy.LunarAi006CrawltipedeSegmentFollowRotationOffset)
            .IsEqual(1.57f);

        string[] types = LunarEnemy.BuildLunarAi006CrawltipedeSegmentTypes();
        AssertInt(types.Length).IsEqual(30);
        for (int i = 0; i < 29; i++)
            AssertString(types[i]).IsEqual("SolarCrawltipedeBody");
        AssertString(types[29]).IsEqual("SolarCrawltipedeTail");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SegmentFollowSnapAndRotation()
    {
        // Parent at origin, self at 100 px -> snapped to 26 px.
        Vector3 far = LunarEnemy.ComputeLunarAi006CrawltipedeSegmentPositionPx(
            Vector3.Zero, new Vector3(100f, 0f, 0f));
        AssertFloat(far.X).IsEqualApprox(26f, 0.0001f);
        AssertFloat(far.Y).IsEqual(0f);
        AssertFloat(far.Z).IsEqual(0f);
        // Self closer than 26 px is pushed to the opposite side of parent.
        Vector3 near = LunarEnemy.ComputeLunarAi006CrawltipedeSegmentPositionPx(
            Vector3.Zero, new Vector3(2f, 0f, 0f));
        AssertFloat(near.X).IsEqualApprox(26f, 0.0001f);
        // Zero distance is guarded (vanilla would NaN).
        Vector3 same = LunarEnemy.ComputeLunarAi006CrawltipedeSegmentPositionPx(
            Vector3.Zero, Vector3.Zero);
        AssertFloat(same.Length()).IsEqual(0f);
        // 3D diagonal snap keeps exactly 26 px to parent.
        Vector3 parent = new(3f, 4f, 0f);
        Vector3 moved = LunarEnemy.ComputeLunarAi006CrawltipedeSegmentPositionPx(
            parent, Vector3.Zero);
        AssertFloat(moved.DistanceTo(parent)).IsEqualApprox(26f, 0.001f);

        AssertFloat(LunarEnemy.ComputeLunarAi006CrawltipedeSegmentRotationRadians(
            new Vector2(10f, 0f), Vector2.Zero)).IsEqualApprox(1.57f, 0.001f);
        AssertFloat(LunarEnemy.ComputeLunarAi006CrawltipedeSegmentRotationRadians(
            new Vector2(-10f, 0f), Vector2.Zero))
            .IsEqualApprox(Mathf.Pi + 1.57f, 0.001f);
        AssertFloat(LunarEnemy.ComputeLunarAi006CrawltipedeSegmentRotationRadians(
            new Vector2(0f, -10f), Vector2.Zero))
            .IsEqualApprox(-Mathf.Pi / 2f + 1.57f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TailLocalAiCounterAndJustHitCharge()
    {
        // justHit sets localAI3=3 then the 0 -> 128 charge branch consumes one.
        var state = new LunarEnemy.Ai006CrawltipedeTailState();
        state = LunarEnemy.StepLunarAi006CrawltipedeTailState(state, true);
        AssertFloat(state.LocalAi2).IsEqual(128f);
        AssertFloat(state.LocalAi3).IsEqual(2f);

        // 8 ticks of -16 reach 0 and flip to -128.
        for (int i = 0; i < 7; i++)
            state = LunarEnemy.StepLunarAi006CrawltipedeTailState(
                state, false);
        AssertFloat(state.LocalAi2).IsEqual(16f);
        state = LunarEnemy.StepLunarAi006CrawltipedeTailState(state, false);
        AssertFloat(state.LocalAi2).IsEqual(-128f);

        // 8 ticks of +16 reach 0; next idle tick restarts +128 and spends charge.
        for (int i = 0; i < 8; i++)
            state = LunarEnemy.StepLunarAi006CrawltipedeTailState(
                state, false);
        AssertFloat(state.LocalAi2).IsEqual(0f);
        AssertFloat(state.LocalAi3).IsEqual(2f);
        state = LunarEnemy.StepLunarAi006CrawltipedeTailState(state, false);
        AssertFloat(state.LocalAi2).IsEqual(128f);
        AssertFloat(state.LocalAi3).IsEqual(1f);

        // justHit during positive decay keeps counting down and resets charges.
        var hit = new LunarEnemy.Ai006CrawltipedeTailState
        {
            LocalAi2 = 32f,
            LocalAi3 = 0f,
        };
        hit = LunarEnemy.StepLunarAi006CrawltipedeTailState(hit, true);
        AssertFloat(hit.LocalAi2).IsEqual(16f);
        AssertFloat(hit.LocalAi3).IsEqual(3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HeadSteeringNoFloorAndFloorModes()
    {
        // No floor: max 14 / accel .5. Target (64,0) quantizes to (64,0),
        // normalized to (14,0); zero velocity uses dominant-axis branch:
        // vx += .55, low-speed vertical nudge vy -= .5.
        var noFloor = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(), HeadCtx(
                player: new Vector2(64f, 0f)));
        AssertBool(noFloor.FloorFound).IsFalse();
        AssertFloat(noFloor.ActiveMaxSpeedPx).IsEqual(14f);
        AssertFloat(noFloor.ActiveAccelPx).IsEqual(0.5f);
        AssertFloat(noFloor.VelocityPx.X).IsEqualApprox(0.55f, 0.0001f);
        AssertFloat(noFloor.VelocityPx.Y).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(noFloor.RotationRadians).IsEqualApprox(
            Mathf.Atan2(-0.5f, 0.55f) + Mathf.Pi / 2f, 0.0001f);

        // Floor found: normal 10/.3.
        var floorCtx = HeadCtx(player: new Vector2(64f, 0f),
            floorFound: true, floorTopY: 0f, playerTopY: -1000f);
        // playerTop -1000 > floorTop-800 (-800) is false -> no hover target.
        var floorNoHover = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(), floorCtx);
        AssertBool(floorNoHover.FloorFound).IsTrue();
        AssertBool(floorNoHover.HoverTargetActive).IsFalse();
        AssertFloat(floorNoHover.ActiveMaxSpeedPx).IsEqual(10f);
        AssertFloat(floorNoHover.ActiveAccelPx).IsEqual(0.3f);
        AssertFloat(floorNoHover.VelocityPx.X).IsEqualApprox(0.33f, 0.0001f);
        AssertFloat(floorNoHover.VelocityPx.Y).IsEqualApprox(0.3f, 0.0001f);

        // Floor found & player top below target height -> hover 800px above
        // floor; horizontal diff 100 < 500 -> velocity.X > 0 selects +600.
        var hoverCtx = HeadCtx(self: new Vector2(0f, 100f),
            player: new Vector2(100f, -250f), playerTopY: -270f,
            floorFound: true, floorTopY: 500f);
        var hover = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(new Vector3(2f, 0f, 0f)), hoverCtx);
        AssertBool(hover.HoverTargetActive).IsTrue();
        AssertBool(hover.UsedFloorOffsetTarget).IsTrue();
        AssertFloat(hover.ActiveMaxSpeedPx).IsEqual(10f);
        // TargetX=700,targetY=-300; self (0,100): raw delta (700,-400);
        // quantization: snap(700)=688? 700/16=43.75 ->43*16=688;
        // snap(-300)=-288; self(0,96?) snap(100)=96;
        // qx=688, qy=-288-96=-384; steering with vx=2, vy=0:
        // same-sign via vx>0&&qx>0: vx<10? normalized q length...
        float qx = 688f;
        float qy = -384f;
        float qlen = Mathf.Sqrt(qx * qx + qy * qy);
        qx *= 10f / qlen;
        qy *= 10f / qlen;
        // Input speed 2 is below floor min clamp 10*0.7=7, then steering
        // accelerates toward normalized target qx=8.732 -> 7.3 and vy -= .3.
        float vx = 7f;
        float vy = 0f;
        if (vx < qx) vx += 0.3f;
        if (vy < qy) vy += 0.3f;
        else if (vy > qy) vy -= 0.3f;
        AssertFloat(hover.VelocityPx.X).IsEqualApprox(vx, 0.001f);
        AssertFloat(hover.VelocityPx.Y).IsEqualApprox(-vy, 0.001f);

        // Velocity clamp max 1.3x with no floor (14*1.3=18.2).
        var clampMax = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(new Vector3(100f, 0f, 0f)), HeadCtx());
        AssertFloat(clampMax.VelocityPx.X)
            .IsEqualApprox(18.2f, 0.0001f);
        // Velocity clamp min 0.7x with no floor (14*0.7=9.8).
        var clampMin = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(new Vector3(1f, 0f, 0f)), HeadCtx());
        AssertFloat(clampMin.VelocityPx.X)
            .IsEqualApprox(9.8f, 0.0001f);
        // Floor found clamps to 10*1.3=13 and 10*0.7=7.
        var floorClampMax = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(new Vector3(100f, 0f, 0f)),
            HeadCtx(floorFound: true, floorTopY: 0f, playerTopY: -1000f));
        AssertFloat(floorClampMax.VelocityPx.X)
            .IsEqualApprox(13f, 0.0001f);
        var floorClampMin = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(new Vector3(1f, 0f, 0f)),
            HeadCtx(floorFound: true, floorTopY: 0f, playerTopY: -1000f));
        AssertFloat(floorClampMin.VelocityPx.X)
            .IsEqualApprox(7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HeadSeparationUsesNearAndFloorRadii()
    {
        // No floor: near head within 60 px pushes target by 200 px; delta
        // (30,0) subtracts (200,0) from player target (0,0) => target -200;
        // quantized -192 -> normalized (14,0), dominating X branch gives
        // vx=-0.55 then low-speed vy-=0.5.
        var nearPush = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(), HeadCtx(others: new[] { new Vector2(30f, 0f) }));
        AssertFloat(nearPush.VelocityPx.X)
            .IsEqualApprox(-0.55f, 0.0001f);
        AssertFloat(nearPush.VelocityPx.Y).IsEqualApprox(0.5f, 0.0001f);
        // Beyond 60 px no push: zero target at rest drifts vx -= 0.5.
        var nearMiss = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(), HeadCtx(others: new[] { new Vector2(70f, 0f) }));
        AssertFloat(nearMiss.VelocityPx.X).IsEqualApprox(-0.5f, 0.0001f);
        AssertFloat(nearMiss.VelocityPx.Y).IsEqual(0f);

        // Floor found: radius 400/push 1000; delta (100,0) pushes target to
        // -1000, quantized -992 -> normalized -10; floor accel .3 branch:
        // vx=-0.3*1.1=-0.33, low-speed vy-=.3.
        var floorPush = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(),
            HeadCtx(floorFound: true, floorTopY: 0f,
                playerTopY: -1000f,
                others: new[] { new Vector2(100f, 0f) }));
        AssertFloat(floorPush.VelocityPx.X)
            .IsEqualApprox(-0.33f, 0.0001f);
        AssertFloat(floorPush.VelocityPx.Y).IsEqualApprox(0.3f, 0.0001f);
        // Floor found but 450 px away (>400) -> no push; zero target rest
        // goes to else branch vy<0? false then low-speed vx -= .3.
        var floorMiss = LunarEnemy.StepLunarAi006CrawltipedeHead(
            HeadState(),
            HeadCtx(floorFound: true, floorTopY: 0f,
                playerTopY: -1000f,
                others: new[] { new Vector2(450f, 0f) }));
        AssertFloat(floorMiss.VelocityPx.X).IsEqualApprox(-0.3f, 0.0001f);
        AssertFloat(floorMiss.VelocityPx.Y).IsEqual(0f);
    }
}
