using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NATURAL-WALL-STREAMING-REMAINING-BIOMES: vanilla unsafe natural walls must be
/// known to WallSystem (IsKnownWall) without becoming placeable wall items, and
/// their original Wall_&lt;id&gt;.png sheets must be present in resources/images.
/// </summary>
[TestSuite]
public partial class NaturalWallCatalogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void NaturalUnsafeWallsAreKnownNonPlaceableCatalogEntriesWithVanillaTextures()
    {
        (string Id, int Numeric)[] expected =
        [
            ("MudWallUnsafe", 15),
            ("JungleWallUnsafe", 64),
            ("MushroomWallUnsafe", 80),
            ("EbonstoneWallUnsafe", 3),
            ("PearlstoneWallUnsafe", 28),
            ("SnowWallUnsafe", 40),
            ("GrassWallUnsafe", 63),
            ("CorruptGrassWallUnsafe", 69),
            ("HallowedGrassWallUnsafe", 70),
            ("IceWallUnsafe", 71),
            ("CrimsonGrassWallUnsafe", 81),
            ("CrimstoneWallUnsafe", 83),
            ("MarbleWallUnsafe", 178),
            ("GraniteWallUnsafe", 180),
        ];
        foreach (var (id, numeric) in expected)
        {
            AssertBool(WallCatalog.IsNaturalWall(id))
                .OverrideFailureMessage($"{id} must be a natural wall").IsTrue();
            AssertBool(WallCatalog.IsWallItem(id))
                .OverrideFailureMessage($"{id} must not be a placeable wall item").IsFalse();
            AssertBool(WallCatalog.IsKnownWall(id))
                .OverrideFailureMessage($"{id} must be known to WallSystem").IsTrue();
            AssertBool(WallCatalog.TryGetWallId(id, out int wallId))
                .OverrideFailureMessage($"TryGetWallId failed for {id}").IsTrue();
            AssertInt(wallId).OverrideFailureMessage($"{id} wall id").IsEqual(numeric);
            AssertString(WallCatalog.TextureName(id))
                .OverrideFailureMessage($"{id} texture name").IsEqual($"Wall_{numeric}");
            AssertBool(ResourceLoader.Exists($"res://resources/images/Wall_{numeric}.png"))
                .OverrideFailureMessage($"Missing resources/images/Wall_{numeric}.png").IsTrue();
        }

        // Existing placeable item walls remain item walls, not natural-only entries.
        foreach (string itemWall in new[]
                 {
                     "StoneWall", "SandstoneWallUnsafe", "HardenedSandWallUnsafe", "SpiderWallUnsafe",
                 })
        {
            AssertBool(WallCatalog.IsWallItem(itemWall))
                .OverrideFailureMessage($"{itemWall} must remain a placeable wall item").IsTrue();
            AssertBool(WallCatalog.IsNaturalWall(itemWall))
                .OverrideFailureMessage($"{itemWall} must not become natural-only").IsFalse();
            AssertBool(WallCatalog.IsKnownWall(itemWall)).IsTrue();
        }
    }
}
