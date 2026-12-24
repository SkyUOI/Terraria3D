using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-BANNER-WORLD-SOURCES: 23 remaining decorative banners have registered
/// hanging-banner models and deterministic world placement sites.
/// </summary>
[TestSuite]
public partial class BannerWorldSourceTests
{
    private static readonly string[] ExpectedBanners =
    [
        "AnkhBanner", "SnakeBanner", "OmegaBanner", "WorldBanner", "SunBanner", "GravityBanner",
        "MarchingBonesBanner", "NecromanticSign", "RustedCompanyStandard", "RaggedBrotherhoodSigil",
        "MoltenLegionFlag", "DiabolicSigil", "HellboundBanner", "HellHammerBanner", "HelltowerBanner",
        "LostHopesofManBanner", "ObsidianWatcherBanner", "LavaEruptsBanner", "BlueCultistFighterBanner",
        "WhiteCultistCasterBanner", "WhiteCultistFighterBanner", "SeveredHandBanner", "PoisonousSporeBanner",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void BannerWorldSitesCoverAllRegisteredHangingBanners()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(BannerWorldRules.Sites.Length).IsEqual(23);
        var ids = BannerWorldRules.AllItemIds;
        AssertInt(ids.Length).IsEqual(23);
        AssertInt(ids.Distinct(StringComparer.Ordinal).Count()).IsEqual(23);
        AssertInt(ids.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(ExpectedBanners.OrderBy(x => x, StringComparer.Ordinal))
            ? 1 : 0).OverrideFailureMessage("Banner list mismatch").IsEqual(1);
        AssertInt(BannerWorldRules.Sites.Select(s => (s.X, s.Y, s.Z)).Distinct().Count()).IsEqual(23);

        foreach (var site in BannerWorldRules.Sites)
        {
            string id = site.ItemId;
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Terraria3D.items.ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing banner model {id}").IsTrue();
            AssertBool(PlacedHouseItem.MeshFor(id)?.HasMeta("hanging_banner") == true)
                .OverrideFailureMessage($"{id} must be a hanging banner mesh").IsTrue();
            int support = Blocks.Model(site.SupportBlock);
            AssertInt(support).OverrideFailureMessage($"Missing support block {site.SupportBlock}").IsGreater(0);
            AssertBool(Blocks.IsPlatformModel(support) || Blocks.IsSolidModel(support))
                .OverrideFailureMessage($"{site.SupportBlock} must support a hanging banner").IsTrue();
        }
    }
}
