using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    /// <summary>Clear a terrain cell on behalf of FallingBlockSystem (full support/persistence effects).</summary>
    internal void RemoveTerrainCellForFalling(VoxelTool tool, Vector3I cell) => RemoveTerrainCell(tool, cell);

    /// <summary>Deterministic falling-block tick advance for tests.</summary>
    public void AdvanceFallingBlocksForTest(int ticks) =>
        FallingBlockSystem.Ensure(_main).AdvanceTicksForTest(ticks);

    public int ActiveFallingBlockCountForTest() =>
        FallingBlockSystem.Ensure(_main).ActiveFallCount;

    /// <summary>Number of vanilla HurtLifeRegen(5) suffocation damage applications.</summary>
    public int SuffocationDamageEvents { get; private set; }
    public int SuffocationDelayTicks => _suffocateDelay;
    public bool InSuffocatingBlockForTest => IsInsideSuffocatingBlock();

    /// <summary>Vanilla tile-contact damage diagnostics (ImmunityCooldownID.TileContactDamage).</summary>
    public int TileContactDamageEvents { get; private set; }
    public int ThornsDestroyedByTouch { get; private set; }
    public int TileContactCooldownTicks => _tileContactDamageTicks;

    public void ResetTileContactCooldownForTest() => _tileContactDamageTicks = 0;

    /// <summary>Deterministic fixed 60Hz thorn touch-contact tick advance for tests.</summary>
    public void AdvanceThornContactForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (_tileContactDamageTicks > 0) _tileContactDamageTicks--;
            UpdateThornContact();
        }
    }

    /// <summary>
    /// Deterministic fixed 60Hz suffocation tick advance for tests (also ticks buff timers
    /// so the one-tick vanilla tile Suffocation refresh expires after leaving the block).
    /// </summary>
    public void AdvanceTileSuffocationForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            UpdateTileSuffocation();
            Buffs.Process(1.0 / 60.0, this);
        }
    }

    /// <summary>
    /// Vanilla Collision.HurtTiles for TileID.Sets.Suffocate (the six falling blocks):
    /// checks block cells overlapping the player's vertical capsule inset by 2px
    /// (0.125 voxel) on all sides, skipping hammered slopes. Shape 1 (half block) uses
    /// its lower-half [y, y+0.5] AABB instead of the full voxel cube.
    /// </summary>
    private bool IsInsideSuffocatingBlock(VoxelTool? sharedTool = null)
    {
        if (_main?.Terrain == null || IsDead) return false;
        if (_main.FluidSystem?.PlayerShimmering == true) return false;
        var shapeNode = BodyShape;
        if (shapeNode == null || !GodotObject.IsInstanceValid(shapeNode)) return false;

        Vector3 center = _main.Terrain.ToLocal(shapeNode.GlobalPosition);
        float radius = 0.45f;
        float halfHeight = FeetOffsetY;
        if (shapeNode.Shape is CapsuleShape3D capsule)
        {
            radius = capsule.Radius;
            halfHeight = capsule.Height * 0.5f;
        }
        const float insetVoxels = 2f / 16f;
        float capsuleRadius = Mathf.Max(0f, radius / Constants.BlockSize - insetVoxels);
        float capsuleHalfHeight = Mathf.Max(0f, halfHeight / Constants.BlockSize - insetVoxels);
        // CapsuleShape3D height includes hemispherical caps: vertical segment half-length.
        float segmentHalf = Mathf.Max(0f, capsuleHalfHeight - capsuleRadius);
        float axisMinY = center.Y - segmentHalf;
        float axisMaxY = center.Y + segmentHalf;
        float radiusSq = capsuleRadius * capsuleRadius;

        bool ownsTool = sharedTool == null;
        var tool = sharedTool ?? _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        try
        {
            int minX = Mathf.FloorToInt(center.X - capsuleRadius) - 1;
            int maxX = Mathf.FloorToInt(center.X + capsuleRadius) + 1;
            int minY = Mathf.FloorToInt(axisMinY - capsuleRadius) - 1;
            int maxY = Mathf.FloorToInt(axisMaxY + capsuleRadius) + 1;
            int minZ = Mathf.FloorToInt(center.Z - capsuleRadius) - 1;
            int maxZ = Mathf.FloorToInt(center.Z + capsuleRadius) + 1;
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        var cell = new Vector3I(x, y, z);
                        int model = (int)tool.GetVoxel(cell);
                        if (model <= 0) continue;
                        string id = Blocks.Id(model);
                        if (!FallingBlockSystem.IsFallingBlockId(id)) continue;
                        // Vanilla HurtTiles ignores slopes when num6 > 0 for Suffocate tiles.
                        int shape = Blocks.ShapeOf(model);
                        if (shape >= 2) continue;
                        float cellMaxY = y + (shape == 1 ? 0.5f : 1f);
                        float dx = Math.Max(0f, Math.Max(x - center.X, center.X - (x + 1f)));
                        float dz = Math.Max(0f, Math.Max(z - center.Z, center.Z - (z + 1f)));
                        float gapY = 0f;
                        if (axisMaxY < y)
                            gapY = y - axisMaxY;
                        else if (axisMinY > cellMaxY)
                            gapY = axisMinY - cellMaxY;
                        if (dx * dx + gapY * gapY + dz * dz <= radiusSq)
                            return true;
                    }
            return false;
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    /// <summary>
    /// Vanilla Player ApplyTouchDamage/UpdateLifeRegen suffocation: after 5 consecutive ticks
    /// inside a suffocating block, refresh buff 68; while suffocating lifeRegenCount loses 40
    /// per tick and every <= -600 deals 5 direct damage (bypasses defense/i-frames).
    /// </summary>
    private void UpdateTileSuffocation(VoxelTool? sharedTool = null)
    {
        if (IsDead) return;
        bool inside = IsInsideSuffocatingBlock(sharedTool);
        bool appliedThisTick = false;
        if (inside)
        {
            if (_suffocateDelay < 5)
            {
                _suffocateDelay++;
            }
            else
            {
                // Just over one 60Hz tick: refresh survives BuffManager.Process (<1 tick later)
                // and expires on the next tick after leaving, without landing on the 0f
                // permanent-buff sentinel.
                Buffs.ApplyBuff("Suffocation", 1f / 60f + 0.0001f, log: false);
                appliedThisTick = true;
            }
        }
        else
        {
            _suffocateDelay = 0;
        }

        // Vanilla only starts UpdateLifeRegen suffocation damage once AddBuff(68, 1)
        // actually fires (tick 6), not on the tick suffocateDelay reaches 5.
        bool suffocating = appliedThisTick || Buffs.HasBuff("Suffocation");
        if (suffocating)
        {
            _suffocationRegenCount -= 40;
            while (_suffocationRegenCount <= -600)
            {
                _suffocationRegenCount += 600;
                if (ApplyDirectHealthDamage(5, VanillaDeathOtherSuffocated))
                    SuffocationDamageEvents++;
            }
        }
        else
        {
            // Vanilla UpdateLifeRegen non-suffocating negative lifeRegenCount branch:
            // drain chunks of at most 4 HP (lifeRegenCount / -120 capped at 4) while
            // count <= -120, carrying the remainder across subsequent ticks/entries.
            while (_suffocationRegenCount <= -120)
            {
                int damage = Math.Min(-_suffocationRegenCount / 120, 4);
                if (damage <= 0) break;
                _suffocationRegenCount += 120 * damage;
                // Vanilla UpdateLifeRegen fallback KillMe(PlayerDeathReason.ByOther(8)).
                ApplyDirectHealthDamage(damage, VanillaDeathOtherBurned);
            }
        }
    }

    /// <summary>
    /// Vanilla Player.GetHurtTile + ApplyTouchDamage for thorn tiles:
    /// TouchDamageImmediate (32=10, 69=17, 352=10, 655=100), ImmunityCooldownID
    /// TileContactDamage 40-tick cooldown (20 when final damage is 1), and
    /// TileID.Sets.TouchDamageDestroyTile kills the touched thorn with no item drop.
    /// </summary>
    private void UpdateThornContact(VoxelTool? sharedTool = null)
    {
        if (_main?.Terrain == null || IsDead) return;
        bool ownsTool = sharedTool == null;
        var tool = sharedTool ?? _main.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            if (!TryFindTouchingThorn(tool, out Vector3I cell, out int tileId)) return;

            int rawDamage = ThornRules.TouchDamage(tileId);
            if (rawDamage > 0)
            {
                // Vanilla ApplyTouchDamage rolls Main.DamageVar(num, 0f - luck) before Hurt,
                // so the variance roll is consumed even while TileContactDamage is cooling down.
                int rollCount = 0;
                int NextDamageVarInt(int min, int maxExclusive)
                {
                    int forced = rollCount++ == 0
                        ? DamageVarFirstRollOverrideForTest
                        : DamageVarBonusRollOverrideForTest;
                    if (forced != int.MinValue)
                        return Math.Clamp(forced, min, maxExclusive - 1);
                    return GD.RandRange(min, maxExclusive - 1);
                }
                float NextDamageVarFloat()
                {
                    if (!float.IsNaN(DamageVarLuckProcOverrideForTest))
                        return Mathf.Clamp(DamageVarLuckProcOverrideForTest, 0f, 1f);
                    return GD.Randf();
                }
                int damage = DamageVariance.Roll(rawDamage, 0f - Luck, NextDamageVarInt, NextDamageVarFloat);
                if (_tileContactDamageTicks <= 0)
                {
                    // Vanilla Collision.HurtTiles / ApplyTouchDamage -> ByOther(3) DeathText.Default.
                    int netDamage = ApplyThornContactDamage(damage);
                    if (netDamage > 0)
                    {
                        _tileContactDamageTicks = netDamage == 1 ? 20 : 40;
                        TileContactDamageEvents++;
                    }
                }
            }
            if (ThornRules.DestroysTileOnTouch(tileId))
            {
                bool destroyed = _main.Thorns?.DestroyThornByTouch(tool, cell) == true;
                if (!destroyed)
                {
                    RemoveTerrainCell(tool, cell);
                    destroyed = true;
                }
                if (destroyed) ThornsDestroyedByTouch++;
            }
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    /// <summary>
    /// 3D mapping of Collision.HurtTiles for thorn tiles: the player's vertical capsule
    /// (without the 2px suffocation inset) overlapping a voxel cell containing a thorn.
    /// </summary>
    private bool TryFindTouchingThorn(VoxelTool tool, out Vector3I foundCell, out int foundTileId)
    {
        foundCell = default;
        foundTileId = -1;
        if (_main?.Terrain == null || IsDead) return false;
        if (_main.FluidSystem?.PlayerShimmering == true) return false;
        var shapeNode = BodyShape;
        if (shapeNode == null || !GodotObject.IsInstanceValid(shapeNode)) return false;

        Vector3 center = _main.Terrain.ToLocal(shapeNode.GlobalPosition);
        float radiusWorld = 0.45f;
        float halfHeightWorld = GetFeetOffsetY();
        if (shapeNode.Shape is CapsuleShape3D capsule)
        {
            radiusWorld = capsule.Radius;
            halfHeightWorld = capsule.Height * 0.5f;
        }
        float radius = Math.Max(0.05f, radiusWorld / Constants.BlockSize);
        float halfHeight = Math.Max(radius, halfHeightWorld / Constants.BlockSize);
        float segmentHalf = Math.Max(0f, halfHeight - radius);
        float segMinY = center.Y - segmentHalf;
        float segMaxY = center.Y + segmentHalf;
        const float epsilon = 0.001f;
        int minX = Mathf.FloorToInt(center.X - radius - epsilon);
        int maxX = Mathf.FloorToInt(center.X + radius + epsilon);
        int minY = Mathf.FloorToInt(center.Y - halfHeight - epsilon);
        int maxY = Mathf.FloorToInt(center.Y + halfHeight + epsilon);
        int minZ = Mathf.FloorToInt(center.Z - radius - epsilon);
        int maxZ = Mathf.FloorToInt(center.Z + radius + epsilon);
        float radiusSq = radius * radius + 1e-4f;

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int tileId = Blocks.TileId(Blocks.Id(model));
                    if (ThornRules.TouchDamage(tileId) <= 0) continue;
                    float dx = Math.Max(0f, Math.Max(x - center.X, center.X - (x + 1f)));
                    float dz = Math.Max(0f, Math.Max(z - center.Z, center.Z - (z + 1f)));
                    float dy = Math.Max(0f, Math.Max(segMinY - (y + 1f), y - segMaxY));
                    if (dx * dx + dy * dy + dz * dz <= radiusSq)
                    {
                        foundCell = cell;
                        foundTileId = tileId;
                        return true;
                    }
                }
        return false;
    }

    private void RemoveTerrainCell(VoxelTool tool, Vector3I cell) =>
        RemoveTerrainCell(tool, cell, replicate: true);

    private void RemoveTerrainCell(VoxelTool tool, Vector3I cell, bool replicate)
    {
        _main?.MiningSystem?.ClearBlockDamage(cell);
        _main?.Wiring?.ClearInactiveBlock(cell);
        if (PlacedHouseItem.DoorAt(_main, cell, support: true) is { } supportDoor)
        {
            _main?.MiningSystem?.ClearFurnitureDamage(supportDoor.VoxelPos, supportDoor.FurnitureId);
            supportDoor.TakeDoor(_main);
        }
        tool.SetVoxel(cell, 0);
        PlacedHouseItem.SupportChanged(_main, cell, 0);
        PlacedHouseItem.CrateSupportChanged(_main, cell);
        PlacedHouseItem.FloorSupportChanged(_main, cell);
        bool hadBlockPaint = WorldPaint.GetBlock(_main, cell) != default;
        WorldPaint.ClearBlock(_main, cell);
        if (hadBlockPaint && _main.Network is { IsHosting: true } paintNet)
            paintNet.NotifyHostPaintBlockChanged(cell);
        if (_main.Walls != null)
        {
            var removedWalls = _main.Walls.RemoveBacking(cell);
            if (_main.Network is { SessionActive: true } net)
                foreach (var (solid, normal) in removedWalls)
                    net.NotifyHostWallRemoved(solid, normal);
        }
        _main.Persistence?.RecordVoxelEdit(cell, 0);
        _main.Persistence?.RemoveVoxelFrame(cell);
        if (replicate)
            _main.Network?.NotifyLocalVoxelEdit(cell, 0);
        _main.MossSystem?.NotifyBlockChanged(cell, 0);
        _main.Trees?.NotifyBlockChanged(cell, 0);
        CascadeUnsupportedAbove(tool, cell);
        RefreshTrackConnectivity(cell);
    }

    /// <summary>Re-frame the modified track cell and affected neighbors using vanilla 36-frame state.</summary>
    private void RefreshTrackConnectivity(Vector3I origin)
    {
        if (_main?.Terrain == null) return;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return;
        MinecartTrackSystem.RefreshAround(_main, tool, origin);
    }

    private bool CutPlant(VoxelTool tool, Vector3I voxelPos)
    {
        int model = (int)tool.GetVoxel(voxelPos);
        string blockId = Blocks.Id(model);
        if (DontHurtNatureActive && IsGuideBookProtectedNatureId(blockId)) return false;
        if (Blocks.TryGetHerbVariant(model, out int herbStyle, out int herbStage))
            return CutHerb(tool, voxelPos, blockId, herbStyle, herbStage);
        if (blockId == MiningKillTileRules.CobwebBlockId)
            return CutCobweb(tool, voxelPos);
        // Vanilla WorldGen.KillTile_GetItemDrops case 624: Abigail's Flower always drops 5114.
        if (blockId == world.AbigailFlowerRules.PlantBlockId)
        {
            RemoveTerrainCell(tool, voxelPos);
            Vector3 flowerPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
            SoundManager.PlayDig("Grass", flowerPos);
            _main.Graveyard?.NotifyAbigailFlowerRemoved(voxelPos);
            SpawnWorldDrop(world.AbigailFlowerRules.FlowerItemId, 1, flowerPos);
            return true;
        }
        // Vanilla WorldGen.KillTile_GetItemDrops case 3/73 with KillTile_ShouldDropSeeds.
        bool dropSeed = PlantDropRules.ShouldDropSeeds(blockId, PlantSeedRollOverrideForTest,
            Inventory.HasItem(PlantDropRules.BlowpipeItemId), Inventory.HasItem(PlantDropRules.BlowgunItemId));
        // Vanilla WorldGen.KillTile_GetItemDrops case 227 (dye flower self drop) and
        // case 61 frameX 108..126 (Jungle Rose 1/20).
        int skyBlueFlowerCount = PlantDropRules.SkyBlueFlowerDropCount(blockId);
        int jungleRoseCount = PlantDropRules.JungleRoseDropCount(blockId, JungleRoseRollOverrideForTest);
        int vineRopeCount = PlantDropRules.VineRopeDropCount(blockId, VineCordageRollOverrideForTest,
            Equipment.HasAccessory(PlantDropRules.CordageGuideItemId));
        bool hallowedFlowerFrame = blockId == PlantDropRules.HallowedPlantsBlockId &&
            Blocks.IsHallowedPlantsFlowerModel(model);
        int luckyCloverCount = PlantDropRules.LuckyCloverDropCount(blockId, LuckyCloverRollOverrideForTest,
            hallowedFlowerFrame);
        var mushroomPlantDrops = PlantDropRules.MushroomPlantDrops(blockId,
            MushroomPlantSeedRollOverrideForTest, MushroomPlantMushroomRollOverrideForTest);
        int ashPlantsSeedCount = PlantDropRules.AshPlantsSeedDropCount(blockId, AshPlantsSeedRollOverrideForTest);
        // Vanilla Player.ItemCheck_CutTiles Sickle branch: cutting wild plants yields Hay.
        int hayCount = 0;
        if (Inventory.SelectedItem?.ItemId == PlantDropRules.SickleItemId)
        {
            int maxRoll = blockId == PlantDropRules.HallowedPlantsBlockId ? 2 : 1;
            int roll = SickleHayRollOverrideForTest >= 0 ? SickleHayRollOverrideForTest : GD.RandRange(0, maxRoll);
            hayCount = PlantDropRules.SickleHayDropCount(blockId, roll);
        }
        RemoveTerrainCell(tool, voxelPos);
        Vector3 cutCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SoundManager.PlayDig("Grass", cutCenter);
        ProcessTileBreakBait(blockId, model, voxelPos, cutCenter);
        if (blockId == "LongMoss" && Blocks.TryGetLongMossVariant(model, out var longMossVariant))
            MiningDust.Spawn(_main, cutCenter, BlockPalette.LongMossTileId, true, "LongMoss", longMossVariant.Style);
        if (dropSeed)
            SpawnWorldDrop(PlantDropRules.SeedItemId, 1, cutCenter);
        if (skyBlueFlowerCount > 0)
            SpawnWorldDrop(PlantDropRules.SkyBlueFlowerItemId, skyBlueFlowerCount, cutCenter);
        if (jungleRoseCount > 0)
            SpawnWorldDrop(PlantDropRules.JungleRoseItemId, jungleRoseCount, cutCenter);
        if (vineRopeCount > 0)
            SpawnWorldDrop(PlantDropRules.VineRopeItemId, vineRopeCount, cutCenter);
        if (luckyCloverCount > 0)
            SpawnWorldDrop(PlantDropRules.LuckyCloverItemId, luckyCloverCount, cutCenter);
        if (mushroomPlantDrops.Seeds > 0)
            SpawnWorldDrop(PlantDropRules.MushroomGrassSeedsItemId, mushroomPlantDrops.Seeds, cutCenter);
        if (mushroomPlantDrops.Mushrooms > 0)
            SpawnWorldDrop(PlantDropRules.GlowingMushroomItemId, mushroomPlantDrops.Mushrooms, cutCenter);
        if (ashPlantsSeedCount > 0)
            SpawnWorldDrop(PlantDropRules.AshGrassSeedsItemId, ashPlantsSeedCount, cutCenter);
        if (hayCount > 0)
            SpawnWorldDrop(PlantDropRules.HayItemId, hayCount, cutCenter);
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 83/84 plus tile 82 empty drops.
    /// Staff of Regrowth / Acorn Axe boosts herb 1..2 and seeds 1..5.
    /// </summary>
    private bool CutHerb(VoxelTool tool, Vector3I voxelPos, string blockId, int style, int stage)
    {
        if (_main == null) return false;
        var env = HerbGrowthSystem.EnvironmentAt(_main, voxelPos);
        bool harvestableWithSeed = HerbRules.IsHarvestableWithSeed(stage, style, env, voxelPos.Y);
        bool staffBonus = Inventory.SelectedItem?.ItemId is { } held &&
            SmartCursorHelper.IsStaffOfRegrowth(held);
        int Next(int min, int max)
        {
            if (max <= 3 && HerbHarvestCountRollOverrideForTest >= 0)
                return min + (HerbHarvestCountRollOverrideForTest % Math.Max(1, max - min));
            if (max > 3 && HerbSeedCountRollOverrideForTest >= 0)
                return min + (HerbSeedCountRollOverrideForTest % Math.Max(1, max - min));
            return GD.RandRange(min, max - 1);
        }
        var harvest = HerbRules.GetHarvest(stage, style, harvestableWithSeed, staffBonus, Next);
        int tileId = Blocks.TileId(blockId);
        RemoveTerrainCell(tool, voxelPos);
        Vector3 center = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SoundManager.PlayDig("Grass", center);
        MiningDust.Spawn(_main, center, tileId, true, blockId, style);
        if (!string.IsNullOrEmpty(harvest.HerbItemId) && harvest.HerbCount > 0)
            SpawnWorldDrop(harvest.HerbItemId!, harvest.HerbCount, center);
        if (!string.IsNullOrEmpty(harvest.SeedItemId) && harvest.SeedCount > 0)
            SpawnWorldDrop(harvest.SeedItemId!, harvest.SeedCount, center);
        return true;
    }

    private bool TryUseSickleCut()
    {
        if (_main?.Terrain == null) return false;
        int boost = ItemTileBoost(PlantDropRules.SickleItemId);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(boost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, boost)) return false;
        int model = _main.GetVoxelModel(hit.Position);
        if (!Blocks.IsCuttableModel(model)) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return CutPlant(tool, hit.Position);
    }

    /// <summary>
    /// Vanilla platform hammer cycle (Player.ItemCheck_UseMiningTools_TryPoundingTile):
    /// flat -> oriented stair slope -> opposite stair slope -> half platform -> flat.
    /// Platform diagonal neighbors follow Terraria y-down coordinates mirrored to Y-up.
    /// </summary>
    private static int NextPlatformShape(VoxelTool tool, Vector3I pos, int current)
    {
        if (current == 1) return 0;
        bool platformRightUp = Blocks.IsPlatformModel((int)tool.GetVoxel(pos + new Vector3I(1, 1, 0)));
        bool platformLeftDown = Blocks.IsPlatformModel((int)tool.GetVoxel(pos + new Vector3I(-1, -1, 0)));
        bool solidRight = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Right));
        bool solidLeft = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Left));
        int num = 1;
        int slope = 2;
        if (platformRightUp || platformLeftDown || (solidRight && !solidLeft))
        {
            num = 2;
            slope = 1;
        }
        // BlockShape: Half=1, Slope1=2, Slope2=3.
        if (current == 0) return num + 1;
        if (current == num + 1) return slope + 1;
        return 1;
    }

    private static int NextHammerShape(VoxelTool tool, Vector3I pos, int current)
    {
        if (current == 0) return 1; // full block -> half block (PoundTile)

        bool solidRight = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Right));
        bool solidLeft = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Left));
        bool solidUp = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Up));
        bool solidDown = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Down));

        int num12 = 1;
        int num13 = 2;
        if (solidRight && !solidLeft)
        {
            num12 = 2;
            num13 = 1;
        }
        bool ceiling = solidUp && !solidDown;
        // BlockShape: Half=1, Slope1..4=2..5.
        if (!ceiling)
        {
            if (current == 1) return num12 + 1;
            if (current == num12 + 1) return num13 + 1;
            if (current == num13 + 1) return num12 + 3;
            if (current == num12 + 3) return num13 + 3;
            return 0;
        }
        if (current == 1) return num12 + 3;
        if (current == num12 + 3) return num13 + 3;
        if (current == num13 + 3) return num12 + 1;
        if (current == num12 + 1) return num13 + 1;
        return 0;
    }

    /// <summary>Mine a single block or chop a Terraria-style tree trunk chain.</summary>
    public bool MineVoxelAt(Vector3I voxelPos, bool isAxe)
    {
        if (_main?.Terrain == null) return false;
        if (!isAxe && _main.OceanCoralAt(voxelPos) is { } coral) return coral.Harvest(_main);
        if (PlacedHouseItem.DoorAt(_main, voxelPos) is { } door)
            return !isAxe && TryMinePlacedDoor(door, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FloorRelicAt(voxelPos) is { } relic)
            return TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);
        if (!isAxe && PylonAt(voxelPos) is { } pylon)
            return TryMinePlacedPylon(pylon, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FindEterniaStandAt(voxelPos) is { } eterniaStand)
            return TryMinePlacedEterniaStand(eterniaStand, Inventory.SelectedItem?.ItemId);
        if (!isAxe && PlacedHouseItem.BannerAt(_main, voxelPos) is { } flag)
            return TryMinePlacedBanner(flag, Inventory.SelectedItem?.ItemId);
        if (PlacedHouseItem.FloorAt(_main, voxelPos) is { } floor)
        {
            if (isAxe) return false;
            if (DontHurtNatureActive && IsGuideBookProtectedNatureId(floor.FurnitureId)) return false;
            if (MiningSystem.IsHammerOnlyFurniture(floor.FurnitureId))
                return TryHammerPlacedFloorFurniture(floor, Inventory.SelectedItem?.ItemId);
            return MineFurniture(floor, Inventory.SelectedItem?.ItemId, smallDecor: false) ==
                FloorFurnitureMiningOutcome.Removed;
        }
        if (PlacedHouseItem.SmallDecorAt(_main, voxelPos) is { } statue)
        {
            if (isAxe || (DontHurtNatureActive && IsGuideBookProtectedNatureId(statue.FurnitureId)))
                return false;
            return MineFurniture(statue, Inventory.SelectedItem?.ItemId,
                smallDecor: true) == FloorFurnitureMiningOutcome.Removed;
        }
        if (PlacedChest.At(_main, voxelPos) is { } chest)
            return !isAxe && TryMinePlacedChest(chest, Inventory.SelectedItem?.ItemId);
        if (PlacedChest.At(_main, voxelPos + Vector3I.Up) != null) return false;
        if (!isAxe && PlacedHouseItem.PotAt(_main, voxelPos) is { } pot)
            return TryMinePlacedPot(pot, Inventory.SelectedItem?.ItemId);
        if (!isAxe && PlacedHouseItem.CrateAt(_main, voxelPos) is { } crate)
            return TryMinePlacedCrate(crate, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FindStationAt(voxelPos, "LihzahrdAltar") is { } lihzahrdAltar)
            return TryTakeLihzahrdAltarStation(lihzahrdAltar,
                VanillaToolStats.Get(Inventory.SelectedItem?.ItemId));
        if (!isAxe && FindStationAt(voxelPos) is { } placedStation &&
            PlacedStation.IsPickMineableStation(placedStation.StationId))
            return TryMinePlacedStation(placedStation, Inventory.SelectedItem?.ItemId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId == 0) return false;

        string blockId = Blocks.Id(modelId);
        if (blockId == "Air") return false;
        if (DontHurtNatureActive && IsGuideBookProtectedNatureId(blockId)) return false;

        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);

        if (Blocks.IsTreeTrunk(blockId))
        {
            if (!isAxe) return false;
            return ChopTreeFrom(tool, voxelPos);
        }

        if (isAxe && !Blocks.IsTreeFoliage(blockId) && blockId != "Wood")
            return false;

        RemoveTerrainCell(tool, voxelPos);
        HandleMinedBlockDropsAndSpecials(tool, voxelPos, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, voxelPos, Blocks.TileId(blockId));
        return true;
    }

    /// <summary>
    /// Spawn a vanilla WorldGen.KillTile_DropItems world drop at a broken voxel's center.
    /// Multiplayer clients defer drop creation to the authoritative host.
    /// </summary>
    private void SpawnTileDrop(string? itemId, int amount, Vector3I voxelPos)
    {
        if (_main?.Terrain == null || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SpawnWorldDrop(itemId, amount, worldPos);
    }

    /// <summary>
    /// Spawn a physical world drop (vanilla Item.NewItem). Falls back to direct inventory add
    /// only in isolated scenes without a SpawnManager/DroppedItemScene (never on net clients).
    /// </summary>
    private void SpawnWorldDrop(string? itemId, int amount, Vector3 worldPos, int prefixId = 0)
    {
        if (_main == null || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        if (_main.Network is { SessionActive: true, IsClient: true }) return;
        if (_main.SpawnManager?.DroppedItemScene != null)
        {
            _main.SpawnManager.SpawnDroppedItem(itemId, amount, worldPos, prefixId);
            return;
        }
        Inventory.AddItem(itemId, amount, prefixId);
    }

    /// <summary>
    /// Vanilla Player.DropSelectedItem (T key): throws the currently selected hotbar stack
    /// forward with vanilla's 100-tick grab delay.
    /// </summary>
    public bool DropSelectedItem()
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        string itemId = selected.ItemId;
        int amount = selected.Amount;
        int prefixId = selected.PrefixId;
        if (!ThrowItemStack(itemId, amount, prefixId)) return false;
        Inventory.Main[Inventory.SelectedIndex] = ItemStack.Empty;
        return true;
    }

    /// <summary>
    /// Vanilla Player.DropSelectedItem(58) (T key or right-click outside UI while holding a
    /// cursor stack): throws the cursor-held stack forward with vanilla's 100-tick grab delay.
    /// </summary>
    public bool DropCursorItem()
    {
        var held = Inventory.Held;
        if (held == null || held.IsEmpty || string.IsNullOrEmpty(held.ItemId)) return false;
        string itemId = held.ItemId;
        int amount = held.Amount;
        int prefixId = held.PrefixId;
        if (!ThrowItemStack(itemId, amount, prefixId)) return false;
        Inventory.Held = ItemStack.Empty;
        return true;
    }

    /// <summary>Spawn a player-thrown DroppedItem forward from chest height with vanilla grab delay.</summary>
    public bool ThrowItemStack(string itemId, int amount, int prefixId = 0)
    {
        if (_main == null || string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId))
            return false;
        Vector3 forward = _camera3D != null
            ? -_camera3D.GlobalBasis.Z.Normalized()
            : -GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 spawnPos = GlobalPosition + Vector3.Up * 1.05f + forward * 0.45f;
        Vector3 throwVel = forward * 5.2f + Vector3.Up * 2.0f + Velocity * 0.4f;

        if (_main.Network is { SessionActive: true, IsClient: true })
        {
            _main.Network.RequestPlayerDrop(itemId, amount, prefixId, spawnPos, throwVel);
        }
        else if (_main.SpawnManager?.SpawnDroppedItem(
            itemId, amount, spawnPos, prefixId, DroppedItem.PlayerThrowPickupDelay, throwVel) == null)
        {
            return false;
        }
        SoundManager.PlayLegacyNamedCue("Item_1");
        return true;
    }

    /// <summary>Test helpers for cursor-held stack inspection/setup from GDScript suites.</summary>
    public void SetCursorHeldForTest(string itemId, int amount, int prefixId = 0) =>
        Inventory.Held = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);

    public bool HasCursorHeldForTest() => !Inventory.Held.IsEmpty;

    /// <summary>
    /// Test helper: collect all currently spawned DroppedItem nodes into the player's inventory
    /// (useful for tests asserting loot tables after world-drop spawning).
    /// </summary>
    public int CollectAllWorldDropsForTest()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int collected = 0;
        foreach (Node node in tree.GetNodesInGroup("dropped_item"))
        {
            if (node is DroppedItem drop && GodotObject.IsInstanceValid(drop) &&
                !drop.IsQueuedForDeletion())
            {
                int before = drop.Amount;
                drop.PickupForTest();
                if (drop.IsQueuedForDeletion() || drop.Amount < before)
                    collected++;
            }
        }
        return collected;
    }

    private bool ChopTreeFrom(VoxelTool tool, Vector3I startPos)
    {
        int startModel = (int)tool.GetVoxel(startPos);
        string startBlock = Blocks.Id(startModel);
        if (!Blocks.IsTreeTrunk(startBlock)) return false;
        string foliageId = Blocks.TreeFoliageForTrunk(startBlock) ?? "Leaves";
        int leavesModel = Blocks.Model(foliageId);
        var visited = new HashSet<Vector3I>();
        var queue = new Queue<Vector3I>();
        var trunkCells = new List<Vector3I>();
        queue.Enqueue(startPos);
        visited.Add(startPos);

        int leavesRemoved = 0;
        const int maxTreeBlocks = 512;

        // Trunk frame variants (branch/root aliases and echo-coated aliases) all map to
        // the same tree species block ID, so chopping must remove every adjacent variant.
        bool IsTreePart(int model)
        {
            if (model <= 0) return false;
            if (leavesModel > 0 &&
                (model == leavesModel || Blocks.BaseModel(model) == leavesModel))
                return true;
            string blockId = Blocks.Id(model);
            return Blocks.IsTreeTrunk(blockId) && blockId == startBlock;
        }

        while (queue.Count > 0 && visited.Count < maxTreeBlocks)
        {
            var pos = queue.Dequeue();
            int id = (int)tool.GetVoxel(pos);
            if (!IsTreePart(id)) continue;

            RemoveTerrainCell(tool, pos);
            if (Blocks.IsTreeTrunk(Blocks.Id(id)))
                trunkCells.Add(pos);
            else
                leavesRemoved++;

            // Propagate upward and sideways (never below the cut point, matching Terraria)
            Vector3I[] neighbors =
            [
                pos + Vector3I.Up,
                pos + Vector3I.Left,
                pos + Vector3I.Right,
                pos + Vector3I.Forward,
                pos + Vector3I.Back,
            ];
            foreach (var next in neighbors)
            {
                if (next.Y < startPos.Y || visited.Contains(next)) continue;
                int nid = (int)tool.GetVoxel(next);
                if (IsTreePart(nid))
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        if (trunkCells.Count > 0)
        {
            Vector3I bottomCell = trunkCells[0];
            foreach (Vector3I cell in trunkCells)
            {
                if (cell.Y < bottomCell.Y ||
                    (cell.Y == bottomCell.Y && cell.X == startPos.X && cell.Z == startPos.Z))
                    bottomCell = cell;
            }
            int groundTileId = -1;
            Vector3I probe = bottomCell + Vector3I.Down;
            for (int guard = 0; guard < 64; guard++, probe += Vector3I.Down)
            {
                int groundModel = (int)tool.GetVoxel(probe);
                if (groundModel <= 0) continue;
                string groundId = Blocks.Id(groundModel);
                if (Blocks.IsTreeTrunk(groundId)) continue;
                groundTileId = Blocks.TileId(groundId);
                break;
            }
            TreeKind kind = TreeDropRules.ResolveTreeKind(startBlock, groundTileId);
            if (TreeDropRules.IsGemTreeKind(kind))
            {
                // Vanilla KillTile_GetItemDrops cases 583..589: SetGemTreeDrops directly
                // (1/10 gem stack1 else StoneBlock stack1-2, no axe bonus/extra wood) plus
                // 1/2 seed secondary drop on the bottom root cell only.
                string? gemSeedId = TreeDropRules.GemSeedItemId(kind);
                for (int i = 0; i < trunkCells.Count; i++)
                {
                    Vector3I cell = trunkCells[i];
                    bool rootCell = cell == bottomCell;
                    int gemRoll = NextTreeDropRoll(10, TreeGemRoll10ForTest);
                    int stackRoll = 1;
                    if (gemRoll != 0)
                        stackRoll = 1 + NextTreeDropRoll(2, TreeGemStackRollForTest);
                    TreeDropRules.GemTreeCellDrop drop =
                        TreeDropRules.RollGemTreeCellDrop(kind, gemRoll, stackRoll);
                    if (!string.IsNullOrEmpty(drop.ItemId))
                        SpawnTileDrop(drop.ItemId, drop.Stack, cell);
                    if (rootCell && !string.IsNullOrEmpty(gemSeedId) &&
                        TreeDropRules.ShouldDropGemTreeSeed(true,
                            NextTreeDropRoll(2, TreeGemSeedRollForTest)))
                        SpawnTileDrop(gemSeedId, 1, cell);
                }
                if (startBlock == TreeShakeRules.JungleTrunkBlockId && leavesRemoved > 0)
                    RollJungleTreeShake(trunkCells[^1]);
                return trunkCells.Count > 0;
            }
            string? woodDropId = TreeDropRules.WoodItemId(kind);
            bool isPalm = startBlock == "PalmTrunk";
            int axePower = MiningSystem.GetAxePower(Inventory.SelectedItem?.ItemId);
            bool extraSeedWood = TreeDropRules.ShouldDropExtraWood(
                WorldPlan.TenthAnniversaryWorld, WorldPlan.DrunkWorld,
                WorldPlan.RemixTerrainActive, WorldPlan.NotTheBeesWorld);
            var cellAmounts = new int[trunkCells.Count];
            int totalWood = 0;
            bool anyWood = false;
            for (int i = 0; i < trunkCells.Count; i++)
            {
                string? dropId = woodDropId;
                if (kind == TreeKind.Mushroom &&
                    NextTreeDropRoll(2, TreeMushroomRollForTest) != 0)
                    dropId = null;
                if (string.IsNullOrEmpty(dropId)) continue;
                int amount = 1;
                if (isPalm)
                {
                    if (WorldPlan.TenthAnniversaryWorld)
                        amount += TreeDropRules.PalmTenthAnniversaryExtra(
                            NextTreeDropRoll(3, TreePalmTenthExtraRollForTest));
                    if (extraSeedWood) amount *= 3;
                }
                else
                {
                    bool bonus = NextTreeDropRoll(35, TreeBonusWoodRoll35ForTest) <= axePower;
                    if (!bonus)
                        bonus = NextTreeDropRoll(3, TreeBonusWoodRoll3ForTest) == 0;
                    if (bonus) amount++;
                    if (extraSeedWood) amount *= 2;
                }
                cellAmounts[i] = amount;
                totalWood += amount;
                anyWood = true;
            }
            const int maxTreeDropNodes = 20;
            if (anyWood && trunkCells.Count <= maxTreeDropNodes)
            {
                for (int i = 0; i < trunkCells.Count; i++)
                    if (cellAmounts[i] > 0)
                        SpawnTileDrop(woodDropId, cellAmounts[i], trunkCells[i]);
            }
            else if (anyWood)
            {
                int baseAmt = totalWood / maxTreeDropNodes;
                int extra = totalWood % maxTreeDropNodes;
                for (int i = 0; i < maxTreeDropNodes; i++)
                {
                    int cellIdx = i * trunkCells.Count / maxTreeDropNodes;
                    int amt = baseAmt + (i < extra ? 1 : 0);
                    if (amt > 0) SpawnTileDrop(woodDropId, amt, trunkCells[cellIdx]);
                }
            }
            bool baseChopped = !Blocks.IsTreeTrunk(
                Blocks.Id((int)tool.GetVoxel(bottomCell + Vector3I.Down)));
            if (baseChopped && TreeDropRules.ShouldDropAcorn(
                    kind, NextTreeDropRoll(2, TreeAcornRollForTest)))
                SpawnTileDrop(TreeDropRules.AcornItemId, 1, bottomCell);
            if (startBlock == TreeShakeRules.JungleTrunkBlockId && leavesRemoved > 0)
                RollJungleTreeShake(trunkCells[^1]);
        }
        return trunkCells.Count > 0;
    }

    private static int NextTreeDropRoll(int maxExclusive, int forced)
    {
        if (maxExclusive <= 1) return 0;
        if (forced >= 0) return forced % maxExclusive;
        return GD.RandRange(0, maxExclusive - 1);
    }

    /// <summary>
    /// Vanilla WorldGen.ShakeTree Jungle tree branch: first Next(200)==0 drops
    /// LivingMahoganyWand 3360; otherwise a second Next(200)==0 drops
    /// LivingMahoganyLeafWand 3361.
    /// </summary>
    private void RollJungleTreeShake(Vector3I canopyCell)
    {
        int first = TreeShakeFirstRollForTest >= 0
            ? TreeShakeFirstRollForTest
            : GD.RandRange(0, TreeShakeRules.WandDropDenominator - 1);
        int second = -1;
        if (first != 0)
            second = TreeShakeSecondRollForTest >= 0
                ? TreeShakeSecondRollForTest
                : GD.RandRange(0, TreeShakeRules.WandDropDenominator - 1);
        string? drop = TreeShakeRules.PickJungleTreeShakeDrop(first, second);
        if (drop != null)
            SpawnTileDrop(drop, 1, canopyCell);
    }

    private void UseBucket(ItemStack selected)
    {
        if (_main?.FluidSystem == null || _main.Terrain == null || _camera3D == null || string.IsNullOrEmpty(selected.ItemId))
            return;

        string itemId = selected.ItemId;
        bool bottomless = itemId is "BottomlessBucket" or "BottomlessLavaBucket" or
            "BottomlessHoneyBucket" or "BottomlessShimmerBucket";
        bool scooping = itemId == "EmptyBucket";
        bool pouring = itemId is "WaterBucket" or "LavaBucket" or "HoneyBucket" || bottomless;
        if (!scooping && !pouring) return;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        // Vanilla ItemCheck_UseBuckets: tile range uses Item.tileBoost only (no blockRange).
        int bucketBoost = ItemTileBoost(itemId);
        if (scooping)
        {
            if (TryScoopSmartCursorBucket(selected))
                return;
            // Vanilla ItemCheck_UseBuckets: fill from a reachable liquid cell; Water/Lava/Honey
            // become their bucket, Shimmer refuses a normal bucket, and tiny puddles (<100 units)
            // are too small to scoop.
            float maxScoopDistance = TileInteractionRayDistanceBlocks(bucketBoost) * Constants.BlockSize;
            for (float d = 0.8f; d <= maxScoopDistance; d += 0.35f)
            {
                Vector3 probe = _camera3D.GlobalPosition + forward * d;
                Vector3I probeCell = FluidSystem.WorldToCell(probe);
                if (!IsInTileInteractionRange(probeCell, bucketBoost)) continue;
                if (!_main.FluidSystem.TryScoopLiquid(probe, out FluidType fluid)) continue;
                if (!FluidSystem.IsBucketableFluid(fluid)) continue;
                selected.ItemId = fluid switch
                {
                    FluidType.Water => "WaterBucket",
                    FluidType.Lava => "LavaBucket",
                    FluidType.Honey => "HoneyBucket",
                    _ => "EmptyBucket",
                };
                SoundManager.PlaySplash();
                return;
            }
            return;
        }

        FluidType pourType = itemId switch
        {
            "LavaBucket" or "BottomlessLavaBucket" => FluidType.Lava,
            "HoneyBucket" or "BottomlessHoneyBucket" => FluidType.Honey,
            "BottomlessShimmerBucket" => FluidType.Shimmer,
            _ => FluidType.Water,
        };

        Vector3? worldCenter = null;
        var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(bucketBoost));
        if (hit != null)
        {
            Vector3I preferred = hit.PreviousPosition;
            if (_main.GetVoxelModel(preferred) != 0)
                preferred = hit.Position + Vector3I.Up;
            if (IsInTileInteractionRange(preferred, bucketBoost) && _main.GetVoxelModel(preferred) == 0)
                worldCenter = _main.Terrain.ToGlobal((Vector3)preferred + Vector3.One * 0.5f);
        }
        if (worldCenter == null)
        {
            Vector3 probe = _camera3D.GlobalPosition + forward * 2.5f;
            Vector3I probeCell = FluidSystem.WorldToCell(probe);
            if (IsInTileInteractionRange(probeCell, bucketBoost) && _main.GetVoxelModel(probeCell) == 0)
                worldCenter = probe;
        }
        if (worldCenter == null) return;

        if (_main.FluidSystem.AddSimulationSource(worldCenter.Value, pourType, FluidSystem.MaxCellLevel))
        {
            if (!bottomless)
                selected.ItemId = "EmptyBucket";
            SoundManager.PlaySplash();
        }
    }

    /// <summary>
    /// Hammer the background wall mounted on a specific solid voxel face using the selected
    /// tool. Any hammer power is accepted and follows vanilla PickWall accumulation; returns
    /// true only on the strike that reaches 100 damage and removes/requests removal of the wall.
    /// </summary>
    public bool RemoveWallWithHammer(Vector3I solidCell, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        string? toolId = Inventory.SelectedItem?.ItemId;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (!_main.Walls.HasWall(solidCell, normal) || !_main.Walls.CanPlayerSmashWall(solidCell, normal))
            return false;
        bool handled = TryStrikeWall(solidCell, normal, toolId, out bool broke);
        return handled && broke;
    }

    /// <summary>
    /// Host-authoritative wall removal helper. Host removes locally and broadcasts the
    /// authoritative removal; a client submits a removal request and waits for the host
    /// broadcast so both replicas converge on the same wall state.
    /// </summary>
    private bool TryRemoveWall(Vector3I solidCell, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        if (_main.Network is { SessionActive: true } net)
        {
            if (net.IsClient)
                return _main.Walls.HasWall(solidCell, normal) && net.RequestWallRemove(solidCell, normal);
            if (!_main.Walls.RemoveWallAndDrop(solidCell, normal)) return false;
            net.NotifyHostWallRemoved(solidCell, normal);
            return true;
        }
        return _main.Walls.RemoveWallAndDrop(solidCell, normal);
    }

    public bool BlockSwap { get; set; }

    /// <summary>Last dye applied to equipped armor via a Dye Trader dye (cosmetic).</summary>
    public string AppliedDyeId { get; internal set; } = string.Empty;

    public string HairDyeId
    {
        get => Profile?.HairDyeId ?? string.Empty;
        internal set { if (Profile != null) Profile.HairDyeId = value ?? string.Empty; }
    }
}
