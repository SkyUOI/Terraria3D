using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI111-DD2-LIGHTNING-BUG: pure vanilla AI_111 type-578 Lightning Bug
/// spawn fade, separation, movement modes, randomized Projectile 682 zap and
/// upward lift semantics.
/// </summary>
[TestSuite]
public partial class Ai111LightningBugTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        private readonly Queue<float> _floats;
        public List<string> Log { get; } = [];
        public Scripted(int[]? ints = null, float[]? floats = null)
        {
            _ints = new Queue<int>(ints ?? []);
            _floats = new Queue<float>(floats ?? []);
        }
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
        public float NextFloat()
        {
            Log.Add("F");
            return _floats.Count > 0 ? _floats.Dequeue() : 0f;
        }
    }

    private static OldOnesArmyEnemy.Ai111State State(float cx = 100f,
        float cy = 100f, float vx = 0f, float vy = 0f, int direction = 1,
        float localAi0 = 0f, float localAi1 = 60f, int alpha = 0)
    {
        var state = OldOnesArmyEnemy.InitialAi111State(cx, cy, direction);
        state.VelocityXPx = vx;
        state.VelocityYPx = vy;
        state.LocalAi0 = localAi0;
        state.LocalAi1 = localAi1;
        state.Alpha = alpha;
        return state;
    }

    private static OldOnesArmyEnemy.Ai111Context Ctx(float tx = 80f,
        float ty = 110f, bool canHit = true, bool solid = false,
        IReadOnlyList<Vector2>? peers = null) =>
        new()
        {
            HasTarget = true,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            CanHit = canHit,
            CenterTileSolid = solid,
            SameTypePeerCentersPx = peers,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai111ConstantsFadeAlphaAndSpawnSoundAtTick31MatchVanilla()
    {
        AssertInt(OldOnesArmyEnemy.Ai111NpcId).IsEqual(578);
        AssertFloat(OldOnesArmyEnemy.Ai111Pixel).IsEqual(0.03125f);
        AssertFloat(OldOnesArmyEnemy.Ai111WidthPx).IsEqual(30f);
        AssertFloat(OldOnesArmyEnemy.Ai111HeightPx).IsEqual(24f);
        AssertFloat(OldOnesArmyEnemy.Ai111DesiredSpeedPx).IsEqual(4f);
        AssertFloat(OldOnesArmyEnemy.Ai111FarRangePx).IsEqual(200f);
        AssertInt(OldOnesArmyEnemy.Ai111FarLerpDivisor).IsEqual(20);
        AssertFloat(OldOnesArmyEnemy.Ai111NearAimYThresholdPx).IsEqual(50f);
        AssertFloat(OldOnesArmyEnemy.Ai111NearUpAccelPx).IsEqual(0.03f);
        AssertFloat(OldOnesArmyEnemy.Ai111SlowDamp).IsEqual(0.96f);
        AssertFloat(OldOnesArmyEnemy.Ai111FireSpeedThresholdPx).IsEqual(1f);
        AssertInt(OldOnesArmyEnemy.Ai111FireHoldTicks).IsEqual(5);
        AssertInt(OldOnesArmyEnemy.Ai111FireCooldownTicks).IsEqual(30);
        AssertFloat(OldOnesArmyEnemy.Ai111AimOffsetXPx).IsEqual(20f);
        AssertFloat(OldOnesArmyEnemy.Ai111AimOffsetYPx).IsEqual(10f);
        AssertFloat(OldOnesArmyEnemy.Ai111RandomAimRangePx).IsEqual(25f);
        AssertInt(OldOnesArmyEnemy.Ai111SpreadHalfRange).IsEqual(20);
        AssertFloat(OldOnesArmyEnemy.Ai111SpreadScale).IsEqual(0.005f);
        AssertFloat(OldOnesArmyEnemy.Ai111ShotSpeedPx).IsEqual(10f);
        AssertFloat(OldOnesArmyEnemy.Ai111SecondSpreadDivisor).IsEqual(160f);
        AssertFloat(OldOnesArmyEnemy.Ai111RotationScale).IsEqual(0.1f);
        AssertFloat(OldOnesArmyEnemy.Ai111SeparationPushPx).IsEqual(0.1f);
        AssertFloat(OldOnesArmyEnemy.Ai111SeparationDistancePx).IsEqual(30f);
        AssertInt(OldOnesArmyEnemy.Ai111SpawnFadeTicks).IsEqual(60);
        AssertInt(OldOnesArmyEnemy.Ai111SpawnSoundTick).IsEqual(30);
        AssertInt(OldOnesArmyEnemy.Ai111AlphaStep).IsEqual(5);
        AssertFloat(OldOnesArmyEnemy.Ai111LiftAccelPx).IsEqual(0.2f);
        AssertFloat(OldOnesArmyEnemy.Ai111LiftMinVYPx).IsEqual(-10f);
        AssertInt(OldOnesArmyEnemy.Ai111ProjectileId).IsEqual(682);
        AssertInt(OldOnesArmyEnemy.Ai111ProjectileDamageClassic).IsEqual(50);
        AssertFloat(OldOnesArmyEnemy.Ai111ProjectileLifeSeconds).IsEqual(0.5f);
        AssertString(OldOnesArmyEnemy.Ai111ProjectileHitBuff).IsEqual("WitheredWeapon");

        AssertInt(OldOnesArmyEnemy.ResolveAi111ProjectileDamage("Journey")).IsEqual(25);
        AssertInt(OldOnesArmyEnemy.ResolveAi111ProjectileDamage("Classic")).IsEqual(50);
        AssertInt(OldOnesArmyEnemy.ResolveAi111ProjectileDamage("Expert")).IsEqual(100);
        AssertInt(OldOnesArmyEnemy.ResolveAi111ProjectileDamage("Master")).IsEqual(150);
        AssertInt(OldOnesArmyEnemy.ResolveAi111ProjectileDamage("Legendary")).IsEqual(150);

        var rng = new Scripted();
        var events = new OldOnesArmyEnemy.Ai111Events();
        var state = OldOnesArmyEnemy.InitialAi111State(100f, 100f);
        AssertInt(state.Direction).IsEqual(1);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.LocalAi1).IsEqual(0f);
        AssertInt(state.Alpha).IsEqual(0);

        // Target at aim center (80, 110) isolates the fade branch (dy < 50).
        int spawnSounds = 0;
        for (int tick = 1; tick <= 60; tick++)
        {
            state = OldOnesArmyEnemy.StepAi111State(state,
                Ctx(tx: 80f, ty: 110f), rng.NextInt, rng.NextFloat, events);
            if (events.SpawnSound) spawnSounds++;
            if (tick == 1)
            {
                AssertFloat(state.LocalAi1).IsEqual(1f);
                AssertInt(state.Alpha).IsEqual(250);
                AssertFloat(state.VelocityYPx).IsEqualApprox(-0.03f, 0.00001f);
            }
            if (tick == 30)
            {
                AssertFloat(state.LocalAi1).IsEqual(30f);
                AssertInt(state.Alpha).IsEqual(105);
                AssertInt(spawnSounds).IsEqual(0);
            }
            if (tick == 31)
            {
                AssertFloat(state.LocalAi1).IsEqual(31f);
                AssertInt(state.Alpha).IsEqual(100);
                AssertInt(spawnSounds).IsEqual(1);
            }
            if (tick == 51)
            {
                AssertInt(state.Alpha).IsEqual(0);
                AssertFloat(state.LocalAi1).IsEqual(51f);
            }
            if (tick == 60)
            {
                AssertFloat(state.LocalAi1).IsEqual(60f);
                AssertInt(state.Alpha).IsEqual(0);
            }
        }
        AssertInt(spawnSounds).IsEqual(1);
        state = OldOnesArmyEnemy.StepAi111State(state,
            Ctx(tx: 80f, ty: 110f), rng.NextInt, rng.NextFloat, events);
        AssertFloat(state.LocalAi1).IsEqual(60f);
        AssertInt(state.Alpha).IsEqual(0);
        AssertBool(events.SpawnSound).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai111FarLerpNoLosNearBranchAndDampingMatchVanilla()
    {
        var rng = new Scripted();
        var events = new OldOnesArmyEnemy.Ai111Events();

        // Aim center (80,110); target (500,50) => vector4=(420,-60), dist > 200.
        var far = State();
        far = OldOnesArmyEnemy.StepAi111State(far,
            Ctx(tx: 500f, ty: 50f, canHit: false), rng.NextInt, rng.NextFloat, events);
        AssertFloat(far.VelocityXPx).IsEqualApprox(0.1979899f, 0.00001f);
        // Target Y=50 is also above base.Center.Y=100, so lift subtracts 0.2:
        // -0.0282843 - 0.2 = -0.2282843.
        AssertFloat(far.VelocityYPx).IsEqualApprox(-0.2282843f, 0.00001f);
        AssertFloat(far.Rotation).IsEqual(0f);
        AssertFloat(far.CenterXPx).IsEqualApprox(100.19799f, 0.0001f);
        AssertFloat(far.CenterYPx).IsEqualApprox(99.77172f, 0.0001f);
        AssertFloat(far.LocalAi0).IsEqual(0f);

        // Close target (120,110): vector4=(40,0), no line of sight uses lerp:
        // desired=(4,0), velocity=(0*19+4)/20=0.2.
        var noLos = State();
        noLos = OldOnesArmyEnemy.StepAi111State(noLos,
            Ctx(tx: 120f, ty: 110f, canHit: false), rng.NextInt, rng.NextFloat, events);
        AssertFloat(noLos.VelocityXPx).IsEqualApprox(0.2f, 0.00001f);
        AssertFloat(noLos.VelocityYPx).IsEqual(0f);
        AssertFloat(noLos.CenterXPx).IsEqualApprox(100.2f, 0.0001f);

        // Target (120,140): vector4.Y=30 < 50 applies only -0.03 upward.
        var nearUp = State(vx: 2f, vy: 0f);
        nearUp = OldOnesArmyEnemy.StepAi111State(nearUp,
            Ctx(tx: 120f, ty: 140f, canHit: true), rng.NextInt, rng.NextFloat, events);
        AssertFloat(nearUp.VelocityXPx).IsEqual(2f);
        AssertFloat(nearUp.VelocityYPx).IsEqualApprox(-0.03f, 0.00001f);
        AssertFloat(nearUp.Rotation).IsEqualApprox(2f * 0.1f, 0.00001f);
        AssertFloat(nearUp.LocalAi0).IsEqual(0f);
        AssertFloat(nearUp.CenterYPx).IsEqualApprox(99.97f, 0.0001f);

        // Target (120,200): vector4=(40,90), slow branch damps *0.96.
        // Speed 2 >= 1 so LocalAi0 does not increment; velocity = 1.92.
        var slowAbove = State(vx: 2f, vy: 0f);
        slowAbove = OldOnesArmyEnemy.StepAi111State(slowAbove,
            Ctx(tx: 120f, ty: 200f, canHit: true), rng.NextInt, rng.NextFloat, events);
        AssertFloat(slowAbove.VelocityXPx).IsEqualApprox(1.92f, 0.00001f);
        AssertFloat(slowAbove.VelocityYPx).IsEqual(0f);
        AssertFloat(slowAbove.LocalAi0).IsEqual(0f);
        AssertBool(events.FireProjectile).IsFalse();

        // Standing still increments localAI0 3 -> 4 but does not fire until 5.
        var hold = State(localAi0: 3f);
        hold = OldOnesArmyEnemy.StepAi111State(hold,
            Ctx(tx: 120f, ty: 200f, canHit: true), rng.NextInt, rng.NextFloat, events);
        AssertFloat(hold.LocalAi0).IsEqual(4f);
        AssertBool(events.FireProjectile).IsFalse();
        AssertFloat(hold.CenterXPx).IsEqual(100f);
        AssertFloat(hold.CenterYPx).IsEqual(100f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai111RandomizedProjectile682FireAndCooldownMatchVanilla()
    {
        var events = new OldOnesArmyEnemy.Ai111Events();
        var rng = new Scripted(ints: [0, 20, -20, 20],
            floats: [0.5f, 0.5f]);
        var state = State(localAi0: 4f);
        state = OldOnesArmyEnemy.StepAi111State(state,
            Ctx(tx: 120f, ty: 200f, canHit: true), rng.NextInt, rng.NextFloat, events);
        AssertBool(events.FireProjectile).IsTrue();
        AssertFloat(events.FireOriginXPx).IsEqual(80f);
        AssertFloat(events.FireOriginYPx).IsEqual(110f);
        AssertFloat(events.FireVelocityXPx).IsEqualApprox(3.2779066f, 0.0001f);
        AssertFloat(events.FireVelocityYPx).IsEqualApprox(10.430767f, 0.0001f);
        AssertFloat(state.LocalAi0).IsEqual(-30f);
        AssertInt(state.Direction).IsEqual(1);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.VelocityYPx).IsEqual(0f);
        AssertFloat(state.CenterXPx).IsEqual(100f);
        AssertFloat(state.CenterYPx).IsEqual(100f);
        AssertInt(rng.Log.Count).IsEqual(6);
        AssertString(rng.Log[0]).IsEqual("F");
        AssertString(rng.Log[1]).IsEqual("F");
        AssertString(rng.Log[2]).IsEqual("I(-20,21)");
        AssertString(rng.Log[5]).IsEqual("I(-20,21)");

        // Cooldown: -30 increments to -29 and blocks another fire attempt.
        var rng2 = new Scripted(ints: [0, 0, 0, 0], floats: [0.5f, 0.5f]);
        state = OldOnesArmyEnemy.StepAi111State(state,
            Ctx(tx: 120f, ty: 200f, canHit: true), rng2.NextInt, rng2.NextFloat, events);
        AssertBool(events.FireProjectile).IsFalse();
        AssertFloat(state.LocalAi0).IsEqual(-29f);
        AssertInt(rng2.Log.Count).IsEqual(0);

        // Target to the left flips direction/spriteDirection toward desired.X.
        var leftRng = new Scripted(ints: [0, 0, 0, 0], floats: [0.5f, 0.5f]);
        var left = State(localAi0: 4f);
        left = OldOnesArmyEnemy.StepAi111State(left,
            Ctx(tx: 20f, ty: 200f, canHit: true), leftRng.NextInt,
            leftRng.NextFloat, events);
        AssertBool(events.FireProjectile).IsTrue();
        AssertInt(left.Direction).IsEqual(-1);
        AssertInt(left.SpriteDirection).IsEqual(-1);
        AssertFloat(events.FireVelocityXPx).IsEqualApprox(-5.547001f, 0.001f);
        AssertFloat(events.FireVelocityYPx).IsEqualApprox(8.320502f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai111PeerSeparationAndLiftRulesMatchVanilla()
    {
        var rng = new Scripted();
        var events = new OldOnesArmyEnemy.Ai111Events();

        // Peer at (110,100) is within Manhattan 10 < 30: vx -= 0.1, vy += 0.1.
        // Target at aim center (80,110) adds vy -= 0.03 -> (-0.1, 0.07).
        var peers = new[] { new Vector2(110f, 100f) };
        var separated = State();
        separated = OldOnesArmyEnemy.StepAi111State(separated,
            Ctx(tx: 80f, ty: 110f, peers: peers), rng.NextInt,
            rng.NextFloat, events);
        AssertFloat(separated.Rotation).IsEqualApprox(0.01f, 0.00001f);
        AssertFloat(separated.VelocityXPx).IsEqualApprox(-0.1f, 0.00001f);
        AssertFloat(separated.VelocityYPx).IsEqualApprox(0.07f, 0.00001f);
        AssertFloat(separated.CenterXPx).IsEqualApprox(99.9f, 0.0001f);
        AssertFloat(separated.CenterYPx).IsEqualApprox(100.07f, 0.0001f);

        // Peer at Manhattan 40 is ignored.
        var farPeers = new[] { new Vector2(140f, 100f) };
        var apart = State();
        apart = OldOnesArmyEnemy.StepAi111State(apart,
            Ctx(tx: 80f, ty: 110f, peers: farPeers), rng.NextInt,
            rng.NextFloat, events);
        AssertFloat(apart.VelocityXPx).IsEqual(0f);
        AssertFloat(apart.VelocityYPx).IsEqualApprox(-0.03f, 0.00001f);
        AssertFloat(apart.CenterXPx).IsEqual(100f);

        // Target above base.Center (50 < 100): vy -= 0.03 then lift -= 0.2.
        var liftTarget = State();
        liftTarget = OldOnesArmyEnemy.StepAi111State(liftTarget,
            Ctx(tx: 100f, ty: 50f, canHit: true), rng.NextInt,
            rng.NextFloat, events);
        AssertFloat(liftTarget.VelocityYPx).IsEqualApprox(-0.23f, 0.00001f);
        AssertFloat(liftTarget.CenterYPx).IsEqualApprox(99.77f, 0.0001f);

        // Solid tile at base.Center lifts even when target is below.
        var liftSolid = State(localAi0: 0f);
        liftSolid = OldOnesArmyEnemy.StepAi111State(liftSolid,
            Ctx(tx: 120f, ty: 200f, canHit: true, solid: true),
            rng.NextInt, rng.NextFloat, events);
        AssertFloat(liftSolid.VelocityXPx).IsEqual(0f);
        AssertFloat(liftSolid.VelocityYPx).IsEqualApprox(-0.2f, 0.00001f);
        AssertFloat(liftSolid.LocalAi0).IsEqual(1f);
        AssertFloat(liftSolid.CenterYPx).IsEqualApprox(99.8f, 0.0001f);

        // Lift clamps at -10: -9.9 -0.03 -0.2 = -10.13 -> -10.
        var clamp = State(vy: -9.9f, localAi0: 4f);
        clamp = OldOnesArmyEnemy.StepAi111State(clamp,
            Ctx(tx: 100f, ty: 50f, canHit: true), rng.NextInt,
            rng.NextFloat, events);
        AssertFloat(clamp.VelocityYPx).IsEqual(-10f);
        AssertFloat(clamp.CenterYPx).IsEqual(90f);
        AssertFloat(clamp.LocalAi0).IsEqual(4f);
    }
}
