using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    private readonly Queue<int> _treeShakeRollQueueForTest = new();

    /// <summary>Vanilla WorldGen.ShakeTree roll override: -1 uses random rolls.</summary>
    public int TreeShakeRollOverrideForTest { get; set; } = -1;
    public int TreeShakeGoldCritterRollOverrideForTest { get; set; } = -1;

    public void SetTreeShakeRollQueueForTest(int[]? rolls)
    {
        _treeShakeRollQueueForTest.Clear();
        if (rolls == null) return;
        foreach (int roll in rolls) _treeShakeRollQueueForTest.Enqueue(roll);
    }

    private int NextTreeShakeRoll(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        if (_treeShakeRollQueueForTest.Count > 0)
            return Math.Clamp(_treeShakeRollQueueForTest.Dequeue(), minInclusive, maxExclusive - 1);
        if (TreeShakeRollOverrideForTest >= 0)
            return minInclusive + TreeShakeRollOverrideForTest % (maxExclusive - minInclusive);
        return GD.RandRange(minInclusive, maxExclusive - 1);
    }

    /// <summary>
    /// Vanilla WorldGen.ShakeTree triggered from KillTile(fail:true) on partial axe hits.
    /// Requires a leafy top above the trunk; item drops and available critter/enemy spawns
    /// are produced from TreeShakeRules.Roll.
    /// </summary>
    private bool TryShakeTree(VoxelTool tool, Vector3I hitCell)
    {
        if (_main?.Terrain == null || _main.SpawnManager == null) return false;
        int hitModel = (int)tool.GetVoxel(hitCell);
        if (hitModel <= 0 || !Blocks.IsTreeTrunk(Blocks.Id(hitModel))) return false;

        Vector3I baseCell = hitCell;
        while (true)
        {
            Vector3I below = baseCell + Vector3I.Down;
            int model = (int)tool.GetVoxel(below);
            if (model <= 0 || !Blocks.IsTreeTrunk(Blocks.Id(model))) break;
            baseCell = below;
        }
        string baseBlock = Blocks.Id((int)tool.GetVoxel(baseCell));
        int groundTileId = -1;
        Vector3I probe = baseCell + Vector3I.Down;
        for (int guard = 0; guard < 64; guard++, probe += Vector3I.Down)
        {
            int model = (int)tool.GetVoxel(probe);
            if (model <= 0) continue;
            string id = Blocks.Id(model);
            if (Blocks.IsTreeTrunk(id)) continue;
            groundTileId = Blocks.TileId(id);
            break;
        }
        TreeKind kind = TreeDropRules.ResolveTreeKind(baseBlock, groundTileId);
        if (kind == TreeKind.None) return false;

        Vector3I topCell = baseCell;
        while (true)
        {
            Vector3I above = topCell + Vector3I.Up;
            int model = (int)tool.GetVoxel(above);
            if (model <= 0 || !Blocks.IsTreeTrunk(Blocks.Id(model))) break;
            topCell = above;
        }
        bool leafy = false;
        for (int dx = -2; dx <= 2 && !leafy; dx++)
            for (int dz = -2; dz <= 2 && !leafy; dz++)
                for (int dy = -2; dy <= 3; dy++)
                {
                    int model = (int)tool.GetVoxel(topCell + new Vector3I(dx, dy, dz));
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (Blocks.IsTreeFoliage(id) || id == "AshGrass")
                    {
                        leafy = true;
                        break;
                    }
                }
        if (!leafy) return false;

        bool day = !_main.IsNight;
        bool raining = _main.WorldEvents?.IsRaining == true;
        bool windy = Math.Abs(_main.WorldEvents?.WindSpeedCurrent ?? 0f) >= 0.4f;
        bool halloween = _main.IsHalloweenSeason;
        var ctx = new TreeShakeContext(
            Tree: kind,
            Day: day,
            Raining: raining,
            Windy: windy,
            Halloween: halloween,
            TenthAnniversary: WorldPlan.TenthAnniversaryWorld,
            Remix: WorldPlan.RemixWorld,
            GetGood: WorldPlan.GetGoodWorld,
            NotTheBees: WorldPlan.NotTheBeesWorld,
            Drunk: WorldPlan.DrunkWorld,
            PalmOasis: false,
            AshDeep: MiningSystem.MiningHitContext.ForVoxel(baseCell).Underworld);
        bool goldCritter = TreeShakeGoldCritterRollOverrideForTest >= 0
            ? TreeShakeGoldCritterRollOverrideForTest == 0
            : RollLuck(400) == 0;
        TreeShakeOutcome outcome = TreeShakeRules.Roll(ctx, NextTreeShakeRoll, goldCritter);
        Vector3 dropPos = _main.Terrain.ToGlobal((Vector3)baseCell + new Vector3(0.5f, 1.0f, 0.5f));
        foreach (TreeShakeDrop drop in outcome.Drops)
            SpawnWorldDrop(drop.ItemId, drop.Count, dropPos);
        foreach (TreeShakeSpawn spawn in outcome.Spawns)
            SpawnTreeShakeSpawn(spawn.NpcId, spawn.Count, spawn.Scatter, baseCell);
        foreach (int projectileId in outcome.Projectiles)
            SpawnTreeShakeProjectile(projectileId, topCell);
        return true;
    }

    /// <summary>
    /// Spawn one vanilla Tree Shake projectile outcome at the top of the shaken tree:
    /// 1136 TrapBomb (For the Worthy), 75 HappyBomb (Tenth Anniversary non-Remix),
    /// 655 BeeHive (Jungle). The 2D x axis maps to 3D X and z stays 0 to preserve
    /// vanilla horizontal bounce/rolling behavior.
    /// </summary>
    private BossHazardProjectile? SpawnTreeShakeProjectile(int projectileId, Vector3I topCell)
    {
        if (_main?.Terrain == null || _main.SpawnManager == null) return null;
        string? spriteName;
        Color color;
        bool hive = false;
        switch (projectileId)
        {
            case TreeShakeRules.TrapBombProjectileId:
                spriteName = "Projectile_1136";
                color = new Color(0.78f, 0.2f, 0.18f);
                break;
            case TreeShakeRules.HappyBombProjectileId:
                spriteName = "Projectile_75";
                color = new Color(1f, 0.78f, 0.28f);
                break;
            case TreeShakeRules.BeeHiveProjectileId:
                spriteName = "Projectile_655";
                color = new Color(0.95f, 0.7f, 0.18f);
                hive = true;
                break;
            default:
                return null;
        }
        float pxToWorld = Constants.BlockSize / 16f;
        float pxPerTickToWorldPerSec = pxToWorld * 60f;
        // Bombs spawn one cell above the top trunk (14px collision box); the 31px
        // BeeHive needs two cells of clearance so it does not overlap the trunk.
        Vector3 origin = _main.Terrain.ToGlobal((Vector3)topCell +
            new Vector3(0.5f, hive ? 2.5f : 1.5f, 0.5f));
        Vector3 velocity = hive
            ? Vector3.Zero
            : new Vector3(
                GD.RandRange(-100, 100) * 0.002f * pxPerTickToWorldPerSec,
                0f, 0f);
        float radiusPx = hive ? 15.5f : 11f;
        return _main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, color, damage: 0, radius: radiusPx * pxToWorld,
            lifeSeconds: 60f, target: this, spriteName: spriteName,
            spriteFrames: 1, spritePixel: pxToWorld, spriteFps: 8f,
            disableTerrainCollision: true);
    }

    /// <summary>Test/showcase helper: spawn one Tree Shake outcome projectile above a cell.</summary>
    public BossHazardProjectile? SpawnTreeShakeProjectileForTest(int projectileId, Vector3I topCell) =>
        SpawnTreeShakeProjectile(projectileId, topCell);

    /// <summary>
    /// Explosion terrain break for Tree Shake TrapBomb 1136 (vanilla Projectile.Kill_ExplodeTiles
    /// radius 4 tiles), mapped to a 3D voxel sphere of radius 4 cells. Protected tiles,
    /// dungeon bricks, wall 350, hardmode ores and CanKillTile support guards are preserved.
    /// </summary>
    public int ExplodeTreeShakeArea(Vector3 worldCenter, int radiusTiles = TreeShakeRules.TrapBombExplosionRadiusTiles)
    {
        if (_main?.Terrain == null || radiusTiles <= 0) return 0;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        Vector3 localCenter = _main.Terrain.ToLocal(worldCenter);
        bool hardmode = _main.IsHardmode;
        bool getGood = WorldPlan.GetGoodWorld;
        bool downedGolem = _main.IsBossDefeated("Golem");
        var centerCell = new Vector3I(
            Mathf.FloorToInt(localCenter.X),
            Mathf.FloorToInt(localCenter.Y),
            Mathf.FloorToInt(localCenter.Z));
        bool underworld = MiningSystem.MiningHitContext.ForVoxel(centerCell).Underworld;
        var targets = new List<Vector3I>();
        int radius = radiusTiles;
        int cx = centerCell.X;
        int cy = centerCell.Y;
        int cz = centerCell.Z;
        for (int x = cx - radius; x <= cx + radius; x++)
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int z = cz - radius; z <= cz + radius; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    Vector3 targetCenter = (Vector3)cell + Vector3.One * 0.5f;
                    if (targetCenter.DistanceTo(localCenter) >= radius) continue;
                    int model = (int)tool.GetVoxel(cell);
                    if (model == 0) continue;
                    string blockId = Blocks.Id(model);
                    if (string.IsNullOrEmpty(blockId) || blockId == "Air") continue;
                    int tileId = Blocks.TileId(blockId);
                    if (!TreeShakeRules.CanExplodeTile(tileId, hardmode, getGood,
                            downedGolem, underworld, explodeHardmodeOres: false))
                        continue;
                    if (!MiningSystem.CanKillTileAt(_main, tool, cell, blockId)) continue;
                    targets.Add(cell);
                }
        int removed = 0;
        foreach (var cell in targets)
        {
            int model = (int)tool.GetVoxel(cell);
            if (model == 0) continue;
            string blockId = Blocks.Id(model);
            RemoveTerrainCell(tool, cell);
            HandleMinedBlockDropsAndSpecials(tool, cell, blockId);
            removed++;
        }
        return removed;
    }

    public int LastTreeShakeHiveDropCount { get; private set; }

    /// <summary>
    /// Vanilla Projectile 655 death: dry collision spawns 2..5 Bee/BeeSmall enemies;
    /// dying in water/honey drops 2..5 Hive items (item 1124).
    /// </summary>
    public int BreakTreeShakeHive(Vector3 worldCenter, bool wet)
    {
        LastTreeShakeHiveDropCount = 0;
        if (_main?.SpawnManager == null) return 0;
        if (wet)
        {
            int honeyCount = GD.RandRange(2, 5);
            LastTreeShakeHiveDropCount = honeyCount;
            _main.SpawnManager.SpawnDroppedItem("Hive", honeyCount, worldCenter);
            return 0;
        }
        int beeCount = 2;
        for (int i = 0; i < 3; i++)
            if (GD.RandRange(0, 2) == 0) beeCount++;
        float pxToWorld = Constants.BlockSize / 16f;
        float pxPerTickToWorldPerSec = pxToWorld * 60f;
        int spawned = 0;
        for (int i = 0; i < beeCount; i++)
        {
            string typeId = GD.RandRange(0, 1) == 0 ? "Bee" : "BeeSmall";
            Vector3 velocity = new(
                GD.RandRange(-200, 200) * 0.002f * pxPerTickToWorldPerSec,
                GD.RandRange(-200, 200) * 0.002f * pxPerTickToWorldPerSec,
                0f);
            if (_main.SpawnManager.SpawnTileBreakEnemy(typeId, worldCenter, velocity) != null)
                spawned++;
        }
        return spawned;
    }

    private void SpawnTreeShakeSpawn(int npcId, int count, bool scatter, Vector3I baseCell)
    {
        var spawn = _main?.SpawnManager;
        if (spawn == null || _main?.Terrain == null) return;
        for (int i = 0; i < count; i++)
        {
            float ox = scatter ? (float)GD.RandRange(-2, 1) : 0f;
            float oz = scatter ? (float)GD.RandRange(-2, 1) : 0f;
            Vector3 pos = _main.Terrain.ToGlobal((Vector3)baseCell +
                new Vector3(0.5f + ox, 1.0f, 0.5f + oz));
            string? critter = npcId switch
            {
                74 => "Bird",
                299 => "Squirrel",
                538 => "SquirrelRed",
                611 => "Owl",
                671 => "ScarletMacaw",
                672 => "BlueMacaw",
                673 => "Toucan",
                674 => "YellowCockatiel",
                675 => "GrayCockatiel",
                603 => "Seagull2",
                654 => "Lavafly",
                653 => "HellButterfly",
                _ => null,
            };
            if (critter != null)
            {
                spawn.SpawnAmbientCritterForTest(critter, pos);
                continue;
            }
            string? enemy = npcId switch
            {
                301 => "Raven",
                210 => "Bee",
                211 => "BeeSmall",
                51 => "JungleBat",
                -22 => "Crimera",
                -11 => "EaterOfSouls",
                _ => null,
            };
            if (enemy != null)
                spawn.SpawnTileBreakEnemy(enemy, pos, new Vector3(0f, 1.0f, 0f));
        }
    }
}
