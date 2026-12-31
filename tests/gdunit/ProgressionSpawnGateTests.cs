using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.entities.spawning;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// PROGRESSION-SPAWN-VANILLA-GATES: stage and location gates in the ambient spawn tables
/// (vanilla NPC.SpawnAnNPC hardMode / downedPlantBoss / downedGolemBoss / ZoneDungeon etc.).
/// </summary>
[TestSuite]
public partial class ProgressionSpawnGateTests
{
    private static readonly HashSet<string> HardmodeOnly = new(StringComparer.Ordinal)
    {
        "Corruptor", "Clinger", "CorruptSlime", "Slimer", "CursedHammer",
        "Herpling", "Crimslime", "FloatyGross", "IchorSticker", "CrimsonAxe",
        "GiantBat", "SkeletonArcher", "ArmoredSkeleton", "RuneWizard",
        "PossessedArmor", "ToxicSludge", "BlackRecluse", "VampireBat",
        "Mimic", "IceTortoise", "IceElemental", "IceGolem", "ArmoredViking",
        "IcyMerman", "Wolf", "Medusa", "RockGolem", "Mummy", "DarkMummy",
        "LightMummy", "BloodMummy", "Pixie", "RainbowSlime", "ChaosElemental",
        "EnchantedSword", "IlluminantBat", "IlluminantSlime", "Gastropod",
        "WanderingEye", "Werewolf", "GiantFlyingFox", "HoppinJack",
        "MossHornet", "Moth", "Derpling", "JungleCreeper", "AngryTrapper",
        "GiantTortoise", "PigronCorruption", "PigronCrimson", "PigronHallow",
        "BigMimicCorruption", "BigMimicCrimson", "BigMimicHallow", "BigMimicJungle",
        "Lavabat", "RedDevil", "DemonTaxCollector", "AngryNimbus", "SandElemental",
        "IceMimic", "SporeBat", "SporeSkeleton", "GiantFungiBulb",
        "CursedHammer", "ShadowFlameApparition", "Paladin", "SkeletonCommando",
        "TacticalSkeleton", "SkeletonSniper", "Necromancer", "RaggedCaster",
        "GiantCursedSkull", "BoneLee", "DungeonSpirit", "DiabolistRed",
        "DiabolistWhite", "RustyArmoredBonesAxe", "RustyArmoredBonesFlail",
        "RustyArmoredBonesSword", "RustyArmoredBonesSwordNoArmor",
        "BlueArmoredBones", "BlueArmoredBonesMace", "BlueArmoredBonesNoPants",
        "BlueArmoredBonesSword", "HellArmoredBones", "HellArmoredBonesMace",
        "HellArmoredBonesSword", "HellArmoredBonesSpikeShield",
        "NecromancerArmored", "RaggedCasterOpenCoat",
    };

    private static readonly HashSet<string> PostPlanteraDungeonOnly = new(StringComparer.Ordinal)
    {
        "Paladin", "SkeletonCommando", "TacticalSkeleton", "SkeletonSniper",
        "Necromancer", "RaggedCaster", "DiabolistRed", "DiabolistWhite",
        "GiantCursedSkull", "BoneLee", "DungeonSpirit", "ShadowFlameApparition",
        "RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword",
        "RustyArmoredBonesSwordNoArmor", "BlueArmoredBones", "BlueArmoredBonesMace",
        "BlueArmoredBonesNoPants", "BlueArmoredBonesSword", "HellArmoredBones",
        "HellArmoredBonesMace", "HellArmoredBonesSword", "HellArmoredBonesSpikeShield",
        "NecromancerArmored", "RaggedCasterOpenCoat",
    };

    private static readonly HashSet<string> DungeonOnly = new(StringComparer.Ordinal)
    {
        "CursedSkull", "DarkCaster", "AngryBones", "AngryBonesBig",
        "AngryBonesBigMuscle", "AngryBonesBigHelmet", "DungeonSlime",
        "LibrarianSkeleton", "WaterBoltMimic",
    };

    private static readonly HashSet<string> EventOrHelperOnly = new(StringComparer.Ordinal)
    {
        "MeteorHead", "ChaosBall", "ChaosBallTim", "WaterSphere", "Sharkron",
        "Sharkron2", "ServantofCthulhu", "VileSpit", "VileSpitEaterOfWorlds",
        "SolarFlare", "SolarGoop", "SpikeBall", "BlazingWheel", "CultistTablet",
        "CultistArcherBlue", "CultistArcherWhite", "CultistDevote",
        "AncientCultistSquidhead", "DD2AttackerTest", "DD2SkeletonT3",
        "ChatteringTeethBomb", "MothronEgg", "MothronSpawn", "TruffleWormDigger",
        "FungiSpore", "Spore", "SnowmanGangsta", "MisterStabby", "SnowBalla",
        "StatueMimic", "BoundTownSlimeOld",
    };

    private static SpawnPool Pool(string biome, bool night, int depth, SpawnProgression progression) =>
        SpawnTables.GetPool(biome, night, depth, progression);

