using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-STATUE-WORLD-SOURCES: 54 remaining statue items have registered
/// world placement sites, vanilla items and placed 3D/2D statue models.
/// </summary>
[TestSuite]
public partial class StatueWorldSourceTests
{
    private static readonly string[] ExpectedStatues =
    [
        "StarStatue", "SwordStatue", "SlimeStatue", "GoblinStatue", "ShieldStatue", "BatStatue",
        "SkeletonStatue", "ReaperStatue", "WomanStatue", "ImpStatue", "GargoyleStatue", "GloomStatue",
        "HornetStatue", "BombStatue", "CrabStatue", "HammerStatue", "PotionStatue", "SpearStatue",
        "CrossStatue", "JellyfishStatue", "BowStatue", "BoomerangStatue", "BootStatue", "ChestStatue",
        "AxeStatue", "CorruptStatue", "TreeStatue", "AnvilStatue", "PickaxeStatue", "EyeballStatue",
        "PillarStatue", "HeartStatue", "PotStatue", "SunflowerStatue", "KingStatue", "QueenStatue",
        "PiranhaStatue", "SharkStatue", "LihzahrdStatue", "LihzahrdWatcherStatue", "LihzahrdGuardianStatue",
        "WallCreeperStatue", "UnicornStatue", "DripplerStatue", "WraithStatue", "BoneSkeletonStatue",
        "UndeadVikingStatue", "MedusaStatue", "HarpyStatue", "PigronStatue", "HopliteStatue",
        "GraniteGolemStatue", "ZombieArmStatue", "BloodZombieStatue",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void StatueWorldSitesCoverAllRegisteredStatueModels()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(StatueWorldRules.Sites.Length).IsEqual(54);
        var ids = StatueWorldRules.AllItemIds;
        AssertInt(ids.Length).IsEqual(54);
        AssertInt(ids.Distinct(StringComparer.Ordinal).Count()).IsEqual(54);
        AssertInt(ids.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(ExpectedStatues.OrderBy(x => x, StringComparer.Ordinal))
            ? 1 : 0).OverrideFailureMessage("Statue list mismatch").IsEqual(1);
        AssertInt(StatueWorldRules.Sites.Select(s => (s.X, s.Y, s.Z)).Distinct().Count()).IsEqual(54);

        foreach (string id in ids)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Terraria3D.items.ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing placed statue model {id}").IsTrue();
        }
    }
}
