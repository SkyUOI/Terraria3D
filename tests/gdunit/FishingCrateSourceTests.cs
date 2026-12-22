using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CRATE-LOOT-AUDIT: 100 registered_stub items already present in the
/// vanilla 1.4.8.5 26-crate fishing loot tables (Player.OpenFishingCrate port).
/// Every item below is proven reachable from one deterministic seeded crate opening.
/// </summary>
[TestSuite]
public partial class FishingCrateSourceTests
{
    private static readonly (string ItemId, string CrateId, int Seed)[] Batch =
    [
        ("Anchor", "WoodenCrateHard", 2),
        ("AncientChisel", "OasisCrate", 1),
        ("AncientTablet", "OasisCrate", 32),
        ("AndrewSphinx", "OasisCrate", 0),
        ("BallOHurt", "CorruptFishingCrate", 1),
        ("BambooBlock", "JungleFishingCrate", 1),
        ("BandageBoy", "OasisCrate", 26),
        ("BlessingfromTheHeavens", "FloatingIslandFishingCrate", 1),
        ("BloodMoonRising", "DungeonFishingCrate", 64),
        ("BoneWarp", "DungeonFishingCrate", 13),
        ("Boomstick", "JungleFishingCrate", 5),
        ("BreathingReed", "OceanCrate", 1),
        ("BurningSpirit", "OasisCrate", 66),
        ("CelestialMagnet", "FloatingIslandFishingCrate", 0),
        ("ClimbingClaws", "WoodenCrate", 1),
        ("Constellation", "FloatingIslandFishingCrate", 23),
        ("CrimsonRod", "CrimsonFishingCrate", 2),
        ("CrystalShard", "HallowedFishingCrateHard", 0),
        ("Darkness", "LavaCrate", 34),
        ("DarkSoulReaper", "LavaCrate", 2),
        ("DemonsEye", "LavaCrate", 58),
        ("DivineEye", "OasisCrate", 10),
        ("Dryadisque", "DungeonFishingCrate", 24),
        ("EnchantedSword", "GoldenCrate", 3),
        ("Extractinator", "WoodenCrate", 34),
        ("FacingtheCerebralMastermind", "DungeonFishingCrate", 0),
        ("FalconBlade", "IronCrate", 9),
        ("FiberglassFishingPole", "JungleFishingCrate", 3),
        ("FlameWakerBoots", "LavaCrate", 2),
        ("Flipper", "OceanCrate", 0),
        ("FlowerBoots", "JungleFishingCrate", 11),
        ("FlowingMagma", "LavaCrate", 15),
        ("FlurryBoots", "FrozenCrate", 0),
        ("GlacierFang", "FrozenCrate", 4),
        ("GloryoftheFire", "DungeonFishingCrate", 95),
        ("GoblinsPlayingPoker", "DungeonFishingCrate", 26),
        ("GreatWave", "DungeonFishingCrate", 18),
        ("HandEarth", "LavaCrate", 3),
        ("Hellforge", "LavaCrate", 24),
        ("HighPitch", "FloatingIslandFishingCrate", 2),
        ("IceBlade", "FrozenCrate", 5),
        ("IceBoomerang", "FrozenCrate", 1),
        ("Impact", "DungeonFishingCrate", 12),
        ("ImpFace", "LavaCrate", 18),
        ("JawsOfDeath", "OasisCrate", 15),
        ("LakeofFire", "LavaCrate", 13),
        ("LavaCharm", "LavaCrate", 11),
        ("LavaFishingHook", "LavaCrate", 0),
        ("LifeAboveTheSand", "OasisCrate", 58),
        ("LivingGore", "LavaCrate", 25),
        ("LoveisintheTrashSlot", "FloatingIslandFishingCrate", 9),
        ("LuckyHorseshoe", "FloatingIslandFishingCrate", 1),
        ("Musket", "CorruptFishingCrate", 2),
        ("Oasis", "OasisCrate", 12),
        ("OfSeaAndDreams", "OceanCrate", 2),
        ("OminousPresence", "LavaCrate", 27),
        ("PoisonBarb", "WoodenCrate", 39),
        ("PortableStool", "WoodenCrate", 96),
        ("PoweredbyBirds", "DungeonFishingCrate", 106),
        ("PrehistoryPreserved", "OasisCrate", 38),
        ("RemnantsofDevotion", "DungeonFishingCrate", 17),
        ("SailfishBoots", "WoodenCrate", 15),
        ("SandBoots", "OasisCrate", 5),
        ("ScarabFishingRod", "OasisCrate", 8),
        ("SeeTheWorldForWhatItIs", "FloatingIslandFishingCrate", 8),
        ("ShiningMoon", "LavaCrate", 6),
        ("ShinyRedBalloon", "FloatingIslandFishingCrate", 3),
        ("Skelehead", "LavaCrate", 0),
        ("SkellingtonJSkellingsworth", "DungeonFishingCrate", 21),
        ("SnakesIHateSnakes", "OasisCrate", 83),
        ("SnowballCannon", "FrozenCrate", 9),
        ("SomethingEvilisWatchingYou", "DungeonFishingCrate", 22),
        ("SparkyPainting", "DungeonFishingCrate", 2),
        ("StaffofRegrowth", "JungleFishingCrate", 0),
        ("StarryNight", "DungeonFishingCrate", 5),
        ("SunOrnament", "FloatingIslandFishingCrate", 0),
        ("TheCreationoftheGuide", "DungeonFishingCrate", 23),
        ("TheCursedMan", "DungeonFishingCrate", 141),
        ("TheDestroyer", "DungeonFishingCrate", 15),
        ("TheEyeSeestheEnd", "DungeonFishingCrate", 40),
        ("TheGuardiansGaze", "DungeonFishingCrate", 50),
        ("TheHangedMan", "DungeonFishingCrate", 10),
        ("ThePersistencyofEyes", "DungeonFishingCrate", 33),
        ("TheRottedFork", "CrimsonFishingCrate", 5),
        ("TheSandsOfSlime", "OasisCrate", 2),
        ("TheScreamer", "DungeonFishingCrate", 73),
        ("TheTwinsHaveAwoken", "DungeonFishingCrate", 19),
        ("TheUndertaker", "CrimsonFishingCrate", 1),
        ("ThunderSpear", "OasisCrate", 2),
        ("ThunderStaff", "OasisCrate", 6),
        ("TrappedGhost", "LavaCrate", 1),
        ("Trident", "OceanCrate", 3),
        ("TrioSuperHeroes", "DungeonFishingCrate", 99),
        ("TsunamiInABottle", "WoodenCrate", 21),
        ("Uluru", "OasisCrate", 27),
        ("UnicornCrossingtheHallows", "DungeonFishingCrate", 47),
        ("Vilethorn", "CorruptFishingCrate", 0),
        ("VisitingThePyramids", "OasisCrate", 7),
        ("WatchfulAntlion", "OasisCrate", 52),
        ("WaterWalkingBoots", "OceanCrate", 9),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void CrateLootStubItemsAreReachableWithDeterministicVanillaRolls()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        AssertInt(Batch.Length).IsEqual(100);
        AssertInt(Batch.Select(entry => entry.ItemId).Distinct().Count()).IsEqual(100);

        foreach (var (itemId, crateId, seed) in Batch)
        {
            AssertBool(ModLoader.Content.Items.ContainsKey(itemId))
                .OverrideFailureMessage($"Crate drop item missing from registry: {itemId}").IsTrue();
            AssertBool(FishingCrateLoot.IsFishingCrate(crateId))
                .OverrideFailureMessage($"Unknown fishing crate: {crateId}").IsTrue();
            var rng = new Random(seed);
            var drops = FishingCrateLoot.Open(crateId,
                (min, max) => max <= min ? min : rng.Next(min, max));
            var drop = drops.FirstOrDefault(d => d.ItemId == itemId);
            AssertString(drop.ItemId)
                .OverrideFailureMessage($"{itemId} was not dropped by {crateId} seed {seed}; drops={string.Join(',', drops)}")
                .IsEqual(itemId);
            AssertInt(drop.Amount).OverrideFailureMessage($"{itemId} drop amount must be positive").IsGreater(0);
        }
    }
}
