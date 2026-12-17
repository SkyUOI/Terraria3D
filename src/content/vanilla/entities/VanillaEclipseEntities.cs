using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Solar Eclipse enemy roster. Health, defense and contact damage follow
/// vanilla NPC.SetDefaults values; movement/aggro values are 3D adaptations.</summary>
internal static class VanillaEclipseEntities
{
    private static EntityType Enemy(string name, int health, int defense, int damage, bool flying = false,
        float speed = 2.4f, float aggro = 45f, int maxCount = 2) => new(
        DisplayName: name,
        Category: EntityCategory.Enemy,
        BaseHealth: health,
        Defense: defense,
        MoveSpeed: speed,
        KnockbackResistance: 0.4f,
        IsFlying: flying,
        ContactDamage: damage,
        AggroRange: aggro,
        SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
        MinSpawnDepth: 0,
        MaxSpawnDepth: 200,
        MaxSpawnCount: maxCount);

    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("Vampire", Enemy("Vampire", 750, 24, 80, speed: 3.8f, maxCount: 3));
        mod.AddEntity("Frankenstein", Enemy("Frankenstein", 350, 18, 65, speed: 2.8f, maxCount: 3));
        mod.AddEntity("SwampThing", Enemy("Swamp Thing", 450, 26, 70, speed: 2.2f, maxCount: 3));
        mod.AddEntity("Eyezor", Enemy("Eyezor", 1000, 30, 50, speed: 2.6f, aggro: 60f, maxCount: 1));
        mod.AddEntity("Reaper", Enemy("Reaper", 700, 22, 80, flying: true, speed: 3.0f, maxCount: 2));
        mod.AddEntity("Butcher", Enemy("Butcher", 700, 30, 70, speed: 2.8f, maxCount: 2));
        mod.AddEntity("CreatureFromTheDeep", Enemy("Creature from the Deep", 400, 22, 60, speed: 3.5f, maxCount: 2));
        mod.AddEntity("Fritz", Enemy("Fritz", 270, 14, 70, speed: 3.6f, maxCount: 3));
        mod.AddEntity("Nailhead", Enemy("Nailhead", 4000, 34, 100, speed: 2.0f, aggro: 50f, maxCount: 1));
        mod.AddEntity("Psycho", Enemy("Psycho", 550, 40, 70, speed: 3.2f, maxCount: 2));
        mod.AddEntity("DeadlySphere", Enemy("Deadly Sphere", 350, 80, 100, flying: true, speed: 4.0f, maxCount: 2));
        mod.AddEntity("DrManFly", Enemy("Dr. Man Fly", 500, 24, 65, speed: 2.6f, maxCount: 2));
        mod.AddEntity("ThePossessed", Enemy("The Possessed", 600, 28, 68, flying: true, speed: 3.2f, maxCount: 2));
        mod.AddEntity("Mothron", Enemy("Mothron", 6000, 30, 80, flying: true, speed: 4.4f, aggro: 65f, maxCount: 1));
    }
}
