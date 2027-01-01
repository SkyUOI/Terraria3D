using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI024-BIRDS-OWLS: pure vanilla AI_024 bird/owl rules and
/// Projectile 1080 Bird Droppings AI_200 behavior.
/// </summary>
[TestSuite]
public partial class Ai024CritterTests
{
    private static AmbientCritter.Ai024State State(
        int ai0 = 1, int ai1 = 0, int localAi0 = 1, int localAi3 = 0,
        int direction = 1, float vx = 0f, float vy = 0f,
        float oldVx = 0f, float oldVy = 0f, bool collideX = false,
        bool collideY = false, bool wet = false)
    {
        return new AmbientCritter.Ai024State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi0 = localAi0,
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

    private static AmbientCritter.Ai024Context Ctx(
        bool targetAlive = true, bool inside100 = false, bool lifeBelow = false,
        bool raining = false, bool day = false, bool night = false,
        bool within80 = false, bool los = true, bool townPerch = false,
        bool neighbor = false, bool poopCondition = false, bool poopRoll = false,
        bool columnBlocked = false, bool nearBlocked = false)
    {
        return new AmbientCritter.Ai024Context
        {
            TargetAlive = targetAlive,
            InsidePlayer100Rect = inside100,
            LifeBelowMax = lifeBelow,
            IsRaining = raining,
            IsDay = day,
            IsNight = night,
            PlayerWithin80Px = within80,
            HasLineOfSightToPlayer = los,
            TownNpcPerchCondition = townPerch,
            SameTypeNeighborPerchFlight = neighbor,
            PoopCondition = poopCondition,
            PoopRollSuccess = poopRoll,
            ColumnBlocked = columnBlocked,
            ColumnNearBlocked = nearBlocked,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai024ProfilesAndConstantsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi024Type("GoldBird")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("Owl")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("OwlMimic")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("ScarletMacaw")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("BlueMacaw")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("Toucan")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("YellowCockatiel")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("GrayCockatiel")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("Bird")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("BirdBlue")).IsTrue();
        AssertBool(AmbientCritter.IsAi024Type("BirdRed")).IsTrue();
        AssertInt(AmbientCritter.Ai024NpcId("Bird")).IsEqual(74);
        AssertInt(AmbientCritter.Ai024NpcId("BirdBlue")).IsEqual(297);
        AssertInt(AmbientCritter.Ai024NpcId("BirdRed")).IsEqual(298);
        AssertInt(AmbientCritter.Ai024NpcId("GoldBird")).IsEqual(442);
        AssertInt(AmbientCritter.Ai024NpcId("Owl")).IsEqual(611);
        AssertInt(AmbientCritter.Ai024NpcId("ScarletMacaw")).IsEqual(671);
        AssertInt(AmbientCritter.Ai024NpcId("BlueMacaw")).IsEqual(672);
        AssertInt(AmbientCritter.Ai024NpcId("Toucan")).IsEqual(673);
        AssertInt(AmbientCritter.Ai024NpcId("YellowCockatiel")).IsEqual(674);
        AssertInt(AmbientCritter.Ai024NpcId("GrayCockatiel")).IsEqual(675);
        AssertInt(AmbientCritter.Ai024NpcId("OwlMimic")).IsEqual(689);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(74)).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(297)).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(298)).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(442)).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(611)).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(671)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(672)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(673)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(674)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(675)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai024MaxSpeedPx(689)).IsEqual(3f);
        AssertBool(AmbientCritter.IsOwlOrMimic(611)).IsTrue();
        AssertBool(AmbientCritter.IsOwlOrMimic(689)).IsTrue();
        AssertBool(AmbientCritter.IsOwlOrMimic(442)).IsFalse();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(74)).IsFalse();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(297)).IsFalse();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(298)).IsFalse();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(442)).IsTrue();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(671)).IsTrue();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(675)).IsTrue();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(611)).IsFalse();
        AssertBool(AmbientCritter.IsBirdThatCanPoop(689)).IsFalse();
        AssertFloat(AmbientCritter.Ai024NpcWidthPx(74)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcHeightPx(74)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcWidthPx(297)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcHeightPx(298)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcWidthPx(442)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcHeightPx(442)).IsEqual(14f);
        AssertFloat(AmbientCritter.Ai024NpcWidthPx(611)).IsEqual(18f);
        AssertFloat(AmbientCritter.Ai024NpcHeightPx(611)).IsEqual(34f);
        AssertFloat(AmbientCritter.Ai024NpcWidthPx(689)).IsEqual(18f);
        AssertFloat(AmbientCritter.Ai024Gravity).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai024MaxFallPx).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai024DownScanTiles).IsEqual(15f);
        AssertFloat(AmbientCritter.Ai024NearScanTiles).IsEqual(5f);
        var initial = AmbientCritter.InitialAi024State();
        AssertInt(initial.Ai0).IsEqual(0);
        AssertInt(initial.Direction).IsEqual(1);
        AssertInt(initial.LocalAi0).IsEqual(0);
        AssertInt(initial.LocalAi3).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundPerchTakeoffAndGravityMatchVanilla()
    {
        // Far target on ground: non-owl stays perched and noGravity is false.
        var state = State(ai0: 0, localAi0: 0);
        var far = AmbientCritter.StepAi024State(state, 442, Ctx());
        AssertInt(far.Ai0).IsEqual(0);
        AssertBool(far.NoGravity).IsFalse();
        AssertFloat(AmbientCritter.Ai024ApplyGravity(far.VelocityYPx))
            .IsEqual(0.3f);

        // Inside the 100 px inflated player rect: ai0=1, direction flips,
        // velocity.Y -= 6 (screen up = -6).
        var near = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0,
            direction: 1), 442, Ctx(inside100: true));
        AssertInt(near.Ai0).IsEqual(1);
        AssertInt(near.Direction).IsEqual(-1);
        AssertFloat(near.VelocityYPx).IsEqual(-6f);
        // ai0==0 sets noGravity=false before takeoff; gravity applies this tick.
        AssertBool(near.NoGravity).IsFalse();

        // Life below max also triggers takeoff.
        var hurt = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0),
            671, Ctx(lifeBelow: true));
        AssertInt(hurt.Ai0).IsEqual(1);
        AssertFloat(hurt.VelocityYPx).IsEqual(-6f);

        // Non-zero velocity (>0.3 down) triggers takeoff without the -6 kick.
        var moving = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0,
            direction: 1, vx: 0.1f, vy: 0.4f), 442, Ctx());
        AssertInt(moving.Ai0).IsEqual(1);
        AssertInt(moving.Direction).IsEqual(-1);
        AssertFloat(moving.VelocityYPx).IsEqual(0.4f);

        // Owl/Mimic localAI[0]==0 always latches takeoff on the first tick.
        var owl = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0),
            611, Ctx(day: false));
        AssertInt(owl.Ai0).IsEqual(1);
        AssertInt(owl.LocalAi0).IsEqual(1);
        AssertBool(owl.NoGravity).IsTrue();

        // Daytime or rain forces a perched owl back into flight.
        var dayOwl = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 1),
            611, Ctx(day: true));
        AssertInt(dayOwl.Ai0).IsEqual(1);
        var rainOwl = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 1),
            689, Ctx(raining: true));
        AssertInt(rainOwl.Ai0).IsEqual(1);
        // Clear night keeps perched owl at ai0=0 (no takeoff).
        var nightOwl = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 1),
            611, Ctx(night: true, day: false));
        AssertInt(nightOwl.Ai0).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FlightAccelerationColumnScanBounceAndWetMatchVanilla()
    {
        // 442 speed cap 3: open downward column adds vy +0.05; vx +0.1.
        var open = AmbientCritter.StepAi024State(State(ai0: 1, vx: 0f, vy: 0f),
            442, Ctx());
        AssertFloat(open.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(open.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
        AssertBool(open.NoGravity).IsTrue();

        // Parrot 671 cap 4 from vx 3.95 -> +0.1 then clamp 4.
        var parrot = AmbientCritter.StepAi024State(State(ai0: 1, vx: 3.95f),
            671, Ctx());
        AssertFloat(parrot.VelocityXPx).IsEqual(4f);

        // Blocked column: vy -=0.1; blocked within 5 tiles also -=0.2.
        var blocked = AmbientCritter.StepAi024State(State(ai0: 1), 442,
            Ctx(columnBlocked: true));
        AssertFloat(blocked.VelocityYPx).IsEqualApprox(-0.1f, 0.0001f);
        var nearBlocked = AmbientCritter.StepAi024State(State(ai0: 1), 442,
            Ctx(columnBlocked: true, nearBlocked: true));
        AssertFloat(nearBlocked.VelocityYPx).IsEqualApprox(-0.3f, 0.0001f);

        // Vertical clamps: max descent +2, max ascent -4.
        var maxUp = AmbientCritter.StepAi024State(State(ai0: 1, vy: -3.9f),
            442, Ctx(columnBlocked: true, nearBlocked: true));
        AssertFloat(maxUp.VelocityYPx).IsEqual(-4f);
        var maxDown = AmbientCritter.StepAi024State(State(ai0: 1, vy: 1.98f),
            442, Ctx());
        AssertFloat(maxDown.VelocityYPx).IsEqual(2f);

        // CollideX bounce: oldVelocity.X*-0.5 + direction flip, then normal -0.1
        // acceleration on the same tick.
        var hitX = AmbientCritter.StepAi024State(State(ai0: 1, vx: 2f,
            oldVx: 2f, collideX: true), 442, Ctx());
        AssertInt(hitX.Direction).IsEqual(-1);
        AssertFloat(hitX.VelocityXPx).IsEqualApprox(-1.1f, 0.0001f);
        AssertBool(hitX.CollideX).IsFalse();

        // Small positive oldVelocity: bounce -0.25, direction flips to -1,
        // then acceleration -0.1 -> -0.35.
        var hitSmall = AmbientCritter.StepAi024State(State(ai0: 1,
            vx: 0.5f, oldVx: 0.5f, collideX: true), 442, Ctx());
        AssertInt(hitSmall.Direction).IsEqual(-1);
        AssertFloat(hitSmall.VelocityXPx).IsEqualApprox(-0.35f, 0.0001f);
        // oldVx 2 -> bounce +1.0, direction flips to -1, raised to
        // +(maxSpeed-1)=2, then -0.1 and -0.05 because still positive -> 1.85.
        var hitClampPositive = AmbientCritter.StepAi024State(State(ai0: 1,
            vx: 0.5f, oldVx: -2f, collideX: true), 442, Ctx());
        AssertInt(hitClampPositive.Direction).IsEqual(-1);
        AssertFloat(hitClampPositive.VelocityXPx).IsEqualApprox(1.85f, 0.0001f);
        // oldVx -2 -> bounce -1.0, direction flips to +1, raised to
        // -(maxSpeed-1)=-2, then +0.1 and +0.05 because still negative -> -1.85.
        var hitClampNegative = AmbientCritter.StepAi024State(State(ai0: 1,
            vx: -0.5f, direction: -1, oldVx: 2f, collideX: true), 442, Ctx());
        AssertInt(hitClampNegative.Direction).IsEqual(1);
        AssertFloat(hitClampNegative.VelocityXPx).IsEqualApprox(-1.85f, 0.0001f);

        // CollideY bounce: oldVy 2 -> -1, then open-column +0.05 -> -0.95.
        var hitY = AmbientCritter.StepAi024State(State(ai0: 1, vy: 2f,
            oldVy: 2f, collideY: true), 442, Ctx());
        AssertFloat(hitY.VelocityYPx).IsEqualApprox(-0.95f, 0.0001f);
        // oldVy 0.5 -> -0.25 clamped to -1 -> +0.05 = -0.95.
        var hitYSmall = AmbientCritter.StepAi024State(State(ai0: 1, vy: 0.5f,
            oldVy: 0.5f, collideY: true), 442, Ctx());
        AssertFloat(hitYSmall.VelocityYPx).IsEqualApprox(-0.95f, 0.0001f);

        // Dead target: ai0=1 branch skips flight updates entirely.
        var dead = AmbientCritter.StepAi024State(State(ai0: 1, vx: 1f, vy: 1f),
            442, Ctx(targetAlive: false));
        AssertFloat(dead.VelocityXPx).IsEqual(1f);
        AssertFloat(dead.VelocityYPx).IsEqual(1f);

        // Wet: ai[1]=0, vy>0 *=0.95 then -0.5, clamp min -4.
        var wet = AmbientCritter.StepAi024State(State(ai0: 1, ai1: 7,
            vx: 1f, vy: 2f, wet: true), 442, Ctx());
        AssertInt(wet.Ai1).IsEqual(0);
        AssertFloat(wet.VelocityYPx).IsEqualApprox(1.4f, 0.0001f);
        AssertFloat(wet.VelocityXPx).IsEqualApprox(1.1f, 0.0001f);
        var wetClamp = AmbientCritter.StepAi024State(State(ai0: 1, vy: -4f,
            wet: true), 442, Ctx());
        AssertFloat(wetClamp.VelocityYPx).IsEqual(-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DescentOwlPerchNeighborTransformAndPoopRulesMatchVanilla()
    {
        // ai0=2: vx*.98, vy+=.05 capped 2; vy==0 transitions to ai0=0 and vx=0.
        var descent = AmbientCritter.StepAi024State(State(ai0: 2, vx: 1f, vy: 1f),
            442, Ctx());
        AssertInt(descent.Ai0).IsEqual(2);
        AssertFloat(descent.VelocityXPx).IsEqualApprox(0.98f, 0.0001f);
        AssertFloat(descent.VelocityYPx).IsEqualApprox(1.05f, 0.0001f);
        var land = AmbientCritter.StepAi024State(State(ai0: 2, vx: 1f, vy: 0f),
            442, Ctx());
        AssertInt(land.Ai0).IsEqual(0);
        AssertFloat(land.VelocityXPx).IsEqual(0f);
        AssertFloat(land.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
        var descendCap = AmbientCritter.StepAi024State(State(ai0: 2,
            vx: 1f, vy: 1.99f), 442, Ctx());
        AssertFloat(descendCap.VelocityYPx).IsEqual(2f);

        // Owl town perch sets ai0=2 and falls into descent same tick.
        var perched = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1,
            vx: 1f, vy: 0.5f), 611, Ctx(night: true, townPerch: true));
        AssertInt(perched.Ai0).IsEqual(2);
        AssertFloat(perched.VelocityXPx).IsEqualApprox(0.98f, 0.0001f);
        AssertFloat(perched.VelocityYPx).IsEqualApprox(0.55f, 0.0001f);
        // With vy==0 the descent branch lands immediately to ai0=0 and vx=0.
        var perchedLand = AmbientCritter.StepAi024State(State(ai0: 1,
            localAi0: 1, vx: 1f, vy: 0f), 611,
            Ctx(night: true, townPerch: true));
        AssertInt(perchedLand.Ai0).IsEqual(0);
        AssertFloat(perchedLand.VelocityXPx).IsEqual(0f);

        // Same-type neighbor with ai0!=1 keeps/sets flight ai0=1.
        var neighbor = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1,
            vx: 1f, vy: 0f), 611, Ctx(night: true, neighbor: true));
        AssertInt(neighbor.Ai0).IsEqual(1);
        AssertFloat(neighbor.VelocityXPx).IsEqualApprox(1.1f, 0.0001f);

        // OwlMimic night within 80 px + LOS transforms to 317.
        var mimic = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0),
            689, Ctx(night: true, within80: true, los: true));
        AssertBool(mimic.TransformsToDemonEyeOwl).IsTrue();
        var mimicNoLos = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0),
            689, Ctx(night: true, within80: true, los: false));
        AssertBool(mimicNoLos.TransformsToDemonEyeOwl).IsFalse();
        var mimicDay = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0),
            689, Ctx(night: false, day: true, within80: true, los: true));
        AssertBool(mimicDay.TransformsToDemonEyeOwl).IsFalse();

        // Poop: only BirdThatCanPoop while flying with latch 0 and condition;
        // sets localAI[3]=1 and spawns once.
        var poop = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1),
            442, Ctx(poopCondition: true, poopRoll: true));
        AssertBool(poop.SpawnsDropping).IsTrue();
        AssertInt(poop.LocalAi3).IsEqual(1);
        var poopAgain = AmbientCritter.StepAi024State(poop, 442,
            Ctx(poopCondition: true, poopRoll: true));
        AssertBool(poopAgain.SpawnsDropping).IsFalse();
        var noPoopOwl = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1),
            611, Ctx(poopCondition: true, poopRoll: true));
        AssertBool(noPoopOwl.SpawnsDropping).IsFalse();
        var noRoll = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1),
            442, Ctx(poopCondition: true, poopRoll: false));
        AssertBool(noRoll.SpawnsDropping).IsFalse();
        AssertInt(noRoll.LocalAi3).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BirdFamilyCatalogVariantsAndSpawnRollMatchVanilla()
    {
        // Catch item / sheet metadata for 74 Bird, 297 Blue Jay, 298 Cardinal.
        AssertBool(CritterCatalog.TryGetByType("Bird", out var bird)).IsTrue();
        AssertString(bird.ItemId).IsEqual("Bird");
        AssertInt(bird.Sheet).IsEqual(74);
        AssertInt(bird.Frames).IsEqual(5);
        AssertBool(bird.Flies).IsTrue();
        AssertBool(CritterCatalog.TryGetByType("BirdBlue", out var blueJay)).IsTrue();
        AssertString(blueJay.ItemId).IsEqual("BlueJay");
        AssertInt(blueJay.Sheet).IsEqual(297);
        AssertInt(blueJay.Frames).IsEqual(5);
        AssertBool(CritterCatalog.TryGetByType("BirdRed", out var cardinal)).IsTrue();
        AssertString(cardinal.ItemId).IsEqual("Cardinal");
        AssertInt(cardinal.Sheet).IsEqual(298);
        AssertInt(cardinal.Frames).IsEqual(5);
        AssertBool(CritterCatalog.TryGetByItem("BlueJay", out var byBlueItem) &&
            byBlueItem.TypeId == "BirdBlue").IsTrue();
        AssertBool(CritterCatalog.TryGetByItem("Cardinal", out var byCardinalItem) &&
            byCardinalItem.TypeId == "BirdRed").IsTrue();
        // Catalog count stays unchanged (variants are AlternateForms, not All).
        AssertInt(CritterCatalog.All.Length).IsEqual(42);

        // Vanilla spawn branch Next(4): 0 -> 297, 1 -> 298, 2/3 -> 74.
        AssertString(CritterCatalog.BirdVariantForRoll(0)).IsEqual("BirdBlue");
        AssertString(CritterCatalog.BirdVariantForRoll(1)).IsEqual("BirdRed");
        AssertString(CritterCatalog.BirdVariantForRoll(2)).IsEqual("Bird");
        AssertString(CritterCatalog.BirdVariantForRoll(3)).IsEqual("Bird");

        // Bird family uses AI_024 non-owl rules: 3 px cap, no poop, takeoff on
        // inside-100px rect and flight acceleration; 297/298 share Bird behavior.
        foreach (int npcId in new[] { 74, 297, 298 })
        {
            var takeoff = AmbientCritter.StepAi024State(State(ai0: 0, localAi0: 0,
                direction: 1), npcId, Ctx(inside100: true));
            AssertInt(takeoff.Ai0).IsEqual(1);
            AssertInt(takeoff.Direction).IsEqual(-1);
            AssertFloat(takeoff.VelocityYPx).IsEqual(-6f);
            AssertBool(takeoff.NoGravity).IsFalse();

            var flight = AmbientCritter.StepAi024State(State(ai0: 1, vx: 2.95f,
                vy: 0f), npcId, Ctx());
            AssertFloat(flight.VelocityXPx).IsEqual(3f);
            AssertFloat(flight.VelocityYPx).IsEqualApprox(0.05f, 0.0001f);
            AssertBool(flight.NoGravity).IsTrue();
        }

        // Bird/Blue Jay/Cardinal are not BirdThatCanPoop: no dropping even when
        // the poop condition and roll are forced true.
        foreach (int npcId in new[] { 74, 297, 298 })
        {
            var noPoop = AmbientCritter.StepAi024State(State(ai0: 1, localAi0: 1),
                npcId, Ctx(poopCondition: true, poopRoll: true));
            AssertBool(noPoop.SpawnsDropping).IsFalse();
            AssertInt(noPoop.LocalAi3).IsEqual(0);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile1080DroppingsRulesMatchVanilla()
    {
        var state = BirdDroppingsProjectile.InitialState(100f, 0f);
        AssertInt(state.TimeLeftTicks).IsEqual(3600);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.VelocityYPx).IsEqual(0f);
        AssertBool(state.Finished).IsFalse();

        state = BirdDroppingsProjectile.StepState(state, false, false);
        AssertInt(state.TimeLeftTicks).IsEqual(3599);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(state.CenterXPx).IsEqual(100f);
        state = BirdDroppingsProjectile.StepState(state, false, false);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(0.9f, 0.0001f);

        // Gravity clamp at 16.
        for (int i = 0; i < 70; i++)
            state = BirdDroppingsProjectile.StepState(state, false, false);
        AssertFloat(state.VelocityYPx).IsEqual(16f);
        AssertBool(state.Finished).IsFalse();

        // Terrain kill does not apply Stinky; player overlap kill does.
        var terrain = BirdDroppingsProjectile.StepState(
            BirdDroppingsProjectile.InitialState(0f, 10f), true, false);
        AssertBool(terrain.Finished).IsTrue();
        AssertBool(terrain.StinkyApplied).IsFalse();
        var player = BirdDroppingsProjectile.StepState(
            BirdDroppingsProjectile.InitialState(0f, 10f), false, true);
        AssertBool(player.Finished).IsTrue();
        AssertBool(player.StinkyApplied).IsTrue();

        // Exact 3600-tick lifetime (60 seconds).
        var life = BirdDroppingsProjectile.InitialState(0f, 0f);
        int ticks = 0;
        while (!life.Finished && ticks < 4000)
        {
            life = BirdDroppingsProjectile.StepState(life, false, false);
            ticks++;
        }
        AssertBool(life.Finished).IsTrue();
        AssertInt(ticks).IsEqual(3600);
        AssertInt(life.TimeLeftTicks).IsEqual(0);

        // Hitbox overlap: 10x10 rect vs player 20x42 rect.
        AssertBool(BirdDroppingsProjectile.DroppingOverlapsPlayer(
            0f, 0f, 0f, 20f)).IsTrue();
        AssertBool(BirdDroppingsProjectile.DroppingOverlapsPlayer(
            0f, 0f, 0f, 25.9f)).IsTrue();
        AssertBool(BirdDroppingsProjectile.DroppingOverlapsPlayer(
            0f, 0f, 0f, 26.1f)).IsFalse();
        AssertBool(BirdDroppingsProjectile.DroppingOverlapsPlayer(
            14.9f, 0f, 0f, 0f)).IsTrue();
        AssertBool(BirdDroppingsProjectile.DroppingOverlapsPlayer(
            15.1f, 0f, 0f, 0f)).IsFalse();
        AssertInt(BirdDroppingsProjectile.StinkyBuffDurationTicks).IsEqual(600)
            ;
        AssertInt(BirdDroppingsProjectile.VanillaProjectileId).IsEqual(1080);
        AssertString(BirdDroppingsProjectile.StinkyBuffId).IsEqual("Stinky");
        AssertString(BirdDroppingsProjectile.KillSoundName).IsEqual("Item_177");
        AssertInt(BirdDroppingsProjectile.KillDustId).IsEqual(329);
        AssertInt(BirdDroppingsProjectile.KillDustCount).IsEqual(30);
    }
}
