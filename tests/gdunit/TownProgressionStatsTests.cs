using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-PROGRESSION-DRYAD-BLESSING: pure vanilla AI_007_TownEntities
/// 44801-44948 progression stats, DryadsBane DPS and AI_111 radius timeline.
/// </summary>
[TestSuite]
public partial class TownProgressionStatsTests
{
    private static Ai007Town.ProgressionContext BaseCtx() => new()
    {
        NpcId = 22,
        BaseMaxHealth = 250,
        BaseDefense = 30,
        Difficulty = "Classic",
    };

    [TestCase]
    [RequireGodotRuntime]
    public void BaseBooksAndDryadWardDefenseMatchVanilla()
    {
        var ctx = BaseCtx();
        var stats = Ai007Town.ComputeProgressionStats(in ctx);
        AssertInt(stats.MaxHealth).IsEqual(250);
        AssertInt(stats.Defense).IsEqual(30);
        AssertFloat(stats.DamageScale).IsEqualApprox(1f, 0.0001f);
        AssertFloat(stats.ChanceScale).IsEqualApprox(2f, 0.0001f);

        ctx.CombatBookUsed = true;
        ctx.CombatBookVolumeTwoUsed = true;
        stats = Ai007Town.ComputeProgressionStats(in ctx);
        AssertInt(stats.MaxHealth).IsEqual(750);
        AssertInt(stats.Defense).IsEqual(46);
        AssertFloat(stats.DamageScale).IsEqualApprox(1.5f, 0.0001f);
        AssertFloat(stats.ChanceScale).IsEqualApprox(1.28f, 0.0001f);

        ctx.DryadWard = true;
        ctx.ExpertMode = false;
        ctx.MasterMode = false;
        AssertInt(Ai007Town.ComputeProgressionStats(in ctx).Defense).IsEqual(56);
        ctx.ExpertMode = true;
        AssertInt(Ai007Town.ComputeProgressionStats(in ctx).Defense).IsEqual(61);
        ctx.ExpertMode = false;
        ctx.MasterMode = true;
        AssertInt(Ai007Town.ComputeProgressionStats(in ctx).Defense).IsEqual(66);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BossHardmodeLowTilesCyborgTipsyMatchVanillaOrder()
    {
        var ctx = BaseCtx();
        ctx.NpcId = 209;
        ctx.DownedKingSlime = true;
        ctx.DownedQueenBee = true;
        ctx.HardMode = true;
        ctx.LowTiles = true;
        ctx.Tipsy = true;
        var stats = Ai007Town.ComputeProgressionStats(in ctx);
        // defense 30 + 2 + 3 + 12 = 47; tipsy int(47*1.1)=51.
        AssertInt(stats.Defense).IsEqual(51);
        // damage 1 + .05 + .1 + .4 + .5 = 2.05; tipsy *1.1 = 2.255.
        AssertFloat(stats.DamageScale).IsEqualApprox(2.255f, 0.0001f);
        // chance 2*.985*.985*.985 -> lowTiles (c+1)/2 -> cyborg /3 -> tipsy *.9.
        float chance = 2f;
        chance *= 0.985f;
        chance *= 0.985f;
        chance *= 0.985f;
        chance = (chance + 1f) / 2f;
        chance /= 3f;
        chance *= 0.9f;
        AssertFloat(stats.ChanceScale).IsEqualApprox(chance, 0.0001f);

        // All boss flags: defense sum 92 and damage 1 + .5 + 8*.15 + .2 = 2.9.
        var all = BaseCtx();
        all.DownedKingSlime = true;
        all.DownedEyeOfCthulhu = true;
        all.DownedDeerclops = true;
        all.DownedBrainOfCthulhu = true;
        all.DownedEaterOfWorlds = true;
        all.DownedSkeletron = true;
        all.DownedQueenBee = true;
        all.DownedQueenSlime = true;
        all.DownedDestroyer = true;
        all.DownedTwins = true;
        all.DownedSkeletronPrime = true;
        all.DownedPlantera = true;
        all.DownedEmpressOfLight = true;
        all.DownedDukeFishron = true;
        all.DownedGolem = true;
        all.DownedLunaticCultist = true;
        var allStats = Ai007Town.ComputeProgressionStats(in all);
        AssertInt(allStats.Defense).IsEqual(30 + 92);
        AssertFloat(allStats.DamageScale).IsEqualApprox(2.9f, 0.0001f);
        AssertFloat(allStats.ChanceScale).IsEqualApprox(
            Mathf.Pow(0.985f, 15f) * 2f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DryadsBaneDpsAndAi111RadiusTimelineMatchVanilla()
    {
        var ctx = BaseCtx();
        AssertInt(Ai007Town.ComputeDryadsBaneDamagePerSecond(in ctx)).IsEqual(4);
        ctx.InfectedSeed = true;
        AssertInt(Ai007Town.ComputeDryadsBaneDamagePerSecond(in ctx)).IsEqual(8);
        ctx.InfectedSeed = false;
        ctx.DownedEyeOfCthulhu = true;
        ctx.HardMode = true;
        AssertInt(Ai007Town.ComputeDryadsBaneDamagePerSecond(in ctx)).IsEqual(6);
        ctx.Difficulty = "Master";
        AssertInt(Ai007Town.ComputeDryadsBaneDamagePerSecond(in ctx)).IsEqual(10);

        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(0f)).IsEqual(300f);
        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(100f)).IsEqual(300f);
        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(200f)).IsEqualApprox(450f, 0.01f);
        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(300f)).IsEqualApprox(600f, 0.01f);
        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(550f)).IsEqualApprox(900f, 0.01f);
        AssertFloat(TownAttackProjectile.DryadsWardRadiusPx(600f)).IsEqualApprox(1200f, 0.01f);
        AssertBool(TownAttackProjectile.ShouldPulseDryadsWard(29f)).IsFalse();
        AssertBool(TownAttackProjectile.ShouldPulseDryadsWard(30f)).IsTrue();
        AssertBool(TownAttackProjectile.ShouldPulseDryadsWard(31f)).IsFalse();
        AssertBool(TownAttackProjectile.ShouldPulseDryadsWard(570f)).IsTrue();
    }
}
