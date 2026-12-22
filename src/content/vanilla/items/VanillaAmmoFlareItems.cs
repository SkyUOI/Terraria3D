using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining ammo families (bullets, arrows, flares, rockets, seeds/nails),
/// thrown Javelin and gunsmithing support materials with exact Item.cs damage
/// values and Recipe.cs bullet/flare/mini-nuke recipes. Ranged firing/consumption
/// behavior for these ammo types remains data-only in Player.cs WIP.
/// </summary>
internal static class VanillaAmmoFlareItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("HighVelocityBullet", new ItemType(DisplayName: "High Velocity Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 11));
        mod.AddItem("VenomBullet", new ItemType(DisplayName: "Venom Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 15));
        mod.AddItem("PartyBullet", new ItemType(DisplayName: "Party Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("NanoBullet", new ItemType(DisplayName: "Nano Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("ExplodingBullet", new ItemType(DisplayName: "Exploding Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("GoldenBullet", new ItemType(DisplayName: "Golden Bullet", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 10));
        mod.AddItem("BoneArrow", new ItemType(DisplayName: "Bone Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 8));
        mod.AddItem("ShimmerArrow", new ItemType(DisplayName: "Shimmer Arrow", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 12));
        mod.AddItem("Nail", new ItemType(DisplayName: "Nail", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 30));
        mod.AddItem("Seed", new ItemType(DisplayName: "Seed", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 4));
        mod.AddItem("Flare", new ItemType(DisplayName: "Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("BlueFlare", new ItemType(DisplayName: "Blue Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("SpelunkerFlare", new ItemType(DisplayName: "Spelunker Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("CursedFlare", new ItemType(DisplayName: "Cursed Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("RainbowFlare", new ItemType(DisplayName: "Rainbow Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("ShimmerFlare", new ItemType(DisplayName: "Shimmer Flare", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 1));
        mod.AddItem("RocketII", new ItemType(DisplayName: "Rocket II", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 40));
        mod.AddItem("RocketIII", new ItemType(DisplayName: "Rocket III", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 65));
        mod.AddItem("RocketIV", new ItemType(DisplayName: "Rocket IV", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 65));
        mod.AddItem("ClusterRocketI", new ItemType(DisplayName: "Cluster Rocket I", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 50));
        mod.AddItem("ClusterRocketII", new ItemType(DisplayName: "Cluster Rocket II", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 50));
        mod.AddItem("WetRocket", new ItemType(DisplayName: "Wet Rocket", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 40));
        mod.AddItem("LavaRocket", new ItemType(DisplayName: "Lava Rocket", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 40));
        mod.AddItem("HoneyRocket", new ItemType(DisplayName: "Honey Rocket", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 40));
        mod.AddItem("DryRocket", new ItemType(DisplayName: "Dry Rocket", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 40));
        mod.AddItem("MiniNukeI", new ItemType(DisplayName: "Mini Nuke I", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 75));
        mod.AddItem("MiniNukeII", new ItemType(DisplayName: "Mini Nuke II", Category: ItemCategory.Ammo, MaxStack: 999, Damage: 75));
        mod.AddItem("Javelin", new ItemType(DisplayName: "Javelin", Category: ItemCategory.Weapon, MaxStack: 999, IsConsumable: true, Damage: 17));
        mod.AddItem("EmptyBullet", new ItemType(DisplayName: "Empty Bullet", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Cog", new ItemType(DisplayName: "Cog", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Confetti", new ItemType(DisplayName: "Confetti", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("Nanites", new ItemType(DisplayName: "Nanites", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("ExplosivePowder", new ItemType(DisplayName: "Explosive Powder", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("GoldDust", new ItemType(DisplayName: "Gold Dust", Category: ItemCategory.Material, MaxStack: 999));
    }
}
