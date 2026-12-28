using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-FALLING-SEED-CLEANUP-AND-SUFFOCATION: vanilla WorldGen.FinalSeedCleanup
/// conversions for the six registered falling blocks.
/// </summary>
[TestSuite]
public partial class SeedFinalCleanupTests
{
    private static ushort Model(string id) => (ushort)Blocks.Model(id);

    private static string IdAt(ushort[] data, int sx, int sy, int x, int y, int z = 0) =>
        Blocks.Id(data[(z * sx + x) * sy + y]);

    private static void Set(ushort[] data, int sx, int sy, int x, int y, string id, int z = 0) =>
        data[(z * sx + x) * sy + y] = Model(id);

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaFinalSeedCleanupMappingsAndPlacementRule()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // Vanilla FinalSeedCleanup switch(num2): exact six registered falling block targets.
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("Sand")).IsEqual("HardenedSand");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("EbonsandBlock")).IsEqual("CorruptHardenedSand");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("CrimsandBlock")).IsEqual("CrimsonHardenedSand");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("Pearlsand")).IsEqual("HallowHardenedSand");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("SiltBlock")).IsEqual("Stone");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("SlushBlock")).IsEqual("Snow");
        AssertString(SeedFinalCleanup.HardenedBlockIdFor("Stone")).IsEqual(string.Empty);

        // Supported Sand over solid Stone stays untouched.
        {
            const int sx = 1, sy = 5;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 0, "Stone");
            Set(data, sx, sy, 0, 1, "Sand");
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).IsEqual(0);
            AssertString(IdAt(data, sx, sy, 0, 1)).IsEqual("Sand");
            AssertString(IdAt(data, sx, sy, 0, 0)).IsEqual("Stone");
        }

        // Floating Sand over air: vanilla FinalSeedCleanup inserts HardenedSand BELOW
        // the Sand (tile3.ResetToType) so the Sand itself remains and is supported.
        {
            const int sx = 1, sy = 6;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 3, "Sand");
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).IsEqual(1);
            AssertString(IdAt(data, sx, sy, 0, 3)).IsEqual("Sand");
            AssertString(IdAt(data, sx, sy, 0, 2)).IsEqual("HardenedSand");
            AssertString(IdAt(data, sx, sy, 0, 1)).IsEqual("Air");
        }

        // All six registered falling blocks convert unsupported air below to their vanilla target.
        foreach (var (falling, target) in new[]
                 {
                     ("Sand", "HardenedSand"),
                     ("EbonsandBlock", "CorruptHardenedSand"),
                     ("CrimsandBlock", "CrimsonHardenedSand"),
                     ("Pearlsand", "HallowHardenedSand"),
                     ("SiltBlock", "Stone"),
                     ("SlushBlock", "Snow"),
                 })
        {
            const int sx = 1, sy = 6;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 4, falling);
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).OverrideFailureMessage(falling).IsEqual(1);
            AssertString(IdAt(data, sx, sy, 0, 4)).OverrideFailureMessage(falling + " self").IsEqual(falling);
            AssertString(IdAt(data, sx, sy, 0, 3)).OverrideFailureMessage(falling + " target").IsEqual(target);
        }

        // Vanilla SolidTile3 excludes solid-top WoodPlatform, so unsupported Sand directly
        // above a platform replaces the below cell with its hardened target.
        {
            const int sx = 1, sy = 6;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 1, "WoodPlatform");
            Set(data, sx, sy, 0, 2, "Sand");
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).IsEqual(1);
            AssertString(IdAt(data, sx, sy, 0, 2)).IsEqual("Sand");
            AssertString(IdAt(data, sx, sy, 0, 1)).IsEqual("HardenedSand");
        }

        // Falling blocks stack as solid support for the block above; only the bottom
        // unsupported one inserts hardening below.
        {
            const int sx = 1, sy = 7;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 1, "SlushBlock");
            Set(data, sx, sy, 0, 2, "SlushBlock");
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).IsEqual(1);
            AssertString(IdAt(data, sx, sy, 0, 1)).IsEqual("SlushBlock");
            AssertString(IdAt(data, sx, sy, 0, 2)).IsEqual("SlushBlock");
            AssertString(IdAt(data, sx, sy, 0, 0)).IsEqual("Snow");
        }

        // Bottom chunk row y=0 is skipped (below-neighbor is in another chunk); top row is
        // safe for multiple columns and uses assumed air above.
        {
            const int sx = 2, sy = 4;
            var data = new ushort[sx * sy];
            Set(data, sx, sy, 0, 0, "Sand");
            Set(data, sx, sy, 0, sy - 1, "Sand");
            Set(data, sx, sy, 1, sy - 1, "SiltBlock");
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, sy, 1));
            AssertInt(changed).IsEqual(2);
            AssertString(IdAt(data, sx, sy, 0, 0)).IsEqual("Sand"); // skipped bottom boundary
            AssertString(IdAt(data, sx, sy, 0, sy - 1)).IsEqual("Sand");
            AssertString(IdAt(data, sx, sy, 0, sy - 2)).IsEqual("HardenedSand");
            AssertString(IdAt(data, sx, sy, 1, sy - 1)).IsEqual("SiltBlock");
            AssertString(IdAt(data, sx, sy, 1, sy - 2)).IsEqual("Stone");
        }

        // Generator extended top row (height sy+1): a falling block in the extra row above
        // the chunk hardens the original chunk's top row (previous bottom-row boundary case).
        {
            const int contentSy = 4;
            const int extSy = contentSy + 1;
            const int sx = 1;
            var data = new ushort[sx * extSy];
            Set(data, sx, extSy, 0, contentSy, "Sand"); // extra row just above chunk top
            int changed = SeedFinalCleanup.Apply(data, new Vector3I(sx, extSy, 1));
            AssertInt(changed).IsEqual(1);
            AssertString(IdAt(data, sx, extSy, 0, contentSy)).IsEqual("Sand");
            AssertString(IdAt(data, sx, extSy, 0, contentSy - 1)).IsEqual("HardenedSand");
        }
    }
}
