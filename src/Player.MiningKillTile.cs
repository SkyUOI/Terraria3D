using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    /// <summary>Deterministic WorldGen.genRand hooks for KillTile side-effect rolls (-1 = random).</summary>
    public int CobwebWallRollOverrideForTest { get; set; } = -1;
    public int CrispyHoneyLavaRollOverrideForTest { get; set; } = -1;
    public int AshCascadeRollOverrideForTest { get; set; } = -1;
    public int HiveHoneyRollOverrideForTest { get; set; } = -1;
    public int HiveBeeRollOverrideForTest { get; set; } = -1;
    public int HiveBeeCountRollOverrideForTest { get; set; } = -1;
    public int HiveBeeTypeRollOverrideForTest { get; set; } = -1;
    public int RemixIceWaterRollOverrideForTest { get; set; } = -1;

    public int LastAshCascadeBrokenCount { get; private set; }
    public int LastAshBallProjectileCount { get; private set; }

    /// <summary>Deterministic WorldGen.KillTile_GetItemDrops case 187 roll (-1 = random).</summary>
    public int SwordShrineDropRollOverrideForTest { get; set; } = -1;

    /// <summary>
    /// Vanilla KillTile_GetItemDrops case 187 (frameX 918..970): Main.rand.Next(30) == 0
    /// drops Terragrim (4144), otherwise EnchantedSword (989).
    /// </summary>
    internal string RollSwordShrinePedestalDrop()
    {
        int roll = SwordShrineDropRollOverrideForTest >= 0
            ? SwordShrineDropRollOverrideForTest % 30
            : GD.RandRange(0, 29);
        return roll == 0 ? "Terragrim" : "EnchantedSword";
    }

    private static readonly Vector3I[] KillTileFaceDirs =
        [Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right, Vector3I.Forward, Vector3I.Back];

    private static int NextKillTileRoll(int maxExclusive, int forced)
    {
        if (maxExclusive <= 1) return 0;
        if (forced >= 0) return forced % maxExclusive;
        return GD.RandRange(0, maxExclusive - 1);
    }

    /// <summary>
    /// 2D tile.wall maps to mounted wall faces on the tile cell or on an adjacent solid
    /// backing whose face points into this cell.
    /// </summary>
    private bool HasWallIdAtOrFacingCell(Vector3I cell, string wallId)
    {
        var walls = _main?.Walls;
        if (walls == null) return false;
        foreach (Vector3I dir in KillTileFaceDirs)
        {
            if (walls.GetWallId(cell, dir) == wallId) return true;
            if (walls.GetWallId(cell + dir, -dir) == wallId) return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla KillTile tile 51 Cobweb: drops item 150 unless backed by wall 62
    /// (SpiderWallUnsafe) and genRand.Next(4) != 0. Cobweb is routed through CutPlant.
    /// </summary>
    private bool CutCobweb(VoxelTool tool, Vector3I voxelPos)
    {
        if (_main?.Terrain == null) return false;
        bool hasSpiderWall = HasWallIdAtOrFacingCell(voxelPos, MiningKillTileRules.SpiderWallId);
        int roll = NextKillTileRoll(4, CobwebWallRollOverrideForTest);
        bool suppressDrop = MiningKillTileRules.ShouldSuppressCobwebItem(hasSpiderWall, roll);
        RemoveTerrainCell(tool, voxelPos);
        Vector3 center = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SoundManager.PlayTileImpact(MiningKillTileRules.CobwebTileId, true, center);
        MiningDust.Spawn(_main, center, MiningKillTileRules.CobwebTileId, true,
            MiningKillTileRules.CobwebBlockId);
        if (!suppressDrop)
            SpawnWorldDrop("Cobweb", 1, center);
        return true;
    }

    /// <summary>
    /// Shared post-remove hook for normal pickaxe/explosive-free block breaks in
    /// HitVoxelWithTool and MineVoxelAt. Cobweb is handled earlier in CutPlant.
    /// </summary>
    private void HandleMinedBlockDropsAndSpecials(VoxelTool tool, Vector3I cell, string blockId)
    {
        if (blockId == MiningKillTileRules.CobwebBlockId) return;
        if (blockId == MiningKillTileRules.HiveBlockId)
        {
            BreakHiveBlock(cell);
            return;
        }
        if (blockId == WildLifeCrystalBlockRules.BlockId)
        {
            // Vanilla 2x2 tile 12: breaking any of the four cells removes the entire heart
            // while KillTile drops exactly one LifeCrystal.
            var remaining = new List<Vector3I>();
            WildLifeCrystalBlockRules.CollectNearbyCrystalCells(tool, cell, remaining);
            foreach (Vector3I other in remaining)
            {
                if (!WildLifeCrystalBlockRules.IsModel((int)tool.GetVoxel(other))) continue;
                RemoveTerrainCell(tool, other);
            }
        }
        string? dropId = Blocks.DropItemId(blockId);
        if (!string.IsNullOrEmpty(dropId))
            SpawnTileDrop(dropId, 1, cell);
        ApplyKillTileSpecialEffects(tool, cell, blockId);
    }

    /// <summary>
    /// Vanilla KillTile_GetItemDrops case 225: 1/3 honey (no drop); otherwise drop Hive
    /// and 1/2 chance to spawn 1-2 Bee/BeeSmall enemies at the bottom center of the tile.
    /// </summary>
    private void BreakHiveBlock(Vector3I cell)
    {
        int honeyRoll = NextKillTileRoll(3, HiveHoneyRollOverrideForTest);
        if (MiningKillTileRules.ShouldHiveConvertToHoney(honeyRoll))
        {
            _main?.FluidSystem?.SetSimulationCell(cell, FluidType.Honey,
                MiningKillTileRules.HoneyFillLevel);
            return;
        }
        SpawnTileDrop("Hive", 1, cell);
        int beeRoll = NextKillTileRoll(2, HiveBeeRollOverrideForTest);
        if (!MiningKillTileRules.ShouldHiveSpawnBees(beeRoll)) return;
        int count = MiningKillTileRules.HiveBeeCount(
            NextKillTileRoll(3, HiveBeeCountRollOverrideForTest));
        var spawn = _main?.SpawnManager;
        if (spawn == null || _main?.Terrain == null) return;
        float pxToWorld = Constants.BlockSize / 16f;
        float pxPerTickToWorldPerSec = pxToWorld * 60f;
        // Vanilla spawn point: x*16+8, y*16+15 (tile bottom center).
        Vector3 spawnPos = _main.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0.05f, 0.5f));
        for (int i = 0; i < count; i++)
        {
            int typeRoll = NextKillTileRoll(2, HiveBeeTypeRollOverrideForTest);
            string typeId = MiningKillTileRules.HiveBeeType(typeRoll);
            Vector3 velocity = new Vector3(
                GD.RandRange(-200, 200),
                GD.RandRange(-200, 200),
                0f) * 0.002f * pxPerTickToWorldPerSec;
            spawn.SpawnTileBreakEnemy(typeId, spawnPos, velocity);
        }
    }

    private void ApplyKillTileSpecialEffects(VoxelTool tool, Vector3I cell, string blockId)
    {
        if (blockId == "HellstoneOre")
        {
            if (MiningKillTileRules.ShouldFillLavaOnHellstoneBreak(
                    MiningSystem.MiningHitContext.ForVoxel(cell).Underworld))
                FillKillTileLava(cell);
            return;
        }
        if (blockId == "CrispyHoneyBlock")
        {
            if (WorldPlan.GetGoodWorld)
            {
                int roll = NextKillTileRoll(2, CrispyHoneyLavaRollOverrideForTest);
                if (MiningKillTileRules.ShouldFillLavaOnCrispyHoneyBreak(true, roll))
                    FillKillTileLava(cell);
            }
            return;
        }
        if (blockId == "AshBlock" && WorldPlan.GetGoodWorld)
        {
            TriggerAshBlockCascade(tool, cell);
            return;
        }
        if (MiningKillTileRules.IsRemixIceWaterBlock(blockId) &&
            WorldPlan.GetGoodWorld && WorldPlan.RemixWorld && !WorldPlan.DrunkWorld)
        {
            int roll = NextKillTileRoll(2, RemixIceWaterRollOverrideForTest);
            if (MiningKillTileRules.ShouldFillWaterOnRemixIceBreak(
                    true, true, false, roll))
                FillKillTileWater(cell);
        }
    }

    private void FillKillTileLava(Vector3I cell) =>
        _main?.FluidSystem?.SetSimulationCell(cell, FluidType.Lava, MiningKillTileRules.LavaFillLevel);

    private void FillKillTileWater(Vector3I cell) =>
        _main?.FluidSystem?.SetSimulationCell(cell, FluidType.Water,
            MiningKillTileRules.RemixIceWaterFillLevel);

    /// <summary>
    /// Vanilla WorldGen.KillTile For the Worthy tile 57 branch: 2D 8-neighborhood maps
    /// to the 3D 6 face neighbors; each supported-free Ash neighbor breaks with noItem on
    /// genRand.Next(2) == 0 and spawns Projectile 40 (AshBallFalling), recursively chaining.
    /// </summary>
    private void TriggerAshBlockCascade(VoxelTool tool, Vector3I origin)
    {
        if (_main?.Terrain == null) return;
        LastAshCascadeBrokenCount = 0;
        LastAshBallProjectileCount = 0;
        var visited = new HashSet<Vector3I> { origin };
        var queue = new Queue<Vector3I>();
        queue.Enqueue(origin);
        const int maxCascade = 512;
        while (queue.Count > 0 && LastAshCascadeBrokenCount < maxCascade)
        {
            Vector3I cur = queue.Dequeue();
            foreach (Vector3I dir in KillTileFaceDirs)
            {
                if (LastAshCascadeBrokenCount >= maxCascade) break;
                Vector3I next = cur + dir;
                if (!visited.Add(next)) continue;
                int model = (int)tool.GetVoxel(next);
                if (model <= 0) continue;
                bool isAsh = Blocks.Id(model) == "AshBlock";
                if (!isAsh) continue;
                int belowModel = (int)tool.GetVoxel(next + Vector3I.Down);
                bool solidBelow = belowModel > 0 && Blocks.IsSolidModel(belowModel);
                int roll = NextKillTileRoll(2, AshCascadeRollOverrideForTest);
                if (!MiningKillTileRules.ShouldAshCascade(WorldPlan.GetGoodWorld, true, solidBelow, roll))
                    continue;
                RemoveTerrainCell(tool, next);
                Vector3 center = _main.Terrain.ToGlobal((Vector3)next + Vector3.One * 0.5f);
                SoundManager.PlayTileImpact(MiningKillTileRules.AshTileId, true, center);
                MiningDust.Spawn(_main, center, MiningKillTileRules.AshTileId, true, "AshBlock");
                SpawnAshBallFalling(next);
                LastAshCascadeBrokenCount++;
                queue.Enqueue(next);
            }
        }
    }

    private void SpawnAshBallFalling(Vector3I cell)
    {
        if (_main?.Terrain == null || _main?.SpawnManager == null ||
            _main.Network?.IsClient == true)
            return;
        float pxToWorld = Constants.BlockSize / 16f;
        Vector3 origin = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        // Vanilla Projectile 40: width/height 10, velocity (0, 0.41 px/tick) in Y-down 2D,
        // AI_010 gravity 0.41 px/tick^2 and damage 15.
        Vector3 velocity = Vector3.Down * (0.41f * 60f * pxToWorld);
        float gravity = 0.41f * 60f * 60f * pxToWorld;
        var projectile = _main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, new Color(0.42f, 0.42f, 0.45f), 15,
            radius: 5f * pxToWorld, lifeSeconds: 10f, target: this,
            spriteName: "Projectile_40", spriteFrames: 1,
            spritePixel: pxToWorld, spriteFps: 8f, disableTerrainCollision: false);
        projectile.ArcGravity = gravity;
        LastAshBallProjectileCount++;
    }
}
