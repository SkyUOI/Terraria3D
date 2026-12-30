namespace Terraria3D.world;

/// <summary>
/// Pure vanilla 1.4.6.2 WorldGen.KillTile side-effect rules for registered 3D tiles:
/// tile 51 cobweb/wall 62 item suppression, tile 225 hive honey/bees, tile 58/230 lava
/// refill, tile 57 For the Worthy Ash cascade and tile 419 logic-lamp gate poke.
/// </summary>
public static class MiningKillTileRules
{
    public const string CobwebBlockId = "CobwebBlock";
    public const string SpiderWallId = "SpiderWallUnsafe";
    public const string HiveBlockId = "HiveBlock";
    public const int CobwebTileId = 51;
    public const int AshTileId = 57;
    public const int HellstoneTileId = 58;
    public const int HiveTileId = 225;
    public const int CrispyHoneyTileId = 230;
    public const int LogicGateLampTileId = 419;

    /// <summary>Vanilla lava/liquid = 128 out of 255 maps to level 4 of 8 simulation cells.</summary>
    public const int LavaFillLevel = 4;
    /// <summary>Vanilla liquid = 255 maps to a full 8/8 simulation cell.</summary>
    public const int HoneyFillLevel = 8;
    /// <summary>Vanilla liquid = 64 maps to 2/8 simulation cells (64/255 * 8 ≈ 2).</summary>
    public const int RemixIceWaterFillLevel = 2;

    /// <summary>KillTile: tile 51 under wall 62 suppresses item drops for genRand.Next(4) != 0.</summary>
    public static bool ShouldSuppressCobwebItem(bool hasSpiderWall, int rollNext4) =>
        hasSpiderWall && rollNext4 != 0;

    /// <summary>KillTile: tile 58 below UnderworldLayer fills the vacated cell with lava 128.</summary>
    public static bool ShouldFillLavaOnHellstoneBreak(bool underworld) => underworld;

    /// <summary>KillTile: tile 230 in For the Worthy fills with lava 128 on genRand.Next(2) == 0.</summary>
    public static bool ShouldFillLavaOnCrispyHoneyBreak(bool getGoodWorld, int rollNext2) =>
        getGoodWorld && rollNext2 == 0;

    /// <summary>KillTile_GetItemDrops case 225: genRand.Next(3) == 0 converts the hive tile to honey.</summary>
    public static bool ShouldHiveConvertToHoney(int rollNext3) => rollNext3 == 0;

    /// <summary>KillTile_GetItemDrops case 225: otherwise 1/2 chance to spawn bees.</summary>
    public static bool ShouldHiveSpawnBees(int rollNext2) => rollNext2 == 0;

    /// <summary>Vanilla hive break spawns one bee, or two when Next(3) == 0.</summary>
    public static int HiveBeeCount(int rollNext3) => rollNext3 == 0 ? 2 : 1;

    /// <summary>Vanilla Main.rand.Next(210, 212): 210 = Bee, 211 = BeeSmall.</summary>
    public static string HiveBeeType(int roll0To1) => roll0To1 == 0 ? "Bee" : "BeeSmall";

    /// <summary>
    /// KillTile For the Worthy tile 57 chain: neighbor Ash with no solid tile below breaks
    /// with no item on genRand.Next(2) == 0 and spawns Projectile 40 (AshBallFalling).
    /// </summary>
    public static bool ShouldAshCascade(bool getGoodWorld, bool isAshBlock, bool solidBelow, int rollNext2) =>
        getGoodWorld && isAshBlock && !solidBelow && rollNext2 == 0;

    /// <summary>Tile 419 logic gate lamps (off/on/faulty) poke the gate below when mined.</summary>
    public static bool IsLogicGateLampType(string? deviceType) => deviceType is
        "LogicGateLamp_Off" or "LogicGateLamp_On" or "LogicGateLamp_Faulty";

    /// <summary>
    /// Vanilla WorldGen.KillTile post-break liquid rule: tile 147 Snow, tile 224 Slush or
    /// TileID.Sets.Ices (161/163/164/200) in GetGood+Remix+not Drunk worlds fill water
    /// level 64 (64/255 ≈ 2/8 cells) on genRand.Next(2) == 0.
    /// </summary>
    public static bool IsRemixIceWaterBlock(string? blockId) => blockId is
        "Snow" or "SlushBlock" or "Ice" or "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock";

    public static bool ShouldFillWaterOnRemixIceBreak(bool getGoodWorld, bool remixWorld,
        bool drunkWorld, int rollNext2) =>
        getGoodWorld && remixWorld && !drunkWorld && rollNext2 == 0;
}
