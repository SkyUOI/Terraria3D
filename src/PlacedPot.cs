using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.net;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla breakable pots (TileID.Pots = 28): 2x2 tiles anchored on solid ground
/// (WorldGen.PlacePot), destroyed by any pickaxe strike (CheckPot, min pick 0) and
/// supported by the tile below (CheckPot kills pots that lose their floor, 47907-48073).
/// Breaking rolls WorldGen.SpawnThingsFromPot loot through PotLoot — pots never drop
/// themselves. Compressed 3D mapping: a 2x2x2 voxel-cell PlacedHouseItem footprint like
/// fishing crates, with the revolved ClayPot-family models from scripts/voxel_batch/pots.py.
/// </summary>
public partial class PlacedHouseItem
{
    /// <summary>Vanilla pot style families placed in the compressed world; loot styles
    /// live in PotLoot and more families can be stamped later without code changes.</summary>
    public static readonly string[] PotModelIds =
        ["Pot", "PotSnow", "PotJungle", "PotCorrupt", "PotCrimson", "PotDesert"];

    /// <summary>
    /// Vanilla SpawnThingsFromPot style band base per family (WorldGen.cs:48155-48199).
    /// Loot is identical within a band, so the family base fully drives the rolls even
    /// after pots round-trip through the FurnitureDto save without a style field.
    /// </summary>
    public static int PotStyleFor(string? modelId) => modelId switch
    {
        "PotSnow" => 4,
        "PotJungle" => 7,
        "PotCorrupt" => 16,
        "PotCrimson" => 22,
        "PotDesert" => 34,
        _ => 0,
    };

    internal static bool IsPotFurniture(string? id) =>
        id != null && Array.IndexOf(PotModelIds, id) >= 0 && HasModel(id);

    /// <summary>Vanilla PlacePot support: a solid tile below both footprint columns.</summary>
    internal static bool PotSupported(Main main, Vector3I origin)
    {
        if (main.Terrain == null) return false;
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
            {
                var below = origin + new Vector3I(x, -1, z);
                if (main.GetVoxelModel(below) == 0) return false;
            }

        return true;
    }

    /// <summary>
    /// Worldgen placement gate (vanilla PlacePot: empty 2x2x2 air over solid ground).
    /// Regenerates the 2x3x2 site locally through the terrain Generator instead of
    /// querying live chunks — chunks far from spawn do not exist yet when EnsurePots
    /// runs during world load, so live GetVoxelModel reads return 0 and fail every site.
    /// </summary>
    internal static bool PotSiteClear(Main main, Vector3I origin)
    {
        if (main.Terrain == null) return false;
        using var generator = new Generator();
        using var buffer = new VoxelBuffer();
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        buffer.Create(2, 3, 2);
        generator.InitTerrain(buffer, new Vector3I(origin.X, origin.Y - 1, origin.Z), 0);
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
                if ((int)buffer.GetVoxel(x, 0, z, channel) == 0) return false; // solid 2x2 floor
        for (int x = 0; x < 2; x++)
            for (int y = 1; y < 3; y++)
                for (int z = 0; z < 2; z++)
                    if ((int)buffer.GetVoxel(x, y, z, channel) != 0) return false; // 2x2x2 air
        return true;
    }

    /// <summary>Node-level anchor/occupancy guards; independent of terrain state.</summary>
    private static bool PotAnchorsBlocked(Main main, Vector3I origin)
    {
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                {
                    var cell = origin + new Vector3I(x, y, z);
                    if (main.SpatialIndex.HasAnyAnchorAt(cell) ||
                        PlacedChest.At(main, cell) != null ||
                        PlacedStation.OccupiesCell(main, cell) ||
                        main.SpatialIndex.FindCrateAt(cell) != null ||
                        main.SpatialIndex.FindFloorModelAt(cell) != null ||
                        DoorReservesCell(main, cell) || BannerAt(main, cell) != null) return true;
                }

        return PotAt(main, origin) != null;
    }

