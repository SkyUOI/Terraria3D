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
                    if (id is "Leaves" or "PineTreeBlock" or "AshGrass")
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
        return true;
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
