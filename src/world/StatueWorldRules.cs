using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic natural placement site for a statue item.</summary>
public readonly record struct StatueSite(string ItemId, int X, int Y, int Z);

/// <summary>
/// ITEM-STUB-STATUE-WORLD-SOURCES: remaining vanilla statue items generated as
/// world furniture in underground structures. Sites sit on verified solid floors
/// in the Jungle Temple, Underworld Ruined Fortress, Desert Pyramid, Glowing
/// Mushroom biome, Marble Cave and Granite Cave. Mining recovers the matching item.
/// Sites are derived from the seed-driven WorldFeatures structure centers so the
/// deterministic placements follow the generated rooms for every world seed.
/// </summary>
public static class StatueWorldRules
{
    // Vanilla statues are generated in underground structures (WorldGen statue
    // placement / cabin lists). The 3D project uses one deterministic site per
    // item across existing structures rather than the full procedural statue list.
    public static StatueSite[] Sites => BuildSites();

    private static StatueSite[] BuildSites()
    {
        int tcx = WorldFeatures.TempleCenterX, tcz = WorldFeatures.TempleCenterZ;
        int templeY = WorldFeatures.TempleTopY - 30;

        int hfx = WorldFeatures.HellFortCenterX, hfz = WorldFeatures.HellFortCenterZ;
        int hfY = WorldFeatures.HellFortFloorY;

        int px = WorldFeatures.PyramidCenterX, pz = WorldFeatures.PyramidCenterZ;
        int pyramidY = WorldFeatures.PyramidSurfaceY - 11;

        int mx = WorldFeatures.MushroomCenterX, mz = WorldFeatures.MushroomCenterZ;
        int mushroomY = WorldFeatures.MushroomCenterY - 4;

        int mbx = WorldFeatures.MarbleCenterX, mbz = WorldFeatures.MarbleCenterZ;
        int marbleY = WorldFeatures.MarbleCenterY - 3;

        int gx = WorldFeatures.GraniteCenterX, gz = WorldFeatures.GraniteCenterZ;
        int graniteY = WorldFeatures.GraniteCenterY - 4;

        return
        [
            // Jungle Temple (-90, -70): Golem chamber floor at TempleTopY - 30.
            new("LihzahrdStatue", tcx - 5, templeY, tcz + 5),
            new("LihzahrdWatcherStatue", tcx - 3, templeY, tcz + 5),
            new("LihzahrdGuardianStatue", tcx - 1, templeY, tcz + 5),
            new("HornetStatue", tcx + 1, templeY, tcz + 5),
            new("QueenStatue", tcx + 3, templeY, tcz + 5),
            new("KingStatue", tcx + 5, templeY, tcz + 5),
            new("PillarStatue", tcx - 3, templeY, tcz + 6),
            new("SpearStatue", tcx - 1, templeY, tcz + 6),
            new("SunflowerStatue", tcx + 1, templeY, tcz + 6),
            new("TreeStatue", tcx + 3, templeY, tcz + 6),

            // Underworld Ruined Fortress (18, 0): ground floor (HellFortFloorY + 1).
            new("ImpStatue", hfx - 1, hfY + 1, hfz - 5),
            new("BatStatue", hfx - 1, hfY + 1, hfz - 3),
            new("EyeballStatue", hfx, hfY + 1, hfz + 3),
            new("GloomStatue", hfx - 1, hfY + 1, hfz + 5),

            // Underworld Ruined Fortress: mid floor (HellFortFloorY + 6).
            new("SkeletonStatue", hfx - 3, hfY + 6, hfz - 4),
            new("BoneSkeletonStatue", hfx + 1, hfY + 6, hfz - 4),
            new("UndeadVikingStatue", hfx - 5, hfY + 6, hfz - 2),
            new("ZombieArmStatue", hfx - 1, hfY + 6, hfz - 2),
            new("BloodZombieStatue", hfx + 3, hfY + 6, hfz - 2),
            new("HopliteStatue", hfx - 5, hfY + 6, hfz + 1),
            new("HarpyStatue", hfx - 1, hfY + 6, hfz + 1),
            new("MedusaStatue", hfx + 5, hfY + 6, hfz + 1),
            new("ReaperStatue", hfx - 3, hfY + 6, hfz + 4),
            new("WraithStatue", hfx + 1, hfY + 6, hfz + 4),

            // Underworld Ruined Fortress: top floor (HellFortFloorY + 11).
            new("GargoyleStatue", hfx - 1, hfY + 11, hfz - 4),
            new("ShieldStatue", hfx + 3, hfY + 11, hfz - 4),
            new("CorruptStatue", hfx - 5, hfY + 11, hfz),
            new("CrabStatue", hfx - 3, hfY + 11, hfz + 2),
            new("SharkStatue", hfx + 1, hfY + 11, hfz + 2),
            new("DripplerStatue", hfx + 3, hfY + 11, hfz + 2),

            // Desert Pyramid Pharaoh chamber (-74, 82): floor at PyramidSurfaceY - 11.
            new("ChestStatue", px - 4, pyramidY, pz - 3),
            new("WomanStatue", px - 2, pyramidY, pz - 3),
            new("GoblinStatue", px, pyramidY, pz - 3),
            new("BombStatue", px + 2, pyramidY, pz - 3),
            new("PotionStatue", px + 1, pyramidY, pz - 1),
            new("PotStatue", px + 1, pyramidY, pz + 1),

            // Glowing Mushroom biome (32, 72): floor at MushroomCenterY - 4.
            new("HeartStatue", mx - 2, mushroomY, mz - 6),
            new("BootStatue", mx, mushroomY, mz - 6),
            new("SwordStatue", mx + 2, mushroomY, mz - 6),
            new("AxeStatue", mx - 7, mushroomY, mz - 5),
            new("PickaxeStatue", mx - 5, mushroomY, mz - 5),
            new("AnvilStatue", mx + 4, mushroomY, mz - 5),
            new("HammerStatue", mx + 6, mushroomY, mz - 5),
            new("StarStatue", mx - 3, mushroomY, mz - 4),
            new("BowStatue", mx - 1, mushroomY, mz - 4),
            new("BoomerangStatue", mx + 1, mushroomY, mz - 4),

            // Marble Cave (54, -44): main floor at MarbleCenterY - 3.
            new("UnicornStatue", mbx - 3, marbleY, mbz - 3),
            new("PigronStatue", mbx - 1, marbleY, mbz - 3),
            new("SlimeStatue", mbx + 1, marbleY, mbz - 3),
            new("WallCreeperStatue", mbx + 3, marbleY, mbz - 3),

            // Granite Cave (-54, 62): main floor at GraniteCenterY - 4.
            new("GraniteGolemStatue", gx - 1, graniteY, gz - 4),
            new("CrossStatue", gx + 1, graniteY, gz - 4),
            new("JellyfishStatue", gx - 3, graniteY, gz - 3),
            new("PiranhaStatue", gx + 2, graniteY, gz - 3),
        ];
    }

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
