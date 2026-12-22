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

        // Vanilla NPC 637: Town Cat town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownCat", new EntityType(
            DisplayName: "Town Cat",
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

        // Vanilla NPC 638: Town Dog town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownDog", new EntityType(
            DisplayName: "Town Dog",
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

        // Vanilla NPC 656: Town Bunny town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownBunny", new EntityType(
            DisplayName: "Town Bunny",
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

        // Vanilla NPC 670: Town Slime (Blue) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeBlue", new EntityType(
            DisplayName: "Town Slime (Blue)",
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

        // Vanilla NPC 678: Town Slime (Green) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeGreen", new EntityType(
            DisplayName: "Town Slime (Green)",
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

        // Vanilla NPC 679: Town Slime (Old) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeOld", new EntityType(
            DisplayName: "Town Slime (Old)",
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

        // Vanilla NPC 680: Town Slime (Purple) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimePurple", new EntityType(
            DisplayName: "Town Slime (Purple)",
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

        // Vanilla NPC 681: Town Slime (Rainbow) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeRainbow", new EntityType(
            DisplayName: "Town Slime (Rainbow)",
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

        // Vanilla NPC 682: Town Slime (Red) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeRed", new EntityType(
            DisplayName: "Town Slime (Red)",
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

        // Vanilla NPC 683: Town Slime (Yellow) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeYellow", new EntityType(
            DisplayName: "Town Slime (Yellow)",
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

        // Vanilla NPC 684: Town Slime (Copper) town pet/slime (IsTownPet / IsTownSlime).
        mod.AddEntity("TownSlimeCopper", new EntityType(
            DisplayName: "Town Slime (Copper)",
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

        // Vanilla NPC 37: Old Man, bound at the Dungeon entrance until Skeletron falls.
        mod.AddEntity("OldMan", new EntityType(
            DisplayName: "Old Man",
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

        // Vanilla NPC 105: Bound Goblin (tied up in the Cavern after a Goblin Army victory).
        mod.AddEntity("BoundGoblin", new EntityType(
            DisplayName: "Bound Goblin",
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
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        // Vanilla NPC 106: Bound Wizard (Hardmode Cavern rescue -> Wizard NPC 108).
        mod.AddEntity("BoundWizard", new EntityType(
            DisplayName: "Bound Wizard",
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
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        // Vanilla NPC 123: Bound Mechanic (Dungeon-area Underground rescue -> Mechanic NPC 124).
        mod.AddEntity("BoundMechanic", new EntityType(
            DisplayName: "Bound Mechanic",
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
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        // Vanilla NPC 354: Webbed Stylist (Spider Cave rescue -> Stylist NPC 353).
        mod.AddEntity("WebbedStylist", new EntityType(
            DisplayName: "Webbed Stylist",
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
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        // Vanilla NPC 376: Sleeping Angler (Ocean beach/water rescue -> Angler NPC 369).
        mod.AddEntity("SleepingAngler", new EntityType(
            DisplayName: "Sleeping Angler",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Ocean"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        // Vanilla NPC 589: Golfer Rescue (Underground Desert rescue -> Golfer NPC 588).
        mod.AddEntity("GolferRescue", new EntityType(
            DisplayName: "Golfer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Desert"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));
    }
}
