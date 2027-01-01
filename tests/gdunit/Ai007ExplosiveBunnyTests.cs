using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-EXPLOSIVE-BUNNY: pure AI_007 tests for Explosive Bunny 614 and
/// Projectile 281 death explosion against NPC.cs 14369-14379, 45242-45254,
/// 45541-45546 and Projectile.cs 24142-24220, 3216-3226, 65253-65311.
/// </summary>
[TestSuite]
public partial class Ai007ExplosiveBunnyTests
{
    private sealed class Rng
    {
        private readonly Queue<int> _ints;
        private readonly int _fallback;
        public Rng(int[]? ints = null, int fallback = 1)
        {
            _ints = new Queue<int>(ints ?? []);
            _fallback = fallback;
        }
        public int NextInt(int min, int maxExclusive)
        {
            int value = _ints.Count > 0 ? _ints.Dequeue() : _fallback;
            return Math.Clamp(value, min, maxExclusive - 1);
        }
    }

    private static Ai007Town.State State(float ai0 = 1f, float ai1 = 500f,
        int direction = 1, float vx = 0f, float vy = 0f,
        bool onFloor = true) => new()
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Direction = direction,
            SpriteDirection = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            PositionXPx = 100f,
            PositionYPx = 100f,
            OnFloor = onFloor,
        };

    private static Ai007Town.Context Ctx(bool threatNearby = false,
        int threatDirection = -1) => new()
        {
            ThreatNearby = threatNearby,
            ThreatDirection = threatDirection,
            HasHome = true,
            HomeFloorX = 10,
            HomeFloorY = 10,
            MyTileX = 10,
            MyTileY = 10,
            FloorSupportCount = 3,
            CanHomeLeash = false,
            LifeFraction = 1f,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ExplosiveBunnyProfileMatchesVanilla614()
    {
        var p = Ai007Town.ResolveCritterProfile("ExplosiveBunny");
        AssertBool(p.Valid).IsTrue();
        AssertInt(p.NpcId).IsEqual(614);
        AssertBool(p.IsCritter614).IsTrue();
        AssertBool(p.IsTownCritter).IsTrue();
        AssertBool(p.IsTownNpc).IsFalse();
        AssertBool(p.IsTownPet).IsFalse();
        AssertFloat(p.WidthPx).IsEqual(18f);
        AssertFloat(p.HeightPx).IsEqual(20f);
        AssertBool(p.ShortNpc).IsTrue();
        AssertInt(p.AttackType).IsEqual(-1);
        AssertFloat(p.DangerDetectRange).IsEqual(200f);
        AssertBool(p.CanTurnOnPlayer).IsFalse();
        AssertBool(p.CanBreathUnderWater).IsFalse();
        // Existing critter profiles remain intact.
        AssertInt(Ai007Town.ResolveCritterProfile("Bunny").NpcId).IsEqual(46);
        AssertBool(Ai007Town.ResolveCritterProfile("Bunny").IsCritter614).IsFalse();
        AssertBool(Ai007Town.ResolveCritterProfile("GoldGrasshopper").Valid).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExplosiveBunnyThreatSpeedBoostMatchesVanilla()
    {
        var bunny = Ai007Town.ResolveCritterProfile("ExplosiveBunny");
        // No threat: default max 1, accel .07 -> vx += .07.
        var normal = Ai007Town.Step(State(), bunny, Ctx(threatNearby: false),
            new Rng(fallback: 1).NextInt);
        AssertFloat(normal.VelocityXPx).IsEqualApprox(0.07f, 0.0001f);

        // Threat nearby (flag16): type 614 max 1.5, accel .1 -> vx += .1,
        // capped at 1.5.
        var threat = Ai007Town.Step(State(), bunny, Ctx(threatNearby: true),
            new Rng(fallback: 1).NextInt);
        AssertFloat(threat.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);
        var cap = Ai007Town.Step(State(vx: 1.45f), bunny,
            Ctx(threatNearby: true), new Rng(fallback: 1).NextInt);
        AssertFloat(cap.VelocityXPx).IsEqualApprox(1.5f, 0.0001f);
        // Overspeed on floor: 2 * 0.8 = 1.6 (vanilla drag 0.8).
        var over = Ai007Town.Step(State(vx: 2f), bunny,
            Ctx(threatNearby: true), new Rng(fallback: 1).NextInt);
        AssertFloat(over.VelocityXPx).IsEqualApprox(1.6f, 0.0001f);
        // Threat on the right (threatDirection=1) forces direction -1 and
        // mirrors acceleration -0.1.
        var left = Ai007Town.Step(State(direction: 1), bunny,
            Ctx(threatNearby: true, threatDirection: 1),
            new Rng(fallback: 1).NextInt);
        AssertInt(left.Direction).IsEqual(-1);
        AssertFloat(left.VelocityXPx).IsEqualApprox(-0.1f, 0.0001f);

        // Still uses shared critter idle/walk timers.
        var started = Ai007Town.Step(State(ai0: 0f, ai1: 0f), bunny,
            Ctx(), new Rng([50, 300], fallback: 1).NextInt);
        AssertFloat(started.Ai0).IsEqual(1f);
        AssertFloat(started.Ai1).IsEqual(550f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExplosiveBunnyDangerScan614BranchMatchesVanilla()
    {
        var bunny = Ai007Town.ResolveCritterProfile("ExplosiveBunny");
        var left = new[]
        {
            new Ai007Town.ThreatCandidate
            {
                Slot = 3, CenterXPx = -100f, CenterYPx = 0f,
                DistancePx = 100f, Active = true, Chaseable = false,
                CanHitLine = true,
            },
        };
        var scanLeft = Ai007Town.ScanDanger(bunny, 0f, 0f, false, left,
            ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        AssertBool(scanLeft.SeenThreat).IsTrue();
        AssertBool(scanLeft.ThreatNearby).IsTrue();
        // Vanilla 614 swapped slot storage: left dx stores RightSlot (num17).
        AssertInt(scanLeft.RightSlot).IsEqual(3);
        AssertInt(scanLeft.LeftSlot).IsEqual(-1);

        var tooFar = new[]
        {
            new Ai007Town.ThreatCandidate
            {
                Slot = 4, CenterXPx = -300f, CenterYPx = 0f,
                DistancePx = 300f, Active = true, Chaseable = false,
                CanHitLine = true,
            },
        };
        var scanFar = Ai007Town.ScanDanger(bunny, 0f, 0f, false, tooFar,
            ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        // Candidates beyond DangerDetectRange are skipped before flag15/16.
        AssertBool(scanFar.SeenThreat).IsFalse();
        AssertBool(scanFar.ThreatNearby).IsFalse();

        // Friendly/damage<=0 enemy is not a threat.
        var friendly = new[]
        {
            new Ai007Town.ThreatCandidate
            {
                Slot = 5, CenterXPx = 50f, CenterYPx = 0f,
                DistancePx = 50f, Active = true, Chaseable = false,
                Friendly = true, CanHitLine = true,
            },
        };
        var scanFriendly = Ai007Town.ScanDanger(bunny, 0f, 0f, false, friendly,
            ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        AssertBool(scanFriendly.ThreatNearby).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExplosiveBunnyExplosionDamageScalingMatchesProjectile281()
    {
        AssertFloat(Enemy.ExplosiveBunnyExplosionRadiusPx).IsEqual(64f);
        AssertFloat(Enemy.ExplosiveBunnyExplosionRadiusPx * Ai007Town.Pixel)
            .IsEqualApprox(2f, 0.0001f);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Journey", false))
            .IsEqual(87);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Classic", false))
            .IsEqual(175);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Expert", false))
            .IsEqual(350);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Master", false))
            .IsEqual(525);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Legendary", false))
            .IsEqual(525);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Classic", true))
            .IsEqual(0);
        AssertInt(Enemy.ResolveExplosiveBunnyExplosionDamage("Master", true))
            .IsEqual(0);
    }
}
