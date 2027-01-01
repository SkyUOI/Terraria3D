using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI093-AI075: vanilla 1.4.6.2 Flying Dutchman NPC 491 AI_093 and cannon NPC 492
/// AI_075 type-492 pure fixed-60Hz state tests.
/// </summary>
[TestSuite]
public partial class Ai093Ai075PirateShipTests
{
    private static Boss.Ai093State MakeShip(float cx = 1000f, float cy = 500f,
        float vx = 0f, float vy = 0f, float localAi0 = 1f, float rotation = 0f,
        int direction = 1, int spriteDirection = 0) => new()
        {
            CenterXPx = cx,
            CenterYScreenPx = cy,
            VelocityXPx = vx,
            VelocityYScreenPx = vy,
            Rotation = rotation,
            Direction = direction,
            SpriteDirection = spriteDirection,
            LocalAI0 = localAi0,
            LocalAI3 = 0f,
            Ai0 = 0f,
            Ai1 = 1f,
            Ai2 = 2f,
            Ai3 = 3f,
        };

    private static Boss.Ai093Context ShipCtx(float tx = 1000f, float ty = 500f,
        float gap = 400f, int mask = 0xF, bool target = true) => new()
        {
            TargetAvailable = target,
            TargetCenterXPx = tx,
            TargetCenterYScreenPx = ty,
            GroundGapPx = gap,
            CannonsAliveMask = mask,
            IsServerSide = true,
        };

    private static PirateShipCannon.Ai075State MakeCannon(int slot = 2, float ai3 = 120f) => new()
    {
        Ai0 = 0f,
        Ai1 = slot,
        Ai2 = 0f,
        Ai3 = ai3,
        CenterXPx = 0f,
        CenterYScreenPx = 0f,
        Rotation = 0f,
        Direction = 1,
        SpriteDirection = 0,
        TimeLeft = 3600f,
        VelocityXPx = 0f,
        VelocityYScreenPx = 0f,
    };

