using System;
using System.Linq;
using GdUnit4;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Regression for COM-REMOVED-RECIPE-SOURCES-MECHANIC-SHOP-BATCH loot sources:
/// ItemDropDatabase npcNetIds9 gives Clothier Voodoo Doll (1307) at 1/300 to the six
/// Dungeon skeleton enemies, and the already-present Guide Voodoo Doll / Slime Staff
/// sources keep their vanilla chances.
/// </summary>
[TestSuite]
public partial class MechanicSourcesTests
{
    private static void AssertDrop(string entityId, string itemId, float chance)
    {
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        if (!tables.TryGetValue(entityId, out entries)) return;
        var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        if (entry == null) return;
        AssertBool(MathF.Abs(entry.DropChance - chance) < 0.0001f)
            .OverrideFailureMessage($"{entityId} {itemId} drop chance {entry.DropChance} != {chance}")
            .IsTrue();
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min amount").IsEqual(1);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max amount").IsEqual(1);
    }

    [TestCase]
    public void RemovedRecipeItemsHaveVanillaSources()
    {
        ModLoader.Initialize();
        foreach (string skeleton in new[]
        {
            "AngryBones", "DarkCaster", "AngryBonesBig", "AngryBonesBigMuscle",
            "AngryBonesBigHelmet", "LibrarianSkeleton",
        })
            AssertDrop(skeleton, "ClothierVoodooDoll", 1f / 300f);

        AssertDrop("KingSlime", "SlimeStaff", 0.0333f);
        AssertDrop("VoodooDemon", "GuideVoodooDoll", 1f);
    }
}
