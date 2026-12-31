using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI008-CASTERS: pure vanilla AI_008 schedule, firing bounds, teleport
/// spot search/execution and summon timing for Fire Imp, Dark Caster and Tim.
/// </summary>
[TestSuite]
public partial class Ai008CasterExactTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        public List<string> Log { get; } = [];
        public Scripted(params int[] ints) => _ints = new Queue<int>(ints);
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
    }

    private static Enemy.CasterAi008State State(float cx = 500f,
        float cy = 500f, float vx = 0f, float ai0 = 0f, float ai1 = 0f,
        int direction = 1) =>
        new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            VelocityXPx = vx,
            Direction = direction,
            Ai0 = ai0,
            Ai1 = ai1,
        };

    private static Enemy.CasterAi008Context Ctx(float px = 500f, float py = 500f,
        bool targetValid = true, bool npc35 = false, bool redHat = false,
        bool goodWorld = false, bool host = true) =>
        new()
        {
            TargetValid = targetValid,
            PlayerCenterXPx = px,
            PlayerCenterYPx = py,
            AnyNpc35RedHat = npc35,
            RedHatSkeletronAdjustments = redHat,
            GoodWorldAndNpc113 = goodWorld,
            HostAiEnabled = host,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008ConstantsFiringBoundsDampingAndDirectionMatchVanilla()
    {
        AssertFloat(Enemy.CasterPixel).IsEqual(0.03125f);
        AssertFloat(Enemy.CasterVelocityDamp).IsEqual(0.93f);
        AssertFloat(Enemy.CasterStopThresholdPxPerTick).IsEqual(0.1f);
        AssertInt(Enemy.CasterFirstAttackTick).IsEqual(100);
        AssertInt(Enemy.CasterAttackStep).IsEqual(100);
        AssertInt(Enemy.CasterLastAttackTick).IsEqual(300);
        AssertInt(Enemy.CasterTeleportTick).IsEqual(650);
        AssertInt(Enemy.CasterCastWindupTicks).IsEqual(30);
        AssertInt(Enemy.CasterSummonTick).IsEqual(25);
        AssertInt(Enemy.FireImpSummonTick).IsEqual(10);
        AssertInt(Enemy.CasterTeleportDelayTicks).IsEqual(20);
        AssertInt(Enemy.FireImpTeleportDelayTicks).IsEqual(5);
        AssertFloat(Enemy.CasterFiringHalfWidthPx).IsEqual(910f);
        AssertFloat(Enemy.CasterFiringHalfHeightPx).IsEqual(550f);
        AssertFloat(Enemy.CasterViewWidthPx).IsEqual(1920f);
        AssertFloat(Enemy.CasterViewHeightPx).IsEqual(1200f);
        AssertFloat(Enemy.CasterViewInflationPx).IsEqual(50f);
        AssertInt(Enemy.CasterDefaultTicket).IsEqual(500);
        AssertInt(Enemy.FireImpTeleportRange).IsEqual(5);
        AssertInt(Enemy.CasterTeleportSearchRange).IsEqual(20);
        AssertInt(Enemy.CasterTeleportMaxAttempts).IsEqual(100);

        // Global firing rectangle: target center +/-910 x +/-550, right/bottom exclusive.
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, 500f, 500f)).IsTrue();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, 1410f, 500f)).IsTrue();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, 1411f, 500f)).IsFalse();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, 500f, 1050f)).IsTrue();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, 500f, 1051f)).IsFalse();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, -409f, -49f)).IsTrue();
        AssertBool(Enemy.Ai008InFiringDistance(500f, 500f, -410f, -50f)).IsFalse();

        var rng = new Scripted();
        var events = new Enemy.CasterAi008Events();
        // ai[0]==0 defaults to 500 then increments; target to the left sets -1.
        var state = State(vx: 1f, ai0: 0f, direction: 1);
        state = Enemy.StepAi008State(state, Enemy.CasterAiKind.DarkCaster,
            Ctx(px: 100f, py: 500f), rng.NextInt, events);
        AssertFloat(state.Ai0).IsEqual(501f);
        AssertInt(state.Direction).IsEqual(-1);
        AssertFloat(state.VelocityXPx).IsEqual(0.93f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertBool(events.NetUpdate).IsFalse();

        // Dead-zone |vx| < 0.1 after *0.93 becomes 0.
        var stopped = State(vx: 0.105f, ai0: 500f);
        stopped = Enemy.StepAi008State(stopped, Enemy.CasterAiKind.Tim,
            Ctx(), rng.NextInt, events);
        AssertFloat(stopped.VelocityXPx).IsEqual(0f);

        // TargetValid false keeps previous direction.
        var keep = State(ai0: 500f, direction: -1);
        keep = Enemy.StepAi008State(keep, Enemy.CasterAiKind.Tim,
            Ctx(targetValid: false, px: 900f), rng.NextInt, events);
        AssertInt(keep.Direction).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008CastTimingSummonTicksAndOffsetsMatchVanilla()
    {
        var rng = new Scripted();
        var events = new Enemy.CasterAi008Events();

        // Dark Caster: ai0 99 -> 100 sets ai1=30 then same tick decrements to 29.
        var dark = State(ai0: 99f, ai1: 0f);
        dark = Enemy.StepAi008State(dark, Enemy.CasterAiKind.DarkCaster,
            Ctx(), rng.NextInt, events);
        AssertFloat(dark.Ai0).IsEqual(100f);
        AssertFloat(dark.Ai1).IsEqual(29f);
        AssertBool(events.NetUpdate).IsTrue();
        AssertBool(events.SpawnSummon).IsFalse();
        for (int i = 0; i < 4; i++)
            dark = Enemy.StepAi008State(dark, Enemy.CasterAiKind.DarkCaster,
                Ctx(), rng.NextInt, events);
        AssertFloat(dark.Ai1).IsEqual(25f);
        AssertBool(events.SpawnSummon).IsTrue();
        AssertString(events.SummonTypeId).IsEqual("WaterSphere");
        AssertFloat(events.SummonCenterXPx).IsEqual(500f);
        AssertFloat(events.SummonCenterYPx).IsEqual(464f);
        AssertInt(events.CastSoundCount).IsEqual(1);

        // Tim at ai1==25 spawns ChaosBallTim at (CenterX, CenterY-36).
        var tim = State(ai0: 99f, ai1: 0f);
        bool timSummoned = false;
        string timType = string.Empty;
        float timY = 0f;
        for (int i = 0; i < 5; i++)
        {
            tim = Enemy.StepAi008State(tim, Enemy.CasterAiKind.Tim,
                Ctx(), rng.NextInt, events);
            if (i < 4) AssertBool(events.SpawnSummon).IsFalse();
            else
            {
                timSummoned = events.SpawnSummon;
                timType = events.SummonTypeId;
                timY = events.SummonCenterYPx;
            }
        }
        AssertBool(timSummoned).IsTrue();
        AssertString(timType).IsEqual("ChaosBallTim");
        AssertFloat(timY).IsEqual(464f);

        // Fire Imp: ai1 hits 10 on the 20th tick from 99; spawns BurningSphere
        // at (CenterX + Direction*8, CenterY-8).
        var imp = State(ai0: 99f, ai1: 0f, direction: 1);
        bool impSummoned = false;
        string impType = string.Empty;
        float impX = 0f;
        float impY = 0f;
        for (int i = 0; i < 20; i++)
        {
            imp = Enemy.StepAi008State(imp, Enemy.CasterAiKind.FireImp,
                Ctx(px: 100f, py: 500f), rng.NextInt, events);
            if (i == 18)
            {
                AssertFloat(imp.Ai1).IsEqual(11f);
                AssertBool(events.SpawnSummon).IsFalse();
            }
            if (i == 19)
            {
                impSummoned = events.SpawnSummon;
                impType = events.SummonTypeId;
                impX = events.SummonCenterXPx;
                impY = events.SummonCenterYPx;
            }
        }
        AssertBool(impSummoned).IsTrue();
        AssertString(impType).IsEqual("BurningSphere");
        // Target at X=100 < 500 sets direction -1.
        AssertInt(imp.Direction).IsEqual(-1);
        AssertFloat(impX).IsEqual(492f);
        AssertFloat(impY).IsEqual(492f);
        AssertInt(events.CastSoundCount).IsEqual(1);

        // Trigger ticks 200 and 300 also set ai1=30.
        foreach (int start in new[] { 199f, 299f })
        {
            var c = State(ai0: start, ai1: 0f);
            c = Enemy.StepAi008State(c, Enemy.CasterAiKind.DarkCaster,
                Ctx(), rng.NextInt, events);
            AssertFloat(c.Ai0).IsEqual(start + 1f);
            AssertFloat(c.Ai1).IsEqual(29f);
        }

        // Out of firing distance does not trigger the cast timer.
        var far = State(ai0: 99f, ai1: 0f);
        far = Enemy.StepAi008State(far, Enemy.CasterAiKind.DarkCaster,
            Ctx(px: 500f + 911f, py: 500f), rng.NextInt, events);
        AssertFloat(far.Ai0).IsEqual(100f);
        AssertFloat(far.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008GoodWorldAndRedHatEvenTickAdjustmentsMatchVanilla()
    {
        var rng = new Scripted();
        var events = new Enemy.CasterAi008Events();

        var normal = State(ai0: 100f);
        normal = Enemy.StepAi008State(normal, Enemy.CasterAiKind.FireImp,
            Ctx(), rng.NextInt, events);
        AssertFloat(normal.Ai0).IsEqual(101f);

        // GetGoodWorld Fire Imp with an active Wall of Flesh: +1 then even-step.
        var good = State(ai0: 100f);
        good = Enemy.StepAi008State(good, Enemy.CasterAiKind.FireImp,
            Ctx(goodWorld: true), rng.NextInt, events);
        AssertFloat(good.Ai0).IsEqual(102f);

        // From 99: normal +1 = 100 -> triggers cast; goodworld +1=101 -> even ->100
        // also triggers cast and lands on tick 100.
        var goodCast = State(ai0: 99f);
        goodCast = Enemy.StepAi008State(goodCast, Enemy.CasterAiKind.FireImp,
            Ctx(goodWorld: true), rng.NextInt, events);
        AssertFloat(goodCast.Ai0).IsEqual(100f);
        AssertFloat(goodCast.Ai1).IsEqual(29f);

        // Dark Caster with Red Hat Skeletron (NPC 35 ai[3]==1): sets localAI3
        // and steps only on even ai0 values; 100 -> 102 without cast.
        var red = State(ai0: 100f);
        red = Enemy.StepAi008State(red, Enemy.CasterAiKind.DarkCaster,
            Ctx(npc35: true), rng.NextInt, events);
        AssertFloat(red.Ai0).IsEqual(102f);
        AssertFloat(red.LocalAi3).IsEqual(1f);
        AssertFloat(red.Ai1).IsEqual(0f);

        var redCast = State(ai0: 98f);
        redCast = Enemy.StepAi008State(redCast, Enemy.CasterAiKind.DarkCaster,
            Ctx(npc35: true), rng.NextInt, events);
        AssertFloat(redCast.Ai0).IsEqual(100f);
        AssertFloat(redCast.Ai1).IsEqual(29f);
    }

    private sealed class Tiles
    {
        public readonly HashSet<(int X, int Y)> Active = [];
        public readonly HashSet<(int X, int Y)> Solid = [];
        public readonly HashSet<(int X, int Y)> Lava = [];
        public readonly HashSet<(int X, int Y)> DungeonWall = [];
        public bool IsActive(int x, int y) => Active.Contains((x, y));
        public bool IsSolid(int x, int y) => Solid.Contains((x, y));
        public bool IsLava(int x, int y) => Lava.Contains((x, y));
        public bool IsDungeonWall(int x, int y) => DungeonWall.Contains((x, y));
        public void AddFloor(int x, int y)
        {
            Active.Add((x, y));
            Solid.Add((x, y));
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008TeleportSpotSearchTilesLavaPlayersAndDungeonMatchVanilla()
    {
        var tiles = new Tiles();
        tiles.AddFloor(40, 20);
        var rng = new Scripted(40, 18);
        // self tile (6,6), target center tile (50,10); tile (40,20) is chosen
        // after skipping inactive rows 18 and 19.
        bool found = Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.Tim, false,
            null, tiles.IsActive, tiles.IsSolid, tiles.IsLava,
            tiles.IsDungeonWall, rng.NextInt, out int destX, out int destY);
        AssertBool(found).IsTrue();
        AssertInt(destX).IsEqual(40);
        AssertInt(destY).IsEqual(20);
        AssertInt(rng.Log.Count).IsEqual(2);
        AssertString(rng.Log[0]).IsEqual("I(30,71)");
        AssertString(rng.Log[1]).IsEqual("I(-10,31)");

        // Lava in the tile above the floor rejects the only candidate.
        var lavaTiles = new Tiles();
        lavaTiles.AddFloor(40, 20);
        lavaTiles.Lava.Add((40, 19));
        var lavaRng = new Scripted(40, 18);
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.Tim, false,
            null, lavaTiles.IsActive, lavaTiles.IsSolid, lavaTiles.IsLava,
            lavaTiles.IsDungeonWall, lavaRng.NextInt, out _, out _)).IsFalse();

        // A solid tile in the 3-wide x 4-high clearance band rejects it.
        var blocked = new Tiles();
        blocked.AddFloor(40, 20);
        blocked.Solid.Add((41, 18));
        blocked.Active.Add((41, 18));
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.Tim, false,
            null, blocked.IsActive, blocked.IsSolid, blocked.IsLava,
            blocked.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsFalse();

        // Dark Caster requires dungeon wall unless an NPC 35 exists.
        var darkTiles = new Tiles();
        darkTiles.AddFloor(40, 20);
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.DarkCaster, false,
            null, darkTiles.IsActive, darkTiles.IsSolid, darkTiles.IsLava,
            darkTiles.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsFalse();
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.DarkCaster, true,
            null, darkTiles.IsActive, darkTiles.IsSolid, darkTiles.IsLava,
            darkTiles.IsDungeonWall, new Scripted(40, 18).NextInt,
            out int dx2, out int dy2)).IsTrue();
        AssertInt(dx2).IsEqual(40);
        AssertInt(dy2).IsEqual(20);
        var wallTiles = new Tiles();
        wallTiles.AddFloor(40, 20);
        wallTiles.DungeonWall.Add((40, 19));
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.DarkCaster, false,
            null, wallTiles.IsActive, wallTiles.IsSolid, wallTiles.IsLava,
            wallTiles.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsTrue();

        // Player hitbox (and its velocity-extended union) intersecting the
        // inflated 5-tile rectangle rejects the spot.
        var player = new[]
        {
            new Enemy.CasterAi008PlayerRect
            {
                Left = 600f,
                Top = 272f,
                Width = 20f,
                Height = 42f,
            },
        };
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.Tim, false,
            player, tiles.IsActive, tiles.IsSolid, tiles.IsLava,
            tiles.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsFalse();
        var movingAway = new[]
        {
            new Enemy.CasterAi008PlayerRect
            {
                Left = 100f,
                Top = 100f,
                Width = 20f,
                Height = 42f,
                VelocityXPx = 20f,
            },
        };
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 800f, 160f, Enemy.CasterAiKind.Tim, false,
            movingAway, tiles.IsActive, tiles.IsSolid, tiles.IsLava,
            tiles.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsTrue();

        // More than 2000 px Manhattan between self and target tiles aborts
        // before any RNG roll (AI_AttemptToFindTeleportSpot early-out).
        var farRng = new Scripted(40, 18);
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            100f, 100f, 100f + 2200f, 100f, Enemy.CasterAiKind.Tim, false,
            null, tiles.IsActive, tiles.IsSolid, tiles.IsLava,
            tiles.IsDungeonWall, farRng.NextInt, out _, out _)).IsFalse();
        AssertInt(farRng.Log.Count).IsEqual(0);

        // Tile within +/-1 of self is skipped.
        var selfNear = new Tiles();
        selfNear.AddFloor(40, 20);
        AssertBool(Enemy.TryFindAi008TeleportSpot(
            40f * 16f + 8f, 19f * 16f + 8f, 800f, 160f,
            Enemy.CasterAiKind.Tim, false, null,
            selfNear.IsActive, selfNear.IsSolid, selfNear.IsLava,
            selfNear.IsDungeonWall, new Scripted(40, 18).NextInt,
            out _, out _)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008TeleportExecuteTriggerAndCooldownMatchVanilla()
    {
        var rng = new Scripted();
        var events = new Enemy.CasterAi008Events();

        // Pending ai[2..3] executes at the start of the tick: center becomes
        // (ai2*16+8, ai3*16-20), velocity zero, ai2/ai3 cleared, 2 sounds/dust.
        var execute = State(cx: 100f, cy: 100f, vx: 5f, ai0: 500f);
        execute.Ai2 = 40f;
        execute.Ai3 = 20f;
        execute = Enemy.StepAi008State(execute, Enemy.CasterAiKind.DarkCaster,
            Ctx(), rng.NextInt, events);
        AssertBool(events.Teleported).IsTrue();
        AssertInt(events.TeleportSoundCount).IsEqual(2);
        AssertInt(events.TeleportDustBursts).IsEqual(2);
        AssertFloat(execute.CenterXPx).IsEqual(648f);
        AssertFloat(execute.CenterYPx).IsEqual(300f);
        AssertFloat(execute.VelocityXPx).IsEqual(0f);
        AssertFloat(execute.Ai2).IsEqual(0f);
        AssertFloat(execute.Ai3).IsEqual(0f);
        AssertFloat(execute.Ai0).IsEqual(501f);

        // ai0 >= 650 resets to 1 on host and schedules teleport: Tim delay20
        // becomes 19 after the same-tick ai1 decrement; ai2/3 hold tile coords.
        var tiles = new Tiles();
        for (int x = 0; x <= 100; x++)
            tiles.AddFloor(x, 20);
        var trigger = State(cx: 100f, cy: 100f, ai0: 649f);
        var triggerRng = new Scripted(48, 18);
        trigger = Enemy.StepAi008State(trigger, Enemy.CasterAiKind.Tim,
            new Enemy.CasterAi008Context
            {
                TargetValid = true,
                PlayerCenterXPx = 800f,
                PlayerCenterYPx = 160f,
                HostAiEnabled = true,
                IsActiveTile = tiles.IsActive,
                IsSolidTile = tiles.IsSolid,
                IsLavaTile = tiles.IsLava,
                IsDungeonWallTile = tiles.IsDungeonWall,
            }, triggerRng.NextInt, events);
        AssertFloat(trigger.Ai0).IsEqual(1f);
        AssertFloat(trigger.Ai1).IsEqual(19f);
        AssertFloat(trigger.Ai2).IsEqual(48f);
        AssertFloat(trigger.Ai3).IsEqual(20f);
        AssertBool(events.NetUpdate).IsTrue();
        AssertBool(events.Teleported).IsFalse();
        var triggerTileX = trigger.Ai2;
        var triggerTileY = trigger.Ai3;

        // Next tick executes the pending teleport.
        trigger = Enemy.StepAi008State(trigger, Enemy.CasterAiKind.Tim,
            Ctx(), new Scripted().NextInt, events);
        AssertBool(events.Teleported).IsTrue();
        AssertFloat(trigger.CenterXPx).IsEqual(triggerTileX * 16f + 8f);
        AssertFloat(trigger.CenterYPx).IsEqual(triggerTileY * 16f - 20f);
        AssertFloat(trigger.Ai2).IsEqual(0f);
        AssertFloat(trigger.Ai3).IsEqual(0f);

        // Fire Imp delay is 5: ai1 becomes 4 after the same-tick decrement.
        var fire = State(cx: 100f, cy: 100f, ai0: 649f);
        fire = Enemy.StepAi008State(fire, Enemy.CasterAiKind.FireImp,
            new Enemy.CasterAi008Context
            {
                TargetValid = true,
                PlayerCenterXPx = 800f,
                PlayerCenterYPx = 160f,
                HostAiEnabled = true,
                IsActiveTile = tiles.IsActive,
                IsSolidTile = tiles.IsSolid,
                IsLavaTile = tiles.IsLava,
                IsDungeonWallTile = tiles.IsDungeonWall,
            }, new Scripted(48, 18).NextInt, events);
        AssertFloat(fire.Ai0).IsEqual(1f);
        AssertFloat(fire.Ai1).IsEqual(4f);
        AssertFloat(fire.Ai2).IsEqual(48f);
        AssertFloat(fire.Ai3).IsEqual(20f);

        // Non-host does not schedule teleports.
        var noHost = State(cx: 100f, cy: 100f, ai0: 649f);
        noHost = Enemy.StepAi008State(noHost, Enemy.CasterAiKind.Tim,
            Ctx(host: false), rng.NextInt, events);
        AssertFloat(noHost.Ai0).IsEqual(650f);
        AssertFloat(noHost.Ai1).IsEqual(0f);
        AssertFloat(noHost.Ai2).IsEqual(0f);
        AssertFloat(noHost.Ai3).IsEqual(0f);

        // Host with no valid tile resets ai0=1 but leaves ai1/ai2/ai3 zero.
        var noSpot = State(cx: 100f, cy: 100f, ai0: 649f);
        var empty = new Tiles();
        noSpot = Enemy.StepAi008State(noSpot, Enemy.CasterAiKind.Tim,
            new Enemy.CasterAi008Context
            {
                TargetValid = true,
                PlayerCenterXPx = 800f,
                PlayerCenterYPx = 160f,
                HostAiEnabled = true,
                IsActiveTile = empty.IsActive,
                IsSolidTile = empty.IsSolid,
                IsLavaTile = empty.IsLava,
                IsDungeonWallTile = empty.IsDungeonWall,
            }, new Scripted(48, 18).NextInt, events);
        AssertFloat(noSpot.Ai0).IsEqual(1f);
        AssertFloat(noSpot.Ai1).IsEqual(0f);
        AssertFloat(noSpot.Ai2).IsEqual(0f);
        AssertFloat(noSpot.Ai3).IsEqual(0f);
    }
}
