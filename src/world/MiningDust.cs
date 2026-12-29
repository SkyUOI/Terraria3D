using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.world;

/// <summary>
/// Vanilla WorldGen.KillTile_GetTileDustAmount / KillTile_MakeTileDust mapping for the
/// voxel block palette. Spawns authentic Dust.png bursts through VanillaDustBurst.
/// </summary>
public static class MiningDust
{
    public const string GroupName = "mining_dust";

    // WorldGen.KillTile_GetTileDustAmount zero-dust tile list.
    private static readonly int[] ZeroDustTiles =
    [
        125, 138, 172, 287, 300, 301, 302, 303, 304, 305, 306, 307, 308, 354, 355,
        373, 374, 375, 376, 461, 484, 499, 564, 565, 593, 594, 617, 664, 665, 699,
        709, 711, 712, 713, 714, 715, 716,
    ];

    // WorldGen.KillTile_MakeTileDust early stone-tile dust=1 list (Main.tileStone included).
    private static readonly int[] StoneDustTiles =
    [
        1, 17, 38, 39, 41, 43, 44, 481, 482, 483, 48, 63, 64, 65, 66, 67, 68, 85, 90,
        92, 96, 97, 99, 117, 130, 131, 132, 135, 142, 143, 144, 210, 207, 235, 247,
        272, 273, 283, 410, 480, 509, 566, 618, 657, 658, 677, 678, 679, 720, 721, 725, 733,
    ];

    /// <summary>Vanilla KillTile_GetTileDustAmount(fail, tile). LongMoss (184) passes its style.</summary>
    public static int GetDustCount(int tileId, bool broke, int style = -1)
    {
        switch (tileId)
        {
            case 654:
            case 630:
            case 631:
                return 0;
            case 231:
                return broke ? 6 : 3;
            case 481:
            case 482:
            case 483:
                return 3;
            case 541:
                return 1;
            case 549:
                return 2;
            case 184:
                if (style >= 5) return 5;
                return broke ? 10 : 3;
        }
        if (Array.IndexOf(ZeroDustTiles, tileId) >= 0) return 0;
        if (tileId is 534 or 536 or 539 or 625 or 627)
            return broke ? 5 : 3;
        return broke ? 10 : 3;
    }

    private static int Next(ref int? roll, int maxValue)
    {
        if (maxValue <= 1) return 0;
        if (roll.HasValue)
        {
            int v = roll.Value;
            roll = null;
            return Math.Abs(v) % maxValue;
        }
        return GD.RandRange(0, maxValue - 1);
    }

