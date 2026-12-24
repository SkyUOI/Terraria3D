using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Hardmode biome, Underground/Cavern, Glowing Mushroom (approximated in cavern),
/// Hardmode Dungeon and Lihzahrd Temple enemy roster. Health, defense, contact
/// damage and knockback follow vanilla NPC.SetDefaults for 1.4.8.5; movement
/// speed and aggro range are 3D adaptations.
/// </summary>
internal static class VanillaHardmodeEnemies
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
        // Giant Tortoise: 470 HP, 30 DEF, 80 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("GiantTortoise", Enemy("Giant Tortoise", 470, 30, 80, 0.70f, false, 2.2f, 26f, 2, ["Jungle"], 6, 400));
        // Ice Tortoise: 400 HP, 28 DEF, 55 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("IceTortoise", Enemy("Ice Tortoise", 400, 28, 55, 0.70f, false, 2.2f, 26f, 2, ["Snow"], 6, 400));
        // Ice Golem: 4000 HP, 32 DEF, 60 DMG, knockBackResist -> 0.95 resistance.
        mod.AddEntity("IceGolem", Enemy("Ice Golem", 4000, 32, 60, 0.95f, false, 2.0f, 32f, 1, ["Snow"], 6, 400));
        // Ice Elemental: 200 HP, 20 DEF, 55 DMG, knockBackResist -> 0.40 resistance.
        mod.AddEntity("IceElemental", Enemy("Ice Elemental", 200, 20, 55, 0.40f, true, 2.8f, 26f, 3, ["Snow"], 6, 400));
        // Pixie: 150 HP, 20 DEF, 55 DMG, knockBackResist -> 0.40 resistance.
        mod.AddEntity("Pixie", Enemy("Pixie", 150, 20, 55, 0.40f, true, 3.6f, 24f, 3, ["Hallow"], 0, 200));
        // Chaos Elemental: 370 HP, 30 DEF, 40 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("ChaosElemental", Enemy("Chaos Elemental", 370, 30, 40, 0.60f, false, 3.2f, 26f, 2, ["Hallow"], 6, 400));
        // Enchanted Sword: 200 HP, 18 DEF, 80 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("EnchantedSword", Enemy("Enchanted Sword", 200, 18, 80, 0.60f, true, 3.4f, 24f, 2, ["Hallow"], 6, 400));
        // Illuminant Bat: 200 HP, 30 DEF, 75 DMG, knockBackResist -> 0.25 resistance.
        mod.AddEntity("IlluminantBat", Enemy("Illuminant Bat", 200, 30, 75, 0.25f, true, 4.2f, 24f, 3, ["Hallow"], 6, 400));
        // Illuminant Slime: 180 HP, 30 DEF, 70 DMG, knockBackResist -> 0.00 resistance.
        mod.AddEntity("IlluminantSlime", Enemy("Illuminant Slime", 180, 30, 70, 0.00f, false, 2.0f, 18f, 3, ["Hallow"], 6, 400));
        // Gastropod: 220 HP, 22 DEF, 60 DMG, knockBackResist -> 0.20 resistance.
        mod.AddEntity("Gastropod", Enemy("Gastropod", 220, 22, 60, 0.20f, true, 2.4f, 24f, 3, ["Hallow"], 6, 400));
        // Moth: 1000 HP, 28 DEF, 70 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("Moth", Enemy("Moth", 1000, 28, 70, 0.60f, true, 3.2f, 28f, 2, ["Jungle"], 0, 400));
        // Moss Hornet: 220 HP, 22 DEF, 70 DMG, knockBackResist -> 0.50 resistance.
        mod.AddEntity("MossHornet", Enemy("Moss Hornet", 220, 22, 70, 0.50f, true, 3.4f, 26f, 3, ["Jungle"], 6, 400));
        // Bee: 20 HP, 5 DEF, 20 DMG, knockBackResist -> 0.50 resistance.
        mod.AddEntity("Bee", Enemy("Bee", 20, 5, 20, 0.50f, true, 4.0f, 20f, 6, ["Jungle"], 6, 400));
        // Derpling: 300 HP, 26 DEF, 80 DMG, knockBackResist -> 0.50 resistance.
        mod.AddEntity("Derpling", Enemy("Derpling", 300, 26, 80, 0.50f, false, 3.0f, 26f, 3, ["Jungle"], 0, 400));
        // Jungle Creeper: 400 HP, 28 DEF, 100 DMG, knockBackResist -> 0.75 resistance.
        mod.AddEntity("JungleCreeper", Enemy("Jungle Creeper", 400, 28, 100, 0.75f, false, 2.6f, 26f, 3, ["Jungle"], 6, 400));
        // Mushi Ladybug: 220 HP, 16 DEF, 60 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("MushiLadybug", Enemy("Mushi Ladybug", 220, 16, 60, 0.70f, false, 2.4f, 22f, 3, CavernBiomes, 6, 400));
        // Anomura Fungus: 230 HP, 24 DEF, 38 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("AnomuraFungus", Enemy("Anomura Fungus", 230, 24, 38, 0.70f, false, 2.4f, 22f, 3, CavernBiomes, 6, 400));
        // Fungi Bulb: 90 HP, 4 DEF, 24 DMG, knockBackResist -> 1.00 resistance.
        mod.AddEntity("FungiBulb", Enemy("Fungi Bulb", 90, 4, 24, 1.00f, false, 1.6f, 22f, 3, CavernBiomes, 6, 400));
        // Fungo Fish: 140 HP, 20 DEF, 90 DMG, knockBackResist -> 0.00 resistance.
        mod.AddEntity("FungoFish", Enemy("Fungo Fish", 140, 20, 90, 0.00f, true, 3.0f, 26f, 2, CavernBiomes, 6, 400));
        // Spore Bat: 16 HP, 2 DEF, 13 DMG, knockBackResist -> 0.20 resistance.
        mod.AddEntity("SporeBat", Enemy("Spore Bat", 16, 2, 13, 0.20f, true, 4.0f, 20f, 5, CavernBiomes, 6, 400));
        // Spore Skeleton: 60 HP, 8 DEF, 20 DMG, knockBackResist -> 0.50 resistance.
        mod.AddEntity("SporeSkeleton", Enemy("Spore Skeleton", 60, 8, 20, 0.50f, false, 2.2f, 22f, 4, CavernBiomes, 6, 400));
        // Ichor Sticker: 340 HP, 20 DEF, 55 DMG, knockBackResist -> 0.40 resistance.
        mod.AddEntity("IchorSticker", Enemy("Ichor Sticker", 340, 20, 55, 0.40f, true, 2.6f, 28f, 2, ["Crimson"], 6, 400));
        // Crimson Axe: 200 HP, 18 DEF, 80 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("CrimsonAxe", Enemy("Crimson Axe", 200, 18, 80, 0.60f, true, 3.2f, 24f, 2, ["Crimson"], 6, 400));
        // Cursed Hammer: 200 HP, 18 DEF, 80 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("CursedHammer", Enemy("Cursed Hammer", 200, 18, 80, 0.60f, true, 3.2f, 24f, 2, ["Corruption"], 6, 400));
        // Shadowflame Apparition: 180 HP, 18 DEF, 50 DMG, knockBackResist -> 1.00 resistance.
        mod.AddEntity("ShadowFlameApparition", Enemy("Shadowflame Apparition", 180, 18, 50, 1.00f, true, 3.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Armored Skeleton: 260 HP, 28 DEF, 40 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("ArmoredSkeleton", Enemy("Armored Skeleton", 260, 28, 40, 0.60f, false, 2.3f, 24f, 3, CavernBiomes, 6, 400));
        // Rune Wizard: 600 HP, 30 DEF, 200 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("RuneWizard", Enemy("Rune Wizard", 600, 30, 200, 0.70f, false, 2.2f, 28f, 1, CavernBiomes, 6, 400));
        // Paladin: 5000 HP, 50 DEF, 100 DMG, knockBackResist -> 1.00 resistance.
        mod.AddEntity("Paladin", Enemy("Paladin", 5000, 50, 100, 1.00f, false, 2.2f, 32f, 1, ["Dungeon"], 6, 400));
        // Skeleton Commando: 400 HP, 28 DEF, 60 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("SkeletonCommando", Enemy("Skeleton Commando", 400, 28, 60, 0.60f, false, 2.2f, 28f, 2, ["Dungeon"], 6, 400));
        // Tactical Skeleton: 400 HP, 28 DEF, 60 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("TacticalSkeleton", Enemy("Tactical Skeleton", 400, 28, 60, 0.60f, false, 2.2f, 28f, 2, ["Dungeon"], 6, 400));
        // Skeleton Sniper: 400 HP, 28 DEF, 60 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("SkeletonSniper", Enemy("Skeleton Sniper", 400, 28, 60, 0.60f, false, 2.0f, 34f, 2, ["Dungeon"], 6, 400));
        // Necromancer: 300 HP, 18 DEF, 50 DMG, knockBackResist -> 0.45 resistance.
        mod.AddEntity("Necromancer", Enemy("Necromancer", 300, 18, 50, 0.45f, false, 2.0f, 28f, 2, ["Dungeon"], 6, 400));
        // Ragged Caster: 400 HP, 20 DEF, 40 DMG, knockBackResist -> 0.40 resistance.
        mod.AddEntity("RaggedCaster", Enemy("Ragged Caster", 400, 20, 40, 0.40f, false, 2.0f, 28f, 2, ["Dungeon"], 6, 400));
        // Giant Cursed Skull: 400 HP, 20 DEF, 60 DMG, knockBackResist -> 0.80 resistance.
        mod.AddEntity("GiantCursedSkull", Enemy("Giant Cursed Skull", 400, 20, 60, 0.80f, true, 3.4f, 26f, 2, ["Dungeon"], 6, 400));
        // Ice Mimic: 500 HP, 30 DEF, 80 DMG, knockBackResist -> 0.70 resistance.
        mod.AddEntity("IceMimic", Enemy("Ice Mimic", 500, 30, 80, 0.70f, false, 2.8f, 26f, 1, ["Snow"], 6, 400));
        // Lihzahrd: 400 HP, 20 DEF, 38 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("Lihzahrd", Enemy("Lihzahrd", 400, 20, 38, 0.60f, false, 2.6f, 24f, 3, ["Temple"], 6, 400));
        // Flying Snake: 260 HP, 28 DEF, 85 DMG, knockBackResist -> 0.35 resistance.
        mod.AddEntity("FlyingSnake", Enemy("Flying Snake", 260, 28, 85, 0.35f, true, 3.8f, 30f, 3, ["Temple"], 6, 400));
        // Giant Flying Fox: 220 HP, 24 DEF, 80 DMG, knockBackResist -> 0.35 resistance.
        mod.AddEntity("GiantFlyingFox", Enemy("Giant Flying Fox", 220, 24, 80, 0.35f, true, 4.0f, 24f, 3, SurfaceBiomes, 0, 200));
        // Werewolf: 350 HP, 38 DEF, 70 DMG, knockBackResist -> 0.60 resistance.
        mod.AddEntity("Werewolf", Enemy("Werewolf", 350, 38, 70, 0.60f, false, 3.6f, 26f, 2, SurfaceBiomes, 0, 200));
        // Pigron variants (Corruption NPC 170, Hallow NPC 171, Crimson NPC 180):
        // 210 HP, 16 DEF, 70 DMG, knockBackResist 0.5; AI_002 floating charge approximated.
        mod.AddEntity("PigronCorruption", Enemy("Pigron", 210, 16, 70, 0.50f, true, 3.2f, 26f, 2, ["Corruption"], 6, 400));
        mod.AddEntity("PigronHallow", Enemy("Pigron", 210, 16, 70, 0.50f, true, 3.2f, 26f, 2, ["Hallow"], 6, 400));
        mod.AddEntity("PigronCrimson", Enemy("Pigron", 210, 16, 70, 0.50f, true, 3.2f, 26f, 2, ["Crimson"], 6, 400));
        // Wandering Eye: 300 HP, 20 DEF, 40 DMG, knockBackResist -> 0.20 resistance.
        mod.AddEntity("WanderingEye", Enemy("Wandering Eye", 300, 20, 40, 0.20f, true, 3.2f, 24f, 2, SurfaceBiomes, 0, 200));
    }
}
