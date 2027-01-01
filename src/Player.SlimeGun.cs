using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Slime Gun (Item 2610): useStyle 5, useAnimation/useTime 12,
/// damage 0, scale 0.9, shoot 406, shootSpeed 8, autoReuse, UseSound Item181.
/// Projectile 406 is a non-damaging Slimed (buff 137, 180 ticks) spray.
/// </summary>
public partial class Player
{
    public const string SlimeGunItemId = "SlimeGun";
    public const int SlimeGunProjectileId = SlimeGunProjectile.VanillaProjectileId;
    public const int SlimeGunUseTimeTicks = 12;
    public const float SlimeGunShootSpeedPxPerUpdate = 8f;

    public int SlimeGunShotsFiredForTest { get; private set; }
    public float SlimeGunAi1OverrideForTest { get; set; } = -1f;

    public void ResetSlimeGunForTest()
    {
        SlimeGunShotsFiredForTest = 0;
        SlimeGunAi1OverrideForTest = -1f;
    }

    public SlimeGunProjectile? ActiveSlimeGunProjectileForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("slime_gun_projectile"))
        {
            if (node is SlimeGunProjectile projectile && projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) && !projectile.Finished)
                return projectile;
        }
        return null;
    }

    internal bool TryFireSlimeGun()
    {
        if (_camera3D == null || _main == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.85f;
        var projectile = new SlimeGunProjectile
        {
            Name = "SlimeGunProjectile406",
            OwnerPlayer = this,
            VelocityPxPerUpdate = forward * SlimeGunShootSpeedPxPerUpdate,
            Ai1 = SlimeGunAi1OverrideForTest >= 1f ? SlimeGunAi1OverrideForTest : -1f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        SlimeGunShotsFiredForTest++;
        return true;
    }
}
