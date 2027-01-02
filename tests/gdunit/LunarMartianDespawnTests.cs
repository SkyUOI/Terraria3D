using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-LUNAR-MARTIAN-DESPAWN-CLOCK: vanilla CheckActive/EncourageDespawn
/// wiring for Lunar pillar enemies, Martian Madness enemies and Probe 399.
/// </summary>
[TestSuite]
public partial class LunarMartianDespawnTests
{
    private static Enemy.Ai003FighterContext DayCtx(bool discouraged) => new()
    {
        TargetHeading = Vector3.Right,
        TargetValid = true,
        Discouraged = discouraged,
        DayAboveSurface = true,
        OnFloor = true,
        MovedHorizontally = true,
        TargetAtOrAboveBottom = true,
        HorizontalDistanceToTargetPx = 300f,
        VerticalCenterDeltaPx = 0f,
        TargetCenterDistancePx = 300f,
        LifeFraction = 1f,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void LunarAndMartianDayDiscouragedSetsDespawnEncouraged()
    {
        var solarDrakanian = Enemy.ResolveAi003FighterProfile("SolarDrakanian");
        AssertBool(solarDrakanian.Valid).IsTrue();
        var baseState = new Enemy.Ai003FighterState
        {
            Heading = Vector3.Left,
            FacingSign = -1,
            VelocityPx = Vector3.Zero,
        };
        var day = Enemy.StepAi003FighterState(baseState, solarDrakanian,
            DayCtx(discouraged: true));
        AssertBool(day.DespawnEncouraged).IsTrue();
        var night = Enemy.StepAi003FighterState(baseState, solarDrakanian,
            DayCtx(discouraged: false));
        AssertBool(night.DespawnEncouraged).IsFalse();

        var martianGrunt = Enemy.ResolveAi003FighterProfile("MartianEnemy_385");
        AssertBool(martianGrunt.Valid).IsTrue();
        var martianDay = Enemy.StepAi003FighterState(baseState, martianGrunt,
            DayCtx(discouraged: true));
        AssertBool(martianDay.DespawnEncouraged).IsTrue();
        var martianInvasion = Enemy.StepAi003FighterState(baseState, martianGrunt,
            DayCtx(discouraged: false));
        AssertBool(martianInvasion.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LunarAi009AndAi075EncourageDiscourageDesktopTimes()
    {
        var clock = new AiDespawnClock();
        // AI_009 SolarFlare calls EncourageDespawn(100) every tick.
        clock.Encourage(100);
        AssertInt(clock.TimeLeft).IsEqual(100);
        AssertBool(clock.DespawnEncouraged).IsTrue();
        // AI_075 mounted Drakomire Rider calls DiscourageDespawn(60).
        clock.Discourage(60);
        AssertInt(clock.TimeLeft).IsEqual(100);
        AssertBool(clock.DespawnEncouraged).IsFalse();
        clock.Encourage(10);
        clock.Discourage(60);
        AssertInt(clock.TimeLeft).IsEqual(60);
        AssertBool(clock.DespawnEncouraged).IsFalse();
        // Every lunar/martian runtime shares the same vanilla 750-tick wake.
        clock.Reset();
        AssertInt(clock.TimeLeft).IsEqual(AiDespawnClock.ActiveTimeTicks);
    }
}
