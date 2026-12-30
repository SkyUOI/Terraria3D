using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.tests;

[TestSuite]
public partial class Wave2PerformanceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpatialIndexRegistersQueriesAndPrunesFreedNodes()
    {
        var index = new WorldSpatialIndex();
        var station = new PlacedStation { StationId = "WorkBench", VoxelPos = new Vector3I(3, 4, 5) };
        var boss = new Boss { TypeId = "EyeOfCthulhu" };
        var table = new PlacedHouseItem { FurnitureId = "WoodenTable", VoxelPos = new Vector3I(10, 4, 5) };
        var crate = new PlacedHouseItem { FurnitureId = "WoodenCrate", VoxelPos = new Vector3I(20, 4, 5) };
        try
        {
            index.RegisterStation(station);
            index.RegisterBoss(boss);
            index.RegisterFloorModel(table);
            index.RegisterCrate(crate);

            AssertBool(index.HasAnyAnchorAt(new Vector3I(3, 4, 5))).IsTrue();
            AssertBool(index.HasAnyAnchorAt(new Vector3I(99, 99, 99))).IsFalse();
            AssertBool(index.HasAnyLiveBoss()).IsTrue();
            AssertBool(index.HasLiveCrates()).IsTrue();
            AssertThat(index.FindCrateAt(new Vector3I(21, 5, 6))).IsSame(crate);

            index.UnregisterStation(station);
            index.UnregisterBoss(boss);
            index.UnregisterFurniture(crate);
            AssertBool(index.HasAnyAnchorAt(new Vector3I(3, 4, 5))).IsFalse();
            AssertBool(index.HasAnyLiveBoss()).IsFalse();
            AssertBool(index.HasLiveCrates()).IsFalse();

            // Verify lazy pruning when a registered node is freed without unregistering.
            index.RegisterStation(station);
            station.Free();
            station = null!;
            AssertBool(index.HasAnyAnchorAt(new Vector3I(3, 4, 5))).IsFalse();
        }
        finally
        {
            if (station != null && GodotObject.IsInstanceValid(station)) station.Free();
            if (GodotObject.IsInstanceValid(boss)) boss.Free();
            if (GodotObject.IsInstanceValid(table)) table.Free();
            if (GodotObject.IsInstanceValid(crate)) crate.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PlacedHouseItemDisablesPhysicsForStaticFurnitureAndKeepsItForDoors()
    {
        ModLoader.Initialize();
        var table = new PlacedHouseItem { FurnitureId = "WoodenTable", VoxelPos = Vector3I.Zero };
        var door = new PlacedHouseItem { FurnitureId = "AshWoodDoor", VoxelPos = new Vector3I(5, 0, 0) };
        try
        {
            table._Ready();
            door._Ready();

            AssertBool(table.IsPhysicsProcessing()).IsFalse();
            AssertBool(door.IsPhysicsProcessing()).IsTrue();
        }
        finally
        {
            table.Free();
            door.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PlacedBannerSharesSingleShaderMaterialAcrossInstances()
    {
        ModLoader.Initialize();
        var b1 = new PlacedHouseItem { FurnitureId = "SlimeBanner", VoxelPos = Vector3I.Zero };
        var b2 = new PlacedHouseItem { FurnitureId = "ZombieBanner", VoxelPos = new Vector3I(2, 0, 0) };
        try
        {
            AssertBool(PlacedHouseItem.MeshFor("SlimeBanner")?.HasMeta("hanging_banner") == true).IsTrue();
            b1._Ready();
            b2._Ready();

            var m1 = b1.GetNodeOrNull<MeshInstance3D>("FurnitureModel")?.MaterialOverride;
            var m2 = b2.GetNodeOrNull<MeshInstance3D>("FurnitureModel")?.MaterialOverride;
            AssertThat(m1).IsNotNull();
            AssertBool(ReferenceEquals(m1, m2)).IsTrue();
        }
        finally
        {
            b1.Free();
            b2.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArrowProjectileSharesStaticMeshesAndMaterials()
    {
        var a1 = new ArrowProjectile();
        var a2 = new ArrowProjectile();
        try
        {
            a1._Ready();
            a2._Ready();

            AssertInt(a1.GetChildCount()).IsEqual(3);
            AssertInt(a2.GetChildCount()).IsEqual(3);
            for (int i = 0; i < 3; i++)
            {
                var c1 = a1.GetChild<MeshInstance3D>(i);
                var c2 = a2.GetChild<MeshInstance3D>(i);
                AssertBool(ReferenceEquals(c1.Mesh, c2.Mesh)).IsTrue();
                AssertBool(ReferenceEquals(c1.MaterialOverride, c2.MaterialOverride)).IsTrue();
            }
        }
        finally
        {
            a1.Free();
            a2.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LocalAssetsSceneCachesExistingAndMissingPaths()
    {
        const string validPath = "res://src/items/dropped_item.tscn";
        var s1 = LocalAssets.Scene(validPath);
        var s2 = LocalAssets.Scene(validPath);
        AssertThat(s1).IsNotNull();
        AssertBool(ReferenceEquals(s1, s2)).IsTrue();
        AssertThat(LocalAssets.Scene("res://src/does_not_exist_wave2.tscn")).IsNull();
    }
}
