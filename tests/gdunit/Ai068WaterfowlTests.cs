using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI068-WATERFOWL: pure vanilla AI_068 waterfowl swim, takeoff, flight
/// steering, collision rebound, 300-tick landing transform and poop latch
/// against NPC.cs 29196-29400.
/// </summary>
[TestSuite]
public partial class Ai068WaterfowlTests
{
    private static AmbientCritter.Ai068State State(
        int ai0 = 1, float ai1 = 0f, int localAi3 = 0, int direction = 1,
        float vx = 0f, float vy = 0f, float oldVx = 0f, float oldVy = 0f,
        bool collideX = false, bool collideY = false, bool wet = false,
        float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai068State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi3 = localAi3,
            Direction = direction,
            SpriteDirection = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            OldVelocityXPx = oldVx,
            OldVelocityYPx = oldVy,
            CollideX = collideX,
            CollideY = collideY,
            Wet = wet,
        };
    }

    private static AmbientCritter.Ai068Context Ctx(
        bool wet = false, bool inside100 = false, bool lifeBelow = false,
        bool poopCondition = false, bool poopRoll = false,
        bool scanCenterSolid = false, bool scanTopSolid = false,
        bool scanBottomSolid = false, bool scanBottomLiquid = true,
        bool scanOutOfBounds = false, int liquidAbove = 0,
        int liquidCenter = 0, int liquidBelow = 0,
        bool hasWaterSurface = false, float waterSurfaceY = 0f,
        bool columnBlocked = false, bool columnNear = false,
        bool playerDead = false, bool targetAlive = true)
    {
        return new AmbientCritter.Ai068Context
        {
            TargetAlive = targetAlive,
            PlayerDead = playerDead,
            Wet = wet,
            LifeBelowMax = lifeBelow,
            InsidePlayer100Rect = inside100,
            PoopCondition = poopCondition,
            PoopRollSuccess = poopRoll,
            InWorldWaterScan = wet,
            ScanOutOfWorldBounds = scanOutOfBounds,
            ScanCenterSolid = scanCenterSolid,
            ScanTopSolid = scanTopSolid,
            ScanBottomSolid = scanBottomSolid,
            ScanBottomLiquid = scanBottomLiquid,
            LiquidAbove = liquidAbove,
            LiquidCenter = liquidCenter,
            LiquidBelow = liquidBelow,
            HasWaterSurface = hasWaterSurface,
            WaterSurfaceYPx = waterSurfaceY,
            ColumnBlocked = columnBlocked,
            ColumnNearBlocked = columnNear,
        };
    }

    private static int FixedRoll(int min, int maxExclusive) => min;

    [TestCase]
    [RequireGodotRuntime]
    public void Ai068ProfilesCatalogAndTransformsMatchVanilla()
    {
        string[] types = ["Duck2", "DuckWhite2", "Seagull2", "Grebe2"];
        int[] ids = [363, 365, 603, 609];
        string[] grounds = ["Duck", "DuckWhite", "Seagull", "Grebe"];
        int[] groundIds = [362, 364, 602, 608];
        for (int i = 0; i < types.Length; i++)
        {
            AssertBool(AmbientCritter.IsAi068Type(types[i])).IsTrue();
            AssertBool(AmbientCritter.IsAi068NpcId(ids[i])).IsTrue();
            AssertInt(AmbientCritter.Ai068NpcId(types[i])).IsEqual(ids[i]);
            AssertString(AmbientCritter.Ai068TypeForNpcId(ids[i])).IsEqual(types[i]);
            AssertString(AmbientCritter.Ai068GroundType(ids[i])).IsEqual(grounds[i]);
            AssertInt(AmbientCritter.Ai068GroundNpcId(ids[i])).IsEqual(groundIds[i]);
            AssertBool(AmbientCritter.IsAi068BirdThatCanPoop(ids[i])).IsTrue();
            AssertString(CritterCatalog.WaterBirdTransformationFor(grounds[i], true, false)).IsEqual(types[i]);
            AssertString(CritterCatalog.WaterBirdTransformationFor(grounds[i], false, true)).IsEqual(types[i]);
            AssertString(CritterCatalog.WaterBirdTransformationFor(types[i], false, false)).IsEqual(grounds[i]);
        }
        AssertBool(AmbientCritter.IsAi068Type("Duck")).IsFalse();
        AssertBool(AmbientCritter.IsAi068Type("Bird")).IsFalse();
        AssertFloat(AmbientCritter.Ai068WidthPx).IsEqual(28f);
        AssertFloat(AmbientCritter.Ai068HeightPx).IsEqual(22f);
        AssertFloat(AmbientCritter.Ai068GravityPx).IsEqual(0.3f);
        AssertInt(AmbientCritter.Ai068LandingTicks).IsEqual(300);
        AssertInt(AmbientCritter.Ai068ColumnScanTiles).IsEqual(15);
        AssertInt(AmbientCritter.Ai068ColumnNearTiles).IsEqual(5);
        AssertInt(AmbientCritter.Ai068PoopProjectileId).IsEqual(1080);
        AssertBool(CritterCatalog.TryGetByType("Grebe", out var grebe)).IsTrue();
        if (grebe.TypeId == "Grebe")
        {
            AssertInt(grebe.Sheet).IsEqual(608);
            AssertInt(grebe.Frames).IsEqual(15);
            AssertInt(grebe.WidthPx).IsEqual(22);
            AssertInt(grebe.HeightPx).IsEqual(26);
            AssertString(grebe.ItemId).IsEqual("Grebe");
            AssertBool(grebe.Flies).IsFalse();
        }
        AssertBool(CritterCatalog.TryGetByType("Grebe2", out var grebe2)).IsTrue();
        if (grebe2.TypeId == "Grebe2")
        {
            AssertInt(grebe2.Sheet).IsEqual(609);
            AssertInt(grebe2.Frames).IsEqual(15);
            AssertInt(grebe2.WidthPx).IsEqual(28);
            AssertInt(grebe2.HeightPx).IsEqual(22);
            AssertBool(grebe2.Flies).IsTrue();
        }
        var initial = AmbientCritter.InitialAi068State(12f, 34f, -1);
        AssertFloat(initial.PositionXPx).IsEqual(12f);
        AssertFloat(initial.PositionYPx).IsEqual(34f);
        AssertInt(initial.Ai0).IsEqual(0);
        AssertFloat(initial.Ai1).IsEqual(0f);
        AssertInt(initial.Direction).IsEqual(-1);
        AssertInt(initial.SpriteDirection).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai068Mode0SwimWaterlineTakeoffAndGravityMatchVanilla()
    {
        // Dry mode0: noGravity false; emits ai0=1 and flips direction.
        var dry = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1),
            363, Ctx(), FixedRoll);
        AssertInt(dry.Ai0).IsEqual(1);
        AssertInt(dry.Direction).IsEqual(-1);
        AssertBool(dry.NoGravity).IsFalse();
        AssertFloat(AmbientCritter.Ai068ApplyGravity(0f)).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai068ApplyGravity(9.9f)).IsEqual(10f);

        // Wet inside player 100px rect: takeoff impulse -6 and flip direction.
        var spooked = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1),
            363, Ctx(wet: true, inside100: true,
            scanBottomLiquid: true, hasWaterSurface: true, waterSurfaceY: 106f),
            FixedRoll);
        AssertInt(spooked.Ai0).IsEqual(1);
        AssertInt(spooked.Direction).IsEqual(-1);
        AssertFloat(spooked.VelocityYPx).IsEqualApprox(-6f, 0.0001f);

        // Wet with life below max also takes off (-6).
        var hurt = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1),
            365, Ctx(wet: true, lifeBelow: true, scanBottomLiquid: true,
                scanBottomSolid: false, hasWaterSurface: true,
                waterSurfaceY: 106f), FixedRoll);
        AssertInt(hurt.Ai0).IsEqual(1);
        AssertFloat(hurt.VelocityYPx).IsEqual(-6f);

        // Wet swim steering (vx=1, dir=1): (1*19 + 2)/20 = 1.05.
        var swim = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1,
            vx: 1f, posY: 100f), 363,
            Ctx(wet: true, scanBottomLiquid: true,
                hasWaterSurface: true, waterSurfaceY: 106f), FixedRoll);
        // Waterline target = 106 - 6 = 100; posY == target -> vy = 0.
        AssertFloat(swim.VelocityXPx).IsEqualApprox(1.05f, 0.0001f);
        AssertFloat(swim.VelocityYPx).IsEqualApprox(0f, 0.0001f);
        AssertInt(swim.Ai0).IsEqual(0);
        AssertBool(swim.NoGravity).IsTrue();

        // Ahead obstacle flips direction and vy>0 halves.
        var obstacle = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1,
            vx: 0f, vy: 2f, posY: 100f), 363,
            Ctx(wet: true, scanCenterSolid: true, scanBottomLiquid: true,
                hasWaterSurface: true, waterSurfaceY: 100f), FixedRoll);
        AssertInt(obstacle.Direction).IsEqual(-1);
        AssertFloat(obstacle.VelocityYPx).IsEqualApprox(0.9f, 0.0001f);

        // No liquid in bottom ahead tile also flips direction.
        var noLiquid = AmbientCritter.StepAi068State(State(ai0: 0, direction: 1),
            365, Ctx(wet: true, scanBottomLiquid: false,
                hasWaterSurface: true, waterSurfaceY: 100f), FixedRoll);
        AssertInt(noLiquid.Direction).IsEqual(-1);

        // Out-of-bounds water scan flips direction.
        var oob = AmbientCritter.StepAi068State(State(ai0: 0, direction: -1),
            603, Ctx(wet: true, scanOutOfBounds: true, scanBottomLiquid: true,
                hasWaterSurface: true, waterSurfaceY: 100f), FixedRoll);
        AssertInt(oob.Direction).IsEqual(1);

        // Liquid byte branches when no explicit water surface:
        // centerY tile = floor(100/16)=6.
        // LiquidAbove=255 -> surface 6*16 - 255/16 = 80.0625, target 74.0625,
        // posY 100 > target -> vy -= 0.1.
        var above = AmbientCritter.StepAi068State(State(ai0: 0, posY: 100f),
            363, Ctx(wet: true, liquidAbove: 255, scanBottomLiquid: true),
            FixedRoll);
        AssertFloat(above.VelocityYPx).IsEqualApprox(-0.1f, 0.0001f);
        // Positive velocity is halved before the -0.1 waterline bobbing:
        // (6+1)*16 - 160/16 = 102 -> target 96; posY 200 far above target ->
        // vy 5 * 0.5 = 2.5 then -0.1 = 2.4 (clamp only when crossing target).
        var belowSurface = AmbientCritter.StepAi068State(State(ai0: 0, posY: 200f,
            vy: 5f), 363, Ctx(wet: true, liquidCenter: 160,
                scanBottomLiquid: true), FixedRoll);
        AssertFloat(belowSurface.VelocityYPx).IsEqualApprox(2.4f, 0.0001f);
        // Below-liquid tile branch when position above water target:
        // (6+2)*16 - 80/16 = 123 -> target 117; posY 100 <= 117 -> vy = 17.
        var snapped = AmbientCritter.StepAi068State(State(ai0: 0, posY: 100f),
            363, Ctx(wet: true, liquidBelow: 80, scanBottomLiquid: true),
            FixedRoll);
        AssertFloat(snapped.VelocityYPx).IsEqualApprox(17f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai068Mode1FlightSteeringBounceAndLandingMatchVanilla()
    {
        // Dead target returns early without changing state.
        var dead = AmbientCritter.StepAi068State(State(ai0: 1, ai1: 5f, vx: 1f),
            363, Ctx(playerDead: true, targetAlive: false), FixedRoll);
        AssertFloat(dead.Ai1).IsEqual(5f);
        AssertFloat(dead.VelocityXPx).IsEqual(1f);

        // Direction 1 from rest: vx += 0.1; no column block -> vy += 0.1.
        var accel = AmbientCritter.StepAi068State(State(ai0: 1, ai1: 1f,
            direction: 1), 363, Ctx(), FixedRoll);
        AssertFloat(accel.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(accel.VelocityYPx).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(accel.Ai1).IsEqual(2f);
        AssertBool(accel.NoGravity).IsTrue();

        // Direction 1 from opposite velocity -1: +0.1 -> -0.9, then <0 -> +0.05 = -0.85.
        var reverse = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: -1f), 363, Ctx(), FixedRoll);
        AssertFloat(reverse.VelocityXPx).IsEqualApprox(-0.85f, 0.0001f);

        // Speed cap ±3.
        var cap = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 2.95f), 363, Ctx(), FixedRoll);
        AssertFloat(cap.VelocityXPx).IsEqual(3f);
        var capNeg = AmbientCritter.StepAi068State(State(ai0: 1, direction: -1,
            vx: -2.95f), 363, Ctx(), FixedRoll);
        AssertFloat(capNeg.VelocityXPx).IsEqual(-3f);

        // Column blocked but not near: vy -= 0.1. Near extra -0.2.
        var blocked = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 1f), 363, Ctx(columnBlocked: true), FixedRoll);
        AssertFloat(blocked.VelocityYPx).IsEqualApprox(-0.1f, 0.0001f);
        var near = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 1f), 363, Ctx(columnBlocked: true, columnNear: true), FixedRoll);
        AssertFloat(near.VelocityYPx).IsEqualApprox(-0.3f, 0.0001f);
        var capUp = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 1f, vy: -3.95f), 363, Ctx(columnBlocked: true, columnNear: true),
            FixedRoll);
        AssertFloat(capUp.VelocityYPx).IsEqual(-4f);
        var capDown = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 1f, vy: 2.95f), 363, Ctx(), FixedRoll);
        AssertFloat(capDown.VelocityYPx).IsEqual(3f);

        // X bounce: oldVelocity 2 * -0.5 = -1, flip direction to -1.
        var bounceX = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 2f, oldVx: 2f, collideX: true), 363, Ctx(), FixedRoll);
        AssertInt(bounceX.Direction).IsEqual(-1);
        AssertFloat(bounceX.VelocityXPx).IsEqualApprox(-1.1f, 0.0001f);
        // Min bounce: dir 1 moving -1, old -1 -> *-.5 = .5 >0 && <2 -> 2,
        // then steering with direction -1 from +2 decelerates -0.1 -> 1.9.
        var minBounceX = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: -1f, oldVx: -1f, collideX: true), 363, Ctx(), FixedRoll);
        AssertInt(minBounceX.Direction).IsEqual(-1);
        AssertFloat(minBounceX.VelocityXPx).IsEqualApprox(1.85f, 0.0001f);

        // Y bounce min ±1 then column steering ±0.1.
        // oldVy -0.5 -> bounce 0.25 -> min 1 -> +0.1 = 1.1.
        var bounceYUp = AmbientCritter.StepAi068State(State(ai0: 1, direction: 1,
            vx: 1f, vy: 1f, oldVy: -0.5f, collideY: true), 363, Ctx(),
            FixedRoll);
        AssertFloat(bounceYUp.VelocityYPx).IsEqualApprox(1.1f, 0.0001f);
        // oldVy 0.5 -> -0.25 -> -1 -> blocked -0.1 => -1.1.
        var bounceYDown = AmbientCritter.StepAi068State(State(ai0: 1,
            direction: 1, vx: 1f, vy: -1f, oldVy: 0.5f, collideY: true), 363,
            Ctx(columnBlocked: true), FixedRoll);
        AssertFloat(bounceYDown.VelocityYPx).IsEqualApprox(-1.1f, 0.0001f);

        // Poop latch only while flying with condition+roll and localAi3==0.
        var poop = AmbientCritter.StepAi068State(State(ai0: 1, localAi3: 0),
            609, Ctx(poopCondition: true, poopRoll: true), FixedRoll);
        AssertBool(poop.SpawnsDropping).IsTrue();
        AssertInt(poop.LocalAi3).IsEqual(1);
        var poopAgain = AmbientCritter.StepAi068State(poop, 609,
            Ctx(poopCondition: true, poopRoll: true), FixedRoll);
        AssertBool(poopAgain.SpawnsDropping).IsFalse();
        var poopGround = AmbientCritter.StepAi068State(State(ai0: 0),
            609, Ctx(poopCondition: true, poopRoll: true), FixedRoll);
        AssertBool(poopGround.SpawnsDropping).IsFalse();

        // Landing at tick 300 with velocity.Y==0 transforms to type-1 with ai2 200..399.
        var land = AmbientCritter.StepAi068State(State(ai0: 1, ai1: 299f,
            direction: 1), 363, Ctx(), FixedRoll);
        AssertBool(land.TransformsToGround).IsTrue();
        AssertFloat(land.TransformAi2).IsEqual(200f);
        AssertInt(land.Ai0).IsEqual(0);
        AssertFloat(land.Ai1).IsEqual(0f);
        AssertFloat(land.VelocityXPx).IsEqual(0f);
        AssertFloat(land.VelocityYPx).IsEqual(0f);

        // Landing with collideY triggers transform even midair velocity.
        var landedByCollide = AmbientCritter.StepAi068State(State(ai0: 1,
            ai1: 300f, vx: 1f, vy: 2f, collideY: true), 365, Ctx(), FixedRoll);
        AssertBool(landedByCollide.TransformsToGround).IsTrue();

        // Landing in water resets mode0 without transforming.
        var waterLand = AmbientCritter.StepAi068State(State(ai0: 1,
            ai1: 300f, vx: 1f, vy: 2f), 603, Ctx(wet: true), FixedRoll);
        AssertBool(waterLand.TransformsToGround).IsFalse();
        AssertInt(waterLand.Ai0).IsEqual(0);
        AssertFloat(waterLand.Ai1).IsEqual(0f);
        AssertFloat(waterLand.VelocityXPx).IsEqual(0f);

        // Airborne at 300 ticks without landing keeps descending, decel x .98,
        // vy += .1 capped 2, and returns (no column steering).
        var glideDown = AmbientCritter.StepAi068State(State(ai0: 1,
            ai1: 300f, vx: 2f, vy: 2.5f), 609, Ctx(), FixedRoll);
        AssertBool(glideDown.TransformsToGround).IsFalse();
        AssertFloat(glideDown.VelocityXPx).IsEqualApprox(1.96f, 0.0001f);
        AssertFloat(glideDown.VelocityYPx).IsEqualApprox(2f, 0.0001f);
        AssertInt(glideDown.Ai0).IsEqual(1);
    }
}
