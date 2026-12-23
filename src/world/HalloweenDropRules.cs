using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;

namespace Terraria3D.world;

/// <summary>
/// Vanilla ItemDropDatabase.RegisterGlobalRules Halloween weapon global drops:
/// ByCondition(HalloweenWeapons, 1825, 2000).OnFailedRoll(Common(1827, 2000)).
/// Condition: Main.halloween, positive NPC value below 500 * money multiplier,
/// damage below 40 * damage multiplier and defense below 20.
/// </summary>
internal static class HalloweenDropRules
{
    public const string MacheteItemId = "BloodyMachete";
    public const string GloveItemId = "BladedGlove";
    public const int RollDenominator = 2000;
    public const int MaxDefense = 20;
    public const float BaseValueCap = 500f;
    public const float BaseDamageCap = 40f;

    /// <summary>GameDifficultyData.EnemyDamageMultiplier for project difficulty names.</summary>
    public static float EnemyDamageMultiplier(string? difficulty) => difficulty switch
    {
        "Journey" => 0.5f,
        "Expert" => 2f,
        "Master" => 3f,
        "Legendary" => 5.3333335f,
        _ => 1f,
    };

    /// <summary>GameDifficultyData.EnemyMoneyDropMultiplier for project difficulty names.</summary>
    public static float EnemyMoneyDropMultiplier(string? difficulty) => difficulty switch
    {
        "Expert" or "Master" => 2.5f,
        "Legendary" => 3.5f,
        _ => 1f,
    };

    /// <summary>Vanilla NPC.damage base value; EntityRegistry holds unscaled ContactDamage.</summary>
    public static int BaseContactDamage(Entity victim) =>
        EntityRegistry.Exists(victim.TypeId) ? EntityRegistry.Get(victim.TypeId).ContactDamage : victim.ContactDamage;

    public static bool CanDrop(Main? main, Entity? victim)
    {
        if (main == null || victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        if (main.Network?.IsClient == true || !main.IsHalloweenSeason) return false;
        if (!PirateMapDropRules.HasPositiveValue(victim)) return false;
        // EntityType lacks vanilla npc.value; value > 0 uses the shared category proxy and
        // the value < 500 * multiplier upper bound is not represented.
        if ((victim.Health?.Defense ?? int.MaxValue) >= MaxDefense) return false;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float damageCap = BaseDamageCap * EnemyDamageMultiplier(difficulty);
        return BaseContactDamage(victim) < damageCap;
    }

    /// <summary>
    /// Roll BloodyMachete 1/2000, then only on failed roll BladedGlove 1/2000.
    /// Forced rolls are 0..1999 (0 succeeds, -1 uses random).
    /// </summary>
    public static string? TryDropHalloweenWeapons(Entity? victim, int forcedMacheteRoll = -1, int forcedGloveRoll = -1)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim)) return null;
        Main? main = victim.GetTree()?.CurrentScene as Main;
        if (!CanDrop(main, victim)) return null;
        int macheteRoll = forcedMacheteRoll >= 0 ? forcedMacheteRoll : GD.RandRange(0, RollDenominator - 1);
        if (macheteRoll == 0)
            return TrySpawn(main!, victim, MacheteItemId);
        int gloveRoll = forcedGloveRoll >= 0 ? forcedGloveRoll : GD.RandRange(0, RollDenominator - 1);
        if (gloveRoll == 0)
            return TrySpawn(main!, victim, GloveItemId);
        return null;
    }

    private static string? TrySpawn(Main main, Entity victim, string itemId)
    {
        if (main.SpawnManager?.SpawnDroppedItem(itemId, 1, victim.GlobalPosition + Vector3.Up * 0.4f) == null)
            return null;
        return itemId;
    }
}
