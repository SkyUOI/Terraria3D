using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

public partial class Player
{
    /// <summary>Deterministic WorldGen.KillTile_DropBait roll hooks (-1 = random).</summary>
    public int BaitWormRollOverrideForTest { get; set; } = -1;
    public int BaitGrasshopperRollOverrideForTest { get; set; } = -1;
    public int BaitCrawlerRollOverrideForTest { get; set; } = -1;
    public int BaitAshCritterRollOverrideForTest { get; set; } = -1;
    public int BaitCrawlerSluggyRollForTest { get; set; } = -1;
    public int BaitCrawlerBuggyRollForTest { get; set; } = -1;
    public int BaitAshSubtypeRollForTest { get; set; } = -1;
    /// <summary>Override Player.RollLuck(400) for gold critter replacement; 0 = gold, &gt;0 = normal.</summary>
    public int BaitGoldRollOverrideForTest { get; set; } = -1;

    public int LastBaitWormDenominatorForTest { get; private set; }
    public int LastBaitGrasshopperDenominatorForTest { get; private set; }
    public int LastBaitCrawlerDenominatorForTest { get; private set; }
    public int LastBaitAshCritterDenominatorForTest { get; private set; }
    public int LastBaitLuckyCloverDenominatorForTest { get; private set; }

    /// <summary>
    /// Vanilla tile frameX &gt;= 108 mapping for 3D plant models: tile 3 flowers,
    /// tile 61 JunglePlants and tile 637 AshPlants flower frames 6..10.
    /// </summary>
    private static int AshPlantModelIndex(int frame)
    {
        string name = frame <= 0 ? "ashplants" : $"ashplants_f{frame}";
        return Blocks.Library.GetModelIndexFromResourceName(name);
    }

    private static bool IsBaitFlowerFrame(string blockId, int model)
    {
        if (blockId == "HallowedPlants") return Blocks.IsHallowedPlantsFlowerModel(model);
        if (blockId is "YellowMarigold" or "SkyBlueFlower" or "JungleRose") return true;
        if (blockId != "AshPlants") return false;
        for (int frame = 6; frame < BlockPalette.AshPlantFrameCount; frame++)
            if (model == AshPlantModelIndex(frame)) return true;
        return false;
    }

    public bool IsBaitFlowerFrameForTest(string blockId, int model) =>
        IsBaitFlowerFrame(blockId, model);

    public int AshPlantModelForTest(int frame) => AshPlantModelIndex(frame);

    /// <summary>
    /// Vanilla WorldGen.KillTile_DropBait for one broken cutout plant: rolls and spawns
    /// worms/grasshoppers (with gold variants), grubby/sluggy/buggy and hell/lava flying bugs.
    /// Lucky Clover item drops remain in CutPlant's WorldGen drop path.
    /// </summary>
    private void ProcessTileBreakBait(string blockId, int model, Vector3I voxelPos, Vector3 cutCenter)
    {
        if (_main?.Terrain == null || _main.SpawnManager == null) return;
        TileBreakBaitChances chances = TileBreakBaitRules.ChancesFor(
            blockId, IsBaitFlowerFrame(blockId, model), Equipment.HasAccessory("FlowerBoots"));
        LastBaitWormDenominatorForTest = chances.WormDenominator;
        LastBaitGrasshopperDenominatorForTest = chances.GrasshopperDenominator;
        LastBaitLuckyCloverDenominatorForTest = chances.LuckyCloverDenominator;
        LastBaitCrawlerDenominatorForTest = TileBreakBaitRules.ScaledCrawlerDenominator(chances.CrawlerDenominator);
        LastBaitAshCritterDenominatorForTest = chances.AshCritterDenominator;

        bool graveyard = _main.Graveyard?.ZoneActive == true;

        // Vanilla order: Worm/Maggot + gold luck roll.
        if (chances.WormDenominator > 0)
        {
            string baseType = graveyard ? "Maggot" : "Worm";
            if (CountBaitEntities(baseType) < 5 &&
                NextBaitRoll(chances.WormDenominator, BaitWormRollOverrideForTest) == 0)
            {
                string spawnType = baseType;
                if (!graveyard && RollBaitGoldLuck() == 0) spawnType = "GoldWorm";
                SpawnBaitCritter(spawnType, voxelPos, cutCenter, graveyard ? "Maggot" : null);
            }
        }

        // Vanilla order: Grasshopper + gold luck roll.
        if (chances.GrasshopperDenominator > 0)
        {
            if (CountBaitEntities("Grasshopper") < 5 &&
                NextBaitRoll(chances.GrasshopperDenominator, BaitGrasshopperRollOverrideForTest) == 0)
            {
                string spawnType = RollBaitGoldLuck() == 0 ? "GoldGrasshopper" : "Grasshopper";
                SpawnBaitCritter(spawnType, voxelPos, cutCenter);
            }
        }

        // Vanilla order: Grubby/Sluggy/Buggy with combined population cap 8.
        if (chances.CrawlerDenominator > 0)
        {
            int denominator = TileBreakBaitRules.ScaledCrawlerDenominator(chances.CrawlerDenominator);
            if (CountBaitEntities("Grubby", "Sluggy", "Buggy") < 8 &&
                NextBaitRoll(denominator, BaitCrawlerRollOverrideForTest) == 0)
            {
                int sluggyRoll = NextSubtypeRoll(4, BaitCrawlerSluggyRollForTest);
                int buggyRoll = NextSubtypeRoll(12, BaitCrawlerBuggyRollForTest);
                SpawnBaitCritter(TileBreakBaitRules.PickCrawlerType(sluggyRoll, buggyRoll),
                    voxelPos, cutCenter);
            }
        }

        // Vanilla order: AshPlants spawns HellButterfly/Lavafly with combined cap 8.
        if (chances.AshCritterDenominator > 0)
        {
            if (CountBaitEntities("HellButterfly", "Lavafly") < 8 &&
                NextBaitRoll(chances.AshCritterDenominator, BaitAshCritterRollOverrideForTest) == 0)
            {
                int subtypeRoll = NextSubtypeRoll(2, BaitAshSubtypeRollForTest);
                SpawnBaitCritter(TileBreakBaitRules.PickAshCritterType(subtypeRoll),
                    voxelPos, cutCenter);
            }
        }
    }

