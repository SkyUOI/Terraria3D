using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Data registration for the remaining multi-segment worm/boss-part enemies,
/// The Hungry minions and Target Dummy. Health, defense, contact damage and
/// knockBackResist follow NPC.SetDefaults for 1.4.8.5; sprites use original
/// NPC_*.png frames. Live worm heads spawn and steer their full vanilla
/// body/tail chains through <see cref="Terraria3D.entities.enemies.WormChainCatalog"/>
/// and AI_006-style pursuit in Enemy.cs; The Hungry II and Phantasm Dragon body
/// entries remain dedicated Wall of Flesh / Cultist boss-part data.
/// </summary>
internal static class VanillaRemainingWormEnemies
{
    private static EntityType Enemy(
        string name, int health, int defense, int damage, float knockbackResistance,
        bool flying, float speed, float aggro, int maxCount, string[] biomes,
        int minDepth, int maxDepth) => new(
        DisplayName: name, Category: EntityCategory.Enemy, BaseHealth: health,
        Defense: defense, MoveSpeed: speed, KnockbackResistance: knockbackResistance,
        IsFlying: flying, ContactDamage: damage, AggroRange: aggro, SpawnBiomes: biomes,
        MinSpawnDepth: minDepth, MaxSpawnDepth: maxDepth, MaxSpawnCount: maxCount);

    private static readonly string[] SurfaceBiomes = ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"];
    private static readonly string[] CavernBiomes = ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"];

