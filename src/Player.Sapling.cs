using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    /// <summary>
    /// Place Acorn (TileID 20), GemCorn (590), Sakura (595) or Yellow Willow (615) into an
    /// empty cell above solid ground using the vanilla ground-style frame mapping. The 3D
    /// 1x2 sapling is a tall cutout anchored in one voxel cell; cell+Up must be clear.
    /// </summary>
    public bool TryPlantSaplingAt(Vector3I cell, string itemId)
    {
        if (_main?.Terrain == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || selected.ItemId != itemId) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        int groundModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel)) return false;
        string groundId = Blocks.Id(groundModel);
        int groundTile = Blocks.TileId(groundId);
        SaplingProfile profile;
        if (itemId == TreeDropRules.AcornItemId)
        {
            if (!SaplingRules.TryAcornProfileForGroundTile(groundTile, out profile))
                return false;
        }
        else if (SaplingRules.TryGetSeedProfile(itemId, out profile))
        {
            // Vanilla generic PlaceTile for 590/595/615 accepts any solid support; growth
            // validates the matching Stone/Moss/Grass ground test later and Smart Cursor
            // only highlights growth-valid ground.
        }
        else
        {
            return false;
        }

        if (PlacedHouseItem.DoorAt(_main, cell) != null || PlacedHouseItem.FloorAt(_main, cell) != null ||
            PlacedChest.At(_main, cell) != null || PlacedHouseItem.CrateAt(_main, cell) != null ||
            PlacedHouseItem.BannerAt(_main, cell) != null || _main.Walls.MountedAt(cell) != null)
            return false;

        int existing = (int)tool.GetVoxel(cell);
        if (existing > 0)
        {
            if (Blocks.IsSaplingModel(existing) || !Blocks.IsCuttableModel(existing)) return false;
            if (!CutPlant(tool, cell)) return false;
            if ((int)tool.GetVoxel(cell) != 0) return false;
        }
        Vector3I aboveCell = cell + Vector3I.Up;
        int above = (int)tool.GetVoxel(aboveCell);
        if (above > 0)
        {
            if (!Blocks.IsCuttableModel(above)) return false;
            if (!CutPlant(tool, aboveCell)) return false;
            if ((int)tool.GetVoxel(aboveCell) != 0) return false;
        }

        Vector3 worldCenter = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        if (_main.FluidSystem != null)
        {
            foreach (Vector3 probe in new[] { worldCenter, worldCenter + Vector3.Up * 0.5f })
            {
                if (_main.FluidSystem.GetFluidAt(probe) != FluidType.None ||
                    _main.FluidSystem.GetSimulationLevelAt(probe) > 0)
                    return false;
            }
        }
        Vector3 delta = worldCenter - GlobalPosition;
        float halfW = GetBodyRadius() + 0.1f;
        float halfH = GetFeetOffsetY() + 0.05f;
        if (Mathf.Abs(delta.X) < halfW && Mathf.Abs(delta.Z) < halfW &&
            delta.Y > -halfH && delta.Y < halfH + Constants.BlockSize)
            return false;

        int model = Blocks.Model(profile.BlockId);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        _main.Trees?.NotifyBlockChanged(cell, model);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }

    /// <summary>Vanilla Check1x2 support check for a sapling anchor cell.</summary>
    private bool IsSaplingSupportValid(VoxelTool tool, Vector3I cell, int model)
    {
        if (!SaplingRules.TryGetProfileForModel(model, out var profile)) return false;
        int groundModel = (int)tool.GetVoxel(cell + Vector3I.Down);
        if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel)) return false;
        if (profile.TileId == SaplingRules.SaplingsTileId)
            return SaplingRules.GroundMatches(profile, Blocks.TileId(Blocks.Id(groundModel)));
        return true;
    }

    /// <summary>
    /// Cut/remove a sapling. Vanilla common saplings are 1x2 objects without a
    /// KillTile_GetItemDrops case, so breaking one yields no item.
    /// </summary>
    private bool CutSaplingAt(VoxelTool tool, Vector3I cell)
    {
        if (_main?.Terrain == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (!Blocks.IsSaplingModel(model)) return false;
        Vector3 center = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        RemoveTerrainCell(tool, cell);
        _main.Trees?.NotifyBlockChanged(cell, 0);
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }
}