    private int RollBaitGoldLuck()
    {
        if (BaitGoldRollOverrideForTest >= 0) return BaitGoldRollOverrideForTest;
        return RollLuck(400);
    }

    private static int NextSubtypeRoll(int maxExclusive, int forced)
    {
        if (forced >= 0) return forced % Math.Max(1, maxExclusive);
        return GD.RandRange(0, Math.Max(1, maxExclusive) - 1);
    }

    private static int NextBaitRoll(int denominator, int forced)
    {
        if (denominator <= 1) return 0;
        if (forced >= 0) return forced < denominator ? forced : denominator;
        return GD.RandRange(0, denominator - 1);
    }

    private int CountBaitEntities(params string[] typeIds)
    {
        if (!IsInsideTree()) return 0;
        int count = 0;
        foreach (string group in new[] { "ambient_critters", "graveyard_critters" })
        {
            foreach (Node node in GetTree().GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsQueuedForDeletion() || entity.IsDead) continue;
                if (Array.IndexOf(typeIds, entity.TypeId) >= 0) count++;
            }
        }
        return count;
    }

    private void SpawnBaitCritter(string typeId, Vector3I voxelPos, Vector3 cutCenter,
        string? graveyardType = null)
    {
        // Vanilla KillTile_DropBait spawns at i*16+10, j*16 with one random horizontal
        // impulse and an upward hop of 2.1..5 px/tick. Map that to the 3D voxel cell.
        float pxToSpeed = CritterCatalog.Pixel * 60f;
        float horizontalSpeed = GD.RandRange(0, 25) * 0.1f * pxToSpeed;
        // Vanilla 2D Y-down velocity Next(-50,-21)*0.1 is an upward hop in 3D Y-up.
        float upwardSpeed = -GD.RandRange(-50, -21) * 0.1f * pxToSpeed;
        Vector3 horizontal = GD.RandRange(0, 3) switch
        {
            0 => Vector3.Right,
            1 => Vector3.Left,
            2 => Vector3.Back,
            _ => Vector3.Forward,
        };
        Vector3 velocity = horizontal * horizontalSpeed + Vector3.Up * upwardSpeed;
        Vector3 spawnPos = _main!.Terrain.ToGlobal(
            (Vector3)voxelPos + new Vector3(0.625f, 0.5f, 0.5f));
        if (graveyardType != null)
        {
            var maggot = _main.SpawnManager.SpawnGraveyardCritter(graveyardType, spawnPos);
            if (maggot != null)
                maggot.Velocity = new Vector3(maggot.Velocity.X, upwardSpeed, maggot.Velocity.Z);
            return;
        }
        _main.SpawnManager.SpawnTileBreakBaitCritter(typeId, spawnPos, velocity);
    }
}
