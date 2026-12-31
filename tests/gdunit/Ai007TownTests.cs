using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-TOWN-CORE: pure vanilla AI_007_TownEntities movement, timers,
/// speed table, home leash, resting, jumps, doors and gravity.
/// </summary>
[TestSuite]
public partial class Ai007TownTests
{
    private sealed class Rng
    {
        private readonly Queue<int> _ints;
        private readonly int _fallback;
        public List<string> Calls { get; } = [];
        public Rng(int[]? ints = null, int fallback = 1)
        {
            _ints = new Queue<int>(ints ?? []);
            _fallback = fallback;
        }
        public int NextInt(int min, int maxExclusive)
        {
            Calls.Add($"I({min},{maxExclusive})");
            int value = _ints.Count > 0 ? _ints.Dequeue() : _fallback;
            return Math.Clamp(value, min, maxExclusive - 1);
        }
    }

    private static Ai007Town.Profile TownProfile(string id = "Guide") =>
        Ai007Town.ResolveProfile(id);

    private static Ai007Town.State State(
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f,
        float localAi3 = 0f, int direction = 1, float vx = 0f,
        float vy = 0f, float posX = 100f, float posY = 100f,
        bool onFloor = true)
    {
        return new Ai007Town.State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            LocalAi3 = localAi3,
            Direction = direction,
            SpriteDirection = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            PositionXPx = posX,
            PositionYPx = posY,
            OnFloor = onFloor,
        };
    }

    private static Ai007Town.Context Ctx(
        bool flag = false, bool talking = false, int talkingDir = 0,
        bool homeless = false, bool atHome = false,
        bool atGoodRest = false, bool canTeleport = false,
        bool canHomeLeash = true, int myTileX = 10, int myTileY = 10,
        int homeX = 10, int homeY = 10, bool avoidFalling = false,
        bool keepWalking = false, bool drowning = false,
        bool willDrownFeet = false, int liquidAboveFeet = 0,
        int floorSupport = 3, bool headSolid = false,
        bool midSolid = false, bool feetSolid = false,
        bool headDoor = false, bool doorOpened = false,
        bool jumpSix = false, bool jumpFive = false,
        bool jumpLow = false, bool aboveTile20 = false,
        bool threat = false, bool talkValid = false,
        int talkDir = 0, bool stuck = false, float life = 1f,
        bool sitFurniture = false, int sitDir = 1,
        bool slimeAirNoSupport = false, bool socialEnabled = false,
        bool canTalk = false, bool partner = false, bool partnerPet = false,
        int partnerDir = 1, int partnerSlot = 0, bool partyActive = false,
        bool partyRole = false, bool partyPlayer = false,
        int partyPlayerDir = 1, bool tavernPlayer = false,
        int tavernPlayerDir = 1, bool facePlayer = false,
        int facePlayerDir = 1, bool sittingSpot = false,
        int sittingDir = 1)
    {
        return new Ai007Town.Context
        {
            Flag = flag,
            Homeless = homeless,
            HasHome = true,
            AtMyHomeFloor = atHome,
            AtGoodRestingSpot = atGoodRest,
            CanTeleportHome = canTeleport,
            CanHomeLeash = canHomeLeash,
            Talking = talking,
            TalkingDirection = talkingDir,
            MyTileX = myTileX,
            MyTileY = myTileY,
            HomeFloorX = homeX,
            HomeFloorY = homeY,
            AvoidFallingAhead = avoidFalling,
            KeepWalkingAhead = keepWalking,
            DrowningCurrently = drowning,
            WillDrownAtFeet = willDrownFeet,
            LiquidAboveFeetTiles = liquidAboveFeet,
            FloorSupportCount = floorSupport,
            AheadHeadSolid = headSolid,
            AheadMidSolid = midSolid,
            AheadFeetSolid = feetSolid,
            AheadHeadIsDoor = headDoor,
            DoorOpenedAhead = doorOpened,
            JumpSixClear = jumpSix,
            JumpFiveClear = jumpFive,
            JumpLowClear = jumpLow,
            BottomAboveTileTopOver20 = aboveTile20,
            ThreatNearby = threat,
            TalkTargetValid = talkValid,
            TalkTargetDirection = talkDir,
            StuckCondition = stuck,
            LifeFraction = life,
            HasSitFurnitureAtHome = sitFurniture,
            SitDirection = sitDir,
            TownSlimeInAirNoSupport = slimeAirNoSupport,
            SocialEnabled = socialEnabled,
            CanTalk = canTalk,
            NearbyTownPartnerAvailable = partner,
            NearbyTownPartnerIsPet = partnerPet,
            NearbyTownPartnerSlot = partnerSlot,
            NearbyTownPartnerDirection = partnerDir,
            PartyActive = partyActive,
            PartyRoleAllowed = partyRole,
            PartyPlayerAvailable = partyPlayer,
            PartyPlayerSlot = 0,
            PartyPlayerDirection = partyPlayerDir,
            TavernPlayerAvailable = tavernPlayer,
            TavernPlayerSlot = 0,
            TavernPlayerDirection = tavernPlayerDir,
            FacePlayerAvailable = facePlayer,
            FacePlayerSlot = 0,
            FacePlayerDirection = facePlayerDir,
            SittingSpotAtFeet = sittingSpot,
            SittingDirection = sittingDir,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007ProfilesAndRestingHelpersMatchVanilla()
    {
        var guide = Ai007Town.ResolveProfile("Guide");
        AssertBool(guide.Valid).IsTrue();
        AssertInt(guide.NpcId).IsEqual(22);
        AssertBool(guide.IsTownNpc).IsTrue();
        AssertBool(guide.ShortNpc).IsTrue();
        AssertFloat(guide.WidthPx).IsEqual(18f);
        AssertFloat(guide.HeightPx).IsEqual(40f);
        AssertBool(Ai007Town.ResolveProfile("OldMan").IsOldMan).IsTrue();
        AssertBool(Ai007Town.ResolveProfile("TravellingMerchant").IsTravellingMerchant).IsTrue();
        AssertBool(Ai007Town.ResolveProfile("Angler").IsAngler).IsTrue();
        AssertInt(Ai007Town.ResolveProfile("Tavernkeep").NpcId).IsEqual(550);
        AssertInt(Ai007Town.ResolveProfile("BestiaryGirl").NpcId).IsEqual(633);
        AssertInt(Ai007Town.ResolveProfile("Princess").NpcId).IsEqual(663);
        AssertBool(Ai007Town.ResolveProfile("Guide").IsTownPet).IsFalse();
        var cat = Ai007Town.ResolveProfile("TownCat");
        AssertBool(cat.IsTownPet).IsTrue();
        AssertBool(cat.IsTownSlime).IsFalse();
        AssertInt(cat.NpcId).IsEqual(637);
        var slime = Ai007Town.ResolveProfile("TownSlimeCopper");
        AssertBool(slime.IsTownPet).IsTrue();
        AssertBool(slime.IsTownSlime).IsTrue();
        AssertBool(slime.CanBreathUnderWater).IsTrue();
        AssertBool(Ai007Town.ResolveProfile("NotATownNpc").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveProfile("DemonEye").Valid).IsFalse();

        var mouse = Ai007Town.ResolveCritterProfile("Mouse");
        AssertBool(mouse.Valid).IsTrue();
        AssertBool(mouse.IsTownCritter).IsTrue();
        AssertBool(mouse.IsMouseFlag7).IsTrue();
        var squirrel = Ai007Town.ResolveCritterProfile("Squirrel");
        AssertBool(squirrel.Rodent15).IsTrue();
        var turtle = Ai007Town.ResolveCritterProfile("Turtle");
        AssertBool(turtle.IsTurtleFlag8).IsTrue();
        AssertBool(turtle.CanBreathUnderWater).IsTrue();
        var sea = Ai007Town.ResolveCritterProfile("SeaTurtle");
        AssertBool(sea.IsSeaTurtle).IsTrue();
        var frog = Ai007Town.ResolveCritterProfile("Frog");
        AssertBool(frog.IsFrogFlag9).IsTrue();

        // IsInAGoodRestingSpot: exactly same tile by day; at night sitting ai0=5
        // allows +-7 tiles.
        AssertBool(Ai007Town.IsInAGoodRestingSpot(true, 0f, 10, 20, 10, 20)).IsTrue();
        AssertBool(Ai007Town.IsInAGoodRestingSpot(true, 5f, 17, 20, 10, 20)).IsFalse();
        AssertBool(Ai007Town.IsInAGoodRestingSpot(false, 5f, 17, 27, 10, 20)).IsTrue();
        AssertBool(Ai007Town.IsInAGoodRestingSpot(false, 5f, 18, 20, 10, 20)).IsFalse();
        AssertBool(Ai007Town.IsInAGoodRestingSpot(false, 0f, 17, 20, 10, 20)).IsFalse();

        // Walk prediction fall gate: solid ahead => false (can walk);
        // no solid and no liquid => true (avoid fall); lava or >= height
        // liquid also true; town critters skip avoidance.
        AssertBool(Ai007Town.ShouldAvoidFalling(false, true, 1, 10, 10,
            true, false, 0, 40)).IsFalse();
        AssertBool(Ai007Town.ShouldAvoidFalling(false, true, 1, 10, 10,
            false, false, 0, 40)).IsTrue();
        AssertBool(Ai007Town.ShouldAvoidFalling(false, true, 1, 10, 10,
            true, true, 0, 40)).IsTrue();
        AssertBool(Ai007Town.ShouldAvoidFalling(false, true, 1, 10, 10,
            true, false, 3, 40)).IsTrue();
        AssertBool(Ai007Town.ShouldAvoidFalling(false, true, 1, 10, 10,
            true, false, 2, 40)).IsFalse();
        AssertBool(Ai007Town.ShouldAvoidFalling(true, true, 1, 10, 10,
            false, false, 0, 40)).IsFalse();
        AssertBool(Ai007Town.ShouldAvoidFalling(false, false, -1, 60, 10,
            false, false, 0, 40)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007IdleStartsWalkTurnsAndHomeLeashMatchVanilla()
    {
        var profile = TownProfile();
        // Idle, clear ground ahead, timer elapsed -> ai0=1, timer 200..499,
        // walk start counter isn't pure but timer captures Next(200).
        var rng = new Rng([111], fallback: 1);
        var started = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            profile, Ctx(avoidFalling: false), rng.NextInt);
        AssertFloat(started.Ai0).IsEqual(1f);
        AssertFloat(started.Ai1).IsEqual(311f);
        AssertFloat(started.LocalAi3).IsEqual(0f);
        AssertFloat(started.VelocityYPx).IsEqual(0.3f);

        // Avoid falling ahead -> turns around and sets 60+Next(120).
        var rngTurn = new Rng([77], fallback: 1);
        var turned = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            profile, Ctx(avoidFalling: true), rngTurn.NextInt);
        AssertFloat(turned.Ai0).IsEqual(0f);
        AssertInt(turned.Direction).IsEqual(-1);
        AssertFloat(turned.Ai1).IsEqual(137f);

        // Home leash: outside ±50 moving away flips toward home.
        var far = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1,
            posX: 100f), profile,
            Ctx(myTileX: 70, homeX: 10), new Rng(fallback: 1).NextInt);
        AssertInt(far.Direction).IsEqual(-1);
        // Inside ±25: Next(80)==0 flips and sets LocalAi3=200.
        var rngFlip = new Rng([0], fallback: 1);
        var inner = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1,
            posX: 200f), profile,
            Ctx(myTileX: 10, homeX: 10, canHomeLeash: true), rngFlip.NextInt);
        AssertInt(inner.Direction).IsEqual(-1);
        AssertFloat(inner.LocalAi3).IsEqual(200f);
        AssertBool(rngFlip.Calls.Contains("I(0,80)")).IsTrue();
        // localAI3 > 0 blocks the random flip.
        var blocked = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1,
            localAi3: 5f, posX: 200f), profile,
            Ctx(myTileX: 10, homeX: 10), new Rng([0], fallback: 1).NextInt);
        AssertInt(blocked.Direction).IsEqual(1);
        AssertFloat(blocked.LocalAi3).IsEqual(4f);

        // Night/rain at home: decelerate to 0; with sit furniture sets ai0=5
        // and 900+Next(10800) timer.
        var decel = Ai007Town.Step(State(ai0: 0, ai1: 0, vx: 0.5f),
            profile, Ctx(flag: true, atHome: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(decel.VelocityXPx).IsLess(0.5f);
        AssertFloat(decel.Ai0).IsEqual(0f);
        var rngSit = new Rng([400], fallback: 1);
        var sat = Ai007Town.Step(State(ai0: 0, ai1: 0, vx: 0.05f),
            profile, Ctx(flag: true, atHome: true, sitFurniture: true,
                sitDir: -1), rngSit.NextInt);
        AssertFloat(sat.Ai0).IsEqual(5f);
        AssertFloat(sat.Ai1).IsEqual(1300f);
        AssertInt(sat.Direction).IsEqual(-1);
        AssertBool(sat.SittingForced).IsTrue();
        AssertInt(sat.Direction).IsNotEqual(0);

        // Night away from home: set direction home and start walking with
        // 200+Next(200).
        var goHome = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            profile, Ctx(flag: true, atHome: false, myTileX: 30, homeX: 10),
            new Rng([55], fallback: 1).NextInt);
        AssertInt(goHome.Direction).IsEqual(-1);
        AssertFloat(goHome.Ai0).IsEqual(1f);
        AssertFloat(goHome.Ai1).IsEqual(255f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007WalkingSpeedTableAndTimersMatchVanilla()
    {
        // Base Guide: max 1, accel .07 -> vx=.07, gravity .3.
        var guide = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            TownProfile(), Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(guide.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(guide.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(guide.Ai1).IsEqual(499f);

        // Overspeed on floor: 2 > 1 and velocity.Y==0 -> velocity*=0.8.
        var over = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 2f), TownProfile(), Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(over.VelocityXPx).IsEqualApprox(1.6f, 0.0001f);

        // Drowning (flag21): skips timer/leash decrement and activates friendly
        // boost 1.5+(1-life)*0.9 = 1.95 accel .1 (Guide CAN drown).
        var drown = Ai007Town.Step(State(ai0: 1, ai1: 100, direction: 1,
            posX: 900f), TownProfile(),
            Ctx(drowning: true, life: 0.5f, flag: false,
                myTileX: 40, homeX: 10), new Rng(fallback: 1).NextInt);
        AssertFloat(drown.Ai1).IsEqual(100f);
        AssertFloat(drown.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);

        // Mouse flag7: max 2 accel 1 -> vx=1.
        var mouse = Ai007Town.ResolveCritterProfile("Mouse");
        var mouseStep = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            mouse, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(mouseStep.VelocityXPx).IsEqualApprox(1f, 0.0001f);

        // Squirrel Rodent15: max 1.5 accel .07.
        var squirrel = Ai007Town.ResolveCritterProfile("Squirrel");
        var sqStep = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            squirrel, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(sqStep.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Turtle flag8: wet max 2 accel 1, dry max .5 accel .07.
        var turtle = Ai007Town.ResolveCritterProfile("Turtle");
        var turtleWet = State(ai0: 1, ai1: 500, direction: 1);
        turtleWet.Wet = true;
        var tw = Ai007Town.Step(turtleWet, turtle, Ctx(),
            new Rng(fallback: 1).NextInt);
        AssertFloat(tw.VelocityXPx).IsEqualApprox(1f, 0.0001f);
        var td = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            turtle, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(td.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Sea turtle 625: wet max 2.5 accel 1, dry max .2 accel .07.
        var sea = Ai007Town.ResolveCritterProfile("SeaTurtle");
        var seaWetState = State(ai0: 1, ai1: 500, direction: 1);
        seaWetState.Wet = true;
        var sw = Ai007Town.Step(seaWetState, sea, Ctx(),
            new Rng(fallback: 1).NextInt);
        AssertFloat(sw.VelocityXPx).IsEqualApprox(1f, 0.0001f);
        var sd = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            sea, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(sd.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Town slime wet flag13: max 2 accel .2.
        var slime = Ai007Town.ResolveProfile("TownSlimeBlue");
        var slimeWet = State(ai0: 1, ai1: 500, direction: 1);
        slimeWet.Wet = true;
        var sw2 = Ai007Town.Step(slimeWet, slime, Ctx(),
            new Rng(fallback: 1).NextInt);
        AssertFloat(sw2.VelocityXPx).IsEqualApprox(0.2f, 0.0001f);

        // Home walk leash: outside ±35 moving toward home at x>homeX*16
        // drains ai1 by extra 5 then normal 1.
        var leash = Ai007Town.Step(State(ai0: 1, ai1: 100, direction: 1,
            posX: 500f), TownProfile(),
            Ctx(myTileX: 50, homeX: 10, homeless: false),
            new Rng(fallback: 1).NextInt);
        AssertFloat(leash.Ai1).IsEqual(94f);

        // Walking timed out: ai0=0, ai1=300+Next(300)+Next(900).
        var rng = new Rng([10, 20], fallback: 1);
        var timeout = Ai007Town.Step(State(ai0: 1, ai1: 1, direction: 1,
            vy: -1f), TownProfile(), Ctx(), rng.NextInt);
        AssertFloat(timeout.Ai0).IsEqual(0f);
        AssertFloat(timeout.Ai1).IsEqual(330f);
        AssertFloat(timeout.LocalAi3).IsEqual(60f);

        // Walking reaches good resting spot during rain/night -> ai0=0.
        var rest = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            TownProfile(), Ctx(flag: true, atGoodRest: true),
            new Rng([25], fallback: 1).NextInt);
        AssertFloat(rest.Ai0).IsEqual(0f);
        AssertFloat(rest.Ai1).IsEqual(225f);
        AssertFloat(rest.LocalAi3).IsEqual(60f);

        // Wet gravity swaps to 0.2 / max 7; noGravity skips.
        var wetState = State(ai0: 1, ai1: 500, vy: 6.95f);
        wetState.Wet = true;
        var wetGravity = Ai007Town.Step(wetState, TownProfile(), Ctx(),
            new Rng(fallback: 1).NextInt);
        AssertFloat(wetGravity.VelocityYPx).IsEqual(7f);
        var noGrav = State(ai0: 1, ai1: 500, vy: 0f);
        noGrav.NoGravity = true;
        var ng = Ai007Town.Step(noGrav, TownProfile(), Ctx(),
            new Rng(fallback: 1).NextInt);
        AssertFloat(ng.VelocityYPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007ObstacleJumpsDoorsDrownAndStuckMatchVanilla()
    {
        // 2-tile obstacle (head+mid solid): jump -6 then gravity +0.3 = -5.7.
        var jump6 = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            TownProfile(), Ctx(headSolid: true, midSolid: true,
                jumpSix: true), new Rng(fallback: 1).NextInt);
        AssertFloat(jump6.VelocityYPx).IsEqualApprox(-5.7f, 0.0001f);
        AssertBool(jump6.Jumped).IsTrue();
        AssertFloat(jump6.LocalAi3).IsEqual(100f);
        // No headroom -> turn around and flip velocity.
        var turn6 = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), TownProfile(), Ctx(headSolid: true, midSolid: true,
                jumpSix: false), new Rng(fallback: 1).NextInt);
        AssertInt(turn6.Direction).IsEqual(-1);
        AssertFloat(turn6.VelocityXPx).IsLess(0f);
        AssertBool(turn6.Jumped).IsFalse();

        // 1-tile obstacle (mid solid): -5 + 0.3 = -4.7.
        var jump5 = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            TownProfile(), Ctx(midSolid: true, jumpFive: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(jump5.VelocityYPx).IsEqualApprox(-4.7f, 0.0001f);
        // Low step needs BottomAboveTileTopOver20 and no top slope: -4.4+0.3.
        var low = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            TownProfile(), Ctx(feetSolid: true, aboveTile20: true,
                jumpLow: true), new Rng(fallback: 1).NextInt);
        AssertFloat(low.VelocityYPx).IsEqualApprox(-4.1f, 0.0001f);
        var lowNoClear = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), TownProfile(), Ctx(feetSolid: true,
                aboveTile20: true, jumpLow: false), new Rng(fallback: 1).NextInt);
        AssertInt(lowNoClear.Direction).IsEqual(-1);

        // Door: flag true makes opening succeed branch add +80 to timer;
        // failed open flips direction.
        var doorOpen = Ai007Town.Step(State(ai0: 1, ai1: 200, direction: 1),
            TownProfile(), Ctx(flag: true, headDoor: true,
                doorOpened: true), new Rng(fallback: 1).NextInt);
        AssertFloat(doorOpen.Ai1).IsNotEqual(199f);
        AssertBool(doorOpen.Ai1 > 199f).IsTrue();
        var doorShut = Ai007Town.Step(State(ai0: 1, ai1: 200, direction: 1),
            TownProfile(), Ctx(flag: true, headDoor: true,
                doorOpened: false), new Rng(fallback: 1).NextInt);
        AssertInt(doorShut.Direction).IsEqual(-1);

        // Avoid falling turns around while dry; with drowning flag21 it does
        // not turn (but turns when floor support <=2).
        var edge = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), TownProfile(), Ctx(avoidFalling: true),
            new Rng(fallback: 1).NextInt);
        AssertInt(edge.Direction).IsEqual(-1);
        var edgeDrown = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), TownProfile(), Ctx(avoidFalling: true,
                drowning: true, floorSupport: 3),
            new Rng(fallback: 1).NextInt);
        AssertInt(edgeDrown.Direction).IsEqual(1);
        var noSupport = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), TownProfile(), Ctx(avoidFalling: true,
                floorSupport: 2), new Rng([12], fallback: 1).NextInt);
        AssertFloat(noSupport.Ai0).IsEqual(0f);
        AssertFloat(noSupport.Ai1).IsEqual(62f);
        AssertFloat(noSupport.LocalAi3).IsEqual(-1f);

        // Drown jump: liquid above feet 3 -> sqrt((3*16+16)*0.6)=5.36656,
        // wet air lift *1.2 then gravity +0.3 = -6.13988.
        var drownState = State(ai0: 1, ai1: 500, direction: 1, vx: 0.5f);
        drownState.Wet = true;
        var drownJump = Ai007Town.Step(drownState, TownProfile(),
            Ctx(drowning: true, liquidAboveFeet: 3, floorSupport: 3),
            new Rng(fallback: 1).NextInt);
        AssertBool(drownJump.Jumped).IsTrue();
        AssertFloat(drownJump.VelocityYPx).IsEqualApprox(-7.23613f, 0.001f);
        AssertFloat(drownJump.LocalAi3).IsEqual(100f);

        // Stuck condition accumulates LocalAi2 and triggers at 30: reset,
        // timer 200+Next(300), flip direction and velocity.
        var stuckState = State(ai0: 1, ai1: 500, direction: 1);
        for (int i = 0; i < 30; i++)
            stuckState = Ai007Town.Step(stuckState, TownProfile(),
                Ctx(stuck: true), new Rng(fallback: 1).NextInt);
        AssertInt(stuckState.Direction).IsEqual(-1);
        AssertFloat(stuckState.LocalAi2).IsEqual(0f);
        AssertBool(stuckState.Ai1 >= 200f && stuckState.Ai1 < 600f).IsTrue();

        // Town slime air no-support resets walk.
        var slime = Ai007Town.ResolveProfile("TownSlimeBlue");
        var airState = State(ai0: 1, ai1: 500, direction: 1, vy: -1f);
        airState.Wet = false;
        var airReset = Ai007Town.Step(airState, slime,
            Ctx(slimeAirNoSupport: true), new Rng([5], fallback: 1).NextInt);
        AssertFloat(airReset.Ai0).IsEqual(0f);
        AssertFloat(airReset.Ai1).IsEqual(55f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007StationaryTalkAndPetIdleStatesMatchVanilla()
    {
        // ai0=2/11: decel .8, timer decrements, random 1/60 turn when
        // LocalAi3==0 -> set LocalAi3=60.
        var rng = new Rng([0], fallback: 1);
        var st = Ai007Town.Step(State(ai0: 2, ai1: 5, localAi3: 1f,
            direction: 1, vx: 1f), TownProfile(),
            Ctx(), rng.NextInt);
        AssertFloat(st.VelocityXPx).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(st.Ai1).IsEqual(4f);
        AssertInt(st.Direction).IsEqual(-1);
        AssertFloat(st.LocalAi3).IsEqual(60f);
        var timeout = Ai007Town.Step(State(ai0: 11, ai1: 1, localAi3: 5f),
            TownProfile(), Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(timeout.Ai0).IsEqual(0f);
        AssertFloat(timeout.Ai1).IsEqual(61f);
        AssertFloat(timeout.LocalAi3).IsEqual(40f);

        // ai0=8 threat latch raises timer to 180 when <60.
        var threat = Ai007Town.Step(State(ai0: 8, ai1: 50),
            TownProfile(), Ctx(threat: true), new Rng(fallback: 1).NextInt);
        AssertFloat(threat.Ai1).IsEqual(180f);
        // Stationary timeout -> ai0=0 and 60+Next(60).
        var timedOut = Ai007Town.Step(State(ai0: 4, ai1: 0),
            TownProfile(), Ctx(), new Rng([17], fallback: 1).NextInt);
        AssertFloat(timedOut.Ai0).IsEqual(0f);
        AssertFloat(timedOut.Ai1).IsEqual(77f);
        AssertFloat(timedOut.LocalAi3).IsEqual(31f);

        // ai0=5 without furniture cleared to 0 immediately then times out.
        var sitNoFurniture = Ai007Town.Step(State(ai0: 5, ai1: 500),
            TownProfile(), Ctx(sitFurniture: false),
            new Rng([9], fallback: 1).NextInt);
        AssertFloat(sitNoFurniture.Ai0).IsEqual(0f);
        var sitWithFurniture = Ai007Town.Step(State(ai0: 5, ai1: 500),
            TownProfile(), Ctx(sitFurniture: true), new Rng(fallback: 1).NextInt);
        AssertFloat(sitWithFurniture.Ai0).IsEqual(5f);
        AssertFloat(sitWithFurniture.Ai1).IsEqual(499f);

        // Talk states 6/7/18/19: valid target faces it; invalid target ends.
        var talk = Ai007Town.Step(State(ai0: 18, ai1: 10, localAi3: 0f,
            direction: 1), TownProfile(),
            Ctx(talkValid: true, talkDir: -1), new Rng(fallback: 1).NextInt);
        AssertFloat(talk.Ai1).IsEqual(9f);
        AssertFloat(talk.LocalAi3).IsEqual(2f);
        AssertInt(talk.Direction).IsEqual(-1);
        var talkEnd = Ai007Town.Step(State(ai0: 6, ai1: 10, direction: 1),
            TownProfile(), Ctx(talkValid: false),
            new Rng([4], fallback: 1).NextInt);
        AssertFloat(talkEnd.Ai0).IsEqual(0f);
        AssertFloat(talkEnd.Ai1).IsEqual(64f);
        AssertFloat(talkEnd.LocalAi3).IsEqual(31f);

        // Talking with player forces ai0=0, ai1=300, localAI3=100 and faces
        // the player direction.
        var talking = Ai007Town.Step(State(ai0: 1, ai1: 50, direction: 1),
            TownProfile(), Ctx(talking: true, talkingDir: -1),
            new Rng(fallback: 1).NextInt);
        AssertFloat(talking.Ai0).IsEqual(0f);
        AssertFloat(talking.Ai1).IsEqual(299f);
        AssertFloat(talking.LocalAi3).IsEqual(99f);
        AssertInt(talking.Direction).IsEqual(-1);

        // TownCat pet idle animation: ai1 in 100..150 and Next(120)==0 sets
        // ai0=20+Next(20,23), ai1=200+Next(300).
        var cat = Ai007Town.ResolveProfile("TownCat");
        var petRng = new Rng([0, 21, 33], fallback: 1);
        var pet = Ai007Town.Step(State(ai0: 0, ai1: 120, vx: 0f),
            cat, Ctx(myTileX: 10, homeX: 20), petRng.NextInt);
        AssertBool(petRng.Calls.Count >= 3).IsTrue();
        AssertFloat(pet.Ai0).IsEqual(21f);
        AssertFloat(pet.Ai1).IsGreater(199f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007SocialPairTalkEmoteIdlePartyPirateFaceAndSittingMatchVanilla()
    {
        var guide = TownProfile("Guide");
        // Pair talk: Next(300)==0, Next(2)=1, Next(3)=2 -> timer 420*2=840.
        var talkRng = new Rng([0, 1, 2], fallback: 1);
        var talk = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            guide, Ctx(socialEnabled: true, canTalk: true, partner: true,
                partnerDir: 1, partnerSlot: 0, canHomeLeash: false),
            talkRng.NextInt);
        AssertFloat(talk.Ai0).IsEqual(3f);
        AssertFloat(talk.Ai1).IsEqual(840f);
        AssertInt(talk.Direction).IsEqual(1);
        AssertBool(talk.SocialPartnerSignalRequested).IsTrue();
        AssertInt(talk.SocialPartnerSignalAi0).IsEqual(4);
        AssertFloat(talk.SocialPartnerTimer).IsEqual(840f);
        AssertInt(talk.SocialPartnerDirection).IsEqual(-1);

        // Pair emote: talk roll fails, Next(1800)==0, Next(2)=1, Next(3)=2,
        // LocalAi2=Next(4)=1, LocalAi3=Next(2)=1.
        var emoteRng = new Rng([1, 0, 1, 2, 1, 1], fallback: 1);
        var emote = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            guide, Ctx(socialEnabled: true, canTalk: true, partner: true,
                partnerDir: -1, partnerSlot: 2, canHomeLeash: false),
            emoteRng.NextInt);
        AssertFloat(emote.Ai0).IsEqual(16f);
        AssertFloat(emote.Ai1).IsEqual(840f);
        AssertFloat(emote.Ai2).IsEqual(2f);
        AssertFloat(emote.LocalAi2).IsEqual(1f);
        AssertInt(emote.Direction).IsEqual(-1);
        AssertBool(emote.SocialPartnerSignalRequested).IsTrue();
        AssertInt(emote.SocialPartnerSignalAi0).IsEqual(17);
        AssertInt(emote.SocialPartnerDirection).IsEqual(1);

        // Idle pause 2 after talk/emote/party/tavern fail.
        var idleRng = new Rng([1, 1, 1, 1, 0, 1], fallback: 1);
        var idle = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            guide, Ctx(socialEnabled: true, canTalk: true,
                canHomeLeash: false), idleRng.NextInt);
        AssertFloat(idle.Ai0).IsEqual(2f);
        AssertFloat(idle.Ai1).IsEqual(45f);
        AssertFloat(idle.Ai2).IsEqual(0f);

        // PartyGirl 208 party emote 6: nextInt(1200)==0 and player available.
        var partyGirl = TownProfile("PartyGirl");
        var party = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            partyGirl, Ctx(socialEnabled: true, partyPlayer: true,
                partyPlayerDir: -1, canHomeLeash: false),
            new Rng([0], fallback: 1).NextInt);
        AssertFloat(party.Ai0).IsEqual(6f);
        AssertFloat(party.Ai1).IsEqual(300f);
        AssertInt(party.Direction).IsEqual(-1);

        // Tavernkeep 18: party roll fails, nextInt(600)==0, player nearby.
        var tavern = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            TownProfile("Tavernkeep"),
            Ctx(socialEnabled: true, tavernPlayer: true,
                tavernPlayerDir: 1, canHomeLeash: false),
            new Rng([1, 0], fallback: 1).NextInt);
        AssertFloat(tavern.Ai0).IsEqual(18f);
        AssertFloat(tavern.Ai1).IsEqual(300f);
        AssertInt(tavern.Direction).IsEqual(1);

        // Pirate 11: party/tavern/idle rolls fail, pirate Next(600)==0,
        // Next(1,4)=3 -> timer 90.
        var pirate = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            TownProfile("Pirate"),
            Ctx(socialEnabled: true, canHomeLeash: false),
            new Rng([1, 1, 1, 0, 3], fallback: 1).NextInt);
        AssertFloat(pirate.Ai0).IsEqual(11f);
        AssertFloat(pirate.Ai1).IsEqual(90f);

        // Face player 7: party/tavern/idle/pirate rolls fail, face 0.
        var face = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1),
            guide, Ctx(socialEnabled: true, facePlayer: true,
                facePlayerDir: 1, canHomeLeash: false),
            new Rng([1, 1, 1, 1, 0], fallback: 1).NextInt);
        AssertFloat(face.Ai0).IsEqual(7f);
        AssertFloat(face.Ai1).IsEqual(220f);
        AssertInt(face.Direction).IsEqual(1);

        // Auto-sit ai0=5 from walking when chair is at feet: Next(300)==0,
        // Next(10800)=250 -> 900+250=1150.
        var sitRng = new Rng([0, 250], fallback: 1);
        var sit = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            guide, Ctx(socialEnabled: true, sittingSpot: true,
                sittingDir: -1, canHomeLeash: false), sitRng.NextInt);
        AssertFloat(sit.Ai0).IsEqual(5f);
        AssertFloat(sit.Ai1).IsEqual(1150f);
        AssertInt(sit.Direction).IsEqual(-1);
        AssertFloat(sit.VelocityXPx).IsEqual(0f);
        AssertFloat(sit.VelocityYPx).IsEqual(0.3f); // gravity applied after social
        AssertBool(sit.SittingTriggered).IsTrue();

        // Dog 638 cannot auto-sit (SittingNumberPositive false).
        var dog = TownProfile("TownDog");
        var dogSit = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            dog, Ctx(socialEnabled: true, sittingSpot: true,
                sittingDir: 1, canHomeLeash: false),
            new Rng([0, 250], fallback: 1).NextInt);
        AssertBool(dogSit.SittingTriggered).IsFalse();
        AssertFloat(dogSit.Ai0).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007ShimmerState25ScanCooldownTransparencyAndCompletionMatchVanilla()
    {
        // ai0=25: ai1==0 zeros vx, wet false, far landing sets ai2=30.
        var state = State(ai0: 25f, ai1: 0f, direction: 1, vx: 2f);
        state.ShimmerTransparency = 0.89f;
        var farCtx = new Ai007Town.ShimmerContext
        {
            LandingFound = true,
            LandingDistancePx = 600f,
            WetCollision = false,
        };
        bool active = Ai007Town.StepShimmerState(ref state, farCtx,
            out bool teleported, out bool completed);
        AssertBool(active).IsTrue();
        AssertBool(teleported).IsTrue();
        AssertBool(completed).IsFalse();
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        // Teleport sets ai2=30, then the same tick decrements it to 29.
        AssertFloat(state.Ai2).IsEqual(29f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.ShimmerTransparency).IsEqual(0.89f);
        AssertFloat(state.VelocityYPx).IsEqual(0.3f); // gravity only this tick
        // ai2 counts down without ai1 progress until it reaches 0 -> ai1=1.
        for (int i = 0; i < 28; i++)
            Ai007Town.StepShimmerState(ref state, farCtx, out _, out _);
        AssertFloat(state.Ai2).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        Ai007Town.StepShimmerState(ref state, new Ai007Town.ShimmerContext(),
            out _, out _);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(1f);

        // Near landing (<560) leaves ai2=0 and continues normal state 25 progress.
        var near = State(ai0: 25f, ai1: 0f, direction: 1);
        near.ShimmerTransparency = 0.89f;
        var nearCtx = new Ai007Town.ShimmerContext
        {
            LandingFound = true,
            LandingDistancePx = 100f,
        };
        Ai007Town.StepShimmerState(ref near, nearCtx, out bool nearTeleport,
            out _);
        AssertBool(nearTeleport).IsTrue();
        AssertFloat(near.Ai2).IsEqual(0f);
        AssertFloat(near.Ai1).IsEqual(1f);

        // Wet collision holds ai1 at 30 and transparency; velocity = -4*transp + .3.
        var wet = State(ai0: 25f, ai1: 29f, direction: 1);
        wet.ShimmerTransparency = 0.89f;
        var wetCtx = new Ai007Town.ShimmerContext { WetCollision = true };
        Ai007Town.StepShimmerState(ref wet, wetCtx, out _, out _);
        AssertFloat(wet.Ai1).IsEqual(30f);
        AssertFloat(wet.ShimmerTransparency).IsEqual(0.89f);
        AssertFloat(wet.VelocityYPx).IsEqualApprox(-4f * 0.89f + 0.3f, 0.0001f);

        // Dry collision drains transparency 1/60 per tick after ai1>=30 and
        // completes at ai1>=75 with transparency 0: reset ai, vy=-4 + gravity .3.
        var dry = State(ai0: 25f, ai1: 29f, direction: 1);
        dry.ShimmerTransparency = 0.89f;
        bool done = false;
        int steps = 0;
        while (!done && steps < 120)
        {
            Ai007Town.StepShimmerState(ref dry,
                new Ai007Town.ShimmerContext { WetCollision = false },
                out _, out done);
            steps++;
        }
        AssertBool(done).IsTrue();
        AssertInt(steps).IsEqual(54);
        AssertFloat(dry.Ai0).IsEqual(0f);
        AssertFloat(dry.Ai1).IsEqual(0f);
        AssertFloat(dry.Ai2).IsEqual(0f);
        AssertFloat(dry.Ai3).IsEqual(0f);
        AssertFloat(dry.ShimmerTransparency).IsEqual(0f);
        AssertFloat(dry.VelocityXPx).IsEqual(0f);
        AssertFloat(dry.VelocityYPx).IsEqualApprox(-3.7f, 0.0001f);

        // Non-25 state is passed through unchanged.
        var notShimmer = State(ai0: 0f, ai1: 500f);
        AssertBool(Ai007Town.StepShimmerState(ref notShimmer,
            new Ai007Town.ShimmerContext(), out _, out _)).IsFalse();
        AssertFloat(notShimmer.Ai0).IsEqual(0f);
    }
}
