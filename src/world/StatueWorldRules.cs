using System.Linq;

namespace Terraria3D.world;

/// <summary>One deterministic natural placement site for a statue item.</summary>
public readonly record struct StatueSite(string ItemId, int X, int Y, int Z);

/// <summary>
/// ITEM-STUB-STATUE-WORLD-SOURCES: remaining vanilla statue items generated as
/// world furniture in underground structures. Sites sit on verified solid floors
/// in the Jungle Temple, Underworld Ruined Fortress, Desert Pyramid, Glowing
/// Mushroom biome, Marble Cave and Granite Cave. Mining recovers the matching item.
/// </summary>
public static class StatueWorldRules
{
    // Vanilla statues are generated in underground structures (WorldGen statue
    // placement / cabin lists). The 3D project uses one deterministic site per
    // item across existing structures rather than the full procedural statue list.
    public static readonly StatueSite[] Sites =
    [
        // Jungle Temple (-90, -70): Golem chamber floor at TempleTopY - 30.
        new("LihzahrdStatue", -95, -51, -65),
        new("LihzahrdWatcherStatue", -93, -51, -65),
        new("LihzahrdGuardianStatue", -91, -51, -65),
        new("HornetStatue", -89, -51, -65),
        new("QueenStatue", -87, -51, -65),
        new("KingStatue", -85, -51, -65),
        new("PillarStatue", -93, -51, -64),
        new("SpearStatue", -91, -51, -64),
        new("SunflowerStatue", -89, -51, -64),
        new("TreeStatue", -87, -51, -64),

        // Underworld Ruined Fortress (18, 0): ground floor (HellFortFloorY + 1).
        new("ImpStatue", 17, -402, -5),
        new("BatStatue", 17, -402, -3),
        new("EyeballStatue", 18, -402, 3),
        new("GloomStatue", 17, -402, 5),

        // Underworld Ruined Fortress: mid floor (HellFortFloorY + 6).
        new("SkeletonStatue", 15, -397, -4),
        new("BoneSkeletonStatue", 19, -397, -4),
        new("UndeadVikingStatue", 13, -397, -2),
        new("ZombieArmStatue", 17, -397, -2),
        new("BloodZombieStatue", 21, -397, -2),
        new("HopliteStatue", 13, -397, 1),
        new("HarpyStatue", 17, -397, 1),
        new("MedusaStatue", 23, -397, 1),
        new("ReaperStatue", 15, -397, 4),
        new("WraithStatue", 19, -397, 4),

        // Underworld Ruined Fortress: top floor (HellFortFloorY + 11).
        new("GargoyleStatue", 17, -392, -4),
        new("ShieldStatue", 21, -392, -4),
        new("CorruptStatue", 13, -392, 0),
        new("CrabStatue", 15, -392, 2),
        new("SharkStatue", 19, -392, 2),
        new("DripplerStatue", 21, -392, 2),

        // Desert Pyramid Pharaoh chamber (-74, 82): floor at PyramidSurfaceY - 11.
        new("ChestStatue", -78, 37, 79),
        new("WomanStatue", -76, 37, 79),
        new("GoblinStatue", -74, 37, 79),
        new("BombStatue", -72, 37, 79),
        new("PotionStatue", -73, 37, 81),
        new("PotStatue", -73, 37, 83),

        // Glowing Mushroom biome (32, 72): floor at MushroomCenterY - 4.
        new("HeartStatue", 30, -48, 66),
        new("BootStatue", 32, -48, 66),
        new("SwordStatue", 34, -48, 66),
        new("AxeStatue", 25, -48, 67),
        new("PickaxeStatue", 27, -48, 67),
        new("AnvilStatue", 36, -48, 67),
        new("HammerStatue", 38, -48, 67),
        new("StarStatue", 29, -48, 68),
        new("BowStatue", 31, -48, 68),
        new("BoomerangStatue", 33, -48, 68),

        // Marble Cave (54, -44): main floor at MarbleCenterY - 3.
        new("UnicornStatue", 51, -34, -47),
        new("PigronStatue", 53, -34, -47),
        new("SlimeStatue", 55, -34, -47),
        new("WallCreeperStatue", 57, -34, -47),

        // Granite Cave (-54, 62): main floor at GraniteCenterY - 4.
        new("GraniteGolemStatue", -55, -60, 58),
        new("CrossStatue", -53, -60, 58),
        new("JellyfishStatue", -57, -60, 59),
        new("PiranhaStatue", -52, -60, 59),
    ];

    public static readonly string[] AllItemIds = [.. Sites.Select(s => s.ItemId)];
}
