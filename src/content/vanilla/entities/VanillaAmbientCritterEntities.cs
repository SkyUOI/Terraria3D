using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>
/// Registers Bestiary EntityTypes for all natural CritterCatalog entries
/// (including DuckWhite 364 and PenguinBlack 149), the KillTile_DropBait-only
/// critters (Worm, gold variants, HellButterfly, Lavafly) and the windy-day
/// LadyBug/GoldLadyBug pool. Remaining critters and the AI_068 water-bird flight
/// forms are registered explicitly by VanillaRemainingCritterEntities; existing
/// entries are skipped so each TypeId is owned by exactly one content module.
/// </summary>
internal static class VanillaAmbientCritterEntities
{
    public static void Register(TerrariaMod mod)
    {
        foreach (var info in CritterCatalog.All)
            RegisterCritter(mod, info);
        foreach (var info in CritterCatalog.AquaticCritters)
            RegisterCritter(mod, info);
        foreach (var info in CritterCatalog.BaitCritters)
            RegisterCritter(mod, info);
        foreach (var info in CritterCatalog.WindyCritters)
            RegisterCritter(mod, info);
        foreach (var info in CritterCatalog.CalmDayCritters)
            RegisterCritter(mod, info);
        // Base AI_007 waterfowl forms reached by AI_068 Transform(type - 1) on landing.
        if (CritterCatalog.TryGetByType("Grebe", out var grebe))
            RegisterCritter(mod, grebe);
        // Vanilla bird spawn variants NPC 297 Blue Jay / 298 Cardinal (AI_024 alternates).
        foreach (var alt in CritterCatalog.AlternateForms)
            if (alt.TypeId is "BirdBlue" or "BirdRed" or
                "FairyCritterPink" or "FairyCritterGreen" or "FairyCritterBlue")
                RegisterCritter(mod, alt);
    }

    private static void RegisterCritter(TerrariaMod mod, CritterInfo info)
    {
        if (mod.Registry.EntitiesMutable.ContainsKey(info.TypeId)) return;
        string displayName = info.TypeId;
        if (!string.IsNullOrEmpty(info.ItemId) &&
            mod.Registry.ItemsMutable.TryGetValue(info.ItemId, out var item))
            displayName = item.DisplayName;
        mod.AddEntity(info.TypeId, new EntityType(
            DisplayName: displayName,
            Category: EntityCategory.Critter,
            BaseHealth: 5,
            Defense: 0,
            MoveSpeed: info.Flies ? 1.5f : 0.8f,
            KnockbackResistance: 0f,
            IsFlying: info.Flies,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: info.Biomes,
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 5));
    }
}
