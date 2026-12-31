using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

public sealed record BossDefinition(
    string TypeId,
    string SpriteName,
    int SpriteFrames,
    float PixelWorldSize,
    float ColliderRadius,
    bool IsFlying,
    int BaseHealth,
    int Defense,
    int ContactDamage,
    float MoveSpeed,
    float ExpertLifeTweak,
    float MasterLifeTweak,
    float ExpertDamageTweak,
    int BossHeadIndex,
    BossPhase[] Phases,
    string BagItem,
    string RelicItem,
    string PetItem
);

/// <summary>
/// Vanilla Terraria 1.4.6.2 boss definitions (Classic stats from NPC.SetDefaults), summon/bag
/// mappings, Expert/Master scaling, and treasure-bag rewards from Player.OpenBossBag.
/// </summary>
public static class BossCatalog
{
    public static bool IsExpertOrHigher(string? difficulty) =>
        difficulty is "Expert" or "Master" or "Legendary";

    public static bool IsMasterOrHigher(string? difficulty) =>
        difficulty is "Master" or "Legendary";

    public static float ClassicDamageMultiplier(string? difficulty) => difficulty switch
    {
        "Expert" => 2f,
        "Master" or "Legendary" => 3f,
        "Journey" => 0.5f,
        _ => 1f,
    };

