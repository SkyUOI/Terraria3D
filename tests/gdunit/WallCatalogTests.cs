using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WALL-PLACE-ALL: WallCatalog maps all 214 registered wall items to their vanilla
/// createWall / DefaultToPlaceableWall texture sheets.
/// </summary>
[TestSuite]
public partial class WallCatalogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void WallCatalogMapsAllWallItemsToVanillaTextures()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;

        AssertInt(WallCatalog.Count).IsEqual(214);
        AssertInt(WallCatalog.WallIds.Values.Distinct().Count()).IsEqual(214);
        foreach (var (id, wallId) in WallCatalog.WallIds)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing wall item {id}").IsTrue();
            AssertBool(WallCatalog.IsWallItem(id)).IsTrue();
            AssertBool(WallCatalog.TryGetWallId(id, out int parsed)).IsTrue();
            AssertInt(parsed).IsEqual(wallId);
            AssertString(WallCatalog.TextureName(id)).IsEqual($"Wall_{wallId}");
            string texturePath = $"res://resources/images/Wall_{wallId}.png";
            AssertBool(ResourceLoader.Exists(texturePath))
                .OverrideFailureMessage($"Missing wall texture {texturePath} for {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"Missing wall item icon for {id}").IsNotNull();
        }

        AssertInt(WallCatalog.WallIds["StoneWall"]).IsEqual(1);
        AssertInt(WallCatalog.WallIds["WoodWall"]).IsEqual(4);
        AssertInt(WallCatalog.WallIds["DirtWall"]).IsEqual(16);
        AssertInt(WallCatalog.WallIds["WhiteDynastyWall"]).IsEqual(142);
        AssertInt(WallCatalog.WallIds["CopperPlatingWall"]).IsEqual(146);
        AssertInt(WallCatalog.WallIds["ChlorophyteBrickWall"]).IsEqual(173);
        AssertInt(WallCatalog.WallIds["SillyBalloonPinkWall"]).IsEqual(228);
        AssertInt(WallCatalog.WallIds["ShimmerWall"]).IsEqual(321);

        AssertBool(WallCatalog.IsWallItem("StoneBlock")).IsFalse();
        AssertBool(WallCatalog.IsWallItem("Torch")).IsFalse();
        AssertBool(WallCatalog.IsWallItem(null)).IsFalse();
        AssertBool(WallCatalog.IsWallItem(string.Empty)).IsFalse();
        AssertString(WallCatalog.TextureName("StoneBlock")).IsEqual(string.Empty);
    }
}
