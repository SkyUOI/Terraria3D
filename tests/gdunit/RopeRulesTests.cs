using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLD-ROPE-CLIMBING: vanilla 1.4.6.2 tileRope registration, item/tile/drop mappings,
/// rope coil metadata and Player.Update pulley climb velocity math.
/// </summary>
[TestSuite]
public partial class RopeRulesTests
{
    private static void EnsureContent()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RopeRegistrationsTileIdsDropsAndModelsMatchVanilla()
    {
        EnsureContent();
        var seenBlocks = new HashSet<string>();
        var seenItems = new HashSet<string>();
        var seenTiles = new HashSet<int>();
        foreach (var def in RopeRules.RopeDefinitions)
        {
            AssertBool(seenBlocks.Add(def.BlockId)).OverrideFailureMessage(
                $"duplicate rope block {def.BlockId}").IsTrue();
            AssertBool(seenItems.Add(def.ItemId)).OverrideFailureMessage(
                $"duplicate rope item {def.ItemId}").IsTrue();
            AssertBool(seenTiles.Add(def.TileId)).OverrideFailureMessage(
                $"duplicate rope tile {def.TileId}").IsTrue();
            AssertBool(Blocks.Exists(def.BlockId)).OverrideFailureMessage(
                $"missing block registry entry {def.BlockId}").IsTrue();
            AssertBool(ItemRegistry.Exists(def.ItemId)).OverrideFailureMessage(
                $"missing item registry entry {def.ItemId}").IsTrue();
            AssertInt(Blocks.TileId(def.BlockId)).OverrideFailureMessage(
                $"{def.BlockId} TileID").IsEqual(def.TileId);
            AssertBool(MiningSystem.IsRopeTile(def.TileId)).OverrideFailureMessage(
                $"tile {def.TileId} must be Main.tileRope").IsTrue();
            AssertBool(RopeRules.IsClimbableTileId(def.TileId)).IsTrue();
            AssertBool(RopeRules.IsRopeItem(def.ItemId)).IsTrue();
            AssertBool(RopeRules.IsRopeBlockId(def.BlockId)).IsTrue();
            AssertBool(RopeRules.TryGetBlockIdForItem(def.ItemId, out string? blockId)).IsTrue();
            AssertString(blockId).IsEqual(def.BlockId);
            AssertBool(RopeRules.TryGetRopeItemForBlock(def.BlockId, out string? itemId)).IsTrue();
            AssertString(itemId).IsEqual(def.ItemId);
            AssertString(Blocks.DropItemId(def.BlockId)).OverrideFailureMessage(
                $"{def.BlockId} KillTile drop").IsEqual(def.ItemId);
            AssertString(Blocks.BlockIdFromItem(def.ItemId)).IsEqual(def.BlockId);

            var info = Blocks.Info(def.BlockId);
            AssertBool(info.IsSolid).OverrideFailureMessage($"{def.BlockId} must be non-solid").IsFalse();
            AssertBool(Blocks.RequiresPlantSupport(def.BlockId)).IsFalse();
            int model = Blocks.Model(def.BlockId);
            AssertInt(model).OverrideFailureMessage($"{def.BlockId} voxel model").IsGreater(0);
            AssertBool(Blocks.IsSolidModel(model)).IsFalse();
            AssertBool(Blocks.IsCuttableModel(model)).IsFalse();
            AssertBool(Blocks.Library.GetModel((uint)model) is VoxelBlockyModelMesh).IsTrue();
            var meshModel = (VoxelBlockyModelMesh)Blocks.Library.GetModel((uint)model);
            AssertInt(meshModel.CollisionAabbs.Count).OverrideFailureMessage(
                $"{def.BlockId} VoxelTool raycast AABB").IsEqual(1);
            AssertBool(meshModel.CollisionAabbs[0] == new Aabb(0, 0, 0, 1, 1, 1)).IsTrue();
            AssertBool(meshModel.IsMeshCollisionEnabled(0)).OverrideFailureMessage(
                $"{def.BlockId} must not block player physics").IsFalse();
            AssertInt(meshModel.TransparencyIndex).IsEqual(1);
        }
        AssertInt(RopeRules.RopeDefinitions.Length).IsEqual(8);
        // Vanilla Main.tileRope also includes unobtainable MysticSnakeRope 504.
        AssertBool(RopeRules.IsClimbableTileId(504)).IsTrue();
        // Vines (52) are cutout plants, not tileRope.
        AssertBool(RopeRules.IsClimbableTileId(52)).IsFalse();

        foreach (var coil in RopeRules.CoilDefinitions)
        {
            AssertBool(ItemRegistry.Exists(coil.CoilItemId)).OverrideFailureMessage(
                $"missing coil item {coil.CoilItemId}").IsTrue();
            AssertBool(RopeRules.IsRopeCoilItem(coil.CoilItemId)).IsTrue();
            AssertBool(RopeRules.TryGetCoilInfo(coil.CoilItemId, out var info)).IsTrue();
            AssertString(info.RopeBlockId).IsEqual(coil.RopeBlockId);
            AssertString(info.RopeItemId).IsEqual(coil.RopeItemId);
            AssertBool(RopeRules.IsRopeBlockId(info.RopeBlockId)).IsTrue();
            AssertBool(Blocks.Model(info.RopeBlockId) > 0).IsTrue();
        }
        AssertInt(RopeRules.CoilDefinitions.Length).IsEqual(4);
        AssertBool(RopeRules.IsRopeCoilItem("Rope")).IsFalse();
        AssertBool(RopeRules.IsRopeItem("RopeCoil")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RopeClimbVelocityFollowsVanillaPulleyBranches()
    {
        const float dt = 1f / 60f;
        // Using exact vanilla gravity keeps pixel/tick and world scales identical.
        float g = RopeRules.VanillaGravityWorldPerSec2;
        float oneTickUp = RopeRules.StepClimbVelocity(0f, up: true, down: false, dt, g);
        AssertFloat(oneTickUp).OverrideFailureMessage(
            "first up frame accelerates 0.2 px/tick upward").IsEqualApprox(0.375f, 0.001f);

        float up = 0f;
        float maxUp = 0f;
        for (int i = 0; i < 1200; i++)
        {
            up = RopeRules.StepClimbVelocity(up, up: true, down: false, dt, g);
            maxUp = Mathf.Max(maxUp, up);
        }
        AssertFloat(up).OverrideFailureMessage(
            "upward rope speed caps at vanilla -8 px/tick (15 m/s at vanilla gravity)")
            .IsEqualApprox(15f, 0.01f);
        AssertFloat(maxUp).IsEqualApprox(15f, 0.01f);

        // Falling onto a rope while holding up bleeds falling speed by 0.7/tick before accelerating.
        float braked = RopeRules.StepClimbVelocity(-4f, up: true, down: false, dt, g);
        AssertFloat(braked).OverrideFailureMessage(
            "up branch drags falling velocity then adds 0.2 px/tick acceleration")
            .IsEqualApprox(-2.425f, 0.01f);

        float down = 0f;
        for (int i = 0; i < 1200; i++)
            down = RopeRules.StepClimbVelocity(down, up: false, down: true, dt, g);
        AssertFloat(down).OverrideFailureMessage(
            "downward rope speed caps at vanilla maxFallSpeed 10 px/tick")
            .IsEqualApprox(-18.75f, 0.01f);

        float idle = RopeRules.StepClimbVelocity(6f, up: false, down: false, dt, g);
        AssertFloat(idle).OverrideFailureMessage("idle rope velocity decays by 0.7/tick")
            .IsEqualApprox(6f * 0.7f, 0.01f);
        float tiny = RopeRules.StepClimbVelocity(0.02f, up: false, down: false, dt, g);
        AssertFloat(tiny).OverrideFailureMessage(
            "idle rope velocity snaps to zero inside 0.1 px/tick").IsEqualApprox(0f, 0.0001f);

        // Project gravity (23.826) scales velocities by gravity ratio for matching feel.
        float projectG = 23.826f;
        float scale = projectG / RopeRules.VanillaGravityWorldPerSec2;
        AssertFloat(scale).IsEqualApprox(0.5294667f, 0.0005f);
        float projectUp = 0f;
        for (int i = 0; i < 1200; i++)
            projectUp = RopeRules.StepClimbVelocity(projectUp, up: true, down: false, dt, projectG);
        AssertFloat(projectUp).OverrideFailureMessage(
            "project gravity scales rope climb cap proportionally")
            .IsEqualApprox(15f * scale, 0.02f);
        AssertFloat(RopeRules.PxPerTickToWorld(1f, projectG)).IsEqualApprox(
            RopeRules.PixelWorldSize * 60f * scale, 0.0001f);
    }
}