    private static readonly Dictionary<string, BossDefinition> Defs = new()
    {
        // Existing bosses: vanilla Classic SetDefaults stats + Expert/Master tweaks.
        ["EyeOfCthulhu"] = new BossDefinition(
            "EyeOfCthulhu", "NPC_4", 6, 0.04f, 2.4f, true,
            BaseHealth: 2800, Defense: 12, ContactDamage: 15, MoveSpeed: 5.5f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 0,
            Phases:
            [
                new BossPhase("Phase 1 - Watching", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Enraged", 0.5f, 1.5f, 2),
            ],
            BagItem: "EyeOfCthulhuBossBag", RelicItem: "EyeofCthulhuMasterTrophy", PetItem: "EyeOfCthulhuPetItem"),

        ["KingSlime"] = new BossDefinition(
            "KingSlime", "NPC_50", 6, 0.04f, 2.4f, false,
            BaseHealth: 2000, Defense: 10, ContactDamage: 40, MoveSpeed: 4.0f,
            ExpertLifeTweak: 0.7f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.8f,
            BossHeadIndex: 7,
            Phases:
            [
                new BossPhase("Phase 1 - Royal Hop", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Shrinking Fury", 0.5f, 1.35f, 1),
            ],
            BagItem: "KingSlimeBossBag", RelicItem: "KingSlimeMasterTrophy", PetItem: "KingSlimePetItem"),

        // Vanilla Eater of Worlds: 65 body segments + head + tail in Classic (67 total,
        // 67 * 150 = 10,050 total HP); Expert/Master spawn 70 body segments (72 total).
        // Main entity tracks the head (150 HP / 2 defense / 22 contact).
        ["EaterOfWorlds"] = new BossDefinition(
            "EaterOfWorlds", "NPC_13", 1, 0.044f, 1.4f, true,
            BaseHealth: 10050, Defense: 2, ContactDamage: 22, MoveSpeed: 6.5f,
            ExpertLifeTweak: 0.7f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.1f,
            BossHeadIndex: 2,
            Phases:
            [
                new BossPhase("Phase 1 - Burrowing Swarm", 1.0f, 1.0f, 1),
            ],
            BagItem: "EaterOfWorldsBossBag", RelicItem: "EaterofWorldsMasterTrophy", PetItem: "EaterOfWorldsPetItem"),

        ["Skeletron"] = new BossDefinition(
            "Skeletron", "NPC_35", 2, 0.04f, 2.2f, true,
            BaseHealth: 4400, Defense: 10, ContactDamage: 32, MoveSpeed: 6.2f,
            ExpertLifeTweak: 1.0f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.1f,
            BossHeadIndex: 19,
            Phases:
            [
                new BossPhase("Phase 1 - Cursed Hands", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Spinning Skull", 0.5f, 1.45f, 2),
            ],
            BagItem: "SkeletronBossBag", RelicItem: "SkeletronMasterTrophy", PetItem: "SkeletronPetItem"),

        ["WallOfFlesh"] = new BossDefinition(
            "WallOfFlesh", "NPC_113", 2, 0.04f, 2.2f, true,
            BaseHealth: 8000, Defense: 12, ContactDamage: 50, MoveSpeed: 4.5f,
            ExpertLifeTweak: 0.7f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.5f,
            BossHeadIndex: 22,
            Phases:
            [
                new BossPhase("Phase 1 - Advancing Wall", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Desperate Rush", 0.45f, 1.6f, 2),
            ],
            BagItem: "WallOfFleshBossBag", RelicItem: "WallofFleshMasterTrophy", PetItem: "WallOfFleshGoatMountItem"),

        ["MoonLord"] = new BossDefinition(
            "MoonLord", "NPC_398", 5, 0.04f, 2.4f, true,
            BaseHealth: 50000, Defense: 70, ContactDamage: 0, MoveSpeed: 6.8f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 8,
            Phases:
            [
                new BossPhase("Phase 1 - True Eyes of Cthulhu", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Moon Lord's Core Exposed", 0.0f, 1.0f, 1),
            ],
            BagItem: "MoonLordBossBag", RelicItem: "MoonLordMasterTrophy", PetItem: "MoonLordPetItem"),

        ["BrainOfCthulhu"] = new BossDefinition(
            "BrainOfCthulhu", "NPC_266", 8, 0.026f, 2.35f, true,
            BaseHealth: 1250, Defense: 14, ContactDamage: 30, MoveSpeed: 4.8f,
            ExpertLifeTweak: 0.85f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.9f,
            BossHeadIndex: 23,
            Phases:
            [
                new BossPhase("Phase 1 - Invulnerable Swarm", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Exposed Brain", 0.0f, 1.4f, 1),
            ],
            BagItem: "BrainOfCthulhuBossBag", RelicItem: "BrainofCthulhuMasterTrophy", PetItem: "BrainOfCthulhuPetItem"),

        ["QueenBee"] = new BossDefinition(
            "QueenBee", "NPC_222", 12, 0.027f, 2.15f, true,
            BaseHealth: 3400, Defense: 8, ContactDamage: 30, MoveSpeed: 5.2f,
            ExpertLifeTweak: 0.7f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.9f,
            BossHeadIndex: 14,
            Phases:
            [
                new BossPhase("Phase 1 - Hive Guardian", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Enraged Swarm", 0.5f, 1.35f, 1),
            ],
            BagItem: "QueenBeeBossBag", RelicItem: "QueenBeeMasterTrophy", PetItem: "QueenBeePetItem"),

        // Dungeon Guardian (NPC 68): vanilla SetDefaults has 9999 HP / 9999 defense /
        // 9999 contact damage, no SetDefaults difficulty tweaks (life and damage still
        // follow the universal Expert x2 / Master x3 enemy multipliers; AI state 2 pins
        // contact damage at 9999 as a one-hit kill). No treasure bag/relic/pet; drops
        // Bone Key (Item 1169) unconditionally via ItemDropDatabase.RegisterToNPC(68).
        ["DungeonGuardian"] = new BossDefinition(
            "DungeonGuardian", "NPC_68", 1, 0.04f, 2.6f, true,
            BaseHealth: 9999, Defense: 9999, ContactDamage: 9999, MoveSpeed: 15.0f,
            ExpertLifeTweak: 1.0f, MasterLifeTweak: 1.0f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 19,
            Phases:
            [
                new BossPhase("Dungeon Guardian", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        ["Retinazer"] = new BossDefinition(
            "Retinazer", "NPC_125", 6, 0.030f, 1.9f, true,
            BaseHealth: 20000, Defense: 10, ContactDamage: 45, MoveSpeed: 5.3f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.85f,
            BossHeadIndex: 15,
            Phases:
            [
                new BossPhase("Phase 1 - Laser Eye", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Overdrive", 0.4f, 1.3f, 1),
            ],
            BagItem: "TwinsBossBag", RelicItem: "TwinsMasterTrophy", PetItem: "TwinsPetItem"),

        ["Spazmatism"] = new BossDefinition(
            "Spazmatism", "NPC_126", 6, 0.030f, 1.9f, true,
            BaseHealth: 23000, Defense: 10, ContactDamage: 50, MoveSpeed: 5.5f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.85f,
            BossHeadIndex: 20,
            Phases:
            [
                new BossPhase("Phase 1 - Cursed Flame", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Cursed Inferno", 0.4f, 1.35f, 1),
            ],
            BagItem: "TwinsBossBag", RelicItem: "TwinsMasterTrophy", PetItem: "TwinsPetItem"),

        ["TheDestroyer"] = new BossDefinition(
            "TheDestroyer", "NPC_134", 1, 0.030f, 1.9f, true,
            BaseHealth: 80000, Defense: 0, ContactDamage: 70, MoveSpeed: 7.5f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 2.0f,
            BossHeadIndex: 25,
            Phases:
            [
                new BossPhase("Phase 1 - Mechanical Worm", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Laser Barrage", 0.5f, 1.25f, 1),
            ],
            BagItem: "DestroyerBossBag", RelicItem: "DestroyerMasterTrophy", PetItem: "DestroyerPetItem"),

        ["SkeletronPrime"] = new BossDefinition(
            "SkeletronPrime", "NPC_127", 6, 0.030f, 2.0f, true,
            BaseHealth: 28000, Defense: 24, ContactDamage: 47, MoveSpeed: 5.6f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.85f,
            BossHeadIndex: 18,
            Phases:
            [
                new BossPhase("Phase 1 - Four Arms", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Enraged Skull", 0.5f, 1.3f, 1),
            ],
            BagItem: "SkeletronPrimeBossBag", RelicItem: "SkeletronPrimeMasterTrophy", PetItem: "SkeletronPrimePetItem"),

        ["Plantera"] = new BossDefinition(
            "Plantera", "NPC_262", 8, 0.030f, 2.2f, true,
            BaseHealth: 30000, Defense: 14, ContactDamage: 50, MoveSpeed: 5.0f,
            ExpertLifeTweak: 0.7f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.15f,
            BossHeadIndex: 11,
            Phases:
            [
                new BossPhase("Phase 1 - Blooming Guardian", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Furious Bloom", 0.5f, 1.45f, 1),
            ],
            BagItem: "PlanteraBossBag", RelicItem: "PlanteraMasterTrophy", PetItem: "PlanteraPetItem"),

        ["Golem"] = new BossDefinition(
            "Golem", "NPC_245", 7, 0.026f, 2.6f, false,
            BaseHealth: 15000, Defense: 26, ContactDamage: 72, MoveSpeed: 3.6f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.8f,
            BossHeadIndex: 5,
            Phases:
            [
                new BossPhase("Phase 1 - Stone Idol", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Detached Head", 0.5f, 1.35f, 1),
            ],
            BagItem: "GolemBossBag", RelicItem: "GolemMasterTrophy", PetItem: "GolemPetItem"),

        ["LunaticCultist"] = new BossDefinition(
            "LunaticCultist", "NPC_439", 16, 0.034f, 1.5f, true,
            BaseHealth: 32000, Defense: 42, ContactDamage: 50, MoveSpeed: 5.0f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 24,
            Phases:
            [
                new BossPhase("Phase 1 - Arcane Ritual", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Phantasmal Magic", 0.5f, 1.35f, 1),
            ],
            BagItem: "CultistBossBag", RelicItem: "LunaticCultistMasterTrophy", PetItem: "LunaticCultistPetItem"),

        // Duke Fishron (NPC 370): Classic 60,000 HP / 50 defense / 100 contact damage.
        // Expert life x0.65, Master life x0.85 (of x3), Expert damage x0.70 (2x / 3x mode scaling).
        ["DukeFishron"] = new BossDefinition(
            "DukeFishron", "NPC_370", 8, 0.032f, 2.8f, true,
            BaseHealth: 60000, Defense: 50, ContactDamage: 100, MoveSpeed: 7.5f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.70f,
            BossHeadIndex: 4,
            Phases:
            [
                new BossPhase("Phase 1 - Ocean Terror", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Tempest", 0.5f, 1.0f, 1),
                new BossPhase("Phase 3 - Enraged", 0.15f, 1.0f, 1),
            ],
            BagItem: "FishronBossBag", RelicItem: "DukeFishronMasterTrophy", PetItem: "DukeFishronPetItem"),

        // Betsy (NPC 551, Old One's Army Tier 3): Classic 50,000 HP / 38 defense / 80 contact.
        // Expert life x0.75, damage x0.65; Master life x0.75*x0.85, damage x0.65
        // (ScaleStats_ByDifficulty_Tweaks type 551: num2=0.75, num=0.65, num3*=0.85).
        ["Betsy"] = new BossDefinition(
            "Betsy", "NPC_551", 11, 0.022f, 2.5f, true,
            BaseHealth: 50000, Defense: 38, ContactDamage: 80, MoveSpeed: 14f,
            ExpertLifeTweak: 0.75f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.65f,
            BossHeadIndex: 34,
            Phases:
            [
                new BossPhase("Old One's Army - Betsy", 1.0f, 1.0f, 1),
            ],
            BagItem: "BossBagBetsy", RelicItem: "BetsyMasterTrophy", PetItem: "DD2BetsyPetItem"),

        // Old One's Army Tier 1 Dark Mage (NPC 564): Classic 800 HP / 18 defense / 40 contact.
        ["DarkMage"] = new BossDefinition(
            "DarkMage", "NPC_564", 45, 0.028f, 1.1f, true,
            BaseHealth: 800, Defense: 18, ContactDamage: 40, MoveSpeed: 4f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 32,
            Phases:
            [
                new BossPhase("Old One's Army - Dark Mage", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        // Old One's Army Tier 3 Dark Mage (NPC 565): Classic 4,000 HP / 38 defense / 90 contact.
        ["DarkMageT3"] = new BossDefinition(
            "DarkMageT3", "NPC_565", 45, 0.028f, 1.1f, true,
            BaseHealth: 4000, Defense: 38, ContactDamage: 90, MoveSpeed: 4.4f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 32,
            Phases:
            [
                new BossPhase("Old One's Army - Dark Mage T3", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        // Old One's Army Tier 2 Ogre (NPC 576): Classic 5,000 HP / 34 defense / 70 contact.
        ["Ogre"] = new BossDefinition(
            "Ogre", "NPC_576", 50, 0.026f, 2.0f, true,
            BaseHealth: 5000, Defense: 34, ContactDamage: 70, MoveSpeed: 3.2f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 33,
            Phases:
            [
                new BossPhase("Old One's Army - Ogre", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        // Old One's Army Tier 3 Ogre (NPC 577): Classic 13,000 HP / 40 defense / 90 contact.
        ["OgreT3"] = new BossDefinition(
            "OgreT3", "NPC_577", 50, 0.026f, 2.0f, true,
            BaseHealth: 13000, Defense: 40, ContactDamage: 90, MoveSpeed: 3.4f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 33,
            Phases:
            [
                new BossPhase("Old One's Army - Ogre T3", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        // Pumpkin Moon / Frost Moon event bosses (NPC 325/327/344/345/346).
        // Invasion-group bosses use Expert life x0.65, Master x0.65*x0.85, damage x0.75.
        ["MourningWood"] = new BossDefinition(
            "MourningWood", "NPC_325", 10, 0.03125f, 2.2f, false,
            BaseHealth: 14000, Defense: 34, ContactDamage: 120, MoveSpeed: 4.8f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 10,
            Phases:
            [
                new BossPhase("Pumpkin Moon - Mourning Wood", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "MourningWoodMasterTrophy", PetItem: ""),

        ["Pumpking"] = new BossDefinition(
            "Pumpking", "NPC_327", 12, 0.03125f, 1.8f, true,
            BaseHealth: 26000, Defense: 40, ContactDamage: 50, MoveSpeed: 6.0f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 13,
            Phases:
            [
                new BossPhase("Pumpkin Moon - Pumpking", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "PumpkingMasterTrophy", PetItem: "PumpkingPetItem"),

        ["Everscream"] = new BossDefinition(
            "Everscream", "NPC_344", 10, 0.03125f, 2.3f, false,
            BaseHealth: 13000, Defense: 38, ContactDamage: 110, MoveSpeed: 4.8f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 3,
            Phases:
            [
                new BossPhase("Frost Moon - Everscream", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "EverscreamMasterTrophy", PetItem: "EverscreamPetItem"),

        ["IceQueen"] = new BossDefinition(
            "IceQueen", "NPC_345", 6, 0.03125f, 2.0f, true,
            BaseHealth: 34000, Defense: 38, ContactDamage: 120, MoveSpeed: 6.5f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 6,
            Phases:
            [
                new BossPhase("Frost Moon - Ice Queen", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "IceQueenMasterTrophy", PetItem: "IceQueenPetItem"),

        ["SantaNK1"] = new BossDefinition(
            "SantaNK1", "NPC_346", 9, 0.03125f, 2.0f, false,
            BaseHealth: 18000, Defense: 56, ContactDamage: 120, MoveSpeed: 3.8f,
            ExpertLifeTweak: 0.65f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 0.75f,
            BossHeadIndex: 17,
            Phases:
            [
                new BossPhase("Frost Moon - Santa-NK1", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "SantankMasterTrophy", PetItem: "SantankMountItem"),

        // Martian Saucer (NPC 395 core + NPC 392 body + 2x NPC 393 turrets + 2x NPC 394
        // cannons): Classic core 10,000 HP / 0 defense / 80 contact damage. Source
        // ScaleStats_ByDifficulty_Tweaks gives type 393/394/395 life tweak 0.85 for Expert
        // and Master tweak 1.0, with no damage tweak.
        ["MartianSaucer"] = new BossDefinition(
            "MartianSaucer", "NPC_392", 4, 0.03125f, 2.35f, true,
            BaseHealth: 10000, Defense: 0, ContactDamage: 80, MoveSpeed: 6.0f,
            ExpertLifeTweak: 0.85f, MasterLifeTweak: 1.0f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 9,
            Phases:
            [
                new BossPhase("Martian Saucer", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "UFOMasterTrophy", PetItem: "MartianPetItem"),

        // Flying Dutchman (NPC 491 PirateShip + 4x NPC 492 PirateShipCannon): hull 50 HP /
        // 100 defense / 0 contact damage and invulnerable; no difficulty scaling because
        // NPC damage is 0. Its four cannons are the real targets. No boss health bar.
        ["PirateShip"] = new BossDefinition(
            "PirateShip", "NPC_491", 1, 0.03125f, 2.5f, true,
            BaseHealth: 50, Defense: 100, ContactDamage: 0, MoveSpeed: 6.0f,
            ExpertLifeTweak: 1.0f, MasterLifeTweak: 1.0f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: -1,
            Phases:
            [
                new BossPhase("Flying Dutchman", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "FlyingDutchmanMasterTrophy", PetItem: "PirateShipMountItem"),

        // Deerclops (NPC 668): Classic 7,000 HP / 10 defense / 20 contact damage.
        // Expert life x0.85, Master life x0.85 (ScaleStats_ByDifficulty_Tweaks); no damage tweak.
        ["Deerclops"] = new BossDefinition(
            "Deerclops", "NPC_668", 25, 0.023f, 2.0f, true,
            BaseHealth: 7000, Defense: 10, ContactDamage: 20, MoveSpeed: 5.2f,
            ExpertLifeTweak: 0.85f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 39,
            Phases:
            [
                new BossPhase("Phase 1 - Snow Terror", 1.0f, 1.0f, 1),
            ],
            BagItem: "DeerclopsBossBag", RelicItem: "DeerclopsMasterTrophy", PetItem: "DeerclopsPetItem"),

        // Queen Slime (NPC 657): Classic 18,000 HP / 26 defense / 60 contact damage.
        // Expert life x0.80, Master life x0.85 (ScaleStats_ByDifficulty_Tweaks); no damage tweak.
        ["QueenSlime"] = new BossDefinition(
            "QueenSlime", "NPC_657", 24, 0.022f, 2.4f, true,
            BaseHealth: 18000, Defense: 26, ContactDamage: 60, MoveSpeed: 5.0f,
            ExpertLifeTweak: 0.80f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 38,
            Phases:
            [
                new BossPhase("Phase 1 - Gelatinous Crown", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Winged Queen", 0.5f, 1.0f, 1),
            ],
            BagItem: "QueenSlimeBossBag", RelicItem: "QueenSlimeMasterTrophy", PetItem: "QueenSlimePetItem"),

        // Empress of Light (NPC 636): Classic 70,000 HP / 50 defense / 80 contact damage.
        // Expert life x0.70, Master x0.85 (1.4.6.2 ScaleStats_ByDifficulty_Tweaks); no damage tweak.
        ["EmpressOfLight"] = new BossDefinition(
            "EmpressOfLight", "NPC_636", 2, 0.030f, 2.2f, true,
            BaseHealth: 70000, Defense: 50, ContactDamage: 80, MoveSpeed: 6.5f,
            ExpertLifeTweak: 0.70f, MasterLifeTweak: 0.85f, ExpertDamageTweak: 1.0f,
            BossHeadIndex: 37,
            Phases:
            [
                new BossPhase("Phase 1 - Hallowed Radiance", 1.0f, 1.0f, 1),
                new BossPhase("Phase 2 - Prismatic Fury", 0.5f, 1.0f, 1),
            ],
            BagItem: "FairyQueenBossBag", RelicItem: "FairyQueenMasterTrophy", PetItem: "FairyQueenPetItem"),

        // Vanilla 1.4.6.2 Celestial Pillars (NPC 517/422/507/493): 20,000 HP, 20 defense,
        // 0 contact damage, no Expert/Master stat tweaks, protected by a 100-point shield.
        ["SolarPillar"] = new BossDefinition(
            "SolarPillar", "NPC_517", 1, 0.030f, 2.4f, true,
            BaseHealth: 20000, Defense: 20, ContactDamage: 0, MoveSpeed: 0f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 27,
            Phases:
            [
                new BossPhase("Celestial Shield", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        ["VortexPillar"] = new BossDefinition(
            "VortexPillar", "NPC_422", 1, 0.030f, 2.4f, true,
            BaseHealth: 20000, Defense: 20, ContactDamage: 0, MoveSpeed: 0f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 28,
            Phases:
            [
                new BossPhase("Celestial Shield", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        ["NebulaPillar"] = new BossDefinition(
            "NebulaPillar", "NPC_507", 1, 0.030f, 2.4f, true,
            BaseHealth: 20000, Defense: 20, ContactDamage: 0, MoveSpeed: 0f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 29,
            Phases:
            [
                new BossPhase("Celestial Shield", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),

        ["StardustPillar"] = new BossDefinition(
            "StardustPillar", "NPC_493", 1, 0.030f, 2.4f, true,
            BaseHealth: 20000, Defense: 20, ContactDamage: 0, MoveSpeed: 0f,
            ExpertLifeTweak: 1f, MasterLifeTweak: 1f, ExpertDamageTweak: 1f,
            BossHeadIndex: 30,
            Phases:
            [
                new BossPhase("Celestial Shield", 1.0f, 1.0f, 1),
            ],
            BagItem: "", RelicItem: "", PetItem: ""),
    };

    public const int CelestialShieldMax = 100;

    public static readonly string[] CelestialPillarTypes =
    [
        "SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar",
    ];

    public static readonly string[] MoonLordWeaponPool =
    [
        "Meowmere", "Terrarian", "StarWrath", "SDMG", "Celeb2",
        "LastPrism", "LunarFlareBook", "RainbowCrystalStaff", "MoonlordTurretStaff", "MoonLordWhip",
    ];

    public static bool IsCelestialPillar(string? typeId) =>
        typeId is "SolarPillar" or "VortexPillar" or "NebulaPillar" or "StardustPillar";

    public static string PillarFragmentItem(string typeId) => typeId switch
    {
        "SolarPillar" => "FragmentSolar",
        "VortexPillar" => "FragmentVortex",
        "NebulaPillar" => "FragmentNebula",
        "StardustPillar" => "FragmentStardust",
        _ => string.Empty,
    };

    public static string PillarEnemyType(string typeId) =>
        LunarEnemyCatalog.PrimaryType(typeId);

    public static string? PillarForEnemyType(string enemyTypeId) =>
        LunarEnemyCatalog.PillarFor(enemyTypeId);

    public sealed record BagInfo(string BagItem, string RelicItem, string PetItem);

    private static readonly Dictionary<string, BagInfo> BossBags = new()
    {
        ["KingSlime"] = new("KingSlimeBossBag", "KingSlimeMasterTrophy", "KingSlimePetItem"),
        ["EyeOfCthulhu"] = new("EyeOfCthulhuBossBag", "EyeofCthulhuMasterTrophy", "EyeOfCthulhuPetItem"),
        ["EaterOfWorlds"] = new("EaterOfWorldsBossBag", "EaterofWorldsMasterTrophy", "EaterOfWorldsPetItem"),
        ["BrainOfCthulhu"] = new("BrainOfCthulhuBossBag", "BrainofCthulhuMasterTrophy", "BrainOfCthulhuPetItem"),
        ["QueenBee"] = new("QueenBeeBossBag", "QueenBeeMasterTrophy", "QueenBeePetItem"),
        ["Skeletron"] = new("SkeletronBossBag", "SkeletronMasterTrophy", "SkeletronPetItem"),
        ["WallOfFlesh"] = new("WallOfFleshBossBag", "WallofFleshMasterTrophy", "WallOfFleshGoatMountItem"),
        ["Retinazer"] = new("TwinsBossBag", "TwinsMasterTrophy", "TwinsPetItem"),
        ["Spazmatism"] = new("TwinsBossBag", "TwinsMasterTrophy", "TwinsPetItem"),
        ["TheDestroyer"] = new("DestroyerBossBag", "DestroyerMasterTrophy", "DestroyerPetItem"),
        ["SkeletronPrime"] = new("SkeletronPrimeBossBag", "SkeletronPrimeMasterTrophy", "SkeletronPrimePetItem"),
        ["Plantera"] = new("PlanteraBossBag", "PlanteraMasterTrophy", "PlanteraPetItem"),
        ["Golem"] = new("GolemBossBag", "GolemMasterTrophy", "GolemPetItem"),
        ["LunaticCultist"] = new("CultistBossBag", "LunaticCultistMasterTrophy", "LunaticCultistPetItem"),
        ["MoonLord"] = new("MoonLordBossBag", "MoonLordMasterTrophy", "MoonLordPetItem"),
        ["DukeFishron"] = new("FishronBossBag", "DukeFishronMasterTrophy", "DukeFishronPetItem"),
        ["EmpressOfLight"] = new("FairyQueenBossBag", "FairyQueenMasterTrophy", "FairyQueenPetItem"),
        ["QueenSlime"] = new("QueenSlimeBossBag", "QueenSlimeMasterTrophy", "QueenSlimePetItem"),
        ["Deerclops"] = new("DeerclopsBossBag", "DeerclopsMasterTrophy", "DeerclopsPetItem"),
        ["Betsy"] = new("BossBagBetsy", "BetsyMasterTrophy", "DD2BetsyPetItem"),
    };

    private static readonly Dictionary<string, string> SummonItems = new()
    {
        ["BloodySpine"] = "BrainOfCthulhu",
        ["Abeemination"] = "QueenBee",
        ["MechanicalEye"] = "TheTwins",
        ["MechanicalWorm"] = "TheDestroyer",
        ["MechanicalSkull"] = "SkeletronPrime",
        ["PlanterasBulb"] = "Plantera",
        ["LihzahrdPowerCell"] = "Golem",
        ["SuspiciousLookingEye"] = "EyeOfCthulhu",
        ["SlimeCrown"] = "KingSlime",
        ["WormFood"] = "EaterOfWorlds",
        ["ClothierVoodooDoll"] = "Skeletron",
        ["GuideVoodooDoll"] = "WallOfFlesh",
        ["CelestialSigil"] = "MoonLord",
        ["TruffleWorm"] = "DukeFishron",
        ["EmpressButterfly"] = "EmpressOfLight",
        ["QueenSlimeCrystal"] = "QueenSlime",
        ["DeerThing"] = "Deerclops",
        ["DD2ElderCrystal"] = "Betsy",
    };

    public static bool TryGet(string typeId, out BossDefinition def) => Defs.TryGetValue(typeId, out def!);

    public static BossDefinition? Get(string typeId) => Defs.GetValueOrDefault(typeId);

    public static string? BossForSummonItem(string itemId) => SummonItems.GetValueOrDefault(itemId);

    public static bool IsBossBag(string itemId)
    {
        foreach (var info in BossBags.Values)
            if (info.BagItem == itemId) return true;
        return false;
    }

    public static bool TryGetBagInfo(string bossTypeId, out BagInfo info) => BossBags.TryGetValue(bossTypeId, out info!);

    public static void ApplyDifficulty(Boss boss, string difficulty)
    {
        if (boss?.Health == null || !Defs.TryGetValue(boss.TypeId, out var def)) return;
        if (boss.TypeId == "PirateShip")
        {
            // NPC 491 has damage 0, so vanilla ScaleStats skips it entirely.
            boss.Health.MaxHealth = 50;
            boss.Health.CurrentHealth = 50;
            boss.ContactDamage = 0;
            boss.Health.Defense = 100;
            return;
        }
        float enemyLifeMult = 1f, enemyDamageMult = 1f;
        float tweakLife = 1f, tweakDamage = 1f;
        if (difficulty == "Master")
        {
            enemyLifeMult = 3f;
            enemyDamageMult = 3f;
            tweakLife = def.ExpertLifeTweak * def.MasterLifeTweak;
            tweakDamage = def.ExpertDamageTweak;
        }
        else if (difficulty == "Expert")
        {
            enemyLifeMult = 2f;
            enemyDamageMult = 2f;
            tweakLife = def.ExpertLifeTweak;
            tweakDamage = def.ExpertDamageTweak;
        }
        else if (difficulty == "Journey")
        {
            // Journey uses 0.5x life/damage before boss tweaks; Remap clamps tweaks to 1x there.
            enemyLifeMult = 0.5f;
            enemyDamageMult = 0.5f;
        }
        boss.Health.MaxHealth = Math.Max(1, (int)Math.Round(def.BaseHealth * enemyLifeMult * tweakLife));
        boss.Health.CurrentHealth = boss.Health.MaxHealth;
        boss.ContactDamage = def.ContactDamage <= 0
            ? 0
            : Math.Max(1, (int)Math.Round(def.ContactDamage * enemyDamageMult * tweakDamage));
        int defense = def.Defense;
        if (difficulty is "Expert" or "Master" or "Legendary")
        {
            if (boss.TypeId == "EaterOfWorlds") defense += 2;
            else if (boss.TypeId == "WallOfFlesh") defense += 6;
        }
        boss.Health.Defense = defense;
    }

    /// <summary>
    /// Vanilla Player.TryGettingDevArmor: 1/16 chance to grant one random developer set
    /// (21 sets). Hardmode treasure bags call this before their normal loot rolls.
    /// </summary>
    private static void TryGettingDevArmor(Player player)
    {
        if (GD.Randi() % 16 != 0) return;
        GrantDeveloperArmorSet(player, GD.RandRange(0, 20));
    }

    /// <summary>
    /// Grants all items of a developer set (setIndex 0..20) using the vanilla quantities
    /// (e.g. DevDye/LokisDye x4). Returns the number of item stacks granted.
    /// </summary>
    public static int GrantDeveloperArmorSet(Player player, int setIndex)
    {
        var set = DeveloperArmorCatalog.SetAt(setIndex);
        if (set == null || player == null) return 0;
        int granted = 0;
        foreach (string itemId in set.ItemIds)
        {
            if (!DeveloperArmorCatalog.TryGet(itemId, out var def) || def == null) continue;
            if (!ItemRegistry.Exists(def.ItemId)) continue;
            player.Inventory.AddItem(def.ItemId, def.Quantity);
            granted++;
        }
        return granted;
    }

    private static readonly string[] KingSlimeNinjaPieces = ["NinjaHood", "NinjaShirt", "NinjaPants"];

    public static string KingSlimeNinjaPiece(int index) =>
        KingSlimeNinjaPieces[((index % 3) + 3) % 3];

    public static int KingSlimeSecondNinjaIndex(int firstIndex, int offsetOneOrTwo) =>
        (((firstIndex % 3) + 3) % 3 + (offsetOneOrTwo == 2 ? 2 : 1)) % 3;

    public static bool OpenBossBag(string itemId, Player player)
    {
        void GiveCount(string id, int count)
        {
            if (ItemRegistry.Exists(id)) player.Inventory.AddItem(id, count);
        }
        void Give(string id, int min, int max) => GiveCount(id, GD.RandRange(min, max));
        void GiveOne(string id) => GiveCount(id, 1);
        void Chance(int oneIn, string id) { if (GD.Randi() % (uint)oneIn == 0) GiveOne(id); }
        bool master = BossCatalog.IsMasterOrHigher(player.MainScene?.WorldDifficulty);
        switch (itemId)
        {
            case "KingSlimeBossBag":
                if (GD.Randi() % 2 == 0) GiveOne("SlimySaddle");
                if (GD.Randi() % 7 == 0) GiveOne("KingSlimeMask");
                // Vanilla OpenBossBag case 3318: two distinct Ninja pieces among 256..258.
                int ninjaFirst = GD.RandRange(0, 2);
                GiveOne(KingSlimeNinjaPiece(ninjaFirst));
                GiveOne(KingSlimeNinjaPiece(KingSlimeSecondNinjaIndex(ninjaFirst, GD.RandRange(1, 2))));
                if (GD.Randi() % 2 == 0) GiveOne("SlimeGun"); else GiveOne("SlimeHook");
                GiveOne("Solidifier");
                if (GD.Randi() % 30 == 0) GiveOne("SlimeStaff");
                GiveOne("RoyalGel");
                break;
            case "EyeOfCthulhuBossBag":
                // Vanilla Player.OpenBossBag case 3319: no coins, potions or wooden arrows.
                Chance(7, "EyeMask"); Chance(30, "Binoculars");
                if (BiomeDetector.WorldEvil == "Crimson")
                {
                    GiveCount("CrimtaneOre", GD.RandRange(10, 30) + GD.RandRange(10, 30) + GD.RandRange(10, 30));
                    Give("CrimsonSeeds", 1, 3);
                }
                else
                {
                    GiveCount("DemoniteOre", GD.RandRange(10, 30) + GD.RandRange(10, 30) + GD.RandRange(10, 30));
                    Give("CorruptSeeds", 1, 3);
                }
                Give("UnholyArrow", 20, 50);
                GiveOne("EoCShield");
                break;
            case "EaterOfWorldsBossBag":
                // Vanilla OpenBossBag case 3320: Master uses 110-135 ore / 30-50 scales.
                Give("DemoniteOre", master ? 110 : 80, master ? 135 : 110);
                Give("ShadowScale", master ? 30 : 20, master ? 50 : 40);
                Chance(20, "EatersBone"); Chance(7, "EaterMask"); GiveOne("WormScarf");
                break;
            case "BrainOfCthulhuBossBag":
                // Vanilla OpenBossBag case 3321: Master uses 110-135 ore / 30-50 tissue.
                Give("CrimtaneOre", master ? 110 : 80, master ? 135 : 110);
                Give("TissueSample", master ? 30 : 20, master ? 50 : 40);
                Chance(7, "BrainMask"); Chance(20, "BoneRattle"); GiveOne("BrainOfConfusion");
                break;
            case "QueenBeeBossBag":
                GiveOne(GD.Randi() % 3 == 0 ? "BeeGun" : (GD.Randi() % 2 == 0 ? "BeeKeeper" : "BeesKnees"));
                GiveOne("HiveBackpack"); GiveOne("HiveWand");
                Give("Beenade", 10, 30);
                Give("BeeWax", 17, 30);
                GiveOne(GD.Randi() % 3 == 0 ? "BeeHat" : (GD.Randi() % 2 == 0 ? "BeeShirt" : "BeePants"));
                Chance(3, "HoneyComb"); Chance(9, "Nectar"); Chance(9, "HoneyedGoggles"); Chance(9, "QueenOfBees");
                Chance(7, "BeeMask");
                break;
            case "SkeletronBossBag":
                // Vanilla OpenBossBag case 3323: BoneGlove + one mask/hand/book only.
                GiveOne("BoneGlove");
                string[] skeletonDrops = ["SkeletronMask", "SkeletronHand", "BookofSkulls"];
                GiveOne(skeletonDrops[GD.Randi() % skeletonDrops.Length]);
                break;
            case "WallOfFleshBossBag":
                // Vanilla OpenBossBag case 3324: no coins/souls in the bag.
                Chance(7, "FleshMask");
                GiveOne("Pwnhammer"); GiveOne("DemonHeart");
                string[] emblems = ["WarriorEmblem", "RangerEmblem", "SorcererEmblem", "SummonerEmblem"];
                GiveOne(emblems[GD.Randi() % emblems.Length]);
                string[] wofWeapons = ["BreakerBlade", "ClockworkAssaultRifle", "LaserRifle", "FireWhip"];
                GiveOne(wofWeapons[GD.Randi() % wofWeapons.Length]);
                break;
            case "DestroyerBossBag":
                TryGettingDevArmor(player);
                Give("SoulofMight", 25, 40); Give("HallowedBar", 20, 35); GiveOne("MechanicalWagonPiece");
                Chance(7, "DestroyerMask");
                break;
            case "TwinsBossBag":
                TryGettingDevArmor(player);
                Give("SoulofSight", 25, 40); Give("HallowedBar", 20, 35); GiveOne("MechanicalWheelPiece");
                Chance(7, "TwinMask");
                break;
            case "SkeletronPrimeBossBag":
                TryGettingDevArmor(player);
                Give("SoulofFright", 25, 40); Give("HallowedBar", 20, 35); GiveOne("MechanicalBatteryPiece");
                Chance(7, "SkeletronPrimeMask");
                break;
            case "PlanteraBossBag":
                // Vanilla OpenBossBag case 3328: one of 8 weapon/rules options, not a
                // 9-pool plus an extra GrenadeLauncher.
                TryGettingDevArmor(player);
                Chance(7, "PlanteraMask");
                GiveOne("TempleKey"); GiveOne("SporeSac");
                Chance(15, "Seedling"); Chance(20, "TheAxe"); Chance(2, "PygmyStaff"); Chance(10, "ThornHook");
                switch (GD.RandRange(0, 7))
                {
                    case 0:
                        GiveOne("GrenadeLauncher");
                        Give("RocketI", 50, 150);
                        break;
                    case 1: GiveOne("VenusMagnum"); break;
                    case 2: GiveOne("NettleBurst"); break;
                    case 3: GiveOne("LeafBlower"); break;
                    case 4: GiveOne("FlowerPow"); break;
                    case 5: GiveOne("WaspGun"); break;
                    case 6: GiveOne("Seedler"); break;
                    default: GiveOne("FlowerWhip"); break;
                }
                break;
            case "GolemBossBag":
                TryGettingDevArmor(player);
                GiveOne("ShinyStone");
                string[] golemWeapons = ["Stynger", "PossessedHatchet", "SunStone", "EyeoftheGolem", "HeatRay", "StaffofEarth", "GolemFist"];
                string golemPick = golemWeapons[GD.Randi() % golemWeapons.Length];
                GiveOne(golemPick);
                if (golemPick == "Stynger") Give("StyngerBolt", 60, 180);
                if (GD.Randi() % 3 == 0) GiveOne("Picksaw");
                Give("BeetleHusk", 18, 23);
                Chance(7, "GolemMask");
                // Vanilla Player.OpenBossBag case 3329: 1/6 Mobius Strip (6158).
                Chance(6, "MobiusStrip");
                break;
            case "CultistBossBag":
                // Vanilla OpenBossBag case 3331: dev armor and 1/7 BossMaskCultist only.
                TryGettingDevArmor(player);
                Chance(7, "BossMaskCultist");
                break;
            case "FishronBossBag":
                TryGettingDevArmor(player);
                GiveOne("ShrimpyTruffle");
                if (GD.Randi() % 7 == 0) GiveOne("DukeFishronMask");
                if (GD.Randi() % 10 == 0) GiveOne("FishronWings");
                string[] fishronBagWeapons = ["FlaironFlail", "Tsunami", "RazorbladeTyphoon", "TempestStaff", "EelWhip", "Kraken", "BubbleGun"];
                GiveOne(fishronBagWeapons[GD.RandRange(0, fishronBagWeapons.Length - 1)]);
                break;
            case "FairyQueenBossBag":
                TryGettingDevArmor(player);
                GiveOne("EmpressFlightBooster");
                Chance(7, "FairyQueenMask");
                Chance(10, "RainbowWings");
                Chance(20, "SparkleGuitar");
                if (GD.Randi() % 4 == 0) Give("HallowBossDye", 3, 3);
                Chance(20, "RainbowCursor");
                string[] empressBagWeapons = ["PiercingStarlight", "FairyQueenMagicItem", "FairyQueenRangedItem", "RainbowWhip"];
                GiveOne(empressBagWeapons[GD.RandRange(0, empressBagWeapons.Length - 1)]);
                break;
            case "BossBagBetsy":
                TryGettingDevArmor(player);
                if (GD.Randi() % 7 == 0) GiveOne("BossMaskBetsy");
                string[] betsyWeapons = ["DD2BetsyBow", "DD2SquireBetsySword", "ApprenticeStaffT3", "MonkStaffT3"];
                GiveOne(betsyWeapons[GD.RandRange(0, betsyWeapons.Length - 1)]);
                if (GD.Randi() % 4 == 0) GiveOne("BetsyWings");
                Give("DefenderMedal", 30, 50);
                break;
            case "DeerclopsBossBag":
                GiveOne("BoneHelm");
                Chance(7, "DeerclopsMask");
                Chance(14, "DizzyHat");
                Chance(3, "ChesterPetItem");
                Chance(3, "Eyebrella");
                Chance(3, "DontStarveShaderItem");
                string[] deerclopsWeapons = ["PewMaticHorn", "WeatherPain", "HoundiusShootius", "LucyTheAxe"];
                GiveOne(deerclopsWeapons[GD.RandRange(0, deerclopsWeapons.Length - 1)]);
                break;
            case "QueenSlimeBossBag":
                GiveOne("VolatileGelatin");
                Give("GelBalloon", 25, 75);
                Chance(7, "QueenSlimeMask");
                Chance(2, "QueenSlimeMountSaddle");
                Chance(3, "Smolstar");
                Chance(2, "QueenSlimeHook");
                string[] crystalNinjaPieces = ["CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings"];
                int firstPiece = GD.RandRange(0, 2);
                int secondPiece = GD.RandRange(0, 1);
                if (secondPiece >= firstPiece) secondPiece++;
                GiveOne(crystalNinjaPieces[firstPiece]);
                GiveOne(crystalNinjaPieces[secondPiece]);
                break;
            case "MoonLordBossBag":
                TryGettingDevArmor(player);
                if (GD.Randi() % 7 == 0) GiveOne("BossMaskMoonlord");
                if (GD.Randi() % 10 == 0) GiveOne("MeowmereMinecart");
                if (!player.Inventory.HasItem("PortalGun")) GiveOne("PortalGun");
                Give("LunarOre", 90, 110);
                GiveOne("GravityGlobe");
                GiveOne("SuspiciousLookingTentacle");
                GiveOne("LongRainbowTrailWings");
                var moonLordBagPool = new List<string>(MoonLordWeaponPool);
                for (int i = 0; i < 2; i++)
                {
                    int pick = GD.RandRange(0, moonLordBagPool.Count - 1);
                    string weaponId = moonLordBagPool[pick];
                    moonLordBagPool.RemoveAt(pick);
                    GiveOne(weaponId);
                }
                break;
            default:
                return false;
        }
        return true;
    }
}
