using Godot;
using Terraria3D.world;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    private MeshInstance3D? _banner;
    private bool _bannerSurface;
    public float BannerWind { get; private set; }
    public bool IsBanner => _banner != null;

    internal static bool SupportsBanner(int model) =>
        (Blocks.IsPlatformModel(model) || Blocks.IsSolidModel(model)) && Blocks.ShapeOf(model) <= 3;

    // Stored Position is the top attachment point, including the gap below
    // the project's quarter-tile platform deck (BlockPalette).
    internal static Vector3 Attachment(Main main, Vector3I top, int model)
    {
        float gap = Blocks.IsPlatformModel(model) ? (Blocks.ShapeOf(model) == 0 ? 0.75f : 0.25f) : 0;
        return main.Terrain.ToGlobal((Vector3)top + new Vector3(0.5f, 1 + gap, 0.5f));
    }

    internal static bool CanHang(Main main, Vector3I top)
    {
        if (!SupportsBanner(main.GetVoxelModel(top + Vector3I.Up))) return false;
        for (int i = 0; i < 3; i++)
        {
            var cell = top + Vector3I.Down * i;
            if (main.GetVoxelModel(cell) != 0 || FloorAt(main, cell) != null || main.Walls.MountedAt(cell) != null ||
                DoorReservesCell(main, cell) || CrateAt(main, cell) != null ||
                BannerAt(main, cell) != null || PlacedChest.At(main, cell) != null) return false;
        }
        foreach (var group in new[] { "placed_furniture", "placed_station", "placed_chest" })
            foreach (var obj in main.GetTree().GetNodesInGroup(group))
            {
                if (obj.GetParent() != main || obj.IsQueuedForDeletion()) continue;
                Vector3I? anchor = obj switch
                {
                    PlacedHouseItem f => f.VoxelPos,
                    PlacedStation s => s.VoxelPos,
                    PlacedChest c => c.VoxelPos,
                    _ => null,
                };
                if (anchor is { } pos && (Occupies(top, pos) || obj is PlacedHouseItem { IsBanner: true } && Occupies(pos, top)))
                    return false;
            }
        return true;
    }

    private static bool Occupies(Vector3I top, Vector3I cell) =>
        cell.X == top.X && cell.Z == top.Z && top.Y - cell.Y is >= 0 and < 3;

    internal static PlacedHouseItem? BannerAt(Main main, Vector3I cell)
    {
        foreach (var obj in main.GetTree().GetNodesInGroup("hanging_banners"))
            if (obj is PlacedHouseItem f && f.GetParent() == main && !f.IsQueuedForDeletion() && Occupies(f.VoxelPos, cell))
                return f;
        return null;
    }

    internal bool TakeBanner(Main main)
    {
        if (!IsBanner || IsQueuedForDeletion()) return false;
        main.MiningSystem?.ClearFurnitureDamage(VoxelPos, FurnitureId);
        var net = main.Network;
        if (IsSyncedFurniture(FurnitureId))
        {
            if (net is { SessionActive: true, IsClient: true })
                return net.RequestFurnitureRemove(VoxelPos, FurnitureId);
            if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1,
                    GlobalPosition + Vector3.Down * Constants.BlockSize) == null)
                return false;
            if (net is { SessionActive: true, IsHosting: true })
                net.NotifyHostFurnitureRemoved(VoxelPos, FurnitureId);
            QueueFree();
            return true;
        }
        if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1,
                GlobalPosition + Vector3.Down * Constants.BlockSize) == null)
            return false;
        QueueFree();
        return true;
    }

    internal static void SupportChanged(Main main, Vector3I cell, int model)
    {
        if (BannerAt(main, cell + Vector3I.Down) is not { } banner) return;
        if (SupportsBanner(model)) banner.GlobalPosition = Attachment(main, banner.VoxelPos, model);
        else banner.TakeBanner(main);
    }

    private static ShaderMaterial? _sharedBannerMaterial;

    private static ShaderMaterial SharedBannerMaterial() =>
        _sharedBannerMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://src/furniture/placed/banner.gdshader") };

    private void HangBanner(MeshInstance3D model)
    {
        _banner = model;
        float pin = model.GetAabb().End.Y;
        model.Position = Vector3.Down * (pin * model.Scale.Y);
        model.SetInstanceShaderParameter("pin_height", pin);
        model.MaterialOverride = SharedBannerMaterial();
        model.ExtraCullMargin = Constants.BlockSize;
        AddToGroup("hanging_banners");
        bool isCreatureBanner = BannerCatalog.Thresholds.ContainsKey(FurnitureId);
        if (isCreatureBanner) AddToGroup("creature_banners");
        if (GetParent() is Main bannerMain)
            bannerMain.SpatialIndex.RegisterBanner(this, isCreatureBanner);
        // Keep processing even below the surface: ambient wind stays surface-gated below, but
        // player WindGrid pushes must still sway hanging cloth as the player passes through it.
        _bannerSurface = BiomeDetector.GetDepthLayerAt(
            VoxelPos.X, VoxelPos.Y, VoxelPos.Z) == DepthLayer.Surface;
        SetProcess(true);
    }

    private bool Exposed(Main main)
    {
        for (int i = 0; i < 3; i++)
        {
            var cell = VoxelPos + Vector3I.Down * i;
            foreach (var normal in WallSystem.HorizontalNormals)
                if (main.Walls.HasWall(cell - normal, normal)) return false;
            if (main.FluidSystem.GetFluidAt(main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f)) != FluidType.None)
                return false;
        }
        return true;
    }

    private void UpdateBanner(Main main)
    {
        float push = main.Player?.BannerWindPush(VoxelPos) ?? 0f;
        float wind = main.WorldEvents.WindSpeedCurrent;
        float strength = Mathf.Clamp((Mathf.Abs(wind) - 0.08f) / 0.10f, 0, 1);
        bool ambientActive = strength > 0 && _bannerSurface;
        float cycle = 0f;
        if ((ambientActive || push != 0f) && Exposed(main))
        {
            float phase = (VoxelPos.X + VoxelPos.Y / 100) * 0.5f;
            float ambient = ambientActive
                ? (wind + 0.5f * Mathf.Cos(main.Walls.BannerPhase + phase)) * strength : 0f;
            cycle = ambient + push;
        }
        if (cycle == BannerWind) return;
        BannerWind = cycle;
        _banner!.SetInstanceShaderParameter("wind_cycle", cycle);
    }
}
