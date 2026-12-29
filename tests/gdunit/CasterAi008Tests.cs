using GdUnit4;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DARKCASTER-TIM-FIREIMP-AI008: pure vanilla AI_008 schedule helpers for
/// Dark Caster, Tim and Fire Imp.
/// </summary>
[TestSuite]
public partial class CasterAi008Tests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AttackTicksAndSummonScheduleMatchVanillaAi008()
    {
        AssertBool(Enemy.IsCasterAttackTick(100)).IsTrue();
        AssertBool(Enemy.IsCasterAttackTick(200)).IsTrue();
        AssertBool(Enemy.IsCasterAttackTick(300)).IsTrue();
        AssertBool(Enemy.IsCasterAttackTick(99)).IsFalse();
        AssertBool(Enemy.IsCasterAttackTick(101)).IsFalse();
        AssertBool(Enemy.IsCasterAttackTick(650)).IsFalse();

        AssertString(Enemy.CasterSummonAt(Enemy.CasterAiKind.DarkCaster, 25)).IsEqual("WaterSphere");
        AssertString(Enemy.CasterSummonAt(Enemy.CasterAiKind.Tim, 25)).IsEqual("ChaosBallTim");
        AssertString(Enemy.CasterSummonAt(Enemy.CasterAiKind.FireImp, 10)).IsEqual("BurningSphere");
        AssertBool(Enemy.CasterSummonAt(Enemy.CasterAiKind.FireImp, 25) == null).IsTrue();
        AssertBool(Enemy.CasterSummonAt(Enemy.CasterAiKind.DarkCaster, 10) == null).IsTrue();
        AssertBool(Enemy.CasterSummonAt(Enemy.CasterAiKind.DarkCaster, 24) == null).IsTrue();
        AssertBool(Enemy.CasterSummonAt(Enemy.CasterAiKind.None, 25) == null).IsTrue();

        AssertInt(Enemy.CasterCastWindupTicks).IsEqual(30);
        AssertInt(Enemy.CasterTeleportTick).IsEqual(650);
        AssertInt(Enemy.CasterTeleportDelayTicks).IsEqual(20);
        AssertInt(Enemy.FireImpTeleportDelayTicks).IsEqual(5);
    }
}
