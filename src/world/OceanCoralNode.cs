using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Natural harvestable ocean coral decoration (vanilla Coral tile 81 dropping item 275).
/// Kept separate from placed_furniture/floor_models so world generation never perturbs
/// player furniture placement counts; ore-style pickaxe strikes harvest it into a drop.
/// </summary>
public partial class OceanCoralNode : Node3D
{
    public const string GroupName = "ocean_coral";
    public const string CoralItemId = "Coral";

    public Vector3I VoxelPos { get; set; }
    public int Variant { get; set; }
    public bool Harvested { get; private set; }

    public Aabb InteractionBounds => new(
        GlobalPosition - new Vector3(Constants.BlockSize * 0.5f, 0f, Constants.BlockSize * 0.5f),
        new Vector3(Constants.BlockSize, Constants.BlockSize, Constants.BlockSize));

    public override void _Ready()
    {
        base._Ready();
        AddToGroup(GroupName);
        if (PlacedHouseItem.MeshFor(CoralItemId) is not { } mesh) return;
        float variantScale = 0.86f + (Variant & 3) * 0.08f;
        var visual = new MeshInstance3D
        {
            Name = "CoralModel",
            Mesh = mesh,
            Scale = Vector3.One * (Constants.BlockSize / 8f * variantScale),
            Rotation = Vector3.Up * (Variant * Mathf.Pi * 0.5f),
        };
        AddChild(visual);
    }

    /// <summary>Break coral with a pickaxe: drops the vanilla Coral item and remembers the site.</summary>
    public bool Harvest(Main main)
    {
        if (Harvested || IsQueuedForDeletion()) return false;
        var drop = main.SpawnManager?.SpawnDroppedItem(CoralItemId, 1, GlobalPosition + Vector3.Up * 0.35f);
        if (drop == null) return false;
        Harvested = true;
        main.Persistence.MarkCoralHarvested(VoxelPos);
        SoundManager.PlayLegacyNamedCue("Dig_1");
        RemoveFromGroup(GroupName);
        QueueFree();
        return true;
    }
}