    /// <summary>
    /// Vanilla KillTile_MakeTileDust resulting dust type, or -1 when the tile emits no dust.
    /// Pass <paramref name="roll"/> to make random variants deterministic for tests.
    /// </summary>
    public static int GetDustId(int tileId, string? blockId = null, int? roll = null, int style = -1)
    {
        int num = 0;
        int? localRoll = roll;

        if (tileId == 0) num = 0;
        if (tileId == 192) num = 3;
        if (tileId is 408 or 409) num = 265;
        else if (tileId is 415 or 500) num = 6;
        else if (tileId is 416 or 501) num = 61;
        else if (tileId is 417 or 502) num = 242;
        else if (tileId is 418 or 503) num = 135;
        else if (tileId == 474) num = 18;

        if (Array.IndexOf(StoneDustTiles, tileId) >= 0) num = 1;
        if (tileId is 30 or 86 or 94 or 106 or 114 or 124 or 128 or 269) num = 7;
        if (tileId == 371) num = 243;
        if (tileId == 334) num = 7;

        switch (tileId)
        {
            case 10:
            case 11:
            case 87:
            case 89:
            case 93:
            case 139:
            case 209:
            case 319:
            case 320:
            case 386:
            case 387:
            case 390:
            case 405:
            case 406:
            case 411:
            case 412:
            case 419:
            case 420:
            case 421:
            case 422:
            case 423:
            case 424:
            case 425:
            case 428:
            case 429:
            case 441:
            case 442:
            case 445:
            case 446:
            case 447:
            case 448:
            case 449:
            case 450:
            case 451:
            case 452:
            case 453:
            case 455:
            case 456:
            case 457:
            case 462:
            case 463:
            case 464:
            case 465:
            case 466:
            case 468:
            case 476:
            case 486:
            case 487:
            case 489:
            case 490:
            case 491:
            case 493:
            case 494:
            case 497:
            case 510:
            case 511:
            case 520:
            case 521:
            case 522:
            case 523:
            case 524:
            case 525:
            case 526:
            case 527:
            case 531:
            case 545:
            case 547:
            case 548:
            case 560:
            case 564:
            case 565:
            case 567:
            case 572:
            case 579:
            case 591:
            case 592:
            case 593:
            case 594:
            case 613:
            case 614:
            case 621:
            case 622:
            case 623:
            case 624:
            case 630:
            case 631:
            case 656:
            case 700:
            case 701:
            case 726:
                num = -1;
                break;
            case 668: num = 0; break;
            case 407: num = 10; break;
            case 454: num = 139; break;
            case 41: case 481: case 677: num = 275; break;
            case 43: case 482: case 678: num = 276; break;
            case 44: case 483: case 679: num = 277; break;
            case 473: num = 82; break;
            case 472: case 546: case 557: num = 8; break;
            case 498: num = 30; break;
            case 517: case 687: num = 258; break;
            case 535: case 689: num = 299; break;
            case 537: case 690: num = 300; break;
            case 540: case 688: num = 301; break;
            case 626: case 691: num = 305; break;
            case 515: num = 96; break;
            case 516: num = 97; break;
            case 514: num = 95; break;
            case 513: num = 94; break;
            case 512: num = 93; break;
            case 541: num = 226; break;
            case 590: num = 1; break;
            case 633: num = Next(ref localRoll, 6) != 0 ? 237 : 36; break;
            case 637: case 638: num = 237; break;
            case 634: num = Next(ref localRoll, 10) != 0 ? 36 : 31; break;
            case 746: num = 148; break;
            case 747: num = 10; break;
            case 748: num = 13; break;
            case 745: num = 26; break;
            case 744: num = 78; break;
            case 743: num = 236; break;
            case 742: num = 96; break;
        }

        // Vanilla WorldGen.KillTile_MakeTileDust Main.tileMoss mapping.
        if (tileId is >= 179 and <= 183) num = 93 + (tileId - 179);
        if (tileId == 381) num = 258;
        if (tileId == 534) num = 299;
        if (tileId == 536) num = 300;
        if (tileId == 539) num = 301;
        if (tileId == 625) num = 305;
        if (tileId == 627) num = 267;

        if (tileId == 357 || tileId == 367) num = 236;
        if (tileId == 368 || tileId == 369) num = 240;
        if (tileId == 170) num = 196;
        if (tileId == 315) num = 225;
        if (tileId == 659 || tileId == 667) num = 308;
        if (tileId == 346) num = 128;
        if (tileId == 347) num = 117;
        if (tileId == 348) num = 42;
        if (tileId == 370) num = Next(ref localRoll, 2) != 0 ? 23 : 6;
        if (tileId is 326 or 327 or 345 or 458 or 459 or 328 or 329 or 507 or 508 or 748) num = 13;
        if (tileId == 336) num = 6;
        if (tileId == 340) num = 75;
        if (tileId == 341) num = 65;
        if (tileId == 342) num = 135;
        if (tileId == 343) num = 169;
        if (tileId == 344) num = 156;
        if (tileId == 722) num = 57;
        if (tileId == 734) num = 0;
        if (tileId == 735) num = 10;
        if (tileId == 736) num = 277;
        if (tileId == 737) num = 26;
        if (tileId == 738) num = 277;
        if (tileId == 739) num = 68;
        if (tileId == 740) num = 1;
        if (tileId == 741) num = 78;

        if (tileId == 19)
        {
            int row = BlockPalette.PlatformRowOf(blockId ?? string.Empty);
            num = PlatformDustForRow(row, ref localRoll);
        }

        if (tileId == 191) num = 7;
        if (tileId == 5) num = 7;
        if (tileId == 325) num = 81;
        if (tileId == 2 || tileId == 477) num = Next(ref localRoll, 2) != 0 ? 2 : 0;
        if (tileId == 198) num = 109;
        if (tileId == 6) num = 8;
        if (tileId is 7 or 47 or 284) num = 9;
        if (tileId is 8 or 45) num = 10;
        if (tileId is 9 or 42 or 46 or 126 or 136) num = 11;
        if (tileId is 166 or 175) num = 81;
        if (tileId == 167) num = 82;
        if (tileId is 168 or 176) num = 83;
        if (tileId is 169 or 177) num = 84;
        if (tileId is 199 or 662) num = 117;
        if (tileId is 204 or 478) num = Next(ref localRoll, 2) == 0 ? 117 : 1;
        if (tileId == 203) num = 117;
        if (tileId == 189) num = 16;
        if (tileId == 717) num = 326;
        if (tileId == 718) num = 327;
        if (tileId == 719) num = 328;
        if (tileId == 460) num = 108;
        if (tileId == 12) num = 12;
        if (tileId is 3 or 73) num = 3;
        if (tileId is 22 or 140) num = 14;
        if (tileId == 163) num = 118;
        if (tileId == 164) num = 119;
        if (tileId == 200) num = 120;
        if (tileId is 221 or 248) num = 144;
        if (tileId is 222 or 249) num = 145;
        if (tileId is 223 or 250) num = 146;
        if (tileId == 224) num = 149;
        if (tileId == 225) num = 147;
        if (tileId == 229) num = 153;
        if (tileId == 231) num = Next(ref localRoll, 3) == 0 ? 26 : 153;
        if (tileId == 226) num = 148;
        if (tileId == 40) num = 28;
        if (tileId is 51 or 697) num = 30;
        if (tileId is 52 or 353) num = 3;
        if (tileId is 53 or 81 or 151 or 202 or 274 or 495) num = 32;
        if (tileId is 56 or 152) num = 37;
        if (tileId is 75 or 683) num = 109;
        if (tileId is 57 or 119 or 141 or 234 or 635 or 654) num = 36;
        if (tileId is 59 or 120) num = 38;
        if (tileId is 61 or 62 or 74 or 80 or 188 or 233 or 236 or 384 or 652 or 651 or 703 or 702) num = 40;
        if (tileId is 71 or 72 or 190 or 578) num = 26;
        if (tileId == 70) num = 17;
        if (tileId == 112) num = 14;
        if (tileId == 123) num = 53;
        if (tileId is 161 or 206 or 162) num = 80;
        if (tileId is 193 or 197) num = 4;
        if (tileId == 194) num = 26;
        if (tileId == 195) num = 5;
        if (tileId is 196 or 460) num = 108;
        if (tileId == 153) num = 26;
        if (tileId == 154) num = 32;
        if (tileId == 155) num = 2;
        if (tileId == 156) num = 1;
        if (tileId is 116 or 117 or 118 or 147 or 148) num = 51;
        if (tileId is 109 or 492) num = Next(ref localRoll, 2) != 0 ? 47 : 0;
        if (tileId is 110 or 113 or 115) num = 47;
        if (tileId is 107 or 121) num = 48;
        if (tileId is 108 or 122 or 146) num = 49;
        if (tileId is 111 or 145 or 150) num = 50;
        if (tileId is 58 or 76 or 77) num = Next(ref localRoll, 2) != 0 ? 25 : 6;
        if (tileId == 37) num = Next(ref localRoll, 2) != 0 ? 23 : 6;
        if (tileId == 32) num = Next(ref localRoll, 2) != 0 ? 24 : 14;
        if (tileId is 23 or 24 or 661) num = Next(ref localRoll, 2) != 0 ? 17 : 14;
        if (tileId == 69) num = 7;
        if (tileId == 655) num = 166;
        if (tileId is 25 or 31 or 696)
            num = (tileId is 31 or 696) ? 5 : (Next(ref localRoll, 2) != 0 ? 1 : 14);
        if (tileId == 385) num = 68 + Next(ref localRoll, 3);
        if (tileId == 160 || tileId == 692) num = 66;
        if (tileId is >= 262 and <= 268)
        {
            int offset = tileId - 262;
            num = offset == 6 ? 138 : 86 + offset;
        }
        if (tileId is 426 or 427 or 727) num = 90;
        if (tileId is 430 or 435 or 728) num = 89;
        if (tileId is 431 or 436 or 729) num = 88;
        if (tileId is 432 or 437 or 730) num = 87;
        if (tileId is 433 or 438 or 731) num = 86;
        if (tileId is 434 or 439 or 732) num = 91;
        if (tileId == 314) num = 213;
        if (tileId == 186)
            num = tileId <= 360 ? 26 : 1;
        if (tileId is 185 or 440) num = 185;
        if (tileId == 184)
        {
            int mossStyle = style >= 0 ? style : 0;
            num = mossStyle switch
            {
                5 => 258,
                6 => 299,
                7 => 300,
                8 => 301,
                9 => 305,
                10 => 267,
                _ => 93 + mossStyle,
            };
        }
        if (tileId is 82 or 83 or 84)
        {
            int herbStyle = style >= 0 ? style : 0;
            num = herbStyle switch
            {
                0 or 1 => 3,
                2 => 7,
                3 => 17,
                4 => 289,
                5 => 6,
                6 => 224,
                _ => 3,
            };
        }
        if (tileId is 79 or 90 or 101 or 33 or 34 or 42 or 93 or 100) num = -1;
        if (tileId == 270) num = -1;

        return num;
    }

