using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_003_Fighters generic ground-melee core (Terraria 1.4.6.2
/// NPC.cs 48288-50855) for basic zombies, skeletons, armored skeletons/vikings
/// and mummies:
/// - At night or underground TargetClosest points toward the player; on the
///   surface during daytime, discouraged enemies skip targeting, raise
///   EncourageDespawn(10), seep ai[0], and flip facing every 2 stationary
///   grounded ticks. The same idle flip runs whenever ai[3] >= 60.
///   NPC 77 (ArmoredSkeleton), 78-80/630 (mummies), 254/255 (mushroom
///   zombies), and 31/294-296 (Angry Bones family) are exempt from daytime
///   discouragement, matching DespawnEncouragement_AIStyle3_Fighters_NotDiscouraged.
/// - Speed families: zombies 1 px/tick (+ Bald .95, Pincushion 1.1, Slimed
///   .9, Swamp 1.2, Twiggy .8, Female .87, Raincoat 1.05, Maggot .8, Moss .85),
///   skeleton branch 1.5 (Headache 1.1, Misassembled .9, Pantless 1.2,
///   ZombieMushroom 254 and SporeSkeleton 635), generic undead 1, armored 2,
///   dungeon armored bones 1.25-3.25 (NPC 269-280 table), BloodZombie 489
///   distance-scaled max speed ((2.5-d) Classic / (3.0-d) Expert, *0.8),
///   Werewolf 104 speed 2 + lunge, Crimson/Corrupt critters 47/168/464/470
///   speed 1.5 + lunge + flag8=false + day exemption, and mummies
///   1/accel .05 (2/.1 below half life, Dark/Blood x1.5, drag .7).
///   Non-mummy accel .07; over-speed on floor multiplies horizontal velocity
///   by .8.
/// - ai[3] stuck counter: increment when not moved, >= 60, or moving opposite
///   facing; decrement while moving fast; reset above 600, on justHit, or on
///   player hitbox overlap.
/// - Grounded door push (flag8 true): ai[2] 60 ticks, ai[1] +5, opens at 10.
///   flag25 types (most zombies/skeletons) reset ai[1] on non-BloodMoon /
///   non-GoodWorld pushes unless the 1/60 Graveyard roll or unbreakable-wall
///   player condition skips the reset. Armed zombies (430-436, 591) and
///   Crawdads (494/495) have flag8=false, never push doors and reuse ai[2]
///   as a melee swipe timer.
/// - Armed zombie swipe: grounded at night or below world surface, target
///   center distance < 50 px (42 px for Crawdad/Crawdad2) with line of sight
///   -> ai[2]=1 and velocity *0.7; active ticks use 1.5x contact damage,
///   ai[3]=1, velocity *0.9 (zero below 0.1), ai[2]++ and end at 20 ticks,
///   airborne, or daytime above surface.
/// - One-block step-up <= 16.1 px (3 voxel headroom), obstacle jumps 6/7/8
///   px/tick, rest hop 5 when starting the tick at zero speed with ai[3] ==
///   1, ledge jump 8 with horizontal *1.5 when directionY < 0, Expert
///   elevated-player jump 7.9 within 6 tiles, and the vanilla lunge group
///   (ArmoredSkeleton 77 + Angry Bones 31/294-296) horizontal x2 capped at 3
///   plus 4 px/tick upward jump.
/// - Gravity 0.3 px/tick^2 capped at 10 px/tick after AI like NPC.Update.
/// 2D X maps to the 3D horizontal heading; voxel probes replace tile AABBs.
/// Lateral 3D knockback is not in vanilla's 1D ground axis, so it is damped by
/// the same ground drag instead of being dropped immediately.
/// </summary>
public partial class Enemy
{
    public struct Ai003FighterProfile
    {
        public bool Valid;
        public bool IsMummy;
        public bool DarkMummy;
        public bool CanLunge;
        public bool DayDiscouragedImmune;
        public bool HasSwipeAttack;
        public bool HasBloodZombieSpeed;
        public bool HasFritzLeap;
        public bool HasBoneLeeLeap;
        public bool HasMushiJump;
        public bool HasPsychoStealth;
        public bool HasNailheadVolley;
        public bool HasZombieMerman;
        public bool HasCreatureFromTheDeep;
        public bool HasThePossessed;
        public bool HasEyezor;
        public bool HasIceGolem;
        public bool HasGraniteGolem;
        public bool HasClown;
        public bool HasCrab;
        public bool HasSwampThing;
        public bool HasFrankenstein;
        public bool HasFaceMonster;
        public bool HasLihzahrd;
        public bool HasLihzahrdCrawler;
        public bool HasChaosElemental;
        public bool HasMedusa;
        public bool HasButcher;
        public bool HasVampire;
        public bool HasGnome;
        public bool HasRockGolem;
        public bool DoorPushAllowed; // vanilla flag8
        public bool DoorNeedsBloodMoon; // vanilla flag25 reset gate
        public bool BreaksDoorOnOpen; // GoblinPeon 26 kills the door instead of opening
        public float DoorProgressPerPush; // 5 normally, 6 for GoblinThief 27
        public bool GoblinArmyDayExempt; // NotDiscouraged during invasionType 1
        public float BaseMaxSpeedPx;
        public float AccelPx;
        public float Drag;
        public float SwipeRangePx;
        public float LungeRangeXPx;
        public float LungeRangeYPx;
    }

    public struct Ai003FighterState
    {
        public float Ai0; // idle direction flip timer
        public float Ai1; // door break/open progress (goal 10)
        public float Ai2; // door push timer (60 ticks) / armed swipe timer (20)
        public float Ai3; // stuck counter (armed swipe forces 1 while active)
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading;    // normalized horizontal XZ
        public int FacingSign;
        public bool DespawnEncouraged;
        public bool JumpedThisTick;
        public bool DoorInteractRequested;
        public bool DoorBreakRequested; // Butcher 460 flag29 forced door break
        public bool LungeThisTick;
        public bool SwipeActive;
        public float Alpha; // Psycho 466 visual alpha 0 opaque .. 200 hidden .. 255 invisible
        public float LocalAi3; // Nailhead 463 nail volley cooldown
        public bool ShotTriggered; // Nailhead volley requested this tick
        public bool ClownBombTriggered;
        public bool ClownTeethTriggered;
        public Vector3 ClownBombVelocityPx;
        public bool SwampAmbushHolding;
        public bool WasWet; // ZombieMerman 586 was swimming last tick
        public bool TransformationTriggered; // Lihzahrd 198 -> LihzahrdCrawler 199
        public bool ChaosTeleportRequested;
        public bool MedusaGazeApplied;
        public int MedusaGazeDurationTicks;
        public bool VampireBatTransformTriggered;
        public bool GnomePetrifyTriggered;
        public bool RockGolemProjectileTriggered;
    }

    public struct Ai003FighterContext
    {
        public Vector3 TargetHeading;
        public bool TargetValid;
        public bool Discouraged;
        public bool DayAboveSurface;
        public bool OnFloor;
        public bool MovedHorizontally;
        public bool JustHit;
        public bool PlayerOverlap;
        public bool AheadFootSolid;
        public bool AheadTorsoBlocked;
        public bool AheadHeadBlocked;
        public bool AheadAboveHeadBlocked;
        public bool TinyStepOffset;
        public bool StepUpPossible;
        public bool LedgeAheadNoFloor;
        public bool TargetAtOrAboveBottom;
        public bool ExpertJumpAvailable;
        public float HorizontalDistanceToTargetPx;
        public float VerticalCenterDeltaPx;
        public float TargetCenterDistancePx;
        public bool SwipeTimeAndDepthAllowed;
        public bool SwipeTargetHasLineOfSight;
        public bool DoorAhead;
        public bool DoorLocked;
        public bool BloodMoon;
        public bool GoodWorld;
        public bool DoorGraveyardSkipReset;
        public bool InsideUnbreakableWalls;
        public bool ExpertMode;
        public bool MushiJumpAvailable;
        public bool NailheadHitRollSuccess;
        public bool Wet;
        public bool WetTargetCanHit;
        public bool NearWall;
        public bool DashLineOfSight;
        public bool AttackLineOfSight;
        public bool TargetFrozen;
        public int AttackRoll;
        public int AttackJustHitReduction;
        public bool HasChatteringTeethBomb;
        public int ClownAttackRoll;
        public int ClownVelocityRollX;
        public int ClownVelocityRollY;
        public int SwampAmbushStartRoll;
        public float SwampAmbushDuration;
        public float ZombieMermanJumpUpPx;
        public float LifeFraction;
        public bool MedusaLowLife;
        public bool MedusaGazeLineOfSight;
        public bool PlayerFacingMedusa;
        public bool TargetHasStoned;
        public bool TargetCreativeGodMode;
        public bool RemixWorld;
        public bool GnomeShouldTurnToStone;
        public bool GnomeGroundSolid;
        public bool GnomeFurnitureFits;
        public bool GnomeObstacleCeilingBlocked;
    }

    public const float Ai003FighterPixel = 0.03125f;
    public const float Ai003FighterGravityPx = 0.3f;
    public const float Ai003FighterMaxFallPx = 10f;
    public const float Ai003FighterStepLimitPx = 16.1f;
    public const float Ai003FighterStuckThresholdTicks = 60f;
    public const float Ai003FighterStuckMaxTicks = 600f;
    public const float Ai003FighterNonMummyAccelPx = 0.07f;
    public const float Ai003FighterMummyAccelPx = 0.05f;
    public const float Ai003FighterMummyLowLifeAccelPx = 0.1f;
    public const float Ai003FighterDoorPushTicks = 60f;
    public const float Ai003FighterDoorProgressPerPush = 5f;
    public const float Ai003FighterDoorProgressUnbreakableWalls = 6f;
    public const float Ai003FighterDoorOpenProgress = 10f;
    public const float Ai003FighterSwipeRangePx = 50f;
    public const float Ai003FighterSwipeStartSlow = 0.7f;
    public const float Ai003FighterSwipeDecay = 0.9f;
    public const float Ai003FighterSwipeMinSpeedPx = 0.1f;
    public const float Ai003FighterSwipeTicks = 20f;
    public const float Ai003FighterSwipeDamageMultiplier = 1.5f;
    public const float Ai003FighterJumpTinyStepPx = 5f;
    public const float Ai003FighterJumpOneBlockPx = 6f;
    public const float Ai003FighterJumpTwoBlockPx = 7f;
    public const float Ai003FighterJumpThreeBlockPx = 8f;
    public const float Ai003FighterJumpExpertPx = 7.9f;
    public const float Ai003FighterJumpLedgePx = 8f;
    public const float Ai003FighterJumpRestPx = 5f;
    public const float Ai003FighterLungeJumpPx = 4f;
    public const float Ai003FighterLungeMaxSpeedPx = 3f;
    public const float Ai003FighterLedgeSpeedMultiplier = 1.5f;
    public const float Ai003FighterExpertHorizontalLimitPx = 60f;
    public const float Ai003FighterExpertVerticalLimitPx = 96f;
    public const float Ai003FighterLungeHorizontalLimitPx = 100f;
    public const float Ai003FighterLungeVerticalLimitPx = 50f;
    public const float Ai003FighterFritzLeapRangePx = 150f;
    public const float Ai003FighterFritzLeapMinSpeedPx = 3f;
    public const float Ai003FighterFritzLeapSpeedMultiplier = 1.75f;
    public const float Ai003FighterFritzLeapMaxSpeedPx = 7f;
    public const float Ai003FighterFritzLeapBaseUpPx = 4.5f;
    public const float Ai003FighterBoneLeeLeapRangeXPx = 150f;
    public const float Ai003FighterBoneLeeLeapSpeedPx = 8f;
    public const float Ai003FighterBoneLeeLeapUpPx = 4f;
    public const float Ai003FighterBoneLeeAirSpeedBoost = 1.2f;
    public const float Ai003FighterBoneLeeAirUpBoost = 1.1f;
    public const float Ai003FighterPsychoAlphaHidden = 200f;
    public const float Ai003FighterPsychoAlphaStep = 12f; // int 200 / 16
    public const float Ai003FighterPsychoTriggerDistancePx = 170f;
    public const float Ai003FighterPsychoEmergeTicks = 16f;
    public const float Ai003FighterPsychoReversalThresholdPx = 2f;
    public const float Ai003FighterPsychoReversalDrag = 0.9f;
    public const float Ai003FighterMushiJumpPx = 7f;
    public const float Ai003FighterMushiJumpTargetAbovePx = 50f;
    public const float Ai003FighterMushiAirAwayDrag = 0.95f;
    public const float Ai003FighterMushiAirSteerPx = 0.1f;
    public const float Ai003FighterMushiAirMaxTowardPx = 5f;
    public const float Ai003FighterNailheadCooldownTicks = 30f;
    public const int Ai003FighterNailheadVolleyMin = 3;
    public const int Ai003FighterNailheadVolleyMax = 5;
    public const float Ai003FighterNailheadSpeedMinPx = 8f;
    public const float Ai003FighterNailheadSpeedMaxPx = 12f;
    public const float Ai003FighterNailheadOriginUpPx = 15.5f;
    public const float Ai003FighterNailheadGravityPx = 0.15f;
    public const float Ai003FighterNailheadDragPerTick = 0.98f;
    public const float Ai003FighterNailheadGravityStartTicks = 50f;
    public const float Ai003FighterNailheadLifeTicks = 180f;
    public const float Ai003FighterNailheadLifeSeconds = 3f;
    public const float Ai003FighterZombieMermanAlphaStart = 255f;
    public const float Ai003FighterZombieMermanAlphaStep = 15f;
    public const float Ai003FighterZombieMermanSpawnUpPx = 6f;
    public const float Ai003FighterZombieMermanExitMultiplier = 2f;
    public const float Ai003FighterZombieMermanExitCapPx = 15f;
    public const float Ai003FighterZombieMermanSwimMinSpeedPx = 5f;
    public const float Ai003FighterZombieMermanSwimMaxSpeedPx = 20f;
    public const float Ai003FighterZombieMermanSwimVerticalScalePx = 40f;
    public const float Ai003FighterZombieMermanBaseSpeedPx = 1.5f;
    public const float Ai003FighterZombieMermanMissingLifeSpeedPx = 3.5f;
    public const float Ai003FighterZombieMermanReversalThresholdPx = 1f;
    public const float Ai003FighterZombieMermanReversalDrag = 0.9f;
    public const float Ai003FighterCreatureDeepExitMultiplier = 2f;
    public const float Ai003FighterCreatureDeepExitCapPx = 10f;
    public const float Ai003FighterCreatureDeepSwimSpeedPx = 5f;
    public const float Ai003FighterCreatureDeepLosWeight = 19f;
    public const float Ai003FighterCreatureDeepLosDivisor = 20f;
    public const float Ai003FighterCreatureDeepKnockbackResist = 0.4f;
    public const float Ai003FighterThePossessedMaxSpeedPx = 3.25f;
    public const float Ai003FighterThePossessedWallJumpUpPx = 4.6f;
    public const float Ai003FighterThePossessedWallJumpBoost = 1.3f;
    public const float Ai003FighterThePossessedDashBaseSpeedPx = 4.5f;
    public const float Ai003FighterThePossessedDashDistanceDivisorPx = 300f;
    public const float Ai003FighterThePossessedKnockbackResist = 0.45f;
    public const float Ai003FighterEyezorBaseSpeedPx = 1f;
    public const float Ai003FighterEyezorMissingLifeSpeedPx = 2f;
    public const float Ai003FighterEyezorBaseAccelPx = 0.08f;
    public const float Ai003FighterEyezorMissingLifeAccelPx = 0.2f;
    public const float Ai003FighterEyezorOverSpeedDrag = 0.7f;
    public const float Ai003FighterEyezorFiringHalfWidthPx = 910f;
    public const float Ai003FighterEyezorFiringHalfHeightPx = 550f;
    public const int Ai003FighterEyezorRollMin = 60;
    public const int Ai003FighterEyezorRollMax = 1799;
    public const float Ai003FighterEyezorBaseCooldownTicks = 15f;
    public const int Ai003FighterEyezorProjectileId = 83;
    public const int Ai003FighterEyezorProjectileDamage = 30;
    public const float Ai003FighterEyezorProjectileSpeedPx = 15f;
    public const int Ai003FighterEyezorProjectileExtraUpdates = 2;
    public const int Ai003FighterEyezorProjectileLifeTicks = 600;
    public const float Ai003FighterEyezorProjectileRadius = 0.34f;
    public const float Ai003FighterIceGolemBaseSpeedPx = 1f;
    public const float Ai003FighterIceGolemMissingLifeSpeedPx = 1.5f;
    public const float Ai003FighterIceGolemBaseAccelPx = 0.07f;
    public const float Ai003FighterIceGolemMissingLifeAccelPx = 0.15f;
    public const float Ai003FighterIceGolemOverSpeedDrag = 0.7f;
    public const int Ai003FighterIceGolemRollMin = 30;
    public const int Ai003FighterIceGolemRollMax = 899;
    public const float Ai003FighterIceGolemBaseCooldownTicks = 30f;
    public const int Ai003FighterIceGolemProjectileDamage = 32;
    public const float Ai003FighterIceGolemProjectileSpeedPx = 15f;
    public const int Ai003FighterIceGolemProjectileExtraUpdates = 1;
    public const int Ai003FighterIceGolemProjectileLifeTicks = 600;
    public const float Ai003FighterIceGolemProjectileRadius = 0.2f;
    public const float Ai003FighterIceGolemChilledTicks = 2700f;
    public const float Ai003FighterIceGolemFrozenTicks = 60f;
    public const float Ai003FighterGraniteGolemChargeMax = 300f;
    public const float Ai003FighterGraniteGolemStoneTicks = 120f;
    public const float Ai003FighterGraniteGolemStoneDrag = 0.9f;
    public const float Ai003FighterGraniteGolemStoneMinHorizontalPx = 0.001f;
    public const float Ai003FighterGraniteGolemStoneFallBonus = 10f;
    public const float Ai003FighterGraniteGolemStoneFallThresholdPx = 1f;
    public const float Ai003FighterGraniteGolemStoneExitKickPx = 0.3f;
    public const float Ai003FighterGraniteGolemJustHitCharge = 15f;
    public const float Ai003FighterGraniteGolemBaseSpeedPx = 1.5f;
    public const float Ai003FighterClownBaseSpeedPx = 2f;
    public const float Ai003FighterClownAccelPx = 0.04f;
    public const float Ai003FighterClownOverSpeedDrag = 0.8f;
    public const float Ai003FighterClownAttackTicks = 60f;
    public const float Ai003FighterClownSpitBackPx = 24f;
    public const float Ai003FighterClownSpitUpPx = 35f;
    public const float Ai003FighterClownFiringHalfWidthPx = 910f;
    public const float Ai003FighterClownFiringHalfHeightPx = 550f;
    public const int Ai003FighterClownProjectileDamage = 80;
    public const int Ai003FighterClownHappyBombFuseTicks = 300;
    public const int Ai003FighterClownProjectileId = 75;
    public const float Ai003FighterClownTeethPenaltyTicks = -120f;
    public const float Ai003FighterCrabMaxSpeedPx = 0.5f;
    public const float Ai003FighterCrabAccelPx = 0.03f;
    public const float Ai003FighterCrabDrag = 0.7f;
    public const float Ai003FighterSwampThingMaxSpeedPx = 3f;
    public const float Ai003FighterSwampThingReversalDrag = 0.99f;
    public const int Ai003FighterSwampThingAmbushRollMax = 239;
    public const float Ai003FighterSwampThingAmbushDecay = 0.9f;
    public const float Ai003FighterSwampThingAmbushStopThresholdPx = 0.1f;
    public const float Ai003FighterSwampThingAmbushExitSpeedPx = 0.1f;
    public const float Ai003FighterFrankensteinBaseSpeedPx = 2f;
    public const float Ai003FighterFaceMonsterBaseSpeedPx = 1.5f;
    public const float Ai003FighterLihzahrdBaseSpeedPx = 1.5f;
    public const float Ai003FighterLihzahrdTransformLifeThreshold = 0.55f;
    public const float Ai003FighterLihzahrdCrawlerMaxSpeedPx = 4f;
    public const float Ai003FighterLihzahrdCrawlerAccelPx = 0.1f;
    public const float Ai003FighterLihzahrdCrawlerDrag = 0.8f;
    public const float Ai003FighterLihzahrdCrawlerReversalDrag = 0.8f;
    public const float Ai003FighterChaosElementalMaxSpeedPx = 3f;
    public const float Ai003FighterChaosElementalReversalDrag = 0.99f;
    public const float Ai003FighterChaosElementalStuckThresholdTicks = 180f;
    public const float Ai003FighterChaosElementalJumpBoost = 1.1f;
    public const float Ai003FighterChaosElementalTeleportReset = -120f;
    public const int Ai003FighterChaosElementalTeleportSearchRadiusTiles = 20;
    public const int Ai003FighterChaosElementalTeleportTelefragTiles = 9;
    public const int Ai003FighterChaosElementalTeleportAttempts = 100;
    public const float Ai003FighterMedusaBaseSpeedPx = 1.5f;
    public const float Ai003FighterMedusaMissingLifeSpeedPx = 2f;
    public const int Ai003FighterMedusaFailCooldownTicks = 180;
    public const int Ai003FighterMedusaFinishCooldownTicks = 300;
    public const int Ai003FighterMedusaChargeTicks = 180;
    public const int Ai003FighterMedusaStonedBaseTicks = 60;
    public const int Ai003FighterMedusaWarningTicks = 20;
    public const int Ai003FighterMedusaLowLifeFailCooldownTicks = 120;
    public const int Ai003FighterMedusaLowLifeFinishCooldownTicks = 240;
    public const int Ai003FighterMedusaLowLifeChargeTicks = 240;
    public const int Ai003FighterMedusaLowLifeStonedBaseTicks = 90;
    public const float Ai003FighterMedusaTriggerRangePx = 900f;
    public const float Ai003FighterMedusaGazeRangePx = 700f;
    public const float Ai003FighterMedusaCloseRangePx = 30f;
    public const float Ai003FighterMedusaConeCosine = 0.70710678f;
    public const float Ai003FighterMedusaGazeUpperOffsetPx = 16f;
    public const float Ai003FighterMedusaGazeLowerOffsetPx = 8f;
    // Vampire 159 AI_003 speed block (NPC.cs 48610-48634) and bat revert.
    public const float Ai003FighterVampireMaxSpeedPx = 6f;
    public const float Ai003FighterVampireAccelPx = 0.07f;
    public const float Ai003FighterVampireGroundDrag = 0.8f;
    public const float Ai003FighterVampireCounterDrag = 0.95f;
    public const float Ai003FighterVampireReversalDrag = 0.99f;
    public const float Ai003FighterVampireTransformDistancePx = 300f;
    // Gnome 624 AI_003 specifics (NPC.cs 47275-47323, 48543-48558, 49236, 50672-50680).
    public const float Ai003FighterGnomeMaxSpeedPx = 2.5f;
    public const float Ai003FighterGnomeNoLosDistancePx = 500f;
    public const float Ai003FighterGnomeNoLosDrag = 0.95f;
    public const float Ai003FighterGnomeNoLosStopPx = 0.1f;
    public const float Ai003FighterGnomePlayerResetUpPx = 128f;
    public const float Ai003FighterGnomeJumpPx = 8f;
    public const float Ai003FighterGnomeRedirectSpeedPx = 3f;
    public const int Ai003FighterGnomeCeilingCheckUpVoxels = 8;
    // Goblin family AI_003 speeds and Thief door bonus (NPC.cs 48711-48743, 50604-50608).
    public const float Ai003FighterGoblinPeonMaxSpeedPx = 1.5f;
    public const float Ai003FighterGoblinThiefMaxSpeedPx = 2f;
    public const float Ai003FighterGoblinWarriorMaxSpeedPx = 1f;
    public const float Ai003FighterGoblinScoutMaxSpeedPx = 1.5f;
    public const float Ai003FighterGoblinThiefDoorProgressPerPush = 6f;
    // Rock Golem 631 AI_003 special state machine (NPC.cs 47667-47723; Projectile 909).
    public const float Ai003FighterRockGolemMaxSpeedPx = 0.9f;
    public const float Ai003FighterRockGolemTriggerDistancePx = 320f;
    public const float Ai003FighterRockGolemEnterSpeedPx = 0.01f;
    public const float Ai003FighterRockGolemChargeMax = 100f;
    public const float Ai003FighterRockGolemChargeDrag = 0.9f;
    public const float Ai003FighterRockGolemChargeStopPx = 0.001f;
    public const float Ai003FighterRockGolemAerialResetPx = 1f;
    public const float Ai003FighterRockGolemShotCharge = 84f; // 100 - 32/2
    public const float Ai003FighterRockGolemResumeCharge = 68f; // 100 - 32
    public const float Ai003FighterRockGolemProjectileSpeedPx = 8f;
    public const float Ai003FighterRockGolemProjectileJitterPx = 0.8f;
    public const int Ai003FighterRockGolemProjectileDamage = 20;
    public const int Ai003FighterRockGolemProjectileId = 909;
    public const int Ai003FighterRockGolemBoulderDamage = 70;
    public const float Ai003FighterRockGolemBoulderKnockback = 10f;
    public const int Ai003FighterRockGolemBoulderId = 99;

    private static readonly Vector3I[] Ai003WallNormals =
    [
        new(1, 0, 0),
        new(-1, 0, 0),
        new(0, 1, 0),
        new(0, -1, 0),
        new(0, 0, 1),
        new(0, 0, -1),
    ];
    public const float Ai003FighterButcherBaseSpeedPx = 3f;
    public const float Ai003FighterButcherMissingLifeSpeedPx = 3f;
    public const float Ai003FighterButcherBaseAccelPx = 0.1f;
    public const float Ai003FighterButcherAccelDecay = 0.8f;
    public const float Ai003FighterButcherAccelThresholdStartPx = 2f;
    public const float Ai003FighterButcherAccelThresholdStepPx = 0.5f;
    public const int Ai003FighterButcherAccelThresholdCount = 8;
    public const float Ai003FighterButcherReversalDrag = 0.93f;
    public const float Ai003FighterButcherOverSpeedDrag = 0.7f;
    public const float Ai003FighterButcherAirHorizontalBoost = 1.3f;
    public const float Ai003FighterButcherAirVerticalBoost = 1.1f;
    public const float Ai003FighterButcherKnockbackResist = 0.25f;
    public const float Ai003FighterButcherKnockbackAirThresholdPx = 0.3f;

    private bool _ai003FighterActive;
    private Ai003FighterProfile _ai003FighterProfile;
    private Ai003FighterState _ai003FighterState;
    private float _ai003FighterTickAccumulator;
    private bool _ai003FighterJustHit;
    private bool _ai003FighterHasLastPos;
    private Vector3 _ai003FighterLastPos;
    private Vector3 _ai003FighterDisplayVelocity;
    private int _ai003FighterBaseContactDamage;
    private int _ai003FighterNailheadShotsFired;
    private int _ai003FighterNailheadLastShotDamage;
    private int _ai003FighterNailheadLastVolleyCount;
    private int _ai003FighterEyezorShotsFired;
    private int _ai003FighterEyezorLastShotDamage;
    private Vector3 _ai003FighterEyezorLastShotVelocityPx;
    private int _ai003FighterIceGolemShotsFired;
    private int _ai003FighterIceGolemLastShotDamage;
    private Vector3 _ai003FighterIceGolemLastShotVelocityPx;
    private int _ai003FighterClownBombsThrown;
    private int _ai003FighterClownTeethSpawned;
    private int _ai003FighterJumps;
    private int _ai003FighterStepUps;
    private int _ai003FighterDoorInteractions;
    private int _ai003FighterLunges;
    private int _ai003FighterLihzahrdTransforms;
    private int _ai003FighterChaosTeleports;
    private int _ai003FighterVampireBatTransforms;
    private bool _ai003FighterGnomePetrified;
    private int _ai003FighterRockGolemShotsFired;
    private int _ai003FighterRockGolemLastShotDamage;
    private Vector3 _ai003FighterRockGolemLastShotVelocityPx;
    private int _ai003FighterRockGolemBouldersSpawned;

    public bool IsAi003Fighter => _ai003FighterActive;
    public Ai003FighterProfile Ai003Profile => _ai003FighterProfile;
    public Ai003FighterState Ai003State => _ai003FighterState;
    public float Ai003BaseMaxSpeedPx => _ai003FighterProfile.BaseMaxSpeedPx;
    public bool Ai003DayDiscouragedImmune => _ai003FighterProfile.DayDiscouragedImmune;
    public bool Ai003HasSwipeAttack => _ai003FighterProfile.HasSwipeAttack;
    public float Ai003SwipeRangePx => _ai003FighterProfile.SwipeRangePx;
    public bool Ai003DoorPushAllowed => _ai003FighterProfile.DoorPushAllowed;
    public bool Ai003DoorNeedsBloodMoon => _ai003FighterProfile.DoorNeedsBloodMoon;
    public bool Ai003SwipeActive => _ai003FighterState.SwipeActive;
    public float Ai003Alpha => _ai003FighterState.Alpha;
    public float Ai003VisualOpacity =>
        1f - Mathf.Clamp(_ai003FighterState.Alpha, 0f, 255f) / 255f;
    public bool Ai003HasMushiJump => _ai003FighterProfile.HasMushiJump;
    public bool Ai003HasPsychoStealth => _ai003FighterProfile.HasPsychoStealth;
    public bool Ai003HasNailheadVolley => _ai003FighterProfile.HasNailheadVolley;
    public bool Ai003HasZombieMerman => _ai003FighterProfile.HasZombieMerman;
    public bool Ai003HasCreatureFromTheDeep => _ai003FighterProfile.HasCreatureFromTheDeep;
    public bool Ai003HasThePossessed => _ai003FighterProfile.HasThePossessed;
    public bool Ai003DashActive => _ai003FighterProfile.HasThePossessed && _ai003FighterState.Ai2 == 1f;
    public bool Ai003HasEyezor => _ai003FighterProfile.HasEyezor;
    public int Ai003EyezorShotsFired => _ai003FighterEyezorShotsFired;
    public int Ai003EyezorLastShotDamage => _ai003FighterEyezorLastShotDamage;
    public Vector3 Ai003EyezorLastShotVelocityPx => _ai003FighterEyezorLastShotVelocityPx;
    public int Ai003AttackRollOverride { get; set; } = -1;
    public bool Ai003HasIceGolem => _ai003FighterProfile.HasIceGolem;
    public bool Ai003HasGraniteGolem => _ai003FighterProfile.HasGraniteGolem;
    public bool Ai003HasClown => _ai003FighterProfile.HasClown;
    public bool Ai003HasCrab => _ai003FighterProfile.HasCrab;
    public bool Ai003HasSwampThing => _ai003FighterProfile.HasSwampThing;
    public bool Ai003HasFrankenstein => _ai003FighterProfile.HasFrankenstein;
    public bool Ai003HasFaceMonster => _ai003FighterProfile.HasFaceMonster;
    public bool Ai003HasLihzahrd => _ai003FighterProfile.HasLihzahrd;
    public bool Ai003HasLihzahrdCrawler => _ai003FighterProfile.HasLihzahrdCrawler;
    public bool Ai003HasChaosElemental => _ai003FighterProfile.HasChaosElemental;
    public bool Ai003HasMedusa => _ai003FighterProfile.HasMedusa;
    public bool Ai003HasVampire => _ai003FighterProfile.HasVampire;
    public bool Ai003HasGnome => _ai003FighterProfile.HasGnome;
    public bool Ai003HasRockGolem => _ai003FighterProfile.HasRockGolem;
    public bool Ai003GnomePetrified => _ai003FighterGnomePetrified;
    public int Ai003RockGolemShotsFired => _ai003FighterRockGolemShotsFired;
    public int Ai003RockGolemLastShotDamage => _ai003FighterRockGolemLastShotDamage;
    public Vector3 Ai003RockGolemLastShotVelocityPx =>
        _ai003FighterRockGolemLastShotVelocityPx;
    public int Ai003RockGolemBouldersSpawned =>
        _ai003FighterRockGolemBouldersSpawned;
    public bool RockGolemGoodWorldSpawnOverrideForTest { get; set; }
    public void SetRockGolemGoodWorldSpawnOverrideForTest(bool enabled) =>
        RockGolemGoodWorldSpawnOverrideForTest = enabled;
    public bool Ai003BreaksDoorOnOpen => _ai003FighterProfile.BreaksDoorOnOpen;
    public float Ai003DoorProgressPerPush => _ai003FighterProfile.DoorProgressPerPush;
    public bool Ai003GoblinArmyDayExempt => _ai003FighterProfile.GoblinArmyDayExempt;
    public int Ai003LihzahrdTransforms => _ai003FighterLihzahrdTransforms;
    public int Ai003ChaosTeleports => _ai003FighterChaosTeleports;
    public int Ai003VampireBatTransforms => _ai003FighterVampireBatTransforms;
    public bool Ai003MedusaGazeApplied => _ai003FighterState.MedusaGazeApplied;
    public int Ai003MedusaLastGazeDurationTicks =>
        _ai003FighterState.MedusaGazeDurationTicks;
    public Vector3I Ai003ChaosTeleportFloorCellOverride { get; set; } =
        new(int.MinValue, 0, 0);
    public int Ai003SwampAmbushRollOverride { get; set; } = -1;
    public int Ai003ClownBombsThrown => _ai003FighterClownBombsThrown;
    public int Ai003ClownTeethSpawned => _ai003FighterClownTeethSpawned;
    public int Ai003ClownAttackRollOverride { get; set; } = -1;
    public int Ai003IceGolemShotsFired => _ai003FighterIceGolemShotsFired;
    public int Ai003IceGolemLastShotDamage => _ai003FighterIceGolemLastShotDamage;
    public Vector3 Ai003IceGolemLastShotVelocityPx => _ai003FighterIceGolemLastShotVelocityPx;
    public bool Ai003HasButcher => _ai003FighterProfile.HasButcher;
    public bool Ai003WasWet => _ai003FighterState.WasWet;
    public bool Ai003DoorBreakRequested => _ai003FighterState.DoorBreakRequested;
    public int Ai003NailheadShotsFired => _ai003FighterNailheadShotsFired;
    public int Ai003NailheadLastShotDamage => _ai003FighterNailheadLastShotDamage;
    public int Ai003NailheadLastVolleyCount => _ai003FighterNailheadLastVolleyCount;
    public int Ai003NailheadRollOverride { get; set; } = -1;
    public int Ai003BaseContactDamage => _ai003FighterBaseContactDamage;
    public Vector3 Ai003VelocityPx => _ai003FighterState.VelocityPx;
    public Vector3 Ai003Heading => _ai003FighterState.Heading;
    public float Ai003Ai0 => _ai003FighterState.Ai0;
    public float Ai003Ai1 => _ai003FighterState.Ai1;
    public float Ai003Ai2 => _ai003FighterState.Ai2;
    public float Ai003Ai3 => _ai003FighterState.Ai3;
    public bool Ai003DespawnEncouraged => _ai003FighterState.DespawnEncouraged;
    public int Ai003Jumps => _ai003FighterJumps;
    public int Ai003StepUps => _ai003FighterStepUps;
    public int Ai003DoorInteractions => _ai003FighterDoorInteractions;
    public int Ai003Lunges => _ai003FighterLunges;

    public static Ai003FighterProfile ResolveAi003FighterProfile(string typeId)
    {
        static Ai003FighterProfile P(float maxSpeed, bool mummy = false,
            bool darkMummy = false, bool canLunge = false, bool dayImmune = false,
            bool swipe = false, float swipeRange = Ai003FighterSwipeRangePx,
            bool doorPushAllowed = true, bool bloodZombieSpeed = false,
            float accel = Ai003FighterNonMummyAccelPx, float drag = 0.8f,
            bool fritzLeap = false, bool boneLeeLeap = false,
            bool mushiJump = false, bool psychoStealth = false,
            bool nailheadVolley = false, bool zombieMerman = false,
            bool creatureFromTheDeep = false, bool thePossessed = false,
            bool eyezor = false, bool iceGolem = false, bool graniteGolem = false,
            bool clown = false, bool crab = false, bool swampThing = false,
            bool frankenstein = false, bool faceMonster = false,
            bool lihzahrd = false, bool lihzahrdCrawler = false,
            bool chaosElemental = false, bool medusa = false,
            bool butcher = false, bool vampire = false, bool gnome = false,
            bool rockGolem = false,
            bool breaksDoorOnOpen = false,
            float doorProgressPerPush = Ai003FighterDoorProgressPerPush,
            bool goblinArmyDayExempt = false,
            float lungeRangeX = Ai003FighterLungeHorizontalLimitPx,
            float lungeRangeY = Ai003FighterLungeVerticalLimitPx) =>
            new()
            {
                Valid = true,
                IsMummy = mummy,
                DarkMummy = darkMummy,
                CanLunge = canLunge,
                DayDiscouragedImmune = dayImmune,
                HasSwipeAttack = swipe,
                HasBloodZombieSpeed = bloodZombieSpeed,
                HasFritzLeap = fritzLeap,
                HasBoneLeeLeap = boneLeeLeap,
                HasMushiJump = mushiJump,
                HasPsychoStealth = psychoStealth,
                HasNailheadVolley = nailheadVolley,
                HasZombieMerman = zombieMerman,
                HasCreatureFromTheDeep = creatureFromTheDeep,
                HasThePossessed = thePossessed,
                HasEyezor = eyezor,
                HasIceGolem = iceGolem,
                HasGraniteGolem = graniteGolem,
                HasClown = clown,
                HasCrab = crab,
                HasSwampThing = swampThing,
                HasFrankenstein = frankenstein,
                HasFaceMonster = faceMonster,
                HasLihzahrd = lihzahrd,
                HasLihzahrdCrawler = lihzahrdCrawler,
                HasChaosElemental = chaosElemental,
                HasMedusa = medusa,
                HasButcher = butcher,
                HasVampire = vampire,
                HasGnome = gnome,
                HasRockGolem = rockGolem,
                BreaksDoorOnOpen = breaksDoorOnOpen,
                DoorProgressPerPush = doorProgressPerPush,
                GoblinArmyDayExempt = goblinArmyDayExempt,
                DoorPushAllowed = doorPushAllowed && !swipe,
                BaseMaxSpeedPx = maxSpeed,
                AccelPx = mummy ? Ai003FighterMummyAccelPx : accel,
                Drag = drag,
                SwipeRangePx = swipe ? swipeRange : 0f,
                LungeRangeXPx = lungeRangeX,
                LungeRangeYPx = lungeRangeY,
            };
        Ai003FighterProfile profile = typeId switch
        {
            // Zombie family (NPC.cs 49236-49300): base 1, acceleration 0.07.
            "Zombie" or "ZombieDoctor" or "ZombieSuperman" or "ZombiePixie" or
                "ZombieXmas" or "ZombieSweater" or "ZombieEskimo" or
                "TorchZombie" or "TheGroom" or "TheBride" => P(1f),
            // Blood Zombie 489: max speed scales with center distance
            // ((Classic 2.5 - clamp(distPx*0.0025,1.5)) or Expert (3.0 - ...)) *0.8.
            "BloodZombie" => P(2f, bloodZombieSpeed: true),
            "ZombieMushroomHat" => P(1f, dayImmune: true),
            "BaldZombie" => P(0.95f),
            "PincushionZombie" => P(1.1f),
            "SlimedZombie" => P(0.9f),
            "SwampZombie" => P(1.2f),
            "TwiggyZombie" => P(0.8f),
            "FemaleZombie" => P(0.87f),
            "ZombieRaincoat" => P(1.05f),
            "MaggotZombie" => P(0.8f),
            "MossZombie" => P(0.85f),

            // Armed zombies (NPC.cs 49190-49230): speed 1 branch with a melee
            // swipe timer in ai[2] and flag8=false (no generic door push).
            "ArmedZombie" or "ArmedZombieEskimo" or "ArmedZombiePincussion" or
                "ArmedZombieSlimed" or "ArmedZombieSwamp" or "ArmedZombieTwiggy" or
                "ArmedZombieCenx" or "ArmedTorchZombie" => P(1f, swipe: true),
            // Crawdads share the armed branch with the shorter 42 px range
            // and are also in the flag8=false list (no door push).
            "Crawdad" or "Crawdad2" => P(1f, swipe: true, swipeRange: 42f),

            // Skeleton family (NPC.cs 48742-48796): base 1.5.
            "Skeleton" or "UndeadViking" or "SporeSkeleton" => P(1.5f),
            "PossessedArmor" => P(1.5f),
            // SnowFlinx 185: skeleton speed 1.5, NotDiscouraged, generic door.
            "SnowFlinx" => P(1.5f, dayImmune: true),
            "ZombieMushroom" => P(1.5f, dayImmune: true),
            "HeadacheSkeleton" => P(1.1f),
            "MisassembledSkeleton" => P(0.9f),
            "PantlessSkeleton" => P(1.2f),

            // Angry Bones family (NPC 31 / 294-296): skeleton speed branch
            // with type overrides, NotDiscouraged exemption and the generic
            // lunge group. They are not in flag25, so doors accumulate normally.
            "AngryBones" => P(1.5f, canLunge: true, dayImmune: true),
            "AngryBonesBig" => P(2f, canLunge: true, dayImmune: true),
            "AngryBonesBigMuscle" => P(1.75f, canLunge: true, dayImmune: true),
            "AngryBonesBigHelmet" => P(1.25f, canLunge: true, dayImmune: true),

            // Werewolf 104: speed-2 branch + generic lunge group, normal door.
            "Werewolf" => P(2f, canLunge: true),
            // Nymph 196: speed 2 + standard lunge; flag25 door gating.
            "Nymph" => P(2f, canLunge: true),
            // BoneLee 287: speed 5, accel 0.2, drag 0.7, special 150px lunge
            // that sets speed 8 / up 4 then boosts horizontal x1.2 and up x1.1
            // every tick while rising.
            "BoneLee" => P(5f, canLunge: true, accel: 0.2f, drag: 0.7f,
                boneLeeLeap: true, lungeRangeX: Ai003FighterBoneLeeLeapRangeXPx),
            // Fritz 462: speed 4, grounded reversal drag 0.9, close-range
            // charger leap (x1.75 cap 7, up 4.5 + height bonuses).
            "Fritz" => P(4f, fritzLeap: true),

            // Nailhead 463: speed 0.75, flag8=true door, day discouraged;
            // justHit triggers a 3..5 Nail (Projectile 498) volley with 30-tick
            // localAI3 cooldown when Main.rand.Next(3)==0.
            "Nailhead" => P(0.75f, nailheadVolley: true),

            // ZombieMerman 586: speed 1.5..5.0 scaling with missing life,
            // wet swim steering, water-exit burst, special high jump, flag8 door.
            "ZombieMerman" => P(Ai003FighterZombieMermanBaseSpeedPx,
                zombieMerman: true),

            // Creature from the Deep 461: speed 2/.07/.8 with dry/wet two-form
            // swim steering (19/20 blend), cap-10 exit burst, flag8 door.
            "CreatureFromTheDeep" => P(2f, creatureFromTheDeep: true),

            // The Possessed 469: speed 3.25/.07/.8, flag8=false, wall-jump
            // bounce and no-gravity 3D center-seeking dash while near walls.
            "ThePossessed" => P(Ai003FighterThePossessedMaxSpeedPx,
                doorPushAllowed: false, thePossessed: true),

            // Eyezor 251: speed 1..3 and accel .08..0.28 scale with missing
            // life; flag8=false; fires Projectile 83 after a random cooldown.
            "Eyezor" => P(Ai003FighterEyezorBaseSpeedPx,
                doorPushAllowed: false, eyezor: true,
                accel: Ai003FighterEyezorBaseAccelPx,
                drag: Ai003FighterEyezorOverSpeedDrag),

            // Ice Golem 243: speed 1..2.5 and accel .07..0.22 scale with
            // missing life; flag8=false; fires FrostBeam Projectile 257.
            "IceGolem" => P(Ai003FighterIceGolemBaseSpeedPx,
                doorPushAllowed: false, iceGolem: true,
                accel: Ai003FighterIceGolemBaseAccelPx,
                drag: Ai003FighterIceGolemOverSpeedDrag),

            // Granite Golem 482: speed 1.5/.07/.8, flag8=false; ai[2] charges
            // to 300 then enters 120-tick invulnerable stone form (negative).
            "GraniteGolem" => P(Ai003FighterGraniteGolemBaseSpeedPx,
                doorPushAllowed: false, graniteGolem: true),

            // Clown 109: speed 2, accel .04, drag .8, flag8=false; timer ai[2]
            // throws HappyBomb 75 or spawns ChatteringTeethBomb 378 every >60 ticks.
            "Clown" => P(Ai003FighterClownBaseSpeedPx,
                doorPushAllowed: false, clown: true,
                accel: Ai003FighterClownAccelPx,
                drag: Ai003FighterClownOverSpeedDrag),

            // Crab 67: slow speed branch .5/.03/.7, flag8=false, NotDiscouraged
            // (day immune), excluded from the 2-tile-gap ledge jump (type != 67).
            "Crab" => P(Ai003FighterCrabMaxSpeedPx, dayImmune: true,
                doorPushAllowed: false, accel: Ai003FighterCrabAccelPx,
                drag: Ai003FighterCrabDrag, crab: true),

            // Swamp Thing 166: speed 3/.07/.8 with grounded reversal x.99;
            // flag8=false; random ambush wait state via ai[2] negative.
            "SwampThing" => P(Ai003FighterSwampThingMaxSpeedPx,
                doorPushAllowed: false, swampThing: true),

            // Frankenstein 162: Solar Eclipse speed-2 group (.07/.8), flag8
            // door, day discouraged; no lunge/swipe.
            "Frankenstein" => P(Ai003FighterFrankensteinBaseSpeedPx,
                frankenstein: true),

            // Face Monster 181: speed 1.5 group (.07/.8), flag8 door,
            // NotDiscouraged (day immune); Remix speed 3.75 tracked separately.
            "FaceMonster" => P(Ai003FighterFaceMonsterBaseSpeedPx,
                dayImmune: true, faceMonster: true),

            // Lihzahrd 198: NotDiscouraged day-immune speed 1.5/.07/.8 with
            // flag8 door; at life <= 55% transforms into LihzahrdCrawler 199.
            "Lihzahrd" => P(Ai003FighterLihzahrdBaseSpeedPx,
                dayImmune: true, lihzahrd: true),

            // Lihzahrd Crawler 199: speed 4/.1/.8, reversal x.8 at Y==0,
            // flag8=false, NotDiscouraged (day immune).
            "LihzahrdCrawler" => P(Ai003FighterLihzahrdCrawlerMaxSpeedPx,
                dayImmune: true, doorPushAllowed: false,
                accel: Ai003FighterLihzahrdCrawlerAccelPx,
                drag: Ai003FighterLihzahrdCrawlerDrag,
                lihzahrdCrawler: true),

            // Chaos Elemental 120: speed 3/.07/.8 with grounded reversal
            // x.99, flag8=false, NotDiscouraged, stuck threshold 180 ticks,
            // jump boost x1.1 and ai3>=180 teleport search near target.
            "ChaosElemental" => P(Ai003FighterChaosElementalMaxSpeedPx,
                dayImmune: true, doorPushAllowed: false,
                chaosElemental: true),

            // Medusa 480: speed 1.5 + missing life*2, .07/.8, flag8=false,
            // day discouraged, stare/charge state machine in ai[2]->Stoned 156.
            "Medusa" => P(Ai003FighterMedusaBaseSpeedPx,
                doorPushAllowed: false, medusa: true),

            // Vampire 159: AI_003 custom speed branch max 6, accel .07,
            // grounded counter .95, reversal .99, overspeed drag .8, flag8
            // door, day discouraged; reverts to VampireBat 158 beyond 300 px.
            "Vampire" => P(Ai003FighterVampireMaxSpeedPx, vampire: true,
                drag: Ai003FighterVampireGroundDrag),

            // Gnome 624: speed 2.5, accel .07, drag .8, flag8=false (no door),
            // day-discouraged but exempt from EncourageDespawn; turns to a
            // placed GardenGnome in wind/day or no-LOS stall/jump exceptions.
            "Gnome" => P(Ai003FighterGnomeMaxSpeedPx, doorPushAllowed: false,
                gnome: true),

            // Goblin family (NPC.cs 48711-48743, 49234, 50604-50645, 50825):
            // Peon 1.5 px/tick + breaks door at open threshold; Thief 2.0 +
            // +1 door progress per push; Warrior generic 1.0; Scout 1.5 and
            // day-immune. Peon/Thief/Warrior ignore daytime discouragement
            // while the Goblin Army invasion is active.
            "GoblinPeon" => P(Ai003FighterGoblinPeonMaxSpeedPx,
                breaksDoorOnOpen: true, goblinArmyDayExempt: true),
            "GoblinThief" => P(Ai003FighterGoblinThiefMaxSpeedPx,
                goblinArmyDayExempt: true,
                doorProgressPerPush:
                    Ai003FighterGoblinThiefDoorProgressPerPush),
            "GoblinWarrior" => P(Ai003FighterGoblinWarriorMaxSpeedPx,
                goblinArmyDayExempt: true),
            "GoblinScout" => P(Ai003FighterGoblinScoutMaxSpeedPx,
                dayImmune: true),

            // Rock Golem 631: 1.5-branch override 0.9 px/tick, accel .07,
            // drag .8, flag8=false; ai[2] 0..100 charge/rock state machine,
            // day-discouraged only while ai[2]==0, no EncourageDespawn.
            "RockGolem" => P(Ai003FighterRockGolemMaxSpeedPx,
                doorPushAllowed: false, rockGolem: true),

            // Butcher 460: max speed 3 + missing life * 3, accel ramps down
            // from 0.1 by x0.8 at each 2..5.5 px/tick threshold, overspeed
            // drag 0.7, rising boost x1.3/x1.1, forced door break (flag29).
            "Butcher" => P(Ai003FighterButcherBaseSpeedPx, butcher: true,
                accel: Ai003FighterButcherBaseAccelPx,
                drag: Ai003FighterButcherOverSpeedDrag),

            // Corrupt/Crimson Blood Moon critters (47/168/464/470): skeleton
            // speed 1.5 + lunge group, flag8=false no door push, NotDiscouraged.
            "CorruptBunny" or "CorruptPenguin" or "CrimsonBunny" or
                "CrimsonPenguin" => P(1.5f, canLunge: true, dayImmune: true,
                    doorPushAllowed: false),

            // Giant insect/plant-mimic ground fighters: skeleton branch 1.5
            // beetles, slow SeaSnail 0.5/.03/.7, AnomuraFungus 2, MushiLadybug 3
            // (with jump + air steering); all NotDiscouraged and flag8=false.
            "CochinealBeetle" or "CyanBeetle" or "LacBeetle" =>
                P(1.5f, dayImmune: true, doorPushAllowed: false),
            "SeaSnail" => P(0.5f, accel: 0.03f, drag: 0.7f, dayImmune: true,
                doorPushAllowed: false),
            "AnomuraFungus" => P(2f, dayImmune: true, doorPushAllowed: false),
            "MushiLadybug" => P(3f, dayImmune: true, doorPushAllowed: false,
                mushiJump: true),

            // Psycho 466: speed 3.75, flag8=false, stealth alpha/idle branch with
            // 16-tick fade-in ambush before normal AI runs.
            "Psycho" => P(3.75f, doorPushAllowed: false, psychoStealth: true),

            // Generic undead speed 1.
            "UndeadMiner" or "DoctorBones" or "SkeletonTopHat" or
                "SkeletonAstonaut" or "SkeletonAlien" => P(1f),

            // Armored speed 2; NPC 77 additionally lunges when close and is not
            // discouraged during daytime.
            "ArmoredSkeleton" => P(2f, canLunge: true, dayImmune: true),
            "ArmoredViking" => P(2f),

            // Dungeon armored bones (NPC.cs 48821-48870, types 269-280): max
            // speed table with generic accel 0.07, floor over-speed drag 0.8,
            // generic flag8 doors (not flag25), no lunge/swipe branch.
            "RustyArmoredBonesAxe" => P(2f),           // 269
            "RustyArmoredBonesFlail" => P(1f),         // 270
            "RustyArmoredBonesSword" => P(1.5f),       // 271
            "RustyArmoredBonesSwordNoArmor" => P(3f),  // 272
            "BlueArmoredBones" => P(1.25f),            // 273
            "BlueArmoredBonesMace" => P(3f),           // 274
            "BlueArmoredBonesNoPants" => P(3.25f),     // 275
            "BlueArmoredBonesSword" => P(2f),          // 276
            "HellArmoredBones" => P(2.75f),            // 277
            "HellArmoredBonesSpikeShield" => P(1.8f),  // 278
            "HellArmoredBonesMace" => P(1.3f),         // 279
            "HellArmoredBonesSword" => P(2.5f),        // 280

            // Mummies (NPC.cs 48936-48957): base 1 -> 2 below half life;
            // all mummies skip daytime discouragement.
            "Mummy" or "LightMummy" => P(1f, mummy: true, dayImmune: true),
            "DarkMummy" or "BloodMummy" =>
                P(1f, mummy: true, darkMummy: true, dayImmune: true),
            _ => default,
        };
        if (profile.Valid)
        {
            // Doors are allowed via the profile factory: armed types set
            // doorPushAllowed=false because they are in flag8=false.
            // Vanilla flag25 list (NPC.cs 50583) among this module's profiles.
            profile.DoorNeedsBloodMoon = typeId is
                "Zombie" or "MossZombie" or "TorchZombie" or "ZombieXmas" or
                "ZombieSweater" or "BaldZombie" or "ZombieEskimo" or
                "PincushionZombie" or "SlimedZombie" or "SwampZombie" or
                "TwiggyZombie" or "FemaleZombie" or "ZombieRaincoat" or
                "ZombieSuperman" or "ZombiePixie" or "ZombieDoctor" or
                "Skeleton" or "SkeletonAlien" or "SkeletonAstonaut" or
                "SkeletonTopHat" or "UndeadMiner" or "UndeadViking" or
                "ArmoredSkeleton" or "ArmoredViking" or "MisassembledSkeleton" or
                "PantlessSkeleton" or "HeadacheSkeleton" or "SporeSkeleton" or
                "Nymph";
        }
        return profile;
    }

    public static bool ShouldAi003LihzahrdTransform(float lifeFraction) =>
        lifeFraction > 0f &&
        lifeFraction <= Ai003FighterLihzahrdTransformLifeThreshold;

    public static int Ai003LihzahrdTransformedLife(
        int oldLife, int oldLifeMax, int newLifeMax)
    {
        if (oldLifeMax <= 0 || newLifeMax <= 0) return 1;
        int life = oldLife * newLifeMax / oldLifeMax;
        return life <= 0 ? 1 : life;
    }

    public static bool Ai003IsMedusaLowLife(int life, int lifeMax) =>
        lifeMax > 0 && life < lifeMax / 3;

    public static bool ShouldAi003GnomeTurnToStone(bool remixWorld,
        bool dayTime, bool remixDeepBand, bool inPlaceWithWind) =>
        remixWorld ? remixDeepBand : dayTime && inPlaceWithWind;

    private static bool Ai003PlayerFacesPosition(Player player, Vector3 position)
    {
        Vector3 toTarget = Horizontal3(position - player.GlobalPosition);
        Vector3 aim = Horizontal3(player.AimDirection);
        if (toTarget.LengthSquared() < 0.000001f ||
            aim.LengthSquared() < 0.000001f)
            return false;
        return toTarget.Normalized().Dot(aim.Normalized()) > 0.0001f;
    }

    private static void ApplyAi003MedusaEarlyGravity(
        ref Ai003FighterState state, bool onFloor)
    {
        if (onFloor)
        {
            state.VelocityPx.Y = 0f;
            return;
        }
        state.VelocityPx.Y -= Ai003FighterGravityPx;
        if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
            state.VelocityPx.Y = -Ai003FighterMaxFallPx;
    }

    private static float Ai003StuckThresholdTicks(Ai003FighterProfile profile) =>
        profile.HasChaosElemental
            ? Ai003FighterChaosElementalStuckThresholdTicks
            : Ai003FighterStuckThresholdTicks;

    private static Vector3 Horizontal3(Vector3 value) => new(value.X, 0f, value.Z);

    private static Vector3 Normalize3Heading(Vector3 value)
    {
        Vector3 horizontal = Horizontal3(value);
        return horizontal.LengthSquared() > 0.000001f
            ? horizontal.Normalized()
            : Vector3.Zero;
    }

    private static void SetAi003Heading(ref Ai003FighterState state, Vector3 heading)
    {
        Vector3 normalized = Normalize3Heading(heading);
        if (normalized.LengthSquared() < 0.000001f) return;
        state.Heading = normalized;
        if (Mathf.Abs(normalized.X) > 0.0001f)
            state.FacingSign = normalized.X < 0f ? -1 : 1;
    }

    private static void FlipAi003Heading(ref Ai003FighterState state)
    {
        Vector3 flipped = -Normalize3Heading(state.Heading);
        state.Heading = flipped.LengthSquared() > 0.000001f ? flipped : Vector3.Right;
        state.FacingSign = state.Heading.X < -0.0001f ? -1
            : state.Heading.X > 0.0001f ? 1 : -state.FacingSign;
        if (state.FacingSign == 0) state.FacingSign = 1;
        state.Ai0 = 0f;
    }

    /// <summary>One fixed 60 Hz AI_003 generic ground-melee tick (pure).</summary>
    public static Ai003FighterState StepAi003FighterState(
        Ai003FighterState state, Ai003FighterProfile profile, Ai003FighterContext ctx)
    {
        state.JumpedThisTick = false;
        state.DoorInteractRequested = false;
        state.DoorBreakRequested = false;
        state.LungeThisTick = false;
        state.DespawnEncouraged = false;
        state.SwipeActive = false;
        state.ShotTriggered = false;
        state.ClownBombTriggered = false;
        state.ClownTeethTriggered = false;
        state.ClownBombVelocityPx = Vector3.Zero;
        state.SwampAmbushHolding = false;
        state.TransformationTriggered = false;
        state.ChaosTeleportRequested = false;
        state.MedusaGazeApplied = false;
        state.MedusaGazeDurationTicks = 0;
        state.VampireBatTransformTriggered = false;
        state.GnomePetrifyTriggered = false;
        state.RockGolemProjectileTriggered = false;
        if (!profile.Valid) return state;

        if (profile.HasGnome && ctx.GnomeShouldTurnToStone &&
            ctx.GnomeGroundSolid && ctx.GnomeFurnitureFits)
        {
            // NPC.cs 47292-47323: turn into tile 567 GardenGnome and remove.
            state.GnomePetrifyTriggered = true;
            state.DespawnEncouraged = false;
            return state;
        }

        Vector3 targetHeading = Normalize3Heading(ctx.TargetHeading);
        bool justHit = ctx.JustHit;
        bool entryHorizontalRest =
            Horizontal3(state.VelocityPx).LengthSquared() < 0.000001f;
        bool chaosTeleportCleanup = false;
        if (profile.HasChaosElemental &&
            state.Ai3 == Ai003FighterChaosElementalTeleportReset)
        {
            // NPC.cs 48303-48325: after teleport, next AI clears velocity and
            // ai[3], then continues the normal AI_003 tick.
            state.VelocityPx = Vector3.Zero;
            state.Ai3 = 0f;
            chaosTeleportCleanup = true;
        }
        if (profile.HasLihzahrd && ShouldAi003LihzahrdTransform(ctx.LifeFraction))
        {
            // NPC.cs 48296-48297 / 67635-67691: type 198 at <=55% life calls
            // Transform(199), resetting ai[0..3], localAI and justHit/alpha;
            // velocity and facing are preserved and the same tick continues
            // with the LihzahrdCrawler 199 profile (4/.1/.8, flag8=false).
            state.TransformationTriggered = true;
            state.Ai0 = 0f;
            state.Ai1 = 0f;
            state.Ai2 = 0f;
            state.Ai3 = 0f;
            state.LocalAi3 = 0f;
            state.Alpha = 0f;
            justHit = false;
            profile = ResolveAi003FighterProfile("LihzahrdCrawler");
        }

        if (profile.HasMedusa)
        {
            // NPC.cs 47725-47890: ai[2] cooldown/charge state machine.
            // Trigger at 0 on facing-side target within 900px + center LOS,
            // then windup -(num23+num25) ticks and gaze -num23..-1; both
            // charge phases decay horizontal velocity x0.9 and early-return
            // (gravity remains). Gaze applies Stoned 156 for num24+(-ai2).
            int failCooldown = ctx.MedusaLowLife
                ? Ai003FighterMedusaLowLifeFailCooldownTicks
                : Ai003FighterMedusaFailCooldownTicks;
            int finishCooldown = ctx.MedusaLowLife
                ? Ai003FighterMedusaLowLifeFinishCooldownTicks
                : Ai003FighterMedusaFinishCooldownTicks;
            int chargeTicks = ctx.MedusaLowLife
                ? Ai003FighterMedusaLowLifeChargeTicks
                : Ai003FighterMedusaChargeTicks;
            int stonedBaseTicks = ctx.MedusaLowLife
                ? Ai003FighterMedusaLowLifeStonedBaseTicks
                : Ai003FighterMedusaStonedBaseTicks;
            if (state.Ai2 > 0f)
            {
                state.Ai2 -= 1f;
            }
            else if (state.Ai2 == 0f)
            {
                bool facingTarget =
                    state.Heading.LengthSquared() > 0.000001f &&
                    targetHeading.LengthSquared() > 0.000001f &&
                    state.Heading.Dot(targetHeading) > 0.0001f;
                if (ctx.TargetValid && facingTarget &&
                    state.VelocityPx.Y == 0f &&
                    ctx.TargetCenterDistancePx <
                        Ai003FighterMedusaTriggerRangePx &&
                    ctx.AttackLineOfSight)
                {
                    state.Ai2 = -chargeTicks -
                        Ai003FighterMedusaWarningTicks;
                }
            }
            else
            {
                bool interrupted = state.VelocityPx.Y < -2f ||
                    state.VelocityPx.Y > 4f || justHit;
                state.VelocityPx.X *= 0.9f;
                state.VelocityPx.Z *= 0.9f;
                if (state.Ai2 < -chargeTicks)
                {
                    // Windup phase (includes num25 warning ticks).
                    if (interrupted)
                        state.Ai2 = failCooldown;
                    else
                    {
                        state.Ai2 += 1f;
                        if (state.Ai2 == 0f)
                            state.Ai2 = finishCooldown;
                    }
                    ApplyAi003MedusaEarlyGravity(ref state, ctx.OnFloor);
                    return state;
                }
                else
                {
                    // Gaze phase -chargeTicks .. -1.
                    if (interrupted)
                        state.Ai2 = failCooldown;
                    else
                    {
                        state.Ai2 += 1f;
                        if (state.Ai2 == 0f)
                            state.Ai2 = finishCooldown;
                    }
                    if (ctx.TargetValid && !ctx.TargetHasStoned &&
                        state.Ai2 < 0f)
                    {
                        bool closeRange = ctx.TargetCenterDistancePx <
                            Ai003FighterMedusaCloseRangePx;
                        bool cone = ctx.TargetCenterDistancePx > 0.0001f &&
                            ctx.HorizontalDistanceToTargetPx >
                            ctx.TargetCenterDistancePx *
                                Ai003FighterMedusaConeCosine;
                        bool facingTarget =
                            state.Heading.LengthSquared() > 0.000001f &&
                            targetHeading.LengthSquared() > 0.000001f &&
                            state.Heading.Dot(targetHeading) > 0.0001f;
                        if (ctx.TargetCenterDistancePx <
                                Ai003FighterMedusaGazeRangePx &&
                            (closeRange || cone) && facingTarget &&
                            ctx.PlayerFacingMedusa &&
                            ctx.MedusaGazeLineOfSight &&
                            !ctx.TargetCreativeGodMode)
                        {
                            state.MedusaGazeApplied = true;
                            state.MedusaGazeDurationTicks =
                                stonedBaseTicks + (int)(-state.Ai2);
                        }
                    }
                    ApplyAi003MedusaEarlyGravity(ref state, ctx.OnFloor);
                    return state;
                }
            }
        }
        bool preserveVerticalThisTick = false;

        if (profile.HasPsychoStealth)
        {
            // Psycho 466 early block (NPC.cs 47326-47355) runs before stuck/motion.
            if (state.Ai2 == 0f)
            {
                state.Alpha = Ai003FighterPsychoAlphaHidden;
                if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                    SetAi003Heading(ref state, targetHeading);
                Vector3 hiddenHorizontal = Horizontal3(state.VelocityPx);
                bool movedOrFell = hiddenHorizontal.LengthSquared() > 0.000001f ||
                    state.VelocityPx.Y > 0f || state.VelocityPx.Y < -2f || justHit;
                if ((ctx.TargetValid &&
                        ctx.TargetCenterDistancePx < Ai003FighterPsychoTriggerDistancePx) ||
                    movedOrFell)
                    state.Ai2 = -Ai003FighterPsychoEmergeTicks;
                if (state.Heading.LengthSquared() < 0.000001f)
                    state.Heading = Vector3.Right;
                return state;
            }
            if (state.Ai2 < 0f)
            {
                state.Alpha = Mathf.Max(0f,
                    state.Alpha - Ai003FighterPsychoAlphaStep);
                state.Ai2 += 1f;
                if (state.Ai2 == 0f)
                {
                    state.Ai2 = 1f;
                    Vector3 emergeHeading = Normalize3Heading(state.Heading);
                    if (emergeHeading.LengthSquared() < 0.000001f)
                        emergeHeading = Vector3.Right;
                    Vector3 emergeVelocity = emergeHeading * 2f;
                    state.VelocityPx.X = emergeVelocity.X;
                    state.VelocityPx.Z = emergeVelocity.Z;
                }
                return state;
            }
            state.Alpha = 0f;
        }

        if (profile.HasSwampThing)
        {
            // Swamp Thing 166 (NPC.cs 47359-47386): 1/240 chance to enter an
            // ambush wait (ai[2]=Rand(-480,-60)); while negative it faces the
            // target, cancels on justHit or center line-of-sight, decays
            // horizontal velocity x0.9 (clamp 0 below 0.1), increments ai[2],
            // kicks to 0.1 along facing at 0, and early-returns (gravity stays).
            if (ctx.SwampAmbushStartRoll == 0)
                state.Ai2 = ctx.SwampAmbushDuration;
            if (state.Ai2 < 0f)
            {
                if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                    SetAi003Heading(ref state, targetHeading);
                if (justHit)
                    state.Ai2 = 0f;
                if (ctx.AttackLineOfSight)
                    state.Ai2 = 0f;
                if (state.Ai2 < 0f)
                {
                    Vector3 ambushHorizontal = Horizontal3(state.VelocityPx) *
                        Ai003FighterSwampThingAmbushDecay;
                    if (ambushHorizontal.Length() <
                        Ai003FighterSwampThingAmbushStopThresholdPx)
                        ambushHorizontal = Vector3.Zero;
                    state.VelocityPx.X = ambushHorizontal.X;
                    state.VelocityPx.Z = ambushHorizontal.Z;
                    state.Ai2 += 1f;
                    if (state.Ai2 == 0f)
                    {
                        Vector3 ambushExit = Normalize3Heading(state.Heading);
                        if (ambushExit.LengthSquared() < 0.000001f)
                            ambushExit = Vector3.Right;
                        state.VelocityPx.X = ambushExit.X *
                            Ai003FighterSwampThingAmbushExitSpeedPx;
                        state.VelocityPx.Z = ambushExit.Z *
                            Ai003FighterSwampThingAmbushExitSpeedPx;
                    }
                    if (!ctx.OnFloor)
                    {
                        state.VelocityPx.Y -= Ai003FighterGravityPx;
                        if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
                            state.VelocityPx.Y = -Ai003FighterMaxFallPx;
                    }
                    else
                    {
                        state.VelocityPx.Y = 0f;
                    }
                    state.DespawnEncouraged = false;
                    state.SwampAmbushHolding = true;
                    return state;
                }
            }
        }

        if (profile.HasZombieMerman || profile.HasCreatureFromTheDeep)
        {
            // ZombieMerman 586 (NPC.cs 47459-47580) and Creature from the Deep
            // 461 (NPC.cs 47387-47454) top blocks run before stuck/facing logic
            // and return early while wet.
            if (profile.HasZombieMerman)
            {
                if (state.Alpha == Ai003FighterZombieMermanAlphaStart)
                {
                    if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                        SetAi003Heading(ref state, targetHeading);
                    state.VelocityPx.Y = Ai003FighterZombieMermanSpawnUpPx;
                    state.JumpedThisTick = true;
                    preserveVerticalThisTick = true;
                }
                state.Alpha = Mathf.Max(0f,
                    state.Alpha - Ai003FighterZombieMermanAlphaStep);
            }

            if (ctx.Wet)
            {
                state.WasWet = true;
                Vector3 wetHeading = Normalize3Heading(state.Heading);
                if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                {
                    wetHeading = targetHeading;
                    SetAi003Heading(ref state, targetHeading);
                }
                Vector3 wetVelocity = state.VelocityPx;
                // NPC.cs 47507-47512: TargetClosest faces the target, then the
                // wet branch overrides direction from the velocity.X sign.
                Vector3 wetVelocityHeading = Normalize3Heading(wetVelocity);
                if (wetVelocityHeading.LengthSquared() > 0.000001f)
                {
                    wetHeading = wetVelocityHeading;
                    SetAi003Heading(ref state, wetVelocityHeading);
                }
                if (wetHeading.LengthSquared() < 0.000001f)
                    wetHeading = Vector3.Right;
                if (ctx.WetTargetCanHit)
                {
                    Vector3 deltaPx = targetHeading * ctx.HorizontalDistanceToTargetPx +
                        Vector3.Up * ctx.VerticalCenterDeltaPx;
                    float deltaLength = deltaPx.Length();
                    if (profile.HasCreatureFromTheDeep)
                    {
                        // NPC.cs 47411-47416: velocity = (velocity*19 +
                        // targetDirection*5) / 20, no sinking blend.
                        Vector3 desired = deltaLength > 0.0001f
                            ? deltaPx / deltaLength * Ai003FighterCreatureDeepSwimSpeedPx
                            : Vector3.Zero;
                        wetVelocity = (wetVelocity * Ai003FighterCreatureDeepLosWeight +
                            desired) / Ai003FighterCreatureDeepLosDivisor;
                        state.VelocityPx = wetVelocity;
                    }
                    else if (deltaLength > 0.0001f)
                    {
                        float desiredSpeed = Mathf.Clamp(
                            1f + Mathf.Abs(ctx.VerticalCenterDeltaPx) /
                                Ai003FighterZombieMermanSwimVerticalScalePx,
                            Ai003FighterZombieMermanSwimMinSpeedPx,
                            Ai003FighterZombieMermanSwimMaxSpeedPx);
                        Vector3 desired = deltaPx / deltaLength * desiredSpeed;
                        // Screen velocity.Y > 0 (sinking) maps to our Y < 0.
                        if (wetVelocity.Y < 0f)
                            wetVelocity = (wetVelocity * 29f + desired) / 30f;
                        else
                            wetVelocity = (wetVelocity * 4f + desired) / 5f;
                        state.VelocityPx = wetVelocity;
                    }
                }
                else
                {
                    float swimSpeed = Ai003FighterZombieMermanSwimMinSpeedPx;
                    if (wetVelocity.Y < 0f)
                        swimSpeed = 3f;
                    else if (wetVelocity.Y > 0f)
                        swimSpeed = 8f;
                    Vector3 swimDir = (wetHeading + Vector3.Up).Normalized() * swimSpeed;
                    if (swimSpeed < Ai003FighterZombieMermanSwimMinSpeedPx)
                        wetVelocity = (wetVelocity * 24f + swimDir) / 25f;
                    else
                        wetVelocity = (wetVelocity * 9f + swimDir) / 10f;
                    state.VelocityPx = wetVelocity;
                }
                SetAi003Heading(ref state, wetHeading);
                state.DespawnEncouraged = false;
                return state;
            }

            if (state.WasWet)
            {
                state.WasWet = false;
                float exitMultiplier = profile.HasCreatureFromTheDeep
                    ? Ai003FighterCreatureDeepExitMultiplier
                    : Ai003FighterZombieMermanExitMultiplier;
                float exitCap = profile.HasCreatureFromTheDeep
                    ? Ai003FighterCreatureDeepExitCapPx
                    : Ai003FighterZombieMermanExitCapPx;
                float exitSpeed = state.VelocityPx.Length() * exitMultiplier;
                if (exitSpeed > exitCap)
                    exitSpeed = exitCap;
                if (state.VelocityPx.LengthSquared() > 0.000001f)
                    state.VelocityPx = state.VelocityPx.Normalized() * exitSpeed;
                Vector3 exitHeading = Normalize3Heading(state.VelocityPx);
                if (exitHeading.LengthSquared() > 0.000001f)
                    SetAi003Heading(ref state, exitHeading);
                state.JumpedThisTick = state.VelocityPx.Y > 0f;
                preserveVerticalThisTick = true;
            }
        }

        if (profile.HasThePossessed)
        {
            // The Possessed 469 (NPC.cs 48473-48509): near a background wall,
            // ai[2]==0 bounces up +4.6 (screen -4.6) with horizontal x1.3 when
            // vertical velocity is zero, or arms a dash when falling; armed
            // dash with wall + target LOS steers 3D velocity 29/30 toward the
            // player at 4.5 + distPx/300 px/tick, disables gravity and returns.
            if (state.Ai2 == 0f && ctx.NearWall)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    Vector3 wallJumpHorizontal = Horizontal3(state.VelocityPx) *
                        Ai003FighterThePossessedWallJumpBoost;
                    state.VelocityPx.X = wallJumpHorizontal.X;
                    state.VelocityPx.Z = wallJumpHorizontal.Z;
                    state.VelocityPx.Y = Ai003FighterThePossessedWallJumpUpPx;
                    state.JumpedThisTick = true;
                    preserveVerticalThisTick = true;
                }
                else if (state.VelocityPx.Y < 0f && ctx.TargetValid)
                {
                    state.Ai2 = 1f;
                }
            }
            if (ctx.NearWall && state.Ai2 == 1f && ctx.TargetValid &&
                ctx.DashLineOfSight)
            {
                Vector3 deltaPx = targetHeading * ctx.HorizontalDistanceToTargetPx +
                    Vector3.Up * ctx.VerticalCenterDeltaPx;
                float distancePx = deltaPx.Length();
                Vector3 desiredDash = Vector3.Zero;
                if (distancePx > 0.0001f)
                {
                    float dashSpeedPx = Ai003FighterThePossessedDashBaseSpeedPx +
                        distancePx / Ai003FighterThePossessedDashDistanceDivisorPx;
                    desiredDash = deltaPx / distancePx * dashSpeedPx;
                }
                state.VelocityPx = (state.VelocityPx * 29f + desiredDash) / 30f;
                state.Ai2 = 1f;
                state.DespawnEncouraged = false;
                return state;
            }
            state.Ai2 = 0f;
        }

        if (profile.HasGraniteGolem)
        {
            // Granite Golem 482 (NPC.cs 47633-47671). ai[2] charges to 300;
            // justHit adds 15; at >=300 && Y==0 it enters stone form (-120).
            if (state.Ai2 < 0f)
            {
                state.Ai2 += 1f;
                Vector3 stoneHorizontal = Horizontal3(state.VelocityPx) *
                    Ai003FighterGraniteGolemStoneDrag;
                if (stoneHorizontal.Length() <
                    Ai003FighterGraniteGolemStoneMinHorizontalPx)
                {
                    Vector3 stoneDir = Normalize3Heading(state.Heading);
                    if (stoneDir.LengthSquared() < 0.000001f)
                        stoneDir = Vector3.Right;
                    stoneHorizontal = stoneDir *
                        Ai003FighterGraniteGolemStoneMinHorizontalPx;
                }
                state.VelocityPx.X = stoneHorizontal.X;
                state.VelocityPx.Z = stoneHorizontal.Z;
                if (Mathf.Abs(state.VelocityPx.Y) >
                    Ai003FighterGraniteGolemStoneFallThresholdPx)
                    state.Ai2 += Ai003FighterGraniteGolemStoneFallBonus;
                if (state.Ai2 >= 0f)
                {
                    Vector3 stoneDir = Normalize3Heading(state.Heading);
                    if (stoneDir.LengthSquared() < 0.000001f)
                        stoneDir = Vector3.Right;
                    Vector3 kicked = Horizontal3(state.VelocityPx) +
                        stoneDir * Ai003FighterGraniteGolemStoneExitKickPx;
                    state.VelocityPx.X = kicked.X;
                    state.VelocityPx.Z = kicked.Z;
                }
                // Vanilla returns from AI_003_Fighters here; NPC.Update still
                // applies gravity to the stone form.
                if (!ctx.OnFloor)
                {
                    state.VelocityPx.Y -= Ai003FighterGravityPx;
                    if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
                        state.VelocityPx.Y = -Ai003FighterMaxFallPx;
                }
                else
                {
                    state.VelocityPx.Y = 0f;
                }
                state.DespawnEncouraged = false;
                return state;
            }
            if (state.Ai2 < Ai003FighterGraniteGolemChargeMax)
            {
                if (justHit)
                    state.Ai2 += Ai003FighterGraniteGolemJustHitCharge;
                state.Ai2 += 1f;
            }
            else if (state.VelocityPx.Y == 0f)
            {
                state.Ai2 = -Ai003FighterGraniteGolemStoneTicks;
            }
        }

        if (profile.HasRockGolem)
        {
            // NPC.cs 47667-47723: ai[2] 0 standby -> 100 ready; while 1..99
            // increment, decay horizontal velocity x0.9, fire Projectile 909
            // at ai[2] == 84, clamp at 100 and return early; at 100 grounded
            // near/LOS/overlap restarts the 32-tick charge at 68.
            bool flag2 = ctx.TargetValid &&
                ctx.TargetCenterDistancePx <
                    Ai003FighterRockGolemTriggerDistancePx;
            Vector3 golemHeading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Normalize3Heading(state.Heading);
            if (golemHeading.LengthSquared() < 0.000001f)
                golemHeading = Vector3.Right;
            if (state.Ai2 == 0f)
            {
                state.Ai3 = 65f;
                if (flag2 && ctx.AttackLineOfSight)
                {
                    state.Ai2 = Ai003FighterRockGolemChargeMax;
                    state.Ai3 = 0f;
                    state.VelocityPx.X = golemHeading.X *
                        Ai003FighterRockGolemEnterSpeedPx;
                    state.VelocityPx.Z = golemHeading.Z *
                        Ai003FighterRockGolemEnterSpeedPx;
                }
            }
            else if (state.Ai2 < Ai003FighterRockGolemChargeMax)
            {
                state.Ai2 += 1f;
                Vector3 chargeHorizontal = Horizontal3(state.VelocityPx) *
                    Ai003FighterRockGolemChargeDrag;
                if (chargeHorizontal.Length() <
                    Ai003FighterRockGolemChargeStopPx)
                    chargeHorizontal = Vector3.Zero;
                state.VelocityPx.X = chargeHorizontal.X;
                state.VelocityPx.Z = chargeHorizontal.Z;
                if (Mathf.Abs(state.VelocityPx.Y) >
                    Ai003FighterRockGolemAerialResetPx)
                    state.Ai2 = 0f;
                if (state.Ai2 == Ai003FighterRockGolemShotCharge &&
                    ctx.TargetValid && !ctx.PlayerOverlap &&
                    ctx.AttackLineOfSight)
                {
                    state.RockGolemProjectileTriggered = true;
                }
                if (state.Ai2 >= Ai003FighterRockGolemChargeMax)
                {
                    state.Ai2 = Ai003FighterRockGolemChargeMax;
                    state.Ai3 = 0f;
                    state.VelocityPx.X = golemHeading.X *
                        Ai003FighterRockGolemEnterSpeedPx;
                    state.VelocityPx.Z = golemHeading.Z *
                        Ai003FighterRockGolemEnterSpeedPx;
                }
                if (!ctx.OnFloor)
                {
                    state.VelocityPx.Y -= Ai003FighterGravityPx;
                    if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
                        state.VelocityPx.Y = -Ai003FighterMaxFallPx;
                }
                else
                {
                    state.VelocityPx.Y = 0f;
                }
                state.DespawnEncouraged = false;
                return state;
            }
            else if (flag2 && state.VelocityPx.Y == 0f &&
                (ctx.PlayerOverlap || ctx.AttackLineOfSight))
            {
                state.Ai2 = Ai003FighterRockGolemResumeCharge;
            }
        }
        Vector3 heading = Normalize3Heading(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f ? targetHeading : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = heading.X < -0.0001f ? -1 : 1;

        bool grounded = ctx.OnFloor;
        if (grounded && !preserveVerticalThisTick)
            state.VelocityPx.Y = 0f;
        bool initialHorizontalRest =
            Horizontal3(state.VelocityPx).LengthSquared() < 0.000001f;
        // Vanilla flag6 is captured before Transform's SetDefaults clears
        // justHit, and before Chaos Elemental's teleport cleanup zeroes velocity;
        // rest-hop eligibility still sees the entry velocity/justHit state.
        bool restHopStartRest = chaosTeleportCleanup
            ? entryHorizontalRest
            : initialHorizontalRest;
        bool canRestHop = restHopStartRest && !ctx.JustHit;

        // Vanilla updates ai[3] before TargetClosest/idle logic (NPC.cs 48353-48383).
        float stuckThreshold = Ai003StuckThresholdTicks(profile);
        bool wrongWay = grounded && Horizontal3(state.VelocityPx).Dot(state.Heading) < -0.01f;
        if (!ctx.MovedHorizontally || state.Ai3 >= stuckThreshold || wrongWay)
            state.Ai3 += 1f;
        else if (Mathf.Abs(Horizontal3(state.VelocityPx).Dot(state.Heading)) > 0.9f && state.Ai3 > 0f)
            state.Ai3 -= 1f;
        if (state.Ai3 > stuckThreshold * 10f)
            state.Ai3 = 0f;
        if (justHit)
            state.Ai3 = 0f;
        if (ctx.PlayerOverlap)
            state.Ai3 = 0f;

        if (profile.HasNailheadVolley)
        {
            // Nailhead 463 (NPC.cs 48404-48409): localAI3 cooldown decrements
            // every tick; justHit with cooldown expired and 1/3 roll starts a
            // 30-tick cooldown and requests the projectile-498 volley.
            if (state.LocalAi3 > 0f)
                state.LocalAi3 -= 1f;
            if (justHit && state.LocalAi3 <= 0f && ctx.NailheadHitRollSuccess)
            {
                state.LocalAi3 = Ai003FighterNailheadCooldownTicks;
                state.ShotTriggered = true;
            }
        }

        if (profile.HasGnome && ctx.TargetValid)
        {
            // NPC.cs 48543-48558: without line of sight in non-remix worlds
            // Gnome marks itself stuck and faces up; beyond 500 px while not
            // due to petrify it only decelerates x0.95 (clamp <0.1 to 0) and
            // returns from this AI tick (gravity/collision still apply).
            if (!ctx.RemixWorld && !ctx.AttackLineOfSight)
            {
                state.Ai3 = stuckThreshold;
                if (!ctx.GnomeShouldTurnToStone &&
                    ctx.TargetCenterDistancePx >
                        Ai003FighterGnomeNoLosDistancePx)
                {
                    Vector3 slowed = Horizontal3(state.VelocityPx) *
                        Ai003FighterGnomeNoLosDrag;
                    if (slowed.Length() < Ai003FighterGnomeNoLosStopPx)
                        slowed = Vector3.Zero;
                    state.VelocityPx.X = slowed.X;
                    state.VelocityPx.Z = slowed.Z;
                    if (!grounded)
                    {
                        state.VelocityPx.Y -= Ai003FighterGravityPx;
                        if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
                            state.VelocityPx.Y = -Ai003FighterMaxFallPx;
                    }
                    else
                    {
                        state.VelocityPx.Y = 0f;
                    }
                    state.DespawnEncouraged = false;
                    return state;
                }
            }
            else if (ctx.VerticalCenterDeltaPx <
                Ai003FighterGnomePlayerResetUpPx)
            {
                state.Ai3 = 0f;
            }
        }

        // NotDiscouraged branch (NPC.cs 48570-48620).
        bool targetBranch = state.Ai3 < stuckThreshold && !ctx.Discouraged;
        if (targetBranch)
        {
            if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                SetAi003Heading(ref state, targetHeading);
        }
        else
        {
            if (ctx.DayAboveSurface && !profile.HasGnome &&
                !profile.HasRockGolem)
                state.DespawnEncouraged = true;

            Vector3 idleHorizontal = Horizontal3(state.VelocityPx);
            if (idleHorizontal.LengthSquared() < 0.000001f)
            {
                if (grounded && state.VelocityPx.Y == 0f)
                {
                    state.Ai0 += 1f;
                    if (state.Ai0 >= 2f)
                        FlipAi003Heading(ref state);
                }
            }
            else
            {
                state.Ai0 = 0f;
            }

            if (state.Heading.LengthSquared() < 0.000001f)
                state.Heading = Vector3.Right;
        }

        // Horizontal acceleration / over-speed drag.
        float lifeFraction = ctx.LifeFraction > 0f ? Mathf.Clamp(ctx.LifeFraction, 0f, 1f) : 1f;
        float maxSpeed = profile.BaseMaxSpeedPx;
        float accel = profile.AccelPx;
        float drag = profile.Drag;
        if (profile.IsMummy)
        {
            if (lifeFraction < 0.5f)
            {
                maxSpeed = 2f;
                accel = Ai003FighterMummyLowLifeAccelPx;
            }
            else
            {
                maxSpeed = 1f;
                accel = Ai003FighterMummyAccelPx;
            }
            if (profile.DarkMummy)
                maxSpeed *= 1.5f;
            drag = 0.7f;
        }
        if (profile.HasBloodZombieSpeed)
        {
            // NPC.cs 49266-49274: distance in pixels *0.0025 clamped to 1.5,
            // Classic (2.5 - d) / Expert (3.0 - d), then *0.8.
            float distanceScaled = Mathf.Min(1.5f, ctx.TargetCenterDistancePx * 0.0025f);
            maxSpeed = ((ctx.ExpertMode ? 3f : 2.5f) - distanceScaled) * 0.8f;
        }
        if (profile.HasZombieMerman)
        {
            // NPC.cs 48785-48786: 1.5 + missing life fraction * 3.5.
            maxSpeed = Ai003FighterZombieMermanBaseSpeedPx +
                (1f - lifeFraction) * Ai003FighterZombieMermanMissingLifeSpeedPx;
        }
        if (profile.HasButcher)
        {
            // NPC.cs 49044-49069: 3 + missing life fraction * 3.
            maxSpeed = Ai003FighterButcherBaseSpeedPx +
                (1f - lifeFraction) * Ai003FighterButcherMissingLifeSpeedPx;
        }
        if (profile.HasEyezor)
        {
            // NPC.cs 49000-49014: 1 + missing life * 2, accel .08 + missing * .2.
            float missingLife = 1f - lifeFraction;
            maxSpeed = Ai003FighterEyezorBaseSpeedPx +
                missingLife * Ai003FighterEyezorMissingLifeSpeedPx;
            accel = Ai003FighterEyezorBaseAccelPx +
                missingLife * Ai003FighterEyezorMissingLifeAccelPx;
        }
        if (profile.HasIceGolem)
        {
            // NPC.cs 48980-48991: 1 + missing life * 1.5, accel .07 + missing * .15.
            float missingLife = 1f - lifeFraction;
            maxSpeed = Ai003FighterIceGolemBaseSpeedPx +
                missingLife * Ai003FighterIceGolemMissingLifeSpeedPx;
            accel = Ai003FighterIceGolemBaseAccelPx +
                missingLife * Ai003FighterIceGolemMissingLifeAccelPx;
        }
        if (profile.HasMedusa)
        {
            // NPC.cs 48777-48778: 1.5 + missing life fraction * 2.
            maxSpeed = Ai003FighterMedusaBaseSpeedPx +
                (1f - lifeFraction) * Ai003FighterMedusaMissingLifeSpeedPx;
        }

        // Fritz 462 charger leap (NPC.cs 48519-48543): grounded, player center
        // within 150 px, moving toward target faster than 3 px/tick.
        if (profile.HasFritzLeap && grounded && state.VelocityPx.Y == 0f &&
            ctx.TargetValid && ctx.TargetCenterDistancePx < Ai003FighterFritzLeapRangePx &&
            targetHeading.LengthSquared() > 0.000001f)
        {
            Vector3 fritzHorizontal = Horizontal3(state.VelocityPx);
            if (fritzHorizontal.Dot(targetHeading) > Ai003FighterFritzLeapMinSpeedPx)
            {
                fritzHorizontal *= Ai003FighterFritzLeapSpeedMultiplier;
                float fritzSpeed = fritzHorizontal.Length();
                if (fritzSpeed > Ai003FighterFritzLeapMaxSpeedPx)
                    fritzHorizontal = fritzHorizontal / fritzSpeed * Ai003FighterFritzLeapMaxSpeedPx;
                state.VelocityPx.X = fritzHorizontal.X;
                state.VelocityPx.Z = fritzHorizontal.Z;
                float leapUp = Ai003FighterFritzLeapBaseUpPx;
                if (ctx.VerticalCenterDeltaPx > 20f) leapUp += 0.5f;
                if (ctx.VerticalCenterDeltaPx > 40f) leapUp += 1f;
                if (ctx.VerticalCenterDeltaPx > 80f) leapUp += 1.5f;
                if (ctx.VerticalCenterDeltaPx > 100f) leapUp += 1.5f;
                state.VelocityPx.Y = leapUp;
                state.JumpedThisTick = true;
            }
        }

        heading = Normalize3Heading(state.Heading);
        Vector3 horizontal = Horizontal3(state.VelocityPx);
        float along = horizontal.Dot(heading);
        Vector3 lateral = horizontal - heading * along;

        if (profile.HasVampire)
        {
            // NPC.cs 48610-48634: speed-6 branch with facing-relative velocity
            // along the heading. Grounded movement opposite facing is dragged
            // x0.95; >6 on the floor drags x0.8 and skips acceleration; below
            // 6 reverses x0.99 when grounded then accelerates x0.07 to cap 6.
            if (along < 0f)
                along *= Ai003FighterVampireCounterDrag;
            bool overspeed = Mathf.Abs(along) > Ai003FighterVampireMaxSpeedPx;
            if (overspeed)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= Ai003FighterVampireGroundDrag;
                    lateral *= Ai003FighterVampireGroundDrag;
                }
            }
            else
            {
                if (along < Ai003FighterVampireMaxSpeedPx)
                {
                    if (state.VelocityPx.Y == 0f && along < 0f)
                        along *= Ai003FighterVampireReversalDrag;
                    along += Ai003FighterVampireAccelPx;
                    if (along > Ai003FighterVampireMaxSpeedPx)
                        along = Ai003FighterVampireMaxSpeedPx;
                }
                if (state.VelocityPx.Y == 0f &&
                    lateral.LengthSquared() > 0.00000001f)
                    lateral *= Ai003FighterVampireGroundDrag;
            }
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);
        }
        else if (profile.HasSwipeAttack && state.Ai2 != 0f)
        {
            // Armed zombie active swipe branch (NPC.cs 49201-49229): skip speed
            // acceleration, award 1.5x damage this tick, force ai[3]=1, decay
            // speed by 0.9 and end after 20 ticks / airborne / day above surface.
            state.SwipeActive = true;
            horizontal *= Ai003FighterSwipeDecay;
            if (horizontal.Length() < Ai003FighterSwipeMinSpeedPx)
                horizontal = Vector3.Zero;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            state.Ai3 = 1f;
            state.Ai2 += 1f;
            if (state.Ai2 >= Ai003FighterSwipeTicks || !grounded || ctx.DayAboveSurface)
                state.Ai2 = 0f;
            along = horizontal.Dot(heading);
        }
        else
        {
            if (profile.HasButcher)
            {
                // NPC.cs 49045-49063: acceleration starts at 0.1 and is
                // multiplied by 0.8 for each strict |velocity.X| threshold
                // exceeded in 0.5 px/tick steps from >2 through >5.5.
                accel = Ai003FighterButcherBaseAccelPx;
                float absAlong = Mathf.Abs(along);
                for (int thresholdIndex = 0;
                     thresholdIndex < Ai003FighterButcherAccelThresholdCount;
                     thresholdIndex++)
                {
                    float threshold = Ai003FighterButcherAccelThresholdStartPx +
                        thresholdIndex * Ai003FighterButcherAccelThresholdStepPx;
                    if (absAlong > threshold)
                        accel *= Ai003FighterButcherAccelDecay;
                }
            }
            bool zeroVerticalDrag =
                profile.HasButcher || profile.HasEyezor || profile.HasIceGolem ||
                profile.HasClown || profile.HasCrab || profile.HasSwampThing ||
                profile.HasFrankenstein || profile.HasFaceMonster ||
                profile.HasLihzahrdCrawler || profile.HasChaosElemental ||
                profile.HasMedusa
                ? state.VelocityPx.Y == 0f
                : grounded && state.VelocityPx.Y == 0f;
            bool overspeed = along > maxSpeed || along < -maxSpeed;
            if (overspeed)
            {
                // Vanilla drag only applies when vertical velocity is zero;
                // Fritz's same-tick leap has already set upward velocity.
                if (zeroVerticalDrag)
                {
                    along *= drag;
                    lateral *= drag;
                }
            }
            else if (along < maxSpeed)
            {
                // MushiLadybug 258 and Psycho 466 reverse-direction helpers.
                if (profile.HasMushiJump && grounded && state.VelocityPx.Y == 0f && along < 0f)
                    along *= 0.99f;
                if (profile.HasPsychoStealth && grounded && state.VelocityPx.Y == 0f &&
                    along < -Ai003FighterPsychoReversalThresholdPx)
                    along *= Ai003FighterPsychoReversalDrag;
                if (profile.HasZombieMerman && grounded && state.VelocityPx.Y == 0f &&
                    along < -Ai003FighterZombieMermanReversalThresholdPx)
                    along *= Ai003FighterZombieMermanReversalDrag;
                if (profile.HasButcher && along < 0f)
                    along *= Ai003FighterButcherReversalDrag;
                if (profile.HasSwampThing && state.VelocityPx.Y == 0f &&
                    along < 0f)
                    along *= Ai003FighterSwampThingReversalDrag;
                if (profile.HasLihzahrdCrawler && state.VelocityPx.Y == 0f &&
                    along < 0f)
                    along *= Ai003FighterLihzahrdCrawlerReversalDrag;
                if (profile.HasChaosElemental && state.VelocityPx.Y == 0f &&
                    along < 0f)
                    along *= Ai003FighterChaosElementalReversalDrag;
                along = Mathf.Min(maxSpeed, along + accel);
            }
            // 3D-only lateral knockback/steering component: ground friction drags it
            // toward the heading instead of retaining unbounded sideways speed.
            if (grounded && state.VelocityPx.Y == 0f && !overspeed &&
                lateral.LengthSquared() > 0.00000001f)
                lateral *= drag;

            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);

            if (profile.HasSwipeAttack && grounded && state.VelocityPx.Y == 0f &&
                ctx.SwipeTimeAndDepthAllowed && ctx.TargetValid &&
                ctx.TargetCenterDistancePx < profile.SwipeRangePx &&
                ctx.SwipeTargetHasLineOfSight)
            {
                // Armed zombie swipe trigger (NPC.cs 49214-49220).
                horizontal *= Ai003FighterSwipeStartSlow;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
                along = horizontal.Dot(heading);
                state.Ai2 = 1f;
            }
        }

        if (profile.HasEyezor || profile.HasIceGolem)
        {
            if (justHit)
                state.Ai2 -= ctx.AttackJustHitReduction;
            if (state.Ai2 < 0f)
                state.Ai2 = 0f;
            state.Ai2 += 1f;
            bool facingTarget = ctx.HorizontalDistanceToTargetPx > 0.0001f &&
                targetHeading.LengthSquared() > 0.000001f &&
                state.Heading.Dot(targetHeading) > 0.0001f;
            if (profile.HasEyezor)
            {
                // Eyezor 251 (NPC.cs 49721-49766): at threshold the timer always resets.
                float attackThreshold = ctx.AttackRoll * lifeFraction +
                    Ai003FighterEyezorBaseCooldownTicks;
                if (state.Ai2 >= attackThreshold && state.VelocityPx.Y == 0f &&
                    ctx.TargetValid && !ctx.TargetFrozen)
                {
                    bool inFiringRect =
                        ctx.HorizontalDistanceToTargetPx <= Ai003FighterEyezorFiringHalfWidthPx &&
                        Mathf.Abs(ctx.VerticalCenterDeltaPx) <= Ai003FighterEyezorFiringHalfHeightPx;
                    if (facingTarget && inFiringRect && ctx.AttackLineOfSight)
                        state.ShotTriggered = true;
                    state.Ai2 = 0f;
                }
            }
            else
            {
                // IceGolem 243 (NPC.cs 49686-49720): every gate is in one
                // condition; timer only resets when the FrostBeam actually fires.
                float attackThreshold = ctx.AttackRoll * lifeFraction +
                    Ai003FighterIceGolemBaseCooldownTicks;
                if (state.Ai2 >= attackThreshold && state.VelocityPx.Y == 0f &&
                    ctx.TargetValid && !ctx.TargetFrozen && facingTarget &&
                    ctx.AttackLineOfSight)
                {
                    state.ShotTriggered = true;
                    state.Ai2 = 0f;
                }
            }
        }

        if (profile.HasClown && ctx.TargetValid)
        {
            // Clown 109 (NPC.cs 50429-50454): ai[2] justHit resets, +1/tick;
            // >60: out-of-range resets 0; 4/5 (or any 378 alive) throws
            // HappyBomb 75, otherwise spawns ChatteringTeethBomb 378 and
            // sets ai[2]=-120.
            if (justHit)
                state.Ai2 = 0f;
            state.Ai2 += 1f;
            if (state.Ai2 > Ai003FighterClownAttackTicks)
            {
                bool inFiringRange =
                    ctx.HorizontalDistanceToTargetPx <=
                        Ai003FighterClownFiringHalfWidthPx &&
                    Mathf.Abs(ctx.VerticalCenterDeltaPx) <=
                        Ai003FighterClownFiringHalfHeightPx;
                if (!inFiringRange)
                {
                    state.Ai2 = 0f;
                }
                else if (ctx.ClownAttackRoll != 0 ||
                    ctx.HasChatteringTeethBomb)
                {
                    Vector3 clownHeading = Normalize3Heading(state.Heading);
                    if (clownHeading.LengthSquared() < 0.000001f)
                        clownHeading = Vector3.Right;
                    state.ClownBombVelocityPx =
                        clownHeading * (float)ctx.ClownVelocityRollX +
                        Vector3.Up * (float)ctx.ClownVelocityRollY;
                    state.ClownBombTriggered = true;
                    state.Ai2 = 0f;
                }
                else
                {
                    state.ClownTeethTriggered = true;
                    state.Ai2 = Ai003FighterClownTeethPenaltyTicks;
                }
            }
        }

        if (profile.HasMushiJump)
        {
            if (!grounded)
            {
                // NPC.cs 49322-49338: airborne steering toward the player.
                Vector3 mushiHorizontal = Horizontal3(state.VelocityPx);
                if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                {
                    float toward = mushiHorizontal.Dot(targetHeading);
                    if (toward < 0f)
                    {
                        mushiHorizontal *= Ai003FighterMushiAirAwayDrag;
                        toward = mushiHorizontal.Dot(targetHeading);
                    }
                    if (toward < Ai003FighterMushiAirMaxTowardPx)
                    {
                        mushiHorizontal += targetHeading * Ai003FighterMushiAirSteerPx;
                        float newToward = mushiHorizontal.Dot(targetHeading);
                        if (newToward > Ai003FighterMushiAirMaxTowardPx)
                            mushiHorizontal -= targetHeading *
                                (newToward - Ai003FighterMushiAirMaxTowardPx);
                    }
                    state.VelocityPx.X = mushiHorizontal.X;
                    state.VelocityPx.Z = mushiHorizontal.Z;
                    along = mushiHorizontal.Dot(heading);
                }
            }
            else if (state.VelocityPx.Y == 0f && ctx.MushiJumpAvailable)
            {
                // Grounded jump when player center is >50px above enemy top.
                state.VelocityPx.Y = Ai003FighterMushiJumpPx;
                state.JumpedThisTick = true;
            }
        }

        if (profile.HasFritzLeap && state.VelocityPx.Y == 0f)
        {
            // NPC.cs 48818-48819: grounded Fritz moving opposite its facing
            // direction gets an extra x0.9 horizontal drag.
            horizontal = Horizontal3(state.VelocityPx);
            if (horizontal.Dot(heading) < 0f)
            {
                horizontal *= 0.9f;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
                along = horizontal.Dot(heading);
            }
        }

        if (grounded)
        {
            // Door push/open (NPC.cs 50579-50675). Armed zombies have flag8=false
            // and never enter this branch; their ai[2] remains the swipe timer.
            if (profile.DoorPushAllowed && ctx.DoorAhead)
            {
                state.Ai2 += 1f;
                state.Ai3 = 0f;
                if (state.Ai2 >= Ai003FighterDoorPushTicks)
                {
                    state.Ai2 = 0f;
                    // Flag25 types reset ai[1] on non-BloodMoon / non-GoodWorld
                    // pushes unless Graveyard random or unbreakable-wall check
                    // suppresses the reset (flag26/27/28, NPC.cs 50584-50610).
                    bool resetProgress = profile.DoorNeedsBloodMoon &&
                        (!ctx.BloodMoon || ctx.GoodWorld) &&
                        !ctx.DoorGraveyardSkipReset &&
                        !ctx.InsideUnbreakableWalls;
                    if (resetProgress)
                        state.Ai1 = 0f;
                    state.Ai1 += ctx.InsideUnbreakableWalls
                        ? Ai003FighterDoorProgressUnbreakableWalls
                        : profile.DoorProgressPerPush;
                    along = -0.5f;
                    horizontal = heading * along + lateral;
                    state.VelocityPx.X = horizontal.X;
                    state.VelocityPx.Z = horizontal.Z;
                    if (state.Ai1 >= Ai003FighterDoorOpenProgress)
                    {
                        state.Ai1 = Ai003FighterDoorOpenProgress;
                        if (profile.BreaksDoorOnOpen)
                        {
                            // NPC.cs 50624-50628: GoblinPeon destroys the door
                            // at flag29 instead of opening it.
                            state.DoorBreakRequested = true;
                        }
                        else
                        {
                            state.DoorInteractRequested = true;
                        }
                        if (ctx.DoorLocked)
                            state.Ai3 = stuckThreshold;
                    }
                    if (profile.HasButcher)
                    {
                        // NPC.cs 50619-50621: Butcher forces flag29=true on
                        // the first 60-tick door push, breaking the door.
                        state.DoorInteractRequested = false;
                        state.DoorBreakRequested = true;
                        if (ctx.DoorLocked)
                            state.Ai3 = stuckThreshold;
                    }
                }
            }
            else
            {
                if (profile.DoorPushAllowed)
                {
                    // No door tile ahead: flag8 resets door counters.
                    state.Ai1 = 0f;
                    state.Ai2 = 0f;
                }

                bool movingForward = along > 0.0001f;
                if (movingForward)
                {
                    // Wall / obstacle jumps (NPC.cs 50660-50700).
                    if (ctx.AheadHeadBlocked)
                    {
                        state.VelocityPx.Y = ctx.AheadAboveHeadBlocked
                            ? Ai003FighterJumpThreeBlockPx
                            : Ai003FighterJumpTwoBlockPx;
                        state.JumpedThisTick = true;
                    }
                    else if (ctx.AheadTorsoBlocked)
                    {
                        // Gnome 624 (NPC.cs 50672-50680): a high one-block
                        // obstacle launches at 8 px/tick; a solid ceiling 8
                        // tiles above the floor reverses direction and sets
                        // horizontal speed to 3 px/tick toward the new facing.
                        state.VelocityPx.Y = profile.HasGnome
                            ? Ai003FighterGnomeJumpPx
                            : Ai003FighterJumpOneBlockPx;
                        state.JumpedThisTick = true;
                        if (profile.HasGnome &&
                            ctx.GnomeObstacleCeilingBlocked)
                        {
                            FlipAi003Heading(ref state);
                            heading = Normalize3Heading(state.Heading);
                            if (heading.LengthSquared() < 0.000001f)
                                heading = Vector3.Left;
                            horizontal = heading *
                                Ai003FighterGnomeRedirectSpeedPx;
                            lateral = Vector3.Zero;
                            along = Ai003FighterGnomeRedirectSpeedPx;
                            state.VelocityPx.X = horizontal.X;
                            state.VelocityPx.Z = horizontal.Z;
                        }
                    }
                    else if (ctx.TinyStepOffset && ctx.AheadFootSolid)
                    {
                        state.VelocityPx.Y = Ai003FighterJumpTinyStepPx;
                        state.JumpedThisTick = true;
                    }
                    else if (!profile.HasCrab && ctx.TargetAtOrAboveBottom &&
                        ctx.LedgeAheadNoFloor)
                    {
                        state.VelocityPx.Y = Ai003FighterJumpLedgePx;
                        along *= Ai003FighterLedgeSpeedMultiplier;
                        horizontal = heading * along + lateral;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                        state.JumpedThisTick = true;
                    }

                    // Rest hop: velocity.X was zero at tick start (flag6), then
                    // acceleration pushed it into facing; requires ai[3] == 1.
                    if (state.VelocityPx.Y == 0f && canRestHop && state.Ai3 == 1f)
                    {
                        state.VelocityPx.Y = Ai003FighterJumpRestPx;
                        state.JumpedThisTick = true;
                    }

                    // ZombieMerman 586 elevated-target jump (always available,
                    // even Classic; NPC.cs 50704-50723) before Expert 7.9.
                    if (state.VelocityPx.Y == 0f && ctx.ZombieMermanJumpUpPx > 0f)
                    {
                        state.VelocityPx.Y = ctx.ZombieMermanJumpUpPx;
                        state.JumpedThisTick = true;
                    }

                    // Expert elevated target within 6 tiles and 3 player widths.
                    if (state.VelocityPx.Y == 0f && ctx.ExpertJumpAvailable)
                    {
                        state.VelocityPx.Y = Ai003FighterJumpExpertPx;
                        state.JumpedThisTick = true;
                    }
                }

                // ArmoredSkeleton (NPC 77) and generic lunge group
                // (NPC.cs 50742-50783). BoneLee 287 uses its own 150px range
                // and sets speed 8 / up 4 before its rising air boost.
                if (profile.CanLunge && state.VelocityPx.Y == 0f &&
                    Mathf.Abs(ctx.HorizontalDistanceToTargetPx) < profile.LungeRangeXPx &&
                    Mathf.Abs(ctx.VerticalCenterDeltaPx) < profile.LungeRangeYPx &&
                    along >= 1f)
                {
                    if (profile.HasBoneLeeLeap)
                    {
                        along = Ai003FighterBoneLeeLeapSpeedPx;
                        horizontal = heading * along;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                        state.VelocityPx.Y = Ai003FighterBoneLeeLeapUpPx;
                    }
                    else
                    {
                        along = Mathf.Min(Ai003FighterLungeMaxSpeedPx, along * 2f);
                        horizontal = heading * along + lateral;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                        state.VelocityPx.Y = Ai003FighterLungeJumpPx;
                    }
                    state.JumpedThisTick = true;
                    state.LungeThisTick = true;
                }
            }
        }
        else if (profile.DoorPushAllowed)
        {
            state.Ai1 = 0f;
            state.Ai2 = 0f;
        }

        if (profile.HasBoneLeeLeap && state.VelocityPx.Y > 0f)
        {
            // NPC.cs 50794-50797: every rising tick multiplies horizontal x1.2
            // and upward velocity x1.1 (applies to jumps and the leap).
            horizontal = Horizontal3(state.VelocityPx) * Ai003FighterBoneLeeAirSpeedBoost;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            state.VelocityPx.Y *= Ai003FighterBoneLeeAirUpBoost;
        }
        if (profile.HasButcher && state.JumpedThisTick && state.VelocityPx.Y > 0f)
        {
            // NPC.cs 50799-50802: the rising boost runs inside the grounded
            // wall/jump block on the jump tick (vanilla flag5 is only true
            // while the feet-row tile scan hits solid ground), so it must not
            // apply every airborne tick.
            horizontal = Horizontal3(state.VelocityPx) * Ai003FighterButcherAirHorizontalBoost;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            state.VelocityPx.Y *= Ai003FighterButcherAirVerticalBoost;
        }
        if (profile.HasChaosElemental && state.JumpedThisTick &&
            state.VelocityPx.Y > 0f)
        {
            // NPC.cs 50785-50786: grounded jump tick upward velocity x1.1.
            state.VelocityPx.Y *= Ai003FighterChaosElementalJumpBoost;
        }

        if (profile.HasChaosElemental && ctx.TargetValid &&
            state.Ai3 >= Ai003FighterChaosElementalStuckThresholdTicks)
            state.ChaosTeleportRequested = true;

        if (profile.HasVampire && ctx.TargetValid &&
            ctx.TargetCenterDistancePx > Ai003FighterVampireTransformDistancePx)
            state.VampireBatTransformTriggered = true;

        // NPC.Update applies gravity after AI; resting grounded bodies cancel it.
        if (!grounded || state.JumpedThisTick)
        {
            state.VelocityPx.Y -= Ai003FighterGravityPx;
            if (state.VelocityPx.Y < -Ai003FighterMaxFallPx)
                state.VelocityPx.Y = -Ai003FighterMaxFallPx;
        }
        else
        {
            state.VelocityPx.Y = 0f;
        }

        state.Heading = Normalize3Heading(state.Heading);
        if (state.Heading.LengthSquared() < 0.000001f)
            state.Heading = Vector3.Right;
        if (Mathf.Abs(state.Heading.X) > 0.0001f)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        return state;
    }

    private void ConfigureAi003Fighter()
    {
        _ai003FighterProfile = ResolveAi003FighterProfile(TypeId);
        _ai003FighterActive = _ai003FighterProfile.Valid;
        if (!_ai003FighterActive) return;
        _ai003FighterBaseContactDamage = ContactDamage;
        ResetAi003FighterState();
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void ResetAi003FighterState()
    {
        _ai003FighterState = new Ai003FighterState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Alpha = _ai003FighterProfile.HasPsychoStealth
                ? Ai003FighterPsychoAlphaHidden
                : _ai003FighterProfile.HasZombieMerman
                    ? Ai003FighterZombieMermanAlphaStart : 0f,
        };
        _ai003FighterTickAccumulator = 0f;
        _ai003FighterJustHit = false;
        _ai003FighterHasLastPos = false;
        _ai003FighterLastPos = GlobalPosition;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        if (_ai003FighterProfile.HasSwipeAttack &&
            ContactDamage != _ai003FighterBaseContactDamage)
            ContactDamage = _ai003FighterBaseContactDamage;
        _ai003FighterNailheadShotsFired = 0;
        _ai003FighterNailheadLastShotDamage = 0;
        _ai003FighterNailheadLastVolleyCount = 0;
        _ai003FighterEyezorShotsFired = 0;
        _ai003FighterEyezorLastShotDamage = 0;
        _ai003FighterEyezorLastShotVelocityPx = Vector3.Zero;
        _ai003FighterIceGolemShotsFired = 0;
        _ai003FighterIceGolemLastShotDamage = 0;
        _ai003FighterIceGolemLastShotVelocityPx = Vector3.Zero;
        _ai003FighterClownBombsThrown = 0;
        _ai003FighterClownTeethSpawned = 0;
        _ai003FighterJumps = 0;
        _ai003FighterStepUps = 0;
        _ai003FighterDoorInteractions = 0;
        _ai003FighterLunges = 0;
        _ai003FighterLihzahrdTransforms = 0;
        _ai003FighterChaosTeleports = 0;
        _ai003FighterVampireBatTransforms = 0;
        _ai003FighterGnomePetrified = false;
        _ai003FighterRockGolemShotsFired = 0;
        _ai003FighterRockGolemLastShotDamage = 0;
        _ai003FighterRockGolemLastShotVelocityPx = Vector3.Zero;
        _ai003FighterRockGolemBouldersSpawned = 0;
        if (_ai003FighterProfile.HasGraniteGolem)
            DamageImmune = false;
    }

    private void ApplyAi003LihzahrdCrawlerTransform()
    {
        if (TypeId != "Lihzahrd" || !_ai003FighterProfile.HasLihzahrd)
            return;
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get("LihzahrdCrawler");
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : oldData.BaseHealth;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(
            oldLife, oldMax, newData.BaseHealth);
        TypeId = "LihzahrdCrawler";
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newData.ContactDamage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newData.BaseHealth;
            Health.CurrentHealth = newLife;
            Health.Defense = newData.Defense;
            Health.KnockbackResistance = newData.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable("LihzahrdCrawler");
        _ai003FighterProfile = ResolveAi003FighterProfile("LihzahrdCrawler");
        _ai003FighterBaseContactDamage = ContactDamage;
        _ai003FighterLihzahrdTransforms++;

        // Transform(199) swaps sprite/collider defaults and visuals while
        // preserving the same NPC entity and post-Step fighter state.
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;
    }

    private void ApplyAi003VampireBatTransform()
    {
        if (TypeId != "Vampire" || !_ai003FighterProfile.HasVampire)
            return;
        var oldData = EntityRegistry.Get(TypeId);
        var newData = EntityRegistry.Get("VampireBat");
        Vector3 preservedVelocity = _ai003FighterState.VelocityPx;
        int oldMax = Health != null && Health.MaxHealth > 0
            ? Health.MaxHealth
            : oldData.BaseHealth;
        int oldLife = Health?.CurrentHealth ?? oldMax;
        int newLife = Ai003LihzahrdTransformedLife(
            oldLife, oldMax, newData.BaseHealth);
        TypeId = "VampireBat";
        MoveSpeed = newData.MoveSpeed;
        ContactDamage = newData.ContactDamage;
        AggroRange = newData.AggroRange;
        IsFlying = newData.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = newData.BaseHealth;
            Health.CurrentHealth = newLife;
            Health.Defense = newData.Defense;
            Health.KnockbackResistance = newData.KnockbackResistance;
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;
        if (Loot != null)
            Loot.LootTable = LootComponent.GetDefaultTable("VampireBat");
        _ai003FighterVampireBatTransforms++;

        // Transform(158) swaps sprite/model defaults while preserving the same
        // entity, its bottom anchor, velocity and health ratio.
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
            sprite.SuppressMesh = false;
        _model3d = null;
        ApplyEnemySprite();
        _model3d = EnemyModel3D.TryAttach(this);
        if (_model3d == null &&
            GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } fallbackSprite)
            fallbackSprite.SuppressMesh = false;

        _ai003FighterActive = false;
        _ai003FighterProfile = default;
        _ai003FighterState = default;
        _ai003FighterTickAccumulator = 0f;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        ConfigureDemon();
        _demonState.VelocityPxPerTick = preservedVelocity;
    }

    private float Ai003ColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.95f;
    }

    private float Ai003ColliderRadius()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X), Mathf.Abs(HitCollider.Scale.Z));
        return 0.45f;
    }

    private static bool Ai003WallAllowsWind(string wallId)
    {
        if (string.IsNullOrEmpty(wallId)) return true;
        return WallCatalog.TryGetWallId(wallId, out int wallType) &&
            wallType is 150 or 138 or 145 or 107 or 152 or 140 or 139 or 141
                or 106 or 245 or 315 or 317;
    }

    private bool Ai003GnomeInPlaceWithWind(Main main, float halfHeight,
        float radius)
    {
        var terrain = main.Terrain;
        if (terrain == null) return false;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * halfHeight);
        int topX = Mathf.FloorToInt(localTop.X);
        int topY = Mathf.FloorToInt(localTop.Y);
        int topZ = Mathf.FloorToInt(localTop.Z);
        // WorldGen.DoesWindBlowAtThisHeight in normal worlds: above surface.
        if (topY <= BiomeDetector.GetSurfaceHeight(topX, topZ))
            return false;

        Vector3 localMin = terrain.ToLocal(GlobalPosition -
            new Vector3(radius, halfHeight, radius));
        Vector3 localMax = terrain.ToLocal(GlobalPosition +
            new Vector3(radius, halfHeight, radius));
        int minX = Mathf.FloorToInt(localMin.X);
        int maxX = Mathf.FloorToInt(localMax.X);
        int minY = Mathf.FloorToInt(localMin.Y);
        int maxY = Mathf.FloorToInt(localMax.Y);
        int minZ = Mathf.FloorToInt(localMin.Z);
        int maxZ = Mathf.FloorToInt(localMax.Z);
        var fluids = main.FluidSystem;
        var walls = main.Walls;
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector3I cell = new(x, y, z);
                    if (fluids != null)
                    {
                        Vector3 worldCenter = terrain.ToGlobal(
                            new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                        if (fluids.GetFluidAt(worldCenter) != FluidType.None)
                            return false;
                    }
                    if (walls == null) continue;
                    foreach (Vector3I normal in Ai003WallNormals)
                    {
                        Vector3I solidCell = cell - normal;
                        if (!walls.HasWall(solidCell, normal)) continue;
                        if (!Ai003WallAllowsWind(
                                walls.GetWallId(solidCell, normal)))
                            return false;
                    }
                }
            }
        }
        return true;
    }

    private bool Ai003GnomeShouldTurnToStone(float halfHeight, float radius)
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * halfHeight);
        if (WorldPlan.RemixTerrainActive)
        {
            // NPC.cs 47277-47278: Don't Dig Up gnomes petrify in the deepest
            // 350-tile band instead of the daytime wind rule.
            return localTop.Y < WorldPlan.MinWorldY + 350f;
        }
        bool night = main.DayCycleNode?.IsNight == true;
        if (night) return false;
        return Ai003GnomeInPlaceWithWind(main, halfHeight, radius);
    }

    private bool TryGetAi003GnomePetrifyOrigin(out Vector3I origin,
        out bool furnitureFits)
    {
        origin = default;
        furnitureFits = false;
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 localFeet = terrain.ToLocal(GlobalPosition -
            Vector3.Up * Ai003ColliderHalfHeight());
        int cellX = Mathf.FloorToInt(localFeet.X);
        int cellZ = Mathf.FloorToInt(localFeet.Z);
        int floorY = Mathf.FloorToInt(localFeet.Y - 0.05f);
        var floorCell = new Vector3I(cellX, floorY, cellZ);
        if (!Blocks.IsSolidModel((int)tool.GetVoxel(floorCell)))
            return false;
        origin = floorCell + Vector3I.Up;
        Vector2I size = PlacedHouseItem.FloorSize("GardenGnome");
        furnitureFits = size != Vector2I.Zero &&
            PlacedHouseItem.FloorFits(main, origin, size);
        return true;
    }

    private bool Ai003GnomeCeilingBlocked(Main? main, float halfHeight)
    {
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 localFeet = terrain.ToLocal(GlobalPosition -
            Vector3.Up * halfHeight);
        int cellX = Mathf.FloorToInt(localFeet.X);
        int cellZ = Mathf.FloorToInt(localFeet.Z);
        int floorY = Mathf.FloorToInt(localFeet.Y - 0.05f);
        var ceilingCell = new Vector3I(
            cellX, floorY + Ai003FighterGnomeCeilingCheckUpVoxels, cellZ);
        return Blocks.IsSolidModel((int)tool.GetVoxel(ceilingCell));
    }

    private void SpawnAi003GnomeDust(Main? main, int count)
    {
        if (main == null || count <= 0) return;
        VanillaDustBurst.Spawn(main,
            GlobalPosition + Vector3.Up * 0.2f, 43, count,
            0.25f, 0.5f, 0.45f, 0.5f, "gore_gnome");
    }

    private void ApplyAi003GnomePetrify(Vector3I origin)
    {
        if (TypeId != "Gnome" || !_ai003FighterProfile.HasGnome)
            return;
        var main = Player?.MainScene;
        if (main?.Terrain == null) return;
        Vector2I size = PlacedHouseItem.FloorSize("GardenGnome");
        if (size == Vector2I.Zero ||
            !PlacedHouseItem.FloorFits(main, origin, size))
            return;
        var furniture = PlacedHouseItem.SpawnSyncedFurniture(
            main, "GardenGnome", origin, isNetworkProxy: false);
        if (furniture == null) return;
        main.Network?.NotifyFurniturePlaced(furniture);
        SpawnAi003GnomeDust(main, 5);

        // Vanilla sets life=0/active=false directly after placing tile 567 and
        // still tallies the kill/banner without running the normal loot path.
        _ai003FighterGnomePetrified = true;
        _ai003FighterActive = false;
        _ai003FighterDisplayVelocity = Vector3.Zero;
        Velocity = Vector3.Zero;
        if (Health != null)
            Health.CurrentHealth = 0;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.CreditBannerKill(TypeId);
        main.WorldEvents?.RecordEnemyKill(TypeId);
        main.Network?.NotifyEntityDied(this);
        Terraria3D.modding.hooks.HookManager.Fire("OnPreKill", this);
        Terraria3D.modding.hooks.HookManager.Fire("OnKill", this);
        QueueFree();
    }

    private bool ProbeAi003Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool Ai003TopAboveWorldSurface()
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up * Ai003ColliderHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool Ai003WorldCanHit(Player target, float targetOffsetY = 0.8f,
        float selfOffsetY = 0f)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 from = GlobalPosition + Vector3.Up * selfOffsetY;
        Vector3 to = target.GlobalPosition + Vector3.Up * targetOffsetY;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool TryResolveAi003ChaosTeleportFloorCell(
        Player target, out Vector3I floorCell)
    {
        floorCell = Ai003ChaosTeleportFloorCellOverride;
        if (floorCell.X != int.MinValue) return true;

        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I selfCell = FluidSystem.WorldToCell(GlobalPosition);
        Vector3I targetCell = FluidSystem.WorldToCell(target.GlobalPosition);
        int manhattan = Mathf.Abs(selfCell.X - targetCell.X) +
            Mathf.Abs(selfCell.Y - targetCell.Y) +
            Mathf.Abs(selfCell.Z - targetCell.Z);
        if (manhattan * 16 > 2000) return false;

        int range = Ai003FighterChaosElementalTeleportSearchRadiusTiles;
        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 selfFeet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 predictedPlayer = target.GlobalPosition +
            target.Velocity * (20f / 60f);
        float clearLimit = Ai003FighterChaosElementalTeleportTelefragTiles *
            Constants.BlockSize + 0.75f;
        bool Solid(Vector3I cell)
        {
            int model = (int)tool.GetVoxel(cell);
            return model != 0 && Blocks.IsSolidModel(model);
        }
        bool IntersectsPlayer(Vector3 point, Vector3 playerPos)
        {
            Vector3 delta = point - playerPos;
            return Mathf.Abs(delta.X) <= clearLimit &&
                Mathf.Abs(delta.Y) <= clearLimit &&
                Mathf.Abs(delta.Z) <= clearLimit;
        }

        for (int attempt = 0;
             attempt < Ai003FighterChaosElementalTeleportAttempts; attempt++)
        {
            int fx = targetCell.X + GD.RandRange(-range, range);
            int fz = targetCell.Z + GD.RandRange(-range, range);
            int startY = targetCell.Y + GD.RandRange(-range, range);
            for (int fy = startY; fy >= targetCell.Y - range; fy--)
            {
                Vector3I cell = new(fx, fy, fz);
                if (!Solid(cell)) continue;
                Vector3 topWorld = terrain.ToGlobal(
                    new Vector3(fx + 0.5f, fy + 1f, fz + 0.5f));
                if (Mathf.Abs(topWorld.X - selfFeet.X) <=
                        Constants.BlockSize * 1.01f &&
                    Mathf.Abs(topWorld.Z - selfFeet.Z) <=
                        Constants.BlockSize * 1.01f &&
                    Mathf.Abs(topWorld.Y - selfFeet.Y) <=
                        Constants.BlockSize * 1.01f)
                    continue;
                bool clear = true;
                for (int dx = -1; dx <= 1 && clear; dx++)
                {
                    for (int dz = -1; dz <= 1 && clear; dz++)
                    {
                        for (int up = 1; up <= 4; up++)
                        {
                            if (!Solid(new Vector3I(fx + dx, fy + up, fz + dz)))
                                continue;
                            clear = false;
                            break;
                        }
                    }
                }
                if (!clear) continue;
                Vector3 candidateCenter = topWorld +
                    Vector3.Up * (halfHeight + 0.02f);
                if (IntersectsPlayer(candidateCenter, target.GlobalPosition) ||
                    IntersectsPlayer(candidateCenter, predictedPlayer))
                    break;
                floorCell = cell;
                return true;
            }
        }
        return false;
    }

    private void ApplyAi003ChaosTeleport(Vector3I floorCell)
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return;
        Vector3 topWorld = terrain.ToGlobal(new Vector3(
            floorCell.X + 0.5f, floorCell.Y + 1f, floorCell.Z + 0.5f));
        GlobalPosition = topWorld +
            Vector3.Up * (Ai003ColliderHalfHeight() + 0.02f);
        _ai003FighterState.Ai3 = Ai003FighterChaosElementalTeleportReset;
        Velocity = Vector3.Zero;
        _ai003FighterChaosTeleports++;
    }

    private void ProbeAi003Ahead(Vector3 heading, float radius,
        out bool footSolid, out bool torsoBlocked, out bool headBlocked,
        out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        float halfHeight = Ai003ColliderHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        Vector3 probe = feet + heading * (radius + 0.06f) + Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) => Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        footSolid = Solid(feetCell);
        torsoBlocked = Solid(feetCell + Vector3I.Up);
        headBlocked = Solid(feetCell + Vector3I.Up * 2);
        aboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        // Terraria AI_003 zombies/skeletons are 40-46 px tall: after stepping
        // onto a 16 px ledge the feet occupy the old feet cell + 1, head + 3.
        // Our 3D capsule is 1.9 m (3.8 voxels), so require cell +4 clear too.
        stepPossible = footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked && !Solid(feetCell + Vector3I.Up * 4);

        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !footSolid && !torsoBlocked && !headBlocked && !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private PlacedHouseItem? FindAi003DoorAhead(Vector3 heading)
    {
        var main = Player?.MainScene;
        if (main?.GetTree() == null || heading.LengthSquared() < 0.000001f) return null;
        PlacedHouseItem? result = null;
        float bestDistance = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.IsQueuedForDeletion() ||
                door.GetParent() != main || door.IsOpen) continue;
            Vector3 delta = door.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.Y) > 1.8f) continue;
            Vector3 flat = Horizontal3(delta);
            float forward = flat.Dot(heading);
            if (forward < 0.15f || forward > 1.7f) continue;
            float lateral = Mathf.Abs(flat.Dot(new Vector3(-heading.Z, 0f, heading.X)));
            if (lateral > 1.3f) continue;
            float distance = flat.Length();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                result = door;
            }
        }
        return result;
    }

    private void TickAi003Fighter(float dt)
    {
        if (!_ai003FighterActive || IsDead || dt <= 0f)
        {
            _ai003FighterDisplayVelocity = Vector3.Zero;
            return;
        }
        _ai003FighterTickAccumulator += dt * 60f;
        int steps = (int)_ai003FighterTickAccumulator;
        if (steps <= 0)
        {
            _ai003FighterDisplayVelocity = Vector3.Zero;
            return;
        }
        _ai003FighterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !_ai003FighterActive) break;
            StepAi003FighterRuntimeTick();
        }
        _ai003FighterDisplayVelocity = _ai003FighterActive
            ? Horizontal3(_ai003FighterState.VelocityPx) *
                (Ai003FighterPixel * 60f)
            : Vector3.Zero;
    }

    private void StepAi003FighterRuntimeTick()
    {
        Player? target = Player;
        var main = Player?.MainScene;
        if (_ai003FighterProfile.HasButcher && Health != null)
        {
            // NPC.cs 48466-48472: airborne Butcher has no knockback (vanilla
            // knockBackResist=0); otherwise 0.25 scaled by difficulty.
            float knockbackResist = Mathf.Abs(_ai003FighterState.VelocityPx.Y) >
                Ai003FighterButcherKnockbackAirThresholdPx
                ? 0f
                : Ai003ButcherKnockbackResist(main?.WorldDifficulty);
            Health.KnockbackResistance = 1f - knockbackResist;
        }
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        if (targetValid && target != null)
        {
            targetHeading = Normalize3Heading(target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeAi003Grounded();
        float halfHeight = Ai003ColliderHalfHeight();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
        {
            // TargetClosest for aiStyle 3 sets directionY = -1 when the player's
            // bottom is at or above the NPC bottom (NPC.cs 64785-64789, 47288).
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
        }

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = Ai003TopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool swipeTimeAndDepthAllowed = night || !topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool goblinArmy = main?.WorldEvents?.ActiveInvasion == "GoblinArmy";
        bool rockGolemChargeActive = _ai003FighterProfile.HasRockGolem &&
            _ai003FighterState.Ai2 > 0f;
        bool discouraged = dayAboveSurface && !SpawnedFromStatue && !graveyard && !eclipse &&
            !_ai003FighterProfile.DayDiscouragedImmune &&
            !(goblinArmy && _ai003FighterProfile.GoblinArmyDayExempt) &&
            !rockGolemChargeActive;

        // Vanilla compares current position against oldPosition captured before
        // the previous tick's collision move; capture this tick's start position
        // now so the next tick observes whether this tick moved.
        bool moved = _ai003FighterHasLastPos &&
            Horizontal3(GlobalPosition - _ai003FighterLastPos).LengthSquared() > 0.00000001f;
        _ai003FighterLastPos = GlobalPosition;
        _ai003FighterHasLastPos = true;
        bool justHit = _ai003FighterJustHit;
        _ai003FighterJustHit = false;

        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f ? targetHeading : Vector3.Right;
        // The pure step updates TargetClosest before the movement probes; use the
        // expected post-target heading so look-ahead matches that tick's facing.
        float stuckThreshold = Ai003StuckThresholdTicks(_ai003FighterProfile);
        Vector3 probeHeading = heading;
        if (_ai003FighterState.Ai3 < stuckThreshold && !discouraged &&
            targetValid && targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        float radius = Ai003ColliderRadius();
        ProbeAi003Ahead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible, out bool ledgeNoFloor);
        PlacedHouseItem? door = _ai003FighterProfile.DoorPushAllowed
            ? FindAi003DoorAhead(probeHeading)
            : null;
        bool doorAhead = door != null;
        bool doorLocked = door?.IsDoorLocked == true;
        bool doorGraveyardSkipReset = false;
        if (doorAhead && onFloor && graveyard &&
            _ai003FighterState.Ai2 >= Ai003FighterDoorPushTicks - 1f)
            doorGraveyardSkipReset = GD.RandRange(0, 59) == 0;

        bool expert = LootComponent.IsExpertDifficulty(main?.WorldDifficulty);
        bool expertJump = false;
        if (targetValid && target != null && expert && onFloor &&
            horizontalDistancePx < Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) / Ai003FighterPixel;
            if (verticalGapPx > 0f && verticalGapPx < Ai003FighterExpertVerticalLimitPx &&
                Ai003WorldCanHit(target))
                expertJump = true;
        }

        bool mushiJumpAvailable = false;
        if (_ai003FighterProfile.HasMushiJump && onFloor && targetValid && target != null)
        {
            float targetCenterAboveTopPx =
                (target.GlobalPosition.Y - (GlobalPosition.Y + halfHeight)) /
                Ai003FighterPixel;
            if (targetCenterAboveTopPx > Ai003FighterMushiJumpTargetAbovePx &&
                Ai003WorldCanHit(target, 0f))
                mushiJumpAvailable = true;
        }

        bool wet = false;
        bool wetTargetCanHit = false;
        float zombieMermanJumpUpPx = 0f;
        if (_ai003FighterProfile.HasZombieMerman ||
            _ai003FighterProfile.HasCreatureFromTheDeep)
        {
            var fluids = main?.FluidSystem;
            if (fluids != null)
            {
                // Approximate vanilla Collision.WetCollision over the full NPC
                // box by sampling center plus near-feet and near-head points.
                wet = fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
                    fluids.GetFluidAt(GlobalPosition - Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
                    fluids.GetFluidAt(GlobalPosition + Vector3.Up * (halfHeight * 0.8f)) != FluidType.None;
            }
            if (wet && targetValid && target != null)
                wetTargetCanHit = Ai003WorldCanHit(target, 0f);
            if (_ai003FighterProfile.HasZombieMerman &&
                !wet && onFloor && targetValid && target != null &&
                playerBottom > selfTop &&
                horizontalDistancePx < Ai003FighterExpertHorizontalLimitPx &&
                Ai003WorldCanHit(target))
            {
                float gapPx = (playerBottom - selfBottom) / Ai003FighterPixel;
                int heightTiles = (int)((gapPx - 16f) / 16f);
                if (heightTiles < 14)
                {
                    zombieMermanJumpUpPx = heightTiles < 7 ? 8.8f
                        : heightTiles < 8 ? 9.2f
                        : heightTiles < 9 ? 9.7f
                        : heightTiles < 10 ? 10.3f
                        : heightTiles < 11 ? 10.6f
                        : 11f;
                }
            }
            if (_ai003FighterProfile.HasCreatureFromTheDeep && Health != null)
            {
                // NPC.cs 47388/47439: wet knockBackResist=0; dry 0.4 scaled by
                // difficulty. Repo uses inverted 1 - knockBackResist.
                float knockbackResist = wet
                    ? 0f
                    : Ai003CreatureDeepKnockbackResist(main?.WorldDifficulty);
                Health.KnockbackResistance = 1f - knockbackResist;
            }
        }

        bool nearWall = false;
        bool dashLineOfSight = false;
        if (_ai003FighterProfile.HasThePossessed)
        {
            nearWall = Ai003HasNearbyBackgroundWall(main);
            if (nearWall && targetValid && target != null)
                dashLineOfSight = Ai003WorldCanHit(target, 0f);
            if (Health != null)
            {
                // NPC.cs 48474-48476: 0.45 scaled by difficulty; 0 while
                // ai[2]==1 dash. Repo uses inverted 1 - knockBackResist.
                float knockbackResist = _ai003FighterState.Ai2 == 1f
                    ? 0f
                    : Ai003FighterThePossessedKnockbackResist *
                        Ai003DifficultyKnockbackMultiplier(main?.WorldDifficulty);
                Health.KnockbackResistance = 1f - knockbackResist;
            }
        }

        bool attackLineOfSight = false;
        bool targetFrozen = false;
        int attackRoll = 0;
        int attackJustHitReduction = 0;
        bool medusaLowLife = false;
        bool medusaGazeLineOfSight = false;
        bool playerFacingMedusa = false;
        bool targetHasStoned = false;
        bool targetCreativeGodMode = false;
        if (_ai003FighterProfile.HasMedusa)
        {
            medusaLowLife = Health != null &&
                Ai003IsMedusaLowLife(Health.CurrentHealth, Health.MaxHealth);
            if (targetValid && target != null)
            {
                targetHasStoned = target.HasBuff("Stoned");
                targetCreativeGodMode = target.Godmode;
                playerFacingMedusa =
                    Ai003PlayerFacesPosition(target, GlobalPosition);
            }
        }
        if (_ai003FighterProfile.HasEyezor ||
            _ai003FighterProfile.HasIceGolem ||
            _ai003FighterProfile.HasSwampThing ||
            _ai003FighterProfile.HasMedusa ||
            _ai003FighterProfile.HasGnome ||
            _ai003FighterProfile.HasRockGolem)
        {
            if (targetValid && target != null)
            {
                targetFrozen = target.HasBuff("Frozen");
                attackLineOfSight = Ai003WorldCanHit(target, 0f);
                if (_ai003FighterProfile.HasMedusa)
                {
                    medusaGazeLineOfSight = attackLineOfSight ||
                        Ai003WorldCanHit(target, 0f,
                            Ai003FighterMedusaGazeUpperOffsetPx *
                                Ai003FighterPixel) ||
                        Ai003WorldCanHit(target, 0f,
                            -Ai003FighterMedusaGazeLowerOffsetPx *
                                Ai003FighterPixel);
                }
            }
            if (_ai003FighterProfile.HasEyezor)
            {
                attackRoll = Ai003AttackRollOverride >= 0
                    ? Ai003AttackRollOverride
                    : GD.RandRange(Ai003FighterEyezorRollMin, Ai003FighterEyezorRollMax);
                if (justHit)
                    attackJustHitReduction = GD.RandRange(0, 29);
            }
            else if (_ai003FighterProfile.HasIceGolem)
            {
                attackRoll = Ai003AttackRollOverride >= 0
                    ? Ai003AttackRollOverride
                    : GD.RandRange(Ai003FighterIceGolemRollMin, Ai003FighterIceGolemRollMax);
                if (justHit && GD.RandRange(0, 2) == 0)
                    attackJustHitReduction = GD.RandRange(0, 29);
            }
        }

        int swampAmbushStartRoll = 1;
        float swampAmbushDuration = 0f;
        if (_ai003FighterProfile.HasSwampThing)
        {
            swampAmbushStartRoll = Ai003SwampAmbushRollOverride >= 0
                ? Ai003SwampAmbushRollOverride
                : GD.RandRange(0, Ai003FighterSwampThingAmbushRollMax);
            swampAmbushDuration = GD.RandRange(-480, -60);
        }

        bool hasChatteringTeethBomb = false;
        int clownAttackRoll = 0;
        int clownVelocityRollX = 3;
        int clownVelocityRollY = 6;
        if (_ai003FighterProfile.HasClown)
        {
            hasChatteringTeethBomb = Ai003ChatteringTeethBombCount() > 0;
            clownAttackRoll = Ai003ClownAttackRollOverride >= 0
                ? Ai003ClownAttackRollOverride
                : GD.RandRange(0, 4);
            clownVelocityRollX = GD.RandRange(3, 7);
            clownVelocityRollY = GD.RandRange(6, 8);
        }

        bool swipeLineOfSight = false;
        if (_ai003FighterProfile.HasSwipeAttack && _ai003FighterState.Ai2 == 0f &&
            onFloor && targetValid && target != null &&
            swipeTimeAndDepthAllowed && !dayAboveSurface &&
            targetCenterDistancePx < _ai003FighterProfile.SwipeRangePx)
        {
            // AI_003 uses Collision.CanHit center-to-center; Player/Enemy
            // GlobalPosition are both capsule centers.
            swipeLineOfSight = Ai003WorldCanHit(target, 0f);
        }

        float maxHealth = Health != null ? Mathf.Max(1, Health.MaxHealth) : 1;
        float lifeFraction = Health != null
            ? Mathf.Clamp((float)Health.CurrentHealth / maxHealth, 0f, 1f)
            : 1f;

        bool nailheadRollSuccess = false;
        if (_ai003FighterProfile.HasNailheadVolley && justHit)
        {
            float afterCooldown = _ai003FighterState.LocalAi3 > 0f
                ? _ai003FighterState.LocalAi3 - 1f : 0f;
            if (afterCooldown <= 0f)
            {
                int roll = Ai003NailheadRollOverride >= 0
                    ? Ai003NailheadRollOverride
                    : GD.RandRange(0, 2);
                nailheadRollSuccess = roll == 0;
            }
        }

        bool gnomeShouldTurnToStone = false;
        bool gnomeGroundSolid = false;
        bool gnomeFurnitureFits = false;
        bool gnomeCeilingBlocked = false;
        Vector3I gnomeOrigin = default;
        if (_ai003FighterProfile.HasGnome)
        {
            gnomeShouldTurnToStone =
                Ai003GnomeShouldTurnToStone(halfHeight, radius);
            if (gnomeShouldTurnToStone)
            {
                gnomeGroundSolid = TryGetAi003GnomePetrifyOrigin(
                    out gnomeOrigin, out gnomeFurnitureFits);
                SpawnAi003GnomeDust(main, 1);
            }
            gnomeCeilingBlocked = Ai003GnomeCeilingBlocked(main, halfHeight);
        }

        var ctx = new Ai003FighterContext
        {
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = playerOverlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            TinyStepOffset = false,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            SwipeTimeAndDepthAllowed = swipeTimeAndDepthAllowed,
            SwipeTargetHasLineOfSight = swipeLineOfSight,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = doorGraveyardSkipReset,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            MushiJumpAvailable = mushiJumpAvailable,
            NailheadHitRollSuccess = nailheadRollSuccess,
            Wet = wet,
            WetTargetCanHit = wetTargetCanHit,
            NearWall = nearWall,
            DashLineOfSight = dashLineOfSight,
            AttackLineOfSight = attackLineOfSight,
            TargetFrozen = targetFrozen,
            AttackRoll = attackRoll,
            AttackJustHitReduction = attackJustHitReduction,
            HasChatteringTeethBomb = hasChatteringTeethBomb,
            ClownAttackRoll = clownAttackRoll,
            ClownVelocityRollX = clownVelocityRollX,
            ClownVelocityRollY = clownVelocityRollY,
            SwampAmbushStartRoll = swampAmbushStartRoll,
            SwampAmbushDuration = swampAmbushDuration,
            ZombieMermanJumpUpPx = zombieMermanJumpUpPx,
            LifeFraction = lifeFraction,
            MedusaLowLife = medusaLowLife,
            MedusaGazeLineOfSight = medusaGazeLineOfSight,
            PlayerFacingMedusa = playerFacingMedusa,
            TargetHasStoned = targetHasStoned,
            TargetCreativeGodMode = targetCreativeGodMode,
            RemixWorld = WorldPlan.RemixTerrainActive,
            GnomeShouldTurnToStone = gnomeShouldTurnToStone,
            GnomeGroundSolid = gnomeGroundSolid,
            GnomeFurnitureFits = gnomeFurnitureFits,
            GnomeObstacleCeilingBlocked = gnomeCeilingBlocked,
        };
        bool graniteGolemStoneTick = _ai003FighterProfile.HasGraniteGolem &&
            _ai003FighterState.Ai2 < 0f;
        if (_ai003FighterProfile.HasGraniteGolem)
            DamageImmune = graniteGolemStoneTick;
        _ai003FighterState = StepAi003FighterState(_ai003FighterState, _ai003FighterProfile, ctx);
        if (_ai003FighterState.RockGolemProjectileTriggered &&
            _ai003FighterProfile.HasRockGolem &&
            targetValid && target != null)
        {
            SpawnAi003RockGolemProjectile(target, main);
        }
        if (_ai003FighterState.GnomePetrifyTriggered)
        {
            ApplyAi003GnomePetrify(gnomeOrigin);
            return;
        }
        if (_ai003FighterState.VampireBatTransformTriggered)
        {
            ApplyAi003VampireBatTransform();
            // Move once with the preserved AI velocity on the transform tick;
            // VampireBat's AI_014 flight resumes from the next tick.
            Vector3 batMotion = _demonState.VelocityPxPerTick * DemonPixel;
            var batCollision = MoveAndCollide(batMotion);
            if (batCollision != null)
                _demonState = BounceDemonState(_demonState, batCollision.GetNormal());
            return;
        }
        if (_ai003FighterState.TransformationTriggered)
            ApplyAi003LihzahrdCrawlerTransform();
        if (_ai003FighterState.ChaosTeleportRequested &&
            _ai003FighterProfile.HasChaosElemental &&
            targetValid && target != null &&
            TryResolveAi003ChaosTeleportFloorCell(target, out Vector3I floorCell))
            ApplyAi003ChaosTeleport(floorCell);
        if (_ai003FighterState.MedusaGazeApplied &&
            _ai003FighterProfile.HasMedusa &&
            targetValid && target != null &&
            !target.HasBuff("Stoned") && !target.Godmode)
        {
            float seconds = Mathf.Max(
                1, _ai003FighterState.MedusaGazeDurationTicks) / 60f;
            target.ApplyBuff("Stoned", seconds);
        }
        ApplyAi003VisualAlpha();
        if (_ai003FighterState.ShotTriggered && main?.SpawnManager != null)
        {
            if (_ai003FighterProfile.HasNailheadVolley)
                SpawnAi003NailheadVolley(main);
            else if (_ai003FighterProfile.HasEyezor)
                SpawnAi003EyezorShot(main);
            else if (_ai003FighterProfile.HasIceGolem)
                SpawnAi003IceGolemShot(main);
        }
        if (_ai003FighterProfile.HasClown && main != null)
        {
            if (_ai003FighterState.ClownBombTriggered)
                SpawnAi003ClownHappyBomb(main,
                    _ai003FighterState.ClownBombVelocityPx);
            else if (_ai003FighterState.ClownTeethTriggered)
                SpawnAi003ClownTeeth(main);
        }
        if (_ai003FighterState.JumpedThisTick)
            _ai003FighterJumps++;
        if (_ai003FighterState.LungeThisTick)
            _ai003FighterLunges++;
        if (_ai003FighterProfile.HasSwipeAttack)
        {
            int swipeDamage = (int)(_ai003FighterBaseContactDamage *
                Ai003FighterSwipeDamageMultiplier);
            int desiredDamage = _ai003FighterState.SwipeActive
                ? swipeDamage
                : _ai003FighterBaseContactDamage;
            if (ContactDamage != desiredDamage)
                ContactDamage = desiredDamage;
        }

        if (_ai003FighterState.DoorBreakRequested)
        {
            if (door != null && main != null && door.TakeDoor(main))
                _ai003FighterDoorInteractions++;
            else
                _ai003FighterState.Ai3 = stuckThreshold;
        }
        else if (_ai003FighterState.DoorInteractRequested)
        {
            if (door != null && !door.IsDoorLocked && main != null &&
                door.UseDoorFrom(main, GlobalPosition))
                _ai003FighterDoorInteractions++;
            else
                _ai003FighterState.Ai3 = stuckThreshold;
        }

        // Vanilla snaps the NPC up one tile (<= 16.1 px) before movement when
        // a one-tile step with 3 tiles of headroom is ahead. In 3D the capsule
        // needs four clear voxels above the lifted feet; the probe above checks
        // them. Also shift the capsule center over the step cell (capsule
        // radius + skin) so the rounded bottom is supported by the raised tile
        // instead of clipping its side while falling.
        Vector3 stateHeading = Normalize3Heading(_ai003FighterState.Heading);
        float stateAlong = Horizontal3(_ai003FighterState.VelocityPx).Dot(stateHeading);
        if (onFloor && stepPossible && _ai003FighterState.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f &&
            !((_ai003FighterProfile.HasZombieMerman ||
                _ai003FighterProfile.HasCreatureFromTheDeep) && wet) &&
            !(_ai003FighterProfile.HasThePossessed &&
                _ai003FighterState.Ai2 == 1f) &&
            !graniteGolemStoneTick && !_ai003FighterState.SwampAmbushHolding)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _ai003FighterStepUps++;
        }

        Vector3 motion = _ai003FighterState.VelocityPx * Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && _ai003FighterState.VelocityPx.Y <= 0f)
            {
                _ai003FighterState.VelocityPx.Y = 0f;
            }
            else if (normal.Y < -0.5f && _ai003FighterState.VelocityPx.Y > 0f)
            {
                _ai003FighterState.VelocityPx.Y = 0f;
            }
            Vector3 normalHorizontal = Horizontal3(normal);
            if (normalHorizontal.LengthSquared() > 0.01f)
            {
                normalHorizontal = normalHorizontal.Normalized();
                Vector3 horizontal = Horizontal3(_ai003FighterState.VelocityPx);
                float into = horizontal.Dot(normalHorizontal);
                if (into < 0f)
                {
                    if ((_ai003FighterProfile.HasZombieMerman ||
                         _ai003FighterProfile.HasCreatureFromTheDeep) && wet)
                    {
                        // Wet branches flip collideX velocity each tick.
                        horizontal -= normalHorizontal * (2f * into);
                    }
                    else
                    {
                        horizontal -= normalHorizontal * into;
                    }
                    _ai003FighterState.VelocityPx.X = horizontal.X;
                    _ai003FighterState.VelocityPx.Z = horizontal.Z;
                }
            }
        }

    }

    private bool Ai003HasNearbyBackgroundWall(Main? main)
    {
        // Vanilla NPC.cs 48478-48490 scans the 3x3 tile grid around Center for
        // tile.wall > 0. In 3D, walls live on air-facing faces of solid voxels;
        // map each 3x3 XY cell at the enemy Z level to "any wall face opens
        // into this cell".
        var walls = main?.Walls;
        if (walls == null) return false;
        Vector3I center = FluidSystem.WorldToCell(GlobalPosition);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector3I cell = center + new Vector3I(dx, dy, 0);
                for (int i = 0; i < Ai003WallNormals.Length; i++)
                {
                    Vector3I normal = Ai003WallNormals[i];
                    if (walls.HasWall(cell - normal, normal))
                        return true;
                }
            }
        }
        return false;
    }

    private static float Ai003DifficultyKnockbackMultiplier(string? difficulty)
    {
        // KnockbackToEnemiesMultiplier is 1.0 at Classic/Journey, 0.9 at
        // Expert, 0.8 at Master/Legendary.
        return difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
    }

    private static float Ai003ButcherKnockbackResist(string? difficulty) =>
        Ai003FighterButcherKnockbackResist * Ai003DifficultyKnockbackMultiplier(difficulty);

    private static float Ai003CreatureDeepKnockbackResist(string? difficulty) =>
        Ai003FighterCreatureDeepKnockbackResist * Ai003DifficultyKnockbackMultiplier(difficulty);

    private static int Ai003NailheadShotDamage(string? difficulty)
    {
        // Follow repo hostile-projectile scaling convention (MartianEnemy):
        // GetAttackDamage_ForProjectiles(15,25) then difficulty multiplier.
        bool expertTier = difficulty is "Expert" or "Master" or "Legendary";
        float preShot = expertTier ? 25f : 15f;
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(preShot * multiplier));
    }

    private static int Ai003EyezorShotDamage(string? difficulty)
    {
        // Raw Projectile 83 damage 30; hostile projectile difficulty scaling
        // (Journey .5, Classic 1, Expert 2, Master/Legendary 3) applied at spawn.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterEyezorProjectileDamage * multiplier));
    }

    private static int Ai003RockGolemShotDamage(string? difficulty)
    {
        // Projectile 909 raw damage 20; hostile projectile damage scaling.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterRockGolemProjectileDamage * multiplier));
    }

    private static int Ai003IceGolemShotDamage(string? difficulty)
    {
        // Raw Projectile 257 damage 32; hostile projectile scaling at spawn.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterIceGolemProjectileDamage * multiplier));
    }

    private int Ai003ChatteringTeethBombCount()
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion() &&
                enemy.TypeId == "ChatteringTeethBomb")
                count++;
        }
        return count;
    }

    private static int Ai003ClownBombDamage(string? difficulty)
    {
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(Ai003FighterClownProjectileDamage * multiplier));
    }

    private Vector3 Ai003ClownSpitOrigin()
    {
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        return GlobalPosition -
            heading * (Ai003FighterClownSpitBackPx * Ai003FighterPixel) +
            Vector3.Up * (Ai003FighterClownSpitUpPx * Ai003FighterPixel);
    }

    private void SpawnAi003ClownHappyBomb(Main main, Vector3 velocityPx)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Vector3 origin = Ai003ClownSpitOrigin();
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f);
        int baseDamage = Ai003ClownBombDamage(main.WorldDifficulty);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(1f, 0.78f, 0.28f), 0,
            11f * Ai003FighterPixel,
            Ai003FighterClownHappyBombFuseTicks / 60f, Player,
            "Projectile_75", 1, Ai003FighterPixel, 8f, true, TypeId, this);
        if (projectile == null) return;
        projectile.ConfigureTreeShakeBomb(
            Ai003FighterClownHappyBombFuseTicks, baseDamage);
        _ai003FighterClownBombsThrown++;
    }

    private void SpawnAi003ClownTeeth(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        int before = Ai003ChatteringTeethBombCount();
        spawner.SpawnMinion("ChatteringTeethBomb", Ai003ClownSpitOrigin());
        if (Ai003ChatteringTeethBombCount() > before)
            _ai003FighterClownTeethSpawned++;
    }

    private void SpawnAi003IceGolemShot(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        Vector3 toTarget = target.GlobalPosition - GlobalPosition;
        if (heading.LengthSquared() < 0.000001f)
            heading = Normalize3Heading(toTarget);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        // Vanilla: (position.X+width/2, position.Y+20) + 10*dir; height 114 =>
        // center Y = top+57, so spawn is 37px above center.
        Vector3 origin = GlobalPosition +
            heading * (10f * Ai003FighterPixel) +
            Vector3.Up * (37f * Ai003FighterPixel);
        Vector3 toTargetFromOrigin = target.GlobalPosition - origin;
        Vector3 horizontal = Horizontal3(toTargetFromOrigin);
        float horizontalDistance = horizontal.Length();
        Vector3 horizontalDir = horizontalDistance > 0.00001f
            ? horizontal / horizontalDistance : heading;
        float jitterX = GD.RandRange(-40, 40);
        float jitterY = GD.RandRange(-40, 40);
        Vector3 aimPx = horizontalDir *
                (horizontalDistance / Ai003FighterPixel + jitterX) +
            Vector3.Up * (toTargetFromOrigin.Y / Ai003FighterPixel + jitterY);
        if (aimPx.LengthSquared() < 0.000001f)
            aimPx = horizontalDir;
        Vector3 velocityPx = aimPx.Normalized() * Ai003FighterIceGolemProjectileSpeedPx;
        origin += velocityPx * (Ai003FighterPixel * 3f);
        float updateScale = Ai003FighterIceGolemProjectileExtraUpdates + 1;
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f * updateScale);
        int damage = Ai003IceGolemShotDamage(main.WorldDifficulty);
        float lifeSeconds = Ai003FighterIceGolemProjectileLifeTicks /
            (60f * updateScale);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(0.45f, 0.85f, 1f), damage,
            Ai003FighterIceGolemProjectileRadius, lifeSeconds, target,
            "Projectile_257", 1, 0.03125f, 8f, false, TypeId, this);
        if (projectile == null) return;
        projectile.HitDamageType = DamageType.Cold;
        projectile.HitBuffId = "Chilled";
        projectile.HitBuffDurationSeconds =
            Ai003FighterIceGolemChilledTicks / 60f;
        projectile.HitBuffChance = 1f;
        projectile.SecondaryHitBuffId = "Frozen";
        projectile.SecondaryHitBuffDurationSeconds =
            Ai003FighterIceGolemFrozenTicks / 60f;
        projectile.SecondaryHitBuffChance = 0.2f;
        projectile.SecondaryHitBuffOnlyIfPrimaryMissed = false;
        _ai003FighterIceGolemShotsFired++;
        _ai003FighterIceGolemLastShotDamage = damage;
        _ai003FighterIceGolemLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003RockGolemProjectile(Player target, Main? main)
    {
        if (main == null) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 delta = targetCenter - GlobalPosition;
        Vector3 aimPx = delta.LengthSquared() > 0.000001f
            ? delta.Normalized() * Ai003FighterRockGolemProjectileSpeedPx
            : Vector3.Right * Ai003FighterRockGolemProjectileSpeedPx;
        double jitterLimit = Ai003FighterRockGolemProjectileJitterPx;
        Vector3 jitter = new(
            (float)GD.RandRange(-jitterLimit, jitterLimit),
            (float)GD.RandRange(-jitterLimit, jitterLimit),
            0f);
        Vector3 velocityPx = aimPx + jitter;
        velocityPx = velocityPx.LengthSquared() > 0.000001f
            ? velocityPx.Normalized() * Ai003FighterRockGolemProjectileSpeedPx
            : aimPx;
        int damage = Ai003RockGolemShotDamage(main.WorldDifficulty);
        var projectile = RockGolemRockProjectile.Spawn(
            main, target, GlobalPosition, velocityPx, damage);
        if (projectile == null) return;
        _ai003FighterRockGolemShotsFired++;
        _ai003FighterRockGolemLastShotDamage = damage;
        _ai003FighterRockGolemLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003RockGolemGoodWorldBoulder()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null || main.Network?.IsClient == true) return;
        var boulder = RockGolemBoulderProjectile.Spawn(
            main, Player, GlobalPosition);
        if (boulder == null) return;
        boulder.Damage = Ai003FighterRockGolemBoulderDamage;
        boulder.Knockback = Ai003FighterRockGolemBoulderKnockback;
        _ai003FighterRockGolemBouldersSpawned++;
    }

    private void SpawnAi003EyezorShot(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 heading = Normalize3Heading(_ai003FighterState.Heading);
        Vector3 toTarget = target.GlobalPosition - GlobalPosition;
        if (heading.LengthSquared() < 0.000001f)
            heading = Normalize3Heading(toTarget);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        // Vanilla spawn: center X, top+12 (8px above center), +6*dir forward.
        Vector3 origin = GlobalPosition +
            heading * (6f * Ai003FighterPixel) +
            Vector3.Up * (8f * Ai003FighterPixel);
        Vector3 toTargetFromOrigin = target.GlobalPosition - origin;
        Vector3 horizontal = Horizontal3(toTargetFromOrigin);
        float horizontalDistance = horizontal.Length();
        Vector3 horizontalDir = horizontalDistance > 0.00001f
            ? horizontal / horizontalDistance : heading;
        float jitterX = GD.RandRange(-40, 40);
        float jitterY = GD.RandRange(-30, -1);
        Vector3 aimPx = horizontalDir *
                (horizontalDistance / Ai003FighterPixel + jitterX) +
            Vector3.Up * (toTargetFromOrigin.Y / Ai003FighterPixel + jitterY);
        if (aimPx.LengthSquared() < 0.000001f)
            aimPx = horizontalDir;
        Vector3 velocityPx = aimPx.Normalized() * Ai003FighterEyezorProjectileSpeedPx;
        origin += velocityPx * (Ai003FighterPixel * 3f);
        float updateScale = Ai003FighterEyezorProjectileExtraUpdates + 1;
        Vector3 worldVelocity = velocityPx *
            (Ai003FighterPixel * 60f * updateScale);
        int damage = Ai003EyezorShotDamage(main.WorldDifficulty);
        float lifeSeconds = Ai003FighterEyezorProjectileLifeTicks /
            (60f * updateScale);
        var projectile = spawner.SpawnHostileProjectile(origin, worldVelocity,
            new Color(1f, 0.35f, 0.35f), damage,
            Ai003FighterEyezorProjectileRadius, lifeSeconds, target,
            "Projectile_83", 1, 0.03125f, 8f, false, TypeId, this);
        if (projectile == null) return;
        _ai003FighterEyezorShotsFired++;
        _ai003FighterEyezorLastShotDamage = damage;
        _ai003FighterEyezorLastShotVelocityPx = velocityPx;
    }

    private void SpawnAi003NailheadVolley(Main main)
    {
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 aimDelta = targetValid && target != null
            ? target.GlobalPosition - GlobalPosition : Vector3.Zero;
        bool canHitLine = targetValid && target != null && Ai003WorldCanHit(target, 0f);
        Vector3 horizontalAxis = Normalize3Heading(aimDelta);
        if (horizontalAxis.LengthSquared() < 0.000001f)
            horizontalAxis = Normalize3Heading(_ai003FighterState.Heading);
        if (horizontalAxis.LengthSquared() < 0.000001f)
            horizontalAxis = Vector3.Right;

        Vector2? blendDirection = null;
        if (canHitLine)
        {
            float horizontalDistance = Horizontal3(aimDelta).Length();
            Vector2 player2D = new(horizontalDistance, -aimDelta.Y);
            if (player2D.LengthSquared() > 0.000001f)
                player2D = player2D.Normalized();
            Vector2 blended = new Vector2(-1f, -1f) + player2D;
            blendDirection = blended.LengthSquared() > 0.000001f
                ? blended.Normalized()
                : new Vector2(-1f, -1f).Normalized();
        }

        int count = GD.RandRange(Ai003FighterNailheadVolleyMin,
            Ai003FighterNailheadVolleyMax);
        int shotDamage = Ai003NailheadShotDamage(main.WorldDifficulty);
        bool exactTargetShot = canHitLine;
        int spawned = 0;
        Vector3 origin = GlobalPosition + Vector3.Up *
            (Ai003FighterNailheadOriginUpPx * Ai003FighterPixel);
        Color boltColor = new(1f, 0.39f, 0.08f);
        for (int i = 0; i < count; i++)
        {
            float speedPx = GD.RandRange((int)Ai003FighterNailheadSpeedMinPx,
                (int)Ai003FighterNailheadSpeedMaxPx);
            Vector3 direction;
            if (exactTargetShot && target != null && aimDelta.LengthSquared() > 0.000001f)
            {
                direction = aimDelta.Normalized();
                exactTargetShot = false;
            }
            else
            {
                Vector2 random2D = new(GD.RandRange(-100, 100), GD.RandRange(-100, 100));
                if (random2D.LengthSquared() < 0.000001f)
                    random2D = Vector2.Right;
                random2D = random2D.Normalized();
                if (canHitLine && blendDirection.HasValue)
                {
                    Vector2 blended = random2D + blendDirection.Value;
                    if (blended.LengthSquared() > 0.000001f)
                        random2D = blended.Normalized();
                }
                direction = horizontalAxis * random2D.X + Vector3.Up * (-random2D.Y);
                if (direction.LengthSquared() < 0.000001f)
                    direction = horizontalAxis;
                else
                    direction = direction.Normalized();
            }
            Vector3 velocity = direction * (speedPx * Ai003FighterPixel * 60f);
            var projectile = spawner.SpawnHostileProjectile(origin, velocity, boltColor,
                shotDamage, 0.12f, Ai003FighterNailheadLifeSeconds, target,
                "Projectile_498", 1, 0.03f, 8f, false, TypeId, this);
            if (projectile == null) continue;
            // Projectile 498: after 50 ticks horizontal velocity *=0.98/tick
            // and velocity.Y +=0.15 px/tick^2 (screen down).
            projectile.ArcGravity = Ai003FighterNailheadGravityPx *
                Ai003FighterPixel * 3600f;
            projectile.ArcGravityDelaySeconds =
                Ai003FighterNailheadGravityStartTicks / 60f;
            projectile.DragPerSecond = -60f *
                Mathf.Log(Ai003FighterNailheadDragPerTick);
            projectile.DragStartSeconds =
                Ai003FighterNailheadGravityStartTicks / 60f;
            spawned++;
        }
        _ai003FighterNailheadShotsFired += spawned;
        _ai003FighterNailheadLastShotDamage = shotDamage;
        _ai003FighterNailheadLastVolleyCount = count;
    }

    private void ApplyAi003VisualAlpha()
    {
        if (!_ai003FighterProfile.HasPsychoStealth &&
            !_ai003FighterProfile.HasZombieMerman) return;
        float opacity = 1f - Mathf.Clamp(_ai003FighterState.Alpha, 0f, 255f) / 255f;
        _model3d?.SetOpacity(opacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")
            ?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = 1f - opacity;
    }

    public void ResetAi003FighterForTest(Vector3 heading)
    {
        if (!_ai003FighterActive) return;
        ResetAi003FighterState();
        SetAi003Heading(ref _ai003FighterState, heading);
        if (Mathf.Abs(_ai003FighterState.Heading.X) > 0.0001f)
            _ai003FighterState.FacingSign = _ai003FighterState.Heading.X < 0f ? -1 : 1;
        ApplyAi003VisualAlpha();
    }

    public void SetAi003FighterStateForTest(float ai0, float ai1, float ai2, float ai3,
        Vector3 velocityPx, Vector3 heading)
    {
        _ai003FighterState.Ai0 = ai0;
        _ai003FighterState.Ai1 = ai1;
        _ai003FighterState.Ai2 = ai2;
        _ai003FighterState.Ai3 = ai3;
        _ai003FighterState.VelocityPx = velocityPx;
        Vector3 normalized = Normalize3Heading(heading);
        _ai003FighterState.Heading = normalized.LengthSquared() > 0.000001f
            ? normalized
            : Vector3.Right;
        if (Mathf.Abs(_ai003FighterState.Heading.X) > 0.0001f)
            _ai003FighterState.FacingSign = _ai003FighterState.Heading.X < 0f ? -1 : 1;
    }

    /// <summary>Test hook: run fixed 60 Hz runtime ticks with physics processing disabled.</summary>
    public void AdvanceAi003FighterForTest(int ticks)
    {
        if (!_ai003FighterActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || !_ai003FighterActive) return;
            StepAi003FighterRuntimeTick();
        }
    }
}
