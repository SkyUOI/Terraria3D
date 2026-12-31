using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI008-LIBRARIAN: pure vanilla AI_008 coverage for NPC 693
/// LibrarianSkeleton against NPC.cs 17741-18380, 16254-16420, 52511-52560
/// and StrikeNPC_Inner 67767-67860.
/// </summary>
[TestSuite]
public partial class Ai008LibrarianTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        public List<string> Log { get; } = [];
        public Scripted(params int[] ints) => _ints = new Queue<int>(ints);
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"{min},{maxExclusive}");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
    }

    private static Enemy.CasterAi008State State(
        float cx = 500f, float cy = 500f, float ai0 = 0f, float ai1 = 0f,
        int direction = 1) =>
        new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            Direction = direction,
            Ai0 = ai0,
            Ai1 = ai1,
        };

    private static Enemy.CasterAi008Context Ctx(
        float px = 800f, float py = 500f, bool host = true) =>
        new()
        {
            TargetValid = true,
            PlayerCenterXPx = px,
            PlayerCenterYPx = py,
            Difficulty = "Classic",
            HostAiEnabled = host,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008LibrarianSpawnCountersCastScheduleAndHitResetMatchVanilla()
    {
        var events = new Enemy.CasterAi008Events();
        var ctx = Ctx(px: 100f, py: 500f);

        // First tick: ai0==0 -> 500 then increment to 501; localAI1=150;
        // localAI0 increments 0->1, localAI3 stays 0 until localAI0 > 1.
        var state = State(ai0: 0f, direction: 1);
        state = Enemy.StepAi008State(state, Enemy.CasterAiKind.LibrarianSkeleton,
            ctx, new Scripted().NextInt, events);
        AssertFloat(state.Ai0).IsEqual(501f);
        AssertFloat(state.LocalAi1).IsEqual(150f);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.LocalAi2).IsEqual(0f);
        AssertFloat(state.LocalAi3).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(-1);

        // Second tick: localAI0 1->2 and localAI3 latches direction.
        state = Enemy.StepAi008State(state, Enemy.CasterAiKind.LibrarianSkeleton,
            ctx, new Scripted().NextInt, events);
        AssertFloat(state.LocalAi0).IsEqual(2f);
        AssertFloat(state.LocalAi3).IsEqual(-1f);

        // Standard else-branch cast schedule: 100/200/300, firing distance.
        var cast = State(ai0: 99f);
        cast = Enemy.StepAi008State(cast, Enemy.CasterAiKind.LibrarianSkeleton,
            Ctx(px: 800f), new Scripted().NextInt, events);
        AssertFloat(cast.Ai0).IsEqual(100f);
        AssertFloat(cast.Ai1).IsEqual(29f);
        AssertBool(events.NetUpdate).IsTrue();
        foreach (float start in new[] { 199f, 299f })
        {
            var c = State(ai0: start);
            c = Enemy.StepAi008State(c, Enemy.CasterAiKind.LibrarianSkeleton,
                Ctx(px: 800f), new Scripted().NextInt, events);
            AssertFloat(c.Ai0).IsEqual(start + 1f);
            AssertFloat(c.Ai1).IsEqual(29f);
        }
        var outside = State(ai0: 99f);
        outside = Enemy.StepAi008State(outside, Enemy.CasterAiKind.LibrarianSkeleton,
            Ctx(px: 1500f, py: 500f), new Scripted().NextInt, events);
        AssertFloat(outside.Ai1).IsEqual(0f);

        // Strike reset: ai0=400, localAI1=localAI0+250, localAI2=10; next tick
        // increments ai0/localAI0 and decays localAI2.
        var hit = State(ai0: 123f);
        hit.LocalAi0 = 5f;
        hit.LocalAi3 = 1f;
        Enemy.ApplyAi008OnHitReset(ref hit, Enemy.CasterAiKind.LibrarianSkeleton,
            new Scripted().NextInt);
        AssertFloat(hit.Ai0).IsEqual(400f);
        AssertFloat(hit.LocalAi1).IsEqual(255f);
        AssertFloat(hit.LocalAi2).IsEqual(10f);
        hit = Enemy.StepAi008State(hit, Enemy.CasterAiKind.LibrarianSkeleton,
            Ctx(px: 800f), new Scripted().NextInt, events);
        AssertFloat(hit.Ai0).IsEqual(401f);
        AssertFloat(hit.LocalAi0).IsEqual(6f);
        AssertFloat(hit.LocalAi1).IsEqual(255f);
        AssertFloat(hit.LocalAi2).IsEqual(9f);
        AssertFloat(hit.LocalAi3).IsEqual(1f);
        for (int i = 0; i < 9; i++)
            hit = Enemy.StepAi008State(hit, Enemy.CasterAiKind.LibrarianSkeleton,
                Ctx(px: 800f), new Scripted().NextInt, events);
        AssertFloat(hit.LocalAi2).IsEqual(0f);

        // ai1==25: Item8 sound and Projectile 1092. With a nearby Books tile the
        // spawn is the book tile center; otherwise center + circular(30,15) fallback.
        var bookCtx = Ctx(px: 800f);
        bookCtx.IsBookTile = (x, y) => x == 35 && y == 25;
        var bookCast = State(cx: 500f, cy: 500f, ai0: 100f, ai1: 26f);
        var bookRng = new Scripted(0);
        bookCast = Enemy.StepAi008State(bookCast, Enemy.CasterAiKind.LibrarianSkeleton,
            bookCtx, bookRng.NextInt, events);
        AssertFloat(bookCast.Ai1).IsEqual(25f);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnProjectile).IsTrue();
        AssertInt(events.SpawnProjectileId).IsEqual(1092);
        AssertFloat(events.SpawnProjectileXPx).IsEqual(35f * 16f + 8f);
        AssertFloat(events.SpawnProjectileYPx).IsEqual(25f * 16f + 8f);
        AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqual(0f);
        AssertInt(events.SpawnProjectileDamage).IsEqual(13);
        AssertInt(events.SpawnProjectileLifeTicks).IsEqual(420);
        AssertInt(bookRng.Log.Count).IsEqual(1);
        AssertString(bookRng.Log[0]).IsEqual("0,1");

        var fallbackCtx = Ctx(px: 800f);
        fallbackCtx.IsBookTile = (x, y) => false;
        var fallbackCast = State(cx: 500f, cy: 500f, ai0: 100f, ai1: 26f);
        var fallbackRng = new Scripted(90, 1000);
        Enemy.StepAi008State(fallbackCast, Enemy.CasterAiKind.LibrarianSkeleton,
            fallbackCtx, fallbackRng.NextInt, events);
        AssertBool(events.SpawnProjectile).IsTrue();
        AssertInt(events.SpawnProjectileId).IsEqual(1092);
        AssertFloat(events.SpawnProjectileXPx).IsEqualApprox(500f, 0.001f);
        AssertFloat(events.SpawnProjectileYPx).IsEqualApprox(515f, 0.001f);
        AssertString(fallbackRng.Log[0]).IsEqual("0,360");
        AssertString(fallbackRng.Log[1]).IsEqual("0,1001");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008LibrarianNearbyBookScanMatchesVanilla()
    {
        var books = new HashSet<(int, int)> { (35, 25), (37, 28) };
        Func<int, int, bool> isBook = (x, y) => books.Contains((x, y));

        // center tile (31,31) -> search (21,11) 20x30 covers x21..40, y11..40.
        // Row-major order: (35,25) then (37,28).
        var rng = new Scripted(1);
        bool found = Enemy.TryFindAi008NearbyBook(21, 11, 20, 30, 8400, 2400,
            isBook, rng.NextInt, out int bx, out int by);
        AssertBool(found).IsTrue();
        AssertInt(bx).IsEqual(37);
        AssertInt(by).IsEqual(28);
        AssertString(rng.Log[0]).IsEqual("0,2");

        rng = new Scripted(0);
        found = Enemy.TryFindAi008NearbyBook(21, 11, 20, 30, 8400, 2400,
            isBook, rng.NextInt, out bx, out by);
        AssertBool(found).IsTrue();
        AssertInt(bx).IsEqual(35);
        AssertInt(by).IsEqual(25);

        // Negative search origin is clamped to zero; books outside bounds ignored.
        var edgeBooks = new HashSet<(int, int)> { (0, 0), (4, 6), (5, 0) };
        Func<int, int, bool> edgeBook = (x, y) => edgeBooks.Contains((x, y));
        rng = new Scripted(1);
        found = Enemy.TryFindAi008NearbyBook(-5, -3, 10, 10, 8400, 2400,
            edgeBook, rng.NextInt, out bx, out by);
        AssertBool(found).IsTrue();
        AssertInt(bx).IsEqual(4);
        AssertInt(by).IsEqual(6);
        AssertString(rng.Log[0]).IsEqual("0,2");

        // No book returns false without consuming RNG.
        rng = new Scripted();
        found = Enemy.TryFindAi008NearbyBook(21, 11, 20, 30, 8400, 2400,
            (x, y) => false, rng.NextInt, out _, out _);
        AssertBool(found).IsFalse();
        AssertInt(rng.Log.Count).IsEqual(0);
    }

    private sealed class Tiles
    {
        public readonly HashSet<(int X, int Y)> Active = [];
        public readonly HashSet<(int X, int Y)> Solid = [];
        public readonly HashSet<(int X, int Y)> Books = [];
        public readonly HashSet<(int X, int Y)> DungeonWalls = [];
        public readonly HashSet<(int X, int Y)> NotInWorld = [];
        public bool IsActive(int x, int y) => Active.Contains((x, y));
        public bool IsSolid(int x, int y) => Solid.Contains((x, y));
        public bool IsBook(int x, int y) => Books.Contains((x, y));
        public bool IsDungeonWall(int x, int y) => DungeonWalls.Contains((x, y));
        public bool InWorld(int x, int y) => !NotInWorld.Contains((x, y));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008LibrarianTeleportNearBooksSearchMatchesVanilla()
    {
        var tiles = new Tiles();
        // target tile (50,10), self tile (10,10), range 30.
        tiles.DungeonWalls.Add((55, 10));
        tiles.Active.Add((58, 10));
        tiles.Solid.Add((58, 10));
        tiles.Active.Add((57, 13));
        tiles.Books.Add((57, 13));
        // First NextInt(2)=0 -> num5=-1, flipped to +1; scan x from 55 to solid
        // 58, back to 57, SearchWall downward hits book (57,13); final teleport
        // tile is (57-stepX=56, 13+1=14).
        var rng = new Scripted(0, 55, 10);
        bool found = Enemy.TryFindAi008TeleportSpotNearBooks(
            168f, 168f, 808f, 168f, 30, 8400, 2400, null,
            tiles.IsActive, tiles.IsSolid, tiles.IsDungeonWall, tiles.IsBook,
            tiles.InWorld, rng.NextInt, out int dx, out int dy);
        AssertBool(found).IsTrue();
        AssertInt(dx).IsEqual(56);
        AssertInt(dy).IsEqual(14);
        AssertInt(rng.Log.Count).IsEqual(3);
        AssertString(rng.Log[0]).IsEqual("0,2");
        AssertString(rng.Log[1]).IsEqual("20,81");
        AssertString(rng.Log[2]).IsEqual("-20,41");

        // Distance between self and target tiles > 125 aborts before any RNG.
        rng = new Scripted();
        found = Enemy.TryFindAi008TeleportSpotNearBooks(
            168f, 168f, 3208f, 168f, 30, 8400, 2400, null,
            tiles.IsActive, tiles.IsSolid, tiles.IsDungeonWall, tiles.IsBook,
            tiles.InWorld, rng.NextInt, out _, out _);
        AssertBool(found).IsFalse();
        AssertInt(rng.Log.Count).IsEqual(0);

        // Out of world tile after the random roll aborts immediately.
        rng = new Scripted(0, 55, 10);
        found = Enemy.TryFindAi008TeleportSpotNearBooks(
            168f, 168f, 808f, 168f, 30, 8400, 2400, null,
            tiles.IsActive, tiles.IsSolid, tiles.IsDungeonWall, tiles.IsBook,
            (x, y) => false, rng.NextInt, out _, out _);
        AssertBool(found).IsFalse();
        AssertInt(rng.Log.Count).IsEqual(3);

        // Player hitbox intersecting the +/-80 px book box rejects the only
        // book; next attempt leaves the world and returns false.
        var players = new[]
        {
            new Enemy.CasterAi008PlayerRect
            {
                Left = 850f,
                Top = 150f,
                Width = 20f,
                Height = 42f,
            },
        };
        var protectedTiles = new Tiles();
        protectedTiles.DungeonWalls.Add((55, 10));
        protectedTiles.Active.Add((58, 10));
        protectedTiles.Solid.Add((58, 10));
        protectedTiles.Active.Add((57, 13));
        protectedTiles.Books.Add((57, 13));
        protectedTiles.NotInWorld.Add((20, -20));
        rng = new Scripted(0, 55, 10);
        found = Enemy.TryFindAi008TeleportSpotNearBooks(
            168f, 168f, 808f, 168f, 30, 8400, 2400, players,
            protectedTiles.IsActive, protectedTiles.IsSolid,
            protectedTiles.IsDungeonWall, protectedTiles.IsBook,
            protectedTiles.InWorld, rng.NextInt, out _, out _);
        AssertBool(found).IsFalse();
        AssertInt(rng.Log.Count).IsEqual(5);

        // Book tile within +/-1 of self is skipped and the search walks further
        // downward to the next book. self tile (10,10), target tile (10,10).
        var nearSelf = new Tiles();
        nearSelf.DungeonWalls.Add((10, 10));
        nearSelf.Active.Add((11, 10));
        nearSelf.Solid.Add((11, 10));
        nearSelf.Active.Add((10, 11));
        nearSelf.Books.Add((10, 11));
        nearSelf.Active.Add((10, 14));
        nearSelf.Books.Add((10, 14));
        rng = new Scripted(0, 10, 10);
        found = Enemy.TryFindAi008TeleportSpotNearBooks(
            168f, 168f, 168f, 168f, 30, 8400, 2400, null,
            nearSelf.IsActive, nearSelf.IsSolid, nearSelf.IsDungeonWall,
            nearSelf.IsBook, nearSelf.InWorld, rng.NextInt,
            out dx, out dy);
        AssertBool(found).IsTrue();
        AssertInt(dx).IsEqual(9);
        AssertInt(dy).IsEqual(15);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008LibrarianTeleportTriggerExecutesBooksAndFallbackToNormalSearch()
    {
        var events = new Enemy.CasterAi008Events();

        // Near-books path: self (40,40), target (50,10) -> destination (49,12).
        var bookCtx = Ctx(px: 808f, py: 168f);
        bookCtx.IsDungeonWallTile = (x, y) => true;
        bookCtx.IsActiveTile = (x, y) =>
            (x == 51 && y == 10) || (x == 50 && y == 11);
        bookCtx.IsSolidTile = (x, y) => x == 51 && y == 10;
        bookCtx.IsBookTile = (x, y) => x == 50 && y == 11;
        bookCtx.InWorldTile = (x, y) => true;
        bookCtx.IsLavaTile = (x, y) => false;
        var state = State(cx: 648f, cy: 648f, ai0: 649f);
        state.LocalAi0 = 5f;
        state.LocalAi3 = 1f;
        var rng = new Scripted(0, 50, 10);
        state = Enemy.StepAi008State(state, Enemy.CasterAiKind.LibrarianSkeleton,
            bookCtx, rng.NextInt, events);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(19f);
        AssertFloat(state.Ai2).IsEqual(49f);
        AssertFloat(state.Ai3).IsEqual(12f);
        AssertBool(events.NetUpdate).IsTrue();
        AssertBool(events.Teleported).IsFalse();
        AssertInt(events.TeleportSoundCount).IsEqual(0);
        AssertFloat(state.LocalAi0).IsEqual(0f);
        AssertFloat(state.LocalAi1).IsEqual(650f);
        AssertFloat(state.LocalAi3).IsEqual(0f);
        AssertInt(rng.Log.Count).IsEqual(3);

        // Next tick executes the pending teleport at tile (49,12).
        state = Enemy.StepAi008State(state, Enemy.CasterAiKind.LibrarianSkeleton,
            Ctx(px: 808f, py: 168f), new Scripted().NextInt, events);
        AssertBool(events.Teleported).IsTrue();
        AssertInt(events.TeleportSoundCount).IsEqual(2);
        AssertInt(events.TeleportDustBursts).IsEqual(2);
        AssertFloat(state.CenterXPx).IsEqual(49f * 16f + 8f);
        AssertFloat(state.CenterYPx).IsEqual(12f * 16f - 20f);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqual(18f);

        // Fallback to AI_AttemptToFindTeleportSpot when near-books search fails.
        // Near-books: stepX roll 0, x=50, y=10, InWorld=false -> returns false.
        // Normal search: x=60, startY=25, floor at (60,28), dungeon wall at
        // (60,27) passes the class's dungeon-wall requirement.
        var fallbackCtx = Ctx(px: 808f, py: 168f);
        fallbackCtx.IsDungeonWallTile = (x, y) => true;
        fallbackCtx.IsActiveTile = (x, y) => x == 60 && y == 28;
        fallbackCtx.IsSolidTile = (x, y) => x == 60 && y == 28;
        fallbackCtx.IsLavaTile = (x, y) => false;
        fallbackCtx.IsBookTile = (x, y) => false;
        fallbackCtx.InWorldTile = (x, y) => false;
        var fallbackState = State(cx: 648f, cy: 648f, ai0: 649f);
        rng = new Scripted(0, 50, 10, 60, 25);
        fallbackState = Enemy.StepAi008State(fallbackState,
            Enemy.CasterAiKind.LibrarianSkeleton, fallbackCtx, rng.NextInt,
            events);
        AssertFloat(fallbackState.Ai0).IsEqual(1f);
        AssertFloat(fallbackState.Ai1).IsEqual(19f);
        AssertFloat(fallbackState.Ai2).IsEqual(60f);
        AssertFloat(fallbackState.Ai3).IsEqual(28f);
        AssertFloat(fallbackState.LocalAi0).IsEqual(0f);
        AssertFloat(fallbackState.LocalAi1).IsEqual(650f);
        AssertInt(rng.Log.Count).IsEqual(5);
        AssertString(rng.Log[3]).IsEqual("30,71");
        AssertString(rng.Log[4]).IsEqual("-10,31");

        // No valid spot: ai0=1, no pending destination, localAI reset still applies.
        var emptyCtx = Ctx(px: 808f, py: 168f);
        emptyCtx.IsDungeonWallTile = (x, y) => false;
        emptyCtx.IsActiveTile = (x, y) => false;
        emptyCtx.IsSolidTile = (x, y) => false;
        emptyCtx.IsLavaTile = (x, y) => false;
        emptyCtx.IsBookTile = (x, y) => false;
        emptyCtx.InWorldTile = (x, y) => false;
        var noSpot = State(cx: 648f, cy: 648f, ai0: 649f);
        rng = new Scripted(0, 50, 10, 60, 25);
        noSpot = Enemy.StepAi008State(noSpot, Enemy.CasterAiKind.LibrarianSkeleton,
            emptyCtx, rng.NextInt, events);
        AssertFloat(noSpot.Ai0).IsEqual(1f);
        AssertFloat(noSpot.Ai1).IsEqual(0f);
        AssertFloat(noSpot.Ai2).IsEqual(0f);
        AssertFloat(noSpot.Ai3).IsEqual(0f);
        AssertFloat(noSpot.LocalAi0).IsEqual(0f);
        AssertFloat(noSpot.LocalAi1).IsEqual(650f);
        AssertBool(events.NetUpdate).IsTrue();
    }
}