    private static int PlatformDustForRow(int row, ref int? roll)
    {
        return row switch
        {
            0 => 7,
            1 => 77,
            2 => 78,
            3 => 79,
            4 => 26,
            5 => 126,
            6 => 275,
            7 => 277,
            8 => 276,
            9 => 1,
            10 or 11 or 12 => 214,
            13 => 109,
            14 => 13,
            15 => 189,
            16 => 191,
            17 => 215,
            18 => 26,
            19 => 214,
            20 => 4,
            21 => 10,
            22 => 32,
            23 => 78,
            24 => 147,
            25 => 40,
            26 => 226,
            27 => 23,
            28 => 240,
            29 => 236,
            30 => 68 + Next(ref roll, 3),
            31 => 10,
            32 => 78,
            33 => 148,
            34 => 5,
            35 => 80,
            37 => 18,
            38 => 6,
            39 => 61,
            40 => 242,
            41 => 135,
            42 => 287,
            44 => 273,
            45 or 46 => 243,
            47 => 36,
            48 => 226,
            49 => 16,
            50 => 309,
            _ => 1,
        };
    }

    /// <summary>Vanilla tile hit dust burst: 3 puffs fail, 10 puffs on break.</summary>
    public static VanillaDustBurst? Spawn(Node parent, Vector3 blockCenterWorld, int tileId, bool broke, string? blockId = null, int style = -1)
    {
        int count = GetDustCount(tileId, broke, style);
        if (count <= 0) return null;
        int dustId = GetDustId(tileId, blockId, style: style);
        if (dustId < 0) return null;
        return VanillaDustBurst.Spawn(parent, blockCenterWorld, dustId, count,
            speed: 1.35f, spread: Constants.BlockSize * 0.5f, duration: 0.55f,
            scale: 1.0f, group: GroupName, noGravity: false);
    }

