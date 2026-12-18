using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining echo chamber/natural-cavern wall variants and Midnight Confetti Wall with exact Recipe.cs recipes.
/// Block placeholders until WallSystem/Player.cs WIP supports general wall placement.
/// </summary>
internal static class VanillaEchoWallItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("ConfettiWallBlack", new ItemType(DisplayName: "Midnight Confetti Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonstoneEcho", new ItemType(DisplayName: "Ebonstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MudWallEcho", new ItemType(DisplayName: "Mud Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlstoneEcho", new ItemType(DisplayName: "Pearlstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SnowWallEcho", new ItemType(DisplayName: "Snow Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave6Echo", new ItemType(DisplayName: "Rocky Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave7Echo", new ItemType(DisplayName: "Old Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderEcho", new ItemType(DisplayName: "Spider Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IceEcho", new ItemType(DisplayName: "Ice Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianBackEcho", new ItemType(DisplayName: "Obsidian Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrimstoneEcho", new ItemType(DisplayName: "Crimstone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CaveWall1Echo", new ItemType(DisplayName: "Cave Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CaveWall2Echo", new ItemType(DisplayName: "Rough Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Cave8Echo", new ItemType(DisplayName: "Craggy Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Corruption1Echo", new ItemType(DisplayName: "Corrupt Growth Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Corruption2Echo", new ItemType(DisplayName: "Corrupt Mass Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Corruption3Echo", new ItemType(DisplayName: "Corrupt Pustule Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Corruption4Echo", new ItemType(DisplayName: "Corrupt Tendril Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Crimson1Echo", new ItemType(DisplayName: "Crimson Crust Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Crimson2Echo", new ItemType(DisplayName: "Crimson Scab Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Crimson3Echo", new ItemType(DisplayName: "Crimson Teeth Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Crimson4Echo", new ItemType(DisplayName: "Crimson Blister Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Dirt1Echo", new ItemType(DisplayName: "Layered Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Dirt2Echo", new ItemType(DisplayName: "Crumbling Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Dirt3Echo", new ItemType(DisplayName: "Cracked Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Dirt4Echo", new ItemType(DisplayName: "Wavy Dirt Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Hallow1Echo", new ItemType(DisplayName: "Hallowed Prism Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Hallow2Echo", new ItemType(DisplayName: "Hallowed Cavern Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Hallow3Echo", new ItemType(DisplayName: "Hallowed Shard Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Hallow4Echo", new ItemType(DisplayName: "Hallowed Crystalline Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Jungle1Echo", new ItemType(DisplayName: "Lichen Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Jungle2Echo", new ItemType(DisplayName: "Leafy Jungle Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Jungle3Echo", new ItemType(DisplayName: "Ivy Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Jungle4Echo", new ItemType(DisplayName: "Jungle Vine Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lava1Echo", new ItemType(DisplayName: "Ember Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lava2Echo", new ItemType(DisplayName: "Cinder Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lava3Echo", new ItemType(DisplayName: "Magma Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Lava4Echo", new ItemType(DisplayName: "Smouldering Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Rocks1Echo", new ItemType(DisplayName: "Worn Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Rocks2Echo", new ItemType(DisplayName: "Stalactite Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Rocks3Echo", new ItemType(DisplayName: "Mottled Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Rocks4Echo", new ItemType(DisplayName: "Fractured Stone Wall", Category: ItemCategory.Block, MaxStack: 999));
    }
}