    public static void Register(TerrariaMod mod)
    {
        // Devourer (Corruption worm): 100 HP, 2/6/10 DEF, 31/16/13 DMG.
        mod.AddEntity("DevourerHead", Enemy("Devourer", 100, 2, 31, 0f, true, 2.8f, 24f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("DevourerBody", Enemy("Devourer", 100, 6, 16, 0f, true, 2.8f, 24f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("DevourerTail", Enemy("Devourer", 100, 10, 13, 0f, true, 2.8f, 24f, 1, ["Corruption"], 6, 400));

        // Giant Worm (surface/underground worm): 30 HP, 0/4/6 DEF, 8/4/4 DMG.
        mod.AddEntity("GiantWormHead", Enemy("Giant Worm", 30, 0, 8, 0f, true, 2.6f, 20f, 1, CavernBiomes, 0, 400));
        mod.AddEntity("GiantWormBody", Enemy("Giant Worm", 30, 4, 4, 0f, true, 2.6f, 20f, 1, CavernBiomes, 0, 400));
        mod.AddEntity("GiantWormTail", Enemy("Giant Worm", 30, 6, 4, 0f, true, 2.6f, 20f, 1, CavernBiomes, 0, 400));

        // Bone Serpent (Underworld worm): 300 HP, 12/18/18 DEF, 36/20/16 DMG.
        mod.AddEntity("BoneSerpentHead", Enemy("Bone Serpent", 300, 12, 36, 0f, true, 3.0f, 24f, 1, ["Underworld"], 400, 8400));
        mod.AddEntity("BoneSerpentBody", Enemy("Bone Serpent", 300, 18, 20, 0f, true, 3.0f, 24f, 1, ["Underworld"], 400, 8400));
        mod.AddEntity("BoneSerpentTail", Enemy("Bone Serpent", 300, 18, 16, 0f, true, 3.0f, 24f, 1, ["Underworld"], 400, 8400));

        // Wyvern (sky worm): 4000 HP, head 10 DEF 80 DMG, body/legs/tail 20 DEF 40 DMG.
        mod.AddEntity("WyvernHead", Enemy("Wyvern", 4000, 10, 80, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        mod.AddEntity("WyvernLegs", Enemy("Wyvern", 4000, 20, 40, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        mod.AddEntity("WyvernBody", Enemy("Wyvern", 4000, 20, 40, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        mod.AddEntity("WyvernBody2", Enemy("Wyvern", 4000, 20, 40, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        mod.AddEntity("WyvernBody3", Enemy("Wyvern", 4000, 20, 40, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));
        mod.AddEntity("WyvernTail", Enemy("Wyvern", 4000, 20, 40, 0f, true, 3.6f, 28f, 1, SurfaceBiomes, 0, 200));

        // Digger (hardmode Corruption worm): 200 HP, 10/20/30 DEF, 45/28/26 DMG.
        mod.AddEntity("DiggerHead", Enemy("Digger", 200, 10, 45, 0f, true, 3.0f, 26f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("DiggerBody", Enemy("Digger", 200, 20, 28, 0f, true, 3.0f, 26f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("DiggerTail", Enemy("Digger", 200, 30, 26, 0f, true, 3.0f, 26f, 1, ["Corruption"], 6, 400));

        // World Feeder / Seeker (hardmode Corruption worm): 500 HP, 36/40/44 DEF, 70/55/40 DMG.
        mod.AddEntity("SeekerHead", Enemy("World Feeder", 500, 36, 70, 0f, true, 3.2f, 28f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("SeekerBody", Enemy("World Feeder", 500, 40, 55, 0f, true, 3.2f, 28f, 1, ["Corruption"], 6, 400));
        mod.AddEntity("SeekerTail", Enemy("World Feeder", 500, 44, 40, 0f, true, 3.2f, 28f, 1, ["Corruption"], 6, 400));

        // The Hungry / The Hungry II (Wall of Flesh minions): 240 HP / 80 HP.
        mod.AddEntity("TheHungry", Enemy("The Hungry", 240, 10, 30, 1.1f, true, 3.0f, 24f, 2, ["Underworld"], 400, 8400));
        mod.AddEntity("TheHungryII", Enemy("The Hungry", 80, 6, 30, 0.8f, false, 2.6f, 24f, 2, ["Underworld"], 400, 8400));

        // Leech (Jungle worm): 60 HP, 2/6/10 DEF, 26/22/18 DMG.
        mod.AddEntity("LeechHead", Enemy("Leech", 60, 2, 26, 0f, true, 2.8f, 22f, 1, ["Jungle"], 6, 400));
        mod.AddEntity("LeechBody", Enemy("Leech", 60, 6, 22, 0f, true, 2.8f, 22f, 1, ["Jungle"], 6, 400));
        mod.AddEntity("LeechTail", Enemy("Leech", 60, 10, 18, 0f, true, 2.8f, 22f, 1, ["Jungle"], 6, 400));

        // Phantasm Dragon body parts (Lunatic Cultist summon): 10000 HP, 30 DEF, 50 DMG.
        mod.AddEntity("CultistDragonBody1", Enemy("Phantasm Dragon", 10000, 30, 50, 0f, true, 3.2f, 28f, 1, ["Dungeon"], 0, 200));
        mod.AddEntity("CultistDragonBody2", Enemy("Phantasm Dragon", 10000, 30, 50, 0f, true, 3.2f, 28f, 1, ["Dungeon"], 0, 200));
        mod.AddEntity("CultistDragonBody3", Enemy("Phantasm Dragon", 10000, 30, 50, 0f, true, 3.2f, 28f, 1, ["Dungeon"], 0, 200));
        mod.AddEntity("CultistDragonBody4", Enemy("Phantasm Dragon", 10000, 30, 50, 0f, true, 3.2f, 28f, 1, ["Dungeon"], 0, 200));

        // Target Dummy: 1000 HP, 0 DEF, 0 DMG, 11 frames.
        mod.AddEntity("TargetDummy", Enemy("Target Dummy", 1000, 0, 0, 0f, false, 0f, 0f, 1, CavernBiomes, 0, 400));

        // Dune Splicer (hardmode Underground Desert worm): 500 HP, 18/28/34 DEF, 58/54/50 DMG.
        mod.AddEntity("DuneSplicerHead", Enemy("Dune Splicer", 500, 18, 58, 0f, true, 3.2f, 28f, 1, ["Desert"], 6, 400));
        mod.AddEntity("DuneSplicerBody", Enemy("Dune Splicer", 500, 28, 54, 0f, true, 3.2f, 28f, 1, ["Desert"], 6, 400));
        mod.AddEntity("DuneSplicerTail", Enemy("Dune Splicer", 500, 34, 50, 0f, true, 3.2f, 28f, 1, ["Desert"], 6, 400));

        // Tomb Crawler (Underground Desert worm): 60 HP, 0/12/14 DEF, 18/7/7 DMG.
        mod.AddEntity("TombCrawlerHead", Enemy("Tomb Crawler", 60, 0, 18, 0f, true, 2.8f, 24f, 1, ["Desert"], 6, 400));
        mod.AddEntity("TombCrawlerBody", Enemy("Tomb Crawler", 60, 12, 7, 0f, true, 2.8f, 24f, 1, ["Desert"], 6, 400));
        mod.AddEntity("TombCrawlerTail", Enemy("Tomb Crawler", 60, 14, 7, 0f, true, 2.8f, 24f, 1, ["Desert"], 6, 400));
    }
}
