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
/// (wet 0.2 max 7), states 0/1/2/10/11/12/13/14/15/3/4/5/8/9/16/17/20-23/6/7/
/// 18/19/25 and town pet idle animations, shimmer send/charge, Nurse heal
/// trigger, danger scan flag16/PrettySafe/flee transitions, AttackType 0/1/2
/// ranged state 10/12/14 projectile requests and AttackType 3 melee state 15
/// with vanilla swing rectangles. Not implemented here (documented
/// deviations): some secondary projectile visual/AI effects, sitting visual
/// snap and town critter air state.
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
        public int AttackType; // NPCID.Sets.AttackType, -1 = cannot attack
        public int AttackTime; // NPCID.Sets.AttackTime, -1 = none
        public int AttackAverageChance; // NPCID.Sets.AttackAverageChance
        public float DangerDetectRange; // NPCID.Sets.DangerDetectRange
        public float PrettySafe; // NPCID.Sets.PrettySafe, -1 = none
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
        public bool AttackSwingActive;
        public float AttackSwingRectXPx;
        public float AttackSwingRectYPx;
        public float AttackSwingRectWidthPx;
        public float AttackSwingRectHeightPx;
        public int AttackDamage;
        public float AttackKnockback;
        public int AttackDirection;
        public bool ThreatPartnerWakeRequested;
        public int ThreatPartnerWakeSlot;
        public int ThreatPartnerWakeDirection;
        public int ThreatPartnerWakeAi1;
        public bool AttackProjectileSpawnRequested;
        public int AttackProjectileId;
        public int AttackProjectileDamage;
        public float AttackProjectileKnockback;
        public float AttackProjectileVelocityXPx;
        public float AttackProjectileVelocityYPx;
        public float AttackProjectileRandomSpreadPx;
        public int AttackProjectileCount;
        public float AttackProjectileSpreadPx;
        public int AttackProjectileTimeLeftTicks;
        public float AttackProjectileExtraAi1;
        public bool AttackProjectileSpawnAtTarget;
        public float AttackTargetCenterXPx;
        public float AttackTargetCenterYPx;
        public float AttackTargetWidthPx;
        public float AttackTargetHeightPx;
        public float AttackTargetRandomScale;
        public int AttackTargetRetries;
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
        public bool NearbyTownPartnerNonPetAvailable;
        public int NearbyTownPartnerNonPetSlot;
        public int NearbyTownPartnerNonPetDirection;
        public bool InteractableAheadAvailable;
        public bool InteractableAheadClear;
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
        public bool ThreatStinky;
        public int ThreatDirection;
        public int ThreatLeftSlot;
        public int ThreatRightSlot;
        public bool ThreatLeftReachable;
        public bool ThreatRightReachable;
        public float ThreatNearestAbsDxPx;
        public bool ThreatAwayPathClear;
        public float CombatDamageScale;
        public float CombatAttackChanceScale;
        public float TownNpcDifficultyMultiplier;
        public bool GivenNameIsAndrew;
        public bool HardMode;
        public bool BestiaryGirlLycantrope;
        public float ThreatLeftCenterXPx;
        public float ThreatLeftCenterYPx;
        public float ThreatRightCenterXPx;
        public float ThreatRightCenterYPx;
        public float ThreatLeftWidthPx;
        public float ThreatLeftHeightPx;
        public float ThreatRightWidthPx;
        public float ThreatRightHeightPx;
    }

    /// <summary>
    /// One hostile NPC candidate for the AI_007 danger scan. Distances and
    /// coordinates are vanilla screen pixels relative to the town NPC center.
    /// </summary>
    public struct ThreatCandidate
    {
        public int Slot;
        public float CenterXPx;
        public float CenterYPx;
        public bool Active;
        public bool IsCritterThatCanTurnOnPlayer;
        public bool IsType690;
        public bool Friendly;
        public bool Stinky;
        public float DistancePx;
        public bool NoTileCollide;
        public bool CanHitLine;
        public bool IsSkeleton;
        public bool Chaseable;
        public float WidthPx;
        public float HeightPx;
    }

    public struct StinkyPlayerCandidate
    {
        public int Slot;
        public bool Active;
        public bool Dead;
        public bool Stinky;
        public float CenterXPx;
        public float CenterYPx;
        public float DistancePx;
    }

    public struct DangerScanResult
    {
        public bool SeenThreat; // flag15
        public bool ThreatNearby; // flag16
        public bool ThreatStinky; // flag17
        public int Direction; // num15
        public int LeftSlot; // num16
        public int RightSlot; // num17
        public bool LeftReachable;
        public bool RightReachable;
        public float NearestAbsDxPx; // num20
        public float LeftCenterXPx;
        public float LeftCenterYPx;
        public float RightCenterXPx;
        public float RightCenterYPx;
        public float LeftWidthPx;
        public float LeftHeightPx;
        public float RightWidthPx;
        public float RightHeightPx;
    }

    /// <summary>
    /// NPCID.Sets danger/attack tables (1.4.6.2 NPCID.cs 5342-5350).
    /// </summary>
    public static void ApplyCombatTables(ref Profile profile)
    {
        profile.AttackType = -1;
        profile.AttackTime = -1;
        profile.AttackAverageChance = 1;
        profile.DangerDetectRange = 200f;
        profile.PrettySafe = -1f;
        switch (profile.NpcId)
        {
            case 38: SetCombat(ref profile, 300f, 0, 34, 40, -1f); break;
            case 17: SetCombat(ref profile, 320f, 0, 34, 30, -1f); break;
            case 107: SetCombat(ref profile, 300f, 0, 60, 60, -1f); break;
            case 19: SetCombat(ref profile, 900f, 1, 40, 30, 300f); break;
            case 22: SetCombat(ref profile, 700f, 1, 30, 30, 200f); break;
            case 124: SetCombat(ref profile, 800f, 0, 34, 30, 200f); break;
            case 228: SetCombat(ref profile, 800f, 1, 40, 50, 300f); break;
            case 178: SetCombat(ref profile, 900f, 1, 24, 50, 300f); break;
            case 18: SetCombat(ref profile, 300f, 0, 34, 60, -1f); break;
            case 229: SetCombat(ref profile, 1000f, 1, 60, 40, 300f); break;
            case 209: SetCombat(ref profile, 1000f, 1, 60, 30, 300f); break;
            case 54: SetCombat(ref profile, 700f, 2, 60, 30, 100f); break;
            case 108: SetCombat(ref profile, 700f, 2, 30, 30, 100f); break;
            case 160: SetCombat(ref profile, 700f, 2, 60, 60, 100f); break;
            case 20: SetCombat(ref profile, 1200f, 2, 600, 60, 200f); break;
            case 369: SetCombat(ref profile, 300f, 0, 34, 50, -1f); break;
            case 453: SetCombat(ref profile, 300f, 0, 34, 30, -1f); break;
            case 368: SetCombat(ref profile, 900f, 1, 60, 40, 200f); break;
            case 207: SetCombat(ref profile, 60f, 3, 15, 1, -1f); break;
            case 227: SetCombat(ref profile, 800f, 1, 60, 30, 200f); break;
            case 208: SetCombat(ref profile, 400f, 0, 34, 50, -1f); break;
            case 142: SetCombat(ref profile, 500f, 0, 34, 50, -1f); break;
            case 441: SetCombat(ref profile, 50f, 3, 15, 1, -1f); break;
            case 353: SetCombat(ref profile, 60f, 3, 12, 1, -1f); break;
            case 633: SetCombat(ref profile, 100f, 0, 12, 1, -1f); break;
            case 550: SetCombat(ref profile, 120f, 0, 34, 40, -1f); break;
            case 588: SetCombat(ref profile, 120f, 0, 20, 20, -1f); break;
            case 663: SetCombat(ref profile, 700f, 2, 60, 1, -1f); break;
            case 637 or 638 or 656 or 670 or 678 or 679 or 680 or 681 or 682 or 683 or 684:
                profile.DangerDetectRange = 250f;
                break;
        }
    }

    private static void SetCombat(ref Profile profile, float dangerRange,
        int attackType, int attackTime, int attackChance, float prettySafe)
    {
        profile.DangerDetectRange = dangerRange;
        profile.AttackType = attackType;
        profile.AttackTime = attackTime;
        profile.AttackAverageChance = attackChance;
        profile.PrettySafe = prettySafe;
    }

    /// <summary>
    /// Vanilla AI_007_TownEntities 44801-44948 progression statistic inputs.
    /// Every town NPC and town pet uses the same isLikeATownNPC path.
    /// </summary>
    public struct ProgressionContext
    {
        public int NpcId;
        public int BaseMaxHealth;
        public int BaseDefense;
        public bool CombatBookUsed;
        public bool CombatBookVolumeTwoUsed;
        public bool DownedKingSlime;
        public bool DownedEyeOfCthulhu;
        public bool DownedDeerclops;
        public bool DownedBrainOfCthulhu;
        public bool DownedEaterOfWorlds;
        public bool DownedSkeletron;
        public bool DownedQueenBee;
        public bool HardMode;
        public bool DownedQueenSlime;
        public bool DownedDestroyer;
        public bool DownedTwins;
        public bool DownedSkeletronPrime;
        public bool DownedPlantera;
        public bool DownedEmpressOfLight;
        public bool DownedDukeFishron;
        public bool DownedGolem;
        public bool DownedLunaticCultist;
        public bool LowTiles;
        public bool Tipsy;
        public bool DryadWard;
        public bool MasterMode;
        public bool ExpertMode;
        public bool InfectedSeed;
        public string? Difficulty;
    }

    public struct ProgressionStats
    {
        public int MaxHealth;
        public int Defense;
        public float DamageScale;
        public float ChanceScale;
    }

    /// <summary>Vanilla GetAttackDamage_ForTownNPC difficulty multiplier.</summary>
    public static float TownNpcDamageMultiplier(string? difficulty) =>
        difficulty switch
        {
            "Journey" => 2f,
            "Expert" => 1.5f,
            "Master" => 1.75f,
            "Legendary" => 2f,
            _ => 1f,
        };

    public static ProgressionContext BuildWorldProgressionContext(Main? main,
        int npcId, int baseMaxHealth, int baseDefense, bool dryadWard,
        bool tipsy)
    {
        bool Down(string id) => main?.IsBossDefeated(id) == true;
        bool hardMode = main?.IsHardmode == true;
        string difficulty = main?.WorldDifficulty ?? "Classic";
        return new ProgressionContext
        {
            NpcId = npcId,
            BaseMaxHealth = baseMaxHealth,
            BaseDefense = baseDefense,
            CombatBookUsed = main?.CombatBookUsed == true,
            CombatBookVolumeTwoUsed =
                main?.CombatBookVolumeTwoUsed == true,
            DownedKingSlime = Down("KingSlime"),
            DownedEyeOfCthulhu = Down("EyeOfCthulhu"),
            DownedDeerclops = Down("Deerclops"),
            DownedBrainOfCthulhu = Down("BrainOfCthulhu"),
            DownedEaterOfWorlds = Down("EaterOfWorlds"),
            DownedSkeletron = Down("Skeletron"),
            DownedQueenBee = Down("QueenBee"),
            HardMode = hardMode,
            DownedQueenSlime = Down("QueenSlime"),
            DownedDestroyer = Down("TheDestroyer"),
            DownedTwins = Down("TheTwins"),
            DownedSkeletronPrime = Down("SkeletronPrime"),
            DownedPlantera = Down("Plantera"),
            DownedEmpressOfLight = Down("EmpressOfLight"),
            DownedDukeFishron = Down("DukeFishron"),
            DownedGolem = Down("Golem"),
            DownedLunaticCultist = Down("LunaticCultist"),
            LowTiles = WorldPlan.SkyblockLowTiles,
            Tipsy = tipsy,
            DryadWard = dryadWard,
            MasterMode = difficulty is "Master" or "Legendary",
            ExpertMode = difficulty == "Expert",
            InfectedSeed = WorldPlan.InfectedSeed,
            Difficulty = difficulty,
        };
    }

    /// <summary>
    /// Vanilla AI_007_TownEntities 44801-44948 stat block: defense (including
    /// Dryad's Blessing ward +10/+15/+20), max life (+250 per Combat Book),
    /// damage multiplier num2 and attack-chance multiplier num3 from every
    /// downed boss, Hardmode, Skyblock lowTiles, Cyborg type 209, Tipsy.
    /// </summary>
    public static ProgressionStats ComputeProgressionStats(
        in ProgressionContext c)
    {
        int defense = c.DryadWard
            ? c.BaseDefense + (c.MasterMode ? 20 : c.ExpertMode ? 15 : 10)
            : c.BaseDefense;
        int maxHealth = c.BaseMaxHealth;
        float num2 = 1f;
        float num3 = 2f;
        void Add(float chance, float damage, int defence)
        {
            num3 *= chance;
            num2 += damage;
            defense += defence;
        }
        if (c.CombatBookUsed)
        {
            maxHealth += 250;
            Add(0.8f, 0.25f, 8);
        }
        if (c.CombatBookVolumeTwoUsed)
        {
            maxHealth += 250;
            Add(0.8f, 0.25f, 8);
        }
        if (c.DownedKingSlime) Add(0.985f, 0.05f, 2);
        if (c.DownedEyeOfCthulhu) Add(0.985f, 0.05f, 2);
        if (c.DownedDeerclops) Add(0.985f, 0.1f, 3);
        if (c.DownedBrainOfCthulhu || c.DownedEaterOfWorlds)
            Add(0.985f, 0.1f, 3);
        if (c.DownedSkeletron) Add(0.985f, 0.1f, 3);
        if (c.DownedQueenBee) Add(0.985f, 0.1f, 3);
        if (c.HardMode) Add(0.985f, 0.4f, 12);
        if (c.DownedQueenSlime) Add(0.985f, 0.15f, 6);
        if (c.DownedDestroyer) Add(0.985f, 0.15f, 6);
        if (c.DownedTwins) Add(0.985f, 0.15f, 6);
        if (c.DownedSkeletronPrime) Add(0.985f, 0.15f, 6);
        if (c.DownedPlantera) Add(0.985f, 0.15f, 8);
        if (c.DownedEmpressOfLight) Add(0.985f, 0.15f, 8);
        if (c.DownedDukeFishron) Add(0.985f, 0.15f, 8);
        if (c.DownedGolem) Add(0.985f, 0.15f, 8);
        if (c.DownedLunaticCultist) Add(0.985f, 0.2f, 20);
        if (c.LowTiles)
        {
            if (num3 > 1f) num3 = (num3 + 1f) / 2f;
            num2 += 0.5f;
        }
        if (c.NpcId == 209) num3 /= 3f;
        if (c.Tipsy)
        {
            defense = (int)(defense * 1.1);
            num2 *= 1.1f;
            num3 *= 0.9f;
        }
        return new ProgressionStats
        {
            MaxHealth = Math.Max(1, maxHealth),
            Defense = defense,
            DamageScale = num2,
            ChanceScale = num3,
        };
    }

    /// <summary>
    /// Vanilla GetDryadsBaneDamagePerSecond (NPC.cs 77052-77087): 4 base
    /// doubled by InfectedSeed and scaled by downed bosses/Hardmode, then
    /// multiplied by GetAttackDamage_ForTownNPC difficulty.
    /// </summary>
    public static int ComputeDryadsBaneDamagePerSecond(
        in ProgressionContext c)
    {
        int num = c.InfectedSeed ? 8 : 4;
        float scale = 1f;
        if (c.DownedEyeOfCthulhu) scale += 0.1f;
        if (c.DownedBrainOfCthulhu || c.DownedEaterOfWorlds) scale += 0.1f;
        if (c.DownedSkeletron) scale += 0.1f;
        if (c.DownedQueenBee) scale += 0.1f;
        if (c.HardMode) scale += 0.4f;
        if (c.DownedQueenSlime) scale += 0.15f;
        if (c.DownedDestroyer) scale += 0.15f;
        if (c.DownedTwins) scale += 0.15f;
        if (c.DownedSkeletronPrime) scale += 0.15f;
        if (c.DownedPlantera) scale += 0.15f;
        if (c.DownedGolem) scale += 0.15f;
        if (c.DownedLunaticCultist) scale += 0.15f;
        if (c.DownedEmpressOfLight) scale += 0.15f;
        if (c.DownedDukeFishron) scale += 0.15f;
        return (int)(num * scale * TownNpcDamageMultiplier(c.Difficulty));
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
        if (profile.Valid) ApplyCombatTables(ref profile);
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
            "ExplosiveBunny" => Critter(614, 18f, 20f),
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
        if (typeId == "ExplosiveBunny")
            p.IsCritter614 = true;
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
        ApplyCombatTables(ref p);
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
    /// Vanilla AI_007 danger scan loop (NPC.cs 45210-45295): filters hostile
    /// NPC candidates and stinky players (only when no NPC threat exists) and
    /// picks nearest left/right threats plus chaseable target slots.
    /// </summary>
    public static DangerScanResult ScanDanger(in Profile profile,
        float selfCenterXPx, float selfCenterYPx, bool talking,
        ReadOnlySpan<ThreatCandidate> candidates,
        ReadOnlySpan<StinkyPlayerCandidate> stinkyPlayers)
    {
        float num11 = profile.DangerDetectRange > 0f
            ? profile.DangerDetectRange : 200f;
        float num12 = num11;
        if (talking && profile.AttackType == 3 && num12 < 250f)
            num12 = 250f;
        bool flag15 = false;
        bool flag16 = false;
        bool flag17 = false;
        float num13 = -1f;
        float num14 = -1f;
        int num16 = -1;
        int num17 = -1;
        bool leftReachable = false;
        bool rightReachable = false;
        float leftCX = 0f, leftCY = 0f, leftW = 18f, leftH = 40f;
        float rightCX = 0f, rightCY = 0f, rightW = 18f, rightH = 40f;
        for (int i = 0; i < candidates.Length; i++)
        {
            var c = candidates[i];
            if (!c.Active || c.IsCritterThatCanTurnOnPlayer || c.IsType690)
                continue;
            if (c.Friendly && !c.Stinky) continue;
            if (c.DistancePx >= num12) continue;
            if (profile.NpcId == 453 && c.IsSkeleton) continue;
            if (!c.NoTileCollide && !c.CanHitLine) continue;
            flag15 = true;
            if (c.DistancePx >= num11) continue;
            flag16 = true;
            if (c.Stinky) flag17 = true;
            float num18 = c.CenterXPx - selfCenterXPx;
            if (profile.IsCritter614)
            {
                // Vanilla NPC.cs 45242-45254 type 614 special nearest-threat
                // selection: nearest left/right regardless of chaseability,
                // with vanilla's swapped num13/num14 and num16/num17 slots.
                if (num18 < 0f && (num13 == -1f || num18 > num13))
                {
                    num14 = num18;
                    num17 = c.Slot;
                }
                if (num18 > 0f && (num14 == -1f || num18 < num14))
                {
                    num13 = num18;
                    num16 = c.Slot;
                }
                continue;
            }
            if (num18 < 0f && (num13 == -1f || num18 > num13))
            {
                num13 = num18;
                if (c.Chaseable)
                {
                    num16 = c.Slot;
                    leftReachable = c.CanHitLine;
                    leftCX = c.CenterXPx;
                    leftCY = c.CenterYPx;
                    leftW = c.WidthPx > 0f ? c.WidthPx : 18f;
                    leftH = c.HeightPx > 0f ? c.HeightPx : 40f;
                }
            }
            else if (num18 > 0f &&
                (num14 == -1f || num18 < num14))
            {
                num14 = num18;
                if (c.Chaseable)
                {
                    num17 = c.Slot;
                    rightReachable = c.CanHitLine;
                    rightCX = c.CenterXPx;
                    rightCY = c.CenterYPx;
                    rightW = c.WidthPx > 0f ? c.WidthPx : 18f;
                    rightH = c.HeightPx > 0f ? c.HeightPx : 40f;
                }
            }
        }
        if (!flag16 && !talking)
        {
            for (int i = 0; i < stinkyPlayers.Length; i++)
            {
                var p = stinkyPlayers[i];
                if (!p.Active || p.Dead || !p.Stinky) continue;
                if (p.DistancePx >= num11) continue;
                flag16 = true;
                flag17 = true;
                float num19 = p.CenterXPx - selfCenterXPx;
                if (num19 < 0f && (num13 == -1f || num19 > num13))
                {
                    num13 = num19;
                    num16 = p.Slot;
                    leftReachable = true;
                    leftCX = p.CenterXPx;
                    leftCY = p.CenterYPx;
                    leftW = 20f;
                    leftH = 42f;
                }
                else if (num19 > 0f &&
                    (num14 == -1f || num19 < num14))
                {
                    num14 = num19;
                    num17 = p.Slot;
                    rightReachable = true;
                    rightCX = p.CenterXPx;
                    rightCY = p.CenterYPx;
                    rightW = 20f;
                    rightH = 42f;
                }
            }
        }
        var result = new DangerScanResult
        {
            SeenThreat = flag15,
            ThreatNearby = flag16,
            ThreatStinky = flag17,
            LeftSlot = num16,
            RightSlot = num17,
            LeftReachable = num16 != -1 && leftReachable,
            RightReachable = num17 != -1 && rightReachable,
            LeftCenterXPx = leftCX,
            LeftCenterYPx = leftCY,
            RightCenterXPx = rightCX,
            RightCenterYPx = rightCY,
            LeftWidthPx = leftW,
            LeftHeightPx = leftH,
            RightWidthPx = rightW,
            RightHeightPx = rightH,
        };
        if (flag16 && !talking)
        {
            int num15 = num13 == -1f ? 1 : (num14 != -1f
                ? (num14 < -num13 ? 1 : -1) : -1);
            float num20 = 0f;
            if (num13 != -1f) num20 = -num13;
            if (num20 == 0f || (num14 < num20 && num14 > 0f))
                num20 = num14;
            result.Direction = num15;
            result.NearestAbsDxPx = num20;
        }
        return result;
    }

    /// <summary>
    /// Vanilla NPC.GetSwingStats + TweakSwingStats for AI_007 state 15
    /// (NPC.cs 55993-56093). Returns the screen-pixel attack rectangle.
    /// </summary>
    public static void ComputeSwingRect(in Profile profile, in State state,
        out float rectX, out float rectY, out float rectW, out float rectH)
    {
        int itemWidth = profile.NpcId == 441 ? 28 : 32;
        int itemHeight = profile.NpcId == 441 ? 28 : 32;
        int swingMax = profile.AttackTime * 2;
        int swingCurrent = (int)state.Ai1;
        int aimDir = state.Direction == 0 ? 1 : state.Direction;
        float centerX = state.PositionXPx;
        float positionY = state.PositionYPx - profile.HeightPx * 0.5f;
        float x;
        float y;
        if (swingCurrent < swingMax * 0.333)
        {
            float num = 10f;
            if (itemWidth > 32) num = 14f;
            if (itemWidth >= 52) num = 24f;
            if (itemWidth >= 64) num = 28f;
            if (itemWidth >= 92) num = 38f;
            x = centerX + (itemWidth * 0.5f - num) * aimDir;
            y = positionY + 24f;
        }
        else if (swingCurrent < swingMax * 0.666)
        {
            float num2 = 10f;
            if (itemWidth > 32) num2 = 18f;
            if (itemWidth >= 52) num2 = 24f;
            if (itemWidth >= 64) num2 = 28f;
            if (itemWidth >= 92) num2 = 38f;
            x = centerX + (itemWidth * 0.5f - num2) * aimDir;
            num2 = 10f;
            if (itemHeight > 32) num2 = 8f;
            if (itemHeight > 52) num2 = 12f;
            if (itemHeight > 64) num2 = 14f;
            y = positionY + num2;
        }
        else
        {
            float num3 = 6f;
            if (itemWidth > 32) num3 = 14f;
            if (itemWidth >= 48) num3 = 18f;
            if (itemWidth >= 52) num3 = 24f;
            if (itemWidth >= 64) num3 = 28f;
            if (itemWidth >= 92) num3 = 38f;
            x = centerX - (itemWidth * 0.5f - num3) * aimDir;
            num3 = 10f;
            if (itemHeight > 32) num3 = 10f;
            if (itemHeight > 52) num3 = 12f;
            if (itemHeight > 64) num3 = 14f;
            y = positionY + num3;
        }
        int rx = (int)x;
        int ry = (int)y;
        int rw = itemWidth;
        int rh = itemHeight;
        if (aimDir == -1) rx -= rw;
        ry -= rh;
        if (swingCurrent < swingMax * 0.333)
        {
            if (aimDir == -1)
                rx -= (int)(rw * 1.4 - rw);
            rw = (int)(rw * 1.4);
            ry += (int)(rh * 0.5);
            rh = (int)(rh * 1.1);
        }
        else if (!(swingCurrent < swingMax * 0.666))
        {
            if (aimDir == 1)
                rx -= (int)(rw * 1.2);
            rw *= 2;
            ry -= (int)(rh * 1.4 - rh);
            rh = (int)(rh * 1.4);
        }
        rectX = rx;
        rectY = ry;
        rectW = rw;
        rectH = rh;
    }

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

    private static int SafeNext(Func<int, int, int> nextInt, int maxExclusive) =>
        maxExclusive <= 0 ? 0 : nextInt(0, maxExclusive);

    private static int TownAttackDamage(float baseDamage, in Context ctx)
    {
        float scale = ctx.CombatDamageScale > 0f ? ctx.CombatDamageScale : 1f;
        float diff = ctx.TownNpcDifficultyMultiplier > 0f
            ? ctx.TownNpcDifficultyMultiplier : 1f;
        return (int)(baseDamage * scale * diff);
    }

    private static void GetThreatCenter(in Context ctx, int slot,
        out float cx, out float cy, out float w, out float h)
    {
        if (slot != -1 && slot == ctx.ThreatRightSlot &&
            slot != ctx.ThreatLeftSlot)
        {
            cx = ctx.ThreatRightCenterXPx;
            cy = ctx.ThreatRightCenterYPx;
            w = ctx.ThreatRightWidthPx;
            h = ctx.ThreatRightHeightPx;
            return;
        }
        cx = ctx.ThreatLeftCenterXPx;
        cy = ctx.ThreatLeftCenterYPx;
        w = ctx.ThreatLeftWidthPx;
        h = ctx.ThreatLeftHeightPx;
    }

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
        state.AttackSwingActive = false;
        state.AttackSwingRectXPx = 0f;
        state.AttackSwingRectYPx = 0f;
        state.AttackSwingRectWidthPx = 0f;
        state.AttackSwingRectHeightPx = 0f;
        state.AttackDamage = 0;
        state.AttackKnockback = 0f;
        state.AttackDirection = 0;
        state.ThreatPartnerWakeRequested = false;
        state.ThreatPartnerWakeSlot = 0;
        state.ThreatPartnerWakeDirection = 0;
        state.ThreatPartnerWakeAi1 = 0;
        state.AttackProjectileSpawnRequested = false;
        state.AttackProjectileId = 0;
        state.AttackProjectileDamage = 0;
        state.AttackProjectileKnockback = 0f;
        state.AttackProjectileVelocityXPx = 0f;
        state.AttackProjectileVelocityYPx = 0f;
        state.AttackProjectileRandomSpreadPx = 0f;
        state.AttackProjectileCount = 0;
        state.AttackProjectileSpreadPx = 0f;
        state.AttackProjectileTimeLeftTicks = 0;
        state.AttackProjectileExtraAi1 = 0f;
        state.AttackProjectileSpawnAtTarget = false;
        state.AttackTargetCenterXPx = 0f;
        state.AttackTargetCenterYPx = 0f;
        state.AttackTargetWidthPx = 0f;
        state.AttackTargetHeightPx = 0f;
        state.AttackTargetRandomScale = 0f;
        state.AttackTargetRetries = 0;
        bool threatNearby = ctx.ThreatNearby;

        // ---- Setup: talk override (NPC.cs 45083-45100) ----
        if (ctx.Talking &&
            state.Ai0 != 10f && state.Ai0 != 12f && state.Ai0 != 14f &&
            state.Ai0 != 15f)
        {
            state.Ai0 = 0f;
            state.Ai1 = 300f;
            state.LocalAi3 = 100f;
            if (!threatNearby && ctx.TalkingDirection != 0)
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

        // ---- Danger scan transitions (NPC.cs 45288-45345) ----
        if (!flag8 && !profile.IsSeaTurtle && threatNearby && !flag5)
        {
            int threatDir = ctx.ThreatDirection == 0 ? 1 : ctx.ThreatDirection;
            if (state.Ai0 == 8f)
            {
                if (state.Direction == -threatDir)
                {
                    state.Ai0 = 1f;
                    state.Ai1 = 300f + nextInt(0, 300);
                    state.Ai2 = 0f;
                    state.LocalAi3 = 0f;
                }
            }
            else if (state.Ai0 != 10f && state.Ai0 != 12f &&
                state.Ai0 != 13f && state.Ai0 != 14f && state.Ai0 != 15f)
            {
                if (profile.PrettySafe != -1f &&
                    profile.PrettySafe < ctx.ThreatNearestAbsDxPx)
                {
                    threatNearby = false;
                }
                else if (state.Ai0 != 1f)
                {
                    if (!ctx.AvoidFallingAhead)
                    {
                        if (state.Ai0 == 3f || state.Ai0 == 4f ||
                            state.Ai0 == 16f || state.Ai0 == 17f)
                        {
                            state.ThreatPartnerWakeRequested = true;
                            state.ThreatPartnerWakeSlot = (int)state.Ai2;
                            state.ThreatPartnerWakeDirection = -threatDir;
                            state.ThreatPartnerWakeAi1 =
                                120 + nextInt(0, 120);
                        }
                        state.Ai0 = 1f;
                        state.Ai1 = 120f + nextInt(0, 120);
                        state.Ai2 = 0f;
                        state.LocalAi3 = 0f;
                        state.Direction = -threatDir;
                        state.SpriteDirection = state.Direction;
                    }
                }
                else if (state.Ai0 == 1f && state.Direction != -threatDir)
                {
                    state.Direction = -threatDir;
                    state.SpriteDirection = state.Direction;
                }
            }
        }

        if (state.Ai0 == 0f)
        {
            if (flag5 && ctx.TalkingDirection != 0 &&
                !threatNearby)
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
                if (profile.IsCritter614 && threatNearby)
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
                if (profile.IsTownNpc && (threatNearby || flag21))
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
                            else if (threatNearby)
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
                            else if (threatNearby)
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
                            else if (threatNearby)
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
                            if (threatNearby)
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

                if (ctx.StuckCondition && !threatNearby)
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
            if (state.Ai0 == 8f && state.Ai1 < 60f && threatNearby)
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

        else if (state.Ai0 == 10f)
        {
            if (profile.AttackTime == state.Ai1)
                state.LocalAi3 = 0f;
            int projId = 0, baseDamage = 0, fireOn = 0, cdBase = 0, cdRange = 0;
            float speed = 0f, aimOffset = 0f, kb = 0f;
            switch (profile.NpcId)
            {
                case 38: projId = 30; speed = 6f; baseDamage = 20; fireOn = 10; cdBase = 180; cdRange = 120; aimOffset = 16f; kb = 7f; break;
                case 633:
                    projId = 880; speed = 24f; baseDamage = 15; fireOn = 1; cdBase = 15; cdRange = 10; aimOffset = 0f; kb = 7f;
                    if (ctx.BestiaryGirlLycantrope) { projId = 929; baseDamage = (int)(baseDamage * 1.5f); }
                    break;
                case 550: projId = 669; speed = 6f; baseDamage = 24; fireOn = 10; cdBase = 120; cdRange = 60; aimOffset = 16f; kb = 9f; break;
                case 588: projId = 721; speed = 8f; baseDamage = 15; fireOn = 5; cdBase = 20; cdRange = 10; aimOffset = 16f; kb = 9f; break;
                case 208: projId = 588; speed = 6f; baseDamage = 30; fireOn = 10; cdBase = 60; cdRange = 120; aimOffset = 16f; kb = 6f; break;
                case 17: projId = 48; speed = 9f; baseDamage = 12; fireOn = 10; cdBase = 60; cdRange = 60; aimOffset = 16f; kb = 1.5f; break;
                case 369: projId = 520; speed = 12f; baseDamage = 10; fireOn = 10; cdBase = 0; cdRange = 1; aimOffset = 16f; kb = 3f; break;
                case 453: projId = 21; speed = 14f; baseDamage = 14; fireOn = 10; cdBase = 0; cdRange = 1; aimOffset = 16f; kb = 3f; break;
                case 107: projId = 24; speed = 5f; baseDamage = 15; fireOn = 10; cdBase = 60; cdRange = 60; aimOffset = 16f; kb = 1f; break;
                case 124: projId = 582; speed = 10f; baseDamage = 11; fireOn = 1; cdBase = 30; cdRange = 30; aimOffset = 0f; kb = 3.5f; break;
                case 18: projId = 583; speed = 8f; baseDamage = 8; fireOn = 1; cdBase = 15; cdRange = 10; aimOffset = 10f; kb = 2f; break;
                case 142: projId = 589; speed = 7f; baseDamage = 22; fireOn = 1; cdBase = 10; cdRange = 1; aimOffset = 10f; kb = 2f; break;
            }
            int damage = TownAttackDamage(baseDamage, ctx);
            int spriteDir = state.Direction == 0 ? 1 : state.Direction;
            int num15 = ctx.ThreatDirection;
            int targetSlot = num15 == 1 && spriteDir == 1 ? ctx.ThreatRightSlot :
                (num15 == -1 && spriteDir == -1 ? ctx.ThreatLeftSlot : -1);
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            state.LocalAi3 += 1f;
            if (state.LocalAi3 == fireOn && projId != 0)
            {
                float vx = spriteDir, vy = -1f;
                if (targetSlot != -1)
                {
                    GetThreatCenter(ctx, targetSlot, out float cx, out float cy,
                        out float _, out float _);
                    float dx = cx - state.PositionXPx;
                    float dy = cy - state.PositionYPx;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float range = profile.DangerDetectRange > 0f
                        ? profile.DangerDetectRange : 200f;
                    float aimY = cy - aimOffset *
                        Math.Clamp(dist / range, 0f, 1f);
                    float adx = cx - state.PositionXPx;
                    float ady = aimY - state.PositionYPx;
                    float alen = MathF.Sqrt(adx * adx + ady * ady);
                    if (alen > 0.00001f)
                    {
                        vx = adx / alen;
                        vy = ady / alen;
                    }
                    if (float.IsNaN(vx) || float.IsNaN(vy) ||
                        MathF.Sign(vx) != spriteDir)
                    {
                        vx = spriteDir;
                        vy = -1f;
                    }
                }
                state.AttackProjectileSpawnRequested = true;
                state.AttackProjectileId = projId;
                state.AttackProjectileDamage = damage;
                state.AttackProjectileKnockback = kb;
                state.AttackProjectileVelocityXPx = vx * speed;
                state.AttackProjectileVelocityYPx = vy * speed;
                state.AttackProjectileCount = 1;
                state.AttackProjectileTimeLeftTicks =
                    profile.NpcId == 588 || profile.NpcId == 107 ? 480 : 0;
                if (profile.NpcId == 142)
                    state.AttackProjectileExtraAi1 = nextInt(0, 5);
                // Spawn origin is reported by AttackProjectile fields implicit:
                state.AttackTargetCenterXPx = state.PositionXPx + spriteDir * 16f;
                state.AttackTargetCenterYPx = state.PositionYPx - 2f;
            }
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = state.LocalAi2 == 8f && threatNearby ? 8f : 0f;
                state.Ai1 = cdBase + SafeNext(nextInt, cdRange);
                state.Ai2 = 0f;
                float mid = cdBase / 2 + SafeNext(nextInt, cdRange);
                state.LocalAi1 = mid;
                state.LocalAi3 = mid;
            }
        }
        else if (state.Ai0 == 12f)
        {
            if (profile.AttackTime == state.Ai1)
                state.LocalAi3 = 0f;
            int projId = 0, baseDamage = 0, cdBase = 0, cdRange = 0;
            float speed = 0f, kb = 0f, jitter = 0f, aimOffsetY = 0f;
            int num54 = 1;
            bool flag28 = false;
            switch (profile.NpcId)
            {
                case 19:
                    projId = 14; speed = 13f; baseDamage = 24; cdBase = 14; cdRange = 4; kb = 3f; jitter = 0.5f;
                    if (ctx.HardMode)
                    {
                        baseDamage = 15;
                        if (state.LocalAi3 > num54) { num54 = 10; flag28 = true; }
                        if (state.LocalAi3 > num54) { num54 = 20; flag28 = true; }
                        if (state.LocalAi3 > num54) { num54 = 30; flag28 = true; }
                    }
                    break;
                case 227:
                    projId = 587; speed = 10f; baseDamage = 8; cdBase = 10; cdRange = 1; kb = 1.75f; jitter = 0.5f;
                    if (state.LocalAi3 > num54) { num54 = 12; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 24; flag28 = true; }
                    if (ctx.HardMode) baseDamage += 2;
                    break;
                case 368:
                    projId = 14; speed = 13f; baseDamage = 24; cdBase = 12; cdRange = 5; kb = 2f; jitter = 0.2f;
                    if (ctx.HardMode) { baseDamage = 30; projId = 357; }
                    break;
                case 22:
                    speed = 10f; baseDamage = 12; kb = 2.75f; jitter = 0.7f; aimOffsetY = 4f;
                    if (ctx.HardMode) { projId = 2; cdBase = 15; cdRange = 10; baseDamage += 6; }
                    else { projId = 1; cdBase = 30; cdRange = 20; }
                    break;
                case 228:
                    projId = 267; speed = 14f; baseDamage = 20; cdBase = 10; cdRange = 1; kb = 3f; jitter = 0.4f; aimOffsetY = 6f;
                    break;
                case 178:
                    projId = 242; speed = 13f; baseDamage = ctx.HardMode ? 15 : 11; cdBase = 10; cdRange = 1; kb = 2f; jitter = 0.3f;
                    if (state.LocalAi3 > num54) { num54 = 8; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 16; flag28 = true; }
                    break;
                case 229:
                    projId = 14; speed = 14f; baseDamage = 24; cdBase = 10; cdRange = 1; kb = 2f; jitter = 0.7f;
                    if (state.LocalAi3 > num54) { num54 = 16; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 24; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 32; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 40; flag28 = true; }
                    if (state.LocalAi3 > num54) { num54 = 48; flag28 = true; }
                    break;
                case 209:
                    {
                        int pick = nextInt(0, 3);
                        if (pick == 0)
                        {
                            projId = 135; speed = 12f; baseDamage = 30; cdBase = 30; cdRange = 10; kb = 7f; jitter = 0.2f;
                        }
                        else if (pick == 1)
                        {
                            projId = 133; speed = 10f; baseDamage = 25; cdBase = 10; cdRange = 1; kb = 6f; jitter = 0.2f;
                        }
                        else
                        {
                            projId = 134; speed = 13f; baseDamage = 20; cdBase = 20; cdRange = 10; kb = 4f; jitter = 0.1f;
                        }
                        break;
                    }
            }
            int spriteDir = state.Direction == 0 ? 1 : state.Direction;
            int num15 = ctx.ThreatDirection;
            int targetSlot = num15 == 1 && spriteDir == 1 ? ctx.ThreatRightSlot :
                (num15 == -1 && spriteDir == -1 ? ctx.ThreatLeftSlot : -1);
            if (profile.NpcId == 229 && state.LocalAi3 == 0f &&
                targetSlot != -1)
            {
                GetThreatCenter(ctx, targetSlot, out float cx, out float cy,
                    out float _, out float _);
                float dx = cx - state.PositionXPx;
                float dy = cy - state.PositionYPx;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (profile.PrettySafe != -1f && dist < profile.PrettySafe)
                {
                    jitter = 0.1f; projId = 162; baseDamage = 50; kb = 10f; speed = 24f;
                }
            }
            int damage = TownAttackDamage(baseDamage, ctx);
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            state.LocalAi3 += 1f;
            if (state.LocalAi3 == num54 && projId != 0)
            {
                float vx = spriteDir, vy = 0f;
                if (targetSlot != -1)
                {
                    GetThreatCenter(ctx, targetSlot, out float cx, out float cy,
                        out float _, out float _);
                    float dx = cx - state.PositionXPx;
                    float dy = (cy - aimOffsetY) - state.PositionYPx;
                    float len = MathF.Sqrt(dx * dx + dy * dy);
                    if (len > 0.00001f)
                    {
                        vx = dx / len; vy = dy / len;
                    }
                    if (float.IsNaN(vx) || float.IsNaN(vy) ||
                        MathF.Sign(vx) != spriteDir)
                    {
                        vx = spriteDir; vy = 0f;
                    }
                    if (state.LocalAi3 == num54 && flag28)
                    {
                        float tdx = cx - state.PositionXPx;
                        float tdy = cy - state.PositionYPx;
                        float tlen = MathF.Sqrt(tdx * tdx + tdy * tdy);
                        if (tlen > 0.00001f)
                        {
                            float ny = tdy / tlen;
                            if (ny <= 0.5f && ny >= -0.5f) state.Ai2 = ny;
                        }
                    }
                }
                state.AttackProjectileSpawnRequested = true;
                state.AttackProjectileId = projId;
                state.AttackProjectileDamage = damage;
                state.AttackProjectileKnockback = kb;
                state.AttackProjectileVelocityXPx = vx * speed;
                state.AttackProjectileVelocityYPx = vy * speed;
                state.AttackProjectileRandomSpreadPx = jitter;
                state.AttackProjectileCount = 1;
                if (profile.NpcId == 227)
                {
                    int r = nextInt(0, 12);
                    state.AttackProjectileExtraAi1 = r / 6f;
                }
                state.AttackTargetCenterXPx = state.PositionXPx + spriteDir * 16f;
                state.AttackTargetCenterYPx = state.PositionYPx - 2f;
            }
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = state.LocalAi2 == 8f && threatNearby ? 8f : 0f;
                state.Ai1 = cdBase + SafeNext(nextInt, cdRange);
                state.Ai2 = 0f;
                float mid = cdBase / 2 + SafeNext(nextInt, cdRange);
                state.LocalAi1 = mid;
                state.LocalAi3 = mid;
            }
        }
        else if (state.Ai0 == 14f)
        {
            if (profile.AttackTime == state.Ai1)
                state.LocalAi3 = 0f;
            int projId = 0, baseDamage = 0, num64 = 0, cdBase = 0, cdRange = 0;
            float speed = 0f, kb = 0f, aimTier = 0f, jitter = 0f;
            switch (profile.NpcId)
            {
                case 54: projId = 585; speed = 10f; baseDamage = 16; num64 = 30; cdBase = 20; cdRange = 15; kb = 2f; jitter = 1f; break;
                case 108: projId = 15; speed = 6f; baseDamage = 18; num64 = 15; cdBase = 15; cdRange = 5; kb = 3f; aimTier = 20f; break;
                case 160: projId = 590; baseDamage = 40; num64 = 15; while (state.LocalAi3 > num64) num64 += 15; cdBase = 10; cdRange = 1; kb = 3f; break;
                case 663: projId = 950; baseDamage = ctx.HardMode ? 20 : 15; num64 = 15; while (state.LocalAi3 > num64) num64 += 10; cdBase = 0; cdRange = 0; kb = 3f; break;
                case 20: projId = 586; baseDamage = 0; num64 = 24; cdBase = 10; cdRange = 1; kb = 3f; break;
            }
            int damage = TownAttackDamage(baseDamage, ctx);
            int spriteDir = state.Direction == 0 ? 1 : state.Direction;
            int num15 = ctx.ThreatDirection;
            int targetSlot = num15 == 1 && spriteDir == 1 ? ctx.ThreatRightSlot :
                (num15 == -1 && spriteDir == -1 ? ctx.ThreatLeftSlot : -1);
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            state.LocalAi3 += 1f;
            if (state.LocalAi3 == num64 && projId != 0)
            {
                if (profile.NpcId == 160 || profile.NpcId == 663)
                {
                    if (targetSlot != -1)
                    {
                        GetThreatCenter(ctx, targetSlot,
                            out float cx, out float cy,
                            out float cw, out float ch);
                        state.AttackProjectileSpawnRequested = true;
                        state.AttackProjectileId = projId;
                        state.AttackProjectileDamage = damage;
                        state.AttackProjectileKnockback = kb;
                        state.AttackProjectileCount = 1;
                        state.AttackProjectileSpawnAtTarget = true;
                        state.AttackTargetCenterXPx = cx;
                        state.AttackTargetCenterYPx = cy;
                        state.AttackTargetWidthPx = cw;
                        state.AttackTargetHeightPx = ch;
                        state.AttackTargetRandomScale =
                            profile.NpcId == 160 ? 5f : 1f;
                        state.AttackTargetRetries =
                            profile.NpcId == 160 ? 10 : 5;
                    }
                }
                else if (profile.NpcId == 20)
                {
                    state.AttackProjectileSpawnRequested = true;
                    state.AttackProjectileId = 586;
                    state.AttackProjectileDamage = damage;
                    state.AttackProjectileKnockback = kb;
                    state.AttackProjectileCount = 1;
                    state.AttackTargetCenterXPx = state.PositionXPx + spriteDir * 16f;
                    state.AttackTargetCenterYPx = state.PositionYPx - 2f;
                }
                else
                {
                    float vx = spriteDir, vy = 0f;
                    if (targetSlot != -1)
                    {
                        GetThreatCenter(ctx, targetSlot,
                            out float cx, out float cy,
                            out float _, out float _);
                        float dx = cx - state.PositionXPx;
                        float dy = cy - state.PositionYPx;
                        float dist = MathF.Sqrt(dx * dx + dy * dy);
                        float range = profile.DangerDetectRange > 0f
                            ? profile.DangerDetectRange : 200f;
                        float aimY = cy - aimTier *
                            Math.Clamp(dist / range, 0f, 1f);
                        float adx = cx - state.PositionXPx;
                        float ady = aimY - state.PositionYPx;
                        float len = MathF.Sqrt(adx * adx + ady * ady);
                        if (len > 0.00001f)
                        {
                            vx = adx / len; vy = ady / len;
                        }
                        if (float.IsNaN(vx) || float.IsNaN(vy) ||
                            MathF.Sign(vx) != spriteDir)
                        {
                            vx = spriteDir; vy = 0f;
                        }
                    }
                    state.AttackProjectileSpawnRequested = true;
                    state.AttackProjectileId = projId;
                    state.AttackProjectileDamage = damage;
                    state.AttackProjectileKnockback = kb;
                    state.AttackProjectileVelocityXPx = vx * speed;
                    state.AttackProjectileVelocityYPx = vy * speed;
                    state.AttackProjectileRandomSpreadPx = jitter;
                    state.AttackProjectileCount = 1;
                    if (profile.NpcId == 108)
                    {
                        int r = nextInt(0, 7);
                        state.AttackProjectileCount = r < 4 ? 1 : (r < 6 ? 2 : 3);
                        state.AttackProjectileRandomSpreadPx = 0f;
                        state.AttackProjectileSpreadPx = 3.4f;
                    }
                    state.AttackTargetCenterXPx = state.PositionXPx + spriteDir * 16f;
                    state.AttackTargetCenterYPx = state.PositionYPx - 2f;
                }
            }
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = state.LocalAi2 == 8f && threatNearby ? 8f : 0f;
                state.Ai1 = cdBase + SafeNext(nextInt, cdRange);
                state.Ai2 = 0f;
                float mid = cdBase / 2 + SafeNext(nextInt, cdRange);
                state.LocalAi1 = mid;
                state.LocalAi3 = mid;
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
        else if (state.Ai0 == 15f)
        {
            // AI_007 melee attack state 15 (NPC.cs 46523-46636).
            int baseDamage = 10;
            int cooldownBase = 15;
            int cooldownMax = 8;
            float knockback = 3f;
            switch (profile.NpcId)
            {
                case 207:
                    baseDamage = 11;
                    cooldownBase = 12;
                    cooldownMax = 6;
                    knockback = 4.25f;
                    break;
                case 441:
                    baseDamage = 9;
                    cooldownBase = 9;
                    cooldownMax = 3;
                    knockback = 3.5f;
                    if (ctx.GivenNameIsAndrew)
                    {
                        baseDamage *= 2;
                        knockback *= 2f;
                    }
                    break;
                case 353:
                    baseDamage = 10;
                    cooldownBase = 15;
                    cooldownMax = 8;
                    knockback = 5f;
                    break;
            }
            float damageScale = ctx.CombatDamageScale > 0f
                ? ctx.CombatDamageScale : 1f;
            float difficulty = ctx.TownNpcDifficultyMultiplier > 0f
                ? ctx.TownNpcDifficultyMultiplier : 1f;
            state.AttackDamage = (int)(baseDamage * damageScale * difficulty);
            state.AttackKnockback = knockback;
            state.AttackDirection = state.Direction == 0
                ? 1 : state.Direction;
            if (profile.AttackTime == state.Ai1)
                state.LocalAi3 = 0f;
            state.VelocityXPx *= StationaryDamp;
            state.Ai1 -= 1f;
            ComputeSwingRect(profile, state,
                out state.AttackSwingRectXPx, out state.AttackSwingRectYPx,
                out state.AttackSwingRectWidthPx,
                out state.AttackSwingRectHeightPx);
            state.AttackSwingActive = true;

            if (state.Ai1 <= 0f)
            {
                int threatDir = ctx.ThreatDirection == 0
                    ? 1 : ctx.ThreatDirection;
                bool flag29 = false;
                if (threatNearby)
                {
                    if (!ctx.ThreatAwayPathClear || state.LocalAi2 == 8f)
                        flag29 = true;
                    if (flag29)
                    {
                        int num88 = threatDir == 1
                            ? ctx.ThreatRightSlot : ctx.ThreatLeftSlot;
                        int num89 = threatDir == 1
                            ? ctx.ThreatLeftSlot : ctx.ThreatRightSlot;
                        bool reach88 = threatDir == 1
                            ? ctx.ThreatRightReachable
                            : ctx.ThreatLeftReachable;
                        bool reach89 = threatDir == 1
                            ? ctx.ThreatLeftReachable
                            : ctx.ThreatRightReachable;
                        if (num88 != -1 && !reach88)
                            num88 = (num89 == -1 || !reach89) ? -1 : num89;
                        if (num88 != -1)
                        {
                            state.Ai0 = 15f;
                            state.Ai1 = profile.AttackTime;
                            state.Ai2 = 0f;
                            state.LocalAi3 = 0f;
                            bool targetLeft = num88 == ctx.ThreatLeftSlot &&
                                ctx.ThreatLeftSlot != ctx.ThreatRightSlot;
                            state.Direction = targetLeft ? -1 : 1;
                            state.SpriteDirection = state.Direction;
                        }
                        else
                        {
                            flag29 = false;
                        }
                    }
                }
                if (!flag29)
                {
                    state.Ai0 = state.LocalAi2 == 8f && threatNearby
                        ? 8f : 0f;
                    state.Ai1 = cooldownBase + nextInt(0, cooldownMax);
                    state.Ai2 = 0f;
                    float mid = cooldownBase / 2 +
                        nextInt(0, cooldownMax);
                    state.LocalAi1 = mid;
                    state.LocalAi3 = mid;
                }
            }
        }

        // ---- AI_007 town social branches (NPC.cs 46700-46910) ----
        if (ctx.SocialEnabled && profile.IsTownNpc &&
            (!ctx.Talking || threatNearby))
        {
            bool flag30 = state.Ai0 < 2f && !threatNearby && !state.Wet;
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
                bool emotePartnerAvailable =
                    ctx.NearbyTownPartnerNonPetAvailable ||
                    (ctx.NearbyTownPartnerAvailable &&
                     !ctx.NearbyTownPartnerIsPet);
                if (emotePartnerAvailable)
                {
                    int emoteSlot = ctx.NearbyTownPartnerNonPetAvailable
                        ? ctx.NearbyTownPartnerNonPetSlot
                        : ctx.NearbyTownPartnerSlot;
                    int emoteDir = ctx.NearbyTownPartnerNonPetAvailable
                        ? ctx.NearbyTownPartnerNonPetDirection
                        : ctx.NearbyTownPartnerDirection;
                    state.Ai0 = 16f;
                    state.Ai1 = num101;
                    state.Ai2 = emoteSlot;
                    state.LocalAi2 = nextInt(0, 4);
                    state.LocalAi3 = nextInt(0, 3 - (int)state.LocalAi2);
                    state.Direction = emoteDir;
                    state.SocialPartnerSignalRequested = true;
                    state.SocialPartnerSlot = emoteSlot;
                    state.SocialPartnerSignalAi0 = 17;
                    state.SocialPartnerTimer = num101;
                    state.SocialPartnerDirection = -emoteDir;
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
            else if (flag30 && state.Ai0 == 1f &&
                state.VelocityYPx == 0f && ctx.InteractableAheadClear &&
                nextInt(0, 600) == 0)
            {
                if (ctx.InteractableAheadAvailable)
                {
                    state.Ai0 = 9f;
                    state.Ai1 = 40f + nextInt(0, 90);
                    state.VelocityXPx = 0f;
                    state.VelocityYPx = 0f;
                    state.LocalAi3 = 0f;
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

            // Attack trigger (NPC.cs 46910-46998): AttackType 0 -> state 10,
            // 1 -> state 12, 2 -> state 14, 3 -> state 15.
            bool flag31 = (state.Ai0 < 2f || state.Ai0 == 8f) &&
                threatNearby && !ctx.ThreatStinky;
            if (state.LocalAi1 > 0f)
                flag31 = false;
            float chanceScale = ctx.CombatAttackChanceScale > 0f
                ? ctx.CombatAttackChanceScale : 2f;
            int num122 = (int)(profile.AttackAverageChance * chanceScale);
            if (num122 < 1) num122 = 1;
            if (flag31 && state.VelocityYPx == 0f &&
                profile.AttackAverageChance > 0 &&
                profile.AttackType >= 0 && profile.AttackType <= 3 &&
                nextInt(0, num122) == 0)
            {
                int threatDir = ctx.ThreatDirection;
                int first = threatDir == 1
                    ? ctx.ThreatRightSlot : ctx.ThreatLeftSlot;
                int second = threatDir == 1
                    ? ctx.ThreatLeftSlot : ctx.ThreatRightSlot;
                bool firstReach = threatDir == 1
                    ? ctx.ThreatRightReachable
                    : ctx.ThreatLeftReachable;
                bool secondReach = threatDir == 1
                    ? ctx.ThreatLeftReachable
                    : ctx.ThreatRightReachable;
                if (first != -1 && !firstReach)
                    first = (second == -1 || !secondReach) ? -1 : second;
                if (profile.AttackType == 2 && first == -1 &&
                    profile.NpcId == 20)
                {
                    state.LocalAi2 = state.Ai0;
                    state.Ai0 = 14f;
                    state.Ai1 = profile.AttackTime;
                    state.Ai2 = 0f;
                    state.LocalAi3 = 0f;
                }
                else if (first != -1)
                {
                    bool targetLeft = first == ctx.ThreatLeftSlot &&
                        ctx.ThreatLeftSlot != ctx.ThreatRightSlot;
                    int targetDir = targetLeft ? -1 : 1;
                    if (profile.AttackType == 0)
                    {
                        bool enter = true;
                        if (profile.NpcId == 633)
                        {
                            GetThreatCenter(ctx, first,
                                out float cx, out float cy,
                                out float _, out float _);
                            float dx = cx - state.PositionXPx;
                            float dy = cy - state.PositionYPx;
                            enter = MathF.Sqrt(dx * dx + dy * dy) <= 50f;
                        }
                        if (enter)
                        {
                            state.LocalAi2 = state.Ai0;
                            state.Ai0 = 10f;
                            state.Ai1 = profile.AttackTime;
                            state.Ai2 = 0f;
                            state.LocalAi3 = 0f;
                            state.Direction = targetDir;
                            state.SpriteDirection = state.Direction;
                        }
                    }
                    else if (profile.AttackType == 1)
                    {
                        GetThreatCenter(ctx, first,
                            out float cx, out float cy,
                            out float _, out float _);
                        float dx = cx - state.PositionXPx;
                        float dy = cy - state.PositionYPx;
                        float len = MathF.Sqrt(dx * dx + dy * dy);
                        float ny = len > 0.00001f ? dy / len : 0f;
                        if (ny <= 0.5f && ny >= -0.5f)
                        {
                            state.LocalAi2 = state.Ai0;
                            state.Ai0 = 12f;
                            state.Ai1 = profile.AttackTime;
                            state.Ai2 = ny;
                            state.LocalAi3 = 0f;
                            state.Direction = targetDir;
                            state.SpriteDirection = state.Direction;
                        }
                    }
                    else if (profile.AttackType == 2)
                    {
                        state.LocalAi2 = state.Ai0;
                        state.Ai0 = 14f;
                        state.Ai1 = profile.AttackTime;
                        state.Ai2 = 0f;
                        state.LocalAi3 = 0f;
                        state.Direction = targetDir;
                        state.SpriteDirection = state.Direction;
                    }
                    else
                    {
                        state.LocalAi2 = state.Ai0;
                        state.Ai0 = 15f;
                        state.Ai1 = profile.AttackTime;
                        state.Ai2 = 0f;
                        state.LocalAi3 = 0f;
                        state.Direction = targetDir;
                        state.SpriteDirection = state.Direction;
                    }
                }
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
