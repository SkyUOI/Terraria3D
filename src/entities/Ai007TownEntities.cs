using System;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_007_TownEntities core (NPC.cs 44773-45960 and helpers
/// 44623-44772 / 47091-47190). Pure 60 Hz state uses screen pixels
/// (X right, Y down); the Npc runtime maps X to world X and screen Y to
/// -world Y while the 3D capsule supplies collision/floor contact.
///
/// Implemented: home/resting flags, teleport-home gate, sitting/idle/walk
/// timers, all ground speed/acceleration type modifiers (turtle, sea turtle,
/// mouse, town slime, frog, friendly low-life/drowning boost), walk prediction
/// fall/drown checks, home leash ±25/±50 + 1/80 random turn, 1/2/3-tile jump
/// probes, door open/turn, stuck 30-tick recovery, gravity 0.3 max 10
/// (wet 0.2 max 7), states 0/1/2/11/3/4/5/8/9/13/16/17/20-23/6/7/18/19/25 and
/// town pet idle animations, shimmer send/charge and Nurse heal trigger.
/// Not implemented here (documented deviations): combat attack states
/// 10/12/14/15, combat danger scan flag16, town social random emotes,
/// sitting furniture scan and town critter air state.
/// </summary>
public static class Ai007Town
{
    public const float Pixel = 1f / 32f;
    public const float Gravity = 0.3f;
    public const float WetGravity = 0.2f;
    public const float MaxFall = 10f;
    public const float WetMaxFall = 7f;
    public const float DefaultMaxSpeed = 1f;
    public const float DefaultAccel = 0.07f;
    public const float IdleDamp = 0.1f;
    public const float StationaryDamp = 0.8f;
    public const float OverspeedDamp = 0.8f;
    public const float JumpSixVelocity = 6f;
    public const float JumpFiveVelocity = 5f;
    public const float JumpLowVelocity = 4.4f;
    public const float TownSlimeHopVelocity = 5f;
    public const float AirWetLift = 1.2f;
    public const int HomeLeashInnerTiles = 25;
    public const int HomeLeashOuterTiles = 50;
    public const int HomeWalkLeashTiles = 35;
    public const int HomeLeashTimerTicks = 200;
    public const int RandomTurnOneIn = 80;
    public const int SittingTimerMin = 900;
    public const int SittingTimerSpan = 10800;
    public const int StuckThreshold = 30;
    public const int PetNearHomeTimerMin = 100;
    public const int PetNearHomeTimerMax = 150;
    public const float PlayerTalkRangePx = 200f;

    public struct Profile
    {
        public int NpcId;
        public bool Valid;
        public bool IsTownNpc;
        public bool IsTownPet;
        public bool IsTownSlime;
        public bool IsOldMan;
        public bool IsTravellingMerchant;
        public bool IsAngler;
        public bool ShortNpc; // height/16 < 3 (18x40 town NPCs)
        public bool IsMouseFlag7; // 300/447/610
        public bool Rodent15; // 299/539/538/639..645
        public bool IsTurtleFlag8; // 616/617
        public bool IsSeaTurtle; // 625
        public bool IsFrogFlag9; // 361/445/687
        public bool CanBreathUnderWater; // flag11 = turtle || frog || town slime
        public bool IsCritter614; // ExplosiveBunny
        public bool CanTurnOnPlayer; // CritterThatCanTurnOnPlayers squirrels
        public bool IsTownCritter;
        public float WidthPx;
        public float HeightPx;
    }

    public struct State
    {
        public float PositionXPx;
        public float PositionYPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi1;
        public float LocalAi2;
        public float LocalAi3;
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public bool OnFloor;
        public bool CollideX;
        public bool CollideY;
        public bool Wet;
        public bool NoGravity;
        public float ShimmerTransparency;
        public bool TeleportHomeRequested;
        public bool DoorOpenRequested;
        public bool SittingForced;
        public bool SittingTriggered;
        public bool HealProjectileRequested;
        public bool Jumped;
        public bool SocialPartnerSignalRequested;
        public int SocialPartnerSlot;
        public int SocialPartnerSignalAi0;
        public float SocialPartnerTimer;
        public int SocialPartnerDirection;
        public float SocialPartnerLocalAi2;
        public float SocialPartnerLocalAi3;
    }

    public struct Context
    {
        public bool Flag; // raining/night/eclipse/slime rain/storm at surface
        public bool IsNight;
        public bool Homeless;
        public bool HasHome;
        public bool IsDungeonTile;
        public bool AtGoodRestingSpot;
        public bool AtMyHomeFloor;
        public bool CanTeleportHome;
        public bool CanHomeLeash;
        public bool HasSitFurnitureAtHome;
        public int SitDirection;
        public int MyTileX;
        public int MyTileY;
        public int HomeFloorX;
        public int HomeFloorY;
        public bool Talking;
        public int TalkingDirection;
        public bool Stinky;
        public bool ThreatNearby;
        public bool AvoidFallingAhead;
        public bool KeepWalkingAhead;
        public bool DrowningCurrently;
        public bool WillDrownAtFeet;
        public int LiquidAboveFeetTiles;
        public int FloorSupportCount; // solid tiles across x-1..x+1 below feet
        public bool AheadHeadSolid;
        public bool AheadMidSolid;
        public bool AheadFeetSolid;
        public bool AheadFeetTopSlope;
        public bool AheadHeadIsDoor;
        public bool DoorOpenedAhead;
        public bool JumpSixClear;
        public bool JumpFiveClear;
        public bool JumpLowClear;
        public bool BottomAboveTileTopOver20;
        public bool TalkTargetValid;
        public int TalkTargetDirection;
        public bool StuckCondition;
        public bool CritterCanHitPlayer;
        public bool CritterBadLuckSuccess;
        public float LifeFraction;
        public bool TownSlimeInAirNoSupport;
        public bool SocialEnabled;
        public bool CanTalk;
        public bool NearbyTownPartnerAvailable;
        public bool NearbyTownPartnerIsPet;
        public int NearbyTownPartnerSlot;
        public int NearbyTownPartnerDirection;
        public bool PartyActive;
        public bool PartyRoleAllowed;
        public bool PartyPlayerAvailable;
        public int PartyPlayerSlot;
        public int PartyPlayerDirection;
        public bool TavernPlayerAvailable;
        public int TavernPlayerSlot;
        public int TavernPlayerDirection;
        public bool FacePlayerAvailable;
        public int FacePlayerSlot;
        public int FacePlayerDirection;
        public bool SittingSpotAtFeet;
        public int SittingDirection;
        public bool NurseBreathPositive;
        public bool NurseHealTargetAvailable;
        public int NurseHealTargetSlot;
        public int NurseHealTargetDirection;
    }

    public struct ShimmerContext
    {
        public bool WetCollision;
        public bool LandingFound;
        public float LandingDistancePx;
    }

    /// <summary>
    /// Vanilla AI_007_TownEntities ai[0]==25 shimmer transform (NPC.cs
    /// 44976-45052). The runtime performs the landing scan when ai1==0 and
    /// ai2&lt;1 and reports LandingFound/LandingDistancePx; this pure step
    /// handles ai2 countdown, transparency drain, ascend velocity, completion
    /// reset and gravity. Completion resets ai[0..3], sets screen-up velocity
    /// -4 (plus gravity below) and reports true so the runtime toggles the
    /// shimmer variation and teleport visuals.
    /// </summary>
    public static bool StepShimmerState(ref State state,
        in ShimmerContext ctx, out bool teleportLanded,
        out bool completed)
    {
        teleportLanded = false;
        completed = false;
        if (state.Ai0 != 25f) return false;
        if (state.Ai1 == 0f)
            state.VelocityXPx = 0f;
        state.Wet = false;
        if (state.Ai1 == 0f && state.Ai2 < 1f && ctx.LandingFound)
        {
            teleportLanded = true;
            if (ctx.LandingDistancePx >= 560f)
                state.Ai2 = 30f;
        }
        if (state.Ai2 > 0f)
        {
            state.Ai2 -= 1f;
            if (state.Ai2 <= 0f)
                state.Ai1 = 1f;
        }
        else
        {
            state.Ai1 += 1f;
            if (state.Ai1 >= 30f)
            {
                if (!ctx.WetCollision)
                    state.ShimmerTransparency = Math.Clamp(
                        state.ShimmerTransparency - 1f / 60f, 0f, 1f);
                else
                    state.Ai1 = 30f;
                state.VelocityXPx = 0f;
                state.VelocityYPx = -4f * state.ShimmerTransparency;
            }
            if (state.Ai1 >= 75f && state.ShimmerTransparency <= 0f)
            {
                state.Ai0 = 0f;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
                state.VelocityXPx = 0f;
                state.VelocityYPx = -4f;
                state.LocalAi1 = 0f;
                state.LocalAi2 = 0f;
                state.LocalAi3 = 0f;
                completed = true;
            }
        }
        if (!state.NoGravity)
        {
            float gravity = Gravity;
            float maxFall = MaxFall;
            state.VelocityYPx += gravity;
            if (state.VelocityYPx > maxFall)
                state.VelocityYPx = maxFall;
        }
        if (MathF.Abs(state.VelocityXPx) < 0.005f)
            state.VelocityXPx = 0f;
        return true;
    }

    public static Profile ResolveProfile(string? typeId)
    {
        var profile = new Profile
        {
            Valid = true,
            IsTownNpc = true,
            ShortNpc = true,
            WidthPx = 18f,
            HeightPx = 40f,
        };
        switch (typeId)
        {
            case "Merchant": profile.NpcId = 17; break;
            case "Nurse": profile.NpcId = 18; break;
            case "ArmsDealer": profile.NpcId = 19; break;
            case "Dryad": profile.NpcId = 20; break;
            case "Guide": profile.NpcId = 22; break;
            case "OldMan": profile.NpcId = 37; profile.IsOldMan = true; break;
            case "Demolitionist": profile.NpcId = 38; break;
            case "Clothier": profile.NpcId = 54; break;
            case "GoblinTinkerer": profile.NpcId = 107; break;
            case "Wizard": profile.NpcId = 108; break;
            case "Mechanic": profile.NpcId = 124; break;
            case "SantaClaus": profile.NpcId = 142; break;
            case "Truffle": profile.NpcId = 160; break;
            case "Steampunker": profile.NpcId = 178; break;
            case "DyeTrader": profile.NpcId = 207; break;
            case "PartyGirl": profile.NpcId = 208; break;
            case "Cyborg": profile.NpcId = 209; break;
            case "Painter": profile.NpcId = 227; break;
            case "WitchDoctor": profile.NpcId = 228; break;
            case "Pirate": profile.NpcId = 229; break;
            case "Stylist": profile.NpcId = 353; break;
            case "TravellingMerchant": profile.NpcId = 368; profile.IsTravellingMerchant = true; break;
            case "Angler": profile.NpcId = 369; profile.IsAngler = true; break;
            case "TaxCollector": profile.NpcId = 441; break;
            case "SkeletonMerchant": profile.NpcId = 453; break;
            case "Tavernkeep":
            case "DD2Bartender":
                profile.NpcId = 550;
                break;
            case "Golfer": profile.NpcId = 588; break;
            case "BestiaryGirl": profile.NpcId = 633; break;
            case "Princess": profile.NpcId = 663; break;
            case "TownCat":
                profile = TownPetProfile(637, 28f, 36f);
                break;
            case "TownDog":
                profile = TownPetProfile(638, 44f, 34f);
                break;
            case "TownBunny":
                profile = TownPetProfile(656, 18f, 20f);
                break;
            case "TownSlimeBlue":
                profile = TownSlimeProfile(670);
                break;
            case "TownSlimeGreen":
                profile = TownSlimeProfile(678);
                break;
            case "TownSlimeOld":
                profile = TownSlimeProfile(679);
                break;
            case "TownSlimePurple":
                profile = TownSlimeProfile(680);
                break;
            case "TownSlimeRainbow":
                profile = TownSlimeProfile(681);
                break;
            case "TownSlimeRed":
                profile = TownSlimeProfile(682);
                break;
            case "TownSlimeYellow":
                profile = TownSlimeProfile(683);
                break;
            case "TownSlimeCopper":
                profile = TownSlimeProfile(684);
                break;
            default:
                profile.Valid = false;
                break;
        }
        if (profile.NpcId == 0) profile.Valid = false;
        return profile;
    }

    private static Profile TownPetProfile(int npcId, float widthPx, float heightPx) => new()
    {
        NpcId = npcId,
        Valid = true,
        IsTownNpc = true,
        IsTownPet = true,
        WidthPx = widthPx,
        HeightPx = heightPx,
    };

    private static Profile TownSlimeProfile(int npcId) => new()
    {
        NpcId = npcId,
        Valid = true,
        IsTownNpc = true,
        IsTownPet = true,
        IsTownSlime = true,
        CanBreathUnderWater = true,
        WidthPx = 28f,
        HeightPx = 28f,
    };

    /// <summary>Wild ground critter profile used by AI_007's shared town-critter paths.</summary>
    public static Profile ResolveCritterProfile(string? typeId)
    {
        Profile p = typeId switch
        {
            "Bunny" => Critter(46, 18f, 20f),
            "BunnySlimed" => Critter(303, 18f, 20f),
            "BunnyXmas" => Critter(337, 18f, 20f),
            "GoldBunny" => Critter(443, 18f, 20f),
            "PartyBunny" => Critter(540, 18f, 20f),
            "Squirrel" => Critter(299, 18f, 20f),
            "SquirrelRed" => Critter(538, 18f, 20f),
            "SquirrelGold" => Critter(539, 18f, 20f),
            "GemSquirrelAmethyst" => Critter(639, 18f, 20f),
            "GemSquirrelTopaz" => Critter(640, 18f, 20f),
            "GemSquirrelSapphire" => Critter(641, 18f, 20f),
            "GemSquirrelEmerald" => Critter(642, 18f, 20f),
            "GemSquirrelRuby" => Critter(643, 18f, 20f),
            "GemSquirrelDiamond" => Critter(644, 18f, 20f),
            "GemSquirrelAmber" => Critter(645, 18f, 20f),
            "GemBunnyAmethyst" => Critter(646, 18f, 20f),
            "GemBunnyTopaz" => Critter(647, 18f, 20f),
            "GemBunnySapphire" => Critter(648, 18f, 20f),
            "GemBunnyEmerald" => Critter(649, 18f, 20f),
            "GemBunnyRuby" => Critter(650, 18f, 20f),
            "GemBunnyDiamond" => Critter(651, 18f, 20f),
            "GemBunnyAmber" => Critter(652, 18f, 20f),
            "Mouse" => Critter(300, 14f, 12f),
            "GoldMouse" => Critter(447, 14f, 12f),
            "Rat" => Critter(610, 14f, 12f),
            "Penguin" => Critter(148, 16f, 34f),
            "PenguinBlack" => Critter(149, 16f, 34f),
            "Frog" => Critter(361, 12f, 10f),
            "GoldFrog" => Critter(445, 12f, 10f),
            "Scorpion" => Critter(366, 26f, 18f),
            "ScorpionBlack" => Critter(367, 26f, 18f),
            "Duck" => Critter(362, 22f, 26f),
            "DuckWhite" => Critter(364, 22f, 26f),
            "Grebe" => Critter(608, 22f, 26f),
            "Seagull" => Critter(602, 22f, 26f),
            "Turtle" => Critter(616, 22f, 20f),
            "TurtleJungle" => Critter(617, 22f, 20f),
            "SeaTurtle" => Critter(625, 22f, 20f),
            "BoundTownSlimeYellow" => Critter(687, 18f, 20f),
            "GoldfishWalker" => Critter(230, 18f, 20f),
            "GoldGoldfishWalker" => Critter(593, 18f, 20f),
            _ => default,
        };
        if (!p.Valid) return default;
        p.IsTownNpc = false;
        p.IsTownCritter = true;
        p.IsTownPet = false;
        if (typeId is "Frog" or "GoldFrog" or "BoundTownSlimeYellow")
        {
            p.IsFrogFlag9 = true;
            p.CanBreathUnderWater = true;
        }
        if (typeId is "Turtle" or "TurtleJungle")
        {
            p.IsTurtleFlag8 = true;
            p.CanBreathUnderWater = true;
        }
        if (typeId == "SeaTurtle")
        {
            p.IsSeaTurtle = true;
            p.CanBreathUnderWater = true;
        }
        if (typeId is "Mouse" or "GoldMouse" or "Rat")
            p.IsMouseFlag7 = true;
        if (typeId is "Squirrel" or "SquirrelRed" or "SquirrelGold" ||
            typeId is "GemSquirrelAmethyst" or "GemSquirrelTopaz" or
            "GemSquirrelSapphire" or "GemSquirrelEmerald" or "GemSquirrelRuby" or
            "GemSquirrelDiamond" or "GemSquirrelAmber")
        {
            p.Rodent15 = true;
            p.CanTurnOnPlayer = true;
        }
        p.ShortNpc = p.HeightPx / 16f < 3f;
        return p;
    }

    private static Profile Critter(int npcId, float widthPx, float heightPx) => new()
    {
        NpcId = npcId,
        Valid = true,
        WidthPx = widthPx,
        HeightPx = heightPx,
        ShortNpc = heightPx / 16f < 3f,
    };

    public static State InitialState(int direction = 1, float centerXPx = 0f,
        float centerYPx = 0f) => new()
        {
            PositionXPx = centerXPx,
            PositionYPx = centerYPx,
            Direction = direction == 0 ? 1 : direction,
            SpriteDirection = direction == 0 ? 1 : direction,
        };

    /// <summary>
    /// Vanilla AI_007_TownEntities_IsInAGoodRestingSpot: at night sitting allows
    /// ±7 tiles, otherwise the current floor tile must equal the ideal home tile.
    /// </summary>
    public static bool IsInAGoodRestingSpot(bool dayTime, float npcAi0,
        int tileX, int tileY, int idealRestX, int idealRestY)
    {
        if (!dayTime && npcAi0 == 5f)
        {
            if (Math.Abs(tileX - idealRestX) <= 7)
                return Math.Abs(tileY - idealRestY) <= 7;
            return false;
        }
        if (tileX == idealRestX)
            return tileY == idealRestY;
        return false;
    }

    /// <summary>
    /// Vanilla AI_007_TownEntities_GetWalkPrediction fall gate: town critters and
    /// town NPCs walking back from beyond 35 home tiles skip fall avoidance;
    /// drowning always keeps walking. The caller supplies the six tile scan values.
    /// </summary>
    public static bool ShouldAvoidFalling(bool isTownCritter,
        bool withinHome35Tiles, int direction, int tileX, int homeFloorX,
        bool scanFoundSolid, bool scanFoundLava,
        int liquidTiles, int npcHeightPx)
    {
        bool avoidFalling = true;
        if (avoidFalling && (isTownCritter ||
            (!withinHome35Tiles && direction == Math.Sign(homeFloorX - tileX))))
            avoidFalling = false;
        if (!avoidFalling) return false;
        if (scanFoundSolid) avoidFalling = false;
        if (scanFoundLava) avoidFalling = true;
        if (liquidTiles * 16 >= npcHeightPx) avoidFalling = true;
        return avoidFalling;
    }

    private static float DrownJumpVelocity(int liquidAboveFeetTiles)
    {
        float depth = liquidAboveFeetTiles * 16f + 16f;
        float v = MathF.Sqrt(depth * 2f * Gravity);
        return v > 26f ? 26f : v;
    }

    private static float HomeTileWorldXPx(int tileX) => tileX * 16f;

    private static void ApplyIdlePetAnimation(ref State state, in Profile profile,
        Func<int, int, int> nextInt, int maxChance)
    {
        if (nextInt(0, maxChance) != 0) return;
        int num = 3;
        if (profile.NpcId == 638) num = 2;
        if (profile.IsTownSlime) num = 0;
        state.Ai0 = num == 0 ? 20 : nextInt(20, 20 + num);
        state.Ai1 = 200 + nextInt(0, 300);
        if (state.Ai0 == 20 && profile.NpcId == 637)
            state.Ai1 = 500 + nextInt(0, 200);
        if (state.Ai0 == 21 && profile.NpcId == 638)
            state.Ai1 = 100 + nextInt(0, 100);
        if (state.Ai0 == 22 && profile.NpcId == 656)
            state.Ai1 = 200 + nextInt(0, 200);
        if (state.Ai0 == 20 && profile.IsTownSlime)
            state.Ai1 = 180 + nextInt(0, 240);
        state.Ai2 = 0f;
        state.LocalAi3 = 0f;
    }

    private static bool SittingNumberPositive(in Profile profile) =>
        profile.NpcId != 638 && profile.NpcId != 656 &&
        !profile.IsTownSlime;

    public static State Step(State state, in Profile profile, in Context ctx,
        Func<int, int, int> nextInt)
    {
        state.TeleportHomeRequested = false;
        state.DoorOpenRequested = false;
        state.SittingForced = false;
        state.SittingTriggered = false;
        state.HealProjectileRequested = false;
        state.Jumped = false;
        state.SocialPartnerSignalRequested = false;
        state.SocialPartnerSlot = 0;
        state.SocialPartnerSignalAi0 = 0;
        state.SocialPartnerTimer = 0f;
        state.SocialPartnerDirection = 0;
        state.SocialPartnerLocalAi2 = 0f;
        state.SocialPartnerLocalAi3 = 0f;

        // ---- Setup: talk override (NPC.cs 45083-45100) ----
        if (ctx.Talking &&
            state.Ai0 != 10f && state.Ai0 != 12f && state.Ai0 != 14f &&
            state.Ai0 != 15f)
        {
            state.Ai0 = 0f;
            state.Ai1 = 300f;
            state.LocalAi3 = 100f;
            if (!ctx.ThreatNearby && ctx.TalkingDirection != 0)
                state.Direction = ctx.TalkingDirection;
        }

        // ---- Teleport home while resting outside a good resting spot ----
        if (!ctx.Homeless && ctx.HasHome && profile.IsTownNpc &&
            (ctx.Flag || (profile.IsOldMan && ctx.IsDungeonTile)) &&
            !ctx.AtGoodRestingSpot && ctx.CanTeleportHome)
        {
            state.TeleportHomeRequested = true;
        }

        // ---- CritterThatCanTurnOnPlayers (NPC.cs 45147-45170) ----
        if (profile.CanTurnOnPlayer && ctx.CritterCanHitPlayer &&
            ctx.CritterBadLuckSuccess)
            state.Ai3 = 2f;

        bool flag5 = ctx.Talking;
        bool flag7 = profile.IsMouseFlag7;
        bool flag8 = profile.IsTurtleFlag8;
        bool flag9 = profile.IsFrogFlag9;
        bool flag10 = profile.IsTownSlime;
        bool flag11 = flag8 || flag9;
        bool flag13 = flag10;
        bool flag14 = flag10;

        if (state.Ai0 == 0f)
        {
            if (flag5 && ctx.TalkingDirection != 0 &&
                !ctx.ThreatNearby)
                state.Direction = ctx.TalkingDirection;
            if (ctx.Stinky)
                state.Ai0 = 1f;
            if (state.LocalAi3 > 0f)
                state.LocalAi3 -= 1f;
            int num21 = profile.NpcId == 638 ? 60 : 120;

            if ((flag9 || flag10) && state.Wet)
            {
                state.Ai0 = 1f;
                state.Ai1 = 200f + nextInt(500, 700);
                state.Ai2 = 0f;
                state.LocalAi3 = 0f;
            }
            else if (ctx.Flag && !flag5 && !profile.IsTownCritter)
            {
                if (ctx.AtMyHomeFloor)
                {
                    if (state.VelocityXPx > 0.1f)
                        state.VelocityXPx -= 0.1f;
                    else if (state.VelocityXPx < -0.1f)
                        state.VelocityXPx += 0.1f;
                    else
                        state.VelocityXPx = 0f;

                    if (ctx.HasSitFurnitureAtHome &&
                        !profile.IsTownPet && !profile.IsTownSlime &&
                        state.Ai0 != 5f)
                    {
                        state.Ai0 = 5f;
                        state.Ai1 = SittingTimerMin +
                            nextInt(0, SittingTimerSpan);
                        state.Direction = ctx.SitDirection == 0
                            ? state.Direction : ctx.SitDirection;
                        state.VelocityXPx = 0f;
                        state.VelocityYPx = 0f;
                        state.LocalAi3 = 0f;
                        state.SittingForced = true;
                    }
                    if (profile.IsTownPet)
                        ApplyIdlePetAnimation(ref state, profile, nextInt,
                            num21 * 4);
                }
                else
                {
                    state.Direction = ctx.MyTileX > ctx.HomeFloorX ? -1 : 1;
                    state.Ai0 = 1f;
                    state.Ai1 = 200f + nextInt(0, 200);
                    state.Ai2 = 0f;
                    state.LocalAi3 = 0f;
                }
            }
            else
            {
                if (flag7)
                    state.VelocityXPx *= 0.5f;
                if (state.VelocityXPx > 0.1f)
                    state.VelocityXPx -= 0.1f;
                else if (state.VelocityXPx < -0.1f)
                    state.VelocityXPx += 0.1f;
                else
                    state.VelocityXPx = 0f;

                if (!flag5 && profile.IsTownPet &&
                    state.Ai1 >= PetNearHomeTimerMin &&
                    state.Ai1 <= PetNearHomeTimerMax)
                    ApplyIdlePetAnimation(ref state, profile, nextInt, num21);

                if (state.Ai1 > 0f)
                    state.Ai1 -= 1f;

                if (state.Wet && !flag11 &&
                    ctx.WillDrownAtFeet)
                {
                    state.Ai0 = 1f;
                    state.Ai1 = 200f + nextInt(0, 300);
                    state.Ai2 = 0f;
                    if (profile.IsTownCritter)
                        state.Ai1 += nextInt(200, 400);
                    state.LocalAi3 = 0f;
                }

                if (state.Ai1 <= 0f)
                {
                    if (!ctx.AvoidFallingAhead)
                    {
                        state.Ai0 = 1f;
                        state.Ai1 = 200f + nextInt(0, 300);
                        state.Ai2 = 0f;
                        if (profile.IsTownCritter)
                            state.Ai1 += nextInt(200, 400);
                        state.LocalAi3 = 0f;
                    }
                    else
                    {
                        state.Direction *= -1;
                        state.Ai1 = 60f + nextInt(0, 120);
                    }
                }
            }

            if (ctx.CanHomeLeash)
            {
                if (ctx.MyTileX < ctx.HomeFloorX - HomeLeashInnerTiles ||
                    ctx.MyTileX > ctx.HomeFloorX + HomeLeashInnerTiles)
                {
                    if (state.LocalAi3 == 0f)
                    {
                        if (ctx.MyTileX < ctx.HomeFloorX - HomeLeashOuterTiles &&
                            state.Direction == -1)
                            state.Direction = 1;
                        else if (ctx.MyTileX > ctx.HomeFloorX + HomeLeashOuterTiles &&
                            state.Direction == 1)
                            state.Direction = -1;
                    }
                }
                else if (nextInt(0, RandomTurnOneIn) == 0 &&
                    state.LocalAi3 == 0f)
                {
                    state.LocalAi3 = HomeLeashTimerTicks;
                    state.Direction *= -1;
                }
            }
        }
        else if (state.Ai0 == 1f)
        {
            if (ctx.Flag && ctx.AtGoodRestingSpot && !profile.IsTownCritter)
            {
                state.Ai0 = 0f;
                state.Ai1 = 200f + nextInt(0, 200);
                state.LocalAi3 = 60f;
            }
            else
            {
                bool flag21 = !flag11 && ctx.DrowningCurrently;
                if (!flag21)
                {
                    if (!ctx.Homeless && !ctx.IsDungeonTile &&
                        (ctx.MyTileX < ctx.HomeFloorX - HomeWalkLeashTiles ||
                         ctx.MyTileX > ctx.HomeFloorX + HomeWalkLeashTiles))
                    {
                        if (state.PositionXPx <
                                HomeTileWorldXPx(ctx.HomeFloorX) &&
                            state.Direction == -1)
                            state.Ai1 -= 5f;
                        else if (state.PositionXPx >
                                HomeTileWorldXPx(ctx.HomeFloorX) &&
                            state.Direction == 1)
                            state.Ai1 -= 5f;
                    }
                    state.Ai1 -= 1f;
                }

                if (state.Ai1 <= 0f)
                {
                    state.Ai0 = 0f;
                    state.Ai1 = 300f + nextInt(0, 300);
                    state.Ai2 = 0f;
                    if (profile.IsTownCritter)
                        state.Ai1 -= nextInt(0, 100);
                    else
                        state.Ai1 += nextInt(0, 900);
                    state.LocalAi3 = 60f;
                }

                float maxSpeed = DefaultMaxSpeed;
                float accel = DefaultAccel;
                if (profile.IsCritter614 && ctx.ThreatNearby)
                {
                    maxSpeed = 1.5f;
                    accel = 0.1f;
                }
                else if (profile.Rodent15)
                    maxSpeed = 1.5f;
                else if (flag8)
                {
                    if (state.Wet)
                    {
                        accel = 1f;
                        maxSpeed = 2f;
                    }
                    else
                    {
                        accel = 0.07f;
                        maxSpeed = 0.5f;
                    }
                }
                if (profile.IsSeaTurtle)
                {
                    if (state.Wet)
                    {
                        accel = 1f;
                        maxSpeed = 2.5f;
                    }
                    else
                    {
                        accel = 0.07f;
                        maxSpeed = 0.2f;
                    }
                }
                if (flag7)
                {
                    maxSpeed = 2f;
                    accel = 1f;
                }
                if (profile.IsTownNpc && (ctx.ThreatNearby || flag21))
                {
                    maxSpeed = 1.5f + (1f - ctx.LifeFraction) * 0.9f;
                    accel = 0.1f;
                }
                if (flag13 && state.Wet)
                {
                    maxSpeed = 2f;
                    accel = 0.2f;
                }

                if (flag9 && state.Wet)
                {
                    if (MathF.Abs(state.VelocityXPx) < 0.05f &&
                        MathF.Abs(state.VelocityYPx) < 0.05f)
                        state.VelocityXPx += maxSpeed * 10f *
                            state.Direction;
                    else
                        state.VelocityXPx *= 0.9f;
                }
                else if (state.VelocityXPx < -maxSpeed ||
                    state.VelocityXPx > maxSpeed)
                {
                    if (state.VelocityYPx == 0f)
                    {
                        state.VelocityXPx *= OverspeedDamp;
                        state.VelocityYPx *= OverspeedDamp;
                    }
                }
                else if (state.VelocityXPx < maxSpeed &&
                    state.Direction == 1)
                {
                    state.VelocityXPx += accel;
                    if (state.VelocityXPx > maxSpeed)
                        state.VelocityXPx = maxSpeed;
                }
                else if (state.VelocityXPx > -maxSpeed &&
                    state.Direction == -1)
                {
                    state.VelocityXPx -= accel;
                    if (state.VelocityXPx > maxSpeed)
                        state.VelocityXPx = maxSpeed;
                }

                if (state.VelocityYPx == 0f)
                {
                    bool keepwalking3 = ctx.KeepWalkingAhead;
                    bool avoidFalling3 = ctx.AvoidFallingAhead;
                    bool flag23 = false;
                    bool flag24 = flag21;
                    if (state.Wet && !flag11 && profile.IsTownNpc &&
                        flag24 && state.LocalAi3 <= 0f)
                    {
                        avoidFalling3 = true;
                        state.LocalAi3 = 180f;
                        state.VelocityYPx = -DrownJumpVelocity(
                            ctx.LiquidAboveFeetTiles);
                        state.LocalAi3 = state.PositionXPx;
                        flag23 = true;
                        state.Jumped = true;
                    }

                    if (avoidFalling3 && !flag23)
                    {
                        if (ctx.FloorSupportCount <= 2)
                        {
                            keepwalking3 = false;
                            avoidFalling3 = false;
                            state.Ai0 = 0f;
                            state.Ai1 = 50f + nextInt(0, 50);
                            state.Ai2 = 0f;
                            state.LocalAi3 = 40f;
                        }
                    }

                    if (state.PositionXPx == state.LocalAi3 && !flag23)
                    {
                        state.Direction *= -1;
                        state.LocalAi3 = 180f;
                    }

                    if (flag21 && !flag23)
                    {
                        if (state.LocalAi3 > 180f)
                            state.LocalAi3 = 180f;
                        if (state.LocalAi3 > 0f)
                            state.LocalAi3 -= 1f;
                    }
                    else
                    {
                        state.LocalAi3 = -1f;
                    }

                    bool shortNpc = profile.ShortNpc;
                    bool movingForward =
                        (state.VelocityXPx < 0f && state.Direction == -1) ||
                        (state.VelocityXPx > 0f && state.Direction == 1);
                    if (profile.IsTownNpc && ctx.AheadHeadIsDoor &&
                        (ctx.Flag || nextInt(0, 10) == 0))
                    {
                        if (ctx.DoorOpenedAhead)
                        {
                            state.DoorOpenRequested = true;
                            state.Ai1 += 80f;
                        }
                        else
                        {
                            state.Direction *= -1;
                        }
                    }
                    else if (movingForward)
                    {
                        bool turn = false;
                        bool stopAndFight = false;
                        if (ctx.AheadHeadSolid &&
                            (!shortNpc || ctx.AheadMidSolid))
                        {
                            if (ctx.JumpSixClear)
                            {
                                state.VelocityYPx = -JumpSixVelocity;
                                state.Jumped = true;
                            }
                            else if (flag7)
                            {
                                turn = true;
                                state.VelocityXPx = 0f;
                            }
                            else if (ctx.ThreatNearby)
                            {
                                turn = true;
                                stopAndFight = true;
                            }
                            else if (!flag24)
                            {
                                turn = true;
                            }
                        }
                        else if (ctx.AheadMidSolid)
                        {
                            if (ctx.JumpFiveClear)
                            {
                                state.VelocityYPx = -JumpFiveVelocity;
                                state.Jumped = true;
                            }
                            else if (ctx.ThreatNearby)
                            {
                                turn = true;
                                stopAndFight = true;
                            }
                            else
                            {
                                turn = true;
                            }
                        }
                        else if (ctx.BottomAboveTileTopOver20 &&
                            ctx.AheadFeetSolid && !ctx.AheadFeetTopSlope)
                        {
                            if (ctx.JumpLowClear)
                            {
                                state.VelocityYPx = -JumpLowVelocity;
                                state.Jumped = true;
                            }
                            else if (ctx.ThreatNearby)
                            {
                                turn = true;
                                stopAndFight = true;
                            }
                            else
                            {
                                turn = true;
                            }
                        }
                        else if (avoidFalling3)
                        {
                            if (!flag24)
                                turn = true;
                            if (ctx.ThreatNearby)
                                stopAndFight = true;
                        }
                        else if (flag14 && !state.Wet && ctx.JumpLowClear)
                        {
                            state.VelocityYPx = -TownSlimeHopVelocity;
                            state.Jumped = true;
                        }

                        if (stopAndFight)
                        {
                            keepwalking3 = false;
                            state.VelocityXPx = 0f;
                            state.Ai0 = 8f;
                            state.Ai1 = 240f;
                        }
                        if (turn)
                        {
                            state.Direction *= -1;
                            state.VelocityXPx *= -1f;
                        }
                        if (keepwalking3)
                        {
                            state.Ai1 = 90f;
                        }
                        if (state.VelocityYPx < 0f)
                            state.LocalAi3 = state.PositionXPx;
                    }

                    if (state.VelocityYPx < 0f && state.Wet)
                        state.VelocityYPx *= AirWetLift;
                    if (state.VelocityYPx < 0f && profile.IsTownCritter &&
                        !flag7)
                        state.VelocityYPx *= AirWetLift;
                }
                else if (flag14 && !state.Wet &&
                    ctx.TownSlimeInAirNoSupport)
                {
                    state.VelocityXPx *= 0.2f;
                    state.Ai0 = 0f;
                    state.Ai1 = 50f + nextInt(0, 50);
                    state.Ai2 = 0f;
                    state.LocalAi3 = 40f;
                }

                if (ctx.StuckCondition && !ctx.ThreatNearby)
                {
                    state.LocalAi2 += 1f;
                    if (state.LocalAi2 >= StuckThreshold)
                    {
                        state.LocalAi2 = 0f;
                        state.Ai0 = 1f;
                        state.Ai1 = 200f + nextInt(0, 300);
                        state.Ai2 = 0f;
                        if (profile.IsTownCritter)
                            state.Ai1 += nextInt(200, 400);
                        state.Direction *= -1;
                        state.VelocityXPx *= -1f;
                    }
                }
            }
        }
        else if (state.Ai0 == 2f || state.Ai0 == 11f)
        {
            state.LocalAi3 -= 1f;
            if (nextInt(0, 60) == 0 && state.LocalAi3 == 0f)
            {
                state.LocalAi3 = 60f;
                state.Direction *= -1;
            }
            state.Ai1 -= 1f;
            state.VelocityXPx *= StationaryDamp;
            if (state.Ai1 <= 0f)
            {
                state.LocalAi3 = 40f;
                state.Ai0 = 0f;
                state.Ai1 = 60f + nextInt(0, 60);
            }
        }
        else if (state.Ai0 == 3f || state.Ai0 == 4f ||
            state.Ai0 == 5f || state.Ai0 == 8f || state.Ai0 == 9f ||
            state.Ai0 == 16f || state.Ai0 == 17f || state.Ai0 == 20f ||
            state.Ai0 == 21f || state.Ai0 == 22f || state.Ai0 == 23f)
        {
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            if (state.Ai0 == 8f && state.Ai1 < 60f && ctx.ThreatNearby)
                state.Ai1 = 180f;
            if (state.Ai0 == 5f && !ctx.HasSitFurnitureAtHome &&
                !ctx.SittingSpotAtFeet)
                state.Ai1 = 0f;
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = 0f;
                state.Ai1 = 60f + nextInt(0, 60);
                state.Ai2 = 0f;
                state.LocalAi3 = 30f + nextInt(0, 60);
            }
        }
        else if (state.Ai0 == 6f || state.Ai0 == 7f ||
            state.Ai0 == 18f || state.Ai0 == 19f)
        {
            if (state.Ai0 == 18f &&
                (state.LocalAi3 < 1f || state.LocalAi3 > 2f))
                state.LocalAi3 = 2f;
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            if (!ctx.TalkTargetValid)
                state.Ai1 = 0f;
            if (state.Ai1 > 0f)
            {
                if (ctx.TalkTargetDirection != 0)
                    state.Direction = ctx.TalkTargetDirection;
            }
            else
            {
                state.Ai0 = 0f;
                state.Ai1 = 60f + nextInt(0, 60);
                state.Ai2 = 0f;
                state.LocalAi3 = 30f + nextInt(0, 60);
            }
        }

        else if (state.Ai0 == 13f)
        {
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            state.LocalAi3 += 1f;
            if (state.LocalAi3 == 1f)
                state.HealProjectileRequested = true;
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = 0f;
                state.Ai1 = 10f + nextInt(0, 10);
                state.Ai2 = 0f;
                state.LocalAi3 = 5f + nextInt(0, 10);
            }
        }

        // ---- AI_007 town social branches (NPC.cs 46700-46910) ----
        if (ctx.SocialEnabled && profile.IsTownNpc &&
            (!ctx.Talking || ctx.ThreatNearby))
        {
            bool flag30 = state.Ai0 < 2f && !ctx.ThreatNearby && !state.Wet;
            if (state.LocalAi1 > 0f)
                state.LocalAi1 -= 1f;
            if (ctx.CanTalk && flag30 && state.Ai0 == 0f &&
                state.VelocityYPx == 0f && nextInt(0, 300) == 0)
            {
                int num96 = 420;
                if (nextInt(0, 2) != 0)
                    num96 *= nextInt(1, 3);
                else
                    num96 *= nextInt(1, 4);
                if (ctx.NearbyTownPartnerAvailable)
                {
                    state.Ai0 = 3f;
                    state.Ai1 = num96;
                    state.Ai2 = ctx.NearbyTownPartnerSlot;
                    state.Direction = ctx.NearbyTownPartnerDirection;
                    state.SocialPartnerSignalRequested = true;
                    state.SocialPartnerSlot = ctx.NearbyTownPartnerSlot;
                    state.SocialPartnerSignalAi0 = 4;
                    state.SocialPartnerTimer = num96;
                    state.SocialPartnerDirection = -ctx.NearbyTownPartnerDirection;
                    state.SocialPartnerLocalAi2 = 0f;
                    state.SocialPartnerLocalAi3 = 0f;
                }
            }
            else if (ctx.CanTalk && flag30 && state.Ai0 == 0f &&
                state.VelocityYPx == 0f && nextInt(0, 1800) == 0)
            {
                int num101 = 420;
                if (nextInt(0, 2) != 0)
                    num101 *= nextInt(1, 3);
                else
                    num101 *= nextInt(1, 4);
                if (ctx.NearbyTownPartnerAvailable &&
                    !ctx.NearbyTownPartnerIsPet)
                {
                    state.Ai0 = 16f;
                    state.Ai1 = num101;
                    state.Ai2 = ctx.NearbyTownPartnerSlot;
                    state.LocalAi2 = nextInt(0, 4);
                    state.LocalAi3 = nextInt(0, 3 - (int)state.LocalAi2);
                    state.Direction = ctx.NearbyTownPartnerDirection;
                    state.SocialPartnerSignalRequested = true;
                    state.SocialPartnerSlot = ctx.NearbyTownPartnerSlot;
                    state.SocialPartnerSignalAi0 = 17;
                    state.SocialPartnerTimer = num101;
                    state.SocialPartnerDirection = -ctx.NearbyTownPartnerDirection;
                    state.SocialPartnerLocalAi2 = 0f;
                    state.SocialPartnerLocalAi3 = 0f;
                }
            }
            else if (!profile.IsTownPet && flag30 && state.Ai0 == 0f &&
                state.VelocityYPx == 0f && nextInt(0, 1200) == 0 &&
                (profile.NpcId == 208 ||
                 (ctx.PartyActive && ctx.PartyRoleAllowed)))
            {
                if (ctx.PartyPlayerAvailable)
                {
                    state.Ai0 = 6f;
                    state.Ai1 = 300f;
                    state.Ai2 = ctx.PartyPlayerSlot;
                    state.Direction = ctx.PartyPlayerDirection;
                }
            }
            else if (flag30 && state.Ai0 == 0f && state.VelocityYPx == 0f &&
                nextInt(0, 600) == 0 && profile.NpcId == 550)
            {
                if (ctx.TavernPlayerAvailable)
                {
                    state.Ai0 = 18f;
                    state.Ai1 = 300f;
                    state.Ai2 = ctx.TavernPlayerSlot;
                    state.Direction = ctx.TavernPlayerDirection;
                }
            }
            else if (!profile.IsTownPet && flag30 && state.Ai0 == 0f &&
                state.VelocityYPx == 0f && nextInt(0, 1800) == 0)
            {
                state.Ai0 = 2f;
                state.Ai1 = 45f * nextInt(1, 2);
            }
            else if (flag30 && state.Ai0 == 0f && state.VelocityYPx == 0f &&
                nextInt(0, 600) == 0 && profile.NpcId == 229 &&
                !ctx.PartyActive)
            {
                state.Ai0 = 11f;
                state.Ai1 = 30f * nextInt(1, 4);
            }
            else if (flag30 && state.Ai0 == 0f && state.VelocityYPx == 0f &&
                nextInt(0, 1200) == 0)
            {
                if (ctx.FacePlayerAvailable)
                {
                    state.Ai0 = 7f;
                    state.Ai1 = 220f;
                    state.Ai2 = ctx.FacePlayerSlot;
                    state.Direction = ctx.FacePlayerDirection;
                }
            }
            else if (flag30 && state.Ai0 == 1f && state.VelocityYPx == 0f &&
                SittingNumberPositive(profile) && nextInt(0, 300) == 0)
            {
                if (ctx.SittingSpotAtFeet)
                {
                    state.Ai0 = 5f;
                    state.Ai1 = 900f + nextInt(0, 10800);
                    state.Direction = ctx.SittingDirection;
                    state.VelocityXPx = 0f;
                    state.VelocityYPx = 0f;
                    state.LocalAi3 = 0f;
                    state.SittingTriggered = true;
                }
            }

            // Nurse heal (NPC.cs 46892-46908).
            if (profile.NpcId == 18 && state.Ai0 < 2f &&
                state.VelocityYPx == 0f && ctx.NurseBreathPositive &&
                ctx.NurseHealTargetAvailable)
            {
                state.Ai0 = 13f;
                state.Ai1 = 34f;
                state.Ai2 = ctx.NurseHealTargetSlot;
                state.LocalAi3 = 0f;
                state.Direction = ctx.NurseHealTargetDirection;
            }
        }

        // ---- UpdateNPC gravity when noGravity is false (NPC.cs 75950-75965) ----
        if (!state.NoGravity)
        {
            float gravity = state.Wet ? WetGravity : Gravity;
            float maxFall = state.Wet ? WetMaxFall : MaxFall;
            state.VelocityYPx += gravity;
            if (state.VelocityYPx > maxFall)
                state.VelocityYPx = maxFall;
        }
        if (MathF.Abs(state.VelocityXPx) < 0.005f)
            state.VelocityXPx = 0f;

        state.CollideX = false;
        state.CollideY = false;
        return state;
    }
}
