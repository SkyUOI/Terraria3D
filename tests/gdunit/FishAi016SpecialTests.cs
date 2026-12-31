using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI016-FISH-SPECIAL: pure vanilla AI_016 coverage for Goldfish/
/// GoldGoldfish/Pupfish/Dolphin/Pufferfish no-chase swim, Pufferfish puff
/// timer/waterline, Dolphin jump/spout state machine, Orca caps/slide/rotation
/// and AnglerFish dry flop against NPC.cs 19934-20337.
/// </summary>
[TestSuite]
public partial class FishAi016SpecialTests
{
    private sealed class Scripted
    {
        private readonly System.Collections.Generic.Queue<int> _ints;
        public System.Collections.Generic.List<string> Log { get; } = [];
        public Scripted(params int[] ints) => _ints = new System.Collections.Generic.Queue<int>(ints);
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"{min},{maxExclusive}");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
    }

    private static Enemy.FishAi016State Step(Enemy.FishAi016State state,
        Enemy.FishAi016Kind kind, Vector3 toTarget, bool targetValid = true,
        bool wet = true, bool playerWet = true, bool canHit = true,
        bool collideH = false, bool collideV = false, Vector3 flop = default,
        bool justHit = false, bool hasWaterLine = false, float waterLineYpx = 0f,
        float centerYpx = 0f, float topYpx = 0f, bool canReachUp = false,
        Func<int, int, int>? nextInt = null) =>
        Enemy.StepFishAi016State(state, kind, toTarget, targetValid, wet, playerWet,
            canHit, collideH, collideV, flop, justHit, hasWaterLine, waterLineYpx,
            centerYpx, topYpx, canReachUp, nextInt);

    [TestCase]
    [RequireGodotRuntime]
    public void NoChaseFishUsePersistentHeadingAndNeverChaseWetPlayers()
    {
        // Target to the right and chaseable, but NoChase kind ignores the player
        // and accelerates along its own persisted Direction (-1, left).
        var fish = Step(new Enemy.FishAi016State
        {
            Direction = -1,
            VelocityPx = Vector3.Zero,
        }, Enemy.FishAi016Kind.NoChase, new Vector3(1000f, 500f, 0f),
            playerWet: true, canHit: true);
        AssertFloat(fish.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(fish.VelocityPx.Y).IsEqualApprox(-0.01f, 0.0001f);
        AssertInt(fish.Direction).IsEqual(-1);
        AssertFloat(fish.Ai0).IsEqual(1f);

        // Horizontal collision reverses velocity and direction, then steering
        // uses the flipped direction: +1.5 -> *-1 -> +1.5, +0.1 => 1.6, *0.95.
        var bounced = Step(new Enemy.FishAi016State
        {
            Direction = -1,
            VelocityPx = new Vector3(-1.5f, 0f, 0f),
        }, Enemy.FishAi016Kind.NoChase, new Vector3(1000f, 0f, 0f),
            playerWet: true, collideH: true);
        AssertFloat(bounced.VelocityPx.X).IsEqualApprox(1.52f, 0.0001f);
        AssertInt(bounced.Direction).IsEqual(1);
        AssertBool(bounced.NetUpdate).IsTrue();

        // Vertical collision reflects upward velocity and sets Ai0=1, then
        // oscillation/damp gives 1.8905 (same as the shared wet bounce rule).
        var bouncedY = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            VelocityPx = new Vector3(0f, -2f, 0f),
        }, Enemy.FishAi016Kind.NoChase, new Vector3(1000f, 0f, 0f),
            playerWet: true, collideV: true);
        AssertFloat(bouncedY.VelocityPx.Y).IsEqualApprox(1.8905f, 0.002f);
        AssertFloat(bouncedY.Ai0).IsEqual(1f);

        // Dolphin/Pufferfish also skip the wet chase check while in state 0 and
        // merely swim with +0.1 / oscillation (Dolphin horizontal cap 3).
        var dolphin = Step(new Enemy.FishAi016State
        {
            Direction = -1,
            VelocityPx = Vector3.Zero,
        }, Enemy.FishAi016Kind.Dolphin, new Vector3(1000f, 500f, 0f),
            playerWet: true, nextInt: (a, b) => 300);
        AssertFloat(dolphin.Ai2).IsEqual(0f);
        AssertFloat(dolphin.Ai3).IsEqual(1f);
        AssertFloat(dolphin.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(dolphin.VelocityPx.Y).IsEqualApprox(-0.01f, 0.0001f);

        var puffer = Step(new Enemy.FishAi016State
        {
            Direction = -1,
            VelocityPx = Vector3.Zero,
        }, Enemy.FishAi016Kind.Pufferfish, new Vector3(1000f, 500f, 0f),
            playerWet: true);
        AssertFloat(puffer.Ai2).IsEqual(0f);
        // LocalAi0 decays 0 -> -1, resets to 120 with NetUpdate.
        AssertFloat(puffer.LocalAi0).IsEqual(120f);
        AssertFloat(puffer.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PufferfishPuffTimerVelocityDampAndWaterlineMatchVanilla()
    {
        // Hit while unpuffed: ai[2]=1, localAI[0]=180, velocity*0.98 then
        // wet lift +0.3 (Godot Y-up) without a waterline.
        var hit = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            VelocityPx = new Vector3(10f, 0f, 0f),
        }, Enemy.FishAi016Kind.Pufferfish, new Vector3(100f, 0f, 0f),
            wet: true, justHit: true);
        AssertFloat(hit.Ai2).IsEqual(1f);
        AssertFloat(hit.LocalAi0).IsEqual(180f);
        AssertBool(hit.NetUpdate).IsTrue();
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(9.8f, 0.0001f);
        AssertFloat(hit.VelocityPx.Y).IsEqualApprox(0.3f, 0.0001f);

        // Wet/dry no-waterline lift clamps at +/-10 px/tick.
        var wetClamp = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 10f,
            Direction = 1,
            VelocityPx = new Vector3(0f, 10f, 0f),
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: true,
            justHit: false);
        AssertFloat(wetClamp.VelocityPx.Y).IsEqualApprox(10f, 0.0001f);
        var dryClamp = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 10f,
            Direction = 1,
            VelocityPx = new Vector3(0f, -10f, 0f),
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: false,
            justHit: false);
        AssertFloat(dryClamp.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Timer expiry while puffed clears ai[2] and resets localAI[0]=120;
        // justHit on the expiry tick re-puffs immediately.
        var expiry = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 1f,
            Direction = 1,
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: false,
            flop: new Vector3(0f, 4f, 0f));
        AssertFloat(expiry.Ai2).IsEqual(0f);
        AssertFloat(expiry.LocalAi0).IsEqual(120f);
        AssertBool(expiry.NetUpdate).IsTrue();
        AssertFloat(expiry.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);

        var reHit = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 1f,
            Direction = 1,
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: false,
            justHit: true);
        AssertFloat(reHit.Ai2).IsEqual(1f);
        AssertFloat(reHit.LocalAi0).IsEqual(120f);
        AssertFloat(reHit.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        // Already puffed and hit again while timer still running: justHit does
        // not refresh LocalAi0 until expiry (decrements to 11).
        var noRefresh = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 12f,
            Direction = 1,
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: false,
            justHit: true);
        AssertFloat(noRefresh.Ai2).IsEqual(1f);
        AssertFloat(noRefresh.LocalAi0).IsEqual(11f);

        // Waterline: center below line -> +0.4 lift, but clamped so top+5 does
        // not cross the surface. centerY 100, topY 108, waterLine 150: +0.4.
        var wlLift = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 10f,
            Direction = 1,
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: true,
            hasWaterLine: true, waterLineYpx: 150f, centerYpx: 100f,
            topYpx: 108f);
        AssertFloat(wlLift.VelocityPx.Y).IsEqualApprox(0.4f, 0.0001f);

        // Same but waterLine 112: top+5=113, clamp to 112-113=-1.
        var wlClamp = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 10f,
            Direction = 1,
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: true,
            hasWaterLine: true, waterLineYpx: 112f, centerYpx: 100f,
            topYpx: 108f);
        AssertFloat(wlClamp.VelocityPx.Y).IsEqualApprox(-1f, 0.0001f);

        // Center at/above the line (centerY >= waterLineY): velocity is kept
        // above the floor waterLine - (top+5). center 120, top 128, line 100:
        // floor = 100-133 = -33, while puffed velocity.Y 3*0.98=2.94 stays.
        var wlAbove = Step(new Enemy.FishAi016State
        {
            Ai2 = 1f,
            LocalAi0 = 10f,
            Direction = 1,
            VelocityPx = new Vector3(0f, 3f, 0f),
        }, Enemy.FishAi016Kind.Pufferfish, Vector3.Zero, wet: false,
            hasWaterLine: true, waterLineYpx: 100f, centerYpx: 120f,
            topYpx: 128f);
        AssertFloat(wlAbove.VelocityPx.Y).IsEqualApprox(2.94f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DolphinJumpSpoutStatesSoundAndExitMatchVanilla()
    {
        // Idle threshold roll 300 with Ai3=299 -> jump roll 1, canReachUp true
        // -> ai[2]=1 and the leap branch runs on the same tick: velY +=0.4 and
        // rotation = vanillaVy*direction*0.3 = -0.4*1*0.3 = -0.12 (direction 1).
        var rng = new Scripted(300, 1);
        var leap = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai2 = 0f,
            Ai3 = 299f,
        }, Enemy.FishAi016Kind.Dolphin, new Vector3(100f, 0f, 0f), wet: true,
            canReachUp: true, nextInt: rng.NextInt);
        AssertFloat(leap.Ai2).IsEqual(1f);
        AssertFloat(leap.Ai3).IsEqual(0f);
        AssertBool(leap.NetUpdate).IsTrue();
        AssertFloat(leap.VelocityPx.Y).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(leap.Rotation).IsEqualApprox(-0.12f, 0.0001f);
        AssertString(rng.Log[0]).IsEqual("300,1200");
        AssertString(rng.Log[1]).IsEqual("1,3");

        // canReachUp false forces ai[2]=2. With waterline present the same tick
        // snaps velY to clamp(waterLine-top, -0.5, 2)=2, rotation=-PI/5*dir,
        // velX *=0.95, Ai3 becomes 1 and NetUpdate true.
        var spout = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            VelocityPx = new Vector3(2f, 0f, 0f),
            Ai2 = 0f,
            Ai3 = 299f,
        }, Enemy.FishAi016Kind.Dolphin, new Vector3(100f, 0f, 0f), wet: true,
            canReachUp: false, hasWaterLine: true, waterLineYpx: 200f,
            centerYpx: 141f, topYpx: 150f,
            nextInt: new Scripted(300, 1).NextInt);
        AssertFloat(spout.Ai2).IsEqual(2f);
        AssertFloat(spout.Ai3).IsEqual(1f);
        AssertFloat(spout.VelocityPx.X).IsEqualApprox(1.9f, 0.0001f);
        AssertFloat(spout.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);
        AssertFloat(spout.Rotation).IsEqualApprox(-MathF.PI / 5f, 0.0001f);
        AssertBool(spout.NetUpdate).IsTrue();

        // Sound roll at Ai3 == 60 uses rand.Next(2)==0; both outcomes checked.
        var sound = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai2 = 2f,
            Ai3 = 59f,
        }, Enemy.FishAi016Kind.Dolphin, Vector3.Zero, wet: true,
            hasWaterLine: true, waterLineYpx: 200f, topYpx: 150f,
            nextInt: new Scripted(0).NextInt);
        AssertFloat(sound.Ai3).IsEqual(60f);
        AssertBool(sound.PlaySpoutSound).IsTrue();
        var silent = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai2 = 2f,
            Ai3 = 59f,
        }, Enemy.FishAi016Kind.Dolphin, Vector3.Zero, wet: true,
            hasWaterLine: true, waterLineYpx: 200f, topYpx: 150f,
            nextInt: new Scripted(1).NextInt);
        AssertFloat(silent.Ai3).IsEqual(60f);
        AssertBool(silent.PlaySpoutSound).IsFalse();

        // Ai3 reaching 300 exits spout: ai2=0, ai3=0, velY=-4 (Terraria +4 down
        // mapped to Godot -4) and NetUpdate true.
        var exit = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai2 = 2f,
            Ai3 = 299f,
            VelocityPx = new Vector3(2f, 0f, 0f),
        }, Enemy.FishAi016Kind.Dolphin, Vector3.Zero, wet: true,
            hasWaterLine: true, waterLineYpx: 200f, topYpx: 150f);
        AssertFloat(exit.Ai2).IsEqual(0f);
        AssertFloat(exit.Ai3).IsEqual(0f);
        AssertBool(exit.NetUpdate).IsTrue();
        AssertFloat(exit.VelocityPx.X).IsEqualApprox(1.9f, 0.0001f);
        AssertFloat(exit.VelocityPx.Y).IsEqualApprox(-4f, 0.0001f);

        // Leap out of water: dry branch rotates by +0.2 per tick, marks Ai3=1,
        // accumulates downward -0.3 gravity and exits on collision; entering
        // water with Ai3==1 clears to idle.
        var dryLeap = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai2 = 1f,
            Ai3 = 0f,
        }, Enemy.FishAi016Kind.Dolphin, Vector3.Zero, wet: false);
        AssertFloat(dryLeap.Rotation).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(dryLeap.Ai3).IsEqual(1f);
        AssertFloat(dryLeap.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
        var splash = Step(dryLeap, Enemy.FishAi016Kind.Dolphin, Vector3.Zero,
            wet: true);
        AssertFloat(splash.Ai2).IsEqual(0f);
        AssertFloat(splash.Ai3).IsEqual(0f);
        AssertBool(splash.NetUpdate).IsTrue();
        var collide = Step(new Enemy.FishAi016State { Ai2 = 2f, Ai3 = 5f },
            Enemy.FishAi016Kind.Dolphin, Vector3.Zero, wet: true, collideH: true,
            hasWaterLine: true, waterLineYpx: 200f, topYpx: 150f);
        AssertFloat(collide.Ai2).IsEqual(0f);
        AssertFloat(collide.Ai3).IsEqual(0f);
        AssertBool(collide.NetUpdate).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OrcaChaseSlideRotationAndAnglerDryFlopMatchVanilla()
    {
        // Orca follows Shark caps: 0.15 accel, 5/3 px/tick max.
        var orca = new Enemy.FishAi016State { Direction = 1 };
        for (int i = 0; i < 60; i++)
            orca = Step(orca, Enemy.FishAi016Kind.Orca, new Vector3(100f, 100f, 0f));
        AssertFloat(orca.VelocityPx.X).IsEqualApprox(5f, 0.001f);
        AssertFloat(orca.VelocityPx.Y).IsEqualApprox(3f, 0.001f);
        AssertFloat(orca.Ai0).IsEqual(0f);
        // Chase rotation uses the player-vector angle clamped to +/-0.3.
        AssertFloat(orca.Rotation).IsEqualApprox(0.3f, 0.001f);
        var downOrca = Step(new Enemy.FishAi016State { Direction = 1 },
            Enemy.FishAi016Kind.Orca, new Vector3(0f, -100f, 0f));
        AssertFloat(downOrca.Rotation).IsEqualApprox(-0.3f, 0.001f);
        // Facing left while chasing rotates by +PI then wraps to the +0.3 clamp.
        var leftOrca = Step(new Enemy.FishAi016State { Direction = 1 },
            Enemy.FishAi016Kind.Orca, new Vector3(-100f, 0f, 0f));
        AssertInt(leftOrca.Direction).IsEqual(-1);
        AssertFloat(leftOrca.Rotation).IsEqualApprox(0.3f, 0.001f);

        // Dry Orca slides (*0.94, stop below 0.2) and ignores flop impulse.
        var slide = Step(new Enemy.FishAi016State { Direction = 1 },
            Enemy.FishAi016Kind.Orca, Vector3.Zero, wet: false, playerWet: false,
            flop: new Vector3(2f, 4f, 0f));
        AssertFloat(slide.VelocityPx.X).IsEqual(0f);
        var sliding = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, Enemy.FishAi016Kind.Orca, Vector3.Zero, wet: false, playerWet: false,
            flop: new Vector3(2f, 4f, 0f));
        AssertFloat(sliding.VelocityPx.X).IsEqualApprox(0.94f, 0.0001f);
        AssertFloat(sliding.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
        AssertFloat(sliding.Rotation).IsEqualApprox(0.03f, 0.0001f);

        // Non-chase rotation = vanillaVelY * direction * 0.1 clamped +/-0.2.
        var wetNonChase = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            Ai0 = 1f,
            VelocityPx = new Vector3(0f, 3f, 0f),
        }, Enemy.FishAi016Kind.Orca, Vector3.Zero, wet: true, playerWet: false);
        AssertFloat(wetNonChase.Rotation).IsEqualApprox(-0.2f, 0.0001f);

        // AnglerFish (102) shares Shark's 5/3 chase caps but flops on dry land
        // instead of sliding (*0.94).
        var angler = new Enemy.FishAi016State { Direction = 1 };
        for (int i = 0; i < 60; i++)
            angler = Step(angler, Enemy.FishAi016Kind.Angler,
                new Vector3(100f, 100f, 0f));
        AssertFloat(angler.VelocityPx.X).IsEqualApprox(5f, 0.001f);
        AssertFloat(angler.VelocityPx.Y).IsEqualApprox(3f, 0.001f);
        var anglerDry = Step(new Enemy.FishAi016State
        {
            Direction = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, Enemy.FishAi016Kind.Angler, Vector3.Zero, wet: false, playerWet: false,
            flop: new Vector3(2f, 4f, 0f));
        AssertFloat(anglerDry.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertFloat(anglerDry.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);
    }
}