    internal static PlacedHouseItem? SpawnPot(Main main, Vector3I origin, string modelId)
    {
        if (!IsPotFurniture(modelId) || main.Terrain == null) return null;
        if (!PotSiteClear(main, origin) || PotAnchorsBlocked(main, origin)) return null;
        var pot = new PlacedHouseItem
        {
            FurnitureId = modelId,
            VoxelPos = origin,
            Position = main.Terrain.ToGlobal((Vector3)origin + new Vector3(1f, 0f, 1f)),
        };
        main.AddChild(pot);
        return pot;
    }

    /// <summary>2x2x2 footprint lookup, mirroring PlacedHouseItem.CrateAt.</summary>
    internal static PlacedHouseItem? PotAt(Main main, Vector3I cell)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem pot || !IsPotFurniture(pot.FurnitureId) ||
                pot.GetParent() != main || pot.IsQueuedForDeletion()) continue;
            var offset = cell - pot.VoxelPos;
            if ((uint)offset.X < 2 && (uint)offset.Y < 2 && (uint)offset.Z < 2) return pot;
        }

        return null;
    }

    /// <summary>Pot persistence key for PotSites/BrokenPots ("x,y,z").</summary>
    internal string PotKey => $"{VoxelPos.X},{VoxelPos.Y},{VoxelPos.Z}";

    /// <summary>
    /// Vanilla CheckPot: any pickaxe strike destroys the pot instantly (min pick 0);
    /// loot rolls through SpawnThingsFromPot. Returns true when the pot shattered.
    /// </summary>
    internal bool TakePot(Main main)
    {
        if (IsQueuedForDeletion()) return false;
        main.MiningSystem?.ClearFurnitureDamage(VoxelPos, FurnitureId);
        if (main.Network is { SessionActive: true, IsClient: true })
        {
            QueueFree();
            main.Network.RequestPotRemove(VoxelPos);
            return true;
        }

        // Vanilla CheckPot loot rolls run on the authority (Main.netMode != 1).
        SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
        if (!RollAndSpawnPotLoot(main))
            return false;
        main.Persistence?.MarkPotBroken(PotKey);
        QueueFree();
        main.Network?.NotifyHostPotRemoved(VoxelPos);
        return true;
    }

    /// <summary>Host/single-player loot roll; clients roll nothing.</summary>
    private bool RollAndSpawnPotLoot(Main main)
    {
        Player? player = main.Player;
        var terrain = main.Terrain;
        if (main.SpawnManager == null || terrain == null) return false;

        var ctx = new PotLoot.Context
        {
            Next = (min, max) => max <= min ? min : (int)GD.RandRange(min, max - 1),
            Depth = PotDepthBandFor(terrain, VoxelPos),
            PotStyle = PotStyleFor(FurnitureId),
            HardMode = WorldPlan.HardmodeActive,
            ExpertMode = main.WorldDifficulty is "Expert" or "Master" or "Legendary",
            DedicatedServer = ServerRuntime.IsServerMode,
            DontStarveWorld = WorldPlan.DontStarveWorld,
            VampireWorld = WorldPlan.VampireWorld,
            HasDungeonWall = HasDungeonWallAt(main, VoxelPos),
            InLiquid = main.FluidSystem?.GetFluidAt(
                terrain.ToGlobal((Vector3)VoxelPos + new Vector3(1f, 1f, 1f) * Constants.BlockSize)) != FluidType.None,
            PlayerHurt = player != null && player.Health < player.EffectiveMaxHealth,
            TorchCount = CountPlayerTorches(player),
        };
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            var zones = player.GetActiveBiomes();
            ctx.ZoneHallow = zones.Contains("Hallow");
            ctx.ZoneCorrupt = zones.Contains("Corruption");
            ctx.ZoneCrimson = zones.Contains("Crimson");
            ctx.ZoneGlowshroom = zones.Contains("Glowshroom") || zones.Contains("Mushroom");
        }

        ctx.LuckRoll = range => player != null && GodotObject.IsInstanceValid(player)
            ? player.RollLuck(range)
            : ctx.Next(0, range);

        ctx.DownedBoss1 = main.IsBossDefeated("EyeOfCthulhu");
        ctx.DownedBoss2 = main.IsBossDefeated("EaterOfWorlds") || main.IsBossDefeated("BrainOfCthulhu");
        ctx.DownedBoss3 = main.IsBossDefeated("Skeletron");
        ctx.DownedMechBoss1 = main.IsBossDefeated("TheDestroyer");
        ctx.DownedMechBoss2 = main.IsBossDefeated("TheTwins");
        ctx.DownedMechBoss3 = main.IsBossDefeated("SkeletronPrime");
        ctx.DownedPlantBoss = main.IsBossDefeated("Plantera");
        ctx.DownedQueenBee = main.IsBossDefeated("QueenBee");
        ctx.DownedGolemBoss = main.IsBossDefeated("Golem");
        ctx.DownedPirates = main.IsPirateInvasionDefeated();
        ctx.DownedGoblins = main.DownedGoblinsFlag;
        ctx.DownedFrost = main.DownedFrost;

        PotLoot.Result loot = PotLoot.Roll(ctx);
        if (loot.CoinPortal)
        {
            CoinPortalProjectile.Spawn(main, GlobalPosition + Vector3.Up * Constants.BlockSize);
            return true;
        }

        Vector3 center = GlobalPosition + Vector3.Up * Constants.BlockSize;
        foreach (var (itemId, amount) in loot.Drops)
            if (main.SpawnManager.SpawnDroppedItem(itemId, amount, center) == null)
                return false;
        return true;
    }

    /// <summary>
    /// Vanilla band mapping (WorldGen.cs:48145-48149) onto compressed depth: Surface +
    /// Underground (dirt) &lt;= 100, upper half of Cavern to 250, lower half to the
    /// underworld line, else Underworld.
    /// </summary>
    internal static PotLoot.PotDepthBand PotDepthBandFor(VoxelTerrain terrain, Vector3I voxelPos)
    {
        int surface = BiomeDetector.GetSurfaceHeight(voxelPos.X, voxelPos.Z);
        int depth = surface - voxelPos.Y;
        int underworldLimit = WorldPlan.UnderworldBaseDepth - 56;
        if (depth <= 100)
            return PotLoot.PotDepthBand.Surface;
        if (depth <= (100 + underworldLimit) / 2)
            return PotLoot.PotDepthBand.UpperCavern;
        return depth <= underworldLimit
            ? PotLoot.PotDepthBand.LowerCavern
            : PotLoot.PotDepthBand.Underworld;
    }

    /// <summary>Vanilla TileID.Sets.Torches inventory sum over the 50 main slots.</summary>
    internal static int CountPlayerTorches(Player? player)
    {
        if (player?.Inventory?.Main == null) return 0;
        int count = 0;
        foreach (var stack in player.Inventory.Main)
        {
            if (stack.IsEmpty || stack.ItemId == null) continue;
            if (stack.ItemId == "Torch" || stack.ItemId.EndsWith("Torch", StringComparison.Ordinal))
                count += stack.Amount;
        }

        return count;
    }

    /// <summary>Vanilla Main.wallDungeon: dungeon or Lihzahrd wall faces at the pot cell.</summary>
    internal static bool HasDungeonWallAt(Main main, Vector3I cell)
    {
        if (main.Walls == null) return false;
        foreach (var normal in new[]
                 {
                     Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back,
                 })
        {
            if (!main.Walls.HasWall(cell, normal)) continue;
            string wallId = main.Walls.GetWallId(cell, normal);
            if (WallCatalog.TryGetWallId(wallId, out int wallType) &&
                WallSystem.IsDungeonWallType(wallType))
                return true;
        }

        return false;
    }
}
