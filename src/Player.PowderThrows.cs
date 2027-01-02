using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 thrown conversion powders:
/// - Purification Powder (Item 66) -> Projectile 10, useStyle 1, shootSpeed 4,
///   useTime/useAnimation 15, consumable, UseSound Item_1, noMelee.
///   Infected-seed worlds multiply shootSpeed by 2.2 and widen projectile width.
/// - Vile Powder (Item 67) -> Projectile 11 (Corruption conversion).
/// - Vicious Powder (Item 2886) -> Projectile 463 (Crimson conversion).
/// </summary>
public partial class Player
{
    public const int PowderUseTimeTicks = 15;
    public const float PowderShootSpeedPxPerTick = 4f;

    public int PowderThrowsForTest { get; private set; }

    private static readonly Dictionary<string, int> PowderProjectileTypes = new()
    {
        ["PurificationPowder"] = 10,
        ["VilePowder"] = 11,
        ["ViciousPowder"] = 463,
    };

    public void ResetPowdersForTest() => PowderThrowsForTest = 0;

    public bool IsPowderItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && PowderProjectileTypes.ContainsKey(itemId);

    private float PowderInitialSpeedPx(string itemId)
    {
        float speed = PowderShootSpeedPxPerTick;
        if (itemId == "PurificationPowder" && WorldPlan.InfectedSeed) speed *= 2.2f;
        return speed;
    }

    private bool TryUsePowder(string itemId)
    {
        if (!PowderProjectileTypes.TryGetValue(itemId, out int projectileType)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        float useSeconds = PowderUseTimeTicks / 60f;
        _useCooldown = Mathf.Max(_useCooldown, useSeconds);
        _swingDuration = useSeconds;
        _swingTimer = useSeconds;
        if (_camera3D == null || _main == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        var projectile = new PowderProjectile
        {
            Name = itemId + "Projectile",
            SourceItemId = itemId,
            ProjectileType = projectileType,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        projectile.Launch(forward * (PowderInitialSpeedPx(itemId) * PowderProjectile.VelocityScale));
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        PowderThrowsForTest++;
        PlayItemUseOrSound(itemId, "Item_1");
        return true;
    }

    /// <summary>Deterministic test/showcase hook: spawn a powder projectile without consuming an item.</summary>
    public PowderProjectile? SpawnPowderProjectileForTest(string itemId,
        Vector3 position, Vector3 directionWorld)
    {
        if (!PowderProjectileTypes.TryGetValue(itemId, out int projectileType)) return null;
        Main? main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        Vector3 velocity = directionWorld.LengthSquared() > 0.0001f
            ? directionWorld.Normalized() *
              (PowderInitialSpeedPx(itemId) * PowderProjectile.VelocityScale)
            : Vector3.Zero;
        var projectile = new PowderProjectile
        {
            Name = itemId + "Projectile",
            SourceItemId = itemId,
            ProjectileType = projectileType,
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = position;
        projectile.Launch(velocity);
        return projectile;
    }
}
