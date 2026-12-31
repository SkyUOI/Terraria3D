using System;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D;

public enum PettingTargetKind
{
    None,
    Projectile,
    Npc,
    Mount,
}

/// <summary>
/// 3D port of vanilla <c>Terraria.GameContent.PlayerPettingInfo</c>. Vanilla indices
/// (proj/npc/whoAmI) map to live node references plus the vanilla type id used for
/// target validation; offsets are mapped to the horizontal XZ plane.
/// </summary>
public struct PlayerPettingInfo
{
    public const float PixelWorldSize = 0.03125f;

    public bool IsPetting;
    public PettingTargetKind Kind;
    public Node? TargetNode;
    public string TypeId;
    public int Type;
    public bool Mount;
    public Vector3 OffsetFromPet;
    public bool IsPetSmall;

    public bool TryGetTarget(out Node? target)
    {
        target = null;
        if (Kind == PettingTargetKind.Mount)
            return true;
        if (TargetNode == null || !GodotObject.IsInstanceValid(TargetNode) ||
            !TargetNode.IsInsideTree() || TargetNode.IsQueuedForDeletion())
            return false;
        if (Kind == PettingTargetKind.Projectile)
        {
            if (TargetNode is not RainbowBoulderPetCompanion pet || !pet.CompanionVisible)
                return false;
            if (!string.IsNullOrEmpty(TypeId) && TypeId != RainbowBoulderPetCompanion.ItemId)
                return false;
            target = pet;
            return true;
        }
        if (Kind == PettingTargetKind.Npc)
        {
            if (TargetNode is not Npc npc || npc.IsDead)
                return false;
            if (!string.IsNullOrEmpty(TypeId) && npc.TypeId != TypeId)
                return false;
            target = npc;
            return true;
        }
        return false;
    }

    public static PlayerPettingInfo ForProjectile(Node target, string typeId, int type,
        Vector3 offsetFromPet, bool isPetSmall) => new()
        {
            Kind = PettingTargetKind.Projectile,
            TargetNode = target,
            TypeId = typeId,
            Type = type,
            Mount = false,
            OffsetFromPet = offsetFromPet,
            IsPetSmall = isPetSmall,
        };

    public static PlayerPettingInfo ForNpc(Npc npc, int type, string typeId,
        Vector3 offsetFromPet, bool isPetSmall) => new()
        {
            Kind = PettingTargetKind.Npc,
            TargetNode = npc,
            TypeId = typeId,
            Type = type,
            Mount = false,
            OffsetFromPet = offsetFromPet,
            IsPetSmall = isPetSmall,
        };

    public static PlayerPettingInfo ForMount(int mountType, bool isPetSmall) => new()
    {
        Kind = PettingTargetKind.Mount,
        Type = mountType,
        Mount = true,
        IsPetSmall = isPetSmall,
    };
}

/// <summary>
/// 3D adaptation of vanilla <c>Player.PetAnimal</c>/<c>PetMount</c>/<c>UpdatePettingAnimal</c>:
/// right-clicking the Rainbow Boulder companion (Projectile 1090) or selecting the town-pet
/// Pet action anchors the player beside the pet, faces state stops on movement/jump/grapple/
/// mount, and cancels when the target disappears or drifts more than 2 px from the anchor.
/// </summary>
public partial class Player
{
    /// <summary>Vanilla UpdatePettingAnimal anchor tolerance: 2 px (0.0625 world units).</summary>
    public const float PettingAnchorErrorPixels = 2f;
    public const float PettingAnchorErrorWorld = PettingAnchorErrorPixels * PlayerPettingInfo.PixelWorldSize;
    public const float PettingClickRadius = 0.85f;
    /// <summary>Vanilla Mount.TryPettingMount: |velocity.X| &lt; 1 px/tick (3D horizontal speed).</summary>
    public const float MountPettingMaxSpeedWorld = 60f * PlayerPettingInfo.PixelWorldSize;
    public const float MountPettingClickRadius = 0.9f;

    private PlayerPettingInfo _petting;

    public bool IsPettingAnimal => _petting.IsPetting;
    public bool IsPettingProjectile => _petting.IsPetting && _petting.Kind == PettingTargetKind.Projectile;
    public bool IsPettingTownPet => _petting.IsPetting && _petting.Kind == PettingTargetKind.Npc;
    public bool IsPettingMount => _petting.IsPetting && _petting.Kind == PettingTargetKind.Mount;
    public bool IsPettingChilletMount => IsPettingMount && _petting.Type is >= 62 and <= 65;
    public int PettingMountType => IsPettingMount ? _petting.Type : -1;
    public bool PettingTargetIsSmall => _petting.IsPetting && _petting.IsPetSmall;
    public string PettingTargetTypeId => _petting.IsPetting ? _petting.TypeId : string.Empty;
    public string PettingTargetKindName => _petting.IsPetting ? _petting.Kind.ToString() : nameof(PettingTargetKind.None);
    public float PettingOffsetDistance =>
        _petting.IsPetting ? new Vector2(_petting.OffsetFromPet.X, _petting.OffsetFromPet.Z).Length() : 0f;

