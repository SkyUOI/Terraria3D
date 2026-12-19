using Terraria3D.entities;

namespace Terraria3D.content.vanilla.entities;

/// <summary>Town NPC definitions (Guide, Merchant, Nurse, Arms Dealer, Dryad, Demolitionist, Dye Trader).</summary>
internal static class VanillaTownNpcEntities
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddEntity("Guide", new EntityType(
            DisplayName: "Guide",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Merchant", new EntityType(
            DisplayName: "Merchant",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Nurse", new EntityType(
            DisplayName: "Nurse",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("ArmsDealer", new EntityType(
            DisplayName: "Arms Dealer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Dryad", new EntityType(
            DisplayName: "Dryad",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Demolitionist", new EntityType(
            DisplayName: "Demolitionist",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("DyeTrader", new EntityType(
            DisplayName: "Dye Trader",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        mod.AddEntity("Tavernkeep", new EntityType(
            DisplayName: "Tavernkeep",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 54: Clothier, the vanity and costume shopkeeper.
        mod.AddEntity("Clothier", new EntityType(
            DisplayName: "Clothier",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 108: Wizard, the arcane wares shopkeeper.
        mod.AddEntity("Wizard", new EntityType(
            DisplayName: "Wizard",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 178: Steampunker, the steampunk gadget and solution shopkeeper.
        mod.AddEntity("Steampunker", new EntityType(
            DisplayName: "Steampunker",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 633: Zoologist (BestiaryGirl), the critter and whip shopkeeper.
        // Vanilla moves her in at 10% Bestiary completion; like the other town NPCs in this
        // project she currently spawns directly near world spawn.
        mod.AddEntity("BestiaryGirl", new EntityType(
            DisplayName: "Zoologist",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 588: Golfer, the golf gear shopkeeper.
        mod.AddEntity("Golfer", new EntityType(
            DisplayName: "Golfer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 209: Cyborg, the rocket and drone hardware shopkeeper.
        mod.AddEntity("Cyborg", new EntityType(
            DisplayName: "Cyborg",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 208: PartyGirl, the party supplies shopkeeper.
        mod.AddEntity("PartyGirl", new EntityType(
            DisplayName: "Party Girl",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 228: Witch Doctor, the tiki and fountain shopkeeper.
        mod.AddEntity("WitchDoctor", new EntityType(
            DisplayName: "Witch Doctor",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 229: Pirate, the cannon and pirate outfit shopkeeper.
        mod.AddEntity("Pirate", new EntityType(
            DisplayName: "Pirate",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 353: Stylist, the hair dye shopkeeper.
        mod.AddEntity("Stylist", new EntityType(
            DisplayName: "Stylist",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 160: Truffle, the mushroom gear shopkeeper.
        mod.AddEntity("Truffle", new EntityType(
            DisplayName: "Truffle",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 227: Painter, the paint and decoration shopkeeper.
        mod.AddEntity("Painter", new EntityType(
            DisplayName: "Painter",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 663: Princess, the royal vanity shopkeeper.
        mod.AddEntity("Princess", new EntityType(
            DisplayName: "Princess",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 142: Santa Claus, the Christmas shopkeeper.
        mod.AddEntity("SantaClaus", new EntityType(
            DisplayName: "Santa Claus",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 453: Skeleton Merchant, the moon-phase stock trader.
        mod.AddEntity("SkeletonMerchant", new EntityType(
            DisplayName: "Skeleton Merchant",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 369: Angler, the fishing quest town NPC.
        mod.AddEntity("Angler", new EntityType(
            DisplayName: "Angler",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 441: Tax Collector, the town tax collector.
        mod.AddEntity("TaxCollector", new EntityType(
            DisplayName: "Tax Collector",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 368: Traveling Merchant, the rotating exotic goods shopkeeper.
        mod.AddEntity("TravellingMerchant", new EntityType(
            DisplayName: "Traveling Merchant",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 124: Mechanic, the wiring and mechanism shopkeeper.
        mod.AddEntity("Mechanic", new EntityType(
            DisplayName: "Mechanic",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 579: unconscious Tavernkeep found randomly after Eater of Worlds /
        // Brain of Cthulhu; talking to him transforms him into the Tavernkeep (NPC 550).
        mod.AddEntity("BartenderUnconscious", new EntityType(
            DisplayName: "Unconscious Man",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));
    }
}
