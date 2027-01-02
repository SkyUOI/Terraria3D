using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-WORM-STEERING-EXACT: pure vanilla AI_006_Worms head steering table
/// (NPC.cs 43772-43869) including Dune Splicer sandstorm and Leech Wall of Flesh scaling.
/// </summary>
[TestSuite]
public partial class WormChainSteeringTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FamilySpeedAccelTableMatchesVanilla()
    {
        var expected = new (string Type, float Speed, float Accel)[]
        {
            ("DevourerHead", 9f, 0.10f),
            ("GiantWormHead", 6f, 0.05f),
            ("BoneSerpentHead", 9f, 0.10f),
            ("WyvernHead", 11f, 0.25f),
            ("DiggerHead", 5.5f, 0.045f),
            ("SeekerHead", 8f, 0.07f),
            ("LeechHead", 8f, 0.07f),
            ("DuneSplicerHead", 10f, 0.25f),
            ("TombCrawlerHead", 7f, 0.10f),
        };
        foreach (var (type, speed, accel) in expected)
        {
            var steering = WormChainCatalog.ResolveHeadSteering(type,
                targetDead: false, targetInSandstormZone: false, goodWorld: false,
                wallOfFleshLifeFraction: null);
            AssertFloat(steering.SpeedPxPerTick).IsEqual(speed);
            AssertFloat(steering.AccelPxPerTickSq).IsEqual(accel);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DuneSplicerSandstormAndDeathModifiersMatchVanilla()
    {
        var normal = WormChainCatalog.ResolveHeadSteering("DuneSplicerHead",
            targetDead: false, targetInSandstormZone: false, goodWorld: false,
            wallOfFleshLifeFraction: null);
        AssertFloat(normal.SpeedPxPerTick).IsEqual(10f);
        AssertFloat(normal.AccelPxPerTickSq).IsEqual(0.25f);

        // ZoneSandstorm + alive player: 16 px/tick and 0.35 accel.
        var storm = WormChainCatalog.ResolveHeadSteering("DuneSplicerHead",
            targetDead: false, targetInSandstormZone: true, goodWorld: false,
            wallOfFleshLifeFraction: null);
        AssertFloat(storm.SpeedPxPerTick).IsEqual(16f);
        AssertFloat(storm.AccelPxPerTickSq).IsEqual(0.35f);

        // Dead player never uses the sandstorm branch.
        var dead = WormChainCatalog.ResolveHeadSteering("DuneSplicerHead",
            targetDead: true, targetInSandstormZone: true, goodWorld: false,
            wallOfFleshLifeFraction: null);
        AssertFloat(dead.SpeedPxPerTick).IsEqual(10f);
        AssertFloat(dead.AccelPxPerTickSq).IsEqual(0.25f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BoneSerpentGoodWorldAndLeechWallOfFleshTiersMatchVanilla()
    {
        var good = WormChainCatalog.ResolveHeadSteering("BoneSerpentHead",
            targetDead: false, targetInSandstormZone: false, goodWorld: true,
            wallOfFleshLifeFraction: null);
        AssertFloat(good.SpeedPxPerTick).IsEqual(10f);
        AssertFloat(good.AccelPxPerTickSq).IsEqual(0.12f);

        var noWof = WormChainCatalog.ResolveHeadSteering("LeechHead",
            false, false, false, wallOfFleshLifeFraction: null);
        AssertFloat(noWof.SpeedPxPerTick).IsEqual(8f);
        AssertFloat(noWof.AccelPxPerTickSq).IsEqual(0.07f);

        // Strict thresholds <0.5, <0.25, <0.1 each add speed 1/1/2 and accel 0.1.
        var half = WormChainCatalog.ResolveHeadSteering("LeechHead",
            false, false, false, wallOfFleshLifeFraction: 0.5f);
        AssertFloat(half.SpeedPxPerTick).IsEqual(8f);
        AssertFloat(half.AccelPxPerTickSq).IsEqual(0.07f);
        var belowHalf = WormChainCatalog.ResolveHeadSteering("LeechHead",
            false, false, false, wallOfFleshLifeFraction: 0.49f);
        AssertFloat(belowHalf.SpeedPxPerTick).IsEqual(9f);
        AssertFloat(belowHalf.AccelPxPerTickSq).IsEqual(0.17f);
        var belowQuarter = WormChainCatalog.ResolveHeadSteering("LeechHead",
            false, false, false, wallOfFleshLifeFraction: 0.24f);
        AssertFloat(belowQuarter.SpeedPxPerTick).IsEqual(10f);
        AssertFloat(belowQuarter.AccelPxPerTickSq).IsEqual(0.27f);
        var belowTenth = WormChainCatalog.ResolveHeadSteering("LeechHead",
            false, false, false, wallOfFleshLifeFraction: 0.09f);
        AssertFloat(belowTenth.SpeedPxPerTick).IsEqual(12f);
        AssertFloat(belowTenth.AccelPxPerTickSq).IsEqual(0.37f);
    }
}
