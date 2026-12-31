using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla builder/mechanical utility accessories and recall/travel items:
/// Toolbelt/Toolbox ranges, Ruler/WireKite ruler lines, Mechanical Ruler grid,
/// Mechanical Lens improved wire vision, Cell Phone / Shellphone / Magic Conch /
/// Demon Conch teleports and Shellphone destination cycling.
/// </summary>
public partial class Player
{
    private bool _rulerGridTestTarget;
    private Vector3I _rulerGridTestCell;
    private Vector3I _rulerGridTestNormal;

    public int CellPhoneUses { get; private set; }
    public int ShellphoneUses { get; private set; }
    public int MagicConchUses { get; private set; }
    public int DemonConchUses { get; private set; }
    public int ShellphoneCycles { get; private set; }
    public string LastShellphoneVariant { get; private set; } = string.Empty;

    private (bool Wires, bool Line, bool Grid) ComputeMechanicalVision()
    {
        bool wires = false, line = false, grid = false;
        foreach (string id in InfoCarriedItemIds())
        {
            if (id is "MechanicalLens" or "WireKite") wires = true;
            if (id is "Ruler" or "WireKite") line = true;
            if (id is "LaserRuler" or "WireKite") grid = true;
        }
        return (wires, line, grid);
    }

    /// <summary>Vanilla Player.InfoAccMechShowWires (Mechanical Lens / Wire Kite).</summary>
    public bool InfoAccMechShowWires => ComputeMechanicalVision().Wires;

    /// <summary>Vanilla Player.rulerLine (Ruler / Wire Kite carried).</summary>
    public bool RulerLineActive => ComputeMechanicalVision().Line;

    /// <summary>Vanilla Player.rulerGrid (Mechanical Ruler / Wire Kite carried).</summary>
    public bool RulerGridActive => ComputeMechanicalVision().Grid;

    public bool IsInOceanBiome
    {
        get
        {
            if (_main?.Terrain == null) return false;
            return WorldPlan.IsInOceanBandVoxelX(_main.Terrain.ToLocal(GlobalPosition).X);
        }
    }

    public bool IsInUnderworldLayer
    {
        get
        {
            if (_main?.Terrain == null) return false;
            var voxel = (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
            return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld;
        }
    }

    public void SetRulerGridTargetForTest(Vector3I cell, Vector3I normal)
    {
        _rulerGridTestTarget = true;
        _rulerGridTestCell = cell;
        _rulerGridTestNormal = normal;
    }

    public void ClearRulerGridTargetForTest() => _rulerGridTestTarget = false;

    public bool TryGetRulerGridTarget(out Vector3I solidCell, out Vector3I normal)
    {
        solidCell = default;
        normal = default;
        if (!RulerGridActive) return false;
        if (_rulerGridTestTarget)
        {
            solidCell = _rulerGridTestCell;
            normal = _rulerGridTestNormal;
            return normal != Vector3I.Zero;
        }
        int tileBoost = TileInteractionBoost(null, placement: true);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(tileBoost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, tileBoost)) return false;
        solidCell = hit.Position;
        normal = hit.PreviousPosition - hit.Position;
        return normal != Vector3I.Zero;
    }

    public bool UseCellPhoneTeleport()
    {
        if (_main?.Terrain == null) return false;
        PrepareSpawn();
        Enable = true;
        CellPhoneUses++;
        LastTeleportDestination = GlobalPosition;
        PlayItemUseOrSound("CellPhone", "Item_6", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 90f / 60f);
        return true;
    }

    public bool UseShellphoneTeleport(string itemId)
    {
        if (_main?.Terrain == null) return false;
        switch (itemId)
        {
            case "Shellphone":
            case "ShellphoneDummy":
            case "ShellphoneSpawn":
                PrepareSpawn();
                Enable = true;
                break;
            case "ShellphoneOcean":
                if (!TryFindOceanTeleportDestination(out var ocean)) return false;
                TeleportToPosition(ocean, waitForTerrain: true);
                break;
            case "ShellphoneHell":
                if (!TryFindUnderworldTeleportDestination(out var hell)) return false;
                TeleportToPosition(hell, waitForTerrain: true);
                break;
            default:
                return false;
        }
        ShellphoneUses++;
        LastTeleportDestination = GlobalPosition;
        PlayItemUseOrSound(itemId, "Item_6", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 90f / 60f);
        return true;
    }

