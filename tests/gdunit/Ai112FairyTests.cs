using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI112-FAIRY-CRITTER: pure AI_112 fairy critter state machine for
/// NPC 583/584/585 (NPC.cs 40768-41233 + helpers 41235-41336).
/// </summary>
[TestSuite]
public partial class Ai112FairyTests
{
    private static AmbientCritter.Ai112State State(float ai0 = 0f, float ai1 = 0f,
        float ai2 = 0f, float ai3 = 0f, int direction = 1, float vx = 0f, float vy = 0f,
        float localAi0 = 1f, float localAi1 = 0f, bool collideX = false,
        bool collideY = false, float oldVx = 0f, float oldVy = 0f) => new()
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Direction = direction,
            SpriteDirection = -direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            CollideX = collideX,
            CollideY = collideY,
            OldVelocityXPx = oldVx,
            OldVelocityYPx = oldVy,
        };

    private static AmbientCritter.Ai112Context Ctx(
        Vector2 self, Vector2 target, bool available = false, bool dead = false,
        bool bodySolid = false,
        System.Func<int, int, bool>? solid = null,
        System.Func<int, int, bool>? solidOrLiquid = null,
        System.Func<AmbientCritter.Ai112TreasureResult>? findTreasure = null,
        System.Func<int, int>? nextInt = null,
        System.Func<float>? nextFloat = null,
        IReadOnlyList<Vector2>? neighbors = null) => new()
        {
            SelfCenterPx = self,
            TargetCenterPx = target,
            TargetWidthPx = 20f,
            TargetHeightPx = 42f,
            TargetAvailable = available,
            TargetDead = dead,
            BodySolidCollision = bodySolid,
            TileSolid = solid ?? ((_, _) => false),
            TileSolidOrLiquid = solidOrLiquid ?? ((_, _) => false),
            FindTreasure = findTreasure,
            NextInt = nextInt,
            NextFloat = nextFloat,
            SameTypeNeighborOffsetsPx = neighbors,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void FairyProfilesCatalogAndHelpersMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi112Type("FairyCritterPink")).IsTrue();
        AssertBool(AmbientCritter.IsAi112Type("FairyCritterGreen")).IsTrue();
        AssertBool(AmbientCritter.IsAi112Type("FairyCritterBlue")).IsTrue();
        AssertBool(AmbientCritter.IsAi112Type("Bird")).IsFalse();
        AssertInt(AmbientCritter.Ai112NpcId("FairyCritterPink")).IsEqual(583);
        AssertInt(AmbientCritter.Ai112NpcId("FairyCritterGreen")).IsEqual(584);
        AssertInt(AmbientCritter.Ai112NpcId("FairyCritterBlue")).IsEqual(585);
        AssertFloat(AmbientCritter.Ai112Pixel).IsEqual(0.03125f);
        AssertFloat(AmbientCritter.Ai112WidthPx).IsEqual(18f);
        AssertFloat(AmbientCritter.Ai112BodyHeightPx).IsEqual(20f);
        AssertFloat(AmbientCritter.Ai112FleeRangePx).IsEqual(250f);
        AssertFloat(AmbientCritter.Ai112TreasureTimerTicks).IsEqual(18000f);
        AssertFloat(AmbientCritter.Ai112State3CircleEndTicks).IsEqual(210f);
        AssertFloat(AmbientCritter.Ai112State5CircleEndTicks).IsEqual(200f);
        AssertFloat(AmbientCritter.Ai112MaxFleeSpeedPx).IsEqual(4.5f);

        foreach (var (type, item, sheet) in new[]
        {
            ("FairyCritterPink", "FairyCritterPink", 583),
            ("FairyCritterGreen", "FairyCritterGreen", 584),
            ("FairyCritterBlue", "FairyCritterBlue", 585),
        })
        {
            AssertBool(CritterCatalog.TryGetByType(type, out var info)).IsTrue();
            AssertString(info.ItemId).IsEqual(item);
            AssertInt(info.Sheet).IsEqual(sheet);
            AssertInt(info.Frames).IsEqual(4);
            AssertFloat(info.WidthPx).IsEqual(18f);
            AssertFloat(info.HeightPx).IsEqual(20f);
            AssertBool(info.Flies).IsTrue();
            AssertBool(CritterCatalog.TryGetByItem(item, out var byItem) &&
                byItem.TypeId == type).IsTrue();
        }
        AssertInt(CritterCatalog.All.Length).IsEqual(42);

        // GetFairyCircleOffset (NPC.cs 41286): t=0 => (0,0); t=.25 rotation0
        // height14 dir1 => (6,-14); dir -1 => (-6,-14).
        var zero = AmbientCritter.Ai112FairyCircleOffset(0f, 0f, 14f, 1);
        AssertFloat(zero.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(zero.Y).IsEqualApprox(0f, 0.0001f);
        var quarter = AmbientCritter.Ai112FairyCircleOffset(0.25f, 0f, 14f, 1);
        AssertFloat(quarter.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(quarter.Y).IsEqualApprox(-14f, 0.0001f);
        var quarterLeft = AmbientCritter.Ai112FairyCircleOffset(0.25f, 0f, 14f, -1);
        AssertFloat(quarterLeft.X).IsEqualApprox(-6f, 0.0001f);
        AssertFloat(quarterLeft.Y).IsEqualApprox(-14f, 0.0001f);

        // GetBirdFlightRecommendation: scan starts at tileX+direction, down range
        // inclusive start, solid/liquid within upRange => goUpwards.
        AmbientCritter.Ai112BirdFlightRecommendation(4, 2, 10, 20, 1,
            (tx, ty) => tx == 11 && ty == 20, out bool down, out bool up);
        AssertBool(down).IsFalse();
        AssertBool(up).IsTrue();
        AmbientCritter.Ai112BirdFlightRecommendation(4, 2, 10, 20, 1,
            (tx, ty) => tx == 11 && ty == 23, out down, out up);
        AssertBool(down).IsFalse();
        AssertBool(up).IsFalse();
        AmbientCritter.Ai112BirdFlightRecommendation(4, 2, 10, 20, 1,
            (_, _) => false, out down, out up);
        AssertBool(down).IsTrue();
        AssertBool(up).IsFalse();

        // Ore finder priority table (Main.SetTileValue).
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(8)).IsEqual(260);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(107)).IsEqual(600);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(111)).IsEqual(640);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(211)).IsEqual(700);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(12)).IsEqual(550);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(702)).IsEqual(810);
        AssertInt(AmbientCritter.Ai112OrePriorityForTile(1)).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State0AnchorWanderAndFleeTransitionMatchVanilla()
    {
        // First tick initializes anchor ai0/ai1=center and random velocity
        // Lerp(2,4,0)=2, Lerp(1,2,0)=1, next(2)=0 => sign -1, *0.7 => (-1.4,-0.7).
        var initial = AmbientCritter.StepAi112State(
            State(localAi0: 0f, direction: 1),
            Ctx(new Vector2(100f, 200f), new Vector2(500f, 200f),
                nextInt: _ => 0, nextFloat: () => 0f));
        AssertFloat(initial.Ai0).IsEqual(100f);
        AssertFloat(initial.Ai1).IsEqual(200f);
        AssertFloat(initial.LocalAi0).IsEqual(1f);
        AssertFloat(initial.VelocityXPx).IsEqualApprox(-1.4f, 0.0001f);
        AssertFloat(initial.VelocityYPx).IsEqualApprox(-0.7f, 0.0001f);
        AssertInt(initial.Direction).IsEqual(-1);
        AssertInt(initial.SpriteDirection).IsEqual(1);
        AssertBool(initial.NoTileCollide).IsFalse();

        // Anchor >20 px away steers sign*0.04 each axis, damp y when >2.
        var steer = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, vx: 0f, vy: 3f),
            Ctx(new Vector2(0f, 0f), new Vector2(500f, 0f)));
        AssertFloat(steer.VelocityXPx).IsEqualApprox(0.04f, 0.0001f);
        AssertFloat(steer.VelocityYPx).IsEqualApprox(2.888f, 0.0001f);
        AssertFloat(steer.Ai2).IsEqual(0f);

        // Within 250 px live player right: state1, direction away (-1), opposing
        // velocity is set to direction*2 and ai3 resets.
        var flee = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f, ai3: 7f, direction: 1, vx: 1f),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        AssertFloat(flee.Ai2).IsEqual(1f);
        AssertInt(flee.Direction).IsEqual(-1);
        AssertFloat(flee.VelocityXPx).IsEqual(-2f);
        AssertFloat(flee.Ai3).IsEqual(0f);

        // Player left => direction +1. Dead player does not trigger flee.
        var left = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f, vx: -1f),
            Ctx(new Vector2(100f, 100f), new Vector2(10f, 100f), available: true));
        AssertFloat(left.Ai2).IsEqual(1f);
        AssertInt(left.Direction).IsEqual(1);
        AssertFloat(left.VelocityXPx).IsEqual(2f);
        var dead = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f),
            Ctx(new Vector2(100f, 100f), new Vector2(110f, 100f),
                available: true, dead: true));
        AssertFloat(dead.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State1FleeSteeringCollisionAndColumnScanMatchVanilla()
    {
        // Open 20x8 column scan: +.05 vy; x accel .04; final direction from vx.
        var open = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1), Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertFloat(open.VelocityXPx).IsEqualApprox(0.04f, 0.0001f);
        AssertFloat(open.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
        AssertBool(open.NoTileCollide).IsFalse();
        AssertInt(open.Direction).IsEqual(1);
        AssertInt(open.SpriteDirection).IsEqual(-1);

        // Solid/liquid within top 5 rows of the 8-row scan: vy -= .2 then -.3.
        // center (100,100): center tile X=6, bottom tile Y=(100+10)/16=6;
        // direction +1 scans X 6..26, Y 6..13. (7,10) is within first 5.
        var near = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1),
            Ctx(new Vector2(100f, 100f), Vector2.Zero,
                solidOrLiquid: (tx, ty) => tx == 7 && ty == 10));
        AssertFloat(near.VelocityYPx).IsEqualApprox(-0.5f, 0.0001f);
        var farBlock = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1),
            Ctx(new Vector2(100f, 100f), Vector2.Zero,
                solidOrLiquid: (tx, ty) => tx == 7 && ty == 12));
        AssertFloat(farBlock.VelocityYPx).IsEqualApprox(-0.2f, 0.0001f);

        // CollideX: direction flips, velocity.X=direction*2 then steering adds .04.
        var hitX = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1, vx: 1f, collideX: true),
            Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertInt(hitX.Direction).IsEqual(-1);
        AssertFloat(hitX.VelocityXPx).IsEqualApprox(-2.04f, 0.0001f);

        // CollideY: sign of old velocity sets +/-1, then scan +.05.
        var hitYUp = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1, collideY: true, oldVy: -2f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertFloat(hitYUp.VelocityYPx).IsEqualApprox(-0.95f, 0.0001f);
        var hitYDown = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1, collideY: true, oldVy: 2f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertFloat(hitYDown.VelocityYPx).IsEqualApprox(1.05f, 0.0001f);

        // Max flee speed 4.5 px/tick cap.
        var capped = AmbientCritter.StepAi112State(
            State(ai2: 1f, direction: 1, vx: 4.48f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertFloat(capped.VelocityXPx).IsEqualApprox(4.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State2PlayerRectTreasureAndApproachMatchVanilla()
    {
        // Hitbox intersects target rect (player center (100,100): halfW 40,
        // halfH 10.5) -> treasure found sets tile coords/state 3 else state 6.
        var found = AmbientCritter.StepAi112State(
            State(ai2: 2f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(100f, 100f),
                available: true,
                findTreasure: () => new AmbientCritter.Ai112TreasureResult
                { Found = true, TileX = 12, TileY = 34 }));
        AssertFloat(found.Ai2).IsEqual(3f);
        AssertFloat(found.Ai0).IsEqual(12f);
        AssertFloat(found.Ai1).IsEqual(34f);
        AssertFloat(found.Ai3).IsEqual(0f);
        AssertBool(found.NoTileCollide).IsTrue();
        AssertBool(found.Invulnerable).IsTrue();

        var none = AmbientCritter.StepAi112State(
            State(ai2: 2f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(100f, 100f), available: true,
                findTreasure: () => new AmbientCritter.Ai112TreasureResult { Found = false }));
        AssertFloat(none.Ai2).IsEqual(6f);
        AssertFloat(none.Ai3).IsEqual(0f);

        // Miss rect target right 200 px: closest (260,100), dir *2, >150 -> *2,
        // Lerp .07 => .28, flight recommendation adds +.05 vy, solid center
        // false keeps ai3 0.
        var chase = AmbientCritter.StepAi112State(
            State(ai2: 2f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(300f, 100f), available: true));
        AssertFloat(chase.VelocityXPx).IsEqualApprox(0.28f, 0.0001f);
        AssertFloat(chase.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(chase.Ai3).IsEqual(0f);

        // Dead target transitions to state1 with flee direction/velocity reset.
        var dead = AmbientCritter.StepAi112State(
            State(ai2: 2f, direction: 1, vx: 1f),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f),
                available: true, dead: true));
        AssertFloat(dead.Ai2).IsEqual(1f);
        AssertInt(dead.Direction).IsEqual(-1);
        AssertFloat(dead.VelocityXPx).IsEqual(-2f);
        AssertFloat(dead.Ai3).IsEqual(0f);

        // Solid center tile when ai3 < 300 adds +2.
        var solidCenter = AmbientCritter.StepAi112State(
            State(ai2: 2f, direction: 1, ai3: 5f),
            Ctx(new Vector2(100f, 100f), new Vector2(400f, 100f),
                available: true, solid: (tx, ty) => tx == 6 && ty == 6));
        AssertFloat(solidCenter.Ai3).IsEqual(7f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State3TreasureCircleState4ApproachState5OrbitDoneMatchVanilla()
    {
        // State3 decel phase <=15: velocity *= .9, sound only at ai3==15.
        var decel = AmbientCritter.StepAi112State(
            State(ai2: 3f, ai3: 0f, direction: 1, vx: 2f, vy: 1f),
            Ctx(new Vector2(100f, 100f), new Vector2(100f, 100f), available: true));
        AssertFloat(decel.VelocityXPx).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(decel.VelocityYPx).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(decel.Ai3).IsEqual(1f);
        AssertBool(decel.PlaySound).IsFalse();
        var sound = AmbientCritter.StepAi112State(
            State(ai2: 3f, ai3: 15f, direction: 1, vx: 2f, vy: 1f),
            Ctx(new Vector2(100f, 100f), new Vector2(100f, 100f), available: true));
        AssertBool(sound.PlaySound).IsTrue();
        AssertFloat(sound.Ai3).IsEqual(16f);

        // Circle phase at ai3=16: num7=1, rotation pi/8, height14; velocity is
        // offset(2/65)-offset(1/65) with direction 1, spriteDirection flips
        // toward target and final direction update skipped.
        var circle = AmbientCritter.StepAi112State(
            State(ai2: 3f, ai3: 16f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 50f), available: true));
        var o1 = AmbientCritter.Ai112FairyCircleOffset(1f / 65f,
            Mathf.Pi / 8f, 14f, 1);
        var o2 = AmbientCritter.Ai112FairyCircleOffset(2f / 65f,
            Mathf.Pi / 8f, 14f, 1);
        AssertFloat(circle.VelocityXPx).IsEqualApprox(o2.X - o1.X, 0.0001f);
        AssertFloat(circle.VelocityYPx).IsEqualApprox(o2.Y - o1.Y, 0.0001f);
        AssertInt(circle.SpriteDirection).IsEqual(-1);
        AssertInt(circle.Direction).IsEqual(1);
        AssertFloat(circle.Ai3).IsEqual(17f);

        // ai3 209 -> 210 transitions to state4, ai3=0.
        var end = AmbientCritter.StepAi112State(
            State(ai2: 3f, ai3: 209f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        AssertFloat(end.Ai2).IsEqual(4f);
        AssertFloat(end.Ai3).IsEqual(0f);

        // State4 treasure hitbox at ai0*16+8, ai1*16+8 size 5x5 -> state5.
        var hit = AmbientCritter.StepAi112State(
            State(ai0: 10f, ai1: 20f, ai2: 4f, direction: 1),
            Ctx(new Vector2(168f, 328f), new Vector2(1000f, 328f), available: true));
        AssertFloat(hit.Ai2).IsEqual(5f);
        AssertFloat(hit.Ai3).IsEqual(0f);

        // State4 far target >300: DirectionFrom * -0.1 toward player, flag true
        // keeps direction and flips spriteDirection.
        var away = AmbientCritter.StepAi112State(
            State(ai0: 50f, ai1: 50f, ai2: 4f, direction: 1),
            Ctx(new Vector2(0f, 0f), new Vector2(500f, 0f), available: true));
        AssertFloat(away.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(away.VelocityYPx).IsEqual(0f);
        AssertInt(away.SpriteDirection).IsEqual(-1);
        AssertInt(away.Direction).IsEqual(1);

        // State4 approach treasure within 300: closest r2 (325.5,0), distance
        // >150 => dir*3, Lerp .07 => .21 x; flight rec adds +.05 y.
        var approach = AmbientCritter.StepAi112State(
            State(ai0: 20f, ai1: 0f, ai2: 4f, direction: 1),
            Ctx(new Vector2(0f, 8f), new Vector2(100f, 8f), available: true));
        AssertFloat(approach.VelocityXPx).IsEqualApprox(0.21f, 0.0001f);
        AssertFloat(approach.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);

        // State5 ai3 15 sound, 16 orbit, 200 -> done.
        var s5sound = AmbientCritter.StepAi112State(
            State(ai2: 5f, ai3: 15f, vx: 2f, vy: 1f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        AssertBool(s5sound.PlaySound).IsTrue();
        AssertFloat(s5sound.VelocityXPx).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(s5sound.VelocityYPx).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(s5sound.Ai3).IsEqual(16f);

        var orbit = AmbientCritter.StepAi112State(
            State(ai2: 5f, ai3: 65f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        float rot = Mathf.Cos(1f) * Mathf.Pi * 2f / 16f;
        float hgt = Mathf.Cos(2f) * 10f + 8f;
        var q1 = AmbientCritter.Ai112FairyCircleOffset(1f, rot, hgt, 1);
        var q2 = AmbientCritter.Ai112FairyCircleOffset(1.02f, rot, hgt, 1);
        AssertFloat(orbit.VelocityXPx).IsEqualApprox(q2.X - q1.X, 0.0001f);
        AssertFloat(orbit.VelocityYPx).IsEqualApprox(q2.Y - q1.Y, 0.0001f);

        var done = AmbientCritter.StepAi112State(
            State(ai2: 5f, ai3: 200f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        AssertBool(done.Done).IsTrue();
        AssertFloat(done.Ai2).IsEqual(7f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State6State7TimerInvulnerabilityAndSeparationMatchVanilla()
    {
        // State6 within 100 px, collideX bounces velocity then steering adds .04
        // on both axes; treasure found -> state3.
        var stay = AmbientCritter.StepAi112State(
            State(ai2: 6f, direction: 1, vx: 1f, collideX: true),
            Ctx(new Vector2(100f, 100f), new Vector2(150f, 100f), available: true,
                findTreasure: () => new AmbientCritter.Ai112TreasureResult
                { Found = true, TileX = 5, TileY = 6 }));
        AssertFloat(stay.Ai2).IsEqual(3f);
        AssertFloat(stay.Ai0).IsEqual(5f);
        AssertFloat(stay.Ai1).IsEqual(6f);
        AssertFloat(stay.Ai3).IsEqual(0f);
        AssertFloat(stay.VelocityXPx).IsEqualApprox(-0.96f, 0.0001f);
        AssertFloat(stay.VelocityYPx).IsEqualApprox(-0.04f, 0.0001f);
        AssertBool(stay.NoTileCollide).IsFalse();

        // Beyond 100 px switches to state2 and resets ai3.
        var go2 = AmbientCritter.StepAi112State(
            State(ai2: 6f, direction: 1, ai3: 42f),
            Ctx(new Vector2(100f, 100f), new Vector2(250f, 100f), available: true));
        AssertFloat(go2.Ai2).IsEqual(2f);
        AssertFloat(go2.Ai3).IsEqual(0f);

        // State7 drift: vx += .05 dir clamp 10; vy -= .025 clamp 5; despawn flag.
        var drift = AmbientCritter.StepAi112State(
            State(ai2: 7f, direction: 1, vx: 10f, vy: -5f),
            Ctx(new Vector2(100f, 100f), new Vector2(0f, 100f)));
        AssertFloat(drift.VelocityXPx).IsEqual(10f);
        AssertFloat(drift.VelocityYPx).IsEqual(-5f);
        AssertBool(drift.EncourageDespawn).IsTrue();

        // ai2 > 1 timer 18000 sets state7 and direction away from player center X.
        var timerLeft = AmbientCritter.StepAi112State(
            State(ai2: 2f, localAi1: 17999f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(50f, 100f), available: true));
        AssertFloat(timerLeft.Ai2).IsEqual(7f);
        AssertFloat(timerLeft.LocalAi1).IsEqual(18000f);
        AssertInt(timerLeft.Direction).IsEqual(1);
        AssertFloat(timerLeft.VelocityXPx).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(timerLeft.VelocityYPx).IsEqualApprox(-0.025f, 0.0001f);
        var timerRight = AmbientCritter.StepAi112State(
            State(ai2: 2f, localAi1: 17999f, direction: 1),
            Ctx(new Vector2(100f, 100f), new Vector2(200f, 100f), available: true));
        AssertFloat(timerRight.Ai2).IsEqual(7f);
        AssertInt(timerRight.Direction).IsEqual(-1);
        AssertFloat(timerRight.VelocityXPx).IsEqualApprox(-0.05f, 0.0001f);

        // Invulnerable iff ai2 > 1.
        var invuln = AmbientCritter.StepAi112State(
            State(ai2: 2f), Ctx(new Vector2(100f, 100f), new Vector2(500f, 100f)));
        AssertBool(invuln.Invulnerable).IsTrue();
        var vulnerable = AmbientCritter.StepAi112State(
            State(ai2: 1f), Ctx(new Vector2(100f, 100f), Vector2.Zero));
        AssertBool(vulnerable.Invulnerable).IsFalse();

        // Same-type separation within width*1.5=27 Manhattan px pushes y +-0.05.
        var pushedUp = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f, vx: 0f, vy: 0f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero,
                neighbors: new[] { new Vector2(20f, 5f) }));
        AssertFloat(pushedUp.VelocityYPx).IsEqualApprox(-0.05f, 0.0001f);
        var pushedDown = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f, vx: 0f, vy: 0f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero,
                neighbors: new[] { new Vector2(0f, -10f) }));
        AssertFloat(pushedDown.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
        var tooFar = AmbientCritter.StepAi112State(
            State(ai0: 100f, ai1: 100f, ai2: 0f, vx: 0f, vy: 0f),
            Ctx(new Vector2(100f, 100f), Vector2.Zero,
                neighbors: new[] { new Vector2(20f, 8f) }));
        AssertFloat(tooFar.VelocityYPx).IsEqualApprox(0f, 0.0001f);
    }
}