    // ── Wall hammer dust (WorldGen.KillWall_MakeWallDust) ─────────────

    private static int NextWallRoll(ref int? roll, int maxValue)
    {
        if (maxValue <= 1) return 0;
        if (roll.HasValue)
        {
            int v = roll.Value;
            roll = null;
            return Math.Abs(v) % maxValue;
        }
        return GD.RandRange(0, maxValue - 1);
    }

    /// <summary>
    /// Vanilla WorldGen.KillWall_MakeWallDust DustID for a WallID, or -1 when the wall
    /// emits no dust (walls 116..135 and explicit -1 walls). <paramref name="roll"/> makes
    /// the genRand.Next branches deterministic for tests.
    /// </summary>
    public static int GetWallDustId(int wallType, int? roll = null)
    {
        int? localRoll = roll;
        int Rand(int max) => NextWallRoll(ref localRoll, max);
        int num;
        switch (wallType)
        {
            case 366: num = 1; break;
            case 365: num = 13; break;
            case 364: num = 10; break;
            case 363: num = 148; break;
            case 362: num = 26; break;
            case 361: num = 78; break;
            case 360: num = 236; break;
            case 359: num = 96; break;
            case 358: num = 78; break;
            case 353: num = 196; break;
            case 357: num = 68; break;
            case 352: num = 10; break;
            case 354: num = 277; break;
            case 355: num = 26; break;
            case 356: num = 277; break;
            case 351: num = 0; break;
            case 348: num = 57; break;
            case 316: case 317: num = 36; break;
            case 7: case 17: case 94: case 95: case 100: case 101: case 331: num = 275; break;
            case 8: case 18: case 98: case 99: case 104: case 105: case 332: num = 276; break;
            case 9: case 19: case 96: case 97: case 102: case 103: case 333: num = 277; break;
            case 232: num = 82; break;
            case 231: num = 8; break;
            case 233: num = 18; break;
            case 237: num = 6; break;
            case 238: num = 61; break;
            case 239: num = 242; break;
            case 240: num = 135; break;
            case 3: case 246: num = Rand(2) != 0 ? 1 : 14; break;
            case 15: case 247: num = 38; break;
            case 22: case 28: case 40: case 248: case 249: num = 51; break;
            case 48:
            case 49:
            case 50:
            case 51:
            case 52:
            case 53:
            case 54:
            case 55:
            case 56:
            case 57:
            case 58:
            case 185:
            case 250:
            case 251:
            case 252:
            case 253:
            case 254:
            case 255:
            case 256:
            case 257:
            case 258:
            case 259:
            case 260:
            case 274:
            case 314:
                num = 1; break;
            case 59: case 61: case 62: case 261: case 262: case 263: num = 0; break;
            case 69: case 264: num = Rand(2) != 0 ? 17 : 14; break;
            case 70: case 265: num = 47; break;
            case 71: case 266: num = 80; break;
            case 79: case 267: num = 37; break;
            case 81: case 268: num = 123; break;
            case 83: case 234: case 269: num = Rand(2) == 0 ? 1 : 117; break;
            case 170:
            case 171:
            case 187:
            case 270:
            case 271:
            case 275:
            case 196:
            case 197:
            case 198:
            case 199:
            case 284:
            case 285:
            case 286:
            case 287:
            case 204:
            case 205:
            case 207:
            case 292:
            case 293:
            case 295:
            case 216:
            case 304:
            case 223:
            case 311:
                num = 0; break;
            case 188:
            case 189:
            case 190:
            case 191:
            case 276:
            case 277:
            case 278:
            case 279:
            case 217:
            case 305:
            case 220:
            case 308:
            case 222:
            case 310:
                num = 37; break;
            case 192:
            case 193:
            case 194:
            case 195:
            case 280:
            case 281:
            case 282:
            case 283:
                num = 117; break;
            case 200: case 202: case 288: case 290: num = Rand(2) != 0 ? 70 : 69; break;
            case 201: case 289: num = 17; break;
            case 203: case 291: num = Rand(2) != 0 ? 68 : 69; break;
            case 206: case 294: num = 1; break;
            case 208:
            case 209:
            case 210:
            case 211:
            case 296:
            case 297:
            case 298:
            case 299:
                num = Rand(2) != 0 ? 125 : 155; break;
            case 212:
            case 213:
            case 214:
            case 215:
            case 300:
            case 301:
            case 302:
            case 303: num = 1; break;
            case 218: case 306: num = 155; break;
            case 219: case 307: num = 17; break;
            case 221: case 309: num = 155; break;
            case 312: case 313: case 315: num = -1; break;
            default: num = 0; break;
        }

        if (wallType == 148) num = -1;
        if (wallType is 1 or 5 or 6 or 107 or 349) num = 1;
        if (wallType == 35) num = 37;
        if (wallType is 4 or 106) num = 7;
        if (wallType is 12 or 336) num = 9;
        if (wallType is 10 or 334) num = 10;
        if (wallType is 11 or 335) num = 11;
        if (wallType == 21) num = 13;
        if (wallType == 34) num = 32;
        if (wallType == 225) num = 1;
        if (wallType == 145) num = 8;
        if (wallType == 23) num = 38;
        if (wallType == 24) num = 36;
        if (wallType is 25 or 339) num = 48;
        if (wallType is 179 or 178 or 183) num = 236;
        if (wallType is 181 or 180 or 184) num = 240;
        if (wallType == 113) num = 189;
        if (wallType == 114) num = 190;
        if (wallType == 115) num = 191;
        if (wallType is 177 or 13 or 338) num = 25;
        if (wallType == 186) num = 68 + Rand(3);
        if (wallType == 319) num = 171;
        if (wallType is 321 or 322) num = 308;
        if (wallType == 318) num = 226;
        if (wallType is 142 or 143) num = 210;
        if (wallType == 224) num = 265;
        if (wallType is >= 323 and <= 330) num = 291 + (wallType - 323); // 314..321
        if (wallType == 320) num = 0;
        if (wallType == 341) num = 258;
        if (wallType == 342) num = 301;
        if (wallType == 343) num = 299;
        if (wallType == 344) num = 300;
        if (wallType == 345) num = 305;
        if (wallType == 173) num = 128;
        if (wallType == 174) num = 117;
        if (wallType == 175) num = 42;
        if (wallType == 176) num = 226;
        if (wallType == 182) num = Rand(2) != 0 ? 23 : 6;
        if (wallType is >= 153 and <= 166)
        {
            num = wallType switch
            {
                154 or 158 => 86,
                163 or 166 => 87,
                162 or 165 => 88,
                156 or 160 => 89,
                161 or 164 => 90,
                155 or 159 => 91,
                153 or 157 => 138,
                _ => num,
            };
        }
        if (wallType is 26 or 30 or 340) num = 49;
        if (wallType is 29 or 32) num = 50;
        if (wallType == 31) num = 51;
        if (wallType is 14 or 20 or 337) num = 109;
        if (wallType == 241) num = 286;
        if (wallType is >= 88 and <= 93)
        {
            num = 86 + wallType - 88;
            if (wallType == 93) num = 88 + Rand(6);
        }
        if (wallType == 33) num = 14;
        if (wallType == 41) num = 77;
        if (wallType is 42 or 43) num = 78;
        if (wallType == 36) num = 26;
        if (wallType == 37) num = 32;
        if (wallType == 38) num = 2;
        if (wallType == 39) num = 1;
        if (wallType == 45) num = 81;
        if (wallType == 46) num = 83;
        if (wallType == 47) num = 84;
        if (wallType == 85) num = 126;
        if (wallType is 63 or 65 or 66 or 68 or 60) num = 3;
        if (wallType is 64 or 67) num = 40;
        if (wallType == 84) num = 80;
        if (wallType == 167) num = 81;
        if (wallType == 147) num = 51;
        if (wallType == 146) num = 9;
        if (wallType == 109) num = 144;
        if (wallType == 110) num = 145;
        if (wallType == 111) num = 146;
        if (wallType is 86 or 108) num = 147;
        if (wallType == 87) num = 148;
        if (wallType is 136 or 137 or 168 or 169 or 172 or 226 or 227 or 347 or 242 or 243) num = 13;
        if (wallType == 72) num = 40;
        if (wallType == 73) num = 16;
        if (wallType is 74 or 80) num = 26;
        if (wallType == 144) num = Rand(2) != 0 ? 118 : 10;
        if (wallType == 75) num = 26;
        if (wallType == 76) num = 4;
        if (wallType is 77 or 81) num = 5;
        if (wallType is 78 or 244) num = 7;
        if (wallType == 82) num = 36;
        if (wallType == 27) num = Rand(2) != 0 ? 1 : 7;
        if (wallType == 138) num = 77;
        if (wallType == 139) num = 78;
        if (wallType == 140) num = 79;
        if (wallType == 141) num = 126;
        if (wallType is 149 or 150) num = 214;
        if (wallType is 151 or 152) num = 215;
        if (wallType == 245) num = 195;

        // Vanilla custom-color branches (44/346 rainbow, 76 blue tint) still emit the same
        // DustID; the shared burst helper keeps vanilla frames without the color tint.
        if (wallType is 44 or 346) return 66;
        // Walls 116..135 are explicitly skipped by KillWall_MakeWallDust.
        if (wallType is >= 116 and <= 135) return -1;
        return num < 0 ? -1 : num;
    }

    /// <summary>Vanilla KillWall dust amount: 3 puffs on a failed/cracking hit, 10 on break.</summary>
    public static int GetWallDustCount(bool broke) => broke ? 10 : 3;

    public static VanillaDustBurst? SpawnWall(Node parent, Vector3 wallFaceCenterWorld, int wallType, bool broke, int? roll = null)
    {
        int dustId = GetWallDustId(wallType, roll);
        if (dustId < 0) return null;
        return VanillaDustBurst.Spawn(parent, wallFaceCenterWorld, dustId, GetWallDustCount(broke),
            speed: 1.25f, spread: Constants.BlockSize * 0.42f, duration: 0.55f,
            scale: 1.0f, group: GroupName, noGravity: false);
    }
}
