using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Remaining standalone/projectile-like hazards, boss servants and event entities.
/// Health, defense, contact damage and knockBackResist follow vanilla NPC.SetDefaults for 1.4.8.5;
/// speed/aggro/spawn bounds are 3D adaptations.</summary>
internal static class VanillaRemainingSoloEnemies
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
        // Servant of Cthulhu: 8 HP, 0 DEF, 12 DMG, gameset knockBackResist 1f.
        mod.AddEntity("ServantofCthulhu", Enemy("Servant of Cthulhu", 8, 0, 12, 1.00f, true, 3.4f, 22f, 6, SurfaceBiomes, 0, 200));
        // Meteor Head: 26 HP, 6 DEF, 40 DMG, 0.40 knockBackResist.
        mod.AddEntity("MeteorHead", Enemy("Meteor Head", 26, 6, 40, 0.40f, true, 3.4f, 24f, 3, CavernBiomes, 0, 400));
        // Burning Sphere: 1 HP, 0 DEF, 30 DMG, 0.00 knockBackResist.
        mod.AddEntity("BurningSphere", Enemy("Burning Sphere", 1, 0, 30, 0.00f, true, 2.6f, 20f, 2, ["Underworld"], 400, 8400));
        // Chaos Ball: 1 HP, 0 DEF, 20 DMG, 0.00 knockBackResist.
        mod.AddEntity("ChaosBall", Enemy("Chaos Ball", 1, 0, 20, 0.00f, true, 2.8f, 20f, 3, ["Crimson"], 0, 200));
        // Water Sphere: 1 HP, 0 DEF, 20 DMG, 0.00 knockBackResist.
        mod.AddEntity("WaterSphere", Enemy("Water Sphere", 1, 0, 20, 0.00f, true, 2.8f, 20f, 3, ["Ocean"], 0, 200));
        // Spike Ball: 100 HP, 100 DEF, 32 DMG, 0.00 knockBackResist (vanilla dontTakeDamage).
        mod.AddEntity("SpikeBall", Enemy("Spike Ball", 100, 100, 32, 0.00f, true, 1.8f, 20f, 1, ["Dungeon"], 6, 400));
        // Blazing Wheel: 100 HP, 100 DEF, 24 DMG, 0.00 knockBackResist (vanilla dontTakeDamage).
        mod.AddEntity("BlazingWheel", Enemy("Blazing Wheel", 100, 100, 24, 0.00f, true, 2.0f, 20f, 1, ["Dungeon"], 6, 400));
        // Vile Spit: 1 HP, 0 DEF, 65 DMG, 0.00 knockBackResist.
        mod.AddEntity("VileSpit", Enemy("Vile Spit", 1, 0, 65, 0.00f, true, 3.0f, 20f, 2, ["Corruption"], 0, 200));
        // Truffle Worm: 5 HP, 0 DEF, 0 DMG, 0.00 knockBackResist (vanilla catchItem 2673).
        mod.AddEntity("TruffleWormDigger", Enemy("Truffle Worm", 5, 0, 0, 0.00f, true, 1.5f, 10f, 1, ["Jungle"], 6, 400));
        // Mysterious Tablet: 400 HP, 0 DEF, 0 DMG, 0.00 knockBackResist (vanilla dontTakeDamage).
        mod.AddEntity("CultistTablet", Enemy("Mysterious Tablet", 400, 0, 0, 0.00f, true, 1.2f, 24f, 1, ["Dungeon"], 0, 200));
        // Solar Flare: 1 HP, 0 DEF, 100 DMG, 0.00 knockBackResist.
        mod.AddEntity("SolarFlare", Enemy("Solar Flare", 1, 0, 100, 0.00f, true, 3.0f, 20f, 2, ["Forest"], 0, 200));
        // Solar Fragment: 1 HP, 0 DEF, 120 DMG, 0.00 knockBackResist.
        mod.AddEntity("SolarGoop", Enemy("Solar Fragment", 1, 0, 120, 0.00f, true, 2.5f, 20f, 2, ["Forest"], 0, 200));
        // ???: 10 HP, 10 DEF, 0 DMG, 1.00 knockBackResist.
        mod.AddEntity("DD2AttackerTest", Enemy("???", 10, 10, 0, 1.00f, true, 1.0f, 10f, 1, ["Dungeon"], 6, 400));
        // Old One's Skeleton (NPCName alias DD2SkeletonT1): 480 HP, 22 DEF, 70 DMG, 0.20 knockBackResist.
        mod.AddEntity("DD2SkeletonT3", Enemy("Old One's Skeleton", 480, 22, 70, 0.20f, false, 2.2f, 26f, 2, ["Dungeon"], 6, 400));
        // Windy Balloon: 1 HP, 0 DEF, 0 DMG, 0.30 knockBackResist.
        mod.AddEntity("WindyBalloon", Enemy("Windy Balloon", 1, 0, 0, 0.30f, true, 2.4f, 10f, 1, SurfaceBiomes, 0, 200));
        // Explosive Bunny: 5 HP, 0 DEF, 0 DMG, 1.00 knockBackResist (vanilla catchItem 1338).
        mod.AddEntity("ExplosiveBunny", Enemy("Explosive Bunny", 5, 0, 0, 1.00f, false, 1.8f, 10f, 1, SurfaceBiomes, 0, 200));
        // Chaos Ball: 1 HP, 0 DEF, 20 DMG, 0.00 knockBackResist.
        mod.AddEntity("ChaosBallTim", Enemy("Chaos Ball", 1, 0, 20, 0.00f, true, 2.8f, 20f, 2, CavernBiomes, 6, 400));
        // Vile Spit: 1 HP, 0 DEF, 65 DMG, 0.00 knockBackResist.
        mod.AddEntity("VileSpitEaterOfWorlds", Enemy("Vile Spit", 1, 0, 65, 0.00f, true, 3.0f, 20f, 2, ["Corruption"], 0, 200));
        // Palworld crossover distressed pals (NPC 695/696 AI_127_Pal): friendly 250 HP,
        // 15 DEF, 0 DMG, 0.5 KB resist; rescued from two GoblinArcher guards for a summon item.
        // Hidden from Bestiary per vanilla NPCBestiaryDrawOffset Hide=true.
        mod.AddEntity("PalworldCattivaDistressed", new EntityType(
            DisplayName: "Cattiva", Category: EntityCategory.Critter, BaseHealth: 250,
            Defense: 15, MoveSpeed: 0f, KnockbackResistance: 0.5f, IsFlying: false,
            ContactDamage: 0, AggroRange: 0f,
            SpawnBiomes: ["Forest", "Corruption", "Jungle", "Hallow"],
            MinSpawnDepth: 0, MaxSpawnDepth: 200, MaxSpawnCount: 1));
        mod.AddEntity("PalworldFoxsparksDistressed", new EntityType(
            DisplayName: "Foxparks", Category: EntityCategory.Critter, BaseHealth: 250,
            Defense: 15, MoveSpeed: 0f, KnockbackResistance: 0.5f, IsFlying: false,
            ContactDamage: 0, AggroRange: 0f,
            SpawnBiomes: ["Forest", "Corruption", "Jungle", "Hallow"],
            MinSpawnDepth: 0, MaxSpawnDepth: 200, MaxSpawnCount: 1));
    }
}