    public bool IsPettingNode(Node? node) =>
        _petting.IsPetting && node != null && ReferenceEquals(_petting.TargetNode, node);

    public bool IsPettingRainbowBoulderPet(RainbowBoulderPetCompanion? pet) =>
        pet != null && _petting.IsPetting && _petting.Kind == PettingTargetKind.Projectile &&
        ReferenceEquals(_petting.TargetNode, pet);

    /// <summary>Vanilla Player.PetAnimal: snap beside the target, or toggle off when already there.</summary>
    public bool PetAnimal(PlayerPettingInfo info)
    {
        if (IsDead || !info.TryGetTarget(out Node? target)) return false;
        if (target is not Node3D target3D) return false;

        Vector2 expectedAnchor = new(
            target3D.GlobalPosition.X + info.OffsetFromPet.X,
            target3D.GlobalPosition.Z + info.OffsetFromPet.Z);
        Vector2 playerXZ = new(GlobalPosition.X, GlobalPosition.Z);
        bool sameTarget = _petting.IsPetting && SamePettingTarget(_petting, info);
        if (sameTarget && playerXZ.DistanceTo(expectedAnchor) <= PettingAnchorErrorWorld)
        {
            StopPettingAnimal();
            return true;
        }

        // Vanilla StopVanityActions + RemoveAllGrapplingHooks + dismount non-pet mounts.
        if (IsSitting)
            SitUp();
        StopPettingAnimal();
        SpecialEquip?.ReleaseHook();
        if (SpecialEquip?.IsMounted == true && !info.Mount)
        {
            SpecialEquip.ToggleMount();
            if (SpecialEquip?.IsMounted == true) return false;
        }

        Vector3 anchorCenter = new(expectedAnchor.X, GlobalPosition.Y, expectedAnchor.Y);
        if (!CanSnapPettingPosition(anchorCenter)) return false;
        if (anchorCenter.DistanceSquaredTo(GlobalPosition) > 0.000001f)
            GlobalPosition = anchorCenter;
        Velocity = Vector3.Zero;
        _wasAirborne = false;
        _canDoubleJump = false;
        info.IsPetting = true;
        _petting = info;
        VanillaAchievementTriggers.NotifyPetThePet();
        return true;
    }

    /// <summary>
    /// Vanilla Player.PetMount: toggle off when already petting, otherwise enter
    /// mount-petting state and play SoundID.PalChilletJoy for Chillet mount types
    /// 62..65 at the player center.
    /// </summary>
    public void PetMount(PlayerPettingInfo info)
    {
        if (_petting.IsPetting)
        {
            StopPettingAnimal();
            return;
        }
        info.IsPetting = true;
        info.Mount = true;
        _petting = info;
        if (info.Type is >= 62 and <= 65)
            SoundManager.PlayTrackedSoundIdStyle("PalChilletJoy", GlobalPosition);
        VanillaAchievementTriggers.NotifyPetThePet();
    }

    /// <summary>GDScript-friendly PetMount wrapper for regression tests.</summary>
    public void PetMountForTest(int mountType, bool isPetSmall) =>
        PetMount(PlayerPettingInfo.ForMount(mountType, isPetSmall));

    public void StopPettingAnimal() => _petting.IsPetting = false;

    private static bool SamePettingTarget(PlayerPettingInfo a, PlayerPettingInfo b) =>
        a.Kind == b.Kind && a.Mount == b.Mount && a.Type == b.Type &&
        ReferenceEquals(a.TargetNode, b.TargetNode) &&
        string.Equals(a.TypeId, b.TypeId, StringComparison.Ordinal);

