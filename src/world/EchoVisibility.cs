using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla echo sight rules. <c>Main.ShouldShowInvisibleBlocksAndWalls</c> returns true when the
/// perspective player can see invisible blocks (Spectre Goggles accessory or Echo Monolith worn
/// as a functional/vanity accessory — vanilla ApplyEquipFunctional/ApplyEquipVanity cases 4409/5345)
/// or when any active Echo Monolith tile (657, frameY &gt;= 54) exists in the world.
/// </summary>
public static class EchoVisibility
{
    public static bool PlayerCanSeeInvisibleBlocks(Main? main)
    {
        var equipment = main?.Player?.Equipment;
        if (equipment == null) return false;
        if (equipment.HasAccessory("SpectreGoggles") || equipment.HasAccessory("EchoMonolith")) return true;
        foreach (var stack in equipment.VanityAccessories)
            if (stack != null && !stack.IsEmpty && stack.ItemId == "EchoMonolith")
                return true;
        return false;
    }

    public static bool HasActiveEchoMonolith(Main? main)
    {
        if (main?.GetTree() == null) return false;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem { FurnitureId: "EchoMonolith", EchoMonolithActive: true } monolith &&
                GodotObject.IsInstanceValid(monolith) && !monolith.IsQueuedForDeletion() &&
                monolith.GetParent() == main)
                return true;
        return false;
    }

    public static bool ShouldShowInvisibleBlocksAndWalls(Main? main) =>
        main != null && (HasActiveEchoMonolith(main) || PlayerCanSeeInvisibleBlocks(main));

    public static bool IsEchoWall(string? wallId) => wallId == "EchoWall";

    public static bool IsEchoCoated(PaintCellData data) => data.Coating == 2;

    /// <summary>Apply the current echo sight state to voxel shaders, placed walls and paint overlays.</summary>
    public static void Refresh(Main? main)
    {
        if (main == null || !GodotObject.IsInstanceValid(main)) return;
        bool show = ShouldShowInvisibleBlocksAndWalls(main);
        BlockPalette.SetEchoBlocksVisible(show);
        main.Walls?.RefreshEchoVisibility(show);
        main.PaintOverlay?.RefreshEchoVisibility(show);
    }
}
