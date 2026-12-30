using Godot;

namespace Terraria3D;

public partial class Player
{
    private bool TryInteractDisplayFurnitureAt(Vector3 from, Vector3 direction, float range)
    {
        if (_main?.Terrain == null) return false;
        var target = PlacedHouseItem.TargetDisplayFloorModel(
            _main, from, from + direction * range);
        if (target == null || GlobalPosition.DistanceTo(target.GlobalPosition) > TalkRange)
            return false;
        return target.TryInteractDisplay(this);
    }
}