    [TestCase]
    [RequireGodotRuntime]
    public void PreHardmodePoolsNeverContainHardmodeEnemies()
    {
        ModLoader.Initialize();
        // Hallow is a Hardmode-only biome; all other pools listed here are reachable pre-HM.
        (string Biome, int Depth)[] locations =
        [
            ("Forest", 0), ("Desert", 0), ("Snow", 0), ("Jungle", 0),
            ("Corruption", 0), ("Crimson", 0), ("Ocean", 0),
            ("Forest", 1), ("Forest", 2), ("Snow", 2), ("Jungle", 2),
            ("Corruption", 2), ("Crimson", 2), ("Desert", 2), ("Mushroom", 0),
            ("Aether", 0), ("Aether", 2),
            ("Forest", 3), ("Dungeon", 2), ("Graveyard", 0), ("Temple", 2),
        ];
        foreach (var (biome, depth) in locations)
        {
            foreach (bool night in new[] { false, true })
            {
                var pool = Pool(biome, night, depth, new SpawnProgression());
                foreach (var entry in pool.Entries)
                {
                    AssertBool(HardmodeOnly.Contains(entry.EntityId))
                        .OverrideFailureMessage($"{entry.EntityId} (Hardmode-only) leaked into pre-HM {biome} depth {depth} night={night}")
                        .IsFalse();
                }
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HardmodeGatesWolvesSlimesAndUnderworldMechEnemies()
    {
        ModLoader.Initialize();
        AssertBool(Ids("Snow", true, 0, new SpawnProgression()).Contains("Wolf")).IsFalse();
        AssertBool(Ids("Snow", true, 0, new SpawnProgression(Hardmode: true)).Contains("Wolf")).IsTrue();
        AssertBool(Ids("Snow", false, 2, new SpawnProgression(Hardmode: true)).Contains("ArmoredViking")).IsTrue();
        AssertBool(Ids("Snow", false, 2, new SpawnProgression()).Contains("ArmoredViking")).IsFalse();
        AssertBool(Ids("Forest", false, 2, new SpawnProgression()).Contains("RockGolem")).IsFalse();

        var preMech = Ids("Underworld", false, 3, new SpawnProgression(Hardmode: true));
        AssertBool(preMech.Contains("Lavabat")).IsFalse();
        AssertBool(preMech.Contains("RedDevil")).IsFalse();
        var postMech = Ids("Underworld", false, 3, new SpawnProgression(Hardmode: true, AnyMech: true));
        AssertBool(postMech.Contains("Lavabat")).IsTrue();
        AssertBool(postMech.Contains("RedDevil")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DungeonIsLocationGatedAndHardmodeDungeonWaitsForPlantera()
    {
        ModLoader.Initialize();
        // Dungeon enemies never appear in generic Underground/Cavern pools.
        foreach (string biome in new[] { "Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow" })
            foreach (int depth in new[] { 1, 2 })
                foreach (bool night in new[] { false, true })
                    foreach (var progression in new[]
                             {
                                 new SpawnProgression(),
                                 new SpawnProgression(Hardmode: true),
                                 new SpawnProgression(Hardmode: true, PostPlantera: true),
                             })
                    {
                        var ids = Ids(biome, night, depth, progression);
                        foreach (string dungeonEnemy in DungeonOnly)
                            AssertBool(ids.Contains(dungeonEnemy))
                                .OverrideFailureMessage($"{dungeonEnemy} leaked into {biome} depth {depth} night={night}")
                                .IsFalse();
                    }

        var preHard = Ids("Dungeon", false, 2, new SpawnProgression());
        AssertBool(preHard.Contains("CursedSkull")).IsTrue();
        AssertBool(preHard.Contains("AngryBones")).IsTrue();

        var earlyHard = Ids("Dungeon", false, 2, new SpawnProgression(Hardmode: true));
        AssertBool(earlyHard.Contains("CursedSkull")).IsTrue();
        foreach (string post in PostPlanteraDungeonOnly)
            AssertBool(earlyHard.Contains(post))
                .OverrideFailureMessage($"{post} spawned in Dungeon before Plantera")
                .IsFalse();

        var postPlantera = Ids("Dungeon", false, 2, new SpawnProgression(Hardmode: true, PostPlantera: true));
        foreach (string post in PostPlanteraDungeonOnly)
            AssertBool(postPlantera.Contains(post))
                .OverrideFailureMessage($"{post} missing from post-Plantera Dungeon roster")
                .IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EventAndHelperNpcsNeverEnterNaturalPools()
    {
        ModLoader.Initialize();
        foreach (var pair in ModLoader.Content.SpawnPools)
        {
            // Garveyard/Graveyard pool names etc all natural keys; check every registered static pool.
            foreach (var entry in pair.Value.Entries)
                AssertBool(EventOrHelperOnly.Contains(entry.EntityId))
                    .OverrideFailureMessage($"{entry.EntityId} must not be a natural spawn ({pair.Key})")
                    .IsFalse();
        }
    }

    private static string[] Ids(string biome, bool night, int depth, SpawnProgression progression) =>
        Pool(biome, night, depth, progression).Entries.Select(e => e.EntityId).ToArray();
}
