using GdUnit4;
using Godot;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI070-DETONATING-BUBBLE: pure AI_070 Detonating Bubble 371 state
/// (NPC.cs SetDefaults 11419-11432, AI_070 29404-29469).
/// </summary>
[TestSuite]
public partial class Npc371DetonatingBubbleTests
{
    private static BossHazardProjectile.Npc371State State(float ai0 = 0f,
        float ai1 = 0f, float ai3 = 1f, float alpha = 255f, float vx = 0f,
        float vy = 0f, float vz = 0f) => new()
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai3 = ai3,
            Alpha = alpha,
            VelocityPx = new Vector3(vx, vy, vz),
            HitboxWidthPx = BossHazardProjectile.Npc371WidthPx,
            HitboxHeightPx = BossHazardProjectile.Npc371HeightPx,
        };

    private static BossHazardProjectile.Npc371Context Ctx(
        Vector3 targetDelta = default, Vector3 initialJitter = default,
        float initialSpeed = 15f, float scale = 1f, float wind = 0f,
        float jitterX = 0f, float jitterYScreen = 0f, bool firstTick = false,
        bool playerRect = false, bool justHit = false) => new()
        {
            TargetDeltaPx = targetDelta,
            InitialJitterPx = initialJitter,
            InitialSpeedPx = initialSpeed,
            Scale = scale,
            WindSpeedCurrent = wind,
            JitterXPx = jitterX,
            JitterYScreenPx = jitterYScreen,
            FirstTick = firstTick,
            PlayerInInflatedRect = playerRect,
            JustHit = justHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void Npc371ConstantsAndDefaultsMatchVanilla()
    {
        AssertFloat(BossHazardProjectile.Npc371Pixel).IsEqual(0.03125f);
        AssertFloat(BossHazardProjectile.Npc371WidthPx).IsEqual(36f);
        AssertFloat(BossHazardProjectile.Npc371HeightPx).IsEqual(36f);
        AssertFloat(BossHazardProjectile.Npc371BodyInflatePx).IsEqual(40f);
        AssertFloat(BossHazardProjectile.Npc371FuseTicks).IsEqual(150f);
        AssertFloat(BossHazardProjectile.Npc371FuseCountdown).IsEqual(4f);
        AssertFloat(BossHazardProjectile.Npc371AlphaFloor).IsEqual(50f);
        AssertFloat(BossHazardProjectile.Npc371SpeedBlendOld).IsEqual(40f);
        AssertFloat(BossHazardProjectile.Npc371SpeedBlendNew).IsEqual(20f);
        AssertFloat(BossHazardProjectile.Npc371SpeedBlendDenom).IsEqual(41f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FirstTickScaleSpeedBlendWindAndBuoyancyMatchVanilla()
    {
        // First tick: scale ai3=1.2, velocity toward target speed 15, blend
        // (15*40 + dir*20)/41, wind X *50/51, Y (0+.25)/51.
        var first = BossHazardProjectile.StepNpc371State(State(),
            Ctx(targetDelta: new Vector3(100f, 0f, 0f), initialSpeed: 15f,
                scale: 1.2f, firstTick: true));
        AssertFloat(first.Ai3).IsEqual(1.2f);
        float blended = (15f * 40f + 20f) / 41f;
        AssertFloat(first.VelocityPx.X).IsEqualApprox(blended * 50f / 51f, 0.0001f);
        AssertFloat(first.VelocityPx.Y).IsEqualApprox(0.25f / 51f, 0.0001f);
        AssertFloat(first.VelocityPx.Z).IsEqual(0f);
        AssertFloat(first.Alpha).IsEqual(50f);
        AssertFloat(first.Ai1).IsEqual(1f);
        AssertBool(first.Finished).IsFalse();
        AssertBool(first.Invulnerable).IsFalse();
        AssertFloat(first.HitboxWidthPx).IsEqual(36f);
        AssertFloat(first.HitboxHeightPx).IsEqual(36f);

        // Initial jitter changes direction: target zero + jitter (-100,0,0)
        // gives -X initial velocity; after blend toward zero delta and wind.
        var jitter = BossHazardProjectile.StepNpc371State(State(),
            Ctx(targetDelta: Vector3.Zero, initialJitter: new Vector3(-100f, 0f, 0f),
                initialSpeed: 11f, scale: 0.8f, firstTick: true));
        AssertFloat(jitter.Ai3).IsEqual(0.8f);
        float jitterX = (-11f * 40f) / 41f * 50f / 51f;
        AssertFloat(jitter.VelocityPx.X).IsEqualApprox(jitterX, 0.0001f);

        // Per-tick blend/wind/jitter and Godot Y-up buoyancy:
        // X=(v*50 + wind*2 + jx)/51; Y=(v*50 + .25 - jyScreen)/51 then if <0 +=.04.
        var step = BossHazardProjectile.StepNpc371State(
            State(ai1: 10f, alpha: 100f, vx: 1f),
            Ctx(targetDelta: Vector3.Zero, wind: 2f, jitterX: 1f,
                jitterYScreen: 1f));
        float blendedX = (1f * 40f) / 41f;
        AssertFloat(step.VelocityPx.X).IsEqualApprox(
            (blendedX * 50f + 4f + 1f) / 51f, 0.0001f);
        float yBefore = (0.25f - 1f) / 51f;
        AssertFloat(step.VelocityPx.Y).IsEqualApprox(yBefore + 0.04f, 0.0001f);
        AssertFloat(step.Alpha).IsEqual(50f);
        AssertFloat(step.Ai1).IsEqual(11f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FusePlayerRectTimeoutCountdownJustHitAndInvulnerabilityMatchVanilla()
    {
        // Player inside 40px-inflated rect sets ai0=1 ai1=4, then same tick
        // decrements countdown to 3; invulnerable + 100x100 + despawn flag.
        var trigger = BossHazardProjectile.StepNpc371State(State(ai1: 20f),
            Ctx(playerRect: true));
        AssertFloat(trigger.Ai0).IsEqual(1f);
        AssertFloat(trigger.Ai1).IsEqual(3f);
        AssertBool(trigger.Invulnerable).IsTrue();
        AssertBool(trigger.DespawnEncouraged).IsTrue();
        AssertFloat(trigger.HitboxWidthPx).IsEqual(100f);
        AssertFloat(trigger.HitboxHeightPx).IsEqual(100f);

        // No player and ai1 reaching 150 triggers fuse the same way.
        var timeout = BossHazardProjectile.StepNpc371State(State(ai1: 149f), Ctx());
        AssertFloat(timeout.Ai0).IsEqual(1f);
        AssertFloat(timeout.Ai1).IsEqual(3f);
        AssertBool(timeout.Invulnerable).IsTrue();

        // ai0=1 countdown from 2 -> 1 stays alive/invulnerable.
        var fuse1 = BossHazardProjectile.StepNpc371State(
            State(ai0: 1f, ai1: 2f), Ctx());
        AssertFloat(fuse1.Ai1).IsEqual(1f);
        AssertBool(fuse1.Finished).IsFalse();
        AssertBool(fuse1.Invulnerable).IsTrue();

        // ai0=1 countdown from 1 -> 0 finishes (life=0 active=false) early return.
        var finish = BossHazardProjectile.StepNpc371State(
            State(ai0: 1f, ai1: 1f), Ctx());
        AssertBool(finish.Finished).IsTrue();
        AssertFloat(finish.Ai1).IsEqual(0f);

        // justHit without fuse sets invulnerable + 100x100 + EncourageDespawn(3).
        var hit = BossHazardProjectile.StepNpc371State(State(), Ctx(justHit: true));
        AssertFloat(hit.Ai0).IsEqual(0f);
        AssertFloat(hit.Ai1).IsEqual(1f);
        AssertBool(hit.Invulnerable).IsTrue();
        AssertFloat(hit.HitboxWidthPx).IsEqual(100f);
        AssertFloat(hit.HitboxHeightPx).IsEqual(100f);
        AssertBool(hit.DespawnEncouraged).IsTrue();

        // Alpha floor: 255/60/5 all clamp/force to 50.
        foreach (float startAlpha in new[] { 255f, 60f, 5f })
        {
            var alpha = BossHazardProjectile.StepNpc371State(
                State(alpha: startAlpha), Ctx());
            AssertFloat(alpha.Alpha).IsEqual(50f);
        }
    }
}
