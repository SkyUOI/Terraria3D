using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 fertilizer consumables:
/// - Fertilizer (Item 5438) -> Projectile 1019, useTime/useAnimation 15, shootSpeed 3,
///   consumable, noMelee, UseSound Item_1, treeHeightAddon 0.
/// - Super Fertilizer / Infused Fertilizer (Item 5518) -> Projectile 1051, same stats,
///   treeHeightAddon 15 for taller instant trees.
/// </summary>
public partial class Player
{
    public const int FertilizerUseTimeTicks = 15;
    public const float FertilizerShootSpeedPxPerTick = 3f;

    public int FertilizerThrowsForTest { get; private set; }

    private sealed class FertilizerItemSpec
    {
        public bool IsSuper;
    }

    private static readonly Dictionary<string, FertilizerItemSpec> FertilizerItems = new()
    {
        ["Fertilizer"] = new() { IsSuper = false },
        ["SuperFertilizer"] = new() { IsSuper = true },
    };

    public void ResetFertilizersForTest() => FertilizerThrowsForTest = 0;

    public bool IsFertilizerItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && FertilizerItems.ContainsKey(itemId);

    private bool TryUseFertilizer(string itemId)
    {
        if (!FertilizerItems.TryGetValue(itemId, out var spec)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        float useSeconds = FertilizerUseTimeTicks / 60f * useSpeedMult;
        _useCooldown = Mathf.Max(_useCooldown, useSeconds);
        _swingDuration = useSeconds;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        _ = CreateFertilizerProjectile(spec, origin,
            forward * (FertilizerShootSpeedPxPerTick * FertilizerProjectile.VelocityScale));
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        FertilizerThrowsForTest++;
        PlayItemUseOrSound(itemId, "Item_1");
        return true;
    }

    private FertilizerProjectile? CreateFertilizerProjectile(FertilizerItemSpec spec,
        Vector3 position, Vector3 velocityWorldPerSecond)
    {
        Main? main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        var projectile = new FertilizerProjectile
        {
            Name = spec.IsSuper ? "SuperFertilizerProjectile" : "FertilizerProjectile",
            SourceItemId = spec.IsSuper ? "SuperFertilizer" : "Fertilizer",
            IsSuperFertilizer = spec.IsSuper,
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = position;
        projectile.Launch(velocityWorldPerSecond);
        return projectile;
    }

    /// <summary>Deterministic test/showcase hook: spawn a fertilizer projectile without consuming an item.</summary>
    public FertilizerProjectile? SpawnFertilizerProjectileForTest(string itemId,
        Vector3 position, Vector3 directionWorld)
    {
        if (!FertilizerItems.TryGetValue(itemId, out var spec)) return null;
        Vector3 dir = directionWorld.LengthSquared() > 0.0001f
            ? directionWorld.Normalized() : Vector3.Forward;
        return CreateFertilizerProjectile(spec, position,
            dir * (FertilizerShootSpeedPxPerTick * FertilizerProjectile.VelocityScale));
    }
}
