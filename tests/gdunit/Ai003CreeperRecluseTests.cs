using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-CREEPER-RECLUSE: pure AI_003/AI_040 tests for Black Recluse 163,
/// Wall Creeper 164, Jungle Creeper 236 and Blood Crawler 239 against
/// NPC.cs 48338, 48711/48743, 49637-49682, 50823 and 25150-25194.
/// </summary>
[TestSuite]
public partial class Ai003CreeperRecluseTests
{
    private static Enemy.Ai003FighterState State(Vector3? velocity = null,
        float localAi0 = 0f, float localAi1 = 0f) => new()
        {
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            Heading = Vector3.Right,
            FacingSign = 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };

    private static Enemy.Ai003FighterContext Ctx(float horizDist = 100f,
        float verticalUpPx = 0f, bool wallAvailable = false,
        bool expert = false, bool confused = false, bool canHit = true,
        int attackRoll = 180, int hitRoll = 40, bool onFloor = true,
        Vector3? targetHeading = null) => new()
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = true,
            OnFloor = onFloor,
            MovedHorizontally = true,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = verticalUpPx,
            TargetCenterDistancePx = Mathf.Sqrt(horizDist * horizDist +
                verticalUpPx * verticalUpPx),
            ExpertMode = expert,
            Confused = confused,
            CreeperRecluseCanHit = canHit,
            CreeperRecluseAttackRoll = attackRoll,
            CreeperRecluseHitRoll = hitRoll,
            WallTransformAvailable = wallAvailable,
            LifeFraction = 1f,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void CreeperRecluseProfilesMatchVanilla()
    {
        var recluse = Enemy.ResolveAi003FighterProfile("BlackRecluse");
        AssertBool(recluse.Valid).IsTrue();
        AssertFloat(recluse.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(recluse.AccelPx).IsEqual(0.07f);
        AssertFloat(recluse.Drag).IsEqual(0.8f);
        AssertBool(recluse.DoorPushAllowed).IsFalse();
        AssertBool(recluse.DayDiscouragedImmune).IsFalse();
        AssertBool(recluse.DontStarveDayExempt).IsTrue();
        AssertBool(recluse.HasCreeperRecluseShot).IsTrue();
        AssertBool(recluse.HasWallTransform).IsTrue();
        AssertString(recluse.WallTransformTypeId).IsEqual("BlackRecluseWall");

        var wallCreeper = Enemy.ResolveAi003FighterProfile("WallCreeper");
        AssertBool(wallCreeper.Valid).IsTrue();
        AssertFloat(wallCreeper.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(wallCreeper.AccelPx).IsEqual(0.07f);
        AssertFloat(wallCreeper.Drag).IsEqual(0.8f);
        AssertBool(wallCreeper.DoorPushAllowed).IsFalse();
        AssertBool(wallCreeper.DayDiscouragedImmune).IsFalse();
        AssertBool(wallCreeper.DontStarveDayExempt).IsTrue();
        AssertBool(wallCreeper.HasCreeperRecluseShot).IsFalse();
        AssertString(wallCreeper.WallTransformTypeId).IsEqual("WallCreeperWall");

        var jungle = Enemy.ResolveAi003FighterProfile("JungleCreeper");
        AssertBool(jungle.Valid).IsTrue();
        AssertFloat(jungle.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(jungle.AccelPx).IsEqual(0.07f);
        AssertFloat(jungle.Drag).IsEqual(0.8f);
        AssertBool(jungle.DoorPushAllowed).IsTrue();
        AssertBool(jungle.DayDiscouragedImmune).IsFalse();
        AssertBool(jungle.DontStarveDayExempt).IsFalse();
        AssertBool(jungle.HasCreeperRecluseShot).IsTrue();
        AssertString(jungle.WallTransformTypeId).IsEqual("JungleCreeperWall");

        var crawler = Enemy.ResolveAi003FighterProfile("BloodCrawler");
        AssertBool(crawler.Valid).IsTrue();
        AssertFloat(crawler.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(crawler.AccelPx).IsEqual(0.07f);
        AssertFloat(crawler.Drag).IsEqual(0.8f);
        AssertBool(crawler.DoorPushAllowed).IsFalse();
        AssertBool(crawler.DayDiscouragedImmune).IsTrue();
        AssertBool(crawler.DontStarveDayExempt).IsFalse();
        AssertBool(crawler.HasCreeperRecluseShot).IsFalse();
        AssertString(crawler.WallTransformTypeId).IsEqual("BloodCrawlerWall");

        var scorpion = Enemy.ResolveAi003FighterProfile("DesertScorpionWalk");
        AssertBool(scorpion.HasDesertScorpionWalk).IsTrue();
        AssertBool(scorpion.HasWallTransform).IsTrue();
        AssertString(scorpion.WallTransformTypeId).IsEqual("DesertScorpionWall");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundCreeperSteeringAndWallTransformCooldownMatchVanilla()
    {
        var recluse = Enemy.ResolveAi003FighterProfile("BlackRecluse");
        var wall = Enemy.ResolveAi003FighterProfile("WallCreeper");
        var jungle = Enemy.ResolveAi003FighterProfile("JungleCreeper");
        var crawler = Enemy.ResolveAi003FighterProfile("BloodCrawler");

        // 2/.07/.8 branch: from rest accel +0.07; overspeed 3 on floor *0.8.
        var accel = Enemy.StepAi003FighterState(State(), recluse, Ctx());
        AssertFloat(accel.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var over = Enemy.StepAi003FighterState(
            State(new Vector3(3f, 0f, 0f)), recluse, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);

        // 1.5/.07/.8 branch: speed cap 1.5, overspeed on floor *0.8.
        var slow = Enemy.StepAi003FighterState(
            State(new Vector3(1.5f, 0f, 0f)), wall, Ctx());
        AssertFloat(slow.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);
        var slowOver = Enemy.StepAi003FighterState(
            State(new Vector3(2f, 0f, 0f)), crawler, Ctx());
        AssertFloat(slowOver.VelocityPx.X).IsEqualApprox(1.6f, 0.0001f);
        var jungleOver = Enemy.StepAi003FighterState(
            State(new Vector3(3f, 0f, 0f)), jungle, Ctx());
        AssertFloat(jungleOver.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);

        // Wall transform: grounded + not confused + LocalAi1 0 + walls/space
        // sets LocalAi1=12 and, because Transform changes type, does not
        // decrement on this tick (NPC.cs 49656-49684).
        foreach (var profile in new[] { recluse, wall, jungle, crawler })
        {
            var trigger = Enemy.StepAi003FighterState(State(localAi1: 0f),
                profile, Ctx(wallAvailable: true));
            AssertBool(trigger.WallTransformRequested).IsTrue();
            AssertFloat(trigger.LocalAi1).IsEqual(12f);
        }

        var cooldown = Enemy.StepAi003FighterState(
            State(localAi1: 12f), recluse, Ctx(wallAvailable: true));
        AssertBool(cooldown.WallTransformRequested).IsFalse();
        AssertFloat(cooldown.LocalAi1).IsEqual(11f);

        // Confused, airborne, or no walls/space block the transform.
        var confused = Enemy.StepAi003FighterState(State(localAi1: 0f),
            recluse, Ctx(wallAvailable: true, confused: true));
        AssertBool(confused.WallTransformRequested).IsFalse();
        AssertFloat(confused.LocalAi1).IsEqual(0f);
        var airborne = Enemy.StepAi003FighterState(
            State(new Vector3(0f, 1f, 0f), localAi1: 0f), recluse,
            Ctx(wallAvailable: true, onFloor: false));
        AssertBool(airborne.WallTransformRequested).IsFalse();
        var blocked = Enemy.StepAi003FighterState(State(localAi1: 0f),
            recluse, Ctx(wallAvailable: false));
        AssertBool(blocked.WallTransformRequested).IsFalse();
        AssertFloat(blocked.LocalAi1).IsEqual(0f);

        // Cooldown reaches 0 then retriggers.
        var last = Enemy.StepAi003FighterState(State(localAi1: 1f),
            recluse, Ctx(wallAvailable: true));
        AssertFloat(last.LocalAi1).IsEqual(0f);
        AssertBool(last.WallTransformRequested).IsFalse();
        var again = Enemy.StepAi003FighterState(last, recluse,
            Ctx(wallAvailable: true));
        AssertBool(again.WallTransformRequested).IsTrue();
        AssertFloat(again.LocalAi1).IsEqual(12f);

        // Wall-form ground mappings used by AI_040 reverse transform.
        AssertString(Enemy.GroundTypeIdForWallCreeperKind(
            Enemy.WallCreeperAi040Kind.BlackRecluse)).IsEqual("BlackRecluse");
        AssertString(Enemy.GroundTypeIdForWallCreeperKind(
            Enemy.WallCreeperAi040Kind.WallCreeper)).IsEqual("WallCreeper");
        AssertString(Enemy.GroundTypeIdForWallCreeperKind(
            Enemy.WallCreeperAi040Kind.JungleCreeper)).IsEqual("JungleCreeper");
        AssertString(Enemy.GroundTypeIdForWallCreeperKind(
            Enemy.WallCreeperAi040Kind.BloodCrawler)).IsEqual("BloodCrawler");
        AssertString(Enemy.GroundTypeIdForWallCreeperKind(
            Enemy.WallCreeperAi040Kind.DesertScorpion)).IsEqual("DesertScorpionWalk");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExpertProjectile472ChargeAndDirectionMatchVanilla()
    {
        var recluse = Enemy.ResolveAi003FighterProfile("BlackRecluse");
        var jungle = Enemy.ResolveAi003FighterProfile("JungleCreeper");
        var wall = Enemy.ResolveAi003FighterProfile("WallCreeper");
        var crawler = Enemy.ResolveAi003FighterProfile("BloodCrawler");

        // Charge without crossing roll: localAI0 2 -> 3 <= 5, no shot.
        var charging = Enemy.StepAi003FighterState(State(localAi0: 2f),
            recluse, Ctx(expert: true, attackRoll: 5));
        AssertFloat(charging.LocalAi0).IsEqual(3f);
        AssertBool(charging.CreeperRecluseShotTriggered).IsFalse();

        // Crossing roll resets LocalAi0 and fires 8 px/tick toward player center.
        var fired = Enemy.StepAi003FighterState(State(localAi0: 5f),
            recluse, Ctx(expert: true, attackRoll: 5));
        AssertFloat(fired.LocalAi0).IsEqual(0f);
        AssertBool(fired.CreeperRecluseShotTriggered).IsTrue();
        AssertFloat(fired.CreeperRecluseShotVelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(fired.CreeperRecluseShotVelocityPx.Y).IsEqual(0f);
        AssertFloat(fired.CreeperRecluseShotVelocityPx.Z).IsEqual(0f);

        // Vertical + horizontal target normalized: (100, 100) -> each 8/sqrt2.
        var diagonal = Enemy.StepAi003FighterState(State(localAi0: 5f),
            jungle, Ctx(expert: true, attackRoll: 5, horizDist: 100f,
                verticalUpPx: 100f));
        float expected = 8f / Mathf.Sqrt(2f);
        AssertBool(diagonal.CreeperRecluseShotTriggered).IsTrue();
        AssertFloat(diagonal.CreeperRecluseShotVelocityPx.X)
            .IsEqualApprox(expected, 0.0001f);
        AssertFloat(diagonal.CreeperRecluseShotVelocityPx.Y)
            .IsEqualApprox(expected, 0.0001f);

        // 3D Z axis maps vanilla X: target along Godot -Z fires (0,0,-8).
        var zShot = Enemy.StepAi003FighterState(State(localAi0: 5f),
            recluse, new Enemy.Ai003FighterContext
            {
                TargetHeading = Vector3.Forward,
                TargetValid = true,
                OnFloor = true,
                MovedHorizontally = true,
                HorizontalDistanceToTargetPx = 100f,
                TargetCenterDistancePx = 100f,
                ExpertMode = true,
                CreeperRecluseCanHit = true,
                CreeperRecluseAttackRoll = 5,
                CreeperRecluseHitRoll = 20,
                LifeFraction = 1f,
            });
        AssertBool(zShot.CreeperRecluseShotTriggered).IsTrue();
        AssertFloat(zShot.CreeperRecluseShotVelocityPx.Z)
            .IsEqualApprox(-8f, 0.0001f);
        AssertFloat(zShot.CreeperRecluseShotVelocityPx.X).IsEqual(0f);

        // justHit subtracts rand(20..59) after +1, clamped at 0, no fire.
        var hit = Enemy.StepAi003FighterState(State(localAi0: 50f),
            recluse, new Enemy.Ai003FighterContext
            {
                TargetHeading = Vector3.Right,
                TargetValid = true,
                OnFloor = true,
                MovedHorizontally = true,
                JustHit = true,
                HorizontalDistanceToTargetPx = 100f,
                TargetCenterDistancePx = 100f,
                ExpertMode = true,
                CreeperRecluseCanHit = true,
                CreeperRecluseAttackRoll = 100,
                CreeperRecluseHitRoll = 59,
                LifeFraction = 1f,
            });
        AssertFloat(hit.LocalAi0).IsEqual(0f);
        AssertBool(hit.CreeperRecluseShotTriggered).IsFalse();

        // Gate failures: non-expert, confused, no LOS, non-shot profiles.
        AssertBool(Enemy.StepAi003FighterState(State(localAi0: 500f),
            recluse, Ctx(expert: false, attackRoll: 0)).CreeperRecluseShotTriggered)
            .IsFalse();
        var confused = Enemy.StepAi003FighterState(State(localAi0: 500f),
            recluse, Ctx(expert: true, attackRoll: 0, confused: true));
        AssertBool(confused.CreeperRecluseShotTriggered).IsFalse();
        AssertFloat(confused.LocalAi0).IsEqual(500f);
        AssertBool(Enemy.StepAi003FighterState(State(localAi0: 500f),
            recluse, Ctx(expert: true, attackRoll: 0, canHit: false))
            .CreeperRecluseShotTriggered).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(State(localAi0: 500f),
            wall, Ctx(expert: true, attackRoll: 0))
            .CreeperRecluseShotTriggered).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(State(localAi0: 500f),
            crawler, Ctx(expert: true, attackRoll: 0))
            .CreeperRecluseShotTriggered).IsFalse();

        // GetAttackDamage_ForProjectiles(18,18) * HostileProjectileDamageMultiplier.
        AssertInt(Enemy.ResolveAi003CreeperRecluseShotDamage("Journey")).IsEqual(9);
        AssertInt(Enemy.ResolveAi003CreeperRecluseShotDamage("Classic")).IsEqual(18);
        AssertInt(Enemy.ResolveAi003CreeperRecluseShotDamage("Expert")).IsEqual(36);
        AssertInt(Enemy.ResolveAi003CreeperRecluseShotDamage("Master")).IsEqual(54);
        AssertInt(Enemy.ResolveAi003CreeperRecluseShotDamage("Legendary")).IsEqual(54);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WallFormReverseTransformMatchesVanilla()
    {
        static Enemy.WallCreeperAi040Context ReverseCtx(
            bool groundAvailable) => new()
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(100f, 0f, 0f),
                CanHitPlayer = true,
                GroundTransformAvailable = groundAvailable,
            };

        // AI_040: localAI1==0 and ground space available (no wall stick) ->
        // Transform(ground), set LocalAi1=12, do not decrement same tick.
        foreach (var kind in new[]
                 {
                     Enemy.WallCreeperAi040Kind.WallCreeper,
                     Enemy.WallCreeperAi040Kind.JungleCreeper,
                     Enemy.WallCreeperAi040Kind.BlackRecluse,
                     Enemy.WallCreeperAi040Kind.BloodCrawler,
                     Enemy.WallCreeperAi040Kind.DesertScorpion,
                 })
        {
            var state = new Enemy.WallCreeperAi040State
            {
                Direction = 1f,
                DirectionZ = 1f,
            };
            var trigger = Enemy.StepWallCreeperAi040State(state, kind,
                ReverseCtx(true));
            AssertBool(trigger.ReverseTransformRequested).IsTrue();
            AssertFloat(trigger.LocalAi1).IsEqual(12f);

            var cooldown = Enemy.StepWallCreeperAi040State(trigger, kind,
                ReverseCtx(true));
            AssertBool(cooldown.ReverseTransformRequested).IsFalse();
            AssertFloat(cooldown.LocalAi1).IsEqual(11f);
        }

        // Still stuck to walls or no ground space blocks reverse transform.
        var blocked = Enemy.StepWallCreeperAi040State(
            new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.BlackRecluse, ReverseCtx(false));
        AssertBool(blocked.ReverseTransformRequested).IsFalse();
        AssertFloat(blocked.LocalAi1).IsEqual(0f);

        // Existing projectile charge still works independently.
        var expert = ReverseCtx(false);
        expert.ExpertMode = true;
        expert.AttackThresholdRoll = 0;
        expert.HitCooldownRoll = 20;
        var shot = Enemy.StepWallCreeperAi040State(
            new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.BlackRecluse, expert);
        AssertBool(shot.SpawnProjectile).IsTrue();
        AssertBool(shot.ReverseTransformRequested).IsFalse();
    }
}
