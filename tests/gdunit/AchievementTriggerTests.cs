using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.achievements;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ACHIEVEMENT-TRIGGERS-VANILLA-CONDITIONS: the four vanilla achievement IDs that
/// were registered without unlock hooks now mirror AchievementInitializer
/// conditions (TIMBER wood pickup, BENCHED workbench craft, YOU_CAN_DO_IT dawn,
/// EYE_ON_YOU Eye of Cthulhu kill).
/// </summary>
[TestSuite]
public partial class AchievementTriggerTests
{
    private static void InitializeRegistries()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        AchievementRegistry.SetRegistry(ModLoader.Content.Achievements);
        AchievementManager.ResetForTest();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaSetsMatchItemRegistryAndAchievementCategories()
    {
        InitializeRegistries();
        AssertInt(VanillaAchievementTriggers.TimberWoodItems.Count).IsEqual(10);
        AssertInt(VanillaAchievementTriggers.WorkbenchItems.Count).IsEqual(44);
        AssertBool(DirectoryContains(VanillaAchievementTriggers.TimberWoodItems, "Wood")).IsTrue();
        AssertBool(DirectoryContains(VanillaAchievementTriggers.WorkbenchItems, "WorkBench")).IsTrue();
        AssertBool(DirectoryContains(VanillaAchievementTriggers.WorkbenchItems, "GoldenWorkbench")).IsTrue();
        AssertBool(DirectoryContains(VanillaAchievementTriggers.WorkbenchItems, "BlueDungeonWorkBench")).IsTrue();
        AssertBool(VanillaAchievementTriggers.IsTimberWood("Gel")).IsFalse();
        AssertBool(VanillaAchievementTriggers.IsWorkbenchItem("WoodenTable")).IsFalse();

        foreach (string id in VanillaAchievementTriggers.TimberWoodItems)
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing wood item {id}").IsTrue();
        foreach (string id in VanillaAchievementTriggers.WorkbenchItems)
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing workbench item {id}").IsTrue();

        foreach (string id in new[]
                 {
                     VanillaAchievementTriggers.TimberId, VanillaAchievementTriggers.BenchedId,
                     VanillaAchievementTriggers.YouCanDoItId, VanillaAchievementTriggers.EyeOnYouId,
                     VanillaAchievementTriggers.PetThePetId,
                 })
            AssertBool(AchievementRegistry.Data.ContainsKey(id))
                .OverrideFailureMessage($"Missing achievement definition {id}").IsTrue();
    }

    private static bool DirectoryContains(IReadOnlySet<string> set, string id) => set.Contains(id);

    [TestCase]
    [RequireGodotRuntime]
    public void WoodPickupUnlocksTimberOnlyWhenAnItemEntersInventory()
    {
        InitializeRegistries();
        var inventory = new Inventory();

        AssertInt(inventory.AddItem("Gel", 1)).IsEqual(0);
        AssertBool(AchievementManager.IsUnlocked("TIMBER")).IsFalse();

        // Full inventory: AddItem returns the whole amount, so nothing was picked up.
        foreach (var slot in inventory.Main)
        {
            slot.ItemId = "DirtBlock";
            slot.Amount = ItemRegistry.Get("DirtBlock").MaxStack;
            slot.PrefixId = 0;
        }
        AssertInt(inventory.AddItem("Wood", 1)).IsEqual(1);
        AssertBool(AchievementManager.IsUnlocked("TIMBER"))
            .OverrideFailureMessage("Failed pickup must not unlock TIMBER").IsFalse();

        var empty = new Inventory();
        AssertInt(empty.AddItem("Wood", 1)).IsEqual(0);
        AssertBool(AchievementManager.IsUnlocked("TIMBER")).IsTrue();

        // Every vanilla ItemPickupCondition wood ID triggers the same condition.
        foreach (string wood in VanillaAchievementTriggers.TimberWoodItems)
        {
            AchievementManager.ResetForTest();
            var inv = new Inventory();
            AssertInt(inv.AddItem(wood, 1)).IsEqual(0);
            AssertBool(AchievementManager.IsUnlocked("TIMBER"))
                .OverrideFailureMessage($"{wood} should unlock TIMBER").IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CraftingAnyWorkbenchUnlocksBenched()
    {
        InitializeRegistries();
        var inventory = new Inventory();
        inventory.AddItem("Wood", 20);
        AchievementManager.ResetForTest();

        var stations = new HashSet<string> { "WorkBench" };
        var chair = CraftingSystem.AllRecipes().First(r => r.ResultItemId == "WoodenChair");
        AssertBool(CraftingSystem.TryCraft(inventory, chair, stations)).IsTrue();
        AssertBool(AchievementManager.IsUnlocked("BENCHED"))
            .OverrideFailureMessage("Non-workbench craft must not unlock BENCHED").IsFalse();

        AssertBool(CraftingSystem.TryCraftById(inventory, "WorkBench")).IsTrue();
        AssertBool(AchievementManager.IsUnlocked("BENCHED")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DawnTransitionUnlocksYouCanDoIt()
    {
        InitializeRegistries();
        var cycle = new DayCycle();
        try
        {
            cycle.SetMinutesForTest(100.0);
            AssertInt(cycle.AdvanceTimeForTest(10.0)).IsEqual(0);
            AssertBool(AchievementManager.IsUnlocked("YOU_CAN_DO_IT"))
                .OverrideFailureMessage("No dawn crossed yet").IsFalse();

            cycle.SetMinutesForTest(269.5);
            AssertInt(cycle.AdvanceTimeForTest(2.0)).IsEqual(1);
            AssertInt(cycle.DayCount).IsEqual(1);
            AssertBool(AchievementManager.IsUnlocked("YOU_CAN_DO_IT")).IsTrue();

            // A dead player does not survive the night (vanilla enemy-death guard analogy).
            AchievementManager.ResetForTest();
            AssertBool(VanillaAchievementTriggers.NotifyDawn(false)).IsFalse();
            AssertBool(AchievementManager.IsUnlocked("YOU_CAN_DO_IT")).IsFalse();
        }
        finally
        {
            cycle.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EyeOfCthulhuDefeatUnlocksEyeOnYou()
    {
        InitializeRegistries();
        AssertBool(VanillaAchievementTriggers.NotifyNpcDefeated("Skeletron")).IsFalse();
        AssertBool(AchievementManager.IsUnlocked("EYE_ON_YOU")).IsFalse();

        AssertBool(VanillaAchievementTriggers.NotifyNpcDefeated("EyeOfCthulhu")).IsTrue();
        AssertBool(AchievementManager.IsUnlocked("EYE_ON_YOU")).IsTrue();
        // Re-defeating the boss is idempotent.
        AssertBool(VanillaAchievementTriggers.NotifyNpcDefeated("EyeOfCthulhu")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PetThePetTriggerUnlocksFeelingPetty()
    {
        InitializeRegistries();
        AssertBool(AchievementManager.IsUnlocked("PET_THE_PET")).IsFalse();
        AssertBool(VanillaAchievementTriggers.NotifyPetThePet()).IsTrue();
        AssertBool(AchievementManager.IsUnlocked("PET_THE_PET")).IsTrue();
        AssertBool(VanillaAchievementTriggers.NotifyPetThePet()).IsFalse();
    }
}