    private static PirateShipCannon.Ai075Context CannonCtx(float shipCx = 1000f,
        float shipCy = 500f, float shipRot = 0f, int shipSpriteDir = 0,
        float targetX = 1500f, float targetY = 494f, bool canHit = true,
        bool targetAlive = true) => new()
        {
            ShipAlive = true,
            ShipCenterXPx = shipCx,
            ShipCenterYScreenPx = shipCy,
            ShipRotation = shipRot,
            ShipScale = 1f,
            ShipSpriteDirection = shipSpriteDir,
            ShipDirection = 1,
            ShipTimeLeft = 3600f,
            ShipVelocityXPx = 0f,
            ShipVelocityYScreenPx = 0f,
            TargetCenterXPx = targetX,
            TargetCenterYScreenPx = targetY,
            TargetAlive = targetAlive,
            CanHitTarget = canHit,
            IsServerSide = true,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ShipAi093FirstTickSpawnsCannonsTracksSlotsAndDiesWhenAllMissing()
    {
        var state = MakeShip(localAi0: 0f, vx: 0f, vy: 0f);
        state.Ai0 = -1f;
        state.Ai1 = -1f;
        state.Ai2 = -1f;
        state.Ai3 = -1f;
        var ev = new Boss.Ai093Events();
        int nextInt(int min, int max) => max == 300 ? 1 : max == 2 ? 0 : min;
        float nextFloat() => 0.5f;
        var ctx = ShipCtx(mask: 0);
        state = Boss.StepAi093PirateShip(state, ctx, nextInt, nextFloat, ref ev);
        AssertBool(ev.SpawnCannons).IsTrue();
        AssertBool(ev.Die).IsFalse();
        AssertFloat(state.LocalAI0).IsEqual(1f);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.Ai2).IsEqual(2f);
        AssertFloat(state.Ai3).IsEqual(3f);
        AssertFloat(state.LocalAI3).IsEqual(1f);

        // Next tick all four slots missing -> StrikeNPCNoInteraction(9999) death event.
        var deadCtx = ShipCtx(mask: 0);
        state = Boss.StepAi093PirateShip(state, deadCtx, nextInt, nextFloat, ref ev);
        AssertBool(ev.Die).IsTrue();
        AssertFloat(state.Ai0).IsEqual(-1f);
        AssertFloat(state.Ai3).IsEqual(-1f);

        // One surviving slot keeps the ship alive and only clears missing slots.
        var partial = MakeShip();
        partial.Ai0 = -1f;
        var partialCtx = ShipCtx(mask: 0b1010);
        partial = Boss.StepAi093PirateShip(partial, partialCtx, nextInt, nextFloat, ref ev);
        AssertBool(ev.Die).IsFalse();
        AssertFloat(partial.Ai0).IsEqual(-1f);
        AssertFloat(partial.Ai1).IsEqual(1f);
        AssertFloat(partial.Ai2).IsEqual(-1f);
        AssertFloat(partial.Ai3).IsEqual(3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShipAi093HoverVelocityUses350To450RangeAndExactLerp()
    {
        var state = MakeShip(vy: 0f);
        var ev = new Boss.Ai093Events();
        int nextInt(int min, int max) => 1;
        float nextFloat() => 0.5f;

        // gap < 350: desired = gap - 350 clamped -4; velocity.Y = Lerp(0,-4,0.05) = -0.2.
        state = Boss.StepAi093PirateShip(state, ShipCtx(gap: 0f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(state.CenterYScreenPx).IsEqualApprox(499.8f, 0.0001f);

        // gap 400 in range: velocity *= 0.95.
        state = Boss.StepAi093PirateShip(state, ShipCtx(gap: 400f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-0.19f, 0.0001f);

        // gap > 450: desired = min(gap - 350, 4); Lerp(-0.19,4,0.05)=0.0195.
        state = Boss.StepAi093PirateShip(state, ShipCtx(gap: 800f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(0.0195f, 0.0001f);

        // gap 340: desired -10 clamped -4; Lerp(0.0195,-4,0.05) = -0.181475.
        state = Boss.StepAi093PirateShip(state, ShipCtx(gap: 340f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(-0.181475f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShipAi093HorizontalAccelerationRotationSpriteDirectionAndAnimationWrap()
    {
        var state = MakeShip(vx: 0f, direction: 1, spriteDirection: 0);
        var ev = new Boss.Ai093Events();
        int nextInt(int min, int max) => 1;
        float nextFloat() => 0.5f;

        // Target >=300 px right: acceleration +0.06, rotation 0.0015, spriteDirection -1.
        state = Boss.StepAi093PirateShip(state, ShipCtx(tx: 1300f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.06f, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(0f);
        AssertFloat(state.Rotation).IsEqualApprox(0.0015f, 0.00001f);
        AssertInt(state.SpriteDirection).IsEqual(-1);
        AssertInt(state.Direction).IsEqual(1);
        AssertFloat(state.CenterXPx).IsEqualApprox(1000.06f, 0.0001f);
        AssertBool(ev.TargetUpdated).IsTrue();

        // Within 300 px: no horizontal acceleration, velocity keeps previous value.
        state = Boss.StepAi093PirateShip(state, ShipCtx(tx: 1200f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.06f, 0.0001f);

        // Target left (direction -1) with positive velocity: condition Math.Sign(vx)!=direction
        // adds direction*0.06 even though abs(vx)<6.
        state.Direction = -1;
        state = Boss.StepAi093PirateShip(state, ShipCtx(tx: 0f), nextInt, nextFloat, ref ev);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.0f, 0.0001f);
        AssertInt(state.Direction).IsEqual(-1);

        // At abs(vx)>=6, same direction no longer accelerates; opposite direction decelerates.
        var fast = MakeShip(vx: 6f, direction: 1);
        fast = Boss.StepAi093PirateShip(fast, ShipCtx(tx: 1300f), nextInt, nextFloat, ref ev);
        AssertFloat(fast.VelocityXPx).IsEqualApprox(6f, 0.0001f);
        fast = Boss.StepAi093PirateShip(fast, ShipCtx(tx: 0f), nextInt, nextFloat, ref ev);
        AssertFloat(fast.VelocityXPx).IsEqualApprox(5.94f, 0.0001f);

        // localAI[3] wraps 63 -> 0.
        fast.LocalAI3 = 63f;
        fast = Boss.StepAi093PirateShip(fast, ShipCtx(), nextInt, nextFloat, ref ev);
        AssertFloat(fast.LocalAI3).IsEqual(0f);

        // No target: direction/sprite direction still follow velocity; target flag false.
        var noTarget = MakeShip(vx: -2f, direction: -1);
        noTarget = Boss.StepAi093PirateShip(noTarget, ShipCtx(target: false), nextInt, nextFloat, ref ev);
        AssertBool(ev.TargetUpdated).IsFalse();
        AssertInt(noTarget.SpriteDirection).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShipAi093PirateDropRngOrderVelocityAndDustRollsMatchVanilla()
    {
        var state = MakeShip(cx: 1000f, cy: 500f, vx: 2f, vy: -1f, rotation: 0f);
        var ev = new Boss.Ai093Events();
        var ints = new Queue<int>([0, 1, 1, 0]); // next(300)=0, SelectRandom index=1, dust rolls 1/0
        var floats = new Queue<float>([0.75f, 0.25f, 0.6f]);
        int nextInt(int min, int max)
        {
            AssertInt(min).IsEqual(max == 300 ? 0 : max == 4 ? 0 : 0);
            return ints.Dequeue();
        }
        float nextFloat() => floats.Dequeue();

        state = Boss.StepAi093PirateShip(state, ShipCtx(gap: 400f), nextInt, nextFloat, ref ev);
        AssertBool(ev.SpawnPirate).IsTrue();
        AssertInt(ev.PirateNpcId).IsEqual(215);
        AssertFloat(ev.PirateOriginXPx).IsEqualApprox(1070f, 0.0001f);
        AssertFloat(ev.PirateOriginYScreenPx).IsEqualApprox(415f, 0.0001f);
        AssertFloat(ev.PirateVelocityXPx).IsEqualApprox(2.5f, 0.0001f);
        AssertFloat(ev.PirateVelocityYScreenPx).IsEqualApprox(-9.01f, 0.0001f);
        AssertFloat(ev.PirateTimeLeftTicks).IsEqual(600f);
        AssertInt(ev.Dust228Count).IsEqual(1);
        AssertInt(ints.Count).IsEqual(0);
        AssertInt(floats.Count).IsEqual(0);

        // Non-zero spawn roll skips all pirate random draws; only two dust rolls occur.
        var noSpawn = MakeShip();
        int calls = 0;
        int nextInt2(int min, int max)
        {
            calls++;
            return max == 300 ? 1 : 0;
        }
        float nextFloat2() => 0.5f;
        noSpawn = Boss.StepAi093PirateShip(noSpawn, ShipCtx(), nextInt2, nextFloat2, ref ev);
        AssertBool(ev.SpawnPirate).IsFalse();
        AssertInt(ev.Dust228Count).IsEqual(0);
        AssertInt(calls).IsEqual(3); // Next(300) + 2 dust Next(2)
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CannonAi075AnchorRotationAimSelectionAndFireMatchVanilla()
    {
        var ev = new PirateShipCannon.Ai075Events();
        var state = MakeCannon(slot: 2, ai3: 1f);
        var ctx = CannonCtx(shipCx: 1000f, shipCy: 500f, targetX: 1500f, targetY: 494f);
        state = PirateShipCannon.StepAi075PirateCannon(state, ctx, ref ev);
        // Slot 2: -122 + 68*2 = +14, y = -6; spriteDirection 0 != 1 -> flip factor 1.
        AssertBool(ev.Anchored).IsTrue();
        AssertFloat(state.CenterXPx).IsEqualApprox(1014f, 0.0001f);
        AssertFloat(state.CenterYScreenPx).IsEqualApprox(494f, 0.0001f);
        AssertInt((int)state.Ai3).IsEqual(2);
        AssertBool(ev.TargetRefreshed).IsTrue();
        AssertInt(state.Direction).IsEqual(1);
        AssertInt(state.SpriteDirection).IsEqual(0);
        AssertFloat(state.TimeLeft).IsEqual(3600f);
        // Target is to the right: closest 8-direction probe is +X (index 2) -> ai2=3.
        AssertInt((int)state.Ai2).IsEqual(3);
        AssertBool(ev.FireCannonball).IsFalse();

        // Flip when ship spriteDirection == 1, and rotate the offset by ship rotation.
        var flipped = MakeCannon(slot: 2, ai3: 3f);
        var flipCtx = CannonCtx(shipCx: 1000f, shipCy: 500f, shipRot: 0f,
            shipSpriteDir: 1, targetX: 1500f, targetY: 494f);
        flipped = PirateShipCannon.StepAi075PirateCannon(flipped, flipCtx, ref ev);
        AssertFloat(flipped.CenterXPx).IsEqualApprox(986f, 0.0001f);
        AssertFloat(flipped.CenterYScreenPx).IsEqualApprox(494f, 0.0001f);
        // Closest probe index 2 -> ai2=3 then spriteDirection flip 9-3=6.
        AssertInt((int)flipped.Ai2).IsEqual(6);

        var rotated = MakeCannon(slot: 2, ai3: 3f);
        var rotCtx = CannonCtx(shipCx: 1000f, shipCy: 500f,
            shipRot: MathF.PI * 0.5f, shipSpriteDir: 0);
        rotated = PirateShipCannon.StepAi075PirateCannon(rotated, rotCtx, ref ev);
        Vector2 expected = PirateShipCannon.Ai075AnchorOffsetPx(2f, 0, MathF.PI * 0.5f, 1f);
        AssertFloat(rotated.CenterXPx).IsEqualApprox(1000f + expected.X, 0.0001f);
        AssertFloat(rotated.CenterYScreenPx).IsEqualApprox(500f + expected.Y, 0.0001f);

        // Fire at ai3 == 240: reset to 0, velocity = normalize(target-center)*14 + UnitY*-5.
        var firing = MakeCannon(slot: 2, ai3: 239f);
        firing = PirateShipCannon.StepAi075PirateCannon(firing, ctx, ref ev);
        AssertBool(ev.FireCannonball).IsTrue();
        AssertInt(ev.Damage).IsEqual(30);
        AssertFloat(ev.OriginXPx).IsEqualApprox(1014f, 0.0001f);
        AssertFloat(ev.OriginYScreenPx).IsEqualApprox(494f, 0.0001f);
        AssertFloat(ev.VelocityXPx).IsEqualApprox(14f, 0.0001f);
        AssertFloat(ev.VelocityYScreenPx).IsEqualApprox(-5f, 0.0001f);
        AssertInt((int)firing.Ai3).IsEqual(0);

        // Zero-length target vector: normalized falls back to UnitY => (0, 14-5=9).
        var zero = MakeCannon(slot: 2, ai3: 239f);
        var zeroCtx = CannonCtx(targetX: 1014f, targetY: 494f);
        zero = PirateShipCannon.StepAi075PirateCannon(zero, zeroCtx, ref ev);
        AssertBool(ev.FireCannonball).IsTrue();
        AssertFloat(ev.VelocityXPx).IsEqual(0f);
        AssertFloat(ev.VelocityYScreenPx).IsEqualApprox(9f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CannonAi075RequiresLineOfSightAndDespawnsWithoutShip()
    {
        var ev = new PirateShipCannon.Ai075Events();
        var state = MakeCannon(slot: 0, ai3: 239f);
        var blocked = CannonCtx(canHit: false);
        state = PirateShipCannon.StepAi075PirateCannon(state, blocked, ref ev);
        AssertBool(ev.FireCannonball).IsFalse();
        AssertInt((int)state.Ai3).IsEqual(240);
        AssertInt((int)state.Ai2).IsEqual(0);
        AssertBool(ev.NetUpdate).IsFalse();

        var clear = CannonCtx(canHit: true);
        state = PirateShipCannon.StepAi075PirateCannon(state, clear, ref ev);
        AssertBool(ev.FireCannonball).IsTrue();
        AssertInt((int)state.Ai3).IsEqual(0);

        var missingShip = CannonCtx();
        missingShip.ShipAlive = false;
        var before = state;
        state = PirateShipCannon.StepAi075PirateCannon(state, missingShip, ref ev);
        AssertBool(ev.Despawn).IsTrue();
        AssertBool(ev.FireCannonball).IsFalse();
        AssertFloat(state.CenterXPx).IsEqual(before.CenterXPx);
        AssertFloat(state.Ai3).IsEqual(before.Ai3);
    }
}
