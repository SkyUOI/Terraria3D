using GdUnit4;
using Terraria3D.entities;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-HEALTH-VANILLA-1436: regression lock for vanilla 1.4.6.2 NPC.SetDefaults stats
/// (Classic / standard world) that were previously drifted in entities.json.
/// </summary>
[TestSuite]
public partial class EntityStatsVanillaParityTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CorrectedEntityStatsMatchVanillaSetDefaults()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        // NPC 1 Blue Slime: SetDefaults lifeMax=25, defense=2, damage=7.
        var blueSlime = EntityRegistry.Get("BlueSlime");
        AssertInt(blueSlime.BaseHealth).IsEqual(25);
        AssertInt(blueSlime.Defense).IsEqual(2);
        AssertInt(blueSlime.ContactDamage).IsEqual(7);

        // NetID -3 Green Slime (SetDefaultsFromNetId): life=14, defense=0, damage=6.
        var greenSlime = EntityRegistry.Get("GreenSlime");
        AssertInt(greenSlime.BaseHealth).IsEqual(14);
        AssertInt(greenSlime.Defense).IsEqual(0);
        AssertInt(greenSlime.ContactDamage).IsEqual(6);

        // NPC 2 Demon Eye: SetDefaults lifeMax=60, defense=2, damage=18.
        var demonEye = EntityRegistry.Get("DemonEye");
        AssertInt(demonEye.BaseHealth).IsEqual(60);
        AssertInt(demonEye.Defense).IsEqual(2);
        AssertInt(demonEye.ContactDamage).IsEqual(18);

        // NPC 209 Cyborg: SetDefaults lifeMax=500, defense=30.
        var cyborg = EntityRegistry.Get("Cyborg");
        AssertInt(cyborg.BaseHealth).IsEqual(500);
        AssertInt(cyborg.Defense).IsEqual(30);

        // NPC 22 Guide and NPC 453 Skeleton Merchant: SetDefaults defense=30.
        var guide = EntityRegistry.Get("Guide");
        AssertInt(guide.BaseHealth).IsEqual(250);
        AssertInt(guide.Defense).IsEqual(30);
        var skeletonMerchant = EntityRegistry.Get("SkeletonMerchant");
        AssertInt(skeletonMerchant.BaseHealth).IsEqual(250);
        AssertInt(skeletonMerchant.Defense).IsEqual(30);
    }
}
