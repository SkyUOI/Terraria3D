using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI109-DARK-MAGE: pure vanilla 1.4.6.2 AI_109_DarkMage (NPC.cs
/// 55415-55737) state/cast/timers tests for NPC 564/565.
/// </summary>
[TestSuite]
public partial class Ai109DarkMageTests
{
    private static Boss.Ai109State State(
        float vx = 0f, float vy = 0f, int direction = 1, int directionY = 1,
        float ai0 = 0f, float ai1 = 0f, float localAi2 = 0f,
        float localAi3 = 60f, float alpha = 0f) => new()
        {
            PositionXPx = 83f,
            PositionYPx = 69f,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Direction = direction,
            DirectionY = directionY,
            SpriteDirection = 1,
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            LocalAi2 = localAi2,
            LocalAi3 = localAi3,
            Alpha = alpha,
        };

    private static Boss.Ai109Context Ctx(
        float tx = 200f, float ty = 100f, bool targetAlive = true,
        bool lineOfSight = true, int damaged = 0, bool canRaise = false,
        bool forward = false, bool forwardNear = false, bool bottom = false,
        bool collideX = false, bool collideY = false,
        float oldVx = 0f, float oldVy = 0f, bool justHit = false) => new()
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetLineOfSight = lineOfSight,
            NearbyDamagedNpcCount = damaged,
            CanRaiseGoblinsHere = canRaise,
            ForwardTileBlocked = forward,
            ForwardTileBlockedNear = forwardNear,
            BottomCenterTileBlocked = bottom,
            CollideX = collideX,
            CollideY = collideY,
            OldVelocityXPx = oldVx,
            OldVelocityYPx = oldVy,
            JustHit = justHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void DarkMageAi109SpawnFadeAndRotationMatchVanilla()
    {
        var ev = new Boss.Ai109Events();
        var spawn = Boss.StepAi109State(State(vx: 2f, direction: -1,
            localAi3: 0f, alpha: 0f), Ctx(), ref ev);
        AssertFloat(spawn.Rotation).IsEqualApprox(0.08f, 0.0001f);
        AssertInt(spawn.SpriteDirection).IsEqual(-1);
        AssertFloat(spawn.Alpha).IsEqual(250f);
        AssertFloat(spawn.LocalAi3).IsEqual(1f);
        AssertFloat(spawn.LocalAi2).IsEqual(0f);

        ev = new Boss.Ai109Events();
        var sound = Boss.StepAi109State(State(localAi3: 30f, alpha: 100f),
            Ctx(), ref ev);
        AssertBool(ev.PortalSoundAt30).IsTrue();
        AssertFloat(sound.Alpha).IsEqual(95f);
        AssertFloat(sound.LocalAi3).IsEqual(31f);
        AssertInt(ev.FadeDustCount).IsEqual(3);

        ev = new Boss.Ai109Events();
        var end = Boss.StepAi109State(State(localAi3: 59f, alpha: 5f),
            Ctx(), ref ev);
        AssertFloat(end.LocalAi3).IsEqual(60f);
        AssertFloat(end.Alpha).IsEqual(0f);
        AssertInt(ev.FadeDustCount).IsEqual(6);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DarkMageAi109CastSelectionRulesMatchVanilla()
    {
        // First cast: no damaged NPCs => ai1 set 2, but cannot raise goblins
        // => reset 0; line of sight and dist<1000 => cast bolt ai0=97.
        var ev = new Boss.Ai109Events();
        var first = Boss.StepAi109State(State(ai0: 0f, ai1: 0f), Ctx(),
            ref ev);
        AssertFloat(first.Ai0).IsEqual(97f);
        AssertFloat(first.Ai1).IsEqual(0f);
        AssertBool(ev.CastStarted).IsTrue();
        AssertInt(ev.CastType).IsEqual(0);

        // CanRaise true => ai1 remains 2 and summons ai0=183.
        ev = new Boss.Ai109Events();
        var summon = Boss.StepAi109State(State(ai0: 0f, ai1: 0f),
            Ctx(canRaise: true), ref ev);
        AssertFloat(summon.Ai0).IsEqual(183f);
        AssertFloat(summon.Ai1).IsEqual(2f);
        AssertInt(ev.CastType).IsEqual(2);

        // Two nearby damaged NPCs => flag8 true keeps ai1=1 => heal ai0=127.
        ev = new Boss.Ai109Events();
        var heal = Boss.StepAi109State(State(ai0: 0f, ai1: 1f),
            Ctx(damaged: 2), ref ev);
        AssertFloat(heal.Ai0).IsEqual(127f);
        AssertFloat(heal.Ai1).IsEqual(1f);
        AssertInt(ev.CastType).IsEqual(1);

        // Bolt cast requires distance<1000 and CanHitLine when ai1==0.
        ev = new Boss.Ai109Events();
        var far = Boss.StepAi109State(State(ai0: 0f, ai1: 0f),
            Ctx(tx: 1200f), ref ev);
        AssertFloat(far.Ai0).IsEqual(0f);
        AssertBool(ev.CastStarted).IsFalse();

        ev = new Boss.Ai109Events();
        var blocked = Boss.StepAi109State(State(ai0: 0f, ai1: 0f),
            Ctx(lineOfSight: false), ref ev);
        AssertFloat(blocked.Ai0).IsEqual(0f);
        AssertBool(ev.CastStarted).IsFalse();

        // Cast selection is gated by localAI3>=60.
        ev = new Boss.Ai109Events();
        var fading = Boss.StepAi109State(State(ai0: 0f, ai1: 0f,
            localAi3: 59f), Ctx(), ref ev);
        AssertFloat(fading.Ai0).IsEqual(0f);
        AssertBool(ev.CastStarted).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DarkMageAi109CastCountdownEventsAndRotationMatchVanilla()
    {
        // Type 0 bolt at ai0==32: origin center+(dir*10,-16), vector
        // SafeNormalize(target-origin)*14; direction updated from vector.X.
        var ev = new Boss.Ai109Events();
        var bolt = Boss.StepAi109State(State(ai0: 33f, ai1: 0f), Ctx(),
            ref ev);
        AssertBool(ev.BoltFired).IsTrue();
        AssertFloat(bolt.Ai0).IsEqual(32f);
        float expectedLen = MathF.Sqrt(90f * 90f + 16f * 16f);
        AssertFloat(ev.BoltOriginXPx).IsEqualApprox(110f, 0.0001f);
        AssertFloat(ev.BoltOriginYPx).IsEqualApprox(84f, 0.0001f);
        AssertFloat(ev.BoltVelocityXPx).IsEqualApprox(90f / expectedLen * 14f, 0.0001f);
        AssertFloat(ev.BoltVelocityYPx).IsEqualApprox(16f / expectedLen * 14f, 0.0001f);
        AssertInt(bolt.Direction).IsEqual(1);

        // Type 0 finish: ai0=1 -> 0 => ai1=1, ai0=-20.
        ev = new Boss.Ai109Events();
        var finish0 = Boss.StepAi109State(State(ai0: 1f, ai1: 0f), Ctx(),
            ref ev);
        AssertFloat(finish0.Ai0).IsEqual(-20f);
        AssertFloat(finish0.Ai1).IsEqual(1f);

        // Negative ai0 clamps +1 to 0 when localAI3<60 (no cast selection).
        ev = new Boss.Ai109Events();
        var clamp = Boss.StepAi109State(State(ai0: -1f, ai1: 1f,
            localAi3: 0f), Ctx(), ref ev);
        AssertFloat(clamp.Ai0).IsEqual(0f);

        // Type 1 heal: ai0 127->126 sound; 41->40 rock; finish ai1=2, ai0=-120.
        ev = new Boss.Ai109Events();
        var healSound = Boss.StepAi109State(State(ai0: 127f, ai1: 1f),
            Ctx(), ref ev);
        AssertBool(ev.HealCastSound).IsTrue();
        AssertFloat(healSound.Ai0).IsEqual(126f);

        ev = new Boss.Ai109Events();
        Boss.StepAi109State(State(ai0: 41f, ai1: 1f), Ctx(), ref ev);
        AssertBool(ev.HealRockSpawn).IsTrue();
        ev = new Boss.Ai109Events();
        Boss.StepAi109State(State(ai0: 40f, ai1: 1f), Ctx(), ref ev);
        AssertBool(ev.HealRockSpawn).IsFalse();

        ev = new Boss.Ai109Events();
        var finish1 = Boss.StepAi109State(State(ai0: 1f, ai1: 1f),
            Ctx(), ref ev);
        AssertFloat(finish1.Ai0).IsEqual(-120f);
        AssertFloat(finish1.Ai1).IsEqual(2f);

        // Type 2 summon: ai0 81->80 sound; 65->64 RaiseGoblins; finish wraps ai1->0.
        ev = new Boss.Ai109Events();
        var summonSound = Boss.StepAi109State(State(ai0: 81f, ai1: 2f),
            Ctx(), ref ev);
        AssertBool(ev.SummonCastSound).IsTrue();
        AssertFloat(summonSound.Ai0).IsEqual(80f);

        ev = new Boss.Ai109Events();
        Boss.StepAi109State(State(ai0: 65f, ai1: 2f), Ctx(), ref ev);
        AssertBool(ev.RaiseGoblins).IsTrue();

        ev = new Boss.Ai109Events();
        var finish2 = Boss.StepAi109State(State(ai0: 1f, ai1: 2f),
            Ctx(), ref ev);
        AssertFloat(finish2.Ai0).IsEqual(-120f);
        AssertFloat(finish2.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DarkMageAi109TerrainGravitySteeringAndCollisionMatchVanilla()
    {
        // Free air: flag3 true -> gravity .05; horizontal dir=1 adds .1;
        // vertical dirY=1 adds .02; localAI2 literal vanilla reset to 0 then +1.
        var ev = new Boss.Ai109Events();
        var airStart = State(localAi3: 59f);
        airStart.LocalAi0 = 83f;
        airStart.LocalAi1 = 69f;
        var air = Boss.StepAi109State(airStart, Ctx(), ref ev);
        AssertFloat(air.VelocityXPx).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(air.VelocityYPx).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(air.PositionXPx).IsEqualApprox(83.1f, 0.0001f);
        AssertFloat(air.PositionYPx).IsEqualApprox(69.07f, 0.0001f);
        AssertFloat(air.LocalAi2).IsEqual(1f);

        // Blocked forward near: flag4 true, flag3 false: fall accel -.05 then
        // vertical steering dirY=1 +.02 then negative correction -.015 = -.045.
        ev = new Boss.Ai109Events();
        var blocked = Boss.StepAi109State(State(localAi3: 59f),
            Ctx(forward: true, forwardNear: true), ref ev);
        AssertFloat(blocked.VelocityYPx).IsEqualApprox(-0.045f, 0.0001f);

        // CollideX: oldVx=2 -> bounce -0.8 -> direction=1 min -1 -> steering
        // +.1 to -.9 then < -.5 adds another .1 -> -.8.
        ev = new Boss.Ai109Events();
        var bounced = Boss.StepAi109State(State(localAi3: 59f),
            Ctx(collideX: true, oldVx: 2f), ref ev);
        AssertFloat(bounced.VelocityXPx).IsEqualApprox(-0.8f, 0.0001f);

        // Bottom center blocked sets flag4 without forward scan.
        ev = new Boss.Ai109Events();
        var bottom = Boss.StepAi109State(State(localAi3: 59f),
            Ctx(bottom: true), ref ev);
        AssertFloat(bottom.VelocityYPx).IsEqualApprox(-0.045f, 0.0001f);
    }
}
