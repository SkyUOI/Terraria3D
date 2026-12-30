using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI087-BIOME-MIMICS: pure tests for vanilla AI_087 on NPC 473-476
/// (Corrupt/Crimson/Hallowed/Jungle Mimic) in Terraria 1.4.6.2.
/// </summary>
[TestSuite]
public partial class Ai087BigMimicTests
{
    private static Enemy.Ai087BigMimicContext Ctx() => new()
    {
        TargetValid = true,
        OnFloor = true,
        CanHit = true,
        HealthRatio = 1f,
        SelfCenterPx = Vector3.Zero,
        PlayerCenterPx = new Vector3(200f, 0f, 0f),
        PlayerTopPx = new Vector3(200f, 0f, 0f),
        PlayerBottomPx = new Vector3(200f, 0f, 0f),
        Random3 = 0,
        TenthAnniversaryRoll = 1,
    };

    private static Enemy.Ai087BigMimicState Base(float mode = 0f) => new()
    {
        Ai0 = mode,
        Heading = Vector3.Right,
        Direction = 1,
        KnockbackResist = Enemy.Ai087DefaultKnockbackResist,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void DormantWakeAnimationAndDeadTargetFade()
    {
        var ctx = Ctx();
        var state = Base();
        state = Enemy.StepAi087BigMimicState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(1);

        var moving = Base();
        moving.VelocityPx = new Vector3(0.5f, 0f, 0f);
        moving = Enemy.StepAi087BigMimicState(moving, ctx);
        AssertFloat(moving.Ai0).IsEqual(1f);

        var hit = Base();
        hit = Enemy.StepAi087BigMimicState(hit, ctx with { JustHit = true });
        AssertFloat(hit.Ai0).IsEqual(1f);

        var nearCtx = Ctx();
        nearCtx.PlayerCenterPx = new Vector3(50f, 0f, 0f);
        var near = Base();
        near = Enemy.StepAi087BigMimicState(near, nearCtx);
        AssertFloat(near.Ai0).IsEqual(1f);

        var waking = Base(1f);
        waking.Ai1 = 36f;
        waking = Enemy.StepAi087BigMimicState(waking, ctx);
        AssertFloat(waking.Ai0).IsEqual(2f);
        AssertFloat(waking.Ai1).IsEqual(0f);

        var deadCtx = Ctx();
        deadCtx.TargetValid = false;
        var dead = Base(2f);
        dead.Ai1 = 5f;
        dead.VelocityPx = new Vector3(2f, 0f, 0f);
        dead = Enemy.StepAi087BigMimicState(dead, deadCtx);
        AssertFloat(dead.Ai0).IsEqual(7f);
        AssertFloat(dead.Ai1).IsEqual(0f);
        AssertBool(dead.NoTileCollide).IsTrue();
        AssertFloat(dead.Alpha).IsEqual(7f);
        AssertFloat(dead.VelocityPx.X).IsEqualApprox(1.96f, 0.0001f);
        AssertFloat(dead.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundedJumpCycleHealthScalingAndThirdJump()
    {
        var ctx = Ctx();
        var full = Base(2f);
        full.Ai1 = 45f;
        full = Enemy.StepAi087BigMimicState(full, ctx);
        AssertFloat(full.Ai3).IsEqual(1f);
        AssertFloat(full.Ai1).IsEqual(0f);
        AssertFloat(full.Ai2).IsEqual(1f);
        AssertFloat(full.VelocityPx.X).IsEqualApprox(3f, 0.0001f);
        AssertFloat(full.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);
        AssertFloat(full.KnockbackResist).IsEqual(0.2f);

        var lowCtx = Ctx();
        lowCtx.HealthRatio = 0.5f;
        lowCtx.CanHit = false;
        var low = Base(2f);
        low.Ai1 = 30f;
        low = Enemy.StepAi087BigMimicState(low, lowCtx);
        AssertFloat(low.VelocityPx.X).IsEqualApprox(5f, 0.0001f);
        AssertFloat(low.VelocityPx.Y).IsEqualApprox(5.7f, 0.0001f);

        var third = Base(2f);
        third.Ai3 = 2f;
        third.Ai1 = 100f;
        third = Enemy.StepAi087BigMimicState(third, ctx);
        AssertFloat(third.Ai3).IsEqual(0f);
        AssertFloat(third.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);
        AssertFloat(third.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AirborneFacingAndActionTimerTransitions()
    {
        var airCtx = Ctx();
        airCtx.OnFloor = false;
        var air = Base(2f);
        air.VelocityPx = new Vector3(0.2f, 1f, 0f);
        air = Enemy.StepAi087BigMimicState(air, airCtx);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(air.KnockbackResist).IsEqual(0f);
        AssertFloat(air.Ai2).IsEqual(1f);

        var farCtx = Ctx();
        farCtx.PlayerCenterPx = new Vector3(700f, 0f, 0f);
        var far = Base(2f);
        far = Enemy.StepAi087BigMimicState(far, farCtx);
        AssertFloat(far.Ai0).IsEqual(5f);
        AssertFloat(far.Ai1).IsEqual(1f);
        AssertFloat(far.Ai2).IsEqual(1f);

        var blockCtx = Ctx();
        blockCtx.Random3 = 0;
        var block = Base(2f);
        block.Ai2 = 210f;
        block = Enemy.StepAi087BigMimicState(block, blockCtx);
        AssertFloat(block.Ai0).IsEqual(3f);
        AssertFloat(block.Ai1).IsEqual(0f);
        AssertFloat(block.Ai2).IsEqual(0f);
        AssertFloat(block.Ai3).IsEqual(0f);

        var diveCtx = Ctx();
        diveCtx.Random3 = 1;
        var dive = Base(2f);
        dive.Ai2 = 210f;
        dive = Enemy.StepAi087BigMimicState(dive, diveCtx);
        AssertFloat(dive.Ai0).IsEqual(4f);
        AssertBool(dive.NoTileCollide).IsTrue();
        AssertFloat(dive.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);

        var tripleCtx = Ctx();
        tripleCtx.Random3 = 2;
        var triple = Base(2f);
        triple.Ai2 = 210f;
        triple = Enemy.StepAi087BigMimicState(triple, tripleCtx);
        AssertFloat(triple.Ai0).IsEqual(6f);

        var tenthCtx = Ctx();
        tenthCtx.Random3 = 0;
        tenthCtx.TenthAnniversary = true;
        tenthCtx.IsJungleMimic = true;
        tenthCtx.TenthAnniversaryRoll = 0;
        var tenth = Base(2f);
        tenth.Ai2 = 210f;
        tenth = Enemy.StepAi087BigMimicState(tenth, tenthCtx);
        AssertFloat(tenth.Ai0).IsEqual(8f);

        tenthCtx.TenthAnniversaryRoll = 1;
        var notUpgraded = Base(2f);
        notUpgraded.Ai2 = 210f;
        notUpgraded = Enemy.StepAi087BigMimicState(notUpgraded, tenthCtx);
        AssertFloat(notUpgraded.Ai0).IsEqual(3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BlockStateAndHoverDiveState()
    {
        var expertCtx = Ctx();
        expertCtx.ExpertMode = true;
        var block = Base(3f);
        block.Ai1 = 1f;
        block.VelocityPx = new Vector3(2f, 0f, 0f);
        block = Enemy.StepAi087BigMimicState(block, expertCtx);
        AssertBool(block.Invulnerable).IsTrue();
        AssertBool(block.ReflectsProjectiles).IsTrue();
        AssertFloat(block.Ai1).IsEqual(2f);
        AssertFloat(block.VelocityPx.X).IsEqualApprox(1.7f, 0.0001f);

        var blockEnd = Base(3f);
        blockEnd.Ai1 = 179f;
        blockEnd = Enemy.StepAi087BigMimicState(blockEnd, expertCtx);
        AssertFloat(blockEnd.Ai0).IsEqual(2f);
        AssertFloat(blockEnd.Ai1).IsEqual(0f);

        var hoverCtx = Ctx();
        hoverCtx.PlayerCenterPx = new Vector3(200f, -500f, 0f);
        var hover = Base(4f);
        hover = Enemy.StepAi087BigMimicState(hover, hoverCtx);
        AssertBool(hover.NoTileCollide).IsTrue();
        AssertBool(hover.NoGravity).IsTrue();
        AssertFloat(hover.KnockbackResist).IsEqual(0f);
        AssertFloat(hover.VelocityPx.X).IsEqualApprox(1.6f, 0.0001f);
        AssertFloat(hover.VelocityPx.Y).IsEqualApprox(-1.2f, 0.0001f);

        var alignCtx = Ctx();
        alignCtx.SelfCenterPx = new Vector3(0f, 400f, 0f);
        alignCtx.PlayerCenterPx = Vector3.Zero;
        var align = Base(4f);
        align = Enemy.StepAi087BigMimicState(align, alignCtx);
        AssertFloat(align.Ai2).IsEqual(1f);
        AssertFloat(align.Ai1).IsEqual(0f);
        AssertFloat(align.VelocityPx.Length()).IsEqual(0f);

        var diveCtx = Ctx();
        diveCtx.PlayerCenterPx = new Vector3(0f, -100f, 0f);
        var dive = Base(4f);
        dive.Ai2 = 1f;
        dive = Enemy.StepAi087BigMimicState(dive, diveCtx);
        AssertFloat(dive.Ai1).IsEqual(1f);
        AssertFloat(dive.VelocityPx.Y).IsEqualApprox(-1.6f, 0.0001f);

        var launch = Base(4f);
        launch.Ai2 = 1f;
        launch.Ai1 = 6f;
        launch = Enemy.StepAi087BigMimicState(launch, diveCtx);
        AssertFloat(launch.Ai0).IsEqual(4.1f);
        AssertFloat(launch.Ai1).IsEqual(0f);
        AssertFloat(launch.Ai2).IsEqual(0f);
        AssertFloat(launch.VelocityPx.Y).IsEqualApprox(-8f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DiveFallAndLandingExitRules()
    {
        var fallCtx = Ctx();
        fallCtx.CanHit = false;
        fallCtx.PlayerTopPx = new Vector3(0f, -500f, 0f);
        var fall = Base(4.1f);
        fall.VelocityPx = new Vector3(0f, -5f, 0f);
        fall = Enemy.StepAi087BigMimicState(fall, fallCtx);
        AssertBool(fall.NoTileCollide).IsTrue();
        AssertBool(fall.NoGravity).IsTrue();
        AssertFloat(fall.KnockbackResist).IsEqual(0f);
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-5.2f, 0.0001f);

        var landCtx = Ctx();
        landCtx.CanHit = true;
        landCtx.SolidOverlap = true;
        landCtx.PlayerTopPx = Vector3.Zero;
        var land = Base(4.1f);
        land.Ai1 = 10f;
        land.Ai2 = 1f;
        land.VelocityPx = new Vector3(0f, -5f, 0f);
        land = Enemy.StepAi087BigMimicState(land, landCtx);
        AssertFloat(land.Ai0).IsEqual(5f);
        AssertBool(land.NoGravity).IsFalse();
        AssertFloat(land.VelocityPx.Y).IsEqualApprox(-5.5f, 0.0001f);

        landCtx.SolidOverlap = false;
        var landOpen = Base(4.1f);
        landOpen.Ai1 = 10f;
        landOpen.Ai2 = 1f;
        landOpen.VelocityPx = new Vector3(0f, -5f, 0f);
        landOpen = Enemy.StepAi087BigMimicState(landOpen, landCtx);
        AssertFloat(landOpen.Ai0).IsEqual(2f);

        var risingCtx = Ctx();
        risingCtx.CanHit = true;
        risingCtx.PlayerTopPx = new Vector3(0f, -500f, 0f);
        var rising = Base(4.1f);
        rising.Ai2 = 1f;
        rising = Enemy.StepAi087BigMimicState(rising, risingCtx);
        AssertFloat(rising.Ai1).IsEqual(1f);
        AssertBool(rising.NoGravity).IsFalse();
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(-0.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ApproachStateAndTripleJumpState()
    {
        var nearCtx = Ctx();
        nearCtx.PlayerCenterPx = new Vector3(0f, 100f, 0f);
        var near = Base(5f);
        near = Enemy.StepAi087BigMimicState(near, nearCtx);
        AssertFloat(near.Ai0).IsEqual(2f);
        AssertFloat(near.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);
        AssertBool(near.NoTileCollide).IsTrue();

        var farCtx = Ctx();
        farCtx.PlayerCenterPx = new Vector3(0f, 500f, 0f);
        var far = Base(5f);
        far = Enemy.StepAi087BigMimicState(far, farCtx);
        AssertFloat(far.Ai0).IsEqual(5f);
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);

        var jumpCtx = Ctx();
        jumpCtx.PlayerCenterPx = new Vector3(100f, 250f, 0f);
        jumpCtx.PlayerBottomPx = new Vector3(0f, 250f, 0f);
        var jump = Base(6f);
        jump.Ai1 = 5f;
        jump = Enemy.StepAi087BigMimicState(jump, jumpCtx);
        AssertFloat(jump.Ai1).IsEqual(0f);
        AssertFloat(jump.Ai2).IsEqual(1f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(12f, 0.0001f);
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(14.95f, 0.0001f);

        var noLosCtx = Ctx();
        noLosCtx.PlayerBottomPx = new Vector3(0f, -100f, 0f);
        noLosCtx.CanHit = false;
        var noLos = Base(6f);
        noLos.Ai1 = 5f;
        noLos = Enemy.StepAi087BigMimicState(noLos, noLosCtx);
        AssertFloat(noLos.VelocityPx.X).IsEqualApprox(12f, 0.0001f);
        AssertFloat(noLos.VelocityPx.Y).IsEqualApprox(5.7f, 0.0001f);

        var airCtx = Ctx();
        airCtx.OnFloor = false;
        var air = Base(6f);
        air.Ai2 = 1f;
        air.VelocityPx = new Vector3(1f, 0f, 0f);
        air = Enemy.StepAi087BigMimicState(air, airCtx);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        var end = Base(6f);
        end.Ai2 = 3f;
        end = Enemy.StepAi087BigMimicState(end, Ctx());
        AssertFloat(end.Ai0).IsEqual(2f);
        AssertFloat(end.Ai1).IsEqual(0f);
        AssertFloat(end.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TenthAnniversaryTauntAndFadeClamp()
    {
        var ctx = Ctx();
        ctx.TenthAnniversary = true;
        var taunt = Base(8f);
        taunt.Ai1 = 19f;
        taunt.VelocityPx = new Vector3(2f, 0f, 0f);
        taunt = Enemy.StepAi087BigMimicState(taunt, ctx);
        AssertFloat(taunt.Ai0).IsEqual(8f);
        AssertFloat(taunt.Ai1).IsEqual(20f);
        AssertBool(taunt.FireCannonBurst).IsTrue();
        AssertFloat(taunt.VelocityPx.X).IsEqualApprox(1.7f, 0.0001f);

        taunt = Enemy.StepAi087BigMimicState(taunt, ctx);
        AssertFloat(taunt.Ai1).IsEqual(21f);
        AssertBool(taunt.FireCannonBurst).IsFalse();

        var endCtx = Ctx();
        endCtx.TenthAnniversary = true;
        var end = Base(8f);
        end.Ai1 = 179f;
        end = Enemy.StepAi087BigMimicState(end, endCtx);
        AssertFloat(end.Ai0).IsEqual(2f);
        AssertFloat(end.Ai1).IsEqual(0f);
        AssertBool(end.FireCannonBurst).IsFalse();

        var normal = Base(8f);
        normal = Enemy.StepAi087BigMimicState(normal, Ctx());
        AssertFloat(normal.Ai0).IsEqual(2f);
        AssertFloat(normal.Ai1).IsEqual(0f);

        var fade = Base(7f);
        fade.Alpha = 255f;
        fade = Enemy.StepAi087BigMimicState(fade, Ctx());
        AssertFloat(fade.Alpha).IsEqual(255f);
        AssertBool(fade.NoTileCollide).IsTrue();
    }
}
