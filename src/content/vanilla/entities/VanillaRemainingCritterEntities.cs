using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Remaining vanilla critter Bestiary entries (NPCID 230 GoldfishWalker,
/// 592 GoldGoldfish, 593 GoldGoldfishWalker, 609 Grebe2, 615 Dolphin,
/// 625 SeaTurtle, 687 BoundTownSlimeYellow/Mystic Frog, 689 OwlMimic).
/// AmbientCritter spawning/catching uses CritterCatalog.
/// </summary>
internal static class VanillaRemainingCritterEntities
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("GoldfishWalker", Critter(
            "Goldfish", ["Ocean", "Forest"], flying: false, moveSpeed: 0.85f));
        mod.AddEntity("GoldGoldfish", Critter(
            "Gold Goldfish", ["Forest", "Snow", "Hallow"], flying: false, moveSpeed: 0.85f));
        mod.AddEntity("GoldGoldfishWalker", Critter(
            "Gold Goldfish", ["Forest", "Snow", "Hallow"], flying: false, moveSpeed: 0.85f));
        mod.AddEntity("Grebe2", Critter(
            "Grebe", ["Desert"], flying: false, moveSpeed: 0.9f));
        mod.AddEntity("Dolphin", Critter(
            "Dolphin", ["Ocean"], flying: false, moveSpeed: 1.2f, knockbackResistance: 0.5f));
        mod.AddEntity("SeaTurtle", Critter(
            "Sea Turtle", ["Ocean"], flying: false, moveSpeed: 0.7f, knockbackResistance: 0.5f));
        mod.AddEntity("BoundTownSlimeYellow", Critter(
            "Mystic Frog", ["Jungle"], flying: false, moveSpeed: 0.8f));
        mod.AddEntity("OwlMimic", Critter(
            "Owl", ["Forest", "Snow"], flying: true, moveSpeed: 1.05f, knockbackResistance: 0.8f));
        // Vanilla water-bird flight forms (NPC 363/365/603, AI_068).
        mod.AddEntity("Duck2", Critter(
            "Duck", ["Forest", "Snow"], flying: true, moveSpeed: 1.5f));
        mod.AddEntity("DuckWhite2", Critter(
            "Duck", ["Forest", "Snow"], flying: true, moveSpeed: 1.5f));
        mod.AddEntity("Seagull2", Critter(
            "Seagull", ["Ocean"], flying: true, moveSpeed: 1.5f));
    }

    private static EntityType Critter(string displayName, string[] biomes, bool flying,
        float moveSpeed, float knockbackResistance = 0f) => new(
        DisplayName: displayName,
        Category: EntityCategory.Critter,
        BaseHealth: 5,
        Defense: 0,
        MoveSpeed: moveSpeed,
        KnockbackResistance: knockbackResistance,
        IsFlying: flying,
        ContactDamage: 0,
        AggroRange: 0f,
        SpawnBiomes: biomes,
        MinSpawnDepth: 0,
        MaxSpawnDepth: 200,
        MaxSpawnCount: 5);
}
