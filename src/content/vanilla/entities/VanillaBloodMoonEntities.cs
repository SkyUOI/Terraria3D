using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Blood Moon rare enemy roster. Health/defense/contact damage follow
/// vanilla NPC.SetDefaults (The Groom 53, Clown 109, The Bride 536).</summary>
internal static class VanillaBloodMoonEntities
{
    private static EntityType Enemy(string name, int health, int defense, int damage,
        float speed, int maxCount) => new(
        DisplayName: name,
        Category: EntityCategory.Enemy,
        BaseHealth: health,
        Defense: defense,
        MoveSpeed: speed,
        KnockbackResistance: 0.4f,
        IsFlying: false,
        ContactDamage: damage,
        AggroRange: 45f,
        SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
        MinSpawnDepth: 0,
        MaxSpawnDepth: 200,
        MaxSpawnCount: maxCount);

    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("TheGroom", Enemy("The Groom", 200, 8, 14, 3.0f, 1));
        mod.AddEntity("TheBride", Enemy("The Bride", 200, 8, 14, 3.0f, 1));
        mod.AddEntity("Clown", Enemy("Clown", 800, 25, 60, 2.8f, 1));
    }
}
