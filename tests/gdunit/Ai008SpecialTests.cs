using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI008-SPECIAL-CASTERS: pure vanilla AI_008 coverage for Goblin Sorcerer
/// 29, Rune Wizard 172, Ragged Caster 281/282, Necromancer 283/284, Diabolist
/// 285/286 and Desert Djinn 533 against NPC.cs 17741-18380.
/// </summary>
[TestSuite]
public partial class Ai008SpecialTests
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
        public void PushPair(int a, int b)
        {
            _ints.Enqueue(a);
            _ints.Enqueue(b);
        }
    }

    private static Enemy.CasterAi008State State(
        float cx = 500f, float cy = 500f, float ai0 = 0f, float ai1 = 0f,
        float alpha = 0f) =>
        new()
        {
            CenterXPx = cx,
            CenterYPx = cy,
            Direction = 1,
            Ai0 = ai0,
            Ai1 = ai1,
            Alpha = alpha,
        };

    private static Enemy.CasterAi008Context Ctx(
        float px = 800f, float py = 500f, float pvx = 0f, float pvy = 0f,
        string difficulty = "Classic", bool host = true, bool justHit = false,
        bool anyNpc35 = false) =>
        new()
        {
            TargetValid = true,
            PlayerCenterXPx = px,
            PlayerCenterYPx = py,
            PlayerVelocityXPx = pvx,
            PlayerVelocityYPx = pvy,
            Difficulty = difficulty,
            JustHitThisTick = justHit,
            AnyNpc35RedHat = anyNpc35,
            RedHatSkeletronAdjustments = anyNpc35,
            HostAiEnabled = host,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008SpecialConstantsHeightsDustDamageAndHitResetMatchVanilla()
    {
        AssertInt(Enemy.GetAi008HeightPx(Enemy.CasterAiKind.GoblinSorcerer)).IsEqual(38);
        AssertInt(Enemy.GetAi008HeightPx(Enemy.CasterAiKind.DesertDjinn)).IsEqual(62);
        AssertInt(Enemy.GetAi008WidthPx(Enemy.CasterAiKind.DesertDjinn)).IsEqual(28);
        AssertInt(Enemy.GetAi008HeightPx(Enemy.CasterAiKind.RuneWizard)).IsEqual(40);

        AssertBool(Enemy.Ai008RequiresDungeonWall(Enemy.CasterAiKind.DarkCaster)).IsTrue();
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.RaggedCaster, Enemy.CasterAiKind.RaggedCasterOpenCoat,
            Enemy.CasterAiKind.Necromancer, Enemy.CasterAiKind.NecromancerArmored,
            Enemy.CasterAiKind.DiabolistRed, Enemy.CasterAiKind.DiabolistWhite,
        })
            AssertBool(Enemy.Ai008RequiresDungeonWall(kind)).IsTrue();
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.FireImp, Enemy.CasterAiKind.Tim,
            Enemy.CasterAiKind.GoblinSorcerer, Enemy.CasterAiKind.RuneWizard,
            Enemy.CasterAiKind.DesertDjinn,
        })
            AssertBool(Enemy.Ai008RequiresDungeonWall(kind)).IsFalse();

        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.GoblinSorcerer)).IsEqual(27);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.RuneWizard)).IsEqual(106);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.RaggedCaster)).IsEqual(175);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.Necromancer)).IsEqual(173);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.DiabolistWhite)).IsEqual(174);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.DesertDjinn)).IsEqual(27);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.DarkCaster)).IsEqual(172);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.Tim)).IsEqual(27);
        AssertInt(Enemy.CasterTeleportDustId(Enemy.CasterAiKind.FireImp)).IsEqual(6);

        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.Necromancer, "Classic")).IsEqual(30);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.Necromancer, "Journey")).IsEqual(30);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.Necromancer, "Expert")).IsEqual(24);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.NecromancerArmored, "Master")).IsEqual(24);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.RaggedCaster, "Classic")).IsEqual(40);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.RaggedCasterOpenCoat, "Expert")).IsEqual(32);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.DiabolistRed, "Master")).IsEqual(32);
        AssertInt(Enemy.ResolveCasterProjectileDamage(Enemy.CasterAiKind.RuneWizard, "Expert")).IsEqual(40);

        // StrikeNPC_Inner resets the AI_008 timer for several caster types.
        var rune = State(ai0: 100f);
        Enemy.ApplyAi008OnHitReset(ref rune, Enemy.CasterAiKind.RuneWizard, new Scripted().NextInt);
        AssertFloat(rune.Ai0).IsEqual(450f);

        var necro = State(ai0: 123f);
        Enemy.ApplyAi008OnHitReset(ref necro, Enemy.CasterAiKind.Necromancer, new Scripted(0).NextInt);
        AssertFloat(necro.Ai0).IsEqual(390f);
        Enemy.ApplyAi008OnHitReset(ref necro, Enemy.CasterAiKind.NecromancerArmored, new Scripted(1).NextInt);
        AssertFloat(necro.Ai0).IsEqual(390f); // no reset when roll != 0

        var djinn = State(ai0: 77f);
        Enemy.ApplyAi008OnHitReset(ref djinn, Enemy.CasterAiKind.DesertDjinn, new Scripted(0).NextInt);
        AssertFloat(djinn.Ai0).IsEqual(77f); // 1/3 keeps timer
        Enemy.ApplyAi008OnHitReset(ref djinn, Enemy.CasterAiKind.DesertDjinn, new Scripted(1).NextInt);
        AssertFloat(djinn.Ai0).IsEqual(181f);

        var diabolist = State(ai0: 321f);
        Enemy.ApplyAi008OnHitReset(ref diabolist, Enemy.CasterAiKind.DiabolistRed, new Scripted().NextInt);
        AssertFloat(diabolist.Ai0).IsEqual(400f);
        var sorcerer = State(ai0: 222f);
        Enemy.ApplyAi008OnHitReset(ref sorcerer, Enemy.CasterAiKind.GoblinSorcerer, new Scripted().NextInt);
        AssertFloat(sorcerer.Ai0).IsEqual(400f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008SpecialCastSchedulesAndProjectileSpawnsMatchVanilla()
    {
        var events = new Enemy.CasterAi008Events();

        // Goblin Sorcerer: flag5 forced true regardless of distance; 100/200/300
        // cast ticks; ai1==25 summons ChaosBall at (CenterX, CenterY-35) from
        // the 38 px tall caster's top-left -8 offset.
        var sorcerer = State(ai0: 99f);
        var sorcererCtx = Ctx(px: 9000f, py: 500f);
        sorcerer = Enemy.StepAi008State(sorcerer, Enemy.CasterAiKind.GoblinSorcerer,
            sorcererCtx, new Scripted().NextInt, events);
        AssertFloat(sorcerer.Ai0).IsEqual(100f);
        AssertFloat(sorcerer.Ai1).IsEqual(29f);
        AssertBool(events.NetUpdate).IsTrue();
        for (int i = 0; i < 4; i++)
            sorcerer = Enemy.StepAi008State(sorcerer, Enemy.CasterAiKind.GoblinSorcerer,
                sorcererCtx, new Scripted().NextInt, events);
        AssertFloat(sorcerer.Ai1).IsEqual(25f);
        AssertBool(events.SpawnSummon).IsTrue();
        AssertString(events.SummonTypeId).IsEqual("ChaosBall");
        AssertFloat(events.SummonCenterXPx).IsEqual(500f);
        AssertFloat(events.SummonCenterYPx).IsEqual(465f);
        AssertInt(events.CastSoundCount).IsEqual(1);

        // Non-host still plays the cast sound but does not spawn the minion.
        var clientSorcerer = State(ai0: 100f, ai1: 26f);
        Enemy.StepAi008State(clientSorcerer, Enemy.CasterAiKind.GoblinSorcerer,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnSummon).IsFalse();

        // Rune Wizard: 75/150/225/300/375/450 casts, no cast sound, ai1==25
        // spawns Projectile 129 at center with +/-10 jitter, speed 10, dmg 40,
        // timeLeft 300; alpha increments and justHit/teleport rules apply.
        var rune = State(ai0: 74f, alpha: 10f);
        var runeCtx = Ctx(px: 800f, py: 500f);
        rune = Enemy.StepAi008State(rune, Enemy.CasterAiKind.RuneWizard,
            runeCtx, new Scripted().NextInt, events);
        AssertFloat(rune.Ai0).IsEqual(75f);
        AssertFloat(rune.Ai1).IsEqual(29f);
        AssertFloat(rune.Alpha).IsEqual(11f);
        AssertBool(events.NetUpdate).IsTrue();
        for (int i = 0; i < 3; i++)
            rune = Enemy.StepAi008State(rune, Enemy.CasterAiKind.RuneWizard,
                runeCtx, new Scripted().NextInt, events);
        AssertBool(events.SpawnProjectile).IsFalse();
        var runeRng = new Scripted(0, 0);
        rune = Enemy.StepAi008State(rune, Enemy.CasterAiKind.RuneWizard,
            runeCtx, runeRng.NextInt, events);
        AssertFloat(rune.Ai1).IsEqual(25f);
        AssertBool(events.SpawnProjectile).IsTrue();
        AssertInt(events.CastSoundCount).IsEqual(0);
        AssertInt(events.SpawnProjectileId).IsEqual(129);
        AssertFloat(events.SpawnProjectileXPx).IsEqual(500f);
        AssertFloat(events.SpawnProjectileYPx).IsEqual(500f);
        AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqualApprox(10f, 0.0001f);
        AssertFloat(events.SpawnProjectileVelocityYPxPerTick).IsEqualApprox(0f, 0.0001f);
        AssertInt(events.SpawnProjectileDamage).IsEqual(40);
        AssertInt(events.SpawnProjectileLifeTicks).IsEqual(300);
        AssertInt(runeRng.Log.Count).IsEqual(2);

        var hitRune = State(ai0: 500f, alpha: 50f);
        var hitRuneCtx = Ctx(justHit: true);
        hitRune = Enemy.StepAi008State(hitRune, Enemy.CasterAiKind.RuneWizard,
            hitRuneCtx, new Scripted().NextInt, events);
        AssertFloat(hitRune.Alpha).IsEqual(0f);
        var maxAlpha = State(alpha: 255f);
        maxAlpha = Enemy.StepAi008State(maxAlpha, Enemy.CasterAiKind.RuneWizard,
            runeCtx, new Scripted().NextInt, events);
        AssertFloat(maxAlpha.Alpha).IsEqual(255f);

        // Necromancer 283/284: 100/150/200/250/300 casts; 283/284 aim at player
        // center with +/-30 jitter and -playerVelocity*10 lead from top-center.
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.Necromancer, Enemy.CasterAiKind.NecromancerArmored,
        })
        {
            var necro = State(ai0: 99f);
            var necroCtx = Ctx(px: 700f, py: 480f, pvx: 10f, pvy: 0f);
            necro = Enemy.StepAi008State(necro, kind, necroCtx,
                new Scripted().NextInt, events);
            AssertFloat(necro.Ai0).IsEqual(100f);
            AssertFloat(necro.Ai1).IsEqual(29f);
            for (int i = 0; i < 3; i++)
                necro = Enemy.StepAi008State(necro, kind, necroCtx,
                    new Scripted().NextInt, events);
            var rng = new Scripted(0, 0);
            necro = Enemy.StepAi008State(necro, kind, necroCtx, rng.NextInt, events);
            AssertFloat(necro.Ai1).IsEqual(25f);
            AssertBool(events.SpawnProjectile).IsTrue();
            AssertInt(events.CastSoundCount).IsEqual(1);
            AssertInt(events.SpawnProjectileId).IsEqual(290);
            AssertFloat(events.SpawnProjectileXPx).IsEqual(500f);
            AssertFloat(events.SpawnProjectileYPx).IsEqual(480f);
            AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqualApprox(6f, 0.0001f);
            AssertFloat(events.SpawnProjectileVelocityYPxPerTick).IsEqualApprox(0f, 0.0001f);
            AssertInt(events.SpawnProjectileDamage).IsEqual(30);
            AssertInt(events.SpawnProjectileLifeTicks).IsEqual(100);
            AssertInt(rng.Log.Count).IsEqual(2);
        }

        // Expert difficulty remaps Necromancer projectile damage 30 -> 24.
        var expertNecro = State(ai0: 150f, ai1: 26f);
        Enemy.StepAi008State(expertNecro, Enemy.CasterAiKind.Necromancer,
            Ctx(px: 700f, py: 480f, difficulty: "Expert"),
            new Scripted(0, 0).NextInt, events);
        AssertInt(events.SpawnProjectileDamage).IsEqual(24);

        // Ragged Caster 281/282: 100/120/140/200/220/240/300/320/340 casts;
        // Projectile 293 (Lost Soul) speed 4, damage 40/32, from top-center.
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.RaggedCaster, Enemy.CasterAiKind.RaggedCasterOpenCoat,
        })
        {
            var ragged = State(ai0: 119f);
            var raggedCtx = Ctx(px: 700f, py: 480f);
            ragged = Enemy.StepAi008State(ragged, kind, raggedCtx,
                new Scripted().NextInt, events);
            AssertFloat(ragged.Ai0).IsEqual(120f);
            AssertFloat(ragged.Ai1).IsEqual(29f);
            for (int i = 0; i < 4; i++)
                ragged = Enemy.StepAi008State(ragged, kind, raggedCtx,
                    new Scripted().NextInt, events);
            AssertFloat(ragged.Ai1).IsEqual(25f);
            AssertBool(events.SpawnProjectile).IsTrue();
            AssertInt(events.CastSoundCount).IsEqual(1);
            AssertInt(events.SpawnProjectileId).IsEqual(293);
            AssertFloat(events.SpawnProjectileXPx).IsEqual(500f);
            AssertFloat(events.SpawnProjectileYPx).IsEqual(480f);
            AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqualApprox(4f, 0.0001f);
            AssertFloat(events.SpawnProjectileVelocityYPxPerTick).IsEqualApprox(0f, 0.0001f);
            AssertInt(events.SpawnProjectileDamage).IsEqual(40);
            AssertInt(events.SpawnProjectileLifeTicks).IsEqual(600);
        }

        // Diabolist 285/286: 100/200/300 casts; Projectile 291 Inferno bolt
        // speed 8, damage 40/32, from top-center.
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.DiabolistRed, Enemy.CasterAiKind.DiabolistWhite,
        })
        {
            var diabolist = State(ai0: 299f);
            var diabolistCtx = Ctx(px: 700f, py: 480f, difficulty: "Expert");
            diabolist = Enemy.StepAi008State(diabolist, kind, diabolistCtx,
                new Scripted().NextInt, events);
            AssertFloat(diabolist.Ai0).IsEqual(300f);
            AssertFloat(diabolist.Ai1).IsEqual(29f);
            for (int i = 0; i < 4; i++)
                diabolist = Enemy.StepAi008State(diabolist, kind, diabolistCtx,
                    new Scripted().NextInt, events);
            AssertFloat(diabolist.Ai1).IsEqual(25f);
            AssertBool(events.SpawnProjectile).IsTrue();
            AssertInt(events.CastSoundCount).IsEqual(1);
            AssertInt(events.SpawnProjectileId).IsEqual(291);
            AssertFloat(events.SpawnProjectileXPx).IsEqual(500f);
            AssertFloat(events.SpawnProjectileYPx).IsEqual(480f);
            AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqualApprox(8f, 0.0001f);
            AssertFloat(events.SpawnProjectileVelocityYPxPerTick).IsEqualApprox(0f, 0.0001f);
            AssertInt(events.SpawnProjectileDamage).IsEqual(32);
            AssertInt(events.SpawnProjectileLifeTicks).IsEqual(600);
        }

        // Teleport thresholds: 283/284 >=450 -> 700, 281/282 >=540 -> 700,
        // 285/286 >400 -> 650, 533 >=360 -> 650 (host off to inspect clamp).
        var necroClamp = State(ai0: 449f);
        necroClamp = Enemy.StepAi008State(necroClamp, Enemy.CasterAiKind.Necromancer,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertFloat(necroClamp.Ai0).IsEqual(700f);
        var raggedClamp = State(ai0: 539f);
        raggedClamp = Enemy.StepAi008State(raggedClamp, Enemy.CasterAiKind.RaggedCaster,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertFloat(raggedClamp.Ai0).IsEqual(700f);
        var diabolistClamp = State(ai0: 400f);
        diabolistClamp = Enemy.StepAi008State(diabolistClamp, Enemy.CasterAiKind.DiabolistRed,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertFloat(diabolistClamp.Ai0).IsEqual(650f);
        var djinnClamp = State(ai0: 359f);
        djinnClamp = Enemy.StepAi008State(djinnClamp, Enemy.CasterAiKind.DesertDjinn,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertFloat(djinnClamp.Ai0).IsEqual(650f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008DesertDjinnWavesTileSelectionAndTeleportHeightMatchVanilla()
    {
        var events = new Enemy.CasterAi008Events();

        // Cast trigger at ai0==180 sets ai1=181, then the same-tick decrement
        // lands ai1 at 180 (6 waves, not <5) without a wave roll.
        var djinn = State(ai0: 179f);
        var ctx = Ctx(px: 500f, py: 500f);
        var rng = new Scripted();
        djinn = Enemy.StepAi008State(djinn, Enemy.CasterAiKind.DesertDjinn,
            ctx, rng.NextInt, events);
        AssertFloat(djinn.Ai0).IsEqual(180f);
        AssertFloat(djinn.Ai1).IsEqual(180f);
        AssertBool(events.NetUpdate).IsTrue();
        AssertInt(events.CastSoundCount).IsEqual(0);
        AssertInt(rng.Log.Count).IsEqual(0);

        // ai1==180 (6*30) decrements to 179.. no wave; starting ai1=181 lands on
        // 180 and stays silent. Starting at 121 lands on 120 (4<5) -> wave.
        var silent = State(ai0: 200f, ai1: 181f);
        silent = Enemy.StepAi008State(silent, Enemy.CasterAiKind.DesertDjinn,
            ctx, rng.NextInt, events);
        AssertFloat(silent.Ai1).IsEqual(180f);
        AssertInt(events.CastSoundCount).IsEqual(0);
        AssertInt(rng.Log.Count).IsEqual(0);

        // Valid tile scan: self tile (6,6), player tile (31,31); candidate
        // (20,20) is outside both, non-active, non-lava, no solid within +/-2.
        var tilesCtx = Ctx(px: 500f, py: 500f);
        tilesCtx.IsActiveTile = (x, y) => false;
        tilesCtx.IsSolidTile = (x, y) => false;
        tilesCtx.IsLavaTile = (x, y) => false;
        tilesCtx.IsDungeonWallTile = (x, y) => false;
        var wave = State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f);
        var tileRng = new Scripted(20, 20);
        wave = Enemy.StepAi008State(wave, Enemy.CasterAiKind.DesertDjinn,
            tilesCtx, tileRng.NextInt, events);
        AssertFloat(wave.Ai1).IsEqual(120f);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnProjectile).IsTrue();
        AssertInt(events.SpawnProjectileId).IsEqual(596);
        AssertFloat(events.SpawnProjectileXPx).IsEqual(20 * 16 + 8);
        AssertFloat(events.SpawnProjectileYPx).IsEqual(20 * 16 + 8);
        AssertFloat(events.SpawnProjectileVelocityXPxPerTick).IsEqual(0f);
        AssertInt(events.SpawnProjectileDamage).IsEqual(0);
        AssertInt(events.SpawnProjectileLifeTicks).IsEqual(180);
        AssertString(tileRng.Log[0]).IsEqual("25,38");   // targetX-6 .. +7
        AssertString(tileRng.Log[1]).IsEqual("25,38");

        // Final wave fires when ai1 decrements to 0 (0 % 30 == 0 and 0/30 < 5).
        var finalWave = State(cx: 100f, cy: 100f, ai0: 200f, ai1: 1f);
        finalWave = Enemy.StepAi008State(finalWave, Enemy.CasterAiKind.DesertDjinn,
            tilesCtx, new Scripted(20, 20).NextInt, events);
        AssertFloat(finalWave.Ai1).IsEqual(0f);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnProjectile).IsTrue();

        // Exact player tile is skipped before tile checks, consuming 2 rolls.
        var skipPlayer = new Scripted(31, 31, 20, 20);
        Enemy.StepAi008State(State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, tilesCtx, skipPlayer.NextInt, events);
        AssertInt(skipPlayer.Log.Count).IsEqual(4);
        AssertFloat(events.SpawnProjectileYPx).IsEqual(328f);

        // Active, lava and solid (within +/-2 of the candidate) reject the tile;
        // 50 failed attempts end silently after 100 RNG calls.
        var activeTiles = Ctx(px: 500f, py: 500f);
        activeTiles.IsActiveTile = (x, y) => x == 20 && y == 20;
        activeTiles.IsSolidTile = (x, y) => false;
        activeTiles.IsLavaTile = (x, y) => false;
        activeTiles.IsDungeonWallTile = (x, y) => false;
        var activeRng = new Scripted();
        for (int i = 0; i < 50; i++) activeRng.PushPair(20, 20);
        Enemy.StepAi008State(State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, activeTiles, activeRng.NextInt, events);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnProjectile).IsFalse();
        AssertInt(activeRng.Log.Count).IsEqual(100);

        var lavaTiles = Ctx(px: 500f, py: 500f);
        lavaTiles.IsActiveTile = (x, y) => false;
        lavaTiles.IsSolidTile = (x, y) => false;
        lavaTiles.IsLavaTile = (x, y) => x == 20 && y == 20;
        lavaTiles.IsDungeonWallTile = (x, y) => false;
        var lavaRng = new Scripted();
        for (int i = 0; i < 50; i++) lavaRng.PushPair(20, 20);
        Enemy.StepAi008State(State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, lavaTiles, lavaRng.NextInt, events);
        AssertBool(events.SpawnProjectile).IsFalse();
        AssertInt(lavaRng.Log.Count).IsEqual(100);

        var solidTiles = Ctx(px: 500f, py: 500f);
        solidTiles.IsActiveTile = (x, y) => false;
        solidTiles.IsSolidTile = (x, y) => x == 20 && y == 20;
        solidTiles.IsLavaTile = (x, y) => false;
        solidTiles.IsDungeonWallTile = (x, y) => false;
        var solidRng = new Scripted();
        for (int i = 0; i < 50; i++) solidRng.PushPair(20, 20);
        Enemy.StepAi008State(State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, solidTiles, solidRng.NextInt, events);
        AssertBool(events.SpawnProjectile).IsFalse();
        AssertInt(solidRng.Log.Count).IsEqual(100);

        // More than 2000 px caster-to-player distance skips the scan entirely
        // (sound still plays).
        var farRng = new Scripted();
        Enemy.StepAi008State(State(cx: 100f, cy: 100f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, Ctx(px: 2300f, py: 100f),
            farRng.NextInt, events);
        AssertInt(events.CastSoundCount).IsEqual(1);
        AssertBool(events.SpawnProjectile).IsFalse();
        AssertInt(farRng.Log.Count).IsEqual(0);

        // Self +/-6 tile box is excluded.
        var selfBox = Ctx(px: 500f, py: 500f);
        selfBox.IsActiveTile = (x, y) => false;
        selfBox.IsSolidTile = (x, y) => false;
        selfBox.IsLavaTile = (x, y) => false;
        selfBox.IsDungeonWallTile = (x, y) => false;
        Enemy.StepAi008State(State(cx: 500f, cy: 500f, ai0: 200f, ai1: 121f),
            Enemy.CasterAiKind.DesertDjinn, selfBox,
            new Scripted(31, 30, 20, 20).NextInt, events);
        // (31,30) is inside the self +/-6 box and is skipped; (20,20) is
        // outside the box and succeeds.
        AssertBool(events.SpawnProjectile).IsTrue();

        // Teleport destination uses the 62 px caster height: center Y = tile*16-31.
        var teleport = State(cx: 100f, cy: 100f, ai0: 500f);
        teleport.Ai2 = 10f;
        teleport.Ai3 = 20f;
        teleport = Enemy.StepAi008State(teleport, Enemy.CasterAiKind.DesertDjinn,
            Ctx(host: false), new Scripted().NextInt, events);
        AssertBool(events.Teleported).IsTrue();
        AssertFloat(teleport.CenterXPx).IsEqual(10f * 16f + 8f);
        AssertFloat(teleport.CenterYPx).IsEqual(20f * 16f - 31f);
        AssertFloat(teleport.VelocityXPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai008SpecialTeleportSearchRequiresDungeonWallForSpecialCasters()
    {
        Func<int, int, bool> active = (x, y) => x == 40 && y == 20;
        Func<int, int, bool> solid = (x, y) => x == 40 && y == 20;
        Func<int, int, bool> lava = (x, y) => false;
        Func<int, int, bool> noWall = (x, y) => false;
        Func<int, int, bool> wall = (x, y) => x == 40 && y == 19;
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.RaggedCaster, Enemy.CasterAiKind.RaggedCasterOpenCoat,
            Enemy.CasterAiKind.Necromancer, Enemy.CasterAiKind.NecromancerArmored,
            Enemy.CasterAiKind.DiabolistRed, Enemy.CasterAiKind.DiabolistWhite,
        })
        {
            var rng = new Scripted(40, 18);
            AssertBool(Enemy.TryFindAi008TeleportSpot(
                100f, 100f, 800f, 160f, kind, false, null,
                active, solid, lava, noWall, rng.NextInt,
                out _, out _)).IsFalse();
            AssertBool(Enemy.TryFindAi008TeleportSpot(
                100f, 100f, 800f, 160f, kind, true, null,
                active, solid, lava, noWall, new Scripted(40, 18).NextInt,
                out int ax, out int ay)).IsTrue();
            AssertInt(ax).IsEqual(40);
            AssertInt(ay).IsEqual(20);
            AssertBool(Enemy.TryFindAi008TeleportSpot(
                100f, 100f, 800f, 160f, kind, false, null,
                active, solid, lava, wall, new Scripted(40, 18).NextInt,
                out _, out _)).IsTrue();
        }
        // Goblin Sorcerer, Rune Wizard and Desert Djinn do not require dungeon walls.
        foreach (var kind in new[]
        {
            Enemy.CasterAiKind.GoblinSorcerer, Enemy.CasterAiKind.RuneWizard,
            Enemy.CasterAiKind.DesertDjinn,
        })
        {
            AssertBool(Enemy.TryFindAi008TeleportSpot(
                100f, 100f, 800f, 160f, kind, false, null,
                active, solid, lava, noWall, new Scripted(40, 18).NextInt,
                out _, out _)).IsTrue();
        }
    }
}
