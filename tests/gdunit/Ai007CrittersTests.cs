using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-GROUND-CRITTERS: pure vanilla AI_007_TownEntities behavior for
/// wild ground critters (profiles, critter timers, speed table, wet specials).
/// </summary>
[TestSuite]
public partial class Ai007CrittersTests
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

    private static Ai007Town.State State(
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f,
        float localAi3 = 0f, int direction = 1, float vx = 0f,
        float vy = 0f, float posX = 100f, float posY = 100f,
        bool wet = false, bool onFloor = true)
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
            Wet = wet,
            OnFloor = onFloor,
        };
    }

    private static Ai007Town.Context Ctx(
        bool flag = false, bool atGoodRest = false, bool canHomeLeash = false,
        bool avoidFalling = false, bool headSolid = false,
        bool midSolid = false, bool feetSolid = false, bool jumpSix = false,
        bool jumpLow = false, bool aboveTile20 = false, bool drowning = false,
        int liquidAboveFeet = 0, int myTileX = 10, int homeX = 10,
        bool critterCanHitPlayer = false, bool critterBadLuck = false)
    {
        return new Ai007Town.Context
        {
            Flag = flag,
            Homeless = false,
            HasHome = true,
            AtGoodRestingSpot = atGoodRest,
            CanTeleportHome = false,
            CanHomeLeash = canHomeLeash,
            MyTileX = myTileX,
            MyTileY = 10,
            HomeFloorX = homeX,
            HomeFloorY = 10,
            AvoidFallingAhead = avoidFalling,
            DrowningCurrently = drowning,
            WillDrownAtFeet = drowning,
            LiquidAboveFeetTiles = liquidAboveFeet,
            FloorSupportCount = 3,
            AheadHeadSolid = headSolid,
            AheadMidSolid = midSolid,
            AheadFeetSolid = feetSolid,
            JumpSixClear = jumpSix,
            JumpLowClear = jumpLow,
            BottomAboveTileTopOver20 = aboveTile20,
            LifeFraction = 1f,
            CritterCanHitPlayer = critterCanHitPlayer,
            CritterBadLuckSuccess = critterBadLuck,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007CritterProfilesCoverAllGroundCritters()
    {
        var expected = new (string Type, int Id)[]
        {
            ("Bunny", 46), ("BunnySlimed", 303), ("BunnyXmas", 337),
            ("GoldBunny", 443), ("PartyBunny", 540),
            ("Squirrel", 299), ("SquirrelRed", 538), ("SquirrelGold", 539),
            ("Mouse", 300), ("GoldMouse", 447), ("Rat", 610),
            ("Penguin", 148), ("PenguinBlack", 149),
            ("Frog", 361), ("GoldFrog", 445),
            ("Scorpion", 366), ("ScorpionBlack", 367),
            ("Duck", 362), ("DuckWhite", 364), ("Grebe", 608),
            ("Seagull", 602), ("Turtle", 616), ("TurtleJungle", 617),
            ("SeaTurtle", 625), ("BoundTownSlimeYellow", 687),
            ("GoldfishWalker", 230), ("GoldGoldfishWalker", 593),
        };
        foreach (var (type, id) in expected)
        {
            var p = Ai007Town.ResolveCritterProfile(type);
            AssertBool(p.Valid).OverrideFailureMessage(type).IsTrue();
            AssertInt(p.NpcId).OverrideFailureMessage(type).IsEqual(id);
            AssertBool(p.IsTownCritter).OverrideFailureMessage(type).IsTrue();
            AssertBool(p.IsTownNpc).OverrideFailureMessage(type).IsFalse();
            AssertBool(p.IsTownPet).OverrideFailureMessage(type).IsFalse();
        }
        string[] gems =
        [
            "Amethyst", "Topaz", "Sapphire", "Emerald", "Ruby", "Diamond", "Amber",
        ];
        for (int i = 0; i < gems.Length; i++)
        {
            var sq = Ai007Town.ResolveCritterProfile($"GemSquirrel{gems[i]}");
            AssertBool(sq.Valid).IsTrue();
            AssertInt(sq.NpcId).IsEqual(639 + i);
            AssertBool(sq.Rodent15).IsTrue();
            AssertFloat(sq.WidthPx).IsEqual(18f);
            AssertFloat(sq.HeightPx).IsEqual(20f);
            var bun = Ai007Town.ResolveCritterProfile($"GemBunny{gems[i]}");
            AssertBool(bun.Valid).IsTrue();
            AssertInt(bun.NpcId).IsEqual(646 + i);
            AssertBool(bun.Rodent15).IsFalse();
        }
        AssertBool(Ai007Town.ResolveCritterProfile("Grasshopper").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("GoldGrasshopper").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("Butterfly").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("Bird").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("Duck2").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("FairyCritterPink").Valid).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("Goldfish").Valid).IsFalse();

        AssertBool(Ai007Town.ResolveCritterProfile("Mouse").IsMouseFlag7).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("GoldMouse").IsMouseFlag7).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("Rat").IsMouseFlag7).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("Squirrel").Rodent15).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("SquirrelRed").Rodent15).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("SquirrelGold").Rodent15).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("Turtle").IsTurtleFlag8).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("TurtleJungle").IsTurtleFlag8).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("SeaTurtle").IsSeaTurtle).IsTrue();
        foreach (string frog in new[] { "Frog", "GoldFrog", "BoundTownSlimeYellow" })
        {
            var p = Ai007Town.ResolveCritterProfile(frog);
            AssertBool(p.IsFrogFlag9).IsTrue();
            AssertBool(p.CanBreathUnderWater).IsTrue();
        }
        AssertBool(Ai007Town.ResolveCritterProfile("Turtle").CanBreathUnderWater).IsTrue();
        AssertBool(Ai007Town.ResolveCritterProfile("Duck").CanBreathUnderWater).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007CritterIdleWalkTimeoutAndNoWeatherRestMatchVanilla()
    {
        // Idle critter start: 200+Next(0,300)+Next(200,400).
        var bunny = Ai007Town.ResolveCritterProfile("Bunny");
        var rng = new Rng([50, 300], fallback: 1);
        var started = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            bunny, Ctx(avoidFalling: false, canHomeLeash: false), rng.NextInt);
        AssertFloat(started.Ai0).IsEqual(1f);
        AssertFloat(started.Ai1).IsEqual(550f);
        AssertBool(rng.Calls.Contains("I(0,300)")).IsTrue();
        AssertBool(rng.Calls.Contains("I(200,400)")).IsTrue();

        // Walking timeout for critter: 300+Next(0,300)-Next(0,100).
        var rng2 = new Rng([40, 25], fallback: 1);
        var timeout = Ai007Town.Step(State(ai0: 1, ai1: 1, direction: 1,
            vy: -1f), bunny, Ctx(canHomeLeash: false), rng2.NextInt);
        AssertFloat(timeout.Ai0).IsEqual(0f);
        AssertFloat(timeout.Ai1).IsEqual(315f);

        // Critters never take the night/rain resting branch even when flagged
        // and at the home resting spot.
        var night = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            bunny, Ctx(flag: true, atGoodRest: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(night.Ai0).IsEqual(1f);
        AssertFloat(night.Ai1).IsEqual(499f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007CritterSpeedTableAndWetSpecialsMatchVanilla()
    {
        // Mouse flag7: max 2 accel 1 -> vx=1.
        var mouse = Ai007Town.ResolveCritterProfile("Mouse");
        var mouseStep = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            mouse, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(mouseStep.VelocityXPx).IsEqualApprox(1f, 0.0001f);

        // Squirrel rodent15 max 1.5 accel .07 -> .07.
        var squirrel = Ai007Town.ResolveCritterProfile("Squirrel");
        var sqStep = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            squirrel, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(sqStep.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Penguin base max 1 accel .07 -> .07.
        var penguin = Ai007Town.ResolveCritterProfile("Penguin");
        var penStep = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            penguin, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(penStep.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Turtle flag8 wet 2/1 -> 1; dry .5/.07 -> .07.
        var turtle = Ai007Town.ResolveCritterProfile("Turtle");
        var turtleWet = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            wet: true), turtle, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(turtleWet.VelocityXPx).IsEqualApprox(1f, 0.0001f);
        var turtleDry = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            turtle, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(turtleDry.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Sea turtle 625 wet 2.5/1 -> 1; dry .2/.07 -> .07.
        var sea = Ai007Town.ResolveCritterProfile("SeaTurtle");
        var seaWet = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            wet: true), sea, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(seaWet.VelocityXPx).IsEqualApprox(1f, 0.0001f);
        var seaDry = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            sea, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(seaDry.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Frog flag9 wet near-rest pumps vx += max*10*dir = 10.
        var frog = Ai007Town.ResolveCritterProfile("Frog");
        var frogWet = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            wet: true), frog, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(frogWet.VelocityXPx).IsEqualApprox(10f, 0.0001f);
        // Moving frog wet damps vx *.9.
        var frogMove = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 1f, wet: true), frog, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(frogMove.VelocityXPx).IsEqualApprox(0.9f, 0.0001f);
        // BoundTownSlimeYellow 687 shares flag9.
        var mystic = Ai007Town.ResolveCritterProfile("BoundTownSlimeYellow");
        var mysticWet = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            wet: true), mystic, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(mysticWet.VelocityXPx).IsEqualApprox(10f, 0.0001f);

        // Mouse idle flag7 halves vx then decels by .1: 2 -> 1 -> .9.
        var idle = Ai007Town.Step(State(ai0: 0, ai1: 500, direction: 1,
            vx: 2f), mouse, Ctx(), new Rng(fallback: 1).NextInt);
        AssertFloat(idle.VelocityXPx).IsEqualApprox(0.9f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007CritterJumpAndDrownRulesMatchVanilla()
    {
        // Bunny 2-tile obstacle jump: -6 + gravity .3 = -5.7.
        var bunny = Ai007Town.ResolveCritterProfile("Bunny");
        var jump = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            bunny, Ctx(headSolid: true, midSolid: true, jumpSix: true),
            new Rng(fallback: 1).NextInt);
        AssertBool(jump.Jumped).IsTrue();
        // TownCritter air jump gets the extra *1.2 lift: -6*1.2+0.3 = -6.9.
        AssertFloat(jump.VelocityYPx).IsEqualApprox(-6.9f, 0.0001f);
        AssertFloat(jump.LocalAi3).IsEqual(100f);

        // Blocked 2-tile obstacle without headroom reverses direction.
        var turn = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1,
            vx: 0.5f), bunny, Ctx(headSolid: true, midSolid: true),
            new Rng(fallback: 1).NextInt);
        AssertInt(turn.Direction).IsEqual(-1);
        AssertFloat(turn.VelocityXPx).IsLess(0f);

        // Duck 1-tile low step jump when above tile top >20px.
        var duck = Ai007Town.ResolveCritterProfile("Duck");
        var low = Ai007Town.Step(State(ai0: 1, ai1: 500, direction: 1),
            duck, Ctx(midSolid: false, feetSolid: true, aboveTile20: true,
                jumpLow: true), new Rng(fallback: 1).NextInt);
        AssertInt(low.Direction).IsEqual(1);
        AssertBool(low.Jumped).IsTrue();
        // TownCritter extra *1.2 lift: -4.4*1.2 + .3 = -4.98.
        AssertFloat(low.VelocityYPx).IsEqualApprox(-4.98f, 0.001f);
        // Vanilla drown-jump requires isLikeATownNPC (townNPC), so wild
        // critters do not drown-jump even when wet and not water-breathing.
        var drownState = State(ai0: 1, ai1: 500, direction: 1, vx: 0.5f,
            wet: true);
        var drown = Ai007Town.Step(drownState, bunny,
            Ctx(drowning: true, liquidAboveFeet: 3),
            new Rng(fallback: 1).NextInt);
        AssertBool(drown.Jumped).IsFalse();
        // Frog is flag11 (water-breathing) and cannot drown either.
        var frog = Ai007Town.ResolveCritterProfile("Frog");
        var frogDrown = Ai007Town.Step(drownState, frog,
            Ctx(drowning: false, liquidAboveFeet: 3),
            new Rng(fallback: 1).NextInt);
        AssertBool(frogDrown.Jumped).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai007SquirrelCritterTurnOnPlayerAndFighterProfileMatchVanilla()
    {
        foreach (string type in new[]
        {
            "Squirrel", "SquirrelRed", "SquirrelGold",
            "GemSquirrelAmethyst", "GemSquirrelTopaz", "GemSquirrelSapphire",
            "GemSquirrelEmerald", "GemSquirrelRuby", "GemSquirrelDiamond",
            "GemSquirrelAmber",
        })
        {
            var p = Ai007Town.ResolveCritterProfile(type);
            AssertBool(p.CanTurnOnPlayer).OverrideFailureMessage(type).IsTrue();
            var fighter = Enemy.ResolveAi003FighterProfile(type);
            AssertBool(fighter.Valid).OverrideFailureMessage(type).IsTrue();
            AssertFloat(fighter.BaseMaxSpeedPx).IsEqual(1f);
            AssertFloat(fighter.AccelPx).IsEqual(0.07f);
            AssertFloat(fighter.Drag).IsEqual(0.8f);
            AssertBool(fighter.DayDiscouragedImmune).IsTrue();
            AssertBool(fighter.DoorPushAllowed).IsFalse();
            AssertBool(fighter.CanLunge).IsFalse();
            AssertBool(fighter.HasSwipeAttack).IsFalse();
        }
        AssertBool(Ai007Town.ResolveCritterProfile("Bunny").CanTurnOnPlayer).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("Mouse").CanTurnOnPlayer).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("Bunny").Valid).IsFalse();

        var squirrel = Ai007Town.ResolveCritterProfile("Squirrel");
        // Hit + bad luck roll sets ai[3] = 2 while continuing the AI_007 tick.
        var triggered = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            squirrel, Ctx(critterCanHitPlayer: true, critterBadLuck: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(triggered.Ai3).IsEqual(2f);
        AssertFloat(triggered.Ai0).IsEqual(1f);
        // Missing LOS or roll leaves ai[3] untouched.
        var noHit = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            squirrel, Ctx(critterCanHitPlayer: false, critterBadLuck: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(noHit.Ai3).IsEqual(0f);
        var noLuck = Ai007Town.Step(State(ai0: 0, ai1: 0, direction: 1),
            squirrel, Ctx(critterCanHitPlayer: true, critterBadLuck: false),
            new Rng(fallback: 1).NextInt);
        AssertFloat(noLuck.Ai3).IsEqual(0f);

        // Generic converted squirrel AI_003 pure step accelerates along target X.
        var profile = Enemy.ResolveAi003FighterProfile("Squirrel");
        var fighterState = new Enemy.Ai003FighterState
        {
            Heading = Vector3.Right,
            FacingSign = 1,
        };
        var fighterCtx = new Enemy.Ai003FighterContext
        {
            TargetHeading = Vector3.Right,
            TargetValid = true,
            OnFloor = true,
            TargetAtOrAboveBottom = true,
            HorizontalDistanceToTargetPx = 120f,
            VerticalCenterDeltaPx = 0f,
            TargetCenterDistancePx = 120f,
            LifeFraction = 1f,
        };
        var stepped = Enemy.StepAi003FighterState(fighterState, profile, fighterCtx);
        AssertFloat(stepped.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        // Generic AI_003 rest-hop from zero entry velocity: 5 - 0.3 gravity.
        AssertFloat(stepped.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);
        AssertBool(stepped.JumpedThisTick).IsTrue();
    }
}