    public bool UseMagicConch()
    {
        if (_main?.Terrain == null) return false;
        if (!TryFindOceanTeleportDestination(out var target)) return false;
        TeleportToPosition(target, waitForTerrain: true);
        MagicConchUses++;
        LastTeleportDestination = GlobalPosition;
        PlayItemUseOrSound("MagicConch", "Item_6", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 90f / 60f);
        return true;
    }

    public bool UseDemonConch()
    {
        if (_main?.Terrain == null) return false;
        if (!TryFindUnderworldTeleportDestination(out var target)) return false;
        TeleportToPosition(target, waitForTerrain: true);
        DemonConchUses++;
        LastTeleportDestination = GlobalPosition;
        PlayItemUseOrSound("DemonConch", "Item_6", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 90f / 60f);
        return true;
    }

    private bool TryFindOceanTeleportDestination(out Vector3 target)
    {
        target = GlobalPosition;
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        int side = local.X >= 0f ? 1 : -1;
        int bandCenter = side * (WorldPlan.OceanStartX + WorldPlan.OceanBandWidthVoxels / 2);
        int zCenter = Mathf.RoundToInt(local.Z);
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int x = bandCenter + (attempt % 5 - 2) * 3;
            int z = zCenter + (attempt / 5 - 3) * 8;
            if (!WorldPlan.IsInOceanBandVoxelX(x)) continue;
            int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
            var candidate = _main.Terrain.ToGlobal(
                new Vector3(x + 0.5f, surface + 1, z + 0.5f)) + Vector3.Up * 1.5f;
            if (_main.FluidSystem != null && _main.FluidSystem.GetFluidAt(candidate) != FluidType.None)
                continue;
            target = candidate;
            return true;
        }
        return false;
    }

    private bool TryFindUnderworldTeleportDestination(out Vector3 target)
    {
        target = GlobalPosition;
        if (_main?.Terrain == null) return false;
        int rock = _main.GetBlockModel("Stone");
        if (rock <= 0) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        int baseZ = Mathf.RoundToInt(local.Z);
        for (int attempt = 0; attempt < 768; attempt++)
        {
            int x = GD.RandRange(-100, 100);
            int z = baseZ + GD.RandRange(-100, 100);
            int surface = BiomeDetector.GetSurfaceHeight(x, z);
            int depth = GD.RandRange(412, 480);
            int y = surface - depth;
            if (WorldFeatures.Underground(x, y, z, depth, (ushort)rock) != 0) continue;
            if (WorldFeatures.Underground(x, y + 1, z, depth - 1, (ushort)rock) != 0) continue;
            if (WorldFeatures.Underground(x, y + 2, z, depth - 2, (ushort)rock) != 0) continue;
            if (WorldFeatures.Underground(x, y + 3, z, depth - 3, (ushort)rock) != 0) continue;
            if (WorldFeatures.Underground(x, y - 1, z, depth + 1, (ushort)rock) == 0) continue;
            target = _main.Terrain.ToGlobal(new Vector3(x + 0.5f, y, z + 0.5f)) + Vector3.Up * 1.5f;
            return true;
        }
        return false;
    }

    /// <summary>Vanilla Shellphone destination cycle: Home→Ocean→Underworld→Spawn→Home.</summary>
    public string CycleShellphone()
    {
        var stack = Inventory.SelectedItem;
        if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) return string.Empty;
        string next = stack.ItemId switch
        {
            "Shellphone" => "ShellphoneOcean",
            "ShellphoneOcean" => "ShellphoneHell",
            "ShellphoneHell" => "ShellphoneSpawn",
            "ShellphoneSpawn" => "Shellphone",
            "ShellphoneDummy" => "Shellphone",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(next)) return string.Empty;
        stack.ItemId = next;
        LastShellphoneVariant = next;
        ShellphoneCycles++;
        SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return next;
    }

    /// <summary>Right-click / alternate-use helper (called from UseAlternateItem).</summary>
    public bool TryCycleShellphoneSelected() => !string.IsNullOrEmpty(CycleShellphone());

    public string SelectedItemIdForTest => Inventory.SelectedItem?.ItemId ?? string.Empty;
}