    private void UpdatePettingAnimal()
    {
        if (!_petting.IsPetting) return;
        if (IsDead || !_petting.TryGetTarget(out Node? target))
        {
            StopPettingAnimal();
            return;
        }
        if (_petting.Kind != PettingTargetKind.Mount)
        {
            if (target is not Node3D target3D)
            {
                StopPettingAnimal();
                return;
            }
            Vector2 expected = new(
                target3D.GlobalPosition.X + _petting.OffsetFromPet.X,
                target3D.GlobalPosition.Z + _petting.OffsetFromPet.Z);
            Vector2 actual = new(GlobalPosition.X, GlobalPosition.Z);
            if (actual.DistanceTo(expected) > PettingAnchorErrorWorld)
            {
                StopPettingAnimal();
                return;
            }
        }
        bool movementBlocked = _mainGameUi?.BlocksMovement == true || IsIncapacitated;
        if (!movementBlocked)
        {
            Vector2 input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
            if (input.LengthSquared() > 0.0001f || Input.IsActionPressed("jump"))
            {
                StopPettingAnimal();
                return;
            }
        }
        if (SpecialEquip?.IsGrappling == true ||
            (SpecialEquip?.IsMounted == true && !_petting.Mount))
            StopPettingAnimal();
    }

    /// <summary>Deterministic tick hook for petting anchor/cancel regressions.</summary>
    public void UpdatePettingAnimalForTest() => UpdatePettingAnimal();

    private bool CanSnapPettingPosition(Vector3 newCenter)
    {
        if (_main?.Terrain == null) return true;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 local = _main.Terrain.ToLocal(newCenter);
        float radius = GetBodyRadius() / Constants.BlockSize;
        float halfHeight = (FeetOffsetY - 0.05f) / Constants.BlockSize;
        int minX = Mathf.FloorToInt(local.X - radius);
        int maxX = Mathf.FloorToInt(local.X + radius);
        int minY = Mathf.FloorToInt(local.Y - halfHeight);
        int maxY = Mathf.FloorToInt(local.Y + halfHeight);
        int minZ = Mathf.FloorToInt(local.Z - radius);
        int maxZ = Mathf.FloorToInt(local.Z + radius);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return false;
        return true;
    }

    /// <summary>
    /// Vanilla Mount.TryPettingMount interaction for Palworld Chillet mounts 62..65:
    /// while stationary, right-click near the mounted player to call PetMount.
    /// </summary>
    public bool TryPetMountedChillet()
    {
        if (!Enable || IsDead || SpecialEquip?.IsChilletMount != true) return false;
        float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        if (horizontalSpeed >= MountPettingMaxSpeedWorld) return false;
        int mountType = SpecialEquip.ActiveMountType;
        if (mountType is < 62 or > 65) return false;
        PetMount(PlayerPettingInfo.ForMount(mountType, false));
        return true;
    }

    private bool TryPetMountedChilletAt(Vector2 point)
    {
        if (_camera3D == null || !Enable || IsDead || SpecialEquip?.IsChilletMount != true)
            return false;
        if (new Vector2(Velocity.X, Velocity.Z).Length() >= MountPettingMaxSpeedWorld)
            return false;
        Vector3 target = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 origin = _camera3D.ProjectRayOrigin(point);
        Vector3 direction = _camera3D.ProjectRayNormal(point);
        float along = (target - origin).Dot(direction);
        if (along <= 0f) return false;
        Vector3 closest = origin + direction * along;
        if (closest.DistanceSquaredTo(target) > MountPettingClickRadius * MountPettingClickRadius)
            return false;
        return TryPetMountedChillet();
    }

    /// <summary>Right-click world path for Chillet mount or Rainbow Boulder pet interaction.</summary>
    public bool TryPetAt(Vector2 point)
    {
        if (!Enable || IsDead || _camera3D == null) return false;
        if (_mainGameUi?.PointInUi(point) == true) return false;
        if (TryPetMountedChilletAt(point)) return true;
        var pet = RainbowBoulderPet;
        if (pet == null || !GodotObject.IsInstanceValid(pet) || !pet.CompanionVisible) return false;
        Vector3 center = pet.GlobalPosition;
        if (GlobalPosition.DistanceSquaredTo(center) > TalkRange * TalkRange) return false;
        Vector3 origin = _camera3D.ProjectRayOrigin(point);
        Vector3 direction = _camera3D.ProjectRayNormal(point);
        float along = (center - origin).Dot(direction);
        if (along <= 0f) return false;
        Vector3 closest = origin + direction * along;
        if (closest.DistanceSquaredTo(center) > PettingClickRadius * PettingClickRadius) return false;
        return PetAnimal(pet.GetPettingInfo(this));
    }

    /// <summary>Direct companion petting helper shared by tests and interaction setup.</summary>
    public bool TryPetRainbowBoulderCompanion()
    {
        var pet = RainbowBoulderPet;
        if (pet == null || !GodotObject.IsInstanceValid(pet) || !pet.CompanionVisible) return false;
        if (GlobalPosition.DistanceSquaredTo(pet.GlobalPosition) > TalkRange * TalkRange) return false;
        return PetAnimal(pet.GetPettingInfo(this));
    }
}
