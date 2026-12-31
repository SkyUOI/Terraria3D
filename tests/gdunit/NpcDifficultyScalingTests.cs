using GdUnit4;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-DIFFICULTY-SCALING: pure regression lock for vanilla 1.4.6.2 NPC.ScaleStats
/// curves, per-type tweaks, Expert/Hardmode low-stat boost, projectile NPC rules and
/// knockback resistance conversion across Journey/Classic/Expert/Master/Legendary.
/// </summary>
[TestSuite]
public partial class NpcDifficultyScalingTests
{
    private static ScaledNpcStats Scale(
        int npcId, int life, int defense, int damage, float resistance,
        string difficulty, bool hardmode = false, bool downedPlantBoss = false,
        int players = 1)
    {
        return NpcDifficultyScaling.Apply(
            npcId, life, defense, damage, resistance, difficulty,
            hardmode, downedPlantBoss, players);
    }

    [TestCase]
    public void BlueSlimeScalesAcrossAllDifficultyModes()
    {
        var classic = Scale(1, 25, 2, 7, 0.4f, "Classic");
        AssertInt(classic.LifeMax).IsEqual(25);
        AssertInt(classic.Defense).IsEqual(2);
        AssertInt(classic.Damage).IsEqual(7);
        AssertFloat(classic.KnockbackResistance).IsEqualApprox(0.4f, 0.0001f);

        var journey = Scale(1, 25, 2, 7, 0.4f, "Journey");
        AssertInt(journey.LifeMax).IsEqual(12);
        AssertInt(journey.Defense).IsEqual(2);
        AssertInt(journey.Damage).IsEqual(3);

        var expert = Scale(1, 25, 2, 7, 0.4f, "Expert");
        AssertInt(expert.LifeMax).IsEqual(50);
        AssertInt(expert.Defense).IsEqual(2);
        AssertInt(expert.Damage).IsEqual(14);
        // Stored resistance 0.4 => vanilla knockBackResist 0.6; Expert multiplier 0.9 => 0.54 => resistance 0.46.
        AssertFloat(expert.KnockbackResistance).IsEqualApprox(0.46f, 0.0001f);

        var master = Scale(1, 25, 2, 7, 0.4f, "Master");
        AssertInt(master.LifeMax).IsEqual(75);
        AssertInt(master.Defense).IsEqual(2);
        AssertInt(master.Damage).IsEqual(21);

        var legendary = Scale(1, 25, 2, 7, 0.4f, "Legendary");
        AssertInt(legendary.LifeMax).IsEqual(100);
        AssertInt(legendary.Defense).IsEqual(2);
        AssertInt(legendary.Damage).IsEqual(37);
    }

    [TestCase]
    public void NegativeSlimeNetIdUsesVanillaBlueSlimeScalingFlags()
    {
        // Green Slime NetID -3 resolves through NPCID.FromNetId -> type 1.
        var journey = Scale(-3, 14, 0, 6, 0.3f, "Journey");
        AssertInt(journey.LifeMax).IsEqual(7);
        AssertInt(journey.Defense).IsEqual(0);
        AssertInt(journey.Damage).IsEqual(3);

        var expert = Scale(-3, 14, 0, 6, 0.3f, "Expert");
        AssertInt(expert.LifeMax).IsEqual(28);
        AssertInt(expert.Defense).IsEqual(0);
        AssertInt(expert.Damage).IsEqual(12);

        var master = Scale(-3, 14, 0, 6, 0.3f, "Master");
        AssertInt(master.LifeMax).IsEqual(42);
        AssertInt(master.Damage).IsEqual(18);

        var legendary = Scale(-3, 14, 0, 6, 0.3f, "Legendary");
        AssertInt(legendary.LifeMax).IsEqual(56);
        AssertInt(legendary.Damage).IsEqual(32);
    }

    [TestCase]
    public void PerTypeDifficultyTweaksApplyToBeeAndServantOfCthulhu()
    {
        // NPC 210 Bee: expert/master life x0.6, damage x0.6, defense x0.8 (Remap).
        var beeExpert = Scale(210, 20, 5, 20, 0.5f, "Expert");
        AssertInt(beeExpert.LifeMax).IsEqual(24);
        AssertInt(beeExpert.Defense).IsEqual(4);
        AssertInt(beeExpert.Damage).IsEqual(24);

        var beeMaster = Scale(210, 20, 5, 20, 0.5f, "Master");
        AssertInt(beeMaster.LifeMax).IsEqual(36);
        AssertInt(beeMaster.Defense).IsEqual(4);
        AssertInt(beeMaster.Damage).IsEqual(36);

        // NPC 5 Servant of Cthulhu: expert life x0.75, master reduction x0.85.
        var servantExpert = Scale(5, 8, 0, 12, 1f, "Expert");
        AssertInt(servantExpert.LifeMax).IsEqual(12);
        AssertInt(servantExpert.Damage).IsEqual(24);

        var servantMaster = Scale(5, 8, 0, 12, 1f, "Master");
        AssertInt(servantMaster.LifeMax).IsEqual(15);
        AssertInt(servantMaster.Damage).IsEqual(36);
    }

    [TestCase]
    public void ExpertHardmodeBoostMatchesVanillaIntegerDivisionFormula()
    {
        // NPC 3 Zombie (45 HP / 6 def / 14 dmg).
        var expert = Scale(3, 45, 6, 14, 0.5f, "Expert");
        AssertInt(expert.LifeMax).IsEqual(90);
        AssertInt(expert.Defense).IsEqual(6);
        AssertInt(expert.Damage).IsEqual(28);

        // Expert + Hardmode: num=14+6+45/4=31, 80/31=2 (int), then difficulty x2.
        var expertHardmode = Scale(3, 45, 6, 14, 0.5f, "Expert", hardmode: true);
        AssertInt(expertHardmode.LifeMax).IsEqual(198);
        AssertInt(expertHardmode.Defense).IsEqual(12);
        AssertInt(expertHardmode.Damage).IsEqual(50);

        // Plantera defeated raises the threshold to 100: 100/31=3.
        var expertHardmodePlantera = Scale(3, 45, 6, 14, 0.5f, "Expert",
            hardmode: true, downedPlantBoss: true);
        AssertInt(expertHardmodePlantera.LifeMax).IsEqual(296);
        AssertInt(expertHardmodePlantera.Defense).IsEqual(18);
        AssertInt(expertHardmodePlantera.Damage).IsEqual(74);

        // Hardmode boost must not run in Classic.
        var classicHardmode = Scale(3, 45, 6, 14, 0.5f, "Classic", hardmode: true);
        AssertInt(classicHardmode.LifeMax).IsEqual(45);
        AssertInt(classicHardmode.Defense).IsEqual(6);
        AssertInt(classicHardmode.Damage).IsEqual(14);
    }

    [TestCase]
    public void ProjectileNpcSkipsLifeMultiplierAndLowHealthClamp()
    {
        // NPC 25 Burning Sphere: NeedsExpertScaling + ProjectileNPC, 1 HP / 30 damage.
        var classic = Scale(25, 1, 0, 30, 0f, "Classic");
        AssertInt(classic.LifeMax).IsEqual(1);
        AssertInt(classic.Damage).IsEqual(30);

        var expert = Scale(25, 1, 0, 30, 0f, "Expert");
        AssertInt(expert.LifeMax).IsEqual(1);
        AssertInt(expert.Damage).IsEqual(60);

        var master = Scale(25, 1, 0, 30, 0f, "Master");
        AssertInt(master.LifeMax).IsEqual(1);
        AssertInt(master.Damage).IsEqual(90);
    }
}
