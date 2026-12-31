using Godot;
using Terraria3D.audio;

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

    /// <summary>Vanilla tile 470 hammer pound: TryChangePose on the aimed DisplayDoll.</summary>
    private bool TryPoundDisplayDoll(float distance)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * distance;
        var target = PlacedHouseItem.TargetDisplayFloorModel(_main, from, end);
        if (target == null || !target.IsDisplayDollFurniture) return false;
        if (!target.ChangeDisplayDollPose()) return false;
        SoundManager.PlayLegacyNamedCue("Dig_1");
        return true;
    }
}
