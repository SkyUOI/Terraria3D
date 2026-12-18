using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Raven (NPC 301) and Unicorn (NPC 86) enemy data entries. Health, defense,
/// contact damage and knockBackResist follow NPC.SetDefaults for 1.4.8.5;
/// frame counts follow Main.npcFrameCount (5 / 16). Speed and aggro range are
/// 3D adaptations; natural spawn pools and special charging AI remain follow-ups.
/// </summary>
internal static class VanillaRavenUnicornEnemies
{
    public static void Register(TerrariaMod mod)
    {
        // Raven: 35 HP, 2 DEF, 12 DMG, knockBackResist 0.85f, flying (AI 17).
        mod.AddEntity("Raven", new EntityType(
            DisplayName: "Raven", Category: EntityCategory.Enemy, BaseHealth: 35,
            Defense: 2, MoveSpeed: 3.4f, KnockbackResistance: 0.85f, IsFlying: true,
            ContactDamage: 12, AggroRange: 24f, SpawnBiomes: ["Forest", "Hallow"],
            MinSpawnDepth: 0, MaxSpawnDepth: 200, MaxSpawnCount: 1));

        // Unicorn: 400 HP, 30 DEF, 65 DMG, knockBackResist 0.3f, Hallow (AI 26).
        mod.AddEntity("Unicorn", new EntityType(
            DisplayName: "Unicorn", Category: EntityCategory.Enemy, BaseHealth: 400,
            Defense: 30, MoveSpeed: 4.2f, KnockbackResistance: 0.3f, IsFlying: false,
            ContactDamage: 65, AggroRange: 26f, SpawnBiomes: ["Hallow"],
            MinSpawnDepth: 0, MaxSpawnDepth: 400, MaxSpawnCount: 1));
    }
}
